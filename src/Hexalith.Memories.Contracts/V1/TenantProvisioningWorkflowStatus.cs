// <copyright file="TenantProvisioningWorkflowStatus.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.V1;

/// <summary>Safe public status of the initiating operator's tenant provisioning workflow.</summary>
/// <param name="WorkflowName">The tenant provisioning workflow name.</param>
/// <param name="Exists">Whether the workflow exists.</param>
/// <param name="IsWorkflowRunning">Whether the workflow is running.</param>
/// <param name="IsWorkflowCompleted">Whether the workflow has reached a terminal runtime status.</param>
/// <param name="CreatedAt">The workflow creation timestamp.</param>
/// <param name="LastUpdatedAt">The latest workflow state transition timestamp.</param>
/// <param name="RuntimeStatus">The numeric workflow runtime status exposed on the status route.</param>
/// <param name="ProvisioningStatus">The completed tenant provisioning outcome when available.</param>
public sealed record TenantProvisioningWorkflowStatus(
    string WorkflowName,
    bool Exists,
    bool IsWorkflowRunning,
    bool IsWorkflowCompleted,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastUpdatedAt,
    int RuntimeStatus,
    TenantStatus? ProvisioningStatus);
