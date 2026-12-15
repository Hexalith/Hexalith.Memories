// <copyright file="TrustedInternalPrincipal.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication;

/// <summary>The admitted workload and any independently validated delegated bearer subject.</summary>
/// <param name="TenantId">The exact authorized tenant.</param>
/// <param name="CanonicalPrincipal">The workload's canonical operator-artifact principal.</param>
/// <param name="DelegatedSubject">The validated bearer subject when supplied.</param>
internal sealed record TrustedInternalPrincipal(string TenantId, string CanonicalPrincipal, string? DelegatedSubject);
