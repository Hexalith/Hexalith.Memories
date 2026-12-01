// <copyright file="EmbeddingMigrationConfigurationChange.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Migration;

using System.Runtime.Serialization;

using Hexalith.Memories.Contracts.V1;

/// <summary>Identifies the migration intent the tenant actor must verify before changing its configuration.</summary>
/// <param name="Target">The proposed migration target, which must match the retained marker.</param>
/// <param name="Lease">The current migration owner and staging generation.</param>
/// <param name="RecoveryAttempt">The current recovery attempt when restoring the retained previous configuration.</param>
[DataContract]
public sealed record EmbeddingMigrationConfigurationChange(
    [property: DataMember(Name = "Target")] TenantEmbeddingConfig Target,
    [property: DataMember(Name = "Lease")] EmbeddingMigrationLease Lease,
    [property: DataMember(Name = "RecoveryAttempt")] string? RecoveryAttempt = null);
