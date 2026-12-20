// <copyright file="ReIngestionEndpointE2ETests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Endpoints;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Dapr.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Tests.Authentication;
using Hexalith.Memories.Server.Tests.EventStoreIntegration;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

/// <summary>
/// API-level coverage for failed-unit re-ingestion outcomes. These tests exercise
/// the real minimal API routes and JSON contracts while replacing the coordinator dependencies.
/// </summary>
public sealed class ReIngestionEndpointE2ETests : IDisposable
{
    private const string StoreName = "statestore";
    private const string TenantId = "tenant-a";
    private const string CaseId = "case-1";

    private readonly EventStoreWebAppFactory _factory = new();
    private readonly IFailedUnitsRegistry _registry = Substitute.For<IFailedUnitsRegistry>();
    private readonly IWorkflowPayloadStore _payloadStore = Substitute.For<IWorkflowPayloadStore>();
    private readonly IIngestionWorkflowScheduler _scheduler = Substitute.For<IIngestionWorkflowScheduler>();

    public ReIngestionEndpointE2ETests()
    {
        _factory.FailedUnitsRegistryOverride = _registry;
        _factory.WorkflowPayloadStoreOverride = _payloadStore;
        _factory.IngestionWorkflowSchedulerOverride = _scheduler;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedEligibilityReturnsConflictAfterRestoringClaimInsteadOfAnApiFailure(bool bulk)
    {
        StubTenantActive();
        StubCaseExists();
        FailedUnitRecord record = CreateRecord("mu-proof", SourceType.Url);
        _registry.GetAsync(TenantId, "mu-proof", Arg.Any<CancellationToken>()).Returns(record);
        _registry.RemoveAsync(record, Arg.Any<CancellationToken>()).Returns(true);
        _scheduler.ScheduleFailedRetryAsync(Arg.Is<FailedUnitRecord>(claim => MatchesClaim(record, claim)), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<string>(new FailedRetryEligibilityException("failed-retry-inventory-proof-mismatch")));
        using HttpClient client = CreateAuthorizedClient();
        using HttpResponseMessage response = bulk
            ? await client.PostAsJsonAsync($"/api/v1/tenants/{TenantId}/cases/{CaseId}/failed-units/re-ingest", new ReIngestRequest(["mu-proof"]), MemoriesJsonContext.Options)
            : await client.PostAsync($"/api/v1/tenants/{TenantId}/cases/{CaseId}/memory-units/mu-proof/re-ingest", null);
        if (bulk)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            var result = await ReadJsonAsync<BulkReIngestionResponse>(response);
            result.Conflicted.ShouldBe(1);
            result.Errored.ShouldBe(0);
            result.Scheduled.ShouldBe(0);
            result.Units.ShouldHaveSingleItem().Outcome.ShouldBe("conflict");
        }
        else
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await ReadJsonAsync<ErrorResponse>(response)).Code.ShouldBe("RE_INGESTION_IN_PROGRESS");
        }
        await _registry.Received(1).RestoreAsync(Arg.Is<FailedUnitRecord>(claim => MatchesClaim(record, claim)), CancellationToken.None);
    }

    [Fact]
    public async Task PostReIngest_WhenNonUrlSourcePayloadUnavailable_ReturnsActionableErrorWithoutClaim()
    {
        StubTenantActive();
        _registry.GetAsync(TenantId, "mu-legacy", Arg.Any<CancellationToken>())
            .Returns(CreateRecord("mu-legacy", SourceType.File));
        using HttpClient client = CreateAuthorizedClient();

        using HttpResponseMessage response = await client.PostAsync(
            $"/api/v1/tenants/{TenantId}/cases/{CaseId}/memory-units/mu-legacy/re-ingest",
            content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorResponse error = await ReadJsonAsync<ErrorResponse>(response);
        error.Code.ShouldBe("NON_URL_REINGESTION_UNAVAILABLE");
        error.Message.ShouldBe("Cannot re-ingest this non-URL failed unit because the original source content is unavailable.");
        error.Suggestion.ShouldBe("Re-ingest from the original file or event source if available, or ingest the content again.");

        await _registry.DidNotReceive().RemoveAsync(Arg.Any<FailedUnitRecord>(), Arg.Any<CancellationToken>());
        await _scheduler.DidNotReceive().ScheduleFailedRetryAsync(Arg.Any<FailedUnitRecord>(),
            Arg.Any<IngestionInput>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PostBulkReIngest_WithMixedOutcomes_ReturnsScheduledUnsupportedMissingAndConflictCounts()
    {
        StubTenantActive();
        StubCaseExists();
        _registry.GetAsync(TenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => callInfo.ArgAt<string>(1) switch
            {
                "mu-ok" => CreateRecord("mu-ok", SourceType.Url),
                "mu-unsupported" => CreateRecord("mu-unsupported", SourceType.File),
                "mu-conflict" => CreateRecord("mu-conflict", SourceType.Url),
                _ => null,
            });
        _registry.RemoveAsync(Arg.Any<FailedUnitRecord>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => callInfo.Arg<FailedUnitRecord>().MemoryUnitId == "mu-ok");
        _scheduler
            .ScheduleFailedRetryAsync(Arg.Is<FailedUnitRecord>(failure => failure.MemoryUnitId == "mu-ok"), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>())
            .Returns("wf-mu-ok");
        using HttpClient client = CreateAuthorizedClient();
        ReIngestRequest request = new(["mu-ok", "mu-unsupported", "mu-missing", "mu-conflict"]);

        using HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/tenants/{TenantId}/cases/{CaseId}/failed-units/re-ingest",
            request,
            MemoriesJsonContext.Options);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        BulkReIngestionResponse bulk = await ReadJsonAsync<BulkReIngestionResponse>(response);
        bulk.Scheduled.ShouldBe(1);
        bulk.Unsupported.ShouldBe(1);
        bulk.NotFound.ShouldBe(1);
        bulk.Conflicted.ShouldBe(1);
        bulk.Errored.ShouldBe(0);
        bulk.Units.Select(unit => unit.Outcome).ShouldBe(
        [
            "scheduled",
            "unsupported-source-payload",
            "not-found",
            "conflict",
        ]);
        bulk.Units[0].NewWorkflowInstanceId.ShouldBe("wf-mu-ok");
        bulk.Units[1].ErrorCode.ShouldBe("NON_URL_REINGESTION_UNAVAILABLE");

        await _scheduler.Received(1).ScheduleFailedRetryAsync(Arg.Is<FailedUnitRecord>(failure => failure.MemoryUnitId == "mu-ok"),
            Arg.Any<IngestionInput>(),
            Arg.Any<CancellationToken>());
        await _registry.DidNotReceive().RemoveAsync(Arg.Is<FailedUnitRecord>(record => record.MemoryUnitId == "mu-unsupported"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PostBulkReIngest_WithLostClaimAndRegistryError_ReturnsFiveOrderedOutcomes()
    {
        StubTenantActive();
        StubCaseExists();
        FailedUnitRecord first = CreateRecord("mu-first", SourceType.Url);
        FailedUnitRecord second = CreateRecord("mu-second", SourceType.Url);
        FailedUnitRecord conflicted = CreateRecord("mu-conflicted", SourceType.Url);
        const string erroredId = "mu-errored";
        const string missingId = "mu-missing";
        const string redisError = "Test Redis write failure while removing the failed-unit claim";
        FailedUnitRecord errored = CreateRecord(erroredId, SourceType.Url);

        foreach (FailedUnitRecord record in new[] { first, second })
        {
            _registry.GetAsync(TenantId, record.MemoryUnitId, Arg.Any<CancellationToken>()).Returns(record);
            _registry.RemoveAsync(record, Arg.Any<CancellationToken>()).Returns(true);
            _scheduler.ScheduleFailedRetryAsync(Arg.Is<FailedUnitRecord>(claim => MatchesClaim(record, claim)), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>())
                .Returns($"wf-{record.MemoryUnitId}");
        }

        _registry.GetAsync(TenantId, conflicted.MemoryUnitId, Arg.Any<CancellationToken>()).Returns(conflicted);
        // A concurrent caller removed the record after this request read it but before it could claim it.
        _registry.RemoveAsync(conflicted, Arg.Any<CancellationToken>()).Returns(false);
        _registry.GetAsync(TenantId, erroredId, Arg.Any<CancellationToken>()).Returns(errored);
        _registry.RemoveAsync(errored, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<bool>(new RedisServerException(redisError)));
        using HttpClient client = CreateAuthorizedClient();
        ReIngestRequest request = new([first.MemoryUnitId, missingId, conflicted.MemoryUnitId, erroredId, second.MemoryUnitId]);

        using HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/tenants/{TenantId}/cases/{CaseId}/failed-units/re-ingest", request, MemoriesJsonContext.Options);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        BulkReIngestionResponse bulk = await ReadJsonAsync<BulkReIngestionResponse>(response);
        (bulk.Scheduled, bulk.NotFound, bulk.Conflicted, bulk.Errored, bulk.Unsupported).ShouldBe((2, 1, 1, 1, 0));
        bulk.Units.ShouldBe(
        [
            new(first.MemoryUnitId, $"wf-{first.MemoryUnitId}", "scheduled", null),
            new(missingId, null, "not-found", null),
            new(conflicted.MemoryUnitId, null, "conflict", null),
            new(erroredId, null, "error", redisError),
            new(second.MemoryUnitId, $"wf-{second.MemoryUnitId}", "scheduled", null),
        ]);
        await _registry.Received(1).RemoveAsync(conflicted, Arg.Any<CancellationToken>());
        await _scheduler.DidNotReceive().ScheduleFailedRetryAsync(
            Arg.Is<FailedUnitRecord>(record => record == conflicted || record == errored),
            Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>());
        await _registry.DidNotReceive().RestoreAsync(Arg.Any<FailedUnitRecord>(), Arg.Any<CancellationToken>());
    }

    public void Dispose() => _factory.Dispose();

    private HttpClient CreateAuthorizedClient()
    {
        HttpClient client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            ServerTestBearerToken.Create(tenants: [TenantId]));
        return client;
    }

    private void StubTenantActive()
    {
        TenantRegistryEntry entry = new(
            new TenantInfo(TenantId, TenantId, TenantStatus.Active, DateTimeOffset.UtcNow),
            WorkflowInstanceId: null);

        _factory.DaprClient
            .GetStateAsync<StoredTenantRegistryEntry?>(
                StoreName,
                Arg.Is<string>(key => key == $"tenant-registry-{TenantId}"),
                Arg.Any<ConsistencyMode?>(),
                Arg.Any<IReadOnlyDictionary<string, string>?>(),
                Arg.Any<CancellationToken>())
            .Returns(entry);
    }

    private void StubCaseExists()
        => _factory.RedisDatabase
            .HashGetAllAsync(
                Arg.Is<RedisKey>(key => key!.ToString() == $"{TenantId}:case:{CaseId}"),
                Arg.Any<CommandFlags>())
            .Returns(
            [
                new HashEntry("id", CaseId),
                new HashEntry("tenantId", TenantId),
                new HashEntry("name", "Retry Case"),
                new HashEntry("status", nameof(CaseStatus.Active)),
                new HashEntry("createdAt", "2026-07-05T10:00:00+00:00"),
                new HashEntry("lastUpdated", "2026-07-05T10:00:00+00:00"),
            ]);

    private static FailedUnitRecord CreateRecord(string memoryUnitId, SourceType sourceType)
        => new(
            TenantId,
            CaseId,
            memoryUnitId,
            sourceType == SourceType.Url ? $"https://example.test/{memoryUnitId}" : $"file:///{memoryUnitId}.txt",
            sourceType,
            "operator@example.com",
            sourceType == SourceType.Url ? null : "text/plain",
            "embedding",
            "PROVIDER_500",
            "provider failed",
            1,
            LastRetryAt: null,
            DateTimeOffset.Parse("2026-07-05T10:05:00+00:00"),
            SourcePayloadReference: null,
            Metadata: null);

    private static async Task<T> ReadJsonAsync<T>(HttpResponseMessage response)
        where T : class
    {
        string body = await response.Content.ReadAsStringAsync();
        T? value = JsonSerializer.Deserialize<T>(body, MemoriesJsonContext.Options);
        value.ShouldNotBeNull();
        return value;
    }

    private static bool MatchesClaim(FailedUnitRecord failure, FailedUnitRecord claim)
        => claim.RetryAttemptId?.StartsWith("retry-", StringComparison.Ordinal) == true
            && claim with { RetryAttemptId = null } == failure;
}
