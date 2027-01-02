// <copyright file="CaseProducerErasureIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Indexing;

using Dapr.Workflow;

using Hexalith.EventStore.Client.Queries;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Ingestion;
using Microsoft.AspNetCore.DataProtection;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Cases;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Identifiers;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Workflows.Contracts;

using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging.Abstractions;

using NRedisStack.RedisStackCommands;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

/// <summary>Verifies case discovery, terminal fences and physical erasure across ordinary producers.</summary>
[Trait("Category", "Integration")]
public sealed class CaseProducerErasureIntegrationTests(RedisStackFixture redis, DaprStateSidecarFixture sidecar, FalkorDbFixture graph)
    : IClassFixture<RedisStackFixture>, IClassFixture<DaprStateSidecarFixture>, IClassFixture<FalkorDbFixture>
{
    private readonly string _tenant = "a" + Guid.NewGuid().ToString("N")[..19];
    private readonly string _caseId = CaseAndMemoryUnitIdIssuer.Issue();
    private readonly ICaseProjectionWorkflowScheduler _schedules = Substitute.For<ICaseProjectionWorkflowScheduler>();
    private readonly IOptions<IngestionSettings> _settings = Options.Create(new IngestionSettings
    {
        OwnershipGeneration = Guid.NewGuid().ToString("N"),
        OwnershipWriterExclusionEvidenceId = "disposable-owner",
    });

    /// <summary>A URL producer has no source reference when admitted and can fetch before, during or after closure.</summary>
    [Theory]
    [InlineData("early")]
    [InlineData("late")]
    [InlineData("pending")]
    public async Task OrdinaryUrlBytesCannotOutliveCaseClosure(string order)
    {
        var token = TestContext.Current.CancellationToken;
        string unit = CaseAndMemoryUnitIdIssuer.Issue(), foreign = "b" + Guid.NewGuid().ToString("N")[..19];
        var db = await PrepareAsync();
        var store = Inventory();
        var url = File(0) with { SourceUri = "https://example.com/doc", SourceType = SourceType.Url, ContentBytes = null };
        await store.AdmitAsync(unit, url, token, ownershipGeneration: _settings.Value.OwnershipGeneration);
        await store.SetSchedulingAsync(_tenant, url.SourceUri, unit, "Scheduling", token);
        await store.SetSchedulingAsync(_tenant, url.SourceUri, unit, "Scheduled", token);
        await store.RecordCandidateAsync(_tenant, url.SourceUri, unit, unit, token);

        var payloads = Payloads(redis.Connection);
        await store.AdmitAsync(unit, url with { TenantId = foreign }, token);
        var peer = await payloads.SaveAsync(foreign, unit, WorkflowPayloadKind.FetchedUrlBytes, new byte[] { 1, 2, 3 }, cancellationToken: token);
        var expected = peer with { TenantId = _tenant };
        var service = Service(redis.Connection);
        (await service.DeleteMemoryUnitAsync(_tenant, "foreign", unit, token)).ShouldBeFalse();
        (await service.DeleteMemoryUnitAsync(_tenant, _caseId, unit, token)).ShouldBeTrue();
        var job = await AcceptAsync(service, token);
        job.MemoryUnitIds.ShouldHaveSingleItem().ShouldBe(unit);
        var delete = Deletion();
        var fetcher = Substitute.For<IUrlContentFetcher>();
        fetcher.FetchAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>()).Returns(new UrlFetchResult([1, 2, 3], "text/plain", 3, url.SourceUri, 200));
        var gate = new PerTenantConcurrencyGate(_settings, NullLogger<PerTenantConcurrencyGate>.Instance);
        bool interrupted = false;
        if (order == "pending")
        {
            var connection = Substitute.For<IConnectionMultiplexer>();
            connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(RetryDatabaseInterception.Create(db,
                (script, _) => !interrupted && script.Contains("HDEL',KEYS[2]", StringComparison.Ordinal), async () =>
                {
                    interrupted = true;
                    (await Should.ThrowAsync<InvalidOperationException>(() => delete.RunAsync(null!, job)))
                        .Message.ShouldBe("workflow-payload-write-completion-unresolved");
                    (await db.KeyExistsAsync($"{_tenant}:case:{_caseId}")).ShouldBeTrue();
                }));
            payloads = Payloads(connection);
        }

        var fetch = new FetchUrlActivity(fetcher, gate, NullLogger<FetchUrlActivity>.Instance, payloads);
        Task<UrlFetchResult> FetchAsync() => fetch.RunAsync(Substitute.For<WorkflowActivityContext>(), new(url.SourceUri, unit, _tenant));
        if (order == "early")
        {
            (await FetchAsync()).PayloadReference.ShouldBe(expected);
            (await payloads.ReadAsync(expected, _tenant, unit, WorkflowPayloadKind.FetchedUrlBytes, token)).ShouldBe([1, 2, 3]);
        }
        if (order == "pending")
        {
            (await Should.ThrowAsync<InvalidOperationException>(FetchAsync)).Message.ShouldBe("workflow-payload-unit-erased");
            interrupted.ShouldBeTrue();
        }
        (await delete.RunAsync(null!, job)).ShouldBeTrue();
        (await Should.ThrowAsync<InvalidOperationException>(FetchAsync)).Message.ShouldBe("workflow-payload-unit-erased");
        (await db.KeyExistsAsync($"{_tenant}:case:{_caseId}")).ShouldBeFalse();
        (await db.KeyExistsAsync(TenantIngestionOwnership.FileCandidates(_tenant))).ShouldBeFalse();
        (await db.SetLengthAsync(WorkflowPayloadLedger.Key(_tenant, unit))).ShouldBe(0);
        (await db.HashLengthAsync(WorkflowPayloadLedger.PendingKey(_tenant, unit))).ShouldBe(0);
        (await Should.ThrowAsync<WorkflowPayloadException>(() => payloads.ReadAsync(expected, _tenant, unit, WorkflowPayloadKind.FetchedUrlBytes, token)))
            .ErrorCode.ShouldBe("PAYLOAD_NOT_FOUND");
        (await payloads.ReadAsync(peer, foreign, unit, WorkflowPayloadKind.FetchedUrlBytes, token)).ShouldBe([1, 2, 3]);
    }

    /// <summary>At either documented limit the first refused producer cannot prevent an exact, retryable case drain.</summary>
    [Theory]
    [InlineData(8192, false)]
    [InlineData(7281, true)]
    public async Task FullOwnershipRegistryRemainsErasable(int count, bool completed)
    {
        var token = TestContext.Current.CancellationToken;
        var db = await PrepareAsync();
        var store = Inventory();
        var units = Enumerable.Range(0, count).Select(_ => CaseAndMemoryUnitIdIssuer.Issue()).ToArray();
        foreach (var batch in Enumerable.Range(0, count).Chunk(128))
        {
            await Task.WhenAll(batch.Select(async i =>
            {
                var file = File(i);
                await store.AdmitAsync(units[i], file, token, ownershipGeneration: _settings.Value.OwnershipGeneration);
                if (completed) { await store.CompleteAsync(_tenant, file.SourceUri, units[i], _caseId, units[i], token); }
            }));
        }
        (await db.SetLengthAsync(TenantIngestionOwnership.Key(_tenant))).ShouldBe(completed ? 65529 : 65536);
        (await Should.ThrowAsync<InvalidOperationException>(() => store.AdmitAsync(CaseAndMemoryUnitIdIssuer.Issue(), File(count), token)))
            .Message.ShouldEndWith("tenant-ingestion-ownership-capacity");
        var service = Service(redis.Connection);
        (await service.DeleteMemoryUnitAsync(_tenant, _caseId, units[0], token)).ShouldBeTrue();
        var job = await AcceptAsync(service, token);
        job.MemoryUnitIds.ShouldBe(units.Order(StringComparer.Ordinal));
        (await Deletion().RunAsync(null!, job)).ShouldBeTrue();
        (await db.KeyExistsAsync($"{_tenant}:case:{_caseId}")).ShouldBeFalse();
        (await db.SortedSetLengthAsync(TenantIngestionOwnership.FileCandidates(_tenant))).ShouldBe(0);
        foreach (var page in units.Chunk(256))
        {
            var tombstones = await db.StringGetAsync(page.Select(unit => (RedisKey)SourcePublicationVisibility.Tombstone(_tenant, unit)).ToArray());
            tombstones.All(value => value == "case:" + _caseId).ShouldBeTrue();
            (await db.KeyExistsAsync(page.Select(unit => (RedisKey)UnitOwnershipAuthority.ProducerScopeKey(_tenant, unit)).ToArray())).ShouldBe(page.Length);
        }
        if (completed)
        {
            (await store.ReadAsync(_tenant, File(count - 1).SourceUri, null, 10, token)).Entries.Single().State.ShouldBe("Deleted");
        }
    }

    /// <summary>Interrupted discovery and a producer racing a complete page cannot truncate the next deletion.</summary>
    [Fact]
    public async Task CaseDiscoveryPagesPastPublicationLimitAndRetriesWithoutReopeningAdmission()
    {
        var token = TestContext.Current.CancellationToken;
        var db = await PrepareAsync();
        var store = Inventory();
        string[] units = [.. Enumerable.Range(0, 4097).Select(_ => CaseAndMemoryUnitIdIssuer.Issue()).Order(StringComparer.Ordinal)];
        foreach (var batch in Enumerable.Range(1, 4096).Chunk(128))
        {
            await Task.WhenAll(batch.Select(i => store.AdmitAsync(units[i], File(i), token, ownershipGeneration: _settings.Value.OwnershipGeneration)));
        }
        var interrupted = Substitute.For<IConnectionMultiplexer>();
        int pages = 0;
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
        interrupted.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(RetryDatabaseInterception.Create(db, (_, _) => false,
            () => Task.CompletedTask, observe: name =>
            {
                if (name == nameof(IDatabase.SortedSetRangeByValueAsync) && ++pages == 2) { cancel.Cancel(); }
            }));
        await Should.ThrowAsync<OperationCanceledException>(() => Service(interrupted).DeleteCaseAsync(_tenant, _caseId, cancel.Token));
        pages.ShouldBe(2);
        _schedules.ReceivedCalls().ShouldBeEmpty();

        var service = Service(redis.Connection);
        var original = await AcceptAsync(service, token);
        original.MemoryUnitIds.ShouldBe(units.Skip(1));
        await store.AdmitAsync(units[0], File(0), token, ownershipGeneration: _settings.Value.OwnershipGeneration);
        (await service.DeleteMemoryUnitAsync(_tenant, _caseId, units[0], token)).ShouldBeTrue();
        (await new MarkCaseDeletingActivity(redis.Connection).RunAsync(null!, new(_tenant, _caseId))).ShouldBeTrue();
        (await Should.ThrowAsync<RedisServerException>(() => store.AdmitAsync(CaseAndMemoryUnitIdIssuer.Issue(), File(4097), token)))
            .Message.ShouldContain("source-inventory-case-erased");
        var retry = await AcceptAsync(service, token);
        retry.MemoryUnitIds.ShouldBe(units);
        (await db.HashGetAsync($"{_tenant}:case:{_caseId}", "status")).ToString().ShouldBe("deleting");
        (await db.SortedSetLengthAsync(TenantIngestionOwnership.FileCandidates(_tenant))).ShouldBe(4097);
    }

    /// <summary>Materialized syntax and graph rows remain discoverable across pages, including when admission is already closed.</summary>
    [Fact]
    public async Task MaterializedCaseRequiresCurrentOwnershipAcrossAllPages()
    {
        var token = TestContext.Current.CancellationToken;
        var db = await PrepareAsync();
        var store = Inventory();
        string[] units = [.. Enumerable.Range(0, 257).Select(_ => CaseAndMemoryUnitIdIssuer.Issue()).Order(StringComparer.Ordinal)];
        foreach (var batch in units.Chunk(16))
        {
            await Task.WhenAll(batch.Select(async unit =>
            {
                await OwnedSemanticInventory.ReconcileAsync(db, _tenant, unit);
                await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(_tenant, unit),
                    [new("tenantId", _tenant), new("caseId", _caseId), new("id", unit)]);
            }));
        }
        var target = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(_tenant);
        await target.QueryAsync("UNWIND $ids AS id CREATE (:MemoryUnit {id:id, caseId:$case})",
            new Dictionary<string, object> { ["ids"] = units, ["case"] = _caseId });
        var service = Service(redis.Connection);
        (await service.TryDeleteCaseAsync(_tenant, "missing", token)).ShouldBe(false);
        string foreign = UnitOwnershipAuthority.ProducerScopeKey(_tenant, units[^1]);
        await db.StringSetAsync(foreign, UnitOwnershipAuthority.ProducerScope(_tenant, units[^1], "foreign", string.Empty));
        (await service.TryDeleteCaseAsync(_tenant, _caseId, token)).ShouldBeNull();
        _schedules.ReceivedCalls().ShouldBeEmpty();
        await db.KeyDeleteAsync(foreign);
        var job = await AcceptAsync(service, token);
        job.MemoryUnitIds.ShouldBe(units);
        (await new MarkCaseDeletingActivity(redis.Connection).RunAsync(null!, new(_tenant, _caseId))).ShouldBeTrue();
        var interrupted = Substitute.For<IConnectionMultiplexer>();
        int fences = 0;
        interrupted.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(RetryDatabaseInterception.Create(db,
            (_, args) => args.Length > 16 && args[16] == "fence" && Interlocked.Increment(ref fences) == 257,
            () => throw new TimeoutException("last page interrupted")));
        var partial = new DeleteCaseProjectionActivity(interrupted, graph.Connection, new GraphQueryBuilder(), store,
            payloadStore: Payloads(redis.Connection), workflowClient: Substitute.For<IDaprWorkflowClient>());
        await Should.ThrowAsync<TimeoutException>(() => partial.RunAsync(null!, job));
        (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildSyntacticKey(_tenant, units[0]))).ShouldBeFalse();
        (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildSyntacticKey(_tenant, units[^1]))).ShouldBeTrue();
        await Should.ThrowAsync<RedisServerException>(() => store.AdmitAsync(CaseAndMemoryUnitIdIssuer.Issue(), File(0), token));
        (await Deletion().RunAsync(null!, job)).ShouldBeTrue();
        (await db.KeyExistsAsync(units.Select(unit => (RedisKey)IndexSchemaDefinitions.BuildSyntacticKey(_tenant, unit)).ToArray())).ShouldBe(0);
        (await target.QueryAsync("MATCH (m:MemoryUnit) RETURN m.id")).Count.ShouldBe(0);
        (await db.KeyExistsAsync($"{_tenant}:case:{_caseId}")).ShouldBeFalse();
    }

    private async Task<IDatabase> PrepareAsync()
    {
        var db = redis.Connection.GetDatabase();
        // This class owns a separate fixture because the capacity cases retain
        // thousands of terminal markers. Subsequent indexes scan those keys too.
        string index = IndexSchemaDefinitions.GetSyntacticIndexName(_tenant);
        db.FT().Create(index, IndexSchemaDefinitions.CreateSyntacticParams(_tenant), IndexSchemaDefinitions.CreateSyntacticSchema());
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(30));
        while (true)
        {
            var info = (RedisResult[])(await db.ExecuteAsync("FT.INFO", index).WaitAsync(budget.Token))!;
            int status = Array.FindIndex(info, field => field.ToString() == "indexing");
            if (status >= 0 && status + 1 < info.Length && info[status + 1].ToString() == "0") { break; }
            await Task.Delay(50, budget.Token);
        }
        await db.HashSetAsync($"{_tenant}:case:{_caseId}", "name", "test");
        return db;
    }

    private IngestionInput File(int number) => new()
    {
        TenantId = _tenant, CaseId = _caseId, SourceUri = $"urn:synthetic:case-{number}", SourceType = SourceType.File,
        IngestedBy = "actor", ContentType = "text/plain", ContentBytes = [1, 2, 3],
    };

    private SourceInventoryStore Inventory() => new(redis.Connection, new QueryCursorCodec(new EphemeralDataProtectionProvider(), "ordinary"), _settings);

    private DaprWorkflowPayloadStore Payloads(IConnectionMultiplexer connection)
        => new(sidecar.DaprClient, Options.Create(new WorkflowPayloadStoreOptions()), TimeProvider.System, connection);

    private CaseService Service(IConnectionMultiplexer connection) => new(connection, graph.Connection, new GraphQueryBuilder(),
        new CaseActivityService(connection, NullLogger<CaseActivityService>.Instance), null!,
        Substitute.For<Dapr.Actors.Client.IActorProxyFactory>(), NullLogger<CaseService>.Instance, Substitute.For<IMemoriesCommandStore>(), _schedules);

    private DeleteCaseProjectionActivity Deletion() => new(redis.Connection, graph.Connection, new GraphQueryBuilder(), Inventory(),
        payloadStore: Payloads(redis.Connection), workflowClient: Substitute.For<IDaprWorkflowClient>());

    private async Task<CaseDeletionProjectionInput> AcceptAsync(CaseService service, CancellationToken token)
    {
        (await service.TryDeleteCaseAsync(_tenant, _caseId, token)).ShouldBe(true);
        return _schedules.ReceivedCalls().Last().GetArguments()[2].ShouldBeOfType<CaseDeletionProjectionInput>();
    }
}
