// <copyright file="StartAdmittedWorkActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

/// <summary>Creates or advances a reference-only reservation for a durable workflow unit.</summary>
internal sealed class StartAdmittedWorkActivity(WorkAdmission admission)
    : WorkflowActivity<WorkAdmissionInput, WorkReservation?>
{
    /// <inheritdoc/>
    public override async Task<WorkReservation?> RunAsync(WorkflowActivityContext context, WorkAdmissionInput input)
    {
        // The workflow itself can prove Dapr accepted this handoff even if its producer
        // stopped before confirming. Never fall back to reserving by an ID on mismatch.
        if (input.AdmissionFence is { } fence)
        {
            if (input.Kind != WorkKind.Ingestion || input.WorkId != context.InstanceId
                || (input.Existing is { } prior && (prior.Fence != fence || prior.WorkId != input.WorkId || prior.WorkflowId != context.InstanceId))
                || !await admission.ConfirmIngestionDispatchAsync(input.TenantId, input.WorkId, fence).ConfigureAwait(false))
            {
                throw new InvalidOperationException("work-admission-ownership-lost");
            }

            return await admission.StartOwnedAsync(input.TenantId, input.WorkId, fence, ActivityAuthority.Token).ConfigureAwait(false)
                ?? throw new InvalidOperationException("work-admission-ownership-lost");
        }

        WorkReservation? work = input.Existing ?? await admission.ReserveExecutingAsync(input.TenantId, input.WorkId, input.Kind, context.InstanceId)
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

        // Older histories can still supply an already issued producer reference.
        if (work.Kind == WorkKind.Ingestion && work.WorkflowId == work.WorkId && work.PendingClaim is not null
            && !await admission.ConfirmIngestionDispatchAsync(input.TenantId, work).ConfigureAwait(false))
        {
            throw new InvalidOperationException("work-admission-ownership-lost");
        }

        return await admission.StartOwnedAsync(input.TenantId, work, ActivityAuthority.Token).ConfigureAwait(false)
            ?? throw new InvalidOperationException("work-admission-ownership-lost");
    }
}
