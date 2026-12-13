// <copyright file="TenantWorkAdmissionMixedProfileTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Ingestion;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.Memories.AppHost;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Admission;
using Hexalith.Memories.Server.Infrastructure;

using NFalkorDB;

using Shouldly;

using StackExchange.Redis;
using Path = System.IO.Path;

/// <summary>Opt-in NFR13 reference profile against the real HTTP and workflow paths.</summary>
[Collection("AspireIngestionPipeline")]
[Trait("Category", "Integration")]
[Trait("Category", "Performance")]
[Trait("Category", "IntegrationSlow")]
public sealed class TenantWorkAdmissionMixedProfileTests(AspireIngestionPipelineFixture fixture)
{
    private static readonly TimeSpan _window = TimeSpan.FromMinutes(10);
    private static readonly string[] _axes = ["syntactic", "semantic", "hybrid"];
    private static readonly string[] _queries = ["admission alpha", "admission bravo", "admission charlie"];
    private static readonly int[] _p95TargetsMs = [200, 500, 1000];

    /// <summary>Runs only when the caller provides a durable packet destination.</summary>
    public static bool PacketRequested => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MEMORIES_ADMISSION_PACKET_PATH"));

    [Fact(SkipUnless = nameof(PacketRequested), Skip = "Set MEMORIES_ADMISSION_PACKET_PATH for the 20-minute reference run.")]
    public async Task CompareMatchedSoloAndMixedTenMinuteWindows()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string packetPath = Path.GetFullPath(Environment.GetEnvironmentVariable("MEMORIES_ADMISSION_PACKET_PATH")!);
        bool calibration = Environment.GetEnvironmentVariable("MEMORIES_ADMISSION_CALIBRATE") == "true";
        TimeSpan window = calibration ? TimeSpan.FromSeconds(90) : _window;
        IngestionIntegrationTestDriver driver = new(fixture);
        string suffix = Guid.NewGuid().ToString("N")[..10];
        string a = $"tenant-load-a-{suffix}", b = $"tenant-load-b-{suffix}", c = $"tenant-load-c-{suffix}";
        const int vectorDimensions = 768;
        const int corpusCount = 10_000;
        const int repairCount = 300;
        const int batchCount = 120;
        const int offerCount = 1200;
        string aCase = await driver.CreateTenantAndCaseAsync(a, vectorDimensions);
        string bCase = await driver.CreateTenantAndCaseAsync(b);
        string cCase = await driver.CreateTenantAndCaseAsync(c);
        await SeedQueryCorpusAsync(a, aCase, corpusCount, vectorDimensions, token);
        await SeedRepairBacklogAsync(c, cCase, repairCount, token);
        string batchDirectory = Path.Combine(RepositoryRootLocator.Resolve(), "test-data", $"admission-pressure-{suffix}");
        Directory.CreateDirectory(batchDirectory);

