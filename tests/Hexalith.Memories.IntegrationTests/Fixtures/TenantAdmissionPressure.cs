// <copyright file="TenantAdmissionPressure.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Fixtures;

using System.Text.Json;
using System.Text.Json.Nodes;

using Hexalith.Memories.Server.Admission;

using Shouldly;

/// <summary>Holds disposable, reference-only Dapr reservations to control a provider timing experiment.</summary>
internal sealed class TenantAdmissionPressure(ITenantWorkQuotaActor owner) : IAsyncDisposable
{
    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true };
    private readonly List<WorkReservation> _owned = [];

    /// <summary>Saturates default background and single-ingestion running headroom with a known provider workflow already running.</summary>
    internal async Task SaturateWhileRunningAsync(string providerWorkflow, CancellationToken token)
    {
        (await owner.FindAsync(providerWorkflow).WaitAsync(token)).ShouldNotBeNull().Running.ShouldBeTrue();
        WorkAdmissionOptions limits = new();
        for (int i = 0; i < limits.TenantRunning - limits.TenantInteractiveHeadroom - limits.TenantIngestionHeadroom; i++)
        {
            WorkReservation work = await ReserveAsync($"provider-pressure-{i}", WorkKind.Batch, token);
            (await owner.TryStartAsync(work.WorkId, work.Fence).WaitAsync(token)).ShouldBeTrue();
        }

        for (int i = 0; i < limits.TenantIngestionHeadroom - 1; i++)
        {
            WorkReservation work = await ReserveAsync($"provider-pressure-ingestion-{i}", WorkKind.Ingestion, token);
            (await owner.TryStartAsync(work.WorkId, work.Fence).WaitAsync(token)).ShouldBeTrue();
        }

        WorkReservation queuedBatch = await ReserveAsync("provider-pressure-excess-running", WorkKind.Batch, token);
        (await owner.TryStartAsync(queuedBatch.WorkId, queuedBatch.Fence).WaitAsync(token)).ShouldBeFalse();
        WorkReservation queuedIngestion = await ReserveAsync("provider-pressure-excess-ingestion", WorkKind.Ingestion, token);
        (await owner.TryStartAsync(queuedIngestion.WorkId, queuedIngestion.Fence).WaitAsync(token)).ShouldBeFalse();
    }

    /// <summary>Writes or merges a content-free provider cooldown restart receipt when <c>MEMORIES_PROVIDER_PACKET_PATH</c> is set.</summary>
    internal static async Task RecordProviderTimingReceiptAsync(
        string provider,
        string retryAfterKind,
        DateTimeOffset durableTimerUtc,
        DateTimeOffset durableTimerResumedUtc,
        DateTimeOffset notBeforeUtc,
        DateTimeOffset workerReadyUtc,
        DateTimeOffset initialCallUtc,
        DateTimeOffset observedRetryUtc,
        string primaryWorkflowOutcome,
        string primaryUnitOutcome,
        int primaryFailedUnits,
        string controlWorkflowOutcome,
        string controlUnitOutcome,
        CancellationToken token)
    {
        string? packetPath = Environment.GetEnvironmentVariable("MEMORIES_PROVIDER_PACKET_PATH");
        if (string.IsNullOrWhiteSpace(packetPath))
        {
            return;
        }

        string? directory = Path.GetDirectoryName(packetPath);
        if (!string.IsNullOrEmpty(directory))
        {
            _ = Directory.CreateDirectory(directory);
        }

        JsonObject root;
        if (File.Exists(packetPath))
        {
            root = JsonNode.Parse(await File.ReadAllTextAsync(packetPath, token).ConfigureAwait(false))?.AsObject() ?? new JsonObject();
        }
        else
        {
            root = new JsonObject
            {
                ["sourceRevision"] = Environment.GetEnvironmentVariable("MEMORIES_ADMISSION_SOURCE_REVISION") ?? "working-tree",
                ["runtime"] = "Dapr 1.19.3",
                ["evidence"] = new JsonArray(),
            };
        }

        JsonArray evidence = root["evidence"]?.AsArray() ?? new JsonArray();
        root["evidence"] = evidence;
        for (int i = evidence.Count - 1; i >= 0; i--)
        {
            if (string.Equals(evidence[i]?["provider"]?.GetValue<string>(), provider, StringComparison.Ordinal))
            {
                evidence.RemoveAt(i);
            }
        }

        evidence.Add(new JsonObject
        {
            ["provider"] = provider,
            ["retryAfterKind"] = retryAfterKind,
            ["durableTimerUtc"] = durableTimerUtc.ToString("O"),
            ["durableTimerResumedUtc"] = durableTimerResumedUtc.ToString("O"),
            ["notBeforeUtc"] = notBeforeUtc.ToString("O"),
            ["workerReadyUtc"] = workerReadyUtc.ToString("O"),
            ["initialCallUtc"] = initialCallUtc.ToString("O"),
            ["observedRetryUtc"] = observedRetryUtc.ToString("O"),
            ["retryAfterDeadlineMs"] = Math.Round((observedRetryUtc - notBeforeUtc).TotalMilliseconds, 1),
            ["reconciledOutcomes"] = new JsonObject
            {
                ["primaryWorkflow"] = primaryWorkflowOutcome,
                ["primaryMemoryUnit"] = primaryUnitOutcome,
                ["primaryFailedUnits"] = primaryFailedUnits,
                ["controlWorkflow"] = controlWorkflowOutcome,
                ["controlMemoryUnit"] = controlUnitOutcome,
            },
            ["restartScope"] = "Memories worker; Dapr sidecar and state store retained",
        });

        await File.WriteAllTextAsync(packetPath, root.ToJsonString(IndentedJson), token).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        foreach (WorkReservation work in _owned)
        {
            await owner.ReleaseAsync(work.WorkId, work.Fence);
        }
    }

    private async Task<WorkReservation> ReserveAsync(string id, WorkKind kind, CancellationToken token)
    {
        WorkReservation work = (await owner.ReserveAsync(id, kind, null).WaitAsync(token)).ShouldNotBeNull();
        _owned.Add(work);
        return work;
    }
}
