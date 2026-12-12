// <copyright file="CompleteWorkAdmissionBatchInput.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

/// <summary>Fences a batched terminal release against the exact owned reservations of one workflow tenant.</summary>
/// <param name="TenantId">The initiating workflow's trusted tenant.</param>
/// <param name="Releases">The completed work identifiers and their exact deployment fences.</param>
internal sealed record CompleteWorkAdmissionBatchInput(string TenantId, InteractiveWorkRelease[] Releases);
