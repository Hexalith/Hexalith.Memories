// <copyright file="OperatorArtifactLogMessages.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

using Microsoft.Extensions.Logging;

/// <summary>
/// Source-generated structured audit and diagnostic log messages for the AD-5 operator identity
/// artifact. Log entries record redacted metadata only and never emit secret payloads or raw JSON.
/// </summary>
internal static partial class OperatorArtifactLogMessages
{
    /// <summary>Logs a sanitized failure reading the operator artifact from the Dapr secret store.</summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="secretStoreName">The configured Dapr secret store name.</param>
    /// <param name="secretKey">The configured secret key name.</param>
    /// <param name="diagnosticCode">The closed failure diagnostic code.</param>
    [LoggerMessage(
        EventId = 34801,
        Level = LogLevel.Warning,
        Message = "AD-5 operator artifact read failed closed from secret store '{SecretStoreName}' key '{SecretKey}' with diagnostic {DiagnosticCode}.")]
    public static partial void ArtifactReadFailed(
        ILogger logger,
        string secretStoreName,
        string secretKey,
        OperatorArtifactDiagnosticCode diagnosticCode);

    /// <summary>Logs a sanitized failure validating the operator artifact loaded from the Dapr secret store.</summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="secretStoreName">The configured Dapr secret store name.</param>
    /// <param name="secretKey">The configured secret key name.</param>
    /// <param name="diagnosticCode">The closed validation failure diagnostic code.</param>
    [LoggerMessage(
        EventId = 34802,
        Level = LogLevel.Warning,
        Message = "AD-5 operator artifact validation failed closed for secret store '{SecretStoreName}' key '{SecretKey}' with diagnostic {DiagnosticCode}.")]
    public static partial void ArtifactValidationFailed(
        ILogger logger,
        string secretStoreName,
        string secretKey,
        OperatorArtifactDiagnosticCode diagnosticCode);

    /// <summary>Logs a sanitized refusal of an operator artifact publication attempt.</summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="diagnosticCode">The closed refusal diagnostic code.</param>
    /// <param name="callerIssuer">The caller's normalized OIDC issuer when available, otherwise <c>(unavailable)</c>.</param>
    /// <param name="callerSubject">The caller's normalized OIDC subject when available, otherwise <c>(unavailable)</c>.</param>
    /// <param name="expectedCurrentRevision">The expected current revision submitted by the caller.</param>
    /// <param name="requestedRevision">The new revision submitted by the caller, or -1 when unavailable.</param>
    [LoggerMessage(
        EventId = 34803,
        Level = LogLevel.Warning,
        Message = "AD-5 operator artifact publication refused with diagnostic {DiagnosticCode}: callerIssuer={CallerIssuer}, callerSubject={CallerSubject}, expectedCurrentRevision={ExpectedCurrentRevision}, requestedRevision={RequestedRevision}.")]
    public static partial void PublishRefused(
        ILogger logger,
        OperatorArtifactDiagnosticCode diagnosticCode,
        string callerIssuer,
        string callerSubject,
        long expectedCurrentRevision,
        long requestedRevision);

    /// <summary>Logs a redacted structured audit event for an approved operator artifact revision publication.</summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="previousRevision">The prior revision number (0 for initial publication).</param>
    /// <param name="newRevision">The newly published revision number.</param>
    /// <param name="publishedAtUtc">The UTC publication timestamp of the newly published revision.</param>
    /// <param name="expiresAtUtc">The UTC expiration timestamp of the newly published revision.</param>
    /// <param name="writerIssuer">The authenticated single operator writer's OIDC issuer.</param>
    /// <param name="writerSubject">The authenticated single operator writer's OIDC subject.</param>
    /// <param name="changeId">The review record change identifier.</param>
    /// <param name="approvedBy">The review record approver.</param>
    /// <param name="approvedAtUtc">The review record UTC approval timestamp.</param>
    /// <param name="reviewSummary">The content-free review summary.</param>
    /// <param name="addedWorkloads">Sorted workload app IDs added in this revision.</param>
    /// <param name="removedWorkloads">Sorted workload app IDs removed in this revision.</param>
    /// <param name="modifiedWorkloads">Sorted workload app IDs modified in this revision.</param>
    /// <param name="addedHumanOperators">Sorted human operator keys added in this revision.</param>
    /// <param name="removedHumanOperators">Sorted human operator keys removed in this revision.</param>
    /// <param name="modifiedHumanOperators">Sorted human operator keys modified in this revision.</param>
    /// <param name="addedChannelRoutes">Sorted channel route keys added in this revision.</param>
    /// <param name="removedChannelRoutes">Sorted channel route keys removed in this revision.</param>
    /// <param name="modifiedChannelRoutes">Sorted channel route keys modified in this revision.</param>
    [LoggerMessage(
        EventId = 34804,
        Level = LogLevel.Information,
        Message = "AD-5 operator artifact revision published: previousRevision={PreviousRevision}, newRevision={NewRevision}, publishedAtUtc={PublishedAtUtc:O}, expiresAtUtc={ExpiresAtUtc:O}, writerIssuer={WriterIssuer}, writerSubject={WriterSubject}, changeId={ChangeId}, approvedBy={ApprovedBy}, approvedAtUtc={ApprovedAtUtc:O}, reviewSummary={ReviewSummary}, addedWorkloads={AddedWorkloads}, removedWorkloads={RemovedWorkloads}, modifiedWorkloads={ModifiedWorkloads}, addedHumanOperators={AddedHumanOperators}, removedHumanOperators={RemovedHumanOperators}, modifiedHumanOperators={ModifiedHumanOperators}, addedChannelRoutes={AddedChannelRoutes}, removedChannelRoutes={RemovedChannelRoutes}, modifiedChannelRoutes={ModifiedChannelRoutes}.")]
    public static partial void RevisionPublished(
        ILogger logger,
        long previousRevision,
        long newRevision,
        DateTimeOffset publishedAtUtc,
        DateTimeOffset expiresAtUtc,
        string writerIssuer,
        string writerSubject,
        string changeId,
        string approvedBy,
        DateTimeOffset approvedAtUtc,
        string reviewSummary,
        IReadOnlyList<string> addedWorkloads,
        IReadOnlyList<string> removedWorkloads,
        IReadOnlyList<string> modifiedWorkloads,
        IReadOnlyList<string> addedHumanOperators,
        IReadOnlyList<string> removedHumanOperators,
        IReadOnlyList<string> modifiedHumanOperators,
        IReadOnlyList<string> addedChannelRoutes,
        IReadOnlyList<string> removedChannelRoutes,
        IReadOnlyList<string> modifiedChannelRoutes);

    /// <summary>Logs a sanitized warning when an AD-5 operator artifact lookup or authorization check fails closed.</summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="lookupOperation">The closed lookup operation name.</param>
    /// <param name="diagnosticCode">The closed denial diagnostic code.</param>
    [LoggerMessage(
        EventId = 34805,
        Level = LogLevel.Warning,
        Message = "AD-5 operator artifact lookup '{LookupOperation}' denied with diagnostic {DiagnosticCode}.")]
    public static partial void LookupDenied(
        ILogger logger,
        string lookupOperation,
        OperatorArtifactDiagnosticCode diagnosticCode);
}
