// <copyright file="TenantGrantReceipt.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Domain.Results;

using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;

/// <summary>Fixed-size confirmation of the complete grant decision for the gateway's bounded result channel.</summary>
/// <param name="OperatorArtifactRevision">The authority revision recorded at commit.</param>
/// <param name="Digest">SHA-256 of the canonical typed event, including its previous and resulting sets.</param>
public sealed record TenantGrantReceipt(long OperatorArtifactRevision, string Digest)
{
    /// <summary>Commits to all event fields without returning membership through the gateway.</summary>
    public static TenantGrantReceipt From(TenantGrantAmendedEvent decision)
        => new(decision.Amendment.OperatorArtifactRevision, Convert.ToHexString(
            SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(decision, JsonSerializerOptions.Web))));

    /// <summary>Reconstructs the exact committed event, including on an authorized retry after rotation.</summary>
    public TenantGrantAmendedEvent? Verify(AmendTenantGrantCommand command)
    {
        if (!command.IsValid() || OperatorArtifactRevision <= 0 || OperatorArtifactRevision > command.OperatorArtifactRevision)
        {
            return null;
        }

        var decision = new TenantGrantAmendedEvent(command with { OperatorArtifactRevision = OperatorArtifactRevision },
            command.Change.ExpectedRevision + 1, command.ResultingAppIds());
        return From(decision) == this ? decision : null;
    }
}
