// <copyright file="StartAdmittedWorkActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using Dapr.Workflow;

/// <summary>Creates or advances a reference-only reservation for a durable workflow unit.</summary>
internal sealed class StartAdmittedWorkActivity(WorkAdmission admission)
    : WorkflowActivity<WorkAdmissionInput, WorkReservation?>
{
    /// <inheritdoc/>
    public override async Task<WorkReservation?> RunAsync(WorkflowActivityContext context, WorkAdmissionInput input)
    {
        WorkReservation? work = input.Existing ?? await admission.ReserveAsync(input.TenantId, input.WorkId, input.Kind, context.InstanceId, CancellationToken.None)
            .ConfigureAwait(false);
        if (work is null)
        {
            return null;
        }

        // The serialized reference may be from an earlier activity execution. Only the
        // live owner can confirm that this exact fence still authorizes execution.
        if (work.WorkId != input.WorkId || work.WorkflowId != context.InstanceId)
        {
            throw new InvalidOperationException("work-admission-handoff-mismatch");
        }

        return await admission.StartOwnedAsync(input.TenantId, work, CancellationToken.None).ConfigureAwait(false)
            ?? throw new InvalidOperationException("work-admission-ownership-lost");
    }
}
