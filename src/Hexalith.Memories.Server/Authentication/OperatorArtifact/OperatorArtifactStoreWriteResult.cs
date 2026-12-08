// <copyright file="OperatorArtifactStoreWriteResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Represents the atomic write outcome returned by <see cref="IOperatorArtifactPublicationStore"/>.
/// </summary>
public sealed record OperatorArtifactStoreWriteResult
{
    private OperatorArtifactStoreWriteResult(
        bool succeeded,
        OperatorArtifactDiagnosticCode diagnosticCode,
        string? sanitizedMessage)
    {
        Succeeded = succeeded;
        DiagnosticCode = diagnosticCode;
        SanitizedMessage = sanitizedMessage;
    }

    /// <summary>Gets a value indicating whether the atomic revision write committed.</summary>
    public bool Succeeded { get; }

    /// <summary>Gets the closed diagnostic code on failure; <see cref="OperatorArtifactDiagnosticCode.None"/> on success.</summary>
    public OperatorArtifactDiagnosticCode DiagnosticCode { get; }

    /// <summary>Gets a sanitized diagnostic message on failure; <see langword="null"/> on success.</summary>
    public string? SanitizedMessage { get; }

    /// <summary>Creates a successful write result.</summary>
    /// <returns>A successful <see cref="OperatorArtifactStoreWriteResult"/>.</returns>
    public static OperatorArtifactStoreWriteResult Success()
        => new(true, OperatorArtifactDiagnosticCode.None, null);

    /// <summary>Creates a failed write result with a sanitized diagnostic.</summary>
    /// <param name="diagnosticCode">The non-none failure diagnostic code.</param>
    /// <param name="sanitizedMessage">A sanitized error message containing no secret values.</param>
    /// <returns>A failed <see cref="OperatorArtifactStoreWriteResult"/>.</returns>
    public static OperatorArtifactStoreWriteResult Failure(
        OperatorArtifactDiagnosticCode diagnosticCode,
        string sanitizedMessage)
    {
        if (diagnosticCode == OperatorArtifactDiagnosticCode.None || !Enum.IsDefined(diagnosticCode))
        {
            throw new ArgumentException("A failure result must specify a defined non-None diagnostic code.", nameof(diagnosticCode));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(sanitizedMessage);
        return new OperatorArtifactStoreWriteResult(false, diagnosticCode, sanitizedMessage);
    }
}
