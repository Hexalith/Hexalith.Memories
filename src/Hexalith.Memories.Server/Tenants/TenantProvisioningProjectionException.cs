// <copyright file="TenantProvisioningProjectionException.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tenants;

/// <summary>Indicates that a provisioning commit or its registry projection could not be confirmed.</summary>
/// <param name="message">A diagnostic message for the failed operation.</param>
internal sealed class TenantProvisioningProjectionException(string message) : InvalidOperationException(message);
