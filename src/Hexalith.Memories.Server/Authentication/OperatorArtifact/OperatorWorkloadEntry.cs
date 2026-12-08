// <copyright file="OperatorWorkloadEntry.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Declares an allowlisted workload identity mapping from an authenticated Dapr app ID to a
/// canonical <c>system:*</c> principal and its finite set of operator-scoped lifecycle operations.
/// </summary>
/// <param name="AppId">The authenticated workload app identifier.</param>
/// <param name="CanonicalPrincipal">The canonical <c>system:*</c> principal name.</param>
/// <param name="OperatorScoped">Whether the workload is marked operator-scoped in the AD-5 artifact.</param>
/// <param name="AllowedLifecycleOperations">The finite lifecycle operations the workload may invoke; must be empty when <paramref name="OperatorScoped"/> is <see langword="false"/>.</param>
public sealed record OperatorWorkloadEntry(
    string AppId,
    string CanonicalPrincipal,
    bool OperatorScoped,
    IReadOnlyList<OperatorLifecycleOperation> AllowedLifecycleOperations);
