// <copyright file="TenantWorkAdmissionIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Ingestion;

using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Hexalith.Memories.AppHost;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Admission;

using Shouldly;

/// <summary>Runs admission through the real Server, Dapr actors, workflow runtime and projected stores.</summary>
[Collection(nameof(GrantedWorkerCollection))]
[Trait("Category", "Integration")]
public sealed class TenantWorkAdmissionIntegrationTests(GrantedWorkerFixture worker)
{
    private readonly AspireIngestionPipelineFixture _fixture = worker.Pipeline;

    [Fact]
    public async Task SingleIngestConvergesAndReleasesItsReservation()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        IngestionIntegrationTestDriver driver = new(_fixture);
        string suffix = Guid.NewGuid().ToString("N")[..10];
        string tenant = AspireIngestionPipelineFixture.NewTenantId();
        string source = $"file:///admission-{suffix}.txt";
        string caseId = await driver.CreateTenantAndCaseAsync(tenant);
        string workflowId = await driver.PostInlineIngestionAsync(tenant, caseId, source, "Work admission canary", token);
        string workflow = await driver.WaitForWorkflowRuntimeStatusAsync(tenant, workflowId, "Completed", cancellationToken: token);
        string unitId = IngestionIntegrationTestDriver.TryExtractMemoryUnitId(workflow) ?? workflowId;
        MemoryUnit indexed = await driver.WaitForMemoryUnitAsync(tenant, caseId, unitId, unit => unit.Status == MemoryUnitStatus.Indexed,
            cancellationToken: token);
        indexed.SourceUri.ShouldBe(source);

