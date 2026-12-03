// <copyright file="EmbeddingLivePermitWindow.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Actors;

/// <summary>Activation-local retry pressure, never persisted alongside the shared quota.</summary>
/// <param name="Quota">The expected shared quota snapshot, to detect intervening legacy writes.</param>
/// <param name="LivePermits">The number of granted live permits.</param>
/// <param name="ProviderCooldown">Whether this window is closed by a provider response.</param>
/// <param name="IsAccountingComplete">Whether the entire current window was tracked.</param>
internal sealed record EmbeddingLivePermitWindow(RateLimitState Quota, int LivePermits, bool ProviderCooldown, bool IsAccountingComplete);
