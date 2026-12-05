// <copyright file="WireContractSerializationFixture.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

/// <summary>Exercises the same field names under distinct CLR numeric types and serializer options.</summary>
/// <typeparam name="TScore">The CLR type of the score.</typeparam>
internal sealed record WireContractSerializationFixture<TScore>
{
    /// <summary>A score tested with nullable, floating-point, and integer types.</summary>
    public TScore Score { get; init; } = default!;

    /// <summary>An optional descriptive field.</summary>
    public string? Note { get; init; }
}
