// <copyright file="WorkAdmissionReferenceTrace.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

/// <summary>
/// Observes committed quota transitions in the single-worker disposable profile only.
/// Stores no work payloads and exports only class aggregates.
/// </summary>
internal sealed class WorkAdmissionReferenceTrace(TimeProvider clock)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, WorkKind> _classes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (WorkKind Kind, long Queued, long? Eligible, long? GrantedFrom, bool Started)> _active = new(StringComparer.Ordinal);
    private readonly Dictionary<WorkKind, WorkAdmissionReferenceMeasurement> _measurements = [];
    private int _remainingObservations;
    private bool _began;

    /// <summary>Starts a sample from an empty durable queue, excluding draining warmup queries.</summary>
    internal void Begin(Dictionary<string, DeploymentReservation> entries)
    {
        lock (_gate)
        {
            if (_began || entries.Values.Any(static item => !item.Interactive))
            {
                throw new InvalidOperationException("The reference trace requires a fresh deployment with no durable work already reserved.");
            }

            _began = true;
            _remainingObservations = 1_000_000;
        }
    }

    /// <summary>Associates an opaque durable fence with its server-assigned class.</summary>
    internal void Classify(string fence, WorkKind kind)
    {
        if (kind != WorkKind.Interactive)
        {
            lock (_gate)
            {
                if (_remainingObservations > 0)
                {
                    _ = _classes.TryAdd(fence, kind);
                }
            }
        }
    }

    /// <summary>Discards classification if the attempted reservation did not acquire capacity.</summary>
    internal void Refused(string fence)
    {
        lock (_gate)
        {
            _ = _classes.Remove(fence);
        }
    }

    /// <summary>Observes the exact deployment state after a committed actor turn.</summary>
    internal void Observe(Dictionary<string, DeploymentReservation> entries, WorkAdmissionOptions limits)
    {
        lock (_gate)
        {
            if (_remainingObservations <= 0)
            {
                return;
            }

            _remainingObservations--;
            long now = clock.GetTimestamp();
            bool hasPending = false;
            foreach (DeploymentReservation entry in entries.Values)
            {
                if (!entry.Running)
                {
                    hasPending = true;
                    break;
                }
            }

            // Include even reserved units whose first workflow start attempt has not yet arrived.
            // That makes the bound conservative and covers intake-to-workflow dispatch latency.
            HashSet<string>? eligible = hasPending
                ? DeploymentWorkQuotaActor.FindWithinCapacity(entries, limits)
                    .Select(static candidate => candidate.Key).ToHashSet(StringComparer.Ordinal)
                : null;
            List<string>? removedFences = null;
            foreach (var (fence, previous) in _active)
            {
                if (entries.ContainsKey(fence))
                {
                    continue;
                }

                WorkAdmissionReferenceMeasurement measurement = Measurement(previous.Kind);
                _measurements[previous.Kind] = measurement with
                {
                    Released = measurement.Released + 1,
                    ReleasedWithoutStart = measurement.ReleasedWithoutStart + (previous.GrantedFrom.HasValue && !previous.Started ? 1 : 0),
                    MaxEligiblePendingMs = MaxElapsed(measurement.MaxEligiblePendingMs, previous.Eligible, now),
                    MaxEligibleToTenantStartMs = previous.Started ? measurement.MaxEligibleToTenantStartMs
                        : MaxElapsed(measurement.MaxEligibleToTenantStartMs, previous.GrantedFrom, now),
                };
                removedFences ??= [];
                removedFences.Add(fence);
                _ = _classes.Remove(fence);
            }

            if (removedFences is not null)
            {
                foreach (string removed in removedFences)
                {
                    _ = _active.Remove(removed);
                }
            }

            foreach (var (fence, current) in entries)
            {
                bool observed = _active.TryGetValue(fence, out var previous);
                if (!observed)
                {
                    // A completed warmup query may still be releasing. Ignore it unless this
                    // turn newly reserved it after the beginning of the mixed window.
                    if (current.Interactive && !_classes.ContainsKey(fence))
                    {
                        continue;
                    }

                    if (!_classes.TryGetValue(fence, out WorkKind kind))
                    {
                        // A missing classification means this process did not observe every boundary.
                        // Invalidate the proof without changing the quota decision.
                        _remainingObservations = 0;
                        return;
                    }
                    previous = (kind, now, null, null, false);
                    WorkAdmissionReferenceMeasurement accepted = Measurement(kind);
                    _measurements[kind] = accepted with { Accepted = accepted.Accepted + 1 };
                }

                bool withinCapacity = eligible?.Contains(fence) == true;
                bool newlyGranted = current.Running && !previous.GrantedFrom.HasValue;
                bool eligibilityChanged = withinCapacity != previous.Eligible.HasValue;
                if (!observed || newlyGranted || eligibilityChanged)
                {
                    long? eligibleFrom = withinCapacity ? previous.Eligible ?? now : null;
                    long? grantedFrom = newlyGranted ? previous.Eligible ?? now : previous.GrantedFrom;
                    _active[fence] = (previous.Kind, previous.Queued, eligibleFrom, grantedFrom, previous.Started);
                }

                if (newlyGranted || eligibilityChanged)
                {
                    WorkAdmissionReferenceMeasurement measurement = Measurement(previous.Kind);
                    _measurements[previous.Kind] = measurement with
                    {
                        Granted = measurement.Granted + (newlyGranted ? 1 : 0),
                        EligibilityIntervals = measurement.EligibilityIntervals + (withinCapacity ? 1 : 0),
                        MaxEligiblePendingMs = withinCapacity ? measurement.MaxEligiblePendingMs
                            : MaxElapsed(measurement.MaxEligiblePendingMs, previous.Eligible, now),
                    };
                }
            }

            Span<int> totalByKind = stackalloc int[5];
            Span<int> runningByKind = stackalloc int[5];
            foreach (var activeWork in _active.Values)
            {
                int kindIndex = (int)activeWork.Kind;
                totalByKind[kindIndex]++;
                if (activeWork.GrantedFrom.HasValue)
                {
                    runningByKind[kindIndex]++;
                }
            }

            for (int kindIndex = 0; kindIndex < totalByKind.Length; kindIndex++)
            {
                int total = totalByKind[kindIndex];
                if (total == 0)
                {
                    continue;
                }

                WorkKind kind = (WorkKind)kindIndex;
                WorkAdmissionReferenceMeasurement measurement = Measurement(kind);
                int running = runningByKind[kindIndex];
                int pending = total - running;
                if (pending > measurement.PeakPending || running > measurement.PeakRunning)
                {
                    _measurements[kind] = measurement with
                    {
                        PeakPending = Math.Max(measurement.PeakPending, pending),
                        PeakRunning = Math.Max(measurement.PeakRunning, running),
                    };
                }
            }
        }
    }

    /// <summary>Records a query granted during the mixed window rather than a warmup query draining.</summary>
    internal void InteractiveGranted(string fence)
    {
        lock (_gate)
        {
            if (_remainingObservations > 0)
            {
                _ = _classes.TryAdd(fence, WorkKind.Interactive);
            }
        }
    }

    /// <summary>Observes the tenant owner's committed start for the same fence as the deployment grant.</summary>
    internal void Started(string fence)
    {
        lock (_gate)
        {
            if (_remainingObservations <= 0 || !_active.TryGetValue(fence, out var active) || active.Started)
            {
                return;
            }

            long now = clock.GetTimestamp();
            WorkAdmissionReferenceMeasurement measurement = Measurement(active.Kind);
            _measurements[active.Kind] = measurement with
            {
                Started = measurement.Started + 1,
                MaxEligibleToTenantStartMs = MaxElapsed(measurement.MaxEligibleToTenantStartMs, active.GrantedFrom, now),
                MaxQueueToTenantStartMs = MaxElapsed(measurement.MaxQueueToTenantStartMs, active.Queued, now),
            };
            _active[fence] = (active.Kind, active.Queued, active.Eligible, active.GrantedFrom, true);
        }
    }

    /// <summary>Ends the observation window and includes eligible work that had not started at cutoff.</summary>
    internal WorkAdmissionReferenceMeasurement[] Finish()
    {
        lock (_gate)
        {
            if (_remainingObservations <= 0)
            {
                throw new InvalidOperationException("The reference trace did not start, was lost, or exceeded its observation budget.");
            }

            _remainingObservations = 0;
            long now = clock.GetTimestamp();
            foreach (var active in _active.Values)
            {
                WorkAdmissionReferenceMeasurement measurement = Measurement(active.Kind);
                _measurements[active.Kind] = measurement with
                {
                    PendingAtEnd = measurement.PendingAtEnd + (active.GrantedFrom.HasValue ? 0 : 1),
                    GrantedNotStartedAtEnd = measurement.GrantedNotStartedAtEnd + (active.GrantedFrom.HasValue && !active.Started ? 1 : 0),
                    RunningAtEnd = measurement.RunningAtEnd + (active.GrantedFrom.HasValue ? 1 : 0),
                    MaxEligiblePendingMs = MaxElapsed(measurement.MaxEligiblePendingMs, active.Eligible, now),
                    MaxEligibleToTenantStartMs = active.Started ? measurement.MaxEligibleToTenantStartMs
                        : MaxElapsed(measurement.MaxEligibleToTenantStartMs, active.GrantedFrom, now),
                };
            }

            WorkAdmissionReferenceMeasurement[] result = [.. _measurements.Values.OrderBy(static measurement => measurement.Kind)];
            _active.Clear();
            _classes.Clear();
            _measurements.Clear();
            _began = false;
            return result;
        }
    }

    private WorkAdmissionReferenceMeasurement Measurement(WorkKind kind)
        => _measurements.GetValueOrDefault(kind) ?? new(kind, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private double MaxElapsed(double existing, long? from, long now)
        => from.HasValue ? Math.Max(existing, clock.GetElapsedTime(from.Value, now).TotalMilliseconds) : existing;
}
