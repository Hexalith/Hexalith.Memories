// <copyright file="OperatorArtifactPublishRequest.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Request submitted by the authenticated single operator writer to publish a monotonically
/// advanced revision of the AD-5 operator identity artifact.
/// </summary>
/// <param name="ExpectedCurrentRevision">The current persisted revision expected before publication (0 for initial revision 1).</param>
/// <param name="Artifact">The candidate schema-v1 operator identity artifact carrying revision <c>ExpectedCurrentRevision + 1</c>.</param>
public sealed record OperatorArtifactPublishRequest(
    long ExpectedCurrentRevision,
    OperatorIdentityArtifact Artifact);
