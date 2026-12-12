// <copyright file="DeploymentReservation.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using System.Runtime.Serialization;
using System.Text.Json.Serialization;

/// <summary>Capacity only. The deployment owner never receives an operation or workflow reference.</summary>
/// <param name="Partition">Opaque tenant partition.</param>
/// <param name="Interactive">Whether this is a synchronous request that may use query-only headroom.</param>
/// <param name="PriorityIngestion">Whether a durable single ingest can use ingestion headroom.</param>
/// <param name="Ready">Whether its owner has offered the work for dispatch.</param>
/// <param name="Running">Whether capacity has been acquired.</param>
/// <param name="EnqueuedAt">The durable ordering of work in the partition.</param>
[DataContract(Name = "dr")]
internal sealed record DeploymentReservation(
    [property: DataMember(Name = "p"), JsonPropertyName("p")] string Partition,
    [property: DataMember(Name = "i"), JsonPropertyName("i"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Interactive = false,
    [property: DataMember(Name = "pi"), JsonPropertyName("pi"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool PriorityIngestion = false,
    [property: DataMember(Name = "rd"), JsonPropertyName("rd"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Ready = false,
    [property: DataMember(Name = "rn"), JsonPropertyName("rn"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Running = false,
    [property: DataMember(Name = "eq"), JsonPropertyName("eq"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] DateTimeOffset EnqueuedAt = default);
