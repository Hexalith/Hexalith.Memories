// <copyright file="EmbeddingRetryPressure.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Actors;

using System.Runtime.Serialization;

/// <summary>Per-tenant pressure used to admit natural language embedding retry work.</summary>
/// <param name="LivePermits">The permits actually granted to live traffic in the shared window.</param>
/// <param name="CeilingPerMinute">The current shared ceiling.</param>
/// <param name="ProviderCooldownActive">Whether a provider 429 currently prevents new permits.</param>
/// <param name="IsAccountingComplete">Whether the entire current shared window has classified permits.</param>
[DataContract]
public sealed record EmbeddingRetryPressure(
    [property: DataMember] int LivePermits,
    [property: DataMember] int CeilingPerMinute,
    [property: DataMember] bool ProviderCooldownActive,
    [property: DataMember] bool IsAccountingComplete);
