// <copyright file="IRetentionPurgeStream.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Telemetry.Retention;

using Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>Scoped access to the live population's separate retention-purge EventStore stream.</summary>
internal interface IRetentionPurgeStream
{
    /// <summary>Reads the authenticated invocation's single bound handoff, independently of request fields.
    /// Requires verified lineage, prior ordinary-access revocation and Deleting or Erased. Returns null on uncertainty.</summary>
    Task<TelemetryPurgeReceipt?> ReadBoundAsync(WorkloadIdentityResolution reader, CancellationToken cancellationToken);

    /// <summary>Compares and appends once per handoff and stage under the live, unexpired reader.
    /// A conflicting or uncertain outcome must be reconciled by an authoritative read.</summary>
    Task AppendAsync(
        WorkloadIdentityResolution reader, TelemetryPurgeReceipt expected, TelemetryPurgeReceipt next,
        CancellationToken cancellationToken);
}
