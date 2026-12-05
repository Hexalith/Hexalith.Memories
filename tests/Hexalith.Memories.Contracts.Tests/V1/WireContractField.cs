// <copyright file="WireContractField.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

/// <summary>One wire field, excluding the owning type and wire name that key it.</summary>
/// <param name="Member">The CLR member that owns this name.</param>
/// <param name="Shape">The emitted JSON kind and element or referenced object shape.</param>
/// <param name="Nullable">Whether the declared output value can be null.</param>
/// <param name="Presence">When the writer omits the property, if ever.</param>
/// <param name="RequiredOnRead">Whether older input without the property is rejected.</param>
/// <param name="Order">Zero-based position when all fields are populated.</param>
/// <param name="IntroducedIn">The V1 register revision that first reserved the name.</param>
internal sealed record WireContractField(
    string Member,
    string Shape,
    bool Nullable,
    string Presence,
    bool RequiredOnRead,
    int Order,
    string IntroducedIn);
