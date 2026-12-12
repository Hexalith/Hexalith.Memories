// <copyright file="InteractiveWorkQueue.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using PendingRelease = (InteractiveWorkRelease Work, System.Threading.Tasks.TaskCompletionSource Completion);
using PendingReserve = (InteractiveWorkReserve Work, System.Threading.Tasks.TaskCompletionSource<bool> Completion);

/// <summary>Waiters belonging to one active partition. The worker takes both queues under its lock.</summary>
internal sealed class InteractiveWorkQueue
{
    /// <summary>Waiting offers, removable until dispatch on caller cancellation.</summary>
    internal LinkedList<PendingReserve> Reserves { get; } = [];

    /// <summary>Completed searches awaiting exact release confirmation.</summary>
    internal Queue<PendingRelease> Releases { get; } = new();

    /// <summary>Removes the oldest waiting offers up to the worker dispatch limit.</summary>
    internal PendingReserve[] TakeReserves(int limit)
    {
        PendingReserve[] batch = new PendingReserve[Math.Min(Reserves.Count, limit)];
        for (int i = 0; i < batch.Length; ++i)
        {
            batch[i] = Reserves.First!.Value;
            Reserves.RemoveFirst();
        }

        return batch;
    }

    /// <summary>Removes the oldest waiting releases up to the actor message limit.</summary>
    internal PendingRelease[] TakeReleases()
    {
        PendingRelease[] batch = new PendingRelease[Math.Min(Releases.Count, InteractiveWorkRelease.MaxBatchSize)];
        for (int i = 0; i < batch.Length; ++i)
        {
            batch[i] = Releases.Dequeue();
        }

        return batch;
    }
}
