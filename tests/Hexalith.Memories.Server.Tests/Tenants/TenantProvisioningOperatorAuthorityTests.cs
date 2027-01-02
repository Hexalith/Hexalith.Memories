// <copyright file="TenantProvisioningOperatorAuthorityTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Tenants;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Claims;
using System.Text;

using Dapr;
using Dapr.Client;
using Dapr.Common.Serialization;
using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;
using Dapr.Workflow.Abstractions;
using Dapr.Workflow.Worker;

using Grpc.Core;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Results;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Serialization;
using Hexalith.Memories.Server.Telemetry;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Tests.Authentication;
using Hexalith.Memories.Server.Tests.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Tests.Telemetry.Infrastructure;
using Hexalith.Memories.Server.Workflows;
using Hexalith.Memories.Telemetry;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

/// <summary>Exercises the tenant provisioning ingress and startup boundaries without external services.</summary>
[Collection(TelemetryTestCollection.Name)]
[Trait("Category", "Unit")]
public sealed class TenantProvisioningOperatorAuthorityTests : IClassFixture<TenantProvisioningOperatorAuthorityFixture>, IDisposable
{
    private const string AuthorizedSubject = "provisioning-operator";
    private const string TenantId = "victim-tenant";
    private const string RejectedTenant = "__rejected__";
    private const string SecretMarker = "fixture-secret-value";
    private const long ArtifactRevision = 42;

    private readonly TelemetryWebAppFactory _factory;
    private readonly IDaprWorkflowClient _workflowClient;
    private readonly IMemoriesCommandStore _commandStore;
    private readonly MutableTestTimeProvider _timeProvider;
    private readonly WebApplicationFactory<Program> _defaultHost;
    private readonly ConcurrentQueue<Activity> _activities = new();
    private readonly ActivityListener _listener;

