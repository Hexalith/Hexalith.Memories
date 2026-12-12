// <copyright file="CompleteWorkAdmissionInput.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

/// <summary>Fences a terminal release against the original owned reservation.</summary>
/// <param name="TenantId">The initiating workflow's trusted tenant.</param>
/// <param name="WorkId">The stable reference from admission.</param>
/// <param name="Fence">The exact reservation's opaque fence.</param>
internal sealed record CompleteWorkAdmissionInput(string TenantId, string WorkId, string Fence);
