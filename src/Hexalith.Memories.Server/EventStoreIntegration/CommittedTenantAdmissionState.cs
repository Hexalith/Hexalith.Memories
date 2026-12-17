// <copyright file="CommittedTenantAdmissionState.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Actors;

/// <summary>Authority-relevant state folded from one committed tenant stream.</summary>
/// <param name="Status">The committed lifecycle status.</param>
/// <param name="GrantedAppIds">Effective ordinal grant membership.</param>
/// <param name="ProvisioningAttemptId">The committed owner of the provisioning attempt.</param>
/// <param name="InitiatingPrincipal">The principal recorded for provisioning.</param>
/// <param name="ProjectionPair">The pair committed for this tenant, when available.</param>
internal sealed record CommittedTenantAdmissionState(
    TenantStatus Status,
    IReadOnlyList<string> GrantedAppIds,
    string? ProvisioningAttemptId,
    string? InitiatingPrincipal,
    TenantProjectionPair? ProjectionPair = null);
