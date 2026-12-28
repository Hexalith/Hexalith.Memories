// <copyright file="TrustedInternalAuthorizationResultHandler.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication;

using Hexalith.Memories.Server.Endpoints;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

/// <summary>
/// Ensures authorization denials for requests that entered trusted-internal workload admission
/// always return the sanitized <c>403 TENANT_FORBIDDEN</c> contract instead of falling back to
/// a JWT bearer <c>401</c> challenge or empty <c>403</c> body.
/// </summary>
internal sealed class TrustedInternalAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _defaultHandler = new();

    /// <inheritdoc />
    public Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        if (!authorizeResult.Succeeded && TrustedInternalAdmissionMiddleware.HasWorkloadAdmissionContext(context))
        {
            return ErrorResults.TenantForbiddenResult().ExecuteAsync(context);
        }

        return _defaultHandler.HandleAsync(next, context, policy, authorizeResult);
    }
}
