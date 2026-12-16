// <copyright file="TrustedInternalAdmissionMiddleware.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication;

using System.Security.Claims;
using System.Text.Json;

using Hexalith.Memories.Server.Endpoints;

using Microsoft.Extensions.Options;

/// <summary>Admits Dapr workload calls on explicitly enrolled HTTP operations.</summary>
internal sealed class TrustedInternalAdmissionMiddleware(RequestDelegate next)
{
    /// <summary>The authorization policy shared by enrolled endpoints.</summary>
    internal const string PolicyName = "Memories.TrustedInternal.CaseList";

    /// <summary>The endpoint metadata object enrolling the case-list GET.</summary>
    internal static readonly object CaseList = new();

    private static readonly object _principalKey = new();

    /// <summary>Applies admission before tenant-scoped handlers or endpoint filters.</summary>
    public async Task InvokeAsync(
        HttpContext context,
        TrustedInternalTransport transport,
        TrustedInternalAdmission admission,
        IOptions<MemoriesServerAuthenticationOptions> authenticationOptions)
    {
        if (!transport.IsEnrolled || !IsCaseList(context)
            || !TrustedInternalTransport.PresentsInvocationMetadata(context.Request))
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        string? tenantId = context.Request.RouteValues["tenantId"] as string;
        string? appId = await transport.AuthenticateInvocationAsync(context).ConfigureAwait(false);
        if (tenantId is null || appId is null
            || !TryResolveDelegation(context, tenantId, authenticationOptions.Value.TenantClaimName, out string? subject)
            || await admission.AuthorizeAsync(appId, tenantId, subject, null, context.RequestAborted).ConfigureAwait(false)
                is not { } principal)
        {
            await ErrorResults.TenantForbiddenResult().ExecuteAsync(context).ConfigureAwait(false);
            return;
        }

        context.Items[_principalKey] = principal;
        await next(context).ConfigureAwait(false);
    }

    /// <summary>Reads the admitted workload principal only for the matching enrolled operation.</summary>
    internal static TrustedInternalPrincipal? GetPrincipal(HttpContext context)
        => IsCaseList(context) && context.Items.TryGetValue(_principalKey, out object? value)
            ? value as TrustedInternalPrincipal
            : null;

    private static bool IsCaseList(HttpContext context)
        => HttpMethods.IsGet(context.Request.Method) && context.GetEndpoint()?.Metadata.Contains(CaseList) == true;

    private static bool TryResolveDelegation(
        HttpContext context, string tenantId, string tenantClaimName, out string? subject)
    {
        subject = null;
        if (context.User.Identity?.IsAuthenticated != true)
        {
            return !context.Request.Headers.ContainsKey("Authorization");
        }

        string[] subjects = [.. context.User.Claims
            .Where(claim => claim.Type is ClaimTypes.NameIdentifier or "sub")
            .Select(claim => claim.Value).Distinct(StringComparer.Ordinal)];
        // The compatibility transformation normalizes the first claim for each source type.
        string[] tenantClaimTypes = [ServerTenantClaimsTransformation.TenantClaimType, tenantClaimName, "tenants", "tid", "tenant"];
        if (subjects is not [{ Length: > 0 } delegatedSubject]
            || context.User.Claims
                .Where(claim => tenantClaimTypes.Contains(claim.Type, StringComparer.OrdinalIgnoreCase))
                .Any(claim => !MatchesDelegatedTenant(claim.Value, tenantId)))
        {
            return false;
        }

        subject = delegatedSubject;
        return true;
    }

    private static bool MatchesDelegatedTenant(string value, string tenantId)
    {
        value = value.TrimStart();
        if (!value.StartsWith('['))
        {
            return value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .All(assertedTenant => assertedTenant == tenantId);
        }

        try
        {
            return JsonSerializer.Deserialize<string[]>(value) is { } tenants
                && tenants.All(assertedTenant => string.IsNullOrWhiteSpace(assertedTenant) || assertedTenant == tenantId);
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
