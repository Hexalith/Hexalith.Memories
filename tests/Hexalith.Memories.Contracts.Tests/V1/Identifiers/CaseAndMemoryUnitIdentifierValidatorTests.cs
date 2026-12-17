// <copyright file="CaseAndMemoryUnitIdentifierValidatorTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1.Identifiers;

using Hexalith.Memories.Contracts.V1.Identifiers;

using Shouldly;

public sealed class CaseAndMemoryUnitIdentifierValidatorTests
{
    [Theory]
    [InlineData("00000000000000000000000000", true)]
    [InlineData("7ZZZZZZZZZZZZZZZZZZZZZZZZZ", true)]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAV", true)]
    [InlineData("01arz3ndektsv4rrffq69g5fav", false)]
    [InlineData("8ZZZZZZZZZZZZZZZZZZZZZZZZZ", false)]
    [InlineData("A1ARZ3NDEKTSV4RRFFQ69G5FAV", false)]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAI", false)]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAL", false)]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAO", false)]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAU", false)]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAＺ", false)]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAV ", false)]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAV\n", false)]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FA", false)]
    [InlineData("45ccfc2d-cdfd-42dc-8a64-16e9d12826e1", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsValid_EnforcesExactIdentifierGrammar(string? identifier, bool expected)
        => CaseAndMemoryUnitIdentifierValidator.IsValid(identifier).ShouldBe(expected);
}
