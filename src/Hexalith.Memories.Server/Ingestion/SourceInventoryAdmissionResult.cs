// <copyright file="SourceInventoryAdmissionResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Ingestion;

/// <summary>Result of admitting a workflow instance into <see cref="SourceInventoryStore"/>.</summary>
/// <param name="OwnsAdmission"><see langword="true"/> when this call created the admission entry via CAS.</param>
/// <param name="AlreadyCompleted"><see langword="true"/> when a matching admission entry was already completed for the same intent.</param>
internal readonly record struct SourceInventoryAdmissionResult(bool OwnsAdmission, bool AlreadyCompleted);
