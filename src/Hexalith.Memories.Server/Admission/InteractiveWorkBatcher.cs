// <copyright file="InteractiveWorkBatcher.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using PendingRelease = (InteractiveWorkRelease Work, System.Threading.Tasks.TaskCompletionSource Completion);
using PendingReserve = (InteractiveWorkReserve Work, System.Threading.Tasks.TaskCompletionSource<bool> Completion);

/// <summary>Dispatches immediately when idle and exchanges waiting releases and offers for one trusted tenant.</summary>
internal sealed class InteractiveWorkBatcher(TimeProvider clock)
{
    // Granted searches can start together when their common actor turn completes.
    private const int MaxOffersPerDispatch = 4;

    private readonly Lock _gate = new();
    private readonly Dictionary<string, InteractiveWorkQueue> _waiting = new(StringComparer.Ordinal);

    /// <summary>Returns the admission decision for this offer within its original deadline.</summary>
    internal async Task<bool> ReserveAsync(string partition, ITenantWorkQuotaActor owner, InteractiveWorkReserve work, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        PendingReserve request = (work, new(TaskCreationOptions.RunContinuationsAsynchronously));
        LinkedListNode<PendingReserve> node = new(request);
        InteractiveWorkQueue queue;
        bool first;
        lock (_gate)
        {
            first = !_waiting.TryGetValue(partition, out var existing);
            queue = existing ?? new();
            if (first)
            {
                _waiting.Add(partition, queue);
            }
            else
            {
                queue.Reserves.AddLast(node);
            }
        }

        using CancellationTokenRegistration cancellation = token.Register(() =>
        {
            lock (_gate)
            {
                node.List?.Remove(node);
                request.Completion.TrySetCanceled(token);
            }
        });

        if (first)
        {
            _ = DrainAsync(partition, owner, queue, [request], []);
        }

        return await request.Completion.Task.ConfigureAwait(false);
    }

    /// <summary>Awaits confirmation of a completed search's exact fence.</summary>
    internal Task ReleaseAsync(string partition, ITenantWorkQuotaActor owner, InteractiveWorkRelease work)
    {
        PendingRelease request = (work, new(TaskCreationOptions.RunContinuationsAsynchronously));
        InteractiveWorkQueue queue;
        lock (_gate)
        {
            if (_waiting.TryGetValue(partition, out var existing))
            {
                existing.Releases.Enqueue(request);
                return request.Completion.Task;
            }

            queue = new();
            _waiting.Add(partition, queue);
        }

        _ = DrainAsync(partition, owner, queue, [], [request]);
        return request.Completion.Task;
    }

    private async Task DrainAsync(string partition, ITenantWorkQuotaActor owner, InteractiveWorkQueue queue,
        PendingReserve[] offers, PendingRelease[] releases)
    {
        Task<Action> currentTurn = DispatchAsync(owner, offers, releases);
        while (true)
        {
            Action settle = await currentTurn.ConfigureAwait(false);
            bool hasNext;
            lock (_gate)
            {
                if (queue.Reserves.Count == 0 && queue.Releases.Count == 0)
                {
                    _waiting.Remove(partition);
                    hasNext = false;
                }
                else
                {
                    offers = queue.TakeReserves(MaxOffersPerDispatch);
                    releases = queue.TakeReleases();
                    hasNext = true;
                }
            }

            if (!hasNext)
            {
                settle();
                return;
            }

            // Start the next actor turn before waking the completed turn's search continuations
            // so the next tenant state commit reaches Redis ahead of the newly granted query burst.
            currentTurn = DispatchAsync(owner, offers, releases);
            settle();
        }
    }