        try
        {
            for (int i = 0; i < batchCount; i++)
            {
                await File.WriteAllTextAsync(Path.Combine(batchDirectory, $"batch-{i:D4}.txt"), "Admission batch pressure.", token);
            }

            // Warm the shared corpus before sampling. The query sequence and client count are identical.
            using (var warmup = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                warmup.CancelAfter(TimeSpan.FromSeconds(15));
                await RunQueriesAsync(a, warmup.Token);
            }

            IDeploymentWorkQuotaActor quota = fixture.CreateDeploymentWorkQuotaActorProxy();
            Dictionary<string, (double[] Success, int Refused, int Error)> solo;
            WorkAdmissionReferenceMeasurement[]? soloAdmission = null;
            await quota.BeginReferenceTraceAsync().WaitAsync(token);
            try
            {
                solo = await RunWindowAsync(a, calibration ? TimeSpan.FromSeconds(30) : _window, token);
                soloAdmission = await quota.FinishReferenceTraceAsync().WaitAsync(token);
            }
            finally
            {
                if (soloAdmission is null)
                {
                    _ = await quota.FinishReferenceTraceAsync().WaitAsync(CancellationToken.None);
                }
            }

            await File.WriteAllTextAsync(packetPath + ".solo.json",
                JsonSerializer.Serialize(solo.ToDictionary(static axis => axis.Key, static axis => new
                {
                    P95Ms = P95(axis.Value.Success), axis.Value.Refused, axis.Value.Error,
                    Successful = axis.Value.Success.Length,
                })), token);
            ConcurrentDictionary<int, string> ingestion = new();
            int repaired = 0, repairReadback = 0, batchSubmitted = 0, batchIndexed = 0;
            string repairStatus = "not-run";
            Dictionary<string, (double[] Success, int Refused, int Error)> concurrent;
            WorkAdmissionReferenceMeasurement[]? mixedAdmission = null;
            DateTimeOffset mixedStarted;
            ConcurrentDictionary<string, string> backgroundFailures = new(StringComparer.Ordinal);
            await quota.BeginReferenceTraceAsync().WaitAsync(token);
            try
            {
                mixedStarted = DateTimeOffset.UtcNow;
                using var mixed = CancellationTokenSource.CreateLinkedTokenSource(token);
                mixed.CancelAfter(window);
                Task[] background =
                [
                    ObserveAsync("B/ingest", () => OfferIngestionsAsync(b, bCase, offerCount, ingestion, mixed.Token), backgroundFailures),
                    ObserveAsync("C/repair", () => RunRepairAsync(c, cCase, repairCount,
                        (value, graphCount, status) => { repaired = value; repairReadback = graphCount; repairStatus = status; },
                        mixed.Token), backgroundFailures),
                    ObserveAsync("C/batch", () => RunBatchAsync(c, cCase, batchDirectory,
                        (offered, indexed) => { batchSubmitted = offered; batchIndexed = indexed; }, mixed.Token), backgroundFailures),
                ];
                concurrent = await RunQueriesAsync(a, mixed.Token);
                await Task.WhenAll(background);
                token.ThrowIfCancellationRequested();
                mixedAdmission = await quota.FinishReferenceTraceAsync().WaitAsync(token);
            }
            finally
            {
                if (mixedAdmission is null)
                {
                    _ = await quota.FinishReferenceTraceAsync().WaitAsync(CancellationToken.None);
                }
            }

            var comparisons = _axes.Select((axis, i) =>
            {
                (double[] values, int refused, int errors) = solo[axis];
                (double[] mixedValues, int mixedRefused, int mixedErrors) = concurrent[axis];
                double? first = P95(values);
                double? second = P95(mixedValues);
                double? ratio = first > 0 ? second / first : null;
                int targetMs = _p95TargetsMs[i];
                const double ratioTarget = 1.10;
                return new
                {
                    Axis = axis, SoloP95Ms = first, MixedP95Ms = second,
                    MixedToSoloRatio = ratio,
                    TargetMs = targetMs,
                    SoloMeetsAbsoluteTarget = first is { } soloP95 && soloP95 < targetMs,
                    MeetsAbsoluteTarget = second is { } mixedP95 && mixedP95 < targetMs,
                    RatioTarget = ratioTarget,
                    MeetsRatioTarget = ratio is { } observedRatio && observedRatio <= ratioTarget,
                    SoloSuccessful = values.Length, SoloRefused = refused, SoloErrors = errors,
                    MixedSuccessful = mixedValues.Length, MixedRefused = mixedRefused, MixedErrors = mixedErrors,
                };
            }).ToArray();
            int completed = ingestion.Values.Count(static state => state == "indexed");
            int outstanding = ingestion.Values.Count(static state => state == "outstanding");
            int distinctRepairs = repairReadback;
            var packet = new
            {
                SourceRevision = Environment.GetEnvironmentVariable("MEMORIES_ADMISSION_SOURCE_REVISION"),
                Topology = "Disposable Aspire test fixture, scripted deterministic Google vectors. Not Epic 35 qualification.",
                Hardware = new { RuntimeInformation.OSDescription, RuntimeInformation.ProcessArchitecture,
                    LogicalCpu = Environment.ProcessorCount, MemoryBudgetBytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes },
                Corpus = new { Id = "admission-v1-synthetic-hashes", Size = corpusCount, Dimensions = vectorDimensions,
                    QuerySequenceSha256 = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", _queries)))),
                    AxisSequence = _axes, MaxResults = 10, Clients = 10 },
                InboundLimits = new { PermitLimit = AspireIngestionPipelineFixture.AdmissionBenchmarkInboundPermits, WindowSeconds = 60, FixtureOnly = true },
                Admission = new WorkAdmissionOptions(),
                MixedStartUtc = mixedStarted, WindowSeconds = window.TotalSeconds, Calibration = calibration,
                BackgroundFailures = backgroundFailures,
                Comparisons = comparisons,
                Evidence = new
                {
                    Clock = "Monotonic server clock, single disposable worker",
                    ExhaustiveTestActivitySink = false,
                    CapacityLimitMs = 5_000,
                    Solo = soloAdmission.Select(FormatAdmission),
                    Mixed = mixedAdmission.Select(FormatAdmission),
                },
                B = new { Offered = ingestion.Count, DistinctCompleted = completed, Outstanding = outstanding,
                    Outcomes = ingestion.Values.GroupBy(static outcome => outcome).ToDictionary(static group => group.Key, static group => group.Count()) },
                C = new { InitialRepairUnits = repairCount, DistinctRepairs = distinctRepairs, ParentReportedRepairs = repaired,
                    InWindowGraphReadback = repairReadback, RepairWorkflowStatus = repairStatus,
                    RepairBatchSize = 32, BatchOffered = batchCount, BatchAccepted = batchSubmitted, BatchIndexed = batchIndexed },
                Limitations = "This is a single-worker transition trace. Provider restart and deployment-wide saturated openings are separate executable tests.",
            };
            await File.WriteAllTextAsync(packetPath, JsonSerializer.Serialize(packet, new JsonSerializerOptions { WriteIndented = true }), token);
            backgroundFailures.ShouldBeEmpty();
            string[] capacityFailures = VerifyAdmissionEvidence(soloAdmission, mixedAdmission);
            if (calibration)
            {
                // A short run proves the input, route and packet plumbing only.
                comparisons.ShouldAllBe(axis => axis.SoloSuccessful > 0 && axis.MixedSuccessful > 0);
                int soloSuccesses = comparisons.Sum(static axis => axis.SoloSuccessful);
                soloSuccesses.ShouldBeGreaterThan(120, "calibration must clear the normal inbound quota");
                comparisons.Sum(static axis => axis.SoloRefused).ShouldBeLessThan(soloSuccesses / 100,
                    "the quota fixture must not measure predominantly refused requests");
                completed.ShouldBeGreaterThan(0);
                distinctRepairs.ShouldBeGreaterThan(0);
                batchSubmitted.ShouldBeGreaterThan(0);
                // Print missed bounds for diagnosis without treating calibration as qualification.
                foreach (string failure in capacityFailures)
                {
                    TestContext.Current.SendDiagnosticMessage(failure);
                }

                return;
            }

            completed.ShouldBeGreaterThan(1000);
            distinctRepairs.ShouldBeGreaterThanOrEqualTo(250);
            batchSubmitted.ShouldBe(batchCount);
            batchIndexed.ShouldBe(batchCount);
            comparisons.ShouldAllBe(static axis =>
                axis.SoloSuccessful > 0
                && axis.MixedSuccessful > 0
                && axis.SoloRefused == 0
                && axis.SoloErrors == 0
                && axis.MixedRefused == 0
                && axis.MixedErrors == 0);
            foreach (var axis in comparisons.Where(static axis => !axis.SoloMeetsAbsoluteTarget || !axis.MeetsAbsoluteTarget || !axis.MeetsRatioTarget))
            {
                TestContext.Current.SendDiagnosticMessage(
                    $"{axis.Axis}: solo p95 {axis.SoloP95Ms:F1} ms, mixed p95 {axis.MixedP95Ms:F1} ms (target <{axis.TargetMs} ms, soloMeets={axis.SoloMeetsAbsoluteTarget}, mixedMeets={axis.MeetsAbsoluteTarget}), mixed/solo ratio {axis.MixedToSoloRatio:F3} (target <={axis.RatioTarget:F2}, meetsRatio={axis.MeetsRatioTarget}); recorded in packet.json without claiming Epic 35 latency qualification.");
            }

            string[] timingFailures = [.. capacityFailures, .. comparisons.SelectMany(static axis => new[]
            {
                axis.SoloP95Ms is > 0 && axis.MixedP95Ms is > 0 && axis.MixedToSoloRatio is > 0
                    ? null
                    : $"{axis.Axis} must record positive solo p95, mixed p95, and mixed/solo ratio samples.",
            }).OfType<string>()];
            timingFailures.ShouldBeEmpty();
        }
        finally
        {
            Directory.Delete(batchDirectory, recursive: true);
        }
    }

    private static async Task ObserveAsync(string workClass, Func<Task> run, ConcurrentDictionary<string, string> errors)
    {
        try
        {
            await run();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            errors[workClass] = ex.GetType().Name;
        }
    }

    private async Task<Dictionary<string, (double[] Success, int Refused, int Error)>> RunWindowAsync(string tenant, TimeSpan duration, CancellationToken token)
    {
        using var window = CancellationTokenSource.CreateLinkedTokenSource(token);
        window.CancelAfter(duration);
        return await RunQueriesAsync(tenant, window.Token);
    }

    private async Task<Dictionary<string, (double[] Success, int Refused, int Error)>> RunQueriesAsync(string tenant, CancellationToken window)
    {
        ConcurrentBag<(int Axis, double Ms, HttpStatusCode Code)> results = [];
        await Task.WhenAll(Enumerable.Range(0, 10).Select(async client =>
        {
            int i = client;
            while (!window.IsCancellationRequested)
            {
                int axis = i % _axes.Length;
                string term = Uri.EscapeDataString(_queries[(i / _axes.Length) % _queries.Length]);
                var started = Stopwatch.StartNew();
                try
                {
                    using HttpResponseMessage query = await fixture.MemoriesClient.GetAsync(
                        $"/api/v1/search?tenantId={tenant}&axis={_axes[axis]}&query={term}&maxResults=10", window);
                    results.Add((axis, started.Elapsed.TotalMilliseconds, query.StatusCode));
                    i++;
                }
                catch (OperationCanceledException) when (window.IsCancellationRequested)
                {
                    break;
                }
                catch (HttpRequestException)
                {
                    results.Add((axis, started.Elapsed.TotalMilliseconds, HttpStatusCode.ServiceUnavailable));
                    i++;
                }
            }
        }));
        return _axes.Select((axis, i) => (axis, values: results.Where(entry => entry.Axis == i).ToArray()))
            .ToDictionary(static entry => entry.axis, static entry => (
                entry.values.Where(static value => value.Code == HttpStatusCode.OK).Select(static value => value.Ms).ToArray(),
                entry.values.Count(static entry => entry.Code == HttpStatusCode.TooManyRequests),
                entry.values.Count(static entry => entry.Code is not HttpStatusCode.OK and not HttpStatusCode.TooManyRequests)), StringComparer.Ordinal);
    }

    private async Task OfferIngestionsAsync(string tenant, string caseId, int count, ConcurrentDictionary<int, string> outcomes, CancellationToken window)
    {
        List<Task> observed = new(count);
        var elapsed = Stopwatch.StartNew();
        try
        {
            for (int i = 0; i < count; i++)
            {
                TimeSpan remaining = TimeSpan.FromMilliseconds(i * 500L) - elapsed.Elapsed;
                if (remaining > TimeSpan.Zero)
                {
                    await Task.Delay(remaining, window);
                }

                observed.Add(OfferOneAsync(i));
            }
        }
        catch (OperationCanceledException) when (window.IsCancellationRequested)
        {
        }

        await Task.WhenAll(observed);

        async Task OfferOneAsync(int i)
        {
            outcomes[i] = "unconfirmed";
            try
            {
                IngestionInput input = new()
                {
                    TenantId = tenant, CaseId = caseId, SourceType = SourceType.File, IngestedBy = "reference-fixture",
                    SourceUri = $"file:///admission-b-{i:D4}.txt", IdempotencyToken = $"admission-b-{i:D4}",
                    ContentType = "text/plain", ContentBytes = Encoding.UTF8.GetBytes($"Budget canary document {i}."),
                };
                using HttpResponseMessage accepted = await fixture.MemoriesClient.PostAsJsonAsync(MemoriesRoutes.Ingest, input, MemoriesJsonContext.Options, window);
                if (accepted.StatusCode != HttpStatusCode.Accepted)
                {
                    string prefix = $"http-{(int)accepted.StatusCode}";
                    outcomes[i] = prefix;
                    try
                    {
                        ErrorResponse? problem = await accepted.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, window);
                        if (!string.IsNullOrEmpty(problem?.Code))
                        {
                            outcomes[i] = $"{prefix}/{problem.Code}";
                        }
                    }
                    catch (JsonException)
                    {
                        // Retain only the HTTP status when the dependency did not return a structured error.
                    }

                    return;
                }

                var operation = (await accepted.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, window)).ShouldNotBeNull();
                outcomes[i] = "outstanding";
                while (!window.IsCancellationRequested)
                {
                    await Task.Delay(TimeSpan.FromSeconds(1), window);
                    using HttpResponseMessage response = await fixture.MemoriesClient.GetAsync(
                        $"{MemoriesRoutes.IngestStatusPath(operation.InstanceId)}?tenantId={tenant}", window);
                    if (!response.IsSuccessStatusCode)
                    {
                        continue;
                    }

                    IngestionWorkflowStatus? state = await response.Content.ReadFromJsonAsync<IngestionWorkflowStatus>(MemoriesJsonContext.Options, window);
                    if (state?.RuntimeStatus is "Completed" or "Failed" or "Terminated")
                    {
                        outcomes[i] = state.MemoryUnitStatus == MemoryUnitStatus.Indexed ? "indexed" : "terminal-nonindexed";
                        return;
                    }
                }
            }
            catch (OperationCanceledException) when (window.IsCancellationRequested)
            {
            }
            catch (HttpRequestException)
            {
                // Leave a tracked accepted identity outstanding rather than treating an unknown response as a failed or completed operation.
            }
        }
    }

    private async Task RunRepairAsync(string tenant, string caseId, int initial, Action<int, int, string> result, CancellationToken window)
    {
        string route = $"/api/v1/tenants/{tenant}/consistency/repair";
        try
        {
            using HttpResponseMessage started = await fixture.MemoriesClient.PostAsJsonAsync(route,
                new ConsistencyRepairRequest(tenant, BatchSize: 32), MemoriesJsonContext.Options, window);
            started.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            using JsonDocument body = JsonDocument.Parse(await started.Content.ReadAsStringAsync(window));
            string id = body.RootElement.GetProperty("workflowInstanceId").GetString().ShouldNotBeNull();
            FalkorDB graph = new(fixture.FalkorDbConnection.GetDatabase());
            result(0, 0, "accepted");
            while (!window.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), window);
                using HttpResponseMessage response = await fixture.MemoriesClient.GetAsync($"{route}/{id}", window);
                if (!response.IsSuccessStatusCode)
                {
                    continue;
                }

                ConsistencyRepairStatus? status = await response.Content.ReadFromJsonAsync<ConsistencyRepairStatus>(MemoriesJsonContext.Options, window);
                ResultSet remaining = await graph.SelectGraph(tenant).QueryAsync(
                    "MATCH (m:MemoryUnit) WHERE m.caseId = $caseId AND m.admissionRepairFixture = true RETURN count(m) as cnt",
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["caseId"] = caseId }).WaitAsync(window);
                using IEnumerator<Record> rows = remaining.GetEnumerator();
                if (!rows.MoveNext())
                {
                    throw new InvalidOperationException("The graph repair readback did not return a count.");
                }

                int resolved = initial - checked((int)rows.Current.GetValue<long>("cnt"));
                int reported = status?.Result?.Actions.Where(static a => a.Succeeded && a.Applied == ConsistencyRepairRecommendation.RemoveOrphanedGraph)
                    .Select(static a => a.MemoryUnitId).Distinct(StringComparer.Ordinal).Count() ?? 0;
                result(reported, resolved, status?.Status ?? "unreadable");
                if (status?.Status is "Completed" or "Failed" or "Terminated")
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (window.IsCancellationRequested)
        {
        }
    }

    private async Task RunBatchAsync(string tenant, string caseId, string directory, Action<int, int> result, CancellationToken window)
    {
        try
        {
            const string route = "/api/v1/ingest/directory";
            using HttpResponseMessage accepted = await fixture.MemoriesClient.PostAsJsonAsync(route,
                new DirectoryIngestionRequest { TenantId = tenant, CaseId = caseId, DirectoryPath = directory, IngestedBy = "reference-fixture" },
                MemoriesJsonContext.Options, window);
            if (accepted.StatusCode != HttpStatusCode.Accepted)
            {
                return;
            }

            var pending = (await accepted.Content.ReadFromJsonAsync<DirectoryIngestionOutcome>(MemoriesJsonContext.Options, window)).ShouldNotBeNull();
            result(pending.Enqueued, 0);
            int indexed = 0;
            foreach (string id in pending.InstanceIds)
            {
                string payload = await new IngestionIntegrationTestDriver(fixture).WaitForWorkflowRuntimeStatusAsync(tenant, id, "Completed",
                    cancellationToken: window);
                IngestionWorkflowStatus? state = JsonSerializer.Deserialize<IngestionWorkflowStatus>(payload, MemoriesJsonContext.Options);
                if (state?.MemoryUnitStatus == MemoryUnitStatus.Indexed)
                {
                    result(pending.Enqueued, ++indexed);
                }
            }
        }
        catch (OperationCanceledException) when (window.IsCancellationRequested)
        {
        }
    }

    private static object FormatAdmission(WorkAdmissionReferenceMeasurement measurement) => new
    {
        Tenant = measurement.Kind switch { WorkKind.Interactive => "A", WorkKind.Ingestion => "B", _ => "C" },
        Class = measurement.Kind.ToString(),
        Measurement = measurement,
    };

    private static string[] VerifyAdmissionEvidence(
        WorkAdmissionReferenceMeasurement[] solo,
        WorkAdmissionReferenceMeasurement[] mixed)
    {
        solo.Select(static row => row.Kind).ShouldBe([WorkKind.Interactive]);
        mixed.Select(static row => row.Kind).ShouldBe(
            [WorkKind.Interactive, WorkKind.Ingestion, WorkKind.Batch, WorkKind.Repair]);
        foreach (WorkAdmissionReferenceMeasurement row in solo.Concat(mixed))
        {
            row.Accepted.ShouldBe(row.PendingAtEnd + row.RunningAtEnd + row.Released);
            row.Granted.ShouldBe(row.Started + row.GrantedNotStartedAtEnd + row.ReleasedWithoutStart);
            row.Started.ShouldBeGreaterThan(0);
            if (row.Kind != WorkKind.Interactive)
            {
                row.EligibilityIntervals.ShouldBeGreaterThan(0);
            }
        }

        return [.. mixed.Where(static row => row.Kind != WorkKind.Interactive)
            .Select(static row => (row.Kind, Longest: Math.Max(row.MaxEligiblePendingMs, row.MaxEligibleToTenantStartMs)))
            .Where(static row => row.Longest > 5_000)
            .Select(static row => $"{row.Kind} stayed eligible without a confirmed start for {row.Longest:F1} ms. The limit is 5,000 ms.")];
    }

    private async Task SeedQueryCorpusAsync(string tenant, string caseId, int count, int dimensions, CancellationToken token)
    {
        IDatabase redis = fixture.RedisConnection.GetDatabase();
        string stamp = "2026-01-01T00:00:00.0000000+00:00";
        for (int offset = 0; offset < count; offset += 200)
        {
            IBatch batch = redis.CreateBatch();
            List<Task> writes = [];
            for (int i = offset; i < Math.Min(offset + 200, count); i++)
            {
                string id = $"01M900000000000000{i:D8}";
                string content = $"Reference corpus document {i} for {_queries[i % _queries.Length]}.";
                float[] vector = new float[dimensions];
                vector[i % dimensions] = 1.0f;
                byte[] bytes = MemoryMarshal.AsBytes(vector.AsSpan()).ToArray();
                writes.Add(batch.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, id),
                    [new("id", id), new("tenantId", tenant), new("caseId", caseId), new("content", content),
                    new("sourceUri", $"file:///admission-a-{i:D5}.txt"), new("sourceType", "file"),
                    new("ingestedAt", stamp), new("lastUpdated", stamp), new("ingestedBy", "fixture"), new("status", "completed")]));
                writes.Add(batch.HashSetAsync(IndexSchemaDefinitions.BuildSemanticKey(tenant, id),
                    [new("memoryUnitId", id), new("tenantId", tenant), new("caseId", caseId), new("embedding", bytes)]));
            }

            batch.Execute();
            await Task.WhenAll(writes).WaitAsync(token);
        }
    }

    private async Task SeedRepairBacklogAsync(string tenant, string caseId, int count, CancellationToken token)
    {
        FalkorDB graph = new(fixture.FalkorDbConnection.GetDatabase());
        for (int i = 0; i < count; i++)
        {
            await graph.SelectGraph(tenant).QueryAsync(
                "MERGE (c:Case {id: $caseId}) MERGE (m:MemoryUnit {id: $id}) SET m.caseId = $caseId, m.admissionRepairFixture = true MERGE (c)-[:CONTAINS]->(m)",
                new Dictionary<string, object>(StringComparer.Ordinal) { ["caseId"] = caseId, ["id"] = $"01M910000000000000{i:D8}" })
                .WaitAsync(token);
        }
    }

    private static double? P95(double[] samples)
        => samples.Length == 0 ? null : samples.Order().ElementAt((int)Math.Ceiling(samples.Length * 0.95) - 1);
}
