// <copyright file="OperatorPrincipalClaimHelper.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

using System.Security.Claims;

/// <summary>
/// Extracts normalized OIDC <c>(Issuer, Subject)</c> operator identities from an authenticated
/// <see cref="ClaimsPrincipal"/> while enforcing the AD-5 zero-tenant-claim boundary.
/// </summary>
public static class OperatorPrincipalClaimHelper
{
    private static readonly string[] BuiltInTenantClaimTypes =
    [
        ServerTenantClaimsTransformation.TenantClaimType,
        "tenant_id",
        "tenants",
        "tid",
        "tenant",
    ];

    /// <summary>
    /// Validates that <paramref name="principal"/> is authenticated, carries zero tenant claims,
    /// and supplies unambiguous normalized OIDC <c>iss</c> and <c>sub</c>/<see cref="ClaimTypes.NameIdentifier"/> claims.
    /// Caller-supplied privilege or role claims are ignored.
    /// </summary>
    /// <param name="principal">The caller principal to inspect.</param>
    /// <param name="configuredTenantClaimName">Optional configured tenant claim name from <see cref="MemoriesServerAuthenticationOptions.TenantClaimName"/>.</param>
    /// <param name="identity">The extracted ordinal <see cref="OperatorPrincipalIdentity"/> on success.</param>
    /// <param name="diagnosticCode">The failure diagnostic code when extraction fails; <see cref="OperatorArtifactDiagnosticCode.None"/> on success.</param>
    /// <param name="sanitizedMessage">A sanitized failure message when extraction fails; <see langword="null"/> on success.</param>
    /// <returns><see langword="true"/> when a valid tenant-free operator identity was extracted; otherwise <see langword="false"/>.</returns>
    public static bool TryExtractOperatorPrincipal(
        ClaimsPrincipal? principal,
        string? configuredTenantClaimName,
        out OperatorPrincipalIdentity? identity,
        out OperatorArtifactDiagnosticCode diagnosticCode,
        out string? sanitizedMessage)
    {
        identity = null;

        if (principal is null || principal.Identity is null || !principal.Identity.IsAuthenticated)
        {
            diagnosticCode = OperatorArtifactDiagnosticCode.UnauthenticatedPrincipal;
            sanitizedMessage = "An authenticated principal is required for operator identity resolution.";
            return false;
        }

        if (HasAnyTenantClaim(principal, configuredTenantClaimName))
        {
            diagnosticCode = OperatorArtifactDiagnosticCode.TenantClaimForbiddenForOperator;
            sanitizedMessage = "Operator principals must not carry tenant claims.";
            return false;
        }

        if (!TryExtractSingleClaimValue(principal, ["iss"], out string? issuer, out bool issuerHasWildcard))
        {
            diagnosticCode = issuerHasWildcard
                ? OperatorArtifactDiagnosticCode.WildcardNotAllowed
                : OperatorArtifactDiagnosticCode.UnauthenticatedPrincipal;
            sanitizedMessage = issuerHasWildcard
                ? "Wildcard values are not permitted in operator issuer claims."
                : "Authenticated principal lacks a valid unambiguous OIDC issuer claim.";
            return false;
        }

        if (!TryExtractSingleClaimValue(principal, ["sub", ClaimTypes.NameIdentifier], out string? subject, out bool subjectHasWildcard))
        {
            diagnosticCode = subjectHasWildcard
                ? OperatorArtifactDiagnosticCode.WildcardNotAllowed
                : OperatorArtifactDiagnosticCode.UnauthenticatedPrincipal;
            sanitizedMessage = subjectHasWildcard
                ? "Wildcard values are not permitted in operator subject claims."
                : "Authenticated principal lacks a valid unambiguous OIDC subject claim.";
            return false;
        }

        identity = new OperatorPrincipalIdentity(issuer!, subject!);
        diagnosticCode = OperatorArtifactDiagnosticCode.None;
        sanitizedMessage = null;
        return true;
    }

    private static bool HasAnyTenantClaim(ClaimsPrincipal principal, string? configuredTenantClaimName)
    {
        foreach (Claim claim in principal.Claims)
        {
            foreach (string builtIn in BuiltInTenantClaimTypes)
            {
                if (string.Equals(claim.Type, builtIn, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            if (!string.IsNullOrWhiteSpace(configuredTenantClaimName)
                && string.Equals(claim.Type, configuredTenantClaimName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryExtractSingleClaimValue(
        ClaimsPrincipal principal,
        IReadOnlyList<string> claimTypes,
        out string? value,
        out bool hasWildcard)
    {
        value = null;
        hasWildcard = false;

        string? resolved = null;
        foreach (Claim claim in principal.Claims)
        {
            bool matchesType = false;
            foreach (string claimType in claimTypes)
            {
                if (string.Equals(claim.Type, claimType, StringComparison.OrdinalIgnoreCase))
                {
                    matchesType = true;
                    break;
                }
            }

            if (!matchesType)
            {
                continue;
            }

            if (OperatorIdentityArtifactValidator.ContainsWildcard(claim.Value))
            {
                hasWildcard = true;
                return false;
            }

            if (!IsValidClaimValue(claim.Value))
            {
                return false;
            }

            if (resolved is null)
            {
                resolved = claim.Value;
            }
            else if (!string.Equals(resolved, claim.Value, StringComparison.Ordinal))
            {
                return false;
            }
        }

        if (resolved is null)
        {
            return false;
        }

        value = resolved;
        return true;
    }

    private static bool IsValidClaimValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length != value.Trim().Length)
        {
            return false;
        }

        foreach (char c in value)
        {
            if (char.IsControl(c))
            {
                return false;
            }
        }

        return true;
    }
}
