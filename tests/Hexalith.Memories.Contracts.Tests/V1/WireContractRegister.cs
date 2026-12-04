// <copyright file="WireContractRegister.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

/// <summary>The versioned declared contract and the independently observed contract share this structure.</summary>
/// <param name="FormatVersion">The register file format version.</param>
/// <param name="FieldPresencePolicy">The adopted presence policy, distinct from observed live exceptions.</param>
/// <param name="Fields">The fields keyed by containing type and case-sensitive wire name.</param>
/// <param name="ClosedSets">The closed values keyed by set and case-sensitive wire value.</param>
internal sealed record WireContractRegister(
    int FormatVersion,
    string FieldPresencePolicy,
    Dictionary<string, Dictionary<string, WireContractField>> Fields,
    Dictionary<string, Dictionary<string, WireContractValue>> ClosedSets);
