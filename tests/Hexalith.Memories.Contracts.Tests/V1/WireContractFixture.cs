// <copyright file="WireContractFixture.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

/// <summary>Optional field extension used with both old and new serializer metadata.</summary>
internal sealed record WireContractFixture
{
    /// <summary>An existing output field.</summary>
    public string Label { get; init; } = string.Empty;

    /// <summary>An additive, explicitly nullable field.</summary>
    public string? Note { get; init; }

    /// <summary>An additive constant getter-only field.</summary>
    public string Summary => "fixed";
}
