// <copyright file="OperatorArtifactReviewRecord.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Records the mandatory review and change-approval metadata required for every published
/// revision of the AD-5 operator identity artifact.
/// </summary>
/// <param name="ChangeId">The change ticket, pull request, or review record identifier.</param>
/// <param name="ApprovedBy">The reviewing authority identifier.</param>
/// <param name="ApprovedAtUtc">The UTC timestamp when the revision was approved.</param>
/// <param name="Summary">A concise, content-free summary of the approved change.</param>
public sealed record OperatorArtifactReviewRecord(
    string ChangeId,
    string ApprovedBy,
    DateTimeOffset ApprovedAtUtc,
    string Summary);
