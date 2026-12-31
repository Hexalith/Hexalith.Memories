// <copyright file="CompleteAdmittedWorkBatchActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

/// <summary>Completes a bounded batch of owned workflow units in one actor exchange after observing their terminal results.</summary>
internal sealed class CompleteAdmittedWorkBatchActivity(WorkAdmission admission)
    : WorkflowActivity<CompleteWorkAdmissionBatchInput, bool[]>
{
    /// <inheritdoc/>
    public override async Task<bool[]> RunAsync(WorkflowActivityContext context, CompleteWorkAdmissionBatchInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(input.Releases);
        if (input.Releases.Length == 0)
        {
            return [];
        }

        ITenantWorkQuotaActor owner = admission.Tenant(WorkAdmission.Partition(input.TenantId));
        if (input.Releases.Length <= InteractiveWorkRelease.MaxBatchSize)
        {
            return await owner.ReleaseDurableBatchAsync(input.Releases).ConfigureAwait(false);
        }

        List<bool> results = new(input.Releases.Length);
        foreach (InteractiveWorkRelease[] chunk in input.Releases.Chunk(InteractiveWorkRelease.MaxBatchSize))
        {
            ActivityAuthority.Checkpoint();
            results.AddRange(await owner.ReleaseDurableBatchAsync(chunk).ConfigureAwait(false));
        }

        return [.. results];
    }
}
