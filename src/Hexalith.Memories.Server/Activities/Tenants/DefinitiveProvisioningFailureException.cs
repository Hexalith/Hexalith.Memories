// <copyright file="DefinitiveProvisioningFailureException.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Tenants;

/// <summary>Rejects provisioning after validation has established that no backend command is pending.</summary>
/// <param name="message">The reason provisioning was rejected.</param>
internal sealed class DefinitiveProvisioningFailureException(string message) : InvalidOperationException(message);
