// <copyright file="WorkAdmissionRefusedException.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

/// <summary>Signals refusal before a unit can be dispatched or an irreversible command accepted.</summary>
internal sealed class WorkAdmissionRefusedException()
    : InvalidOperationException("Tenant or deployment work capacity is busy. Retry after the admission interval.");
