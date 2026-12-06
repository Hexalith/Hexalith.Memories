// <copyright file="CommandAcceptanceResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

/// <summary>Typed result of an idempotent EventStore command acceptance request.</summary>
/// <param name="Outcome">The classified acceptance outcome.</param>
/// <param name="OperationId">The durable EventStore message/operation identifier.</param>
/// <param name="ReasonCode">Optional machine-readable reason code from EventStore or transport classification.</param>
/// <param name="Detail">Optional human-readable detail describing rejection or uncertainty.</param>
/// <param name="IsConflict">True when a rejection represents an idempotency or identity conflict (<c>409</c>).</param>
/// <param name="RetryAfterSeconds">Optional retry delay hint in seconds when the outcome is uncertain.</param>
public sealed record CommandAcceptanceResult(
    CommandAcceptanceOutcome Outcome,
    string OperationId,
    string? ReasonCode = null,
    string? Detail = null,
    bool IsConflict = false,
    int? RetryAfterSeconds = null)
{
    /// <summary>Creates a confirmed acceptance result.</summary>
    /// <param name="operationId">The confirmed EventStore operation identifier.</param>
    /// <returns>An accepted result.</returns>
    public static CommandAcceptanceResult Accepted(string operationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        return new CommandAcceptanceResult(CommandAcceptanceOutcome.Accepted, operationId);
    }

    /// <summary>Creates a deterministic rejection result.</summary>
    /// <param name="operationId">The rejected operation identifier.</param>
    /// <param name="isConflict">Whether the rejection is a conflict (<c>409</c>) rather than a domain rejection (<c>422</c>).</param>
    /// <param name="reasonCode">Optional machine-readable rejection reason code.</param>
    /// <param name="detail">Optional rejection detail message.</param>
    /// <returns>A rejected result.</returns>
    public static CommandAcceptanceResult Rejected(
        string operationId,
        bool isConflict,
        string? reasonCode = null,
        string? detail = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        return new CommandAcceptanceResult(
            CommandAcceptanceOutcome.Rejected,
            operationId,
            reasonCode,
            detail,
            isConflict);
    }

    /// <summary>Creates an uncertain acceptance result.</summary>
    /// <param name="operationId">The submitted operation identifier.</param>
    /// <param name="reasonCode">Optional machine-readable uncertainty reason code.</param>
    /// <param name="detail">Optional detail describing why acceptance is uncertain.</param>
    /// <param name="retryAfterSeconds">Optional retry-after delay in seconds.</param>
    /// <returns>An uncertain result.</returns>
    public static CommandAcceptanceResult Uncertain(
        string operationId,
        string? reasonCode = null,
        string? detail = null,
        int? retryAfterSeconds = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        return new CommandAcceptanceResult(
            CommandAcceptanceOutcome.Uncertain,
            operationId,
            reasonCode,
            detail,
            IsConflict: false,
            RetryAfterSeconds: retryAfterSeconds);
    }
}
