// <copyright file="WireContractValue.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

/// <summary>One closed value, keyed by its owning set and emitted token.</summary>
/// <param name="Identity">Stable member identity, including the underlying value for a CLR enum.</param>
/// <param name="Shape">The serialized JSON kind.</param>
/// <param name="IntroducedIn">The V1 register revision that first reserved the value.</param>
internal sealed record WireContractValue(string Identity, string Shape, string IntroducedIn);
