// <copyright file="CompleteAdmittedWorkActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using Dapr.Workflow;

/// <summary>Completes an owned unit only after the parent has observed its activity result.</summary>
internal sealed class CompleteAdmittedWorkActivity(WorkAdmission admission)
    : WorkflowActivity<CompleteWorkAdmissionInput, bool>
{
    /// <inheritdoc/>
    public override Task<bool> RunAsync(WorkflowActivityContext context, CompleteWorkAdmissionInput input)
        => admission.Tenant(WorkAdmission.Partition(input.TenantId)).ReleaseAsync(input.WorkId, input.Fence);
}
