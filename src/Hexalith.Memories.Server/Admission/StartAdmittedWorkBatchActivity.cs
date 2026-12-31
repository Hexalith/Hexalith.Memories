// <copyright file="StartAdmittedWorkBatchActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

/// <summary>Creates or advances reference-only reservations for a bounded workflow batch in a single activity turn.</summary>
internal sealed class StartAdmittedWorkBatchActivity(WorkAdmission admission)
    : WorkflowActivity<WorkAdmissionInput[], WorkReservation?[]>
{
    /// <inheritdoc/>
    public override async Task<WorkReservation?[]> RunAsync(WorkflowActivityContext context, WorkAdmissionInput[] inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (inputs.Length == 0)
        {
            return [];
        }

        string tenantId = inputs[0].TenantId;
        bool singleTenant = !string.IsNullOrWhiteSpace(tenantId);
        for (int i = 1; i < inputs.Length && singleTenant; i++)
        {
            singleTenant = string.Equals(inputs[i].TenantId, tenantId, StringComparison.Ordinal);
        }

        if (singleTenant)
        {
            return await admission.StartWorkflowBatchAsync(tenantId, context.InstanceId, inputs, ActivityAuthority.Token)
                .ConfigureAwait(false);
        }

        WorkReservation?[] results = new WorkReservation?[inputs.Length];
        for (int i = 0; i < inputs.Length; i++)
        {
            WorkAdmissionInput input = inputs[i];
            WorkReservation? work = input.Existing
                ?? await admission.ReserveExecutingAsync(input.TenantId, input.WorkId, input.Kind, context.InstanceId)
                    .ConfigureAwait(false);
            if (work is null)
            {
                continue;
            }

            if (work.WorkId != input.WorkId || work.WorkflowId != context.InstanceId)
            {
                throw new InvalidOperationException("work-admission-handoff-mismatch");
            }

            results[i] = await admission.StartOwnedAsync(input.TenantId, work, ActivityAuthority.Token).ConfigureAwait(false)
                ?? throw new InvalidOperationException("work-admission-ownership-lost");
        }

        return results;
    }
}
