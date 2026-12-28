// <copyright file="TrustedInternalAdmission.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.EventStoreIntegration;

using Microsoft.Extensions.Logging;

/// <summary>Applies the shared workload gate to both HTTP and Dapr activity dispatch.</summary>
/// <param name="artifacts">The freshness-enforced AD-5 operator identity artifact lookup.</param>
/// <param name="tenants">The freshness-enforced committed tenant admission stream reader.</param>
/// <param name="clock">The clock proving admission freshness within the 60-second revocation bound.</param>
/// <param name="logger">Optional logger for sanitized freshness denial diagnostics.</param>
internal sealed partial class TrustedInternalAdmission(
    IOperatorIdentityArtifactLookup artifacts,
    CommittedTenantAdmissionReader tenants,
    TimeProvider? clock,
    ILogger<TrustedInternalAdmission>? logger = null)
{
    /// <summary>Checks an authenticated workload against the allowlist and committed tenant evidence.</summary>
    /// <param name="authenticatedAppId">The transport-authenticated caller workload app ID.</param>
    /// <param name="tenantId">The requested canonical tenant identifier.</param>
    /// <param name="delegatedSubject">An independently validated delegated bearer subject, when present.</param>
    /// <param name="provisioning">Optional sealed provisioning verification binding.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <param name="requiredArtifactRevision">Optional artifact revision that must match the resolved workload.</param>
    /// <returns>The freshness-bounded admitted principal, or <see langword="null"/> when denied or unprovable.</returns>
    internal async Task<TrustedInternalPrincipal?> AuthorizeAsync(
        string authenticatedAppId,
        string tenantId,
        string? delegatedSubject,
        TrustedInternalProvisioningBinding? provisioning,
        CancellationToken cancellationToken,
        long? requiredArtifactRevision = null)
    {
        if (!AdmissionAuthorityFreshness.TryGetUtcNow(clock, out DateTimeOffset checkStartedUtc))
        {
            LogFreshnessDenied("missing-clock-evidence");
            return null;
        }

        OperatorArtifactLookupResult<WorkloadIdentityResolution> resolved =
            await artifacts.ResolveWorkloadAsync(authenticatedAppId, cancellationToken).ConfigureAwait(false);
        if (!resolved.Succeeded || resolved.Value is not { } workload || !string.Equals(workload.AppId, authenticatedAppId, StringComparison.Ordinal)
            || (requiredArtifactRevision is { } revision && workload.ArtifactRevision != revision))
        {
            return null;
        }

        if (!AdmissionAuthorityFreshness.IsFresh(workload, clock, out DateTimeOffset afterArtifactUtc, out TimeSpan remainingArtifactWindow))
        {
            LogFreshnessDenied("artifact-freshness-unprovable");
            return null;
        }

        if (afterArtifactUtc < checkStartedUtc)
        {
            LogFreshnessDenied("clock-regression");
            return null;
        }

        CommittedTenantAdmissionState? tenant = await tenants.ReadAsync(
            tenantId,
            cancellationToken,
            workload.RevocationMaxAgeSeconds,
            remainingArtifactWindow).ConfigureAwait(false);
        if (tenant is null)
        {
            if (!AdmissionAuthorityFreshness.IsFresh(workload, clock, out _, out _))
            {
                LogFreshnessDenied("artifact-expired-during-read");
            }

            return null;
        }

        if (!AdmissionAuthorityFreshness.IsFresh(tenant, clock, out DateTimeOffset afterTenantUtc, out _))
        {
            LogFreshnessDenied("tenant-freshness-unprovable");
            return null;
        }

        if (afterTenantUtc < afterArtifactUtc)
        {
            LogFreshnessDenied("clock-regression");
            return null;
        }

        if (!AdmissionAuthorityFreshness.IsFresh(workload, clock, out DateTimeOffset finalUtc, out _)
            || finalUtc < afterTenantUtc)
        {
            LogFreshnessDenied("artifact-expired-during-read");
            return null;
        }

        DateTimeOffset effectiveFreshUntilUtc = workload.FreshUntilUtc < tenant.FreshUntilUtc
            ? workload.FreshUntilUtc
            : tenant.FreshUntilUtc;
        if (finalUtc >= effectiveFreshUntilUtc)
        {
            LogFreshnessDenied("combined-freshness-expired");
            return null;
        }

        TimeSpan? artifactMonotonicWindow = workload.LoadedTimestamp is not null
            ? workload.FreshUntilUtc - workload.LoadedAtUtc
            : null;
        if (provisioning is not null
            && provisioning.AppId == authenticatedAppId && provisioning.TenantId == tenantId
            && workload.AllowsLifecycleOperation(OperatorLifecycleOperation.TenantVerification)
            && tenant.Status == TenantStatus.Provisioning
            && provisioning.InstanceId == tenant.ProvisioningAttemptId
            && provisioning.InitiatingPrincipal == tenant.InitiatingPrincipal)
        {
            return new(
                tenantId,
                workload.CanonicalPrincipal,
                delegatedSubject,
                effectiveFreshUntilUtc,
                workload.LoadedAtUtc,
                tenant.ObservedAtUtc,
                workload.LoadedTimestamp,
                tenant.ObservedTimestamp,
                artifactMonotonicWindow,
                tenant.ObservedMonotonicWindow);
        }

        return tenant.Status == TenantStatus.Active && tenant.GrantedAppIds.Contains(authenticatedAppId, StringComparer.Ordinal)
            ? new(
                tenantId,
                workload.CanonicalPrincipal,
                delegatedSubject,
                effectiveFreshUntilUtc,
                workload.LoadedAtUtc,
                tenant.ObservedAtUtc,
                workload.LoadedTimestamp,
                tenant.ObservedTimestamp,
                artifactMonotonicWindow,
                tenant.ObservedMonotonicWindow)
            : null;
    }

    private void LogFreshnessDenied(string reason)
    {
        if (logger is not null)
        {
            FreshnessVerificationFailed(logger, reason);
        }
    }

    [LoggerMessage(
        EventId = 34431,
        Level = LogLevel.Warning,
        Message = "Trusted internal admission failed closed on 60-second freshness verification: Reason={Reason}.")]
    private static partial void FreshnessVerificationFailed(ILogger logger, string reason);
}
