// <copyright file="RedisScanCoverageException.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tenants;

/// <summary>Indicates that a tenant cursor scan cannot confirm complete cluster coverage.</summary>
internal sealed class RedisScanCoverageException() : Exception("Redis cluster key scan coverage is incomplete or unavailable.");
