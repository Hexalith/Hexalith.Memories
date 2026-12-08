// <copyright file="OperatorArtifactLookupResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Represents the fail-closed outcome of validating or querying the AD-5 operator identity artifact.
/// Failed results carry a closed <see cref="OperatorArtifactDiagnosticCode"/> and sanitized message
/// containing no secret values or raw artifact JSON.
/// </summary>
/// <typeparam name="T">The resolved value type when <see cref="Succeeded"/> is <see langword="true"/>.</typeparam>
public sealed record OperatorArtifactLookupResult<T>
{
    private OperatorArtifactLookupResult(
        bool succeeded,
        T? value,
        OperatorArtifactDiagnosticCode diagnosticCode,
        string? sanitizedMessage)
    {
        Succeeded = succeeded;
        Value = value;
        DiagnosticCode = diagnosticCode;
        SanitizedMessage = sanitizedMessage;
    }

    /// <summary>Gets a value indicating whether the operation succeeded.</summary>
    public bool Succeeded { get; }

    /// <summary>Gets the resolved value when <see cref="Succeeded"/> is <see langword="true"/>; otherwise default.</summary>
    public T? Value { get; }

    /// <summary>Gets the closed diagnostic code; <see cref="OperatorArtifactDiagnosticCode.None"/> on success.</summary>
    public OperatorArtifactDiagnosticCode DiagnosticCode { get; }

    /// <summary>Gets the sanitized diagnostic message on failure; <see langword="null"/> on success.</summary>
    public string? SanitizedMessage { get; }

    /// <summary>Creates a successful lookup result.</summary>
    /// <param name="value">The resolved value.</param>
    /// <returns>A successful <see cref="OperatorArtifactLookupResult{T}"/>.</returns>
    public static OperatorArtifactLookupResult<T> Success(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new OperatorArtifactLookupResult<T>(true, value, OperatorArtifactDiagnosticCode.None, null);
    }

    /// <summary>Creates a failed lookup result carrying a sanitized diagnostic.</summary>
    /// <param name="diagnosticCode">The non-none diagnostic code.</param>
    /// <param name="sanitizedMessage">A sanitized message containing no secret values or raw artifact text.</param>
    /// <returns>A failed <see cref="OperatorArtifactLookupResult{T}"/>.</returns>
    public static OperatorArtifactLookupResult<T> Failure(
        OperatorArtifactDiagnosticCode diagnosticCode,
        string sanitizedMessage)
    {
        if (diagnosticCode == OperatorArtifactDiagnosticCode.None || !Enum.IsDefined(diagnosticCode))
        {
            throw new ArgumentException("A failure result must specify a defined non-None diagnostic code.", nameof(diagnosticCode));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(sanitizedMessage);
        return new OperatorArtifactLookupResult<T>(false, default, diagnosticCode, sanitizedMessage);
    }
}
