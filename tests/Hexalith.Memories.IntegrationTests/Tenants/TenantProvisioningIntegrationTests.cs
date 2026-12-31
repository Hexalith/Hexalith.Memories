// <copyright file="TenantProvisioningIntegrationTests.cs" company="ITANEO">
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
using Hexalith.Memories.Server.Authentication.Durable;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Serialization;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Workflows;

using NFalkorDB;

using NRedisStack.RedisStackCommands;

using Shouldly;

using StackExchange.Redis;

[Collection("AspireIngestionPipeline")]
[Trait("Category", "Integration")]
public sealed class TenantProvisioningIntegrationTests(AspireIngestionPipelineFixture fixture)
{
    private TenantProvisioningWorkflowInput Bind(TenantProvisioningWorkflowInput input)
    {
        var evidence = input.InitiationEvidence.ShouldNotBeNull();
        var binding = new WorkflowBinding(input.TenantId, evidence.InitiatingPrincipal,
            Operator: evidence.Identity, Revision: evidence.OperatorArtifactRevision);
        return input with { WorkflowAuthority = binding.Seal(fixture.WorkflowKeys,
            nameof(TenantProvisioningWorkflow), input.WorkflowInstanceId.ShouldNotBeNull()) };
    }

    [Fact]
    public async Task GrantAmendmentDispatch_VerifiesExactRetriesAndPreservesTheOtherTenant()
    {
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(3));
        CancellationToken ct = deadline.Token;
        const string app = AspireIngestionPipelineFixture.ProvisioningGrantAppId;
        string tenant = $"tenant-{Guid.NewGuid():N}";
        string other = $"tenant-{Guid.NewGuid():N}";
        // Modern POST normalizes missing grants to []. Replay a pre-grant workflow input instead.
        string instanceId = $"provision-{tenant}-legacy";
        const string creator = "integration-test-provisioning-operator";
        var legacy = new TenantProvisioningWorkflowInput(tenant, "Legacy", 384,
            new ProvisioningInitiationEvidence($"system:{creator}", 1, OperatorLifecycleOperation.TenantProvisioning, tenant)
            {
                Identity = new(AspireIngestionPipelineFixture.ServerDevIssuer, creator),
            })
        {
            WorkflowInstanceId = instanceId,
        };
        using HttpClient dapr = fixture.CreateDaprSidecarClient(fixture.DaprSidecarHttpEndpoint);
        using HttpResponseMessage start = await dapr.PostAsJsonAsync(
            $"/v1.0/workflows/dapr/{nameof(TenantProvisioningWorkflow)}/start?instanceID={instanceId}", Bind(legacy), ct);
        start.StatusCode.ShouldBe(HttpStatusCode.Accepted, await start.Content.ReadAsStringAsync(ct));
        while ((await fixture.GetTenantRegistryEntryAsync(tenant, ct))?.Tenant.Status != TenantStatus.Active)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250), ct);
        }

        await ProvisionAndReadResultAsync(other, TenantStatus.Active, ct, [app]);
        string bearer = AspireIngestionPipelineFixture.MintGrantOperatorBearer();
        TenantGrantAmendmentInput add = new("amend-1", 0, [app], []);
        TenantGrantAmendmentInput remove = new("amend-2", 1, [], [app]);

        await PatchAsync(tenant, AspireIngestionPipelineFixture.MintProvisioningOperatorBearer(), add, HttpStatusCode.Forbidden);
        await PatchAsync(other, AspireIngestionPipelineFixture.MintGrantOperatorBearer(other),
            remove with { ExpectedRevision = 0 }, HttpStatusCode.Forbidden);
        await PatchAsync(tenant, bearer, add with { Add = ["*"] }, HttpStatusCode.BadRequest);
        await PatchAsync(tenant, bearer, add with { Remove = ["unknown"] }, HttpStatusCode.BadRequest);
        (await fixture.GetTenantRegistryEntryAsync(tenant, ct)).ShouldNotBeNull().MaterializedGrantAppIds.ShouldBeNull();

        await PatchAsync(tenant, bearer, add, HttpStatusCode.OK);
        await PatchAsync(tenant, bearer, add, HttpStatusCode.OK);
        TenantRegistryEntry granted = (await fixture.GetTenantRegistryEntryAsync(tenant, ct)).ShouldNotBeNull();
        granted.MaterializedGrantAppIds.ShouldBe([app]);
        granted.LatestGrantAmendment.ShouldNotBeNull().Revision.ShouldBe(1);
        granted.LatestGrantAmendment.Amendment.InitiatingPrincipal.ShouldBe("system:integration-test-grant-operator");
        await PatchAsync(tenant, bearer, remove, HttpStatusCode.OK);
        await PatchAsync(tenant, bearer, add, HttpStatusCode.Conflict);
        await PatchAsync(tenant, bearer, add with { ExpectedRevision = 2 }, HttpStatusCode.Conflict);

        TenantRegistryEntry revoked = (await fixture.GetTenantRegistryEntryAsync(tenant, ct)).ShouldNotBeNull();
        revoked.GrantAppIds.ShouldBeNull();
        revoked.MaterializedGrantAppIds.ShouldNotBeNull().ShouldBeEmpty();
        revoked.LatestGrantAmendment.ShouldNotBeNull().Revision.ShouldBe(2);
        revoked.InitiatingPrincipal.ShouldBe("system:integration-test-provisioning-operator");
        TenantRegistryEntry control = (await fixture.GetTenantRegistryEntryAsync(other, ct)).ShouldNotBeNull();
        control.GrantAppIds.ShouldBe([app]);
        control.MaterializedGrantAppIds.ShouldBe([app]);
        control.LatestGrantAmendment.ShouldBeNull();

        async Task PatchAsync(string subject, string token, TenantGrantAmendmentInput change, HttpStatusCode expected)
        {
            using var request = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/tenants/{subject}/grant")
            {
                Content = JsonContent.Create(change, options: MemoriesJsonContext.Options),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using HttpResponseMessage response = await fixture.MemoriesClient.SendAsync(request, ct);
            string body = await response.Content.ReadAsStringAsync(ct);
            response.StatusCode.ShouldBe(expected, body);
            body.ShouldNotContain(app);
            if (expected == HttpStatusCode.OK)
            {
                JsonSerializer.Deserialize<TenantGrantAmendmentResult>(body, MemoriesJsonContext.Options)
                    .ShouldNotBeNull().Revision.ShouldBe(change.ExpectedRevision + 1);
            }
            else if (expected == HttpStatusCode.Conflict)
            {
                response.Headers.GetValues("X-Grant-Revision").ShouldHaveSingleItem().ShouldBe("2");
            }
            else
            {
                response.Headers.Contains("X-Grant-Revision").ShouldBeFalse();
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProvisioningWithInitiatingBearer_PreservesExistingGraphAndCompensatesIndexes(bool seedNonemptyGraph)
    {
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(2));
        CancellationToken ct = deadline.Token;
        string tenantId = $"tenant-{Guid.NewGuid():N}";
        IDatabase graphDb = fixture.FalkorDbConnection.GetDatabase();
        FalkorDB falkor = new(graphDb);
        const string marker = "existing-graph-data";
        if (seedNonemptyGraph)
        {
            _ = await falkor.SelectGraph(tenantId).QueryAsync(
                "CREATE (:ProvisioningVerificationCanary {marker: $marker}) RETURN 1",
                new Dictionary<string, object> { ["marker"] = marker }).WaitAsync(ct);
        }

        TenantStatus expectedStatus = seedNonemptyGraph ? TenantStatus.Failed : TenantStatus.Active;
        string controlTenant = $"tenant-{Guid.NewGuid():N}";
        IReadOnlyList<string> controlGrant = seedNonemptyGraph ? [AspireIngestionPipelineFixture.ProvisioningGrantAppId] : [];
        await ProvisionAndReadResultAsync(controlTenant, TenantStatus.Active, ct, controlGrant);
        TenantProvisioningResult result = await ProvisionAndReadResultAsync(
            tenantId, expectedStatus, ct, [AspireIngestionPipelineFixture.ProvisioningGrantAppId]);

        TenantRegistryEntry control = (await fixture.GetTenantRegistryEntryAsync(controlTenant, ct)).ShouldNotBeNull();
        control.Tenant.Status.ShouldBe(TenantStatus.Active);
        control.GrantAppIds.ShouldBe(controlGrant);
        control.MaterializedGrantAppIds.ShouldBe(controlGrant);

        await AssertIndexPresenceAsync(tenantId, expected: !seedNonemptyGraph, ct);
        (await graphDb.KeyExistsAsync(tenantId)).ShouldBeTrue();
        ResultSet graph = await falkor.SelectGraph(tenantId).QueryAsync("MATCH (n) RETURN count(n) AS count").WaitAsync(ct);
        graph.Single().GetValue<long>("count").ShouldBe(seedNonemptyGraph ? 1 : 0);

        if (seedNonemptyGraph)
        {
            ResultSet canary = await falkor.SelectGraph(tenantId).QueryAsync(
                "MATCH (n:ProvisioningVerificationCanary) RETURN n.marker AS marker").WaitAsync(ct);
            canary.Single().GetValue<string>("marker").ShouldBe(marker);
            result.Message.ShouldContain("The existing FalkorDB graph contains data.");
            result.CompensatedAxes.ShouldNotBeNull().ShouldBe(["syntactic", "semantic"]);
        }
    }

    [Fact]
    public async Task VerificationRejectsExistingSyntacticDocument_CompensatesAllAxesAndPreservesDocument()
    {
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(2));
        CancellationToken ct = deadline.Token;
        string tenantId = $"tenant-{Guid.NewGuid():N}";
        string syntacticIndex = IndexSchemaDefinitions.GetSyntacticIndexName(tenantId);
        string canaryKey = IndexSchemaDefinitions.BuildSyntacticKey(tenantId, "provisioning-canary");
        const string marker = "existing-redis-document";
        IDatabase redis = fixture.RedisConnection.GetDatabase();
        _ = redis.FT().Create(syntacticIndex, IndexSchemaDefinitions.CreateSyntacticParams(tenantId), IndexSchemaDefinitions.CreateSyntacticSchema());
        await redis.HashSetAsync(canaryKey, "content", marker).WaitAsync(ct);

        while (true)
        {
            RedisResult info = await redis.ExecuteAsync("FT.INFO", syntacticIndex).WaitAsync(ct);
            if (IndexSchemaDefinitions.TryGetDocumentCount(info, out int documentCount) && documentCount == 1)
            {
                break;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), ct);
        }

        int logStart = fixture.LogEntryCount;
        TenantProvisioningResult result = await ProvisionAndReadResultAsync(
            tenantId, TenantStatus.Failed, ct, [AspireIngestionPipelineFixture.ProvisioningGrantAppId]);

        result.Message.ShouldContain($"verification failed: RediSearch index '{syntacticIndex}' is not empty (contains 1 documents)");
        result.CompensatedAxes.ShouldNotBeNull().ShouldBe(["syntactic", "semantic", "graph"]);
        await AssertIndexPresenceAsync(tenantId, expected: false, ct);
        (await redis.HashGetAsync(canaryKey, "content").WaitAsync(ct)).ToString().ShouldBe(marker);
        FalkorDB falkor = new(fixture.FalkorDbConnection.GetDatabase());
        ResultSet graph = await falkor.SelectGraph(tenantId)
            .ReadOnlyQueryAsync("MATCH (n) RETURN count(n) AS count").WaitAsync(ct);
        graph.Single().GetValue<long>("count").ShouldBe(0L);

        bool graphCompensated = false;
        for (int attempt = 0; attempt < 50 && !graphCompensated; attempt++)
        {
            graphCompensated = fixture.GetLogEntriesSince(logStart).Any(entry =>
                entry.Category == "Hexalith.Memories.AppHost.Resources.memories"
                && entry.Message.Contains("FalkorDB graph deleted for tenant", StringComparison.Ordinal)
                && entry.Message.Contains(tenantId, StringComparison.Ordinal));
            if (!graphCompensated)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100), ct);
            }
        }

        graphCompensated.ShouldBeTrue("the graph compensation activity should complete its FalkorDB query");
    }

    [Theory]
    [InlineData("unknown-app")]
    [InlineData("noncanonical")]
    [InlineData("wrong-revision")]
    [InlineData("wrong-operator")]
    public async Task DirectStart_RefusesUnverifiedGrantBeforeRegistrationOrBackendWork(string scenario)
    {
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(2));
        CancellationToken ct = deadline.Token;
        const string subject = "integration-test-provisioning-operator";
        const string appId = AspireIngestionPipelineFixture.ProvisioningGrantAppId;
        const string unknownApp = "unlisted-integration-workload";
        string tenantId = $"tenant-{Guid.NewGuid():N}";
        string instanceId = $"provision-{tenantId}-direct";
        var evidence = new ProvisioningInitiationEvidence(
            scenario == "wrong-operator" ? "system:other-operator" : $"system:{subject}",
            scenario == "wrong-revision" ? 2 : 1,
            OperatorLifecycleOperation.TenantProvisioning, tenantId)
        {
            Identity = new(AspireIngestionPipelineFixture.ServerDevIssuer, subject),
        };
        var input = new TenantProvisioningWorkflowInput(tenantId, "Direct-start canary", 384, evidence)
        {
            WorkflowInstanceId = instanceId,
            GrantAppIds = scenario switch
            {
                "unknown-app" => [unknownApp],
                "noncanonical" => [appId, appId],
                _ => [appId],
            },
        };

        using HttpClient dapr = fixture.CreateDaprSidecarClient(fixture.DaprSidecarHttpEndpoint);
        using HttpResponseMessage started = await dapr.PostAsJsonAsync(
            $"/v1.0/workflows/dapr/{nameof(TenantProvisioningWorkflow)}/start?instanceID={instanceId}", Bind(input), ct);
        started.StatusCode.ShouldBe(HttpStatusCode.Accepted, await started.Content.ReadAsStringAsync(ct));

        TenantProvisioningResult? rejected = null;
        while (true)
        {
            using HttpResponseMessage response = await dapr.GetAsync($"/v1.0/workflows/dapr/{instanceId}", ct);
            if (response.IsSuccessStatusCode)
            {
                JsonElement state = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
                string runtimeStatus = state.GetProperty("runtimeStatus").GetString().ShouldNotBeNull();
                if (runtimeStatus == "FAILED" && scenario is "wrong-revision" or "wrong-operator")
                {
                    state.ToString().ShouldContain("Workflow authority unavailable.");
                    break;
                }

                runtimeStatus.ShouldNotBe("FAILED", state.ToString());
                runtimeStatus.ShouldNotBe("TERMINATED", state.ToString());
                if (runtimeStatus == "COMPLETED")
                {
                    string output = state.GetProperty("properties").GetProperty("dapr.workflow.output").GetString().ShouldNotBeNull();
                    output.ShouldNotContain(unknownApp);
                    output.ShouldNotContain(appId);
                    rejected = JsonSerializer.Deserialize<TenantProvisioningResult>(output, MemoriesJsonContext.Options)
                        .ShouldNotBeNull();
                    break;
                }
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), ct);
        }

        if (scenario is "wrong-revision" or "wrong-operator")
        {
            rejected.ShouldBeNull();
        }
        else
        {
            rejected.ShouldNotBeNull().Status.ShouldBe(TenantStatus.Failed);
            rejected.ErrorCode.ShouldBe("OPERATOR_FORBIDDEN");
        }
        (await fixture.GetTenantRegistryEntryAsync(tenantId, ct)).ShouldBeNull();
        await AssertIndexPresenceAsync(tenantId, expected: false, ct);
        (await fixture.FalkorDbConnection.GetDatabase().KeyExistsAsync(tenantId).WaitAsync(ct)).ShouldBeFalse();

        // The authorized start can still claim the same identifier in EventStore.
        await ProvisionAndReadResultAsync(tenantId, TenantStatus.Active, ct, [appId]);
    }

    [Fact]
    public async Task UnresolvedMutation_DispatchesReconciliationThroughDapr()
    {
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(2));
        CancellationToken ct = deadline.Token;
        string tenantId = $"tenant-{Guid.NewGuid():N}";
        string instanceId = $"provision-{tenantId}-reconcile";
        string token = Guid.NewGuid().ToString("N");
        const string principal = "system:integration-test-provisioning-operator";
        var evidence = new ProvisioningInitiationEvidence(principal, 1, OperatorLifecycleOperation.TenantProvisioning, tenantId)
        {
            Identity = new(AspireIngestionPipelineFixture.ServerDevIssuer, "integration-test-provisioning-operator"),
        };
        var input = new TenantProvisioningWorkflowInput(tenantId, "Reconciliation canary", 384, evidence)
        {
            WorkflowInstanceId = instanceId,
        };
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var entry = new TenantRegistryEntry(new TenantInfo(tenantId, input.DisplayName, TenantStatus.Provisioning, now),
            instanceId, now, principal, evidence.OperatorArtifactRevision)
        {
            AllowProvisioningRetry = false,
            InitiatingIdentityFingerprint = evidence.IdentityFingerprint,
            ProvisioningAttemptId = instanceId,
            ProvisioningMutationToken = token,
        };

        // Seed the durable state left by an interrupted delivery. The actual workflow performs the recovery.
        using HttpClient dapr = fixture.CreateDaprSidecarClient(fixture.DaprSidecarHttpEndpoint);
        using HttpResponseMessage seeded = await dapr.PostAsJsonAsync(
            "/v1.0/state/statestore", new[] { new { key = $"tenant-registry-{tenantId}", value = PersistenceModelMapper.ToStored(entry) } }, ct);
        seeded.StatusCode.ShouldBe(HttpStatusCode.NoContent, await seeded.Content.ReadAsStringAsync(ct));
        string workflowUrl = $"/v1.0/workflows/dapr/{instanceId}";
        using HttpResponseMessage started = await dapr.PostAsJsonAsync(
            $"/v1.0/workflows/dapr/{nameof(TenantProvisioningWorkflow)}/start?instanceID={instanceId}", Bind(input), ct);
        started.StatusCode.ShouldBe(HttpStatusCode.Accepted, await started.Content.ReadAsStringAsync(ct));

        string expectedMarker = $"AwaitingMutationReconciliation:Failed:1:{token}";
        await WaitForStateAsync(state =>
            state.TryGetProperty("properties", out JsonElement properties)
                && properties.TryGetProperty("dapr.workflow.custom_status", out JsonElement customStatus)
                && customStatus.GetString() is { Length: > 0 } serializedStatus
                && JsonSerializer.Deserialize<string>(serializedStatus) == expectedMarker);
        string stateUrl = $"/v1.0/state/statestore/tenant-registry-{tenantId}?consistency=strong";
        StoredTenantRegistryEntry pending = (await dapr.GetFromJsonAsync<StoredTenantRegistryEntry>(
            stateUrl, MemoriesPersistenceJsonContext.Options, ct)).ShouldNotBeNull();
        pending.ProvisioningTerminalSeal.ShouldBe(TenantStatus.Failed);
        pending.ProvisioningMutationToken.ShouldBe(token);

        using HttpResponseMessage raised = await dapr.PostAsJsonAsync(
            $"{workflowUrl}/raiseEvent/ReconcileTenantProvisioningMutation", expectedMarker, ct);
        raised.StatusCode.ShouldBe(HttpStatusCode.Accepted, await raised.Content.ReadAsStringAsync(ct));

        await WaitForStateAsync(state => state.TryGetProperty("runtimeStatus", out JsonElement status) && status.GetString() == "COMPLETED");
        StoredTenantRegistryEntry reconciled = (await dapr.GetFromJsonAsync<StoredTenantRegistryEntry>(
            stateUrl, MemoriesPersistenceJsonContext.Options, ct)).ShouldNotBeNull();
        reconciled.Tenant.Status.ShouldBe(TenantStatus.Failed);
        reconciled.ProvisioningAttemptId.ShouldBe(instanceId);
        reconciled.ProvisioningMutationToken.ShouldBeNull();
        await AssertIndexPresenceAsync(tenantId, expected: false, ct);

        async Task WaitForStateAsync(Func<JsonElement, bool> predicate)
        {
            while (true)
            {
                using HttpResponseMessage response = await dapr.GetAsync(workflowUrl, ct);
                if (response.IsSuccessStatusCode)
                {
                    JsonElement state = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
                    if (predicate(state))
                    {
                        return;
                    }

                    if (state.TryGetProperty("runtimeStatus", out JsonElement status))
                    {
                        status.GetString().ShouldNotBe("FAILED", state.ToString());
                        status.GetString().ShouldNotBe("TERMINATED", state.ToString());
                    }
                }

                await Task.Delay(TimeSpan.FromMilliseconds(250), ct);
            }
        }
    }

    private async Task<TenantProvisioningResult> ProvisionAndReadResultAsync(
        string tenantId, TenantStatus expectedStatus, CancellationToken ct, IReadOnlyList<string> grantAppIds)
    {
        string bearer = AspireIngestionPipelineFixture.MintProvisioningOperatorBearer();
        using var start = new HttpRequestMessage(HttpMethod.Post, MemoriesRoutes.Tenants)
        {
            Content = JsonContent.Create(
                new TenantProvisioningInput(tenantId, "Provisioning canary") { GrantAppIds = grantAppIds },
                options: MemoriesJsonContext.Options),
        };
        start.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        using HttpResponseMessage accepted = await fixture.MemoriesClient.SendAsync(start, ct);
        accepted.StatusCode.ShouldBe(HttpStatusCode.Accepted, await accepted.Content.ReadAsStringAsync(ct));
        Uri statusLocation = accepted.Headers.Location.ShouldNotBeNull();
        string instanceId = statusLocation.OriginalString.Split('/')[^1];

        while (true)
        {
            using var poll = new HttpRequestMessage(HttpMethod.Get, statusLocation);
            poll.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            using HttpResponseMessage response = await fixture.MemoriesClient.SendAsync(poll, ct);
            if (response.IsSuccessStatusCode)
            {
                JsonElement status = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
                if (status.GetProperty("isWorkflowCompleted").GetBoolean())
                {
                    status.GetProperty("workflowName").GetString().ShouldBe("TenantProvisioningWorkflow");
                    status.GetProperty("provisioningStatus").GetString().ShouldBe(expectedStatus.ToString().ToLowerInvariant());
                    status.TryGetProperty("grantAppIds", out _).ShouldBeFalse();
                    status.ToString().ShouldNotContain(AspireIngestionPipelineFixture.ProvisioningGrantAppId);
                    break;
                }
            }
            else
            {
                response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, await response.Content.ReadAsStringAsync(ct));
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), ct);
        }

        TenantRegistryEntry? entry = await fixture.GetTenantRegistryEntryAsync(tenantId, ct);
        entry.ShouldNotBeNull();
        entry.Tenant.Status.ShouldBe(expectedStatus);
        entry.ProvisioningAttemptId.ShouldBe(instanceId);
        entry.WorkflowInstanceId.ShouldBeNull();
        entry.InitiatingPrincipal.ShouldStartWith("system:");
        entry.OperatorArtifactRevision.ShouldNotBeNull().ShouldBeGreaterThan(0L);
        entry.GrantAppIds.ShouldBe(grantAppIds);
        entry.MaterializedGrantAppIds.ShouldBe(expectedStatus == TenantStatus.Active ? grantAppIds : null);

        using HttpClient daprClient = AspireIngestionPipelineFixture.CreateDaprSidecarClient(
            fixture.DaprSidecarHttpEndpoint, fixture.DaprApiToken);
        JsonElement state = await daprClient.GetFromJsonAsync<JsonElement>(
            $"/v1.0/workflows/dapr/{Uri.EscapeDataString(instanceId)}", ct);
        string output = state.GetProperty("properties").GetProperty("dapr.workflow.output").GetString().ShouldNotBeNull();
        TenantProvisioningResult result = JsonSerializer.Deserialize<TenantProvisioningResult>(output, MemoriesJsonContext.Options)
            .ShouldNotBeNull();
        result.TenantId.ShouldBe(tenantId);
        result.Status.ShouldBe(expectedStatus);
        return result;
    }

    private async Task AssertIndexPresenceAsync(string tenantId, bool expected, CancellationToken ct)
    {
        IDatabase redis = fixture.RedisConnection.GetDatabase();
        string[] indexes = (string[])(await redis.ExecuteAsync("FT._LIST").WaitAsync(ct))!;
        string[] tenantIndexes =
        [
            IndexSchemaDefinitions.GetSyntacticIndexName(tenantId),
            IndexSchemaDefinitions.GetSemanticIndexName(tenantId),
            IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(tenantId),
        ];
        foreach (string index in tenantIndexes)
        {
            indexes.Contains(index, StringComparer.Ordinal).ShouldBe(expected, index);
        }
    }
}
