// <copyright file="IngestionAcceptedResponse.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.V1;

/// <summary>Response for POST /api/v1/ingest after authoritative EventStore acceptance and workflow scheduling.</summary>
/// <param name="InstanceId">The scheduled ingestion workflow instance identifier.</param>
/// <param name="MemoryUnitId">The authoritative memory unit identifier accepted by EventStore.</param>
/// <param name="OperationId">The durable EventStore operation identifier for this ingestion acceptance.</param>
public sealed record IngestionAcceptedResponse(
    string InstanceId,
    string MemoryUnitId,
    string OperationId);
