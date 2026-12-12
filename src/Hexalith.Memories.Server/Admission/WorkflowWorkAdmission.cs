// <copyright file="WorkflowWorkAdmission.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using Dapr.Workflow;

/// <summary>Uses workflow timers to wait for capacity, without polling from an activity or persisting payloads.</summary>
internal static class WorkflowWorkAdmission
{
    private static readonly WorkflowTaskOptions _ioRetry = new(new WorkflowRetryPolicy(
        maxNumberOfAttempts: 5, firstRetryInterval: TimeSpan.FromSeconds(1)));

    /// <summary>Waits for an accepted unit to start. An initial refusal is returned to the calling business workflow.</summary>
    internal static async Task<WorkReservation?> WaitAsync(WorkflowContext context, WorkAdmissionInput input, bool retryInitialRefusal)
    {
        WorkReservation? work;
        do
        {
            work = await context.CallActivityAsync<WorkReservation?>(nameof(StartAdmittedWorkActivity), input, _ioRetry);
            if (work?.Running == true || (work is null && !retryInitialRefusal))
            {
                return work;
            }

            input = input with { Existing = work };
            retryInitialRefusal = true;
            await context.CreateTimer(TimeSpan.FromSeconds(2), CancellationToken.None);
        }
        while (true);
    }

    /// <summary>Creates or advances reservations for a bounded batch of workflow units in one activity turn.</summary>
    internal static Task<WorkReservation?[]> StartBatchAsync(WorkflowContext context, WorkAdmissionInput[] inputs)
        => context.CallActivityAsync<WorkReservation?[]>(nameof(StartAdmittedWorkBatchActivity), inputs, _ioRetry);

    /// <summary>Releases a completed reserved unit using the exact fence received at start.</summary>
    internal static Task<bool> ReleaseAsync(WorkflowContext context, string tenantId, WorkReservation work)
        => context.CallActivityAsync<bool>(nameof(CompleteAdmittedWorkActivity), new CompleteWorkAdmissionInput(tenantId, work.WorkId, work.Fence), _ioRetry);

    /// <summary>Releases a completed bounded batch of reserved workflow units in one activity turn.</summary>
    internal static Task<bool[]> ReleaseBatchAsync(WorkflowContext context, string tenantId, InteractiveWorkRelease[] releases)
        => context.CallActivityAsync<bool[]>(nameof(CompleteAdmittedWorkBatchActivity), new CompleteWorkAdmissionBatchInput(tenantId, releases), _ioRetry);
}
