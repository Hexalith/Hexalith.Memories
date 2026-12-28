// <copyright file="TenantAuthorizationMiddleware.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;

using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

using Microsoft.AspNetCore.Http;

/// <summary>Authorizes tenant-scoped path and query API routes before endpoint business logic executes.</summary>
public sealed class TenantAuthorizationMiddleware(
    RequestDelegate next,
    ILogger<TenantAuthorizationMiddleware> logger)
{
    /// <summary>Names the PATCH endpoint that performs its own operator-only authorization.</summary>
    internal const string GrantAmendmentEndpointName = "MemoriesTenantGrantAmendment";

    /// <summary>Names the operator-only tenant deletion route.</summary>
    internal const string DeletionEndpointName = "MemoriesTenantDeletion";

    /// <summary>Names the operator-only isolation verification route.</summary>
    internal const string VerificationEndpointName = "MemoriesTenantVerification";

    /// <summary>Names the exact endpoint authorized to check tenant-free provisioning status.</summary>
    internal const string ProvisioningStatusEndpointName = "MemoriesTenantProvisionStatus";

    /// <summary>Invokes the middleware.</summary>
    /// <param name="context">The HTTP context.</param>
    /// <param name="authenticationOptions">The configured tenant claim name.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task InvokeAsync(HttpContext context, IOptions<MemoriesServerAuthenticationOptions> authenticationOptions)
    {
        ArgumentNullException.ThrowIfNull(context);

        string? tenantId = TrustedInternalAdmissionMiddleware.HasWorkloadAdmissionContext(context)
            ? context.Request.RouteValues["tenantId"] as string
            : GetTenantId(context);
        string? endpoint = context.GetEndpoint()?.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName;
        if (!string.IsNullOrWhiteSpace(tenantId)
            && !(HttpMethods.IsPatch(context.Request.Method) && endpoint == GrantAmendmentEndpointName)
            && !(HttpMethods.IsDelete(context.Request.Method) && endpoint == DeletionEndpointName)
            && !(HttpMethods.IsPost(context.Request.Method) && endpoint == VerificationEndpointName)
            && !IsTenantFreeProvisioningStatus(context, authenticationOptions.Value.TenantClaimName)
            && !TenantAuthorizationEndpointFilter.TryAuthorizeTenant(
                context,
                tenantId,
                context.Request.Path.Value ?? "unknown",
                logger,
                out IResult? result))
        {
            await result!.ExecuteAsync(context).ConfigureAwait(false);
            return;
        }

        await next(context).ConfigureAwait(false);
    }

    /// <summary>Identifies tenant-free requests for the matched provisioning status GET route.</summary>
    internal static bool IsTenantFreeProvisioningStatus(HttpContext context, string? tenantClaimName)
    {
        if (!HttpMethods.IsGet(context.Request.Method)
            || context.GetEndpoint()?.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName != ProvisioningStatusEndpointName)
        {
            return false;
        }

        return OperatorPrincipalClaimHelper.TryExtractOperatorPrincipal(
            context.User, tenantClaimName, out _, out OperatorArtifactDiagnosticCode diagnostic, out _)
            || diagnostic != OperatorArtifactDiagnosticCode.TenantClaimForbiddenForOperator;
    }

    private static string? GetTenantId(HttpContext context)
    {
        PathString path = context.Request.Path;
        if (path.StartsWithSegments(MemoriesRoutes.Tenants, out PathString remaining))
        {
            string value = remaining.Value ?? string.Empty;
            string[] segments = value.Split('/', StringSplitOptions.RemoveEmptyEntries);
            return segments.Length > 0 ? segments[0] : null;
        }

        if (path.Equals(MemoriesRoutes.Search, StringComparison.OrdinalIgnoreCase)
            && context.Request.Query.TryGetValue("tenantId", out Microsoft.Extensions.Primitives.StringValues tenantValues))
        {
            return tenantValues.ToString();
        }

        return null;
    }
}
