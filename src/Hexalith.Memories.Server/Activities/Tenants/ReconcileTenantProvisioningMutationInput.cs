// <copyright file="ReconcileTenantProvisioningMutationInput.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Tenants;

using Hexalith.Memories.Contracts.V1;

/// <summary>Identifies a provisioning workflow waiting on an admitted mutation.</summary>
/// <param name="TenantId">The tenant bound to the workflow.</param>
/// <param name="WorkflowInstanceId">The exact provisioning attempt.</param>
/// <param name="InitiatingPrincipal">The original operator bound to the run.</param>
/// <param name="TerminalStatus">The recorded terminal status, or null while waiting to compensate.</param>
/// <param name="MutationToken">The exact reconciled token, or null to inspect the pending mutation.</param>
internal sealed record ReconcileTenantProvisioningMutationInput(
    string TenantId,
    string WorkflowInstanceId,
    string InitiatingPrincipal,
    TenantStatus? TerminalStatus,
    string? MutationToken = null);
