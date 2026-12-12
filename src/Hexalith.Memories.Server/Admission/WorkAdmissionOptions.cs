// <copyright file="WorkAdmissionOptions.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

/// <summary>Bounds queued and running units at both quota owners.</summary>
internal sealed class WorkAdmissionOptions
{
    /// <summary>Gets the maximum pending units in a tenant.</summary>
    public int TenantPending { get; init; } = 1_000;

    /// <summary>Gets the maximum pending units in a deployment.</summary>
    public int DeploymentPending { get; init; } = 10_000;

    /// <summary>Gets the maximum running units in a tenant.</summary>
    public int TenantRunning { get; init; } = 32;

    /// <summary>Gets the maximum running units in a deployment.</summary>
    public int DeploymentRunning { get; init; } = 128;

    /// <summary>Gets the tenant running headroom reserved for interactive work.</summary>
    public int TenantInteractiveHeadroom { get; init; } = 10;

    /// <summary>Gets the deployment running headroom reserved for interactive work.</summary>
    public int DeploymentInteractiveHeadroom { get; init; } = 32;

    /// <summary>Gets the tenant running headroom reserved for single ingestion above the background ceiling.</summary>
    public int TenantIngestionHeadroom { get; init; } = 4;

    /// <summary>Gets the deployment running headroom reserved for single ingestion above the background ceiling.</summary>
    public int DeploymentIngestionHeadroom { get; init; } = 16;

    /// <summary>Gets the retry interval returned when no capacity is available.</summary>
    public int RetryAfterSeconds { get; init; } = 1;

    /// <summary>Checks that both owners have bounded state and usable capacity in each priority class.</summary>
    public bool IsValid()
        => TenantPending > 0 && DeploymentPending >= TenantPending && DeploymentPending <= 10_000
        && TenantInteractiveHeadroom > 0 && TenantInteractiveHeadroom < TenantRunning
        && TenantIngestionHeadroom > 0 && TenantIngestionHeadroom < TenantRunning - TenantInteractiveHeadroom
        && DeploymentRunning >= TenantRunning && DeploymentRunning <= 1_024
        && DeploymentInteractiveHeadroom >= TenantInteractiveHeadroom && DeploymentInteractiveHeadroom < DeploymentRunning
        && DeploymentIngestionHeadroom >= TenantIngestionHeadroom
        && DeploymentIngestionHeadroom < DeploymentRunning - DeploymentInteractiveHeadroom
        && RetryAfterSeconds is >= 1 and <= 5;
}