    /// <summary>Starts a listener on the shared Memories tenant lifecycle activity source.</summary>
    /// <param name="fixture">Shared default test host fixture.</param>
    public TenantProvisioningOperatorAuthorityTests(TenantProvisioningOperatorAuthorityFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        fixture.Reset();
        _factory = fixture.Factory;
        _workflowClient = fixture.WorkflowClient;
        _commandStore = fixture.CommandStore;
        _timeProvider = fixture.TimeProvider;
        _defaultHost = fixture.DefaultHost;

        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == MemoriesActivitySource.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = _activities.Enqueue,
        };
        ActivitySource.AddActivityListener(_listener);
    }

    /// <summary>Sets independent privileges for authenticated lifecycle callers.</summary>
    internal static void ConfigureLifecycleOperators(DaprClient dapr)
        => SetArtifactJson(dapr, OperatorIdentityArtifactJson.Serialize(CreateArtifact(DateTimeOffset.UtcNow,
            [
                new(ServerTestBearerToken.Issuer, "deleter", "system:deleter", true, [OperatorLifecycleOperation.TenantDeletion]),
                new(ServerTestBearerToken.Issuer, "second", "system:second", true, [OperatorLifecycleOperation.TenantDeletion]),
                new(ServerTestBearerToken.Issuer, "verifier", "system:verifier", true, [OperatorLifecycleOperation.TenantVerification]),
            ])));

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task Lifecycle_ExpiredDuringRegistryReadStopsBeforeCommitOrProbe(bool delete, bool exists)
    {
        ConfigureLifecycleOperators(_factory.DaprClient);
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        _factory.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", $"tenant-registry-{TenantId}",
            cancellationToken: Arg.Any<CancellationToken>()).Returns(_ =>
            {
                clock.Advance(TimeSpan.FromSeconds(60));
                return exists ? new StoredTenantRegistryEntry(new(TenantId, "Test", TenantStatus.Active, clock.GetUtcNow()), null) : null;
            });
        _timeProvider.Set(clock);
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, delete ? "deleter" : "verifier", []);
        CancellationToken ct = TestContext.Current.CancellationToken;
        using HttpResponseMessage response = delete
            ? await client.DeleteAsync($"/api/v1/tenants/{TenantId}", ct)
            : await client.PostAsync($"/api/v1/tenants/{TenantId}/verify", null, ct);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync(ct)).ShouldContain("OPERATOR_AUTHORITY_UNAVAILABLE");
        if (delete)
        {
            AccessTelemetryEvent audit = _factory.AuditLogs.AccessTelemetryCaptures
                .Select(capture => capture.AuditEvent).OfType<AccessTelemetryEvent>().ShouldHaveSingleItem();
            audit.EventId.ShouldBe(7515);
            audit.TenantId.ShouldBe(RejectedTenant);
            audit.ErrorCode.ShouldBe("OPERATOR_AUTHORITY_UNAVAILABLE");
        }

        _factory.RedisDatabase.ReceivedCalls().ShouldBeEmpty();
        _factory.FalkorDbDatabase.ReceivedCalls().ShouldBeEmpty();
        _workflowClient.ReceivedCalls().ShouldBeEmpty();
        _commandStore.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task Lifecycle_DistinguishesMalformedCallerFromInvalidArtifact(bool delete, bool caller)
    {
        SetArtifactJson(_factory.DaprClient, OperatorIdentityArtifactJson.Serialize(CreateArtifact(
            DateTimeOffset.UtcNow, [ProvisioningOperator(AuthorizedSubject) with { CanonicalPrincipal = "system:*" }])));
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, caller ? "*" : AuthorizedSubject, []);
        CancellationToken ct = TestContext.Current.CancellationToken;
        using HttpResponseMessage response = delete
            ? await client.DeleteAsync($"/api/v1/tenants/{TenantId}", ct)
            : await client.PostAsync($"/api/v1/tenants/{TenantId}/verify", null, ct);

        response.StatusCode.ShouldBe(caller ? HttpStatusCode.Forbidden : HttpStatusCode.ServiceUnavailable);
        string body = await response.Content.ReadAsStringAsync(ct);
        body.ShouldContain(caller ? "OPERATOR_FORBIDDEN" : "OPERATOR_AUTHORITY_UNAVAILABLE");
        body.ShouldNotContain(TenantId);
        body.ShouldNotContain(AuthorizedSubject);
        if (delete)
        {
            AccessTelemetryEvent audit = _factory.AuditLogs.AccessTelemetryCaptures
                .Select(capture => capture.AuditEvent).OfType<AccessTelemetryEvent>().ShouldHaveSingleItem();
            audit.EventId.ShouldBe(7515);
            audit.TenantId.ShouldBe(RejectedTenant);
            audit.ErrorCode.ShouldBe(caller ? "OPERATOR_FORBIDDEN" : "OPERATOR_AUTHORITY_UNAVAILABLE");
        }

        _factory.RedisDatabase.ReceivedCalls().ShouldBeEmpty();
        _factory.FalkorDbDatabase.ReceivedCalls().ShouldBeEmpty();
        _workflowClient.ReceivedCalls().ShouldBeEmpty();
        _commandStore.ReceivedCalls().ShouldBeEmpty();
        _factory.DaprClient.ReceivedCalls().ShouldNotContain(call =>
            call.GetMethodInfo().Name.StartsWith("GetState", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Delete_ExpiredAfterTenantTagSet_RevertsAuditTenantTagToRejected()
    {
        ConfigureLifecycleOperators(_factory.DaprClient);
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        _factory.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", $"tenant-registry-{TenantId}",
            cancellationToken: Arg.Any<CancellationToken>()).Returns(
                new StoredTenantRegistryEntry(new(TenantId, "Test", TenantStatus.Deleting, clock.GetUtcNow()), $"delete-{TenantId}-1")
                {
                    DeletionEvidence = DeletionEvidence(TenantId),
                });
        _workflowClient.GetWorkflowStateAsync($"delete-{TenantId}-1")
            .Returns(_ =>
            {
                clock.Advance(TimeSpan.FromSeconds(60));
                return Task.FromResult<WorkflowState>(null!);
            });
        _timeProvider.Set(clock);
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, "deleter", []);
        CancellationToken ct = TestContext.Current.CancellationToken;
        using HttpResponseMessage response = await client.DeleteAsync($"/api/v1/tenants/{TenantId}", ct);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync(ct)).ShouldContain("OPERATOR_AUTHORITY_UNAVAILABLE");
        AccessTelemetryEvent audit = _factory.AuditLogs.AccessTelemetryCaptures
            .Select(capture => capture.AuditEvent).OfType<AccessTelemetryEvent>().ShouldHaveSingleItem();
        audit.EventId.ShouldBe(7515);
        audit.TenantId.ShouldBe(RejectedTenant);
        audit.ErrorCode.ShouldBe("OPERATOR_AUTHORITY_UNAVAILABLE");
    }

    [Fact]
    public async Task Verification_DeadlineRpcCancelled_ReturnsOperatorAuthorityUnavailable()
    {
        ConfigureLifecycleOperators(_factory.DaprClient);
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        _factory.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", $"tenant-registry-{TenantId}",
            cancellationToken: Arg.Any<CancellationToken>()).Returns<StoredTenantRegistryEntry?>(_ =>
            {
                clock.Advance(TimeSpan.FromSeconds(60));
                throw new DaprException("Canceled", new RpcException(new Status(StatusCode.Cancelled, "deadline")));
            });
        _timeProvider.Set(clock);
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, "verifier", []);
        CancellationToken ct = TestContext.Current.CancellationToken;
        using HttpResponseMessage response = await client.PostAsync($"/api/v1/tenants/{TenantId}/verify", null, ct);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync(ct)).ShouldContain("OPERATOR_AUTHORITY_UNAVAILABLE");
        _factory.RedisDatabase.ReceivedCalls().ShouldBeEmpty();
        _factory.FalkorDbDatabase.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task Verification_ExpiryDuringEnumerationCancelsBackendProbes()
    {
        ConfigureLifecycleOperators(_factory.DaprClient);
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        _factory.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", $"tenant-registry-{TenantId}",
            cancellationToken: Arg.Any<CancellationToken>()).Returns(
                new StoredTenantRegistryEntry(new(TenantId, "Test", TenantStatus.Active, clock.GetUtcNow()), null));
        _factory.DaprClient.GetStateAsync<List<string>?>("statestore", "tenant-registry-index",
            cancellationToken: Arg.Any<CancellationToken>()).Returns(_ =>
            {
                clock.Advance(TimeSpan.FromSeconds(60));
                return new List<string>();
            });
        _timeProvider.Set(clock);
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, "verifier", []);
        CancellationToken ct = TestContext.Current.CancellationToken;
        using HttpResponseMessage response = await client.PostAsync($"/api/v1/tenants/{TenantId}/verify", null, ct);

        _factory.RedisDatabase.ReceivedCalls().ShouldBeEmpty();
        _factory.FalkorDbDatabase.ReceivedCalls().ShouldBeEmpty();
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync(ct)).ShouldContain("OPERATOR_AUTHORITY_UNAVAILABLE");
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("tenant")]
    [InlineData("principal")]
    [InlineData("identity")]
    [InlineData("instance")]
    [InlineData("bound-owner")]
    public async Task DeleteTenant_RejectsConflictingClaimBeforeWorkflowLookup(string scenario)
    {
        ConfigureLifecycleOperators(_factory.DaprClient);
        TenantDeletionEvidence original = DeletionEvidence(TenantId);
        string owner = scenario == "instance" ? "delete-victim-tenant-other-1" : $"delete-{TenantId}-1";
        StoredTenantRegistryEntry current = new(new(TenantId, "A tenant", TenantStatus.Deleting, DateTimeOffset.UtcNow), owner)
        {
            ProvisioningAttemptId = scenario == "bound-owner" ? "provision-victim-tenant-1" : null,
            DeletionWorkflowInstanceId = scenario == "bound-owner" ? $"delete-{TenantId}-other" : null,
            DeletionEvidence = scenario switch
            {
                "missing" => null,
                "tenant" => original with { BoundTenantId = "other" },
                "principal" => original with { InitiatingPrincipal = "system:another" },
                "identity" => original with { IdentityFingerprint = new string('C', 64) },
                _ => original,
            },
        };
        _factory.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", $"tenant-registry-{TenantId}",
            cancellationToken: Arg.Any<CancellationToken>()).Returns(current);
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, "deleter", []);
        CancellationToken ct = TestContext.Current.CancellationToken;
        using HttpResponseMessage response = await client.DeleteAsync($"/api/v1/tenants/{TenantId}", ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.Location.ShouldBeNull();
        string body = await response.Content.ReadAsStringAsync(ct);
        body.ShouldContain("OPERATOR_FORBIDDEN");
        body.ShouldNotContain(TenantId);
        AccessTelemetryEvent audit = _factory.AuditLogs.AccessTelemetryCaptures
            .Select(capture => capture.AuditEvent).OfType<AccessTelemetryEvent>().ShouldHaveSingleItem();
        audit.EventId.ShouldBe(7515);
        audit.TenantId.ShouldBe(RejectedTenant);
        audit.ErrorCode.ShouldBe("OPERATOR_FORBIDDEN");
        _workflowClient.ReceivedCalls().ShouldBeEmpty();
        _commandStore.ReceivedCalls().ShouldBeEmpty();
        _factory.DaprClient.ReceivedCalls().ShouldNotContain(call =>
            call.GetMethodInfo().Name.StartsWith("TrySaveState", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(true, "deleter", true)]
    [InlineData(false, "verifier", true)]
    [InlineData(true, "tenant-user", true)]
    [InlineData(false, "tenant-user", true)]
    [InlineData(true, "verifier", false)]
    [InlineData(false, "deleter", false)]
    public async Task Lifecycle_RequiresExactOperatorPrivilegeBeforeDependencies(bool delete, string subject, bool tenantClaim)
    {
        ConfigureLifecycleOperators(_factory.DaprClient);
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, subject, tenantClaim ? [TenantId] : []);
        CancellationToken ct = TestContext.Current.CancellationToken;
        using HttpResponseMessage response = delete
            ? await client.DeleteAsync($"/api/v1/tenants/{TenantId}", ct)
            : await client.PostAsync($"/api/v1/tenants/{TenantId}/verify", null, ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        string body = await response.Content.ReadAsStringAsync(ct);
        body.ShouldContain("OPERATOR_FORBIDDEN");
        body.ShouldNotContain(TenantId);
        body.ShouldNotContain(subject);
        _factory.RedisDatabase.ReceivedCalls().ShouldBeEmpty();
        _factory.FalkorDbDatabase.ReceivedCalls().ShouldBeEmpty();
        _workflowClient.ReceivedCalls().ShouldBeEmpty();
        _commandStore.ReceivedCalls().ShouldBeEmpty();
        _factory.DaprClient.ReceivedCalls().ShouldNotContain(call =>
            call.GetMethodInfo().Name.StartsWith("GetState", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task GrantPatch_AuthorizesBeforeParsingAndDoesNotExemptOtherRoutes(bool permitted, bool tenantClaim)
    {
        OperatorHumanPrincipalEntry human = new(ServerTestBearerToken.Issuer, AuthorizedSubject,
            $"system:{AuthorizedSubject}", true,
            [permitted ? OperatorLifecycleOperation.GrantAmendment : OperatorLifecycleOperation.TenantProvisioning]);
        SetArtifactJson(_factory.DaprClient, OperatorIdentityArtifactJson.Serialize(CreateArtifact(DateTimeOffset.UtcNow, [human])));
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, AuthorizedSubject, tenantClaim ? [TenantId] : []);
        using var malformed = new StringContent("{", Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await client.PatchAsync(
            $"/api/v1/tenants/{TenantId}/grant", malformed, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.Contains("X-Grant-Revision").ShouldBeFalse();
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain(TenantId);
        _activities.Where(item => item.OperationName == MemoriesActivitySource.TenantLifecycle)
            .ShouldHaveSingleItem().GetTagItem(MemoriesActivitySource.TagTenantId).ShouldBe(RejectedTenant);
        _factory.DaprClient.ReceivedCalls().ShouldNotContain(call =>
            call.GetMethodInfo().Name.StartsWith("GetState", StringComparison.Ordinal));
        using HttpClient tenantFree = CreateOperatorClient(host, AuthorizedSubject, []);
        using HttpResponseMessage unrelated = await tenantFree.PatchAsJsonAsync(
            $"/api/v1/tenants/{TenantId}", new { displayName = "Changed" }, TestContext.Current.CancellationToken);
        unrelated.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _workflowClient.ReceivedCalls().ShouldBeEmpty();
        _commandStore.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task GrantPatch_RejectsInvalidDeltasAndNonActiveTenantsWithoutDispatch()
    {
        SetArtifactJson(_factory.DaprClient, OperatorIdentityArtifactJson.Serialize(CreateArtifact(DateTimeOffset.UtcNow,
            [new(ServerTestBearerToken.Issuer, AuthorizedSubject, $"system:{AuthorizedSubject}", true,
                [OperatorLifecycleOperation.GrantAmendment])])));
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, AuthorizedSubject, []);
        string path = $"/api/v1/tenants/{TenantId}/grant";
        TenantGrantAmendmentInput change = new("id", 0, ["Worker-a"], []);
        TenantGrantAmendmentInput[] invalid =
        [
            change with { Add = ["*"] },
            change with { Add = ["worker-a"] },
            change with { Remove = ["unknown"] },
            change with { Remove = ["Worker-a"] },
            change with { Add = ["Worker-a", "Worker-a"] },
            change with { Add = [] },
            change with { ExpectedRevision = -1 },
            change with { AmendmentId = "" },
        ];
        CancellationToken ct = TestContext.Current.CancellationToken;
        foreach (var item in invalid)
        {
            using HttpResponseMessage response = await client.PatchAsJsonAsync(path, item, ct);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync(ct)).ShouldNotContain("Worker-a");
        }

        foreach (TenantStatus status in Enum.GetValues<TenantStatus>().Where(value => value != TenantStatus.Active))
        {
            _factory.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>(
                "statestore", $"tenant-registry-{TenantId}", ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>())
                .Returns(new StoredTenantRegistryEntry(new(TenantId, "A tenant", status, DateTimeOffset.UtcNow), null));
            using HttpResponseMessage response = await client.PatchAsJsonAsync(path, change, ct);
            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            response.Headers.Contains("X-Grant-Revision").ShouldBeFalse();
        }

        _workflowClient.ReceivedCalls().ShouldBeEmpty();
        _commandStore.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("body", 0)]
    [InlineData("initial-read", 1)]
    [InlineData("final-read", 2)]
    [InlineData("unconfirmed", 2)]
    [InlineData("refused", 2)]
    public async Task GrantPatch_WithholdsRevisionAfterAuthorityExpiresOrOutcomeIsUncertain(string scenario, int expectedReads)
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        DateTimeOffset now = clock.GetUtcNow();
        var identity = new OperatorPrincipalIdentity(ServerTestBearerToken.Issuer, AuthorizedSubject);
        string json = OperatorIdentityArtifactJson.Serialize(CreateArtifact(now,
            [new(identity.Issuer, identity.Subject, $"system:{AuthorizedSubject}", true,
                [OperatorLifecycleOperation.GrantAmendment])]));
        ValidatedOperatorIdentityArtifact snapshot = OperatorIdentityArtifactValidator.ParseAndValidate(json, now).Value.ShouldNotBeNull();
        HumanOperatorResolution human = snapshot.HumanOperatorsByIdentity[identity] with { WorkloadsByAppId = snapshot.WorkloadsByAppId };
        var lookup = Substitute.For<IOperatorIdentityArtifactLookup>();
        lookup.AuthorizeHumanLifecycleOperationAsync(
            Arg.Any<ClaimsPrincipal>(), OperatorLifecycleOperation.GrantAmendment, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (scenario == "body")
                {
                    clock.Advance(TimeSpan.FromSeconds(60));
                }

                return OperatorArtifactLookupResult<HumanOperatorResolution>.Success(human);
            });
        int reads = 0;
        _factory.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>(
            "statestore", $"tenant-registry-{TenantId}", ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                reads++;
                if ((scenario == "initial-read" && reads == 1) || (scenario == "final-read" && reads == 2))
                {
                    clock.Advance(TimeSpan.FromSeconds(60));
                }

                return new StoredTenantRegistryEntry(new(TenantId, "A tenant", TenantStatus.Active, now), null);
            });

        TenantGrantWorkflowInput? scheduled = null;
        _workflowClient.ScheduleNewWorkflowAsync(nameof(TenantGrantAmendmentWorkflow), Arg.Any<string>(),
            Arg.Do<TenantGrantWorkflowInput>(value => scheduled = value), (DateTimeOffset?)null, Arg.Any<CancellationToken>())
            .Returns(call => call.ArgAt<string>(1));
        _workflowClient.WaitForWorkflowCompletionAsync(Arg.Any<string>(), true, Arg.Any<CancellationToken>())
            .Returns(call => CreateWorkflowState(call.ArgAt<string>(0), nameof(TenantGrantAmendmentWorkflow),
                WorkflowRuntimeStatus.Completed, scheduled,
                scenario == "unconfirmed" ? TenantGrantOutcome.Unconfirmed : TenantGrantOutcome.Refused));
        using WebApplicationFactory<Program> host = CreateHost(services =>
        {
            services.AddSingleton<TimeProvider>(clock);
            services.AddSingleton(lookup);
        });
        using HttpClient client = CreateOperatorClient(host, AuthorizedSubject, []);
        using HttpResponseMessage response = await client.PatchAsJsonAsync($"/api/v1/tenants/{TenantId}/grant",
            new TenantGrantAmendmentInput("change", 0, ["Worker-a"], []), TestContext.Current.CancellationToken);
        reads.ShouldBe(expectedReads);
        (scheduled is not null).ShouldBe(expectedReads == 2);
        response.StatusCode.ShouldBe(scenario == "refused" ? HttpStatusCode.Conflict : HttpStatusCode.ServiceUnavailable);
        response.Headers.Contains("X-Grant-Revision").ShouldBe(scenario == "refused");
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldContain(scenario switch
        {
            "refused" => "TENANT_GRANT_CONFLICT",
            "unconfirmed" => "DAPR_UNAVAILABLE",
            _ => "OPERATOR_AUTHORITY_UNAVAILABLE",
        });
    }

    [Fact]
    public async Task PostTenants_ConformingOperator_SchedulesOnlyServerDerivedAuthority()
    {
        ConfigureOperatorArtifact(_factory.DaprClient, AuthorizedSubject);
        TenantProvisioningWorkflowInput? scheduledInput = null;
        string? instanceId = null;
        _workflowClient.ScheduleNewWorkflowAsync(
                nameof(TenantProvisioningWorkflow),
                Arg.Do<string>(id => instanceId = id),
                Arg.Do<TenantProvisioningWorkflowInput>(input => scheduledInput = input),
                (DateTimeOffset?)null,
                Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.ArgAt<string>(1)));

        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, AuthorizedSubject, tenantClaims: []);
        using var content = new StringContent(
            """
            {
                "tenantId": "victim-tenant",
                "displayName": "Provisioned tenant",
                "vectorDimensions": 384,
                "initiatingPrincipal": "system:spoof",
                "operatorArtifactRevision": 999,
                "boundTenantId": "different-tenant",
                "initiationEvidence": { "initiatingPrincipal": "system:spoof" }
            }
            """, Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await PostTenantsAsync(client, content);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        instanceId.ShouldNotBeNull();
        response.Headers.Location?.OriginalString.ShouldBe(MemoriesRoutes.TenantProvisionStatusLocation(TenantId, instanceId));

        scheduledInput.ShouldNotBeNull().GrantAppIds.ShouldBeEmpty();
        (scheduledInput with { GrantAppIds = null }).ShouldBe(new TenantProvisioningWorkflowInput(
            TenantId,
            "Provisioned tenant",
            384,
            new ProvisioningInitiationEvidence(
                $"system:{AuthorizedSubject}", ArtifactRevision, OperatorLifecycleOperation.TenantProvisioning, TenantId)
            {
                Identity = new(ServerTestBearerToken.Issuer, AuthorizedSubject),
            })
        {
            WorkflowInstanceId = instanceId,
        });
        _workflowClient.ReceivedCalls().ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("https://localhost:3500/")]
    [InlineData("http://localhost:3500/sidecar")]
    [InlineData("http://localhost:3500/?endpoint=metadata")]
    public async Task PostTenants_EnrolledWorkerWithInvalidReadOrigin_DoesNotSchedule(string endpoint)
    {
        ConfigureOperatorArtifact(_factory.DaprClient, AuthorizedSubject);
        _factory.DaprClient.GetMetadataAsync(Arg.Any<CancellationToken>()).Returns(
            new DaprMetadata("memories", [], new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["daprRuntimeVersion"] = "1.19.3",
            }, []));
        const string appToken = "test-receiver-channel-token-00000001";
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["TrustedInternalAdmission:Enabled"] = "true",
            ["TrustedInternalAdmission:WorkerAppId"] = "memories",
            ["TrustedInternalAdmission:Namespace"] = "default",
            ["TrustedInternalAdmission:ReceiverChannelToken"] = appToken,
            ["APP_API_TOKEN"] = appToken,
            ["DAPR_API_TOKEN"] = "local-sidecar-token",
            ["DAPR_HTTP_ENDPOINT"] = endpoint,
        }).Build();
        using WebApplicationFactory<Program> host = CreateHost(services =>
        {
            services.RemoveAll<TrustedInternalTransport>();
            services.AddSingleton(new TrustedInternalTransport(configuration, _factory.DaprClient));
        });
        using HttpClient client = CreateOperatorClient(host, AuthorizedSubject, tenantClaims: []);
        using JsonContent content = JsonContent.Create(new TenantProvisioningInput(TenantId, "A tenant"));

        using HttpResponseMessage response = await PostTenantsAsync(client, content);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, TestContext.Current.CancellationToken))
            .ShouldNotBeNull().Code.ShouldBe("DAPR_UNAVAILABLE");
        _workflowClient.ReceivedCalls().ShouldBeEmpty();
        _commandStore.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, AuthorizedSubject)]
    [InlineData(true, "different-subject-with-reused-canonical-name")]
    [InlineData(false, AuthorizedSubject)]
    public async Task PostTenants_OnlyRetriesAnOwnedProvisioningFailureUsingOriginalEvidence(bool retryable, string originalSubject)
    {
        ConfigureOperatorArtifact(_factory.DaprClient, AuthorizedSubject);
        const string previousInstance = "provision-victim-tenant-failed";
        const long originalRevision = ArtifactRevision - 1;
        _factory.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>(
                "statestore", $"tenant-registry-{TenantId}", ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(new StoredTenantRegistryEntry(new(TenantId, "A tenant", TenantStatus.Failed, DateTimeOffset.UtcNow),
                null, InitiatingPrincipal: $"system:{AuthorizedSubject}", OperatorArtifactRevision: originalRevision)
            {
                ProvisioningAttemptId = previousInstance,
                InitiatingIdentityFingerprint = ProvisioningInitiationEvidence.FingerprintIdentity(
                    new(ServerTestBearerToken.Issuer, originalSubject)),
                AllowProvisioningRetry = retryable,
            });
        TenantProvisioningWorkflowInput? scheduled = null;
        _workflowClient.ScheduleNewWorkflowAsync(
                nameof(TenantProvisioningWorkflow), Arg.Any<string>(),
                Arg.Do<TenantProvisioningWorkflowInput>(input => scheduled = input),
                (DateTimeOffset?)null, Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.ArgAt<string>(1)));
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, AuthorizedSubject, tenantClaims: []);
        using JsonContent content = JsonContent.Create(new TenantProvisioningInput(TenantId, "A tenant"));

        using HttpResponseMessage response = await PostTenantsAsync(client, content);

        if (retryable && originalSubject == AuthorizedSubject)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            scheduled.ShouldNotBeNull();
            scheduled.ExpectedPreviousProvisioningAttemptId.ShouldBe(previousInstance);
            scheduled.RegistrationArtifactRevision.ShouldBe(originalRevision);
            scheduled.GrantAppIds.ShouldBeNull();
            scheduled.InitiationEvidence.ShouldNotBeNull().OperatorArtifactRevision.ShouldBe(ArtifactRevision);
        }
        else
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            _workflowClient.ReceivedCalls().ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task PostTenants_UsesOneArtifactSnapshotAndSchedulesCanonicalMembership()
    {
        IOperatorIdentityArtifactReader reader = Substitute.For<IOperatorIdentityArtifactReader>();
        OperatorIdentityArtifact artifact = CreateArtifact(DateTimeOffset.UtcNow, [ProvisioningOperator(AuthorizedSubject)]);
        reader.GetCurrentAsync(Arg.Any<CancellationToken>()).Returns(
            OperatorIdentityArtifactValidator.Validate(artifact, DateTimeOffset.UtcNow),
            OperatorIdentityArtifactValidator.Validate(artifact with { Revision = ArtifactRevision + 1, Workloads = [] }, DateTimeOffset.UtcNow));
        TenantProvisioningWorkflowInput? scheduled = null;
        _workflowClient.ScheduleNewWorkflowAsync(
                nameof(TenantProvisioningWorkflow), Arg.Any<string>(),
                Arg.Do<TenantProvisioningWorkflowInput>(value => scheduled = value),
                (DateTimeOffset?)null, Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.ArgAt<string>(1)));
        using WebApplicationFactory<Program> host = CreateHost(services =>
        {
            services.RemoveAll<IOperatorIdentityArtifactReader>();
            services.AddSingleton(reader);
        });
        using HttpClient client = CreateOperatorClient(host, AuthorizedSubject, tenantClaims: []);
        using JsonContent content = JsonContent.Create(new TenantProvisioningInput(TenantId, "A tenant")
        {
            GrantAppIds = ["worker-b", "Worker-a", "worker-b"],
        });

        using HttpResponseMessage response = await PostTenantsAsync(client, content);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        scheduled.ShouldNotBeNull().GrantAppIds.ShouldBe(["Worker-a", "worker-b"]);
        scheduled.InitiationEvidence.ShouldNotBeNull().OperatorArtifactRevision.ShouldBe(ArtifactRevision);
        await reader.Received(1).GetCurrentAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("worker-a")]
    [InlineData("UNKNOWN-PRIVATE-APP")]
    [InlineData("worker-*")]
    [InlineData("worker-[ab]")]
    [InlineData(null)]
    public async Task PostTenants_RefusesInvalidGrantBeforeRegistryOrScheduling(string? appId)
    {
        ConfigureOperatorArtifact(_factory.DaprClient, AuthorizedSubject);
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, AuthorizedSubject, tenantClaims: []);
        using JsonContent content = JsonContent.Create(new TenantProvisioningInput(TenantId, "A tenant")
        {
            GrantAppIds = [appId!],
        });

        using HttpResponseMessage response = await PostTenantsAsync(client, content);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorResponse? error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        error.ShouldBe(new ErrorResponse("INVALID_INPUT",
            "The tenant provisioning grant is invalid.", "Select only enumerated, allowlisted app IDs."));
        _factory.DaprClient.ReceivedCalls().ShouldNotContain(call =>
            call.GetMethodInfo().Name.StartsWith("GetState", StringComparison.Ordinal));
        AssertNoProvisioningSideEffects();
    }

    [Theory]
    [InlineData(TenantStatus.Failed, true)]
    [InlineData(TenantStatus.Failed, false)]
    [InlineData(TenantStatus.Provisioning, false)]
    public async Task PostTenants_RejectsConflictingKnownGrantBeforeScheduling(TenantStatus projectedStatus, bool historical)
    {
        ConfigureOperatorArtifact(_factory.DaprClient, AuthorizedSubject);
        _factory.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>(
                "statestore", $"tenant-registry-{TenantId}", ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(new StoredTenantRegistryEntry(new(TenantId, "A tenant", projectedStatus, DateTimeOffset.UtcNow),
                null, InitiatingPrincipal: $"system:{AuthorizedSubject}", OperatorArtifactRevision: ArtifactRevision - 1)
            {
                ProvisioningAttemptId = "provision-victim-tenant-failed",
                InitiatingIdentityFingerprint = ProvisioningInitiationEvidence.FingerprintIdentity(
                    new(ServerTestBearerToken.Issuer, AuthorizedSubject)),
                AllowProvisioningRetry = projectedStatus == TenantStatus.Failed,
                GrantAppIds = historical ? null : ["worker-b"],
            });
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, AuthorizedSubject, tenantClaims: []);
        using JsonContent content = JsonContent.Create(new TenantProvisioningInput(TenantId, "A tenant") { GrantAppIds = [] });

        using HttpResponseMessage response = await PostTenantsAsync(client, content);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorResponse? error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        error.ShouldBe(new ErrorResponse("INVALID_INPUT",
            "The tenant provisioning grant conflicts with the original registration.", "Retry with the original grant selection."));
        AssertNoProvisioningSideEffects();
    }

    [Theory]
    [InlineData(TenantStatus.Provisioning, false)]
    [InlineData(TenantStatus.Provisioning, true)]
    [InlineData(TenantStatus.Active, false)]
    [InlineData(TenantStatus.Active, true)]
    public async Task PostTenants_ForeignOperatorGrantGuessesFollowTheSameDuplicatePath(
        TenantStatus projectedStatus, bool reusedCanonicalPrincipal)
    {
        const string originalSubject = "original-operator";
        string recordedPrincipal = reusedCanonicalPrincipal ? $"system:{AuthorizedSubject}" : $"system:{originalSubject}";
        ConfigureOperatorArtifact(_factory.DaprClient, AuthorizedSubject);
        _factory.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>(
                "statestore", $"tenant-registry-{TenantId}", ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(new StoredTenantRegistryEntry(new(TenantId, "A tenant", projectedStatus, DateTimeOffset.UtcNow),
                null, InitiatingPrincipal: recordedPrincipal, OperatorArtifactRevision: ArtifactRevision - 1)
            {
                ProvisioningAttemptId = "provision-victim-tenant-original",
                InitiatingIdentityFingerprint = ProvisioningInitiationEvidence.FingerprintIdentity(
                    new(ServerTestBearerToken.Issuer, originalSubject)),
                GrantAppIds = ["worker-b"],
            });
        _workflowClient.ScheduleNewWorkflowAsync(
                nameof(TenantProvisioningWorkflow), Arg.Any<string>(), Arg.Any<TenantProvisioningWorkflowInput>(),
                (DateTimeOffset?)null, Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.ArgAt<string>(1)));
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, AuthorizedSubject, tenantClaims: []);

        foreach (string guess in new[] { "worker-b", "Worker-a" })
        {
            using JsonContent content = JsonContent.Create(new TenantProvisioningInput(TenantId, "A tenant") { GrantAppIds = [guess] });
            using HttpResponseMessage response = await PostTenantsAsync(client, content);
            response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            response.Headers.Location.ShouldNotBeNull();
        }

        await _workflowClient.Received(2).ScheduleNewWorkflowAsync(
            nameof(TenantProvisioningWorkflow), Arg.Any<string>(),
            Arg.Is<TenantProvisioningWorkflowInput>(value => value.ExpectedPreviousProvisioningAttemptId == null),
            (DateTimeOffset?)null, Arg.Any<CancellationToken>());
        _commandStore.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Tenant-1")]
    [InlineData("system")]
    [InlineData("index")]
    [InlineData("tenant-")]
    [InlineData("-tenant")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task PostTenants_RefusesInvalidProvisioningTenantWithoutReadingRegistryOrScheduling(string tenantId)
    {
        ConfigureOperatorArtifact(_factory.DaprClient, AuthorizedSubject);
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, AuthorizedSubject, tenantClaims: []);
        using JsonContent content = JsonContent.Create(new TenantProvisioningInput(tenantId, "A tenant"));

        using HttpResponseMessage response = await PostTenantsAsync(client, content);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorResponse? error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        error.ShouldNotBeNull().Code.ShouldBe("INVALID_TENANT_ID");
        await _factory.DaprClient.DidNotReceive().GetStateAsync<StoredTenantRegistryEntry?>(
            "statestore", Arg.Any<string>(), cancellationToken: Arg.Any<CancellationToken>());
        _workflowClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeleteTenant_ClaimLoserOnlyReturnsLocationIfWinningOwnerIsProjected(bool winnerProjected)
    {
        const string winningWorkflow = "delete-victim-tenant-winner";
        const string stateKey = $"tenant-registry-{TenantId}";
        StoredTenantRegistryEntry initial = new(
            new(TenantId, "A tenant", TenantStatus.Active, DateTimeOffset.UtcNow),
            null, InitiatingPrincipal: $"system:{AuthorizedSubject}", OperatorArtifactRevision: ArtifactRevision)
        {
            InitiatingIdentityFingerprint = ProvisioningInitiationEvidence.FingerprintIdentity(
                new(ServerTestBearerToken.Issuer, AuthorizedSubject)),
            ProvisioningAttemptId = "provision-victim-tenant-1",
            AllowProvisioningRetry = false,
        };
        StoredTenantRegistryEntry current = winnerProjected
            ? initial with
            {
                Tenant = initial.Tenant with { Status = TenantStatus.Deleting },
                WorkflowInstanceId = winningWorkflow,
                DeletionWorkflowInstanceId = winningWorkflow,
                DeletionEvidence = DeletionEvidence(TenantId),
            }
            : initial;
        _factory.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", stateKey, cancellationToken: CancellationToken.None)
            .Returns(initial);
        _factory.DaprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", stateKey, cancellationToken: CancellationToken.None)
            .Returns((initial, "initial-etag"), (current, "current-etag"));
        WebApplicationFactory<Program> host = _defaultHost;
        ConfigureLifecycleOperators(_factory.DaprClient);
        using HttpClient client = CreateOperatorClient(host, "deleter", []);

        using HttpResponseMessage response = await client.DeleteAsync($"/api/v1/tenants/{TenantId}", TestContext.Current.CancellationToken);

        _workflowClient.ReceivedCalls().ShouldBeEmpty();
        if (winnerProjected)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            response.Headers.Location?.OriginalString.ShouldBe(MemoriesRoutes.TenantDeletionStatusLocation(TenantId, winningWorkflow));
        }
        else
        {
            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            response.Headers.Location.ShouldBeNull();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeleteTenant_RecoversUnprojectedEventStoreClaimAndOnlyProjectionWinnerSchedules(bool reclaim)
    {
        const string previousOwner = "delete-victim-tenant-previous";
        const string committedOwner = "delete-victim-tenant-committed";
        const string provisioningAttempt = "provision-victim-tenant-original";
        const string stateKey = $"tenant-registry-{TenantId}";
        const string principal = $"system:{AuthorizedSubject}";
        CancellationToken ct = TestContext.Current.CancellationToken;
        string identityFingerprint = ProvisioningInitiationEvidence.FingerprintIdentity(new(ServerTestBearerToken.Issuer, AuthorizedSubject));
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var store = new InMemoryMemoriesCommandStore();
        var register = new RegisterTenantCommand(TenantId, "A tenant", now)
        {
            InitiatingPrincipal = principal,
            InitiatingIdentityFingerprint = identityFingerprint,
            OperatorArtifactRevision = ArtifactRevision,
            ProvisioningAttemptId = provisioningAttempt,
        };
        (await store.CommitTenantLifecycleAsync(TenantId, register, principal, ct)).ShouldNotBeNull();
        var activate = new UpdateTenantLifecycleStatusCommand(TenantId, TenantStatus.Active, now)
        {
            InitiatingPrincipal = principal,
            InitiatingIdentityFingerprint = identityFingerprint,
            OperatorArtifactRevision = ArtifactRevision,
            ProvisioningAttemptId = provisioningAttempt,
        };
        (await store.CommitTenantLifecycleAsync(TenantId, activate, principal, ct)).ShouldNotBeNull();
        UpdateTenantLifecycleStatusCommand firstClaim = activate with
        {
            Status = TenantStatus.Deleting,
            InitiatingPrincipal = null,
            ExpectedDeletionSourceStatus = TenantStatus.Active,
            DeletionEvidence = DeletionEvidence(TenantId),
            DeletionWorkflowInstanceId = reclaim ? previousOwner : committedOwner,
        };
        (await store.CommitTenantLifecycleAsync(TenantId, firstClaim, firstClaim.DeletionWorkflowInstanceId, ct)).ShouldNotBeNull();
        if (reclaim)
        {
            UpdateTenantLifecycleStatusCommand alreadyCommitted = firstClaim with
            {
                ExpectedDeletionSourceStatus = TenantStatus.Deleting,
                ExpectedDeletionWorkflowInstanceId = previousOwner,
                DeletionWorkflowInstanceId = committedOwner,
            };
            (await store.CommitTenantLifecycleAsync(TenantId, alreadyCommitted, committedOwner, ct)).ShouldNotBeNull();
        }

        string? storedOwner = reclaim ? previousOwner : null;
        StoredTenantRegistryEntry initial = new(
            new(TenantId, "A tenant", reclaim ? TenantStatus.Deleting : TenantStatus.Active, now),
            storedOwner, InitiatingPrincipal: principal, OperatorArtifactRevision: ArtifactRevision)
        {
            InitiatingIdentityFingerprint = identityFingerprint,
            ProvisioningAttemptId = provisioningAttempt,
            DeletionWorkflowInstanceId = storedOwner,
            DeletionEvidence = reclaim ? DeletionEvidence(TenantId) : null,
            AllowProvisioningRetry = false,
        };
        var gate = new object();
        StoredTenantRegistryEntry current = initial;
        string etag = "predecessor-etag";
        int reads = 0;
        _factory.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", stateKey, cancellationToken: CancellationToken.None)
            .Returns(_ =>
            {
                lock (gate)
                {
                    return ++reads <= 3 ? initial : current;
                }
            });
        _factory.DaprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", stateKey, cancellationToken: CancellationToken.None)
            .Returns(_ =>
            {
                lock (gate)
                {
                    return ((StoredTenantRegistryEntry?)current, etag);
                }
            });
        _factory.DaprClient.TrySaveStateAsync("statestore", stateKey, Arg.Any<StoredTenantRegistryEntry>(), Arg.Any<string>(),
                cancellationToken: CancellationToken.None)
            .Returns(call =>
            {
                lock (gate)
                {
                    if (call.ArgAt<string>(3) != etag)
                    {
                        return false;
                    }

                    current = call.ArgAt<StoredTenantRegistryEntry>(2);
                    etag = "committed-etag";
                    return true;
                }
            });
        int submissions = 0;
        _commandStore.CommitTenantLifecycleAsync(
                TenantId, Arg.Any<UpdateTenantLifecycleStatusCommand>(), Arg.Any<string>(), CancellationToken.None)
            .Returns(call => Interlocked.Increment(ref submissions) == 1
                ? Task.FromException<TenantProvisioningReceipt?>(new TenantProvisioningProjectionException("Unconfirmed receipt."))
                : store.CommitTenantLifecycleAsync(TenantId, call.Arg<UpdateTenantLifecycleStatusCommand>(), call.ArgAt<string>(2), CancellationToken.None));
        _workflowClient.ScheduleNewWorkflowAsync(nameof(TenantDeletionWorkflow), committedOwner, Arg.Any<TenantDeletionInput>())
            .Returns(committedOwner);
        WebApplicationFactory<Program> host = _defaultHost;
        ConfigureLifecycleOperators(_factory.DaprClient);
        using HttpClient client = CreateOperatorClient(host, "deleter", []);

        using HttpResponseMessage lostReceipt = await client.DeleteAsync($"/api/v1/tenants/{TenantId}", ct);
        lostReceipt.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        lostReceipt.Headers.Location.ShouldBeNull();
        current.ShouldBe(initial);

        Task<HttpResponseMessage> first = client.DeleteAsync($"/api/v1/tenants/{TenantId}", ct);
        Task<HttpResponseMessage> second = client.DeleteAsync($"/api/v1/tenants/{TenantId}", ct);
        await Task.WhenAll(first, second);
        using HttpResponseMessage firstResponse = await first;
        using HttpResponseMessage secondResponse = await second;

        firstResponse.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        secondResponse.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string location = MemoriesRoutes.TenantDeletionStatusLocation(TenantId, committedOwner);
        firstResponse.Headers.Location?.OriginalString.ShouldBe(location);
        secondResponse.Headers.Location?.OriginalString.ShouldBe(location);
        current.WorkflowInstanceId.ShouldBe(committedOwner);
        current.DeletionWorkflowInstanceId.ShouldBe(committedOwner);
        current.DeletionEvidence.ShouldBe(DeletionEvidence(TenantId));
        current.InitiatingPrincipal.ShouldBe(principal);
        await _workflowClient.Received(1).ScheduleNewWorkflowAsync(
            nameof(TenantDeletionWorkflow), committedOwner, Arg.Is<TenantDeletionInput>(input =>
                input.TenantId == TenantId && input.WorkflowInstanceId == committedOwner
                && input.InitiationEvidence == DeletionEvidence(TenantId)));
        _workflowClient.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IDaprWorkflowClient.ScheduleNewWorkflowAsync)).ShouldBe(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeleteTenant_SchedulingFailureRetainsBoundClaimAndRollsBackLegacyClaim(bool bound)
    {
        const string attempt = "provision-victim-tenant-original";
        const string principal = $"system:{AuthorizedSubject}";
        const string stateKey = $"tenant-registry-{TenantId}";
        CancellationToken ct = TestContext.Current.CancellationToken;
        string fingerprint = ProvisioningInitiationEvidence.FingerprintIdentity(new(ServerTestBearerToken.Issuer, AuthorizedSubject));
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var store = new InMemoryMemoriesCommandStore();
        var lifecycle = new UpdateTenantLifecycleStatusCommand(TenantId, TenantStatus.Active, now)
        {
            InitiatingIdentityFingerprint = fingerprint,
            InitiatingPrincipal = principal,
            ProvisioningAttemptId = attempt,
            OperatorArtifactRevision = ArtifactRevision,
        };
        var current = new StoredTenantRegistryEntry(new(TenantId, "A tenant", TenantStatus.Active, now), null);
        if (bound)
        {
            var register = new RegisterTenantCommand(TenantId, "A tenant", now)
            {
                InitiatingIdentityFingerprint = fingerprint,
                InitiatingPrincipal = principal,
                ProvisioningAttemptId = attempt,
                OperatorArtifactRevision = ArtifactRevision,
            };
            (await store.CommitTenantLifecycleAsync(TenantId, register, principal, ct)).ShouldNotBeNull();
            (await store.CommitTenantLifecycleAsync(TenantId, lifecycle, principal, ct)).ShouldNotBeNull();
            current = current with
            {
                InitiatingIdentityFingerprint = fingerprint,
                InitiatingPrincipal = principal,
                ProvisioningAttemptId = attempt,
                OperatorArtifactRevision = ArtifactRevision,
                AllowProvisioningRetry = false,
            };
        }

        string etag = "tenant-etag-0";
        int saveSequence = 0;
        _factory.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", stateKey, cancellationToken: CancellationToken.None)
            .Returns(_ => current);
        _factory.DaprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", stateKey, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ((StoredTenantRegistryEntry?)current, etag));
        _factory.DaprClient.TrySaveStateAsync("statestore", stateKey, Arg.Any<StoredTenantRegistryEntry>(), Arg.Any<string>(),
                Arg.Is<StateOptions>(o => o.Concurrency == ConcurrencyMode.FirstWrite),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                if (call.ArgAt<string>(3) != etag)
                {
                    return false;
                }

                current = call.ArgAt<StoredTenantRegistryEntry>(2);
                etag = $"tenant-etag-{++saveSequence}";
                return true;
            });
        _factory.DaprClient.TrySaveStateAsync("statestore", stateKey, Arg.Any<StoredTenantRegistryEntry>(), Arg.Any<string>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                if (call.ArgAt<string>(3) != etag)
                {
                    return false;
                }

                current = call.ArgAt<StoredTenantRegistryEntry>(2);
                etag = $"tenant-etag-{++saveSequence}";
                return true;
            });
        string? failedSchedule = null;
        _workflowClient.ScheduleNewWorkflowAsync(nameof(TenantDeletionWorkflow), Arg.Any<string>(), Arg.Any<TenantDeletionInput>())
            .Returns(call =>
            {
                string instanceId = call.ArgAt<string>(1);
                if (failedSchedule is not null)
                {
                    return Task.FromResult(instanceId);
                }

                failedSchedule = instanceId;
                return Task.FromException<string>(new DaprException("Scheduling failed."));
            });
        using WebApplicationFactory<Program> host = CreateHost(services =>
        {
            if (bound)
            {
                services.RemoveAll<IMemoriesCommandStore>();
                services.AddSingleton<IMemoriesCommandStore>(store);
            }
        });
        ConfigureLifecycleOperators(_factory.DaprClient);
        using HttpClient client = CreateOperatorClient(host, "deleter", []);
        using HttpResponseMessage failure = await client.DeleteAsync($"/api/v1/tenants/{TenantId}", ct);

        failure.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        failure.Headers.Location.ShouldBeNull();
        current.DeletionEvidence.ShouldBe(DeletionEvidence(TenantId));
        using HttpClient other = CreateOperatorClient(host, "second", []);
        using HttpResponseMessage takeover = await other.DeleteAsync($"/api/v1/tenants/{TenantId}", ct);
        takeover.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        takeover.Headers.Location.ShouldBeNull();
        current.DeletionEvidence.ShouldBe(DeletionEvidence(TenantId));
        _workflowClient.ReceivedCalls().Count().ShouldBe(1);
        if (!bound)
        {
            current.Tenant.Status.ShouldBe(TenantStatus.Active);
            current.WorkflowInstanceId.ShouldBeNull();
            return;
        }

        current.Tenant.Status.ShouldBe(TenantStatus.Deleting);
        string owner = failedSchedule.ShouldNotBeNull();
        current.DeletionWorkflowInstanceId.ShouldBe(owner);
        TenantProvisioningReceipt? retainedClaim = await store.CommitTenantLifecycleAsync(TenantId, lifecycle with
        {
            InitiatingPrincipal = null,
            Status = TenantStatus.Deleting,
            ExpectedDeletionSourceStatus = TenantStatus.Deleting,
            DeletionWorkflowInstanceId = owner,
            DeletionEvidence = DeletionEvidence(TenantId),
            ExpectedDeletionWorkflowInstanceId = owner,
        }, owner, ct);
        retainedClaim.ShouldNotBeNull().DeletionWorkflowInstanceId.ShouldBe(owner);

        // Advance the operator artifact revision while keeping the same canonical principal and identity fingerprint.
        SetArtifactJson(_factory.DaprClient, OperatorIdentityArtifactJson.Serialize(CreateArtifact(
            DateTimeOffset.UtcNow,
            [
                new OperatorHumanPrincipalEntry(
                    ServerTestBearerToken.Issuer, "deleter", "system:deleter", true,
                    [OperatorLifecycleOperation.TenantDeletion]),
            ]) with { Revision = ArtifactRevision + 1 }));
        using HttpResponseMessage retry = await client.DeleteAsync($"/api/v1/tenants/{TenantId}", ct);
        retry.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        current.DeletionEvidence.ShouldBe(DeletionEvidence(TenantId));
        current.DeletionWorkflowInstanceId.ShouldNotBe(owner);
        retry.Headers.Location?.OriginalString.ShouldBe(
            MemoriesRoutes.TenantDeletionStatusLocation(TenantId, current.DeletionWorkflowInstanceId.ShouldNotBeNull()));
    }

    [Theory]
    [InlineData(AuthorizedSubject, "tenant_id")]
    [InlineData(AuthorizedSubject, "tenants")]
    [InlineData(AuthorizedSubject, "tid")]
    [InlineData("unlisted-operator", null)]
    [InlineData("verification-operator", null)]
    [InlineData("wildcard-*", null)]
    public async Task PostTenants_AuthenticatedNegativeCallers_ReturnUniformSanitized403BeforeValidationOrScheduling(
        string subject, string? tenantClaimType)
    {
        SetArtifactJson(_factory.DaprClient, OperatorIdentityArtifactJson.Serialize(CreateArtifact(
            DateTimeOffset.UtcNow,
            [
                ProvisioningOperator(AuthorizedSubject),
                new OperatorHumanPrincipalEntry(
                    ServerTestBearerToken.Issuer, "verification-operator", "system:verification", true,
                    [OperatorLifecycleOperation.TenantVerification]),
            ])));

        List<Claim> spoofedClaims =
        [
            new("role", "operator"),
            new("operation", "TenantProvisioning"),
            new("canonicalPrincipal", $"system:{AuthorizedSubject}"),
        ];
        if (tenantClaimType is not null)
        {
            spoofedClaims.Add(new Claim(tenantClaimType, TenantId));
        }

        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, subject, tenantClaims: [], spoofedClaims);
        using var content = new StringContent(
            """{"tenantId":"victim-tenant","displayName":"","initiatingPrincipal":"system:spoof"}""",
            Encoding.UTF8,
            "application/json");

        using HttpResponseMessage response = await PostTenantsAsync(client, content);
        await AssertDeniedAsync(
            response, HttpStatusCode.Forbidden, "OPERATOR_FORBIDDEN",
            "The caller is not authorized to provision tenants.",
            "Contact your administrator for access.");
    }

    [Theory]
    [InlineData("application/json")]
    [InlineData("text/plain")]
    public async Task PostTenants_UnauthorizedCallerWithMalformedJsonOrNonJsonContentType_Returns403BeforeBodyParsing(
        string contentType)
    {
        ConfigureOperatorArtifact(_factory.DaprClient, AuthorizedSubject);
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, "unlisted-operator", tenantClaims: []);
        using var content = new StringContent($$"""{"tenantId":"{{TenantId}}","{{SecretMarker}}""", Encoding.UTF8, contentType);

        using HttpResponseMessage response = await PostTenantsAsync(client, content);
        await AssertDeniedAsync(
            response, HttpStatusCode.Forbidden, "OPERATOR_FORBIDDEN",
            "The caller is not authorized to provision tenants.",
            "Contact your administrator for access.");
    }

    [Theory]
    [InlineData("unavailable", "application/json")]
    [InlineData("malformed", "text/plain")]
    [InlineData("unsupported-version", "application/json")]
    [InlineData("invalid-revocation-bound", "text/plain")]
    [InlineData("expired", "application/json")]
    [InlineData("future-publication", "text/plain")]
    [InlineData("invalid-artifact", "application/json")]
    [InlineData("non-scoped-artifact-entry", "application/json")]
    [InlineData("wildcard-artifact", "application/json")]
    [InlineData("stale", "text/plain")]
    public async Task PostTenants_WhenOperatorArtifactUnavailableOrInvalid_ReturnsUniformSanitized503(
        string failureMode, string contentType)
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        DateTimeOffset now = clock.GetUtcNow();
        OperatorIdentityArtifact valid = CreateArtifact(now, [ProvisioningOperator(AuthorizedSubject)]);
        string? artifactJson = failureMode switch
        {
            "unavailable" => null,
            "malformed" => $$"""{"{{SecretMarker}}""",
            "unsupported-version" => OperatorIdentityArtifactJson.Serialize(valid with { SchemaVersion = 2 }),
            "invalid-revocation-bound" => OperatorIdentityArtifactJson.Serialize(valid with { RevocationMaxAgeSeconds = 61 }),
            "expired" => OperatorIdentityArtifactJson.Serialize(valid with { ExpiresAtUtc = now.AddSeconds(-1) }),
            "future-publication" => OperatorIdentityArtifactJson.Serialize(valid with { PublishedAtUtc = now.AddMinutes(1) }),
            "invalid-artifact" => OperatorIdentityArtifactJson.Serialize(valid with { Revision = 0 }),
            "non-scoped-artifact-entry" => OperatorIdentityArtifactJson.Serialize(valid with
            {
                HumanOperators = [ProvisioningOperator(AuthorizedSubject) with
                {
                    OperatorScoped = false,
                    AllowedLifecycleOperations = [],
                }],
            }),
            "wildcard-artifact" => OperatorIdentityArtifactJson.Serialize(valid with
            {
                HumanOperators = [ProvisioningOperator(AuthorizedSubject) with { CanonicalPrincipal = "system:*" }],
            }),
            "stale" => OperatorIdentityArtifactJson.Serialize(valid),
            _ => throw new ArgumentOutOfRangeException(nameof(failureMode)),
        };
        SetArtifactJson(_factory.DaprClient, artifactJson);

        _timeProvider.Set(clock);
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, AuthorizedSubject, tenantClaims: []);
        if (failureMode == "stale")
        {
            IOperatorIdentityArtifactReader reader = host.Services.GetRequiredService<IOperatorIdentityArtifactReader>();
            OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> cached =
                await reader.GetCurrentAsync(TestContext.Current.CancellationToken);
            cached.Succeeded.ShouldBeTrue();

            clock.Advance(TimeSpan.FromSeconds(61));
            SetArtifactJson(_factory.DaprClient, null);
        }

        using var content = new StringContent($$"""{"tenantId":"{{TenantId}}","{{SecretMarker}}""", Encoding.UTF8, contentType);
        using HttpResponseMessage response = await PostTenantsAsync(client, content);
        await AssertDeniedAsync(
            response, HttpStatusCode.ServiceUnavailable, "OPERATOR_AUTHORITY_UNAVAILABLE",
            "Tenant provisioning authority is temporarily unavailable.",
            "Retry after operator authority is available.");
    }

    [Theory]
    [InlineData("application/json", HttpStatusCode.BadRequest)]
    [InlineData("text/plain", HttpStatusCode.UnsupportedMediaType)]
    public async Task PostTenants_AuthorizedCallerWithMalformedJsonOrNonJsonContentType_ReceivesInputError(
        string contentType, HttpStatusCode expectedStatus)
    {
        ConfigureOperatorArtifact(_factory.DaprClient, AuthorizedSubject);
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, AuthorizedSubject, tenantClaims: []);
        using var content = new StringContent("{", Encoding.UTF8, contentType);

        using HttpResponseMessage response = await PostTenantsAsync(client, content);
        response.StatusCode.ShouldBe(expectedStatus);
        _workflowClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public void RoutedTenantProvisioningStartupService_AutoProvisionEnabled_RefusesAllTenantsWithZeroSideEffects()
    {
        OperatorIdentityArtifact artifact = CreateArtifact(DateTimeOffset.UtcNow, []) with
        {
            Workloads = [new OperatorWorkloadEntry("memories", "system:memories", true, [OperatorLifecycleOperation.TenantProvisioning])],
        };
        SetArtifactJson(_factory.DaprClient, OperatorIdentityArtifactJson.Serialize(artifact));
        using WebApplicationFactory<Program> host = CreateHost(services =>
        {
            services.Configure<TenantEventRoutingOptions>(options =>
            {
                options.AutoProvisionRoutedTenants = true;
                options.SourceToTenantMap.Add("https://source.example/first", TenantId);
                options.SourceToTenantMap.Add("https://source.example/alias", TenantId);
                options.SourceToTenantMap.Add("https://source.example/second", "other-tenant");
            });
            services.AddHostedService<RoutedTenantProvisioningStartupService>();
        });

        host.Services.GetServices<IHostedService>()
            .OfType<RoutedTenantProvisioningStartupService>()
            .ShouldHaveSingleItem();

        var refusalLogs = _factory.AuditLogs.Captures.Where(log => log.EventId == 9198).ToArray();
        refusalLogs.Length.ShouldBe(2);
        foreach (AuditLogCapture log in refusalLogs)
        {
            log.Level.ShouldBe(LogLevel.Warning);
            log.Message.ShouldBe("Routed tenant provisioning at startup was refused. An authorized operator must request provisioning.");
            log.Exception.ShouldBeNull();
        }

        _factory.DaprClient.ReceivedCalls().ShouldBeEmpty();
        AssertNoProvisioningSideEffects();
    }

    [Fact]
    public async Task ComposedProductionStartup_RefusesProvisioningBeforeSanitizedRoutingFailure()
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = Environments.Production,
        });
        builder.Logging.AddProvider(_factory.AuditLogs);
        builder.Services.AddSingleton(_factory.DaprClient);
        builder.Services.AddSingleton(_commandStore);
        builder.Services.AddSingleton(_workflowClient);
        builder.Services.AddSingleton<TenantRegistryService>();
        builder.Services.AddSingleton(Substitute.For<IEventIngestionTelemetry>());
        builder.Services.AddServerEventStoreIntegration(builder.Configuration);
        builder.Services.Configure<TenantEventRoutingOptions>(options =>
        {
            options.Topic = "events";
            options.AutoProvisionRoutedTenants = true;
            options.SourceToTenantMap.Add("https://source.example/private", TenantId);
        });
        using IHost host = builder.Build();

        InvalidOperationException error = await Should.ThrowAsync<InvalidOperationException>(() =>
            host.StartAsync(TestContext.Current.CancellationToken));

        error.Message.ShouldContain("1 unknown tenant(s)");
        error.Message.ShouldNotContain(TenantId);
        AuditLogCapture[] logs = _factory.AuditLogs.Captures.ToArray();
        logs.Where(log => log.EventId is 9198 or 9105).Select(log => log.EventId).ShouldBe([9198, 9105]);
        logs.ShouldAllBe(log => !log.Message.Contains(TenantId, StringComparison.Ordinal)
            && !log.Message.Contains("https://source.example/private", StringComparison.Ordinal));
        AssertNoProvisioningSideEffects();
    }

    [Theory]
    [InlineData("running")]
    [InlineData("completed")]
    [InlineData("other-operator")]
    [InlineData("other-issuer")]
    [InlineData("other-subject")]
    [InlineData("other-evidence-tenant")]
    [InlineData("missing-identity")]
    [InlineData("other-run")]
    [InlineData("prefix-collision")]
    [InlineData("empty-attempt")]
    [InlineData("invalid-attempt")]
    [InlineData("noncanonical-attempt")]
    [InlineData("other-tenant")]
    [InlineData("other-workflow-type")]
    [InlineData("unknown")]
    [InlineData("inbox-not-visible")]
    [InlineData("tenant-scoped")]
    [InlineData("foreign-tenant-claim")]
    [InlineData("invalid-artifact")]
    [InlineData("denying-artifact")]
    public async Task ProvisioningStatus_RequiresExactInitiatingOperatorOrSameTenantClaim(string scenario)
    {
        const string otherOperator = "other-operator";
        const string attempt = "1234567890abcdef1234567890abcdef";
        string instanceId = scenario switch
        {
            "prefix-collision" => $"provision-{TenantId}-other-{attempt}",
            "empty-attempt" => $"provision-{TenantId}-",
            "invalid-attempt" => $"provision-{TenantId}-a1",
            "noncanonical-attempt" => $"provision-{TenantId}-{attempt.ToUpperInvariant()}",
            _ => $"provision-{TenantId}-{attempt}",
        };
        string workflowTenant = scenario == "other-tenant" ? "other-tenant" : TenantId;
        string inputId = scenario == "other-run" ? $"provision-{TenantId}-{Guid.NewGuid():N}" : instanceId;
        string artifactJson = OperatorIdentityArtifactJson.Serialize(CreateArtifact(
            DateTimeOffset.UtcNow, [ProvisioningOperator(AuthorizedSubject), ProvisioningOperator(otherOperator)]));
        SetArtifactJson(_factory.DaprClient, scenario == "invalid-artifact" ? SecretMarker : artifactJson);
        var input = new TenantProvisioningWorkflowInput(workflowTenant, SecretMarker, 384,
            new ProvisioningInitiationEvidence($"system:{AuthorizedSubject}", ArtifactRevision,
                OperatorLifecycleOperation.TenantProvisioning, scenario == "other-evidence-tenant" ? "other-tenant" : workflowTenant)
            {
                Identity = scenario switch
                {
                    "other-issuer" => new("https://other.invalid", AuthorizedSubject),
                    "other-subject" => new(ServerTestBearerToken.Issuer, otherOperator),
                    "missing-identity" => null,
                    _ => new(ServerTestBearerToken.Issuer, AuthorizedSubject),
                },
            })
        {
            WorkflowInstanceId = inputId,
        };
        bool tenantScoped = scenario is "tenant-scoped" or "foreign-tenant-claim";
        if (tenantScoped)
        {
            _factory.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>(
                "statestore", $"tenant-registry-{TenantId}", cancellationToken: Arg.Any<CancellationToken>())
                .Returns(new StoredTenantRegistryEntry(new(TenantId, "A tenant", TenantStatus.Active, DateTimeOffset.UtcNow), null));
        }

        string workflowName = scenario == "other-workflow-type" ? nameof(TenantDeletionWorkflow) : nameof(TenantProvisioningWorkflow);
        WorkflowRuntimeStatus runtimeStatus = scenario is "completed" or "tenant-scoped"
            ? WorkflowRuntimeStatus.Completed : WorkflowRuntimeStatus.Running;
        _workflowClient.GetWorkflowStateAsync(instanceId, true, Arg.Any<CancellationToken>())
            .Returns(scenario == "inbox-not-visible"
                ? Task.FromException<WorkflowState>(new RpcException(new Status(StatusCode.Unknown,
                    $"inbox key {instanceId} declared in metadata is missing: {SecretMarker}")))
                : Task.FromResult(scenario == "unknown" ? null! : CreateWorkflowState(instanceId, workflowName, runtimeStatus,
                    tenantScoped ? null : input)));
        string subject = scenario switch
        {
            "other-operator" => otherOperator,
            "denying-artifact" => "unlisted-operator",
            _ => AuthorizedSubject,
        };
        string[] claims = scenario switch
        {
            "tenant-scoped" => [TenantId],
            "foreign-tenant-claim" => ["other-tenant"],
            _ => [],
        };
        WebApplicationFactory<Program> host = _defaultHost;
        using HttpClient client = CreateOperatorClient(host, subject, claims);

        using HttpResponseMessage response = await client.GetAsync(
            MemoriesRoutes.TenantProvisionStatusLocation(TenantId, instanceId), TestContext.Current.CancellationToken);

        bool allowed = scenario is "running" or "completed" or "tenant-scoped";
        response.StatusCode.ShouldBe(allowed
            ? HttpStatusCode.OK
            : scenario == "invalid-artifact" ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.Forbidden);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldNotContain(SecretMarker);
        body.ShouldNotContain(AuthorizedSubject);
        if (!allowed && scenario != "foreign-tenant-claim")
        {
            body.ShouldContain(scenario == "invalid-artifact" ? "OPERATOR_AUTHORITY_UNAVAILABLE" : "OPERATOR_FORBIDDEN");
            body.ShouldNotContain(instanceId);
            _activities.Single(item => item.OperationName == MemoriesActivitySource.TenantLifecycle)
                .GetTagItem(MemoriesActivitySource.TagTenantId).ShouldBe(RejectedTenant);
        }

        if (scenario is "invalid-artifact" or "denying-artifact" or "foreign-tenant-claim"
            or "prefix-collision" or "empty-attempt" or "invalid-attempt" or "noncanonical-attempt")
        {
            _workflowClient.ReceivedCalls().ShouldBeEmpty();
        }
        else if (scenario == "inbox-not-visible")
        {
            await _workflowClient.Received(8).GetWorkflowStateAsync(instanceId, true, Arg.Any<CancellationToken>());
        }
    }

    private static WorkflowState CreateWorkflowState(
        string instanceId, string name, WorkflowRuntimeStatus status, object? input, TenantGrantOutcome? grantOutcome = null)
    {
        JsonDaprSerializer serializer = new();
        Type metadataType = Type.GetType("Dapr.Workflow.Client.WorkflowMetadata, Dapr.Workflow", throwOnError: true)!;
        DateTime now = DateTime.UtcNow;
        object metadata = Activator.CreateInstance(metadataType, instanceId, name, status, now, now, serializer)!;
        metadataType.GetProperty("SerializedInput")!.SetValue(metadata, serializer.Serialize(input));
        if (grantOutcome is { } outcome)
        {
            metadataType.GetProperty("SerializedOutput")!.SetValue(metadata, serializer.Serialize(outcome));
        }

        return (WorkflowState)Activator.CreateInstance(typeof(WorkflowState),
            BindingFlags.Instance | BindingFlags.NonPublic, binder: null, args: [metadata], culture: null)!;
    }

    [Theory]
    [InlineData("Production", true)]
    [InlineData("Staging", true)]
    [InlineData("Development", false)]
    public async Task EventStoreRoutingConfigValidator_AutoProvisionEnabled_OnlyDevelopmentDefersUnknownTenant(
        string environmentName, bool shouldFail)
    {
        var options = Substitute.For<IOptionsMonitor<TenantEventRoutingOptions>>();
        options.CurrentValue.Returns(new TenantEventRoutingOptions
        {
            Topic = "events",
            AutoProvisionRoutedTenants = true,
            SourceToTenantMap = { ["https://source.example/"] = TenantId },
        });
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(environmentName);
        var registry = new TenantRegistryService(_factory.DaprClient, NullLogger<TenantRegistryService>.Instance, _commandStore);
        var validator = new EventStoreRoutingConfigValidator(
            options, registry, environment, NullLogger<EventStoreRoutingConfigValidator>.Instance);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        if (shouldFail)
        {
            InvalidOperationException error = await Should.ThrowAsync<InvalidOperationException>(
                () => validator.StartAsync(cancellationToken));
            error.Message.ShouldContain("1 unknown tenant(s)");
        }
        else
        {
            await validator.StartAsync(cancellationToken);
        }

        AssertNoProvisioningSideEffects();
    }

    [Fact]
    public void ProvisioningWorkflowAndAllInvokedActivities_AreRegisteredAndActivateThroughDaprFactory()
    {
        WebApplicationFactory<Program> host = _defaultHost;
        using IServiceScope scope = host.Services.CreateScope();
        IServiceProvider services = scope.ServiceProvider;
        IWorkflowsFactory factory = services.GetRequiredService<IWorkflowsFactory>();

        factory.TryCreateWorkflow(new TaskIdentifier(nameof(TenantProvisioningWorkflow)),
            services, out IWorkflow? workflow, out Exception? workflowError).ShouldBeTrue(workflowError?.ToString());
        workflow.ShouldBeOfType<AuthorizedWorkflow<TenantProvisioningWorkflow>>().Implementation.ShouldBeOfType<TenantProvisioningWorkflow>();

        Type[] activities =
        [
            typeof(InitializeTenantRegistryActivity),
            typeof(ValidateTenantProvisioningGrantActivity),
            typeof(MaterializeTenantProvisioningGrantActivity),
            typeof(VerifyTenantProvisioningGrantActivity),
            typeof(RemoveTenantProvisioningGrantActivity),
            typeof(ProvisionRediSearchActivity),
            typeof(ProvisionRedisVectorActivity),
            typeof(ProvisionFalkorDbActivity),
            typeof(VerifyTenantActivity),
            typeof(UpdateTenantStatusActivity),
            typeof(ReconcileTenantProvisioningMutationActivity),
            typeof(DeleteRediSearchIndexActivity),
            typeof(DeleteRedisVectorIndexActivity),
            typeof(DeleteFalkorDbGraphActivity),
        ];
        foreach (Type expected in activities)
        {
            factory.TryCreateActivity(new TaskIdentifier(expected.Name), services,
                out IWorkflowActivity? activity, out Exception? error).ShouldBeTrue(error?.ToString());
            activity.ShouldNotBeNull();
            activity.GetType().ShouldBe(typeof(AuthorizedActivity<>).MakeGenericType(expected));
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _timeProvider.Reset();
        _listener.Dispose();
    }

    /// <summary>Configures the Dapr secret response with a valid artifact for the named test bearer subjects.</summary>
    /// <param name="dapr">The Dapr substitute used by the test server.</param>
    /// <param name="subjects">Subjects explicitly authorized to provision tenants.</param>
    internal static void ConfigureOperatorArtifact(DaprClient dapr, params string[] subjects)
        => SetArtifactJson(dapr, OperatorIdentityArtifactJson.Serialize(
            CreateArtifact(DateTimeOffset.UtcNow, subjects.Select(ProvisioningOperator).ToArray())));

    /// <summary>Returns the expected durable binding for the test deletion operator.</summary>
    internal static TenantDeletionEvidence DeletionEvidence(string tenantId)
        => new(tenantId, "system:deleter",
            ProvisioningInitiationEvidence.FingerprintIdentity(new(ServerTestBearerToken.Issuer, "deleter")), ArtifactRevision);

    private static OperatorHumanPrincipalEntry ProvisioningOperator(string subject)
        => new(ServerTestBearerToken.Issuer, subject, $"system:{subject}", true,
            [OperatorLifecycleOperation.TenantProvisioning]);

    private static OperatorIdentityArtifact CreateArtifact(DateTimeOffset now, IReadOnlyList<OperatorHumanPrincipalEntry> operators)
        => OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: ArtifactRevision,
            publishedAtUtc: now.AddMinutes(-1),
            expiresAtUtc: now.AddHours(1),
            workloads:
            [
                new OperatorWorkloadEntry("Worker-a", "system:worker-a", false, []),
                new OperatorWorkloadEntry("worker-b", "system:worker-b", false, []),
            ],
            humanOperators: operators,
            channelRoutes: []);

    private static void SetArtifactJson(DaprClient dapr, string? json)
    {
        const string key = OperatorIdentityArtifactOptions.DefaultArtifactSecretKey;
        dapr.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                key,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(json is null ? [] : new Dictionary<string, string>(StringComparer.Ordinal) { [key] = json }));
    }

    private static HttpClient CreateOperatorClient(
        WebApplicationFactory<Program> host, string subject, string[] tenantClaims, IEnumerable<Claim>? additionalClaims = null)
    {
        HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create(subject, tenantClaims, additionalClaims));
        return client;
    }

    private static Task<HttpResponseMessage> PostTenantsAsync(HttpClient client, HttpContent content)
        => client.PostAsync(MemoriesRoutes.Tenants, content, TestContext.Current.CancellationToken);

    private WebApplicationFactory<Program> CreateHost(Action<IServiceCollection>? configure = null)
        => _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDaprWorkflowClient>();
            services.AddSingleton(_workflowClient);
            services.RemoveAll<IMemoriesCommandStore>();
            services.AddSingleton(_commandStore);
            configure?.Invoke(services);
        }));

    private async Task AssertDeniedAsync(
        HttpResponseMessage response, HttpStatusCode expectedStatus, string code, string message, string suggestion)
    {
        response.StatusCode.ShouldBe(expectedStatus);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldNotContain(SecretMarker);
        body.ShouldNotContain(TenantId);
        ErrorResponse? error = await response.Content.ReadFromJsonAsync<ErrorResponse>(
            MemoriesJsonContext.Options, TestContext.Current.CancellationToken);
        error.ShouldBe(new ErrorResponse(code, message, suggestion));

        AccessTelemetryEvent audit = _factory.AuditLogs.AccessTelemetryCaptures
            .Select(capture => capture.AuditEvent)
            .OfType<AccessTelemetryEvent>()
            .ShouldHaveSingleItem();
        audit.EventId.ShouldBe(7516);
        audit.Outcome.ShouldBe(AccessTelemetryLog.OutcomeError);
        audit.TenantId.ShouldBe(RejectedTenant);
        audit.ErrorCode.ShouldBe(code);

        Activity activity = _activities.Where(item => item.OperationName == MemoriesActivitySource.TenantLifecycle)
            .ShouldHaveSingleItem();
        activity.GetTagItem(MemoriesActivitySource.TagTenantId).ShouldBe(RejectedTenant);
        activity.GetTagItem(MemoriesActivitySource.TagErrorCode).ShouldBe(code);

        _factory.DaprClient.ReceivedCalls().ShouldNotContain(call =>
            call.GetMethodInfo().Name.StartsWith("GetState", StringComparison.Ordinal));
        AssertNoProvisioningSideEffects();
    }

    private void AssertNoProvisioningSideEffects()
    {
        _workflowClient.ReceivedCalls().ShouldBeEmpty();
        _commandStore.ReceivedCalls().ShouldBeEmpty();
        _factory.DaprClient.ReceivedCalls().ShouldNotContain(call =>
            call.GetMethodInfo().Name.StartsWith("SaveState", StringComparison.Ordinal)
            || call.GetMethodInfo().Name.StartsWith("TrySaveState", StringComparison.Ordinal)
            || call.GetMethodInfo().Name == nameof(DaprClient.ExecuteStateTransactionAsync));
        _factory.RedisDatabase.ReceivedCalls().ShouldBeEmpty();
        _factory.FalkorDbDatabase.ReceivedCalls().ShouldBeEmpty();
    }
}
