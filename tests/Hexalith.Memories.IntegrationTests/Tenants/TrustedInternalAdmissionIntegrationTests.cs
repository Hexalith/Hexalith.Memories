// <copyright file="TrustedInternalAdmissionIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Tenants;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Serialization;
using Hexalith.Memories.Server.Tenants;

using Shouldly;

using StackExchange.Redis;

using Case = Hexalith.Memories.Contracts.V1.Case;

/// <summary>Qualifies the enrolled case-list GET and the provisioning activity over real Dapr transport.</summary>
[Collection(nameof(TrustedInternalAdmissionIntegrationCollection))]
[Trait("Category", "Integration")]
public sealed class TrustedInternalAdmissionIntegrationTests
{
    public static bool IsLinux => OperatingSystem.IsLinux();

    [Fact(SkipUnless = nameof(IsLinux), Skip = "The digest-pinned Dapr fixture requires Linux.")]
    public async Task CommittedTenantAuthorityControlsMtlsInvocationWhileRegistryIsStale()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(8));
        CancellationToken ct = timeout.Token;

        await using var fixture = new AspireIngestionPipelineFixture(
            EmbeddingProviderTestMode.GoogleFake, embeddingProviderSecret: null, trustedAdmission: true);
        await fixture.InitializeAsync(ct);
        string allowedTenant = fixture.TrustedTenant;
        string otherTenant = fixture.OtherTrustedTenant;
        string missingTenant = fixture.MissingTrustedTenant;
        const string allowedCase = "admission-allowed-case";
        const string restrictedCase = "admission-restricted-case";

        // The workflow verifies materialized grants while the committed tenant is Provisioning.
        // Its local worker is an operator for verification and receives no ordinary tenant grant.
        await ProvisionAsync(fixture, allowedTenant, [fixture.TrustedCallerAppId], ct);
        await ProvisionAsync(fixture, otherTenant, [AspireIngestionPipelineFixture.ProvisioningGrantAppId], ct);
        TenantRegistryEntry original = (await fixture.GetTenantRegistryEntryAsync(allowedTenant, ct)).ShouldNotBeNull();
        TenantRegistryEntry other = (await fixture.GetTenantRegistryEntryAsync(otherTenant, ct)).ShouldNotBeNull();
        original.MaterializedGrantAppIds.ShouldBe([fixture.TrustedCallerAppId]);
        other.MaterializedGrantAppIds.ShouldBe([AspireIngestionPipelineFixture.ProvisioningGrantAppId]);

        Case publicCase = await CreateCaseAsync(fixture, allowedTenant, allowedCase, ct);
        Case privateCase = await CreateCaseAsync(fixture, otherTenant, restrictedCase, ct);
        IDatabase redis = fixture.RedisConnection.GetDatabase();
        string publicCaseKey = $"{allowedTenant}:case:{publicCase.Id}";
        string privateCaseKey = $"{otherTenant}:case:{privateCase.Id}";
        HashEntry[] publicBefore = await ReadProjectedCaseAsync(redis, publicCaseKey, ct);
        HashEntry[] privateBefore = await ReadProjectedCaseAsync(redis, privateCaseKey, ct);

        using HttpClient allowlisted = fixture.CreateTrustedInvocationClient(allowlisted: true);
        using HttpClient unknown = fixture.CreateTrustedInvocationClient(allowlisted: false);
        string allowedPath = fixture.TrustedCaseListPath(allowedTenant);
        using (HttpResponseMessage admitted = await allowlisted.GetAsync(allowedPath, ct))
        {
            string body = await admitted.Content.ReadAsStringAsync(ct);
            admitted.StatusCode.ShouldBe(HttpStatusCode.OK, body);
            body.ShouldContain(allowedCase);
            body.ShouldNotContain(restrictedCase);
        }

        using (var delegated = new HttpRequestMessage(HttpMethod.Get, allowedPath))
        {
            delegated.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer", AspireIngestionPipelineFixture.MintServerBearer(allowedTenant));
            using HttpResponseMessage admitted = await allowlisted.SendAsync(delegated, ct);
            admitted.StatusCode.ShouldBe(HttpStatusCode.OK, await admitted.Content.ReadAsStringAsync(ct));
        }

        using (var delegated = new HttpRequestMessage(HttpMethod.Get, allowedPath))
        {
            delegated.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer", AspireIngestionPipelineFixture.MintServerBearer(otherTenant));
            using HttpResponseMessage denied = await allowlisted.SendAsync(delegated, ct);
            await ShouldDenyAsync(denied, allowedCase, restrictedCase, ct);
        }

        using (var delegated = new HttpRequestMessage(HttpMethod.Get, allowedPath))
        {
            delegated.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "unvalidated-test-bearer");
            using HttpResponseMessage denied = await allowlisted.SendAsync(delegated, ct);
            await ShouldDenyAsync(denied, allowedCase, restrictedCase, ct);
        }

        using (var forgedMetadata = new HttpRequestMessage(HttpMethod.Get, allowedPath))
        {
            forgedMetadata.Headers.TryAddWithoutValidation("dapr-caller-app-id", fixture.TrustedCallerAppId);
            forgedMetadata.Headers.TryAddWithoutValidation("dapr-caller-namespace", "default");
            using HttpResponseMessage denied = await unknown.SendAsync(forgedMetadata, ct);
            await ShouldDenyAsync(denied, allowedCase, restrictedCase, ct);
        }

        using (HttpResponseMessage denied = await allowlisted.GetAsync(fixture.TrustedCaseListPath(otherTenant), ct))
        {
            await ShouldDenyAsync(denied, allowedCase, restrictedCase, ct);
        }

        await fixture.SeedTenantRegistryEntryAsync(missingTenant, TenantStatus.Active, cancellationToken: ct);
        using (HttpResponseMessage denied = await allowlisted.GetAsync(fixture.TrustedCaseListPath(missingTenant), ct))
        {
            await ShouldDenyAsync(denied, allowedCase, restrictedCase, ct);
        }

        using (HttpResponseMessage denied = await allowlisted.GetAsync(allowedPath + "/" + publicCase.Id, ct))
        {
            denied.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            (await denied.Content.ReadAsStringAsync(ct)).ShouldNotContain(allowedCase);
        }

        using (HttpResponseMessage denied = await allowlisted.GetAsync(fixture.TrustedInvocationPath(MemoriesRoutes.Tenants), ct))
        {
            denied.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        using (var direct = new HttpClient { BaseAddress = fixture.MemoriesClient.BaseAddress })
        {
            direct.DefaultRequestHeaders.Add("dapr-caller-app-id", fixture.TrustedCallerAppId);
            direct.DefaultRequestHeaders.Add("dapr-caller-namespace", "default");
            direct.DefaultRequestHeaders.Add("dapr-callee-app-id", fixture.TrustedReceiverAppId);
            direct.DefaultRequestHeaders.Add("dapr-api-token", fixture.AppApiToken.ShouldNotBeNull());
            using HttpResponseMessage denied = await direct.GetAsync(MemoriesRoutes.CasesPath(allowedTenant), ct);
            denied.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            (await denied.Content.ReadAsStringAsync(ct)).ShouldNotContain(allowedCase);
        }

        using var amend = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/tenants/{allowedTenant}/grant")
        {
            Content = JsonContent.Create(
                new TenantGrantAmendmentInput("remove-case-reader", 0, [], [fixture.TrustedCallerAppId]),
                options: MemoriesJsonContext.Options),
        };
        amend.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AspireIngestionPipelineFixture.MintGrantOperatorBearer());
        using (HttpResponseMessage amended = await fixture.MemoriesClient.SendAsync(amend, ct))
        {
            amended.StatusCode.ShouldBe(HttpStatusCode.OK, await amended.Content.ReadAsStringAsync(ct));
        }

        (await fixture.GetTenantRegistryEntryAsync(allowedTenant, ct)).ShouldNotBeNull()
            .LatestGrantAmendment.ShouldNotBeNull().AppIds.ShouldBeEmpty();
        await fixture.RestoreStaleTenantProjectionAsync(original, ct);

        using (HttpResponseMessage denied = await allowlisted.GetAsync(allowedPath, ct))
        {
            await ShouldDenyAsync(denied, allowedCase, restrictedCase, ct);
        }

        TenantRegistryEntry stale = (await fixture.GetTenantRegistryEntryAsync(allowedTenant, ct)).ShouldNotBeNull();
        stale.Tenant.ShouldBe(original.Tenant);
        stale.MaterializedGrantAppIds.ShouldBe(original.MaterializedGrantAppIds);
        stale.LatestGrantAmendment.ShouldBeNull();
        TenantRegistryEntry untouched = (await fixture.GetTenantRegistryEntryAsync(otherTenant, ct)).ShouldNotBeNull();
        untouched.Tenant.ShouldBe(other.Tenant);
        untouched.MaterializedGrantAppIds.ShouldBe(other.MaterializedGrantAppIds);
        untouched.LatestGrantAmendment.ShouldBeNull();
        (await redis.HashGetAllAsync(publicCaseKey)).ShouldBe(publicBefore, ignoreOrder: true);
        (await redis.HashGetAllAsync(privateCaseKey)).ShouldBe(privateBefore, ignoreOrder: true);

        using HttpResponseMessage bearer = await fixture.MemoriesClient.GetAsync(MemoriesRoutes.CasesPath(allowedTenant), ct);
        bearer.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await bearer.Content.ReadAsStringAsync(ct)).ShouldContain(allowedCase);
    }

    private static async Task ProvisionAsync(
        AspireIngestionPipelineFixture fixture, string tenantId, string[] appIds, CancellationToken cancellationToken)
    {
        var input = new TenantProvisioningInput(tenantId, tenantId) { GrantAppIds = appIds };
        using HttpResponseMessage response = await fixture.MemoriesClient.PostAsJsonAsync(
            MemoriesRoutes.Tenants, input, MemoriesJsonContext.Options, cancellationToken);
        string accepted = await response.Content.ReadAsStringAsync(cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted, accepted);
        using var body = JsonDocument.Parse(accepted);
        string instance = body.RootElement.GetProperty("workflowInstanceId").GetString().ShouldNotBeNull();
        while (true)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, MemoriesRoutes.TenantProvisionStatusLocation(tenantId, instance));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AspireIngestionPipelineFixture.MintProvisioningOperatorBearer());
            using HttpResponseMessage status = await fixture.MemoriesClient.SendAsync(request, cancellationToken);
            string content = await status.Content.ReadAsStringAsync(cancellationToken);
            if (status.IsSuccessStatusCode)
            {
                TenantProvisioningWorkflowStatus workflow = JsonSerializer.Deserialize<TenantProvisioningWorkflowStatus>(
                    content, MemoriesJsonContext.Options).ShouldNotBeNull();
                if (workflow.IsWorkflowCompleted)
                {
                    workflow.ProvisioningStatus.ShouldBe(TenantStatus.Active, content);
                    return;
                }
            }
            else if (status.StatusCode is not (HttpStatusCode.NotFound or HttpStatusCode.ServiceUnavailable))
            {
                status.IsSuccessStatusCode.ShouldBeTrue($"Provisioning status returned {(int)status.StatusCode}. {content}");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(300), cancellationToken);
        }
    }

    private static async Task<Case> CreateCaseAsync(
        AspireIngestionPipelineFixture fixture, string tenantId, string name, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await fixture.MemoriesClient.PostAsJsonAsync(
            MemoriesRoutes.CasesPath(tenantId), new CreateCaseInput(tenantId, name, null), MemoriesJsonContext.Options, cancellationToken);
        string content = await response.Content.ReadAsStringAsync(cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        return JsonSerializer.Deserialize<Case>(content, MemoriesJsonContext.Options).ShouldNotBeNull();
    }

    private static async Task<HashEntry[]> ReadProjectedCaseAsync(
        IDatabase redis, string key, CancellationToken cancellationToken)
    {
        while (true)
        {
            HashEntry[] fields = await redis.HashGetAllAsync(key).WaitAsync(cancellationToken);
            if (fields.Length != 0)
            {
                return fields;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
        }
    }

    private static async Task ShouldDenyAsync(
        HttpResponseMessage response, string allowedCase, string restrictedCase, CancellationToken cancellationToken)
    {
        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, body);
        body.ShouldContain("TENANT_FORBIDDEN");
        body.ShouldNotContain(allowedCase);
        body.ShouldNotContain(restrictedCase);
    }
}
