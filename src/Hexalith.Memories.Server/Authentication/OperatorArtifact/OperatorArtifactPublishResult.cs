// <copyright file="OperatorArtifactPublishResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Represents the outcome of an AD-5 operator identity artifact revision publication attempt.
/// </summary>
public sealed record OperatorArtifactPublishResult
{
    private OperatorArtifactPublishResult(
        bool succeeded,
        long previousRevision,
        long newRevision,
        OperatorPrincipalIdentity? publishedBy,
        OperatorArtifactReviewRecord? review,
        OperatorArtifactChangeSummary? changes,
        OperatorArtifactDiagnosticCode diagnosticCode,
        string? sanitizedMessage)
    {
        Succeeded = succeeded;
        PreviousRevision = previousRevision;
        NewRevision = newRevision;
        PublishedBy = publishedBy;
        Review = review;
        Changes = changes;
        DiagnosticCode = diagnosticCode;
        SanitizedMessage = sanitizedMessage;
    }

    /// <summary>Gets a value indicating whether publication committed atomically.</summary>
    public bool Succeeded { get; }

    /// <summary>Gets the previous revision number (0 on initial publication or failure).</summary>
    public long PreviousRevision { get; }

    /// <summary>Gets the newly published revision number (0 on failure).</summary>
    public long NewRevision { get; }

    /// <summary>Gets the authenticated operator writer identity on success.</summary>
    public OperatorPrincipalIdentity? PublishedBy { get; }

    /// <summary>Gets the review record governing the published revision on success.</summary>
    public OperatorArtifactReviewRecord? Review { get; }

    /// <summary>Gets the redacted diff summary of affected mappings on success.</summary>
    public OperatorArtifactChangeSummary? Changes { get; }

    /// <summary>Gets the closed diagnostic code; <see cref="OperatorArtifactDiagnosticCode.None"/> on success.</summary>
    public OperatorArtifactDiagnosticCode DiagnosticCode { get; }

    /// <summary>Gets the sanitized failure diagnostic message; <see langword="null"/> on success.</summary>
    public string? SanitizedMessage { get; }

    /// <summary>Creates a successful publication result carrying observable revision metadata.</summary>
    /// <param name="previousRevision">The prior revision number.</param>
    /// <param name="newRevision">The newly committed revision number.</param>
    /// <param name="publishedBy">The authenticated single operator writer identity.</param>
    /// <param name="review">The approved review record.</param>
    /// <param name="changes">The redacted diff summary of affected workloads, operators, and routes.</param>
    /// <returns>A successful <see cref="OperatorArtifactPublishResult"/>.</returns>
    public static OperatorArtifactPublishResult Success(
        long previousRevision,
        long newRevision,
        OperatorPrincipalIdentity publishedBy,
        OperatorArtifactReviewRecord review,
        OperatorArtifactChangeSummary changes)
    {
        ArgumentNullException.ThrowIfNull(publishedBy);
        ArgumentNullException.ThrowIfNull(review);
        ArgumentNullException.ThrowIfNull(changes);
        return new OperatorArtifactPublishResult(
            true,
            previousRevision,
            newRevision,
            publishedBy,
            review,
            changes,
            OperatorArtifactDiagnosticCode.None,
            null);
    }

    /// <summary>Creates a failed publication result carrying a sanitized diagnostic.</summary>
    /// <param name="diagnosticCode">The non-none refusal or failure diagnostic code.</param>
    /// <param name="sanitizedMessage">A sanitized message containing no secret values.</param>
    /// <returns>A failed <see cref="OperatorArtifactPublishResult"/>.</returns>
    public static OperatorArtifactPublishResult Failure(
        OperatorArtifactDiagnosticCode diagnosticCode,
        string sanitizedMessage)
    {
        if (diagnosticCode == OperatorArtifactDiagnosticCode.None || !Enum.IsDefined(diagnosticCode))
        {
            throw new ArgumentException("A failure result must specify a defined non-None diagnostic code.", nameof(diagnosticCode));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(sanitizedMessage);
        return new OperatorArtifactPublishResult(
            false,
            0,
            0,
            null,
            null,
            null,
            diagnosticCode,
            sanitizedMessage);
    }
}
