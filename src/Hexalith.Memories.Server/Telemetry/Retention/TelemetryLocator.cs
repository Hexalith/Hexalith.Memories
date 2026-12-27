// <copyright file="TelemetryLocator.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Telemetry.Retention;

using Hexalith.Memories.Contracts.V1.Identifiers;

/// <summary>The purgeable operator copy. No part of the address belongs in receipts or diagnostics.</summary>
/// <param name="Owner">The one accepted handoff.</param>
/// <param name="Representation">Opaque tenant marker from the fenced partition.</param>
/// <param name="PartitionAlias">Independent opaque partition identity.</param>
/// <param name="Readers">Approved canonical principals, still subject to the live operator artifact.</param>
internal sealed record TelemetryLocator(
    TelemetryHandoff Owner, string Representation, string PartitionAlias, string[] Readers)
{
    /// <summary>The operator-only read model keyed by the independent handoff ID.</summary>
    internal const string Store = "telemetry-retention-locators";

    /// <summary>Checks the exact handoff, persisted address and mapping-specific access.</summary>
    internal bool Allows(TelemetryHandoff expected, string principal)
        => Owner == expected
            && Representation is { Length: 64 } && Representation.All(char.IsAsciiHexDigitLower)
            && CaseAndMemoryUnitIdentifierValidator.IsValid(PartitionAlias)
            && PartitionAlias != expected.HandoffId && PartitionAlias != expected.PopulationId
            && Readers is not null && Readers.Contains(principal, StringComparer.Ordinal);

    /// <inheritdoc/>
    public override string ToString() => nameof(TelemetryLocator);
}
