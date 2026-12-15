// <copyright file="TrustedInternalTransport.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication;

using System.Net;
using System.Security.Cryptography;
using System.Text;

using Dapr;
using Dapr.Client;

using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.ServiceDefaults.Security;

/// <summary>Resolves workload identity only on the enrolled Dapr mTLS and local app-token channels.</summary>
internal sealed class TrustedInternalTransport(IConfiguration configuration, DaprClient daprClient)
{
    private const string CallerAppHeader = "dapr-caller-app-id";
    private const string CallerNamespaceHeader = "dapr-caller-namespace";
    private const string CalleeAppHeader = "dapr-callee-app-id";

    // Enrollment attests to the receiver's mTLS trust domain and deny-by-default invocation policy.
    private readonly string? _worker = configuration["TrustedInternalAdmission:WorkerAppId"];
    private readonly string? _namespace = configuration["TrustedInternalAdmission:Namespace"];
    private readonly string? _channelToken = configuration["TrustedInternalAdmission:ReceiverChannelToken"];
    private readonly string? _appToken = configuration[DaprApplicationTokenMiddleware.AppApiTokenEnvironmentVariable];
    private readonly string? _sidecarApiToken = configuration["DAPR_API_TOKEN"];
    private readonly string _httpEndpoint = configuration["DAPR_HTTP_ENDPOINT"]
        ?? $"http://localhost:{configuration["DAPR_HTTP_PORT"] ?? "3500"}";
    private readonly string _grpcEndpoint = configuration["DAPR_GRPC_ENDPOINT"]
        ?? $"http://localhost:{configuration["DAPR_GRPC_PORT"] ?? "50001"}";

    /// <summary>Gets whether the host explicitly enrolled the qualified receiver and worker.</summary>
    internal bool IsEnrolled { get; } = configuration.GetValue<bool>("TrustedInternalAdmission:Enabled");

    /// <summary>Identifies requests on the enrolled endpoint that present Dapr invocation metadata.</summary>
    internal static bool PresentsInvocationMetadata(HttpRequest request)
        => request.Headers.ContainsKey(CallerAppHeader)
            || request.Headers.ContainsKey(CallerNamespaceHeader)
            || request.Headers.ContainsKey(CalleeAppHeader);

    /// <summary>Reads caller metadata only after checking the receiver-exclusive app channel.</summary>
    internal async Task<string?> AuthenticateInvocationAsync(HttpContext context)
    {
        HttpRequest request = context.Request;
        string? caller = Header(request, CallerAppHeader);
        if (context.Connection.RemoteIpAddress is not { } remote
            || !IPAddress.IsLoopback(remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote)
            || !TenantProvisioningGrant.IsEnumeratedAppId(caller)
            || Header(request, CallerNamespaceHeader) != _namespace
            || Header(request, CalleeAppHeader) != _worker
            || !MatchesReceiverToken(Header(request, DaprApplicationTokenMiddleware.DaprApiTokenHeader)))
        {
            return null;
        }

        return await AuthenticateLocalWorkerAsync(context.RequestAborted).ConfigureAwait(false) is not null ? caller : null;
    }

    /// <summary>Checks the dedicated SDK-side connection and its runtime-reported local app identity.</summary>
    internal async Task<string?> AuthenticateLocalWorkerAsync(CancellationToken cancellationToken)
    {
        if (!IsEnrolled || !TenantProvisioningGrant.IsEnumeratedAppId(_worker)
            || !TenantProvisioningGrant.IsEnumeratedAppId(_namespace)
            || string.IsNullOrWhiteSpace(_sidecarApiToken) || _sidecarApiToken == _channelToken
            || !MatchesReceiverToken(_appToken) || !IsLoopbackHttpOrigin(_httpEndpoint) || !IsLoopbackEndpoint(_grpcEndpoint))
        {
            return null;
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            DaprMetadata metadata = await daprClient.GetMetadataAsync(timeout.Token).ConfigureAwait(false);
            return metadata.Id == _worker
                && metadata.Extended.TryGetValue("daprRuntimeVersion", out string? version)
                && Version.TryParse(version, out Version? runtime)
                && runtime is { Major: 1, Minor: 19, Build: >= 3 }
                ? _worker
                : null;
        }
        catch (Exception exception) when (exception is DaprException or HttpRequestException
            || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    private static string? Header(HttpRequest request, string name)
        => request.Headers.TryGetValue(name, out var values) && values.Count == 1
            && values[0] is { Length: > 0 } value && !value.Contains(',', StringComparison.Ordinal)
            ? value
            : null;

    private bool MatchesReceiverToken(string? candidate)
        => _channelToken is { Length: >= 32 } && !string.IsNullOrEmpty(candidate)
            && CryptographicOperations.FixedTimeEquals(
                SHA256.HashData(Encoding.UTF8.GetBytes(_channelToken)),
                SHA256.HashData(Encoding.UTF8.GetBytes(candidate)));

    // The EventStore authoritative reader uses a bare HTTP origin for its local Dapr connection.
    private static bool IsLoopbackHttpOrigin(string endpoint)
        => Uri.TryCreate(endpoint, UriKind.Absolute, out Uri? address)
            && address.IsLoopback && address.Scheme == Uri.UriSchemeHttp && address.AbsolutePath == "/"
            && address.UserInfo.Length == 0 && address.Query.Length == 0 && address.Fragment.Length == 0;

    private static bool IsLoopbackEndpoint(string endpoint)
        => Uri.TryCreate(endpoint, UriKind.Absolute, out Uri? address)
            && address.IsLoopback && address.Scheme is "http" or "https";
}
