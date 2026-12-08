// <copyright file="OperatorLifecycleOperation.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Closed set of AD-5 and AD-17 operator-scoped lifecycle operations that an operator principal
/// may be explicitly granted in the versioned operator identity artifact.
/// </summary>
public enum OperatorLifecycleOperation
{
    /// <summary>Tenant provisioning and tenant-resource creation.</summary>
    TenantProvisioning = 1,

    /// <summary>Tenant resource verification.</summary>
    TenantVerification = 2,

    /// <summary>Tenant lifecycle repair.</summary>
    LifecycleRepair = 3,

    /// <summary>Per-tenant grant amendment.</summary>
    GrantAmendment = 4,

    /// <summary>Per-tenant backend credential rotation.</summary>
    CredentialRotation = 5,

    /// <summary>Tenant-resource migration setup and retirement.</summary>
    TenantMigration = 6,

    /// <summary>Access-telemetry partition provisioning and ordinary-access revocation at erasure handoff.</summary>
    AccessTelemetryPartitionLifecycle = 7,

    /// <summary>Tenant deactivation.</summary>
    TenantDeactivation = 8,

    /// <summary>Tenant deletion initiation.</summary>
    TenantDeletion = 9,

    /// <summary>AD-16 tenant erasure including tenant-content-store erasure and generation-bound completion.</summary>
    TenantErasure = 10,

    /// <summary>AD-17 retention accounting, handoff acknowledgement, expiry cleanup, and purge receipt recording.</summary>
    RetentionAccounting = 11,
}
