// <copyright file="WireContractFixtureState.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

/// <summary>A closed set with an existing and a distinct additive value.</summary>
internal enum WireContractFixtureState
{
    /// <summary>The previously registered value.</summary>
    Ready = 1,

    /// <summary>The versioned additive value.</summary>
    Future = 2,
}
