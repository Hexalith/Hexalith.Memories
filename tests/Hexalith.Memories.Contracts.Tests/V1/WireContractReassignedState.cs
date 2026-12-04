// <copyright file="WireContractReassignedState.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

/// <summary>Uses the original tokens while reassigning the identity of one value.</summary>
internal enum WireContractReassignedState
{
    /// <summary>A wire token bound to a different underlying value.</summary>
    Ready = 9,

    /// <summary>The unchanged value.</summary>
    Future = 2,
}
