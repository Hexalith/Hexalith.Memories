// <copyright file="TenantGrantAmendmentResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.V1;

/// <summary>Confirms a verified amendment without disclosing membership.</summary>
/// <param name="Revision">The committed and verified revision.</param>
public sealed record TenantGrantAmendmentResult(long Revision);
