// <copyright file="RetryBackpressureGrant.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.NaturalLanguage;

/// <summary>Short-lived authority issued to one worker for one tenant's due retry tick.</summary>
/// <param name="TenantId">The exact tenant admitted for this tick.</param>
/// <param name="Token">The unique grant token.</param>
/// <param name="BatchSize">The bounded number of queue candidates the grant permits inspecting.</param>
/// <param name="IsOverride">Whether the grant permits only one dispatch commitment.</param>
internal sealed record RetryBackpressureGrant(string TenantId, string Token, int BatchSize, bool IsOverride);