        ITenantWorkQuotaActor owner = _fixture.CreateWorkQuotaActorProxy(tenant);
        using var reconciliation = CancellationTokenSource.CreateLinkedTokenSource(token);
        reconciliation.CancelAfter(TimeSpan.FromSeconds(15));
        while ((await owner.GetOutstandingAsync().WaitAsync(reconciliation.Token)).Any(work => work.WorkId == workflowId))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100), reconciliation.Token);
        }
    }

    [Fact]
    public async Task InteractiveExchangeCommitsOnlyTheSuppliedTenantFencesAcrossBothActors()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string suffix = Guid.NewGuid().ToString("N");
        ITenantWorkQuotaActor owner = _fixture.CreateWorkQuotaActorProxy($"exchange-{suffix}");
        ITenantWorkQuotaActor control = _fixture.CreateWorkQuotaActorProxy($"control-{suffix}");
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddMinutes(1);
        InteractiveWorkReserve original = new("original", Guid.NewGuid().ToString("N"), deadline);
        InteractiveWorkReserve next = new("next", Guid.NewGuid().ToString("N"), deadline);
        InteractiveWorkReserve foreign = new("original", Guid.NewGuid().ToString("N"), deadline);
        try
        {
            (await owner.ReserveInteractiveAsync([original]).WaitAsync(token))[0].ShouldNotBeNull().Running.ShouldBeTrue();
            WorkReservation controlGrant = (await control.ReserveInteractiveAsync([foreign]).WaitAsync(token))[0].ShouldNotBeNull();
            InteractiveWorkDecisions exchanged = await owner.ExchangeInteractiveAsync([
                new(original.WorkId, foreign.Fence), new(original.WorkId, original.Fence),
            ], [next, original]).WaitAsync(token);
            exchanged.Released.ShouldBe([false, true]);
            WorkReservation grant = exchanged.Reserved[0].ShouldNotBeNull();
            grant.Fence.ShouldBe(next.Fence);
            grant.Running.ShouldBeTrue();
            exchanged.Reserved[1].ShouldBeNull();
            (await owner.ReserveInteractiveAsync([original]).WaitAsync(token))[0].ShouldBeNull();
            (await owner.GetOutstandingAsync().WaitAsync(token)).ShouldBe([grant]);
            (await control.GetOutstandingAsync().WaitAsync(token)).ShouldBe([controlGrant]);
        }
        finally
        {
            await owner.AbandonInteractiveAsync(original.WorkId, original.Fence);
            await owner.AbandonInteractiveAsync(next.WorkId, next.Fence);
            await control.AbandonInteractiveAsync(foreign.WorkId, foreign.Fence);
        }
    }

    [Fact]
    public async Task AnEligibleBatchStartsWithinFiveSecondsWhenItsTenantSlotOpens()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string tenant = $"tenant-admission-queue-{Guid.NewGuid():N}";
        ITenantWorkQuotaActor owner = _fixture.CreateWorkQuotaActorProxy(tenant);
        List<WorkReservation> occupancy = [];
        try
        {
            WorkAdmissionOptions limits = new();
            for (int i = 0; i < limits.TenantRunning - limits.TenantInteractiveHeadroom - limits.TenantIngestionHeadroom; i++)
            {
                WorkReservation reservation = (await owner.ReserveAsync($"occupied-{i}", WorkKind.Batch, null).WaitAsync(token)).ShouldNotBeNull();
                occupancy.Add(reservation);
                (await owner.TryStartAsync(reservation.WorkId, reservation.Fence).WaitAsync(token)).ShouldBeTrue();
            }

            WorkReservation pending = (await owner.ReserveAsync("eligible-when-open", WorkKind.Batch, null).WaitAsync(token)).ShouldNotBeNull();
            occupancy.Add(pending);
            (await owner.TryStartAsync(pending.WorkId, pending.Fence).WaitAsync(token)).ShouldBeFalse();
            var timer = Stopwatch.StartNew();
            WorkReservation released = occupancy[0];
            (await owner.ReleaseAsync(released.WorkId, released.Fence).WaitAsync(token)).ShouldBeTrue();
            using var bound = CancellationTokenSource.CreateLinkedTokenSource(token);
            bound.CancelAfter(TimeSpan.FromSeconds(5));
            while (!await owner.TryStartAsync(pending.WorkId, pending.Fence).WaitAsync(bound.Token))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100), bound.Token);
            }

            timer.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(5));
            (await owner.FindAsync(pending.WorkId)).ShouldNotBeNull().Running.ShouldBeTrue();
        }
        finally
        {
            foreach (WorkReservation item in occupancy)
            {
                await owner.ReleaseAsync(item.WorkId, item.Fence);
            }
        }
    }

    [Fact]
    public async Task OpeningDeploymentCapacityStartsBothEligibleTenantWorkflowsWithinFiveSeconds()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        IngestionIntegrationTestDriver driver = new(_fixture);
        string suffix = Guid.NewGuid().ToString("N")[..10];
        string[] tenants = [$"tenant-opening-a-{suffix}", $"tenant-opening-b-{suffix}"];
        string directory = Path.Combine(RepositoryRootLocator.Resolve(), "test-data", $"admission-opening-{suffix}");
        Directory.CreateDirectory(directory);
        var occupied = new List<(ITenantWorkQuotaActor Owner, WorkReservation Unit)>();

        try
        {
            WorkAdmissionOptions limits = new();
            int deploymentBackground = limits.DeploymentRunning - limits.DeploymentInteractiveHeadroom - limits.DeploymentIngestionHeadroom;
            int tenantBackground = limits.TenantRunning - limits.TenantInteractiveHeadroom - limits.TenantIngestionHeadroom;
            ITenantWorkQuotaActor[] pressureOwners = [.. Enumerable.Range(0, (deploymentBackground + tenantBackground - 1) / tenantBackground)
                .Select(i => _fixture.CreateWorkQuotaActorProxy($"tenant-opening-pressure-{suffix}-{i}"))];

            // Use exact fenced reservations to hold deployment capacity. Neither test tenant
            // owns those reservations, so both keep tenant-level background capacity free.
            // Indexed files from an earlier test can still own slots until terminal
            // reconciliation. Acquire all 80 original fences before starting the timed drill.
            using (var setup = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                setup.CancelAfter(TimeSpan.FromSeconds(30));
                for (int i = 0; i < deploymentBackground; i++)
                {
                    ITenantWorkQuotaActor owner = pressureOwners[i % pressureOwners.Length];
                    WorkReservation unit = (await owner.ReserveAsync($"occupied-{i}", WorkKind.Repair, null).WaitAsync(setup.Token)).ShouldNotBeNull();
                    occupied.Add((owner, unit));
                    while (!await owner.TryStartAsync(unit.WorkId, unit.Fence).WaitAsync(setup.Token))
                    {
                        await Task.Delay(TimeSpan.FromMilliseconds(100), setup.Token);
                    }
                }
            }

            var waiting = await Task.WhenAll(tenants.Select(QueueOneAsync));
            using HttpClient dapr = _fixture.CreateDaprSidecarClient(_fixture.DaprSidecarHttpEndpoint);
            foreach (var queue in waiting)
            {
                (await HasWorkflowStartedAsync(dapr, queue.CounterStateRoute, queue.Instance, token)).ShouldBeFalse();
                WorkReservation work = (await queue.Owner.FindAsync(queue.Instance).WaitAsync(token)).ShouldNotBeNull();
                work.Kind.ShouldBe(WorkKind.Batch);
                work.Running.ShouldBeFalse();
            }

            // Higher-priority work still gets an independent running slot when the deployment's
            // background budget is full. The batch work must remain eligible after this search.
            using HttpResponseMessage query = await _fixture.MemoriesClient.GetAsync(
                $"/api/v1/search?tenantId={tenants[0]}&query=admission", token);
            query.StatusCode.ShouldBe(HttpStatusCode.OK);

            var elapsed = Stopwatch.StartNew();
            using var bound = CancellationTokenSource.CreateLinkedTokenSource(token);
            bound.CancelAfter(TimeSpan.FromSeconds(5));
            Task<TimeSpan[]> started = Task.WhenAll(waiting.Select(queue =>
                ObserveStartAsync(dapr, queue.CounterStateRoute, queue.Instance, elapsed, bound.Token)));
            Task<bool[]> releasing = Task.WhenAll(occupied.Take(waiting.Length)
                .Select(entry => entry.Owner.ReleaseAsync(entry.Unit.WorkId, entry.Unit.Fence)));
            await Task.WhenAll(started, releasing);
            (await releasing).ShouldAllBe(static result => result);

            TimeSpan[] delays = await started;
            delays.ShouldAllBe(delay => delay < TimeSpan.FromSeconds(5));
            for (int i = 0; i < waiting.Length; i++)
            {
                var queue = waiting[i];
                string state = await driver.WaitForWorkflowRuntimeStatusAsync(queue.Tenant, queue.Instance, "Completed", cancellationToken: token);
                IngestionWorkflowStatus status = JsonSerializer.Deserialize<IngestionWorkflowStatus>(state, MemoriesJsonContext.Options).ShouldNotBeNull();
                status.MemoryUnitStatus.ShouldBe(MemoryUnitStatus.Indexed);
                _ = await driver.WaitForMemoryUnitAsync(queue.Tenant, queue.Case, status.MemoryUnitId.ShouldNotBeNull(),
                    unit => unit.Status == MemoryUnitStatus.Indexed, cancellationToken: token);
                TestContext.Current.TestOutputHelper?.WriteLine(FormattableString.Invariant(
                    $"DeploymentOpening queue={i + 1} class=Batch runningBackgroundCeiling={deploymentBackground} releaseToWorkflowMs={delays[i].TotalMilliseconds:F1} outcome=indexed"));
            }
        }
        finally
        {
            foreach (var entry in occupied)
            {
                await entry.Owner.ReleaseAsync(entry.Unit.WorkId, entry.Unit.Fence);
            }

            Directory.Delete(directory, recursive: true);
        }

        async Task<(string Tenant, string Case, string Instance, ITenantWorkQuotaActor Owner, string CounterStateRoute)> QueueOneAsync(string tenant)
        {
            string caseId = await driver.CreateTenantAndCaseAsync(tenant);
            string inputDirectory = Path.Combine(directory, caseId);
            Directory.CreateDirectory(inputDirectory);
            await File.WriteAllTextAsync(Path.Combine(inputDirectory, "admission.txt"), "Deployment capacity opening canary.", token);
            using HttpResponseMessage response = await _fixture.MemoriesClient.PostAsJsonAsync("/api/v1/ingest/directory",
                new DirectoryIngestionRequest { TenantId = tenant, CaseId = caseId, DirectoryPath = inputDirectory, IngestedBy = "admission-fixture" },
                MemoriesJsonContext.Options, token);
            response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            var outcome = (await response.Content.ReadFromJsonAsync<DirectoryIngestionOutcome>(MemoriesJsonContext.Options, token)).ShouldNotBeNull();
            string instance = outcome.InstanceIds.ShouldHaveSingleItem();
            _ = await driver.WaitForWorkflowRuntimeStatusAsync(tenant, instance, "Running", cancellationToken: token);
            string actorId = Uri.EscapeDataString($"{tenant}:{caseId}");
            string counterState = $"/v1.0/actors/{nameof(CaseIngestionCounterActor)}/{actorId}/state/counterState";
            return (tenant, caseId, instance, _fixture.CreateWorkQuotaActorProxy(tenant), counterState);
        }
    }

    [Fact]
    public async Task SaturatedTenantRefusesSearchWhileAuthorizedControlTenantContinues()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        IngestionIntegrationTestDriver driver = new(_fixture);
        string suffix = Guid.NewGuid().ToString("N")[..10];
        string tenant = $"tenant-admission-busy-{suffix}";
        string controlTenant = $"tenant-admission-control-{suffix}";
        _ = await driver.CreateTenantAndCaseAsync(tenant);
        _ = await driver.CreateTenantAndCaseAsync(controlTenant);
        ITenantWorkQuotaActor owner = _fixture.CreateWorkQuotaActorProxy(tenant);
        ITenantWorkQuotaActor control = _fixture.CreateWorkQuotaActorProxy(controlTenant);
        List<WorkReservation> occupancy = [];
        try
        {
            for (int i = 0; i < 32; i++)
            {
                WorkReservation reservation = (await owner.ReserveAsync($"request-{i}", WorkKind.Interactive, null).WaitAsync(token)).ShouldNotBeNull();
                occupancy.Add(reservation);
                (await owner.TryStartAsync(reservation.WorkId, reservation.Fence).WaitAsync(token)).ShouldBeTrue();
            }

            var timer = Stopwatch.StartNew();
            using HttpResponseMessage refused = await _fixture.MemoriesClient.GetAsync($"/api/v1/search?tenantId={tenant}&query=canary", token);
            refused.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
            refused.Headers.RetryAfter.ShouldNotBeNull();
            timer.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(1));
            WorkReservation original = occupancy[0];
            (await control.ReleaseAsync(original.WorkId, original.Fence).WaitAsync(token)).ShouldBeFalse();
            WorkReservation duplicate = (await owner.ReserveAsync(original.WorkId, WorkKind.Interactive, null).WaitAsync(token)).ShouldNotBeNull();
            duplicate.Fence.ShouldBe(original.Fence);
            duplicate.Running.ShouldBeTrue();
            using HttpRequestMessage foreign = new(HttpMethod.Get, $"/api/v1/search?tenantId={tenant}&query=canary");
            foreign.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AspireIngestionPipelineFixture.MintDevBearer(controlTenant));
            using HttpResponseMessage denied = await _fixture.MemoriesClient.SendAsync(foreign, token);
            denied.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            using HttpResponseMessage progress = await _fixture.MemoriesClient.GetAsync($"/api/v1/search?tenantId={controlTenant}&query=canary", token);
            progress.StatusCode.ShouldBe(HttpStatusCode.OK);
        }
        finally
        {
            foreach (WorkReservation item in occupancy)
            {
                await owner.ReleaseAsync(item.WorkId, item.Fence);
            }
        }
    }

    private static async Task<TimeSpan> ObserveStartAsync(
        HttpClient dapr, string counterStateRoute, string instanceId, Stopwatch elapsed, CancellationToken token)
    {
        while (!await HasWorkflowStartedAsync(dapr, counterStateRoute, instanceId, token))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), token);
        }

        return elapsed.Elapsed;
    }

    private static async Task<bool> HasWorkflowStartedAsync(
        HttpClient dapr, string counterStateRoute, string instanceId, CancellationToken token)
    {
        // The workflow writes this journal after admission. The transition remains
        // observable even if all of its in-flight counters drain between polls.
        using HttpResponseMessage response = await dapr.GetAsync(counterStateRoute, token);
        if (response.StatusCode is HttpStatusCode.NoContent or HttpStatusCode.NotFound)
        {
            return false;
        }

        response.EnsureSuccessStatusCode();
        string body = await response.Content.ReadAsStringAsync(token);
        return !string.IsNullOrWhiteSpace(body)
            && JsonSerializer.Deserialize<CaseIngestionCounterState>(body)?.AppliedTransitionSequences?.ContainsKey(instanceId) == true;
    }
}
