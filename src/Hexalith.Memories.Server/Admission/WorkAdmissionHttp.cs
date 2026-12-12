// <copyright file="WorkAdmissionHttp.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using Hexalith.Memories.Server.Endpoints;

using Microsoft.Extensions.Options;

/// <summary>Maps admission refusal without adding a V1 response field.</summary>
internal static class WorkAdmissionHttp
{
    /// <summary>The stable pre-dispatch capacity refusal code.</summary>
    internal const string BusyCode = "WORK_ADMISSION_BUSY";
    /// <summary>The stable admission dependency failure code.</summary>
    internal const string UnavailableCode = "WORK_ADMISSION_UNAVAILABLE";

    /// <summary>Returns a pre-dispatch, retryable capacity refusal.</summary>
    internal static IResult Busy(HttpContext context)
        => Create(context, BusyCode, "Tenant or deployment work capacity is busy.", StatusCodes.Status429TooManyRequests);

    /// <summary>Returns a fail-closed admission dependency error.</summary>
    internal static IResult Unavailable(HttpContext context)
        => Create(context, UnavailableCode, "Work capacity could not be verified.", StatusCodes.Status503ServiceUnavailable);

    /// <summary>Identifies admission dependencies that cannot currently prove capacity.</summary>
    internal static bool IsUnavailable(Exception exception)
        => exception is Dapr.DaprException or HttpRequestException or TimeoutException or Grpc.Core.RpcException;

    private static IResult Create(HttpContext context, string code, string message, int statusCode)
    {
        ErrorResults.SetRetryAfter(context, context.RequestServices.GetService<IOptions<WorkAdmissionOptions>>()?.Value.RetryAfterSeconds ?? 1);
        return Results.Json(new ErrorResponse(code, message, "Retry after the Retry-After interval using the original idempotency token when applicable."), statusCode: statusCode);
    }
}