    private async Task<Action> DispatchAsync(ITenantWorkQuotaActor owner, PendingReserve[] batch, PendingRelease[] releases)
    {
        foreach (PendingReserve request in batch)
        {
            if (request.Work.Deadline <= clock.GetUtcNow())
            {
                request.Completion.TrySetException(new TimeoutException("Work admission deadline expired."));
            }
        }

        batch = Array.FindAll(batch, static request => !request.Completion.Task.IsCompleted);
        try
        {
            InteractiveWorkReserve[] offers = Array.ConvertAll(batch, static item => item.Work);
            InteractiveWorkRelease[] completed = Array.ConvertAll(releases, static item => item.Work);
            bool[]? releaseConfirmations = null;
            WorkReservation?[]? replies = null;
            if (offers.Length > 0 && completed.Length > 0)
            {
                InteractiveWorkDecisions exchange = await owner.ExchangeInteractiveAsync(completed, offers).ConfigureAwait(false);
                ValidateReleases(releases, exchange.Released);
                releaseConfirmations = exchange.Released;
                replies = exchange.Reserved;
            }
            else if (completed.Length > 0)
            {
                bool[] confirmed = await owner.ReleaseInteractiveAsync(completed).ConfigureAwait(false);
                ValidateReleases(releases, confirmed);
                return () => ConfirmReleases(releases, confirmed);
            }
            else if (offers.Length > 0)
            {
                replies = await owner.ReserveInteractiveAsync(offers).ConfigureAwait(false);
            }
            else
            {
                return static () => { };
            }

            if (replies is null || replies.Length != batch.Length)
            {
                throw new TimeoutException("Interactive reserve confirmation count did not match the request.");
            }

            return () =>
            {
                if (releaseConfirmations is not null)
                {
                    ConfirmReleases(releases, releaseConfirmations);
                }

                // A displaced grant also invalidates a null at another position. Keep
                // positively matched neighbors, and settle every unconfirmed input fence.
                bool displaced = false;
                for (int i = 0; i < batch.Length; ++i)
                {
                    if (replies[i] is { } reply && (reply.WorkId != batch[i].Work.WorkId || reply.Fence != batch[i].Work.Fence))
                    {
                        displaced = true;
                        break;
                    }
                }

                for (int i = 0; i < batch.Length; ++i)
                {
                    PendingReserve request = batch[i];
                    WorkReservation? reply = replies[i];
                    if (request.Work.Deadline <= clock.GetUtcNow())
                    {
                        request.Completion.TrySetException(new TimeoutException("Work admission deadline expired."));
                        if (reply is not null || displaced)
                        {
                            _ = AbandonAsync(owner, request.Work);
                        }
                    }
                    else if (reply is null && !displaced)
                    {
                        request.Completion.TrySetResult(false);
                    }
                    else if (reply is null || reply.WorkId != request.Work.WorkId || reply.Fence != request.Work.Fence
                        || reply.Kind != WorkKind.Interactive || reply.WorkflowId is not null || !reply.Running || reply.Releasing)
                    {
                        Fail(owner, request, new TimeoutException("Interactive reserve was not confirmed for this fence."));
                    }
                    else if (!request.Completion.TrySetResult(true))
                    {
                        // This caller's deadline or cancellation won while its actor turn was in flight.
                        _ = AbandonAsync(owner, request.Work);
                    }
                }
            };
        }
        catch (Exception ex)
        {
            return () =>
            {
                foreach (PendingRelease release in releases)
                {
                    release.Completion.TrySetException(ex);
                }

                foreach (PendingReserve request in batch)
                {
                    _ = AbandonUnconfirmedAsync(owner, request.Work);
                    request.Completion.TrySetException(ex);
                }
            };
        }
    }

    private static void ValidateReleases(PendingRelease[] requests, bool[] confirmations)
    {
        if (confirmations is null || confirmations.Length != requests.Length)
        {
            throw new InvalidOperationException("Interactive release confirmation count did not match the request.");
        }
    }

    private static void ConfirmReleases(PendingRelease[] requests, bool[] confirmations)
    {
        for (int i = 0; i < requests.Length; ++i)
        {
            if (confirmations[i])
            {
                requests[i].Completion.SetResult();
            }
            else
            {
                requests[i].Completion.SetException(new InvalidOperationException("Interactive work release was not confirmed."));
            }
        }
    }

    private async Task AbandonUnconfirmedAsync(ITenantWorkQuotaActor owner, InteractiveWorkReserve work)
    {
        bool mayArriveLater = clock.GetUtcNow() < work.Deadline;
        await AbandonAsync(owner, work).ConfigureAwait(false);
        if (mayArriveLater)
        {
            // The first abandon can overtake a reserve whose transport failed. At
            // the deadline the tenant rejects new intents, and a turn that already
            // saw this offer must finish before the same actor can run this check.
            TimeSpan remaining = work.Deadline - clock.GetUtcNow();
            if (remaining > TimeSpan.Zero)
            {
                await Task.Delay(remaining, clock, CancellationToken.None).ConfigureAwait(false);
            }

            await AbandonAsync(owner, work).ConfigureAwait(false);
        }
    }

    private static void Fail(ITenantWorkQuotaActor owner, PendingReserve request, Exception error)
    {
        // The reply may have been lost after the tenant or deployment commit. Use only
        // the fence sent in this request, even if a malformed reply names another one.
        _ = AbandonAsync(owner, request.Work);
        request.Completion.TrySetException(error);
    }

    private static async Task AbandonAsync(ITenantWorkQuotaActor owner, InteractiveWorkReserve work)
    {
        try
        {
            await owner.AbandonInteractiveAsync(work.WorkId, work.Fence).ConfigureAwait(false);
        }
        catch
        {
            // An unconfirmed release remains fenced for reconciliation.
        }
    }
}
