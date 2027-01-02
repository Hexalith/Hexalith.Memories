// <copyright file="AspireIngestionPipelineFixture.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Fixtures;

using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Publishing;
using Aspire.Hosting.Testing;
using CommunityToolkit.Aspire.Hosting.Dapr;
using Dapr.Actors;
using Dapr.Actors.Client;
using Hexalith.Memories.AppHost;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Telemetry.Infrastructure;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Admission;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Serialization;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Telemetry;
using Hexalith.Memories.TestHelpers.Process;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using StackExchange.Redis;

/// <summary>Starts the full Aspire topology for end-to-end ingestion workflow tests.</summary>
public sealed partial class AspireIngestionPipelineFixture : IAsyncLifetime
{
    private const string StateStoreName = "statestore";
    private const string TenantRegistryIndexKey = "tenant-registry-index";
    private const string LifecycleOperatorSubject = "integration-test-lifecycle-operator";
    private const string GrantOperatorSubject = "integration-test-grant-operator";
    private const string ProvisioningOperatorSubject = "integration-test-provisioning-operator";

    /// <summary>The allowlisted workload used to verify persisted provisioning grants.</summary>
    internal const string ProvisioningGrantAppId = "integration-grant-workload";

    /// <summary>Gets the allowlisted principal for the fixture's own Dapr app.</summary>
    internal const string WorkerPrincipal = "system:fixture-tenant-worker";

    /// <summary>Gets whether this topology provisions its tenants with the local worker grant.</summary>
    internal bool GrantLocalWorker { get; init; }
    private const string OperatorSecretStoreType = "secretstores.local.file";
    internal const string OpenBaoRecoveryTenantId = "tenant-openbao-recovery";
    internal const string OpenBaoRuntimeCanarySecretName = "story29-runtime-canary";

    /// <summary>Exception data key containing best-effort cleanup failures from fixture initialization.</summary>
    internal const string FailedInitializationCleanupFailuresDataKey =
        "AspireIngestionPipelineFixture.FailedInitializationCleanupFailures";

    /// <summary>Exception data key containing the owned Redis port snapshot from failed Ollama startup.</summary>
    internal const string OllamaStartupRedisPortDataKey = "Owned Ollama startup Redis port";

    /// <summary>Exception data key containing the owned OpenBao port snapshot from failed Ollama startup.</summary>
    internal const string OllamaStartupOpenBaoPortDataKey = "Owned Ollama startup OpenBao port";

    /// <summary>Exception data key containing the owned backend port snapshots from a failed restart.</summary>
    internal const string RestartBackendPortsDataKey = "Owned restart backend ports";

    private static readonly TimeSpan TopologyStartupTimeout = TimeSpan.FromMinutes(12);
    private static readonly TimeSpan ResourceHealthyTimeout = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan EndpointReadyTimeout = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan EndpointProbeTimeout = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan DaprSecretProbeTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EndpointPollInterval = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan DockerVolumeCleanupTimeout = TimeSpan.FromSeconds(30);
    private static readonly HttpStatusCode[] DaprSecretFailClosedStatusCodes =
    [
        HttpStatusCode.BadRequest,
        HttpStatusCode.Unauthorized,
        HttpStatusCode.Forbidden,
        HttpStatusCode.MethodNotAllowed,
        HttpStatusCode.NotAcceptable,
        HttpStatusCode.UnsupportedMediaType,
    ];

    private DistributedApplication? _app;
    private IDistributedApplicationTestingBuilder? _builder;
    private string _daprAppId = string.Empty;
    private readonly string _ownershipGeneration = Guid.NewGuid().ToString("N");
    private string _redisVolumeName = string.Empty;
    private string _falkorVolumeName = string.Empty;
    private string _eventStoreMappedTenantId = string.Empty;
    private ActorProxyFactory? _actorProxyFactory;
    private ActorProxyOptions? _actorProxyOptions;
    private HttpMessageHandler? _actorHttpMessageHandler;
    private HttpClient? _daprStateClient;
    private EnvVarScope? _aspNetCoreEnvironmentScope;
    private EnvVarScope? _dotNetEnvironmentScope;
    private EnvVarScope? _fakeEmbeddingScope;
    private EnvVarScope? _inMemoryCommandStoreScope;
    private EnvVarScope? _daprAppIdScope;
    private EnvVarScope? _daprConfigPathScope;
    private EnvVarScope? _redisVolumeNameScope;
    private EnvVarScope? _falkorVolumeNameScope;
    private EnvVarScope? _eventStoreSourceMapScope;
    private EnvVarScope? _eventStoreRestoreSourceMapScope;
    private EnvVarScope? _enableKeycloakScope;
    private EnvVarScope? _telemetryInMemoryScope;
    private EnvVarScope? _workflowReplaySafetyScope;
    private EnvVarScope? _randomizeProjectPortsScope;
    private readonly EmbeddingProviderTestMode _providerMode;
    private readonly EmbeddingProviderSecret? _embeddingProviderSecret;
    private readonly Uri? _googleHttpEndpoint;
    private readonly bool _allowPrivateHosts;
    private readonly bool _captureMcpTrace;
    private readonly Func<DistributedApplication, CancellationToken, Task>? _beforeClientSetup;
    private readonly string? _daprTokenMode;
    private readonly string _openBaoRuntimeSeedJson;
    private readonly string _openBaoRuntimeCanary = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private byte[]? _accessTelemetryMarkerFingerprint;
    private byte[]? _accessTelemetryClockFingerprint;
    private byte[]? _accessTelemetrySeedFingerprint;
    private string[] _accessTelemetrySeedValues = [];
    private DaprTraceCapture? _daprTraceCapture;
    private IReadOnlyDictionary<string, string>? _daprTraceConfigs;
    private string? _tempDaprConfigPath;

    /// <summary>Gets the fixture-only key ring for preparing historical workflow inputs.</summary>
    internal IDataProtectionProvider WorkflowKeys { get; private set; } = null!;
    private int _topologyLogStartIndex;
    private TestLogProvider _logProvider = new(0);
    private const string DaprHttpListenMessage = @"HTTP server listening on TCP address: :(?<port>[0-9]+)";
    // daprd emits logfmt. Aspire may prepend its resource log line number and RFC3339 UTC timestamp.
    // Match the exact message in the bare line or in its own msg field, never diagnostic prose.
    private static readonly Regex DaprHttpPortRegex = new(
        $$"""\A(?:{{DaprHttpListenMessage}}|(?:[ \t]*(?:[0-9]+:[ \t]+)?[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9:.]+Z[ \t]+)?time="[^"\r\n]+" level=info msg="{{DaprHttpListenMessage}}"(?: [a-z_]+=(?:"(?:[^"\\\r\n]|\\[^\r\n])*"|[^\s"]+))*)[ \t]*\z""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex SensitiveTokenRegex = new(
        @"(?<![A-Za-z0-9._~+/-])(?<token>[A-Za-z0-9._~+/-]{16,}={0,2})(?![A-Za-z0-9._~+/=-])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex DiagnosticBearerRegex = new(
        """(?<prefix>\bBearer\s+)(?<value>[A-Za-z0-9._~+/=-]+)""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex DiagnosticCredentialRegex = new(
        """(?<prefix>\b(?:authorization|api[_-]?key|client[_-]?secret|(?:dapr|app)[_-]api[_-]token|(?:access|refresh|id|client)[_-]?token|secret|token)\b["']?\s*[:=]\s*["']?)(?<value>[^\s,"';}\]]+)""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex DiagnosticJwtRegex = new(
        """\beyJ[A-Za-z0-9_-]*\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\b""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex DiagnosticOpenBaoTokenRegex = new(
        """\b(?:hvs|hvb)\.[A-Za-z0-9_-]{8,}\b""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Gets the HTTP client for the Memories Server resource.</summary>
    public HttpClient MemoriesClient { get; private set; } = null!;

    /// <summary>Test-only per-tenant inbound request checkpoint for the mixed-load profile.</summary>
    internal const int AdmissionBenchmarkInboundPermits = 100_000;

    /// <summary>Initializes a new instance of the <see cref="AspireIngestionPipelineFixture"/> class.</summary>
    public AspireIngestionPipelineFixture()
        : this(EmbeddingProviderTestMode.GoogleFake, embeddingProviderSecret: null, captureMcpTrace: !AdmissionProfileRequested)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="AspireIngestionPipelineFixture"/> class.</summary>
    /// <param name="providerMode">The embedding provider mode to use for this topology.</param>
    /// <param name="embeddingProviderSecret">Optional DAPR secret-store entry for provider-specific tests.</param>
    /// <param name="allowPrivateHosts">Whether URL ingestion may reach test-owned private hosts.</param>
    /// <param name="beforeClientSetup">Optional test callback after the initial Memories health gate on each topology start.</param>
    /// <param name="captureMcpTrace">Whether to collect span links from the MCP and Memories sidecars.</param>
    /// <param name="googleHttpEndpoint">Required loopback endpoint for the scripted Google HTTP fixture.</param>
    /// <param name="pubSubRestoreTenant">Choose the restore tenant for the single pub/sub route, when enrolled.</param>
    /// <param name="enrollPubSub">Whether to enroll one scoped publisher in the trusted fixture.</param>
    /// <param name="trustedAdmission">Whether to enroll the isolated mTLS and committed tenant read fixture.</param>
    internal AspireIngestionPipelineFixture(
        EmbeddingProviderTestMode providerMode,
        EmbeddingProviderSecret? embeddingProviderSecret,
        bool allowPrivateHosts = true,
        Func<DistributedApplication, CancellationToken, Task>? beforeClientSetup = null,
        bool captureMcpTrace = false,
        Uri? googleHttpEndpoint = null,
        bool trustedAdmission = false,
        bool enrollPubSub = false,
        bool pubSubRestoreTenant = false)
    {
        if (providerMode == EmbeddingProviderTestMode.GoogleHttpFake && googleHttpEndpoint?.IsLoopback != true)
        {
            throw new ArgumentException("Google HTTP test mode requires a local scripted endpoint.", nameof(googleHttpEndpoint));
        }

        _googleHttpEndpoint = googleHttpEndpoint;
        _enableTrustedAdmission = trustedAdmission || enrollPubSub;
        _enrollPubSub = enrollPubSub;
        _pubSubRestoreTenant = pubSubRestoreTenant;
        _providerMode = providerMode;
        _embeddingProviderSecret = embeddingProviderSecret;
        _allowPrivateHosts = allowPrivateHosts;
        _beforeClientSetup = beforeClientSetup;
        _captureMcpTrace = captureMcpTrace;
        _daprTokenMode = _enableTrustedAdmission ? DaprApiTokenConfiguration.EnabledMode
            : Environment.GetEnvironmentVariable(DaprApiTokenConfiguration.ModeVariable);
        if (string.Equals(_daprTokenMode, DaprApiTokenConfiguration.EnabledMode, StringComparison.OrdinalIgnoreCase))
        {
            DaprApiToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            AppApiToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        }

        var runtimeSeeds = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [OpenBaoRuntimeCanarySecretName] = _openBaoRuntimeCanary,
        };
        if (embeddingProviderSecret is not null)
        {
            if (!runtimeSeeds.TryAdd(embeddingProviderSecret.Name, embeddingProviderSecret.Value))
            {
                throw new ArgumentException("The provider secret name is reserved by the OpenBao fixture.", nameof(embeddingProviderSecret));
            }
        }

        _openBaoRuntimeSeedJson = JsonSerializer.Serialize(runtimeSeeds);
    }

    /// <summary>Gets the embedding provider mode used by the fixture.</summary>
    public EmbeddingProviderTestMode ProviderMode => _providerMode;

    /// <summary>Gets the initial measured duration from all containers running to authenticated query readiness.</summary>
    public TimeSpan OpenBaoColdStartDuration { get; private set; }

    /// <summary>Gets the allocated loopback OpenBao endpoint for status-only verification.</summary>
    public Uri OpenBaoEndpoint { get; private set; } = new("http://127.0.0.1:1");

    /// <summary>Gets the secret-free label of the last disclosure surface detected by the fixture.</summary>
    internal string? OpenBaoSensitiveDisclosureSurface { get; private set; }

    /// <summary>Gets the HTTP client for the MCP server resource (Story 10.1).</summary>
    public HttpClient McpClient { get; private set; } = null!;

    /// <summary>Gets the per-fixture credential for accessing its Dapr sidecars when enabled.</summary>
    internal string? DaprApiToken { get; }

    /// <summary>Gets the per-fixture credential for accessing its Dapr-enabled applications when enabled.</summary>
    internal string? AppApiToken { get; }

    /// <summary>Gets the endpoint URI for the MCP server resource (Story 10.1).</summary>
    public Uri McpEndpoint { get; private set; } = null!;

    /// <summary>Gets the receiver for a selected trace from this fixture's Dapr sidecars.</summary>
    internal DaprTraceCapture DaprTraces => _daprTraceCapture
        ?? throw new InvalidOperationException("The Dapr trace receiver has not started.");

    /// <summary>Symmetric signing key matching <c>src/Hexalith.Memories.Mcp/appsettings.Development.json</c>.</summary>
    public const string McpDevSigningKey = "hexalith-memories-test-signing-key-32b";

    /// <summary>Issuer matching <c>src/Hexalith.Memories.Mcp/appsettings.Development.json</c>.</summary>
    public const string McpDevIssuer = "hexalith-memories-test";

    /// <summary>Audience matching <c>src/Hexalith.Memories.Mcp/appsettings.Development.json</c>.</summary>
    public const string McpDevAudience = "hexalith-memories-server";

    /// <summary>Symmetric signing key matching the Memories Server's test <c>Authentication:JwtBearer:SigningKey</c>
    /// in <c>src/Hexalith.Memories.Server/appsettings.Development.json</c>.</summary>
    public const string ServerDevSigningKey = "hexalith-memories-test-signing-key-32b";

    /// <summary>Issuer matching the Memories Server's test <c>Authentication:JwtBearer:Issuer</c>.</summary>
    public const string ServerDevIssuer = "hexalith-memories-test";

    /// <summary>Audience matching the Memories Server's test <c>Authentication:JwtBearer:Audience</c>.</summary>
    public const string ServerDevAudience = "hexalith-memories-server";

    /// <summary>
    /// Mints a Story 10.2 development bearer token signed with the symmetric key shared with the MCP
    /// resource's <c>appsettings.Development.json</c>. The resulting token carries a
    /// <c>tenant_id</c> claim that the server-side claims transformation maps to
    /// <c>memories:tenant</c> for tenant-claim authorization.
    /// </summary>
    /// <param name="tenantId">The tenant identifier to embed as the <c>tenant_id</c> claim.</param>
    /// <param name="lifetime">Optional token lifetime; defaults to 5 minutes.</param>
    /// <param name="expiresAt">Optional explicit expiry overriding <paramref name="lifetime"/> (for clock-skew or expired-token tests).</param>
    /// <returns>The compact-serialized JWT string ready to be set as <c>Authorization: Bearer &lt;value&gt;</c>.</returns>
    public static string MintDevBearer(
        string tenantId,
        TimeSpan? lifetime = null,
        DateTime? expiresAt = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);

        DateTime now = DateTime.UtcNow;
        DateTime expires = expiresAt ?? now.Add(lifetime ?? TimeSpan.FromMinutes(5));
        DateTime notBefore = expires <= now ? expires.AddMinutes(-5) : now;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(McpDevSigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = McpDevIssuer,
            Audience = McpDevAudience,
            IssuedAt = notBefore,
            NotBefore = notBefore,
            Expires = expires,
            Claims = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["sub"] = $"integration-test-{tenantId}",
                ["tenant_id"] = tenantId,
            },
            SigningCredentials = credentials,
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    /// <summary>
    /// Mints a Memories <b>Server</b>-realm bearer token (issuer/audience/key matching the server's test
    /// <c>Authentication:JwtBearer</c> configuration) so the fixture's <see cref="MemoriesClient"/> can satisfy the
    /// server's fallback authentication policy (Story 20.1) and per-tenant authorization filter (Story 20.2). The
    /// Development MCP and Server resources intentionally share this realm so MCP can forward the validated bearer.
    /// </summary>
    /// <param name="tenantId">Tenant to embed as the <c>tenant_id</c> claim. When null/blank an auth-only token is
    /// produced for endpoints that require an authenticated principal but no specific tenant claim.</param>
    /// <param name="lifetime">Optional token lifetime; defaults to 10 minutes.</param>
    /// <returns>The compact-serialized JWT string.</returns>
    public static string MintServerBearer(string? tenantId = null, TimeSpan? lifetime = null)
        => MintServerBearer(
            string.IsNullOrWhiteSpace(tenantId) ? "integration-test-server" : $"integration-test-{tenantId}",
            tenantId,
            lifetime);

    /// <summary>Mints the tenant-claim-free fixture bearer authorized for provisioning.</summary>
    internal static string MintProvisioningOperatorBearer()
        => MintServerBearer(ProvisioningOperatorSubject, tenantId: null, lifetime: null);

    /// <summary>Mints the fixture's amendment-only operator, optionally with a forbidden tenant claim.</summary>
    internal static string MintGrantOperatorBearer(string? tenantId = null)
        => MintServerBearer(GrantOperatorSubject, tenantId, lifetime: null);

    private static string MintServerBearer(
        string subject,
        string? tenantId,
        TimeSpan? lifetime,
        bool eventStoreGlobalAdministrator = false,
        string? signingKey = null)
    {
        DateTime now = DateTime.UtcNow;
        DateTime expires = now.Add(lifetime ?? TimeSpan.FromMinutes(10));
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey ?? ServerDevSigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["sub"] = subject,
        };
        if (!string.IsNullOrWhiteSpace(tenantId))
        {
            claims["tenant_id"] = tenantId;
        }

        if (eventStoreGlobalAdministrator)
        {
            claims["global_admin"] = true;
        }

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = ServerDevIssuer,
            Audience = ServerDevAudience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            Claims = claims,
            SigningCredentials = credentials,
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    /// <summary>
    /// Attaches a per-request Memories Server bearer token to outbound <see cref="MemoriesClient"/> requests. The
    /// lifecycle start routes use their fixture operators. Other calls derive the tenant claim from the route,
    /// query string, or JSON body.
    /// Requests that already carry an <c>Authorization</c> header are left untouched, letting individual tests inject
    /// their own token (e.g. expired- or wrong-tenant-token scenarios).
    /// </summary>
    private sealed class ServerBearerAuthHandler(HttpMessageHandler innerHandler) : DelegatingHandler(innerHandler)
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Headers.Authorization is null)
            {
                string path = request.RequestUri?.AbsolutePath.TrimEnd('/') ?? string.Empty;
                string[] segments = path.Split('/');
                string bearer = segments switch
                {
                    ["", "api", "v1", "tenants"] when request.Method == HttpMethod.Post
                        => MintProvisioningOperatorBearer(),
                    ["", "api", "v1", "tenants", _] when request.Method == HttpMethod.Delete
                        => MintServerBearer(LifecycleOperatorSubject, tenantId: null, lifetime: null),
                    ["", "api", "v1", "tenants", _, "verify"] when request.Method == HttpMethod.Post
                        => MintServerBearer(LifecycleOperatorSubject, tenantId: null, lifetime: null),
                    _ => MintServerBearer(await ResolveRequestTenantAsync(request, cancellationToken).ConfigureAwait(false)),
                };
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearer);
            }

            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

        private static async Task<string?> ResolveRequestTenantAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            // 1. Route: /api/v1/tenants/{tenantId}/...
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            const string tenantsPrefix = "/api/v1/tenants/";
            if (path.StartsWith(tenantsPrefix, StringComparison.OrdinalIgnoreCase))
            {
                string remainder = path[tenantsPrefix.Length..];
                int slash = remainder.IndexOf('/', StringComparison.Ordinal);
                string segment = slash >= 0 ? remainder[..slash] : remainder;
                if (!string.IsNullOrWhiteSpace(segment))
                {
                    return Uri.UnescapeDataString(segment);
                }
            }

            // 2. Query: ?tenantId=...
            string query = request.RequestUri?.Query ?? string.Empty;
            foreach (string pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = pair.IndexOf('=', StringComparison.Ordinal);
                if (eq > 0 && string.Equals(pair[..eq], "tenantId", StringComparison.OrdinalIgnoreCase))
                {
                    return Uri.UnescapeDataString(pair[(eq + 1)..]);
                }
            }

            // 3. JSON body: { "tenantId": "..." } (e.g. POST /api/v1/ingest).
            if (request.Content is not null
                && string.Equals(
                    request.Content.Headers.ContentType?.MediaType,
                    "application/json",
                    StringComparison.OrdinalIgnoreCase))
            {
                byte[] payload = await request.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);

                // Re-buffer the content so the pipeline can still send it after we consumed the stream.
                var buffered = new ByteArrayContent(payload);
                foreach (KeyValuePair<string, IEnumerable<string>> header in request.Content.Headers)
                {
                    buffered.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }

                request.Content = buffered;
                return TryReadTenantFromJson(payload);
            }

            return null;
        }

        private static string? TryReadTenantFromJson(byte[] payload)
        {
            if (payload.Length == 0)
            {
                return null;
            }

            try
            {
                using JsonDocument document = JsonDocument.Parse(payload);
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                {
                    return null;
                }

                foreach (JsonProperty property in document.RootElement.EnumerateObject())
                {
                    if (string.Equals(property.Name, "tenantId", StringComparison.OrdinalIgnoreCase)
                        && property.Value.ValueKind == JsonValueKind.String)
                    {
                        return property.Value.GetString();
                    }
                }
            }
            catch (JsonException)
            {
                // Non-JSON or malformed body — fall back to an auth-only token.
            }

            return null;
        }
    }

    /// <summary>Gets the DAPR HTTP sidecar endpoint used by the Memories Server resource.</summary>
    public Uri DaprSidecarHttpEndpoint { get; private set; } = new("http://127.0.0.1:3500");

    /// <summary>Gets how many times primary Dapr clients were rebound to the current sidecar endpoint.</summary>
    internal int PrimaryDaprClientGeneration { get; private set; }

    /// <summary>Gets the absolute log index of the last primary listener installed by an in-place restart.</summary>
    internal int? PrimaryDaprBoundRestartListenerLogIndex { get; private set; }

    /// <summary>Gets the tenant id bound to the default integration-test EventStore source prefix.</summary>
    public string EventStoreMappedTenantId => _eventStoreMappedTenantId;

    /// <summary>Gets the CloudEvents <c>source</c> prefix mapped to <see cref="EventStoreMappedTenantId"/>.</summary>
    public string EventStoreMappedSourcePrefix => "enterprise.claims";

    /// <summary>Gets the disposable, independently routed tenant that can be wiped during event restore.</summary>
    internal string EventStoreRestoreTenantId { get; private set; } = string.Empty;

    /// <summary>Gets the CloudEvents source prefix routed only to the disposable restore tenant.</summary>
    internal string EventStoreRestoreSourcePrefix => "enterprise.restore";

    /// <summary>Gets the cursor immediately after the latest captured log entry.</summary>
    public int LogEntryCount => _logProvider.Count;

    /// <summary>Gets the Redis Stack connection for backend verification.</summary>
    public IConnectionMultiplexer RedisConnection { get; private set; } = null!;

    /// <summary>Gets the FalkorDB connection for backend verification.</summary>
    public IConnectionMultiplexer FalkorDbConnection { get; private set; } = null!;

    /// <summary>Creates a counter-actor proxy against the test DAPR sidecar endpoint.</summary>
    /// <param name="tenantId">Tenant identifier.</param>
    /// <param name="caseId">Case identifier.</param>
    /// <returns>The actor proxy.</returns>
    public ICaseIngestionCounterActor CreateCaseIngestionCounterActorProxy(string tenantId, string caseId)
        => CreateActorProxy<ICaseIngestionCounterActor>($"{tenantId}:{caseId}", "CaseIngestionCounterActor");

    /// <summary>Gets the raw Dapr workflow-management projection for failure diagnostics.</summary>
    /// <param name="instanceId">Workflow instance identifier.</param>
    /// <param name="cancellationToken">Cooperative cancellation.</param>
    /// <returns>The HTTP status and raw JSON body returned by the local Dapr sidecar.</returns>
    public async Task<string> GetDaprWorkflowStateDiagnosticAsync(
        string instanceId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        HttpClient client = _daprStateClient
            ?? throw new InvalidOperationException("DAPR state client is unavailable before the topology has started.");
        using HttpResponseMessage response = await client
            .GetAsync($"/v1.0/workflows/dapr/{Uri.EscapeDataString(instanceId)}", cancellationToken)
            .ConfigureAwait(false);
        string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return $"{(int)response.StatusCode} {response.StatusCode}: {body}";
    }

    /// <summary>Creates a rate-limiter actor proxy against the test DAPR sidecar endpoint.</summary>
    /// <param name="tenantId">Tenant identifier.</param>
    /// <returns>The actor proxy.</returns>
    public IEmbeddingRateLimiterActor CreateEmbeddingRateLimiterActorProxy(string tenantId)
        => CreateActorProxy<IEmbeddingRateLimiterActor>(tenantId, "EmbeddingRateLimiterActor");

    /// <summary>Observes the test tenant's persistently owned workload references.</summary>
    internal ITenantWorkQuotaActor CreateWorkQuotaActorProxy(string tenantId)
        => CreateActorProxy<ITenantWorkQuotaActor>(WorkAdmission.Partition(tenantId), nameof(TenantWorkQuotaActor));

    /// <summary>Gets the reference evidence seam on the fixture-owned deployment quota actor.</summary>
    internal IDeploymentWorkQuotaActor CreateDeploymentWorkQuotaActorProxy()
        => CreateActorProxy<IDeploymentWorkQuotaActor>(DeploymentWorkQuotaActor.Owner, nameof(DeploymentWorkQuotaActor));

    /// <summary>Creates a tenant-configuration actor proxy against the test DAPR sidecar endpoint.</summary>
    /// <param name="tenantId">Tenant identifier.</param>
    /// <returns>The actor proxy.</returns>
    public ITenantConfigurationActor CreateTenantConfigurationActorProxy(string tenantId)
        => CreateActorProxy<ITenantConfigurationActor>(tenantId, nameof(TenantConfigurationActor));

    /// <summary>Creates a migration configuration actor proxy against the test DAPR sidecar endpoint.</summary>
    internal IEmbeddingMigrationConfigurationActor CreateEmbeddingMigrationConfigurationActorProxy(string tenantId)
        => CreateActorProxy<IEmbeddingMigrationConfigurationActor>(tenantId, nameof(TenantConfigurationActor));

    /// <summary>Creates a corpus-statistics actor proxy against the test DAPR sidecar endpoint.</summary>
    /// <param name="tenantId">Tenant identifier.</param>
    /// <returns>The actor proxy.</returns>
    public ICorpusStatisticsActor CreateCorpusStatisticsActorProxy(string tenantId)
        => CreateActorProxy<ICorpusStatisticsActor>(tenantId, "CorpusStatisticsActor");

    /// <summary>Restarts only the workflow worker application while retaining its Sidecar and state store.</summary>
    internal async Task RestartMemoriesWorkerAsync(CancellationToken token)
    {
        DistributedApplication app = _app ?? throw new InvalidOperationException("The fixture is not running.");
        await ExecuteResourceCommandAsync(app, "memories", KnownResourceCommands.RestartCommand, token).ConfigureAwait(false);
        await WaitForAggregateHealthAsync(token).ConfigureAwait(false);
    }

    /// <summary>Reads the content-free durable workflow timer waiting and resumed timestamps from the Memories worker logs.</summary>
    internal async Task<(DateTimeOffset DurableTimerUtc, DateTimeOffset DurableTimerResumedUtc)> ReadProviderCooldownTimerAsync(
        long expectedNotBeforeUtcTicks,
        CancellationToken token)
    {
        _ = _app ?? throw new InvalidOperationException("The fixture is not running.");
        string waitingPrefix = $"EmbeddingCooldownWaiting notBeforeUtcTicks={expectedNotBeforeUtcTicks} ";
        string resumedPrefix = $"EmbeddingCooldownResumed notBeforeUtcTicks={expectedNotBeforeUtcTicks} observedUtcTicks=";

        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(TimeSpan.FromSeconds(10));
        while (true)
        {
            bool sawWaiting = false;
            long? resumedTicks = null;
            foreach (CapturedLogEntry entry in _logProvider.GetEntriesSince(0))
            {
                string content = entry.Message;
                if (content.Contains(waitingPrefix, StringComparison.Ordinal))
                {
                    sawWaiting = true;
                }

                int idx = content.IndexOf(resumedPrefix, StringComparison.Ordinal);
                if (idx >= 0)
                {
                    int start = idx + resumedPrefix.Length;
                    int end = start;
                    while (end < content.Length && char.IsAsciiDigit(content[end]))
                    {
                        end++;
                    }

                    if (end > start
                        && long.TryParse(content.AsSpan(start, end - start), System.Globalization.CultureInfo.InvariantCulture, out long parsed))
                    {
                        resumedTicks = parsed;
                    }
                }
            }

            if (sawWaiting && resumedTicks is { } observed)
            {
                return (new DateTimeOffset(expectedNotBeforeUtcTicks, TimeSpan.Zero), new DateTimeOffset(observed, TimeSpan.Zero));
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), budget.Token).ConfigureAwait(false);
        }
    }

    /// <summary>Restarts the full topology and reconnects all clients.</summary>
    /// <returns>The elapsed warm-restart duration.</returns>
    public async Task<TimeSpan> RestartTopologyAsync()
    {
        using var cts = new CancellationTokenSource(TopologyStartupTimeout);
        Stopwatch stopwatch = Stopwatch.StartNew();
        try { await DisposeTopologyAsync(cts.Token).ConfigureAwait(false); }
        finally { TryWriteStartupDiagnostic($"Owned restart disposal: {stopwatch.Elapsed.TotalSeconds:F2}s"); }
        TimeSpan disposedAt = stopwatch.Elapsed;
        try
        {
            await StartTopologyAsync(cts.Token).ConfigureAwait(false);
        }
        catch (Exception startupException)
        {
            await ReportBackendPortsAsync(
                _app,
                startupException,
                RestartBackendPortsDataKey,
                ("memories-vectors", "redis"),
                ("memories-graphs", "falkordb")).ConfigureAwait(false);
            throw;
        }
        finally
        {
            TryWriteStartupDiagnostic($"Owned restart startup/readiness: {(stopwatch.Elapsed - disposedAt).TotalSeconds:F2}s");
        }

        stopwatch.Stop();
        return stopwatch.Elapsed;
    }

    private static async Task ReportBackendPortsAsync(
        DistributedApplication? app,
        Exception startupException,
        string diagnosticKey,
        params (string ResourceName, string EndpointName)[] endpoints)
    {
        string diagnostic = "AppHost construction did not complete.";
        if (app is not null)
        {
            try
            {
                DistributedApplicationModel model = app.Services.GetRequiredService<DistributedApplicationModel>();
                Task<string>[] ports = [.. endpoints.Select(endpoint => DescribeAsync(endpoint.ResourceName, endpoint.EndpointName))];
                diagnostic = string.Join(Environment.NewLine, await Task.WhenAll(ports).ConfigureAwait(false));

                async Task<string> DescribeAsync(string resourceName, string endpointName)
                {
                    try
                    {
                        IResource? resource = model.Resources.SingleOrDefault(resource => resource.Name == resourceName);
                        if (resource is null)
                        {
                            return $"{resourceName}/{endpointName}: resource unavailable";
                        }

                        string? state = app.ResourceNotifications.TryGetCurrentState(resourceName, out ResourceEvent? current)
                            ? current.Snapshot.State?.Text
                            : null;
                        return await DescribeBackendPortAsync(resource, endpointName, state).ConfigureAwait(false);
                    }
                    catch (Exception exception)
                    {
                        return $"{resourceName}/{endpointName}: diagnostic unavailable ({exception.GetType().Name})";
                    }
                }
            }
            catch (Exception exception)
            {
                diagnostic = $"Backend port diagnostics unavailable ({exception.GetType().Name}).";
            }
        }

        try
        {
            startupException.Data[diagnosticKey] = diagnostic;
        }
        catch (Exception)
        {
            // Exception.Data implementations may reject writes. Preserve startup identity.
        }

        TryWriteStartupDiagnostic($"{diagnosticKey}:{Environment.NewLine}{diagnostic}");
    }

    private static void TryWriteStartupDiagnostic(string diagnostic)
    {
        try
        {
            TestContext.Current.TestOutputHelper?.WriteLine(diagnostic);
        }
        catch (Exception)
        {
            // Failure diagnostics must not interrupt cleanup or replace the startup exception.
        }
    }

    /// <summary>Reports the declared container target, DCP allocation and loopback listener state for an owned endpoint.</summary>
    /// <param name="resource">The fixture-owned backend resource.</param>
    /// <param name="endpointName">The exact backend endpoint.</param>
    /// <param name="state">The latest observed Aspire resource state.</param>
    /// <returns>A diagnostic that contains only state and allocation metadata.</returns>
    internal static async Task<string> DescribeBackendPortAsync(IResource resource, string endpointName, string? state)
    {
        string prefix = $"{resource.Name}/{endpointName}: state={state ?? "unobserved"}";
        EndpointAnnotation? endpoint = resource.Annotations.OfType<EndpointAnnotation>()
            .SingleOrDefault(endpoint => endpoint.Name == endpointName);
        if (endpoint is null)
        {
            return $"{prefix}, endpoint=undeclared";
        }

        prefix += $", proxied={endpoint.IsProxied}, containerTargetPort={endpoint.TargetPort?.ToString() ?? "unknown"}";
        if (endpoint.AllocatedEndpoint is null)
        {
            return $"{prefix}, hostPort=unallocated, listener=unprobed";
        }

        (string host, int port) = AllocatedEndpointResolver.Resolve(resource, endpointName);
        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            host = IPAddress.Loopback.ToString();
        }

        if (!IPAddress.TryParse(host, out IPAddress? address) || !IPAddress.IsLoopback(address))
        {
            return $"{prefix}, hostPort={port}, listener=unprobed-non-loopback";
        }

        string listener;
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        using var client = new TcpClient(address.AddressFamily);
        try
        {
            await client.ConnectAsync(address, port, budget.Token).ConfigureAwait(false);
            listener = "reachable";
        }
        catch (SocketException exception)
        {
            listener = exception.SocketErrorCode.ToString();
        }
        catch (OperationCanceledException) when (budget.IsCancellationRequested)
        {
            listener = "timed-out";
        }

        return $"{prefix}, hostPort={address}:{port}, listener={listener}";
    }

    /// <summary>Reads the seeded runtime canary through the Server's Dapr secret component.</summary>
    /// <returns><c>true</c> when the returned value has the expected fingerprint.</returns>
    internal Task<bool> CanReadOpenBaoRuntimeCanaryAsync()
        => DaprSecretMatchesAsync(
            "secretstore",
            OpenBaoRuntimeCanarySecretName,
            OpenBaoRuntimeCanarySecretName,
            FingerprintBytes(_openBaoRuntimeCanary));

    /// <summary>Reads the access marker through the Server's separately scoped Dapr component.</summary>
    /// <returns><c>true</c> when the returned value has the expected fingerprint.</returns>
    internal Task<bool> CanReadOpenBaoAccessMarkerAsync()
        => DaprSecretMatchesAsync(
            "access-telemetry-secrets",
            "access-telemetry-marker-key",
            "access-telemetry-marker-key",
            _accessTelemetryMarkerFingerprint
                ?? throw new InvalidOperationException("Access-telemetry seed evidence is unavailable."));

    /// <summary>Issues a status-only Dapr secret request for negative-evidence tests.</summary>
    /// <param name="storeName">The component name.</param>
    /// <param name="secretName">The requested name, including deliberate traversal attempts.</param>
    /// <returns>The HTTP status without reading or exposing an error body.</returns>
    internal async Task<HttpStatusCode> GetDaprSecretStatusAsync(string storeName, string secretName)
        => await GetDaprSecretStatusAsync("memories-dapr-cli", storeName, secretName).ConfigureAwait(false);

    /// <summary>Issues a status-only secret request through one named Dapr sidecar.</summary>
    /// <param name="sidecarResourceName">The Aspire Dapr CLI resource name.</param>
    /// <param name="storeName">The component name.</param>
    /// <param name="secretName">The requested secret name.</param>
    /// <returns>The exact HTTP status without reading or exposing an error body.</returns>
    internal async Task<HttpStatusCode> GetDaprSecretStatusAsync(
        string sidecarResourceName,
        string storeName,
        string secretName)
    {
        using HttpClient client = CreateDaprSidecarClient(sidecarResourceName);
        using HttpResponseMessage response = await client.GetAsync(
            $"/v1.0/secrets/{Uri.EscapeDataString(storeName)}/{Uri.EscapeDataString(secretName)}",
            TestContext.Current.CancellationToken).ConfigureAwait(false);
        return response.StatusCode;
    }

    /// <summary>Issues a status-only Dapr bulk-secret request.</summary>
    /// <param name="storeName">The component name.</param>
    /// <returns>The HTTP status without reading or exposing an error body.</returns>
    internal async Task<HttpStatusCode> GetDaprBulkSecretStatusAsync(string storeName)
    {
        HttpClient client = _daprStateClient
            ?? throw new InvalidOperationException("The Dapr client is unavailable before topology startup.");
        using HttpResponseMessage response = await client.GetAsync(
            $"/v1.0/secrets/{Uri.EscapeDataString(storeName)}/bulk",
            TestContext.Current.CancellationToken).ConfigureAwait(false);
        return response.StatusCode;
    }

    /// <summary>Reads a secret through a named Dapr sidecar and compares only its fingerprint.</summary>
    /// <param name="sidecarResourceName">The Aspire Dapr CLI resource name.</param>
    /// <param name="storeName">The component name.</param>
    /// <param name="secretName">The secret name.</param>
    /// <param name="fieldName">The field expected in the Dapr response.</param>
    /// <param name="expectedFingerprint">The expected SHA-256 fingerprint.</param>
    /// <returns><see langword="true"/> when the exact field value matches.</returns>
    internal Task<bool> DaprSecretMatchesAsync(
        string sidecarResourceName,
        string storeName,
        string secretName,
        string fieldName,
        byte[] expectedFingerprint)
        => DaprSecretMatchesAsync(
            CreateDaprSidecarClient(sidecarResourceName),
            disposeClient: true,
            storeName,
            secretName,
            fieldName,
            expectedFingerprint);

    /// <summary>Waits for aggregate health, including the access-telemetry lifecycle bootstrap.</summary>
    /// <param name="cancellationToken">Cooperative cancellation.</param>
    internal Task WaitForAggregateHealthAsync(CancellationToken cancellationToken)
        => WaitForEndpointAsync(MemoriesClient, "/health", [HttpStatusCode.OK],
            EndpointReadyTimeout, EndpointPollInterval, _topologyLogStartIndex, cancellationToken);

    /// <summary>
    /// Waits for the auxiliary access-telemetry sidecars and their permitted OpenBao reads used by
    /// the full sidecar access matrix. Shared fixture startup already waits for those sidecars'
    /// HTTP endpoints. This method additionally waits for their permitted secret reads.
    /// </summary>
    /// <param name="cancellationToken">Cooperative cancellation.</param>
    /// <returns>A task that completes when both exact auxiliary probes succeed.</returns>
    internal Task WaitForOpenBaoSidecarMatrixReadinessAsync(CancellationToken cancellationToken)
        => WaitForOpenBaoSidecarMatrixReadinessAsync(_topologyLogStartIndex, cancellationToken);

    private async Task WaitForOpenBaoSidecarMatrixReadinessAsync(int logStartIndex, CancellationToken cancellationToken)
    {
        CancellationToken appStopping = _app?.Services.GetService<IHostApplicationLifetime>()?.ApplicationStopping
            ?? CancellationToken.None;
        using var waitCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, appStopping);
        try
        {
            await WaitForOpenBaoSidecarMatrixReadinessCoreAsync(
                _logProvider,
                logStartIndex,
                CreateDaprSidecarClient,
                AccessTelemetryClockFingerprint,
                AccessTelemetryMarkerFingerprint,
                EndpointReadyTimeout,
                EndpointPollInterval,
                waitCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (
            appStopping.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new InvalidOperationException(
                "The AppHost stopped while auxiliary Dapr sidecar OpenBao secret reads were converging." +
                $"{Environment.NewLine}{FormatRecentLogs(_logProvider.GetEntriesSince(logStartIndex), maxLines: 40)}",
                exception);
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException(
                $"{exception.Message}{Environment.NewLine}{FormatRecentLogs(_logProvider.GetEntriesSince(logStartIndex), maxLines: 40)}",
                exception);
        }
    }

    /// <summary>Executes the exact auxiliary-sidecar readiness sequence owned by the OpenBao matrix.</summary>
    /// <param name="logProvider">Captures the fixture-owned sidecar endpoints.</param>
    /// <param name="logStartIndex">The first log entry in the current generation window.</param>
    /// <param name="createClient">Creates a client for a resolved Dapr HTTP listener.</param>
    /// <param name="clockFingerprint">Expected fingerprint of the clock signing key.</param>
    /// <param name="markerFingerprint">Expected fingerprint of the lifecycle marker key.</param>
    /// <param name="timeout">The readiness budget per sidecar.</param>
    /// <param name="pollInterval">The delay between transient attempts.</param>
    /// <param name="cancellationToken">Cooperative cancellation.</param>
    /// <returns>A task that completes after both sidecars and their permitted keys are ready.</returns>
    internal static async Task WaitForOpenBaoSidecarMatrixReadinessCoreAsync(
        TestLogProvider logProvider,
        int logStartIndex,
        Func<Uri, HttpClient> createClient,
        byte[] clockFingerprint,
        byte[] markerFingerprint,
        TimeSpan timeout,
        TimeSpan pollInterval,
        CancellationToken cancellationToken)
    {
        await WaitForSecretAsync(
            "memories-access-telemetry-clock-dapr-cli",
            "access-telemetry-clock-key",
            "signing-key-pkcs8",
            clockFingerprint).ConfigureAwait(false);
        await WaitForSecretAsync(
            "memories-access-telemetry-dapr-cli",
            "access-telemetry-marker-key",
            "access-telemetry-marker-key",
            markerFingerprint).ConfigureAwait(false);

        Task WaitForSecretAsync(string sidecarName, string secretName, string fieldName, byte[] fingerprint)
        {
            string path = $"/v1.0/secrets/access-telemetry-secrets/{secretName}";
            return WaitForEndpointProbeAsync(
                async probeToken =>
                {
                    Uri endpoint = await WaitForDaprSidecarHttpEndpointAsync(
                        sidecarName,
                        () => logProvider.GetEntriesSince(logStartIndex),
                        timeout,
                        pollInterval,
                        probeToken).ConfigureAwait(false);
                    using HttpClient client = createClient(endpoint);
                    using HttpResponseMessage response = await client.GetAsync(
                        path, HttpCompletionOption.ResponseHeadersRead, probeToken).ConfigureAwait(false);
                    bool matches = response.StatusCode == HttpStatusCode.OK &&
                        await MatchesDaprSecretFingerprintAsync(response.Content, fieldName, fingerprint, probeToken)
                            .ConfigureAwait(false);
                    if (endpoint != ResolveDaprSidecarHttpEndpoint(sidecarName, logProvider.GetEntriesSince(logStartIndex)))
                    {
                        throw new HttpRequestException("The Dapr HTTP listener changed during the scoped secret probe.");
                    }

                    if (response.StatusCode == HttpStatusCode.OK && !matches)
                    {
                        throw new HttpRequestException("The Dapr response did not contain the expected scoped secret field and fingerprint.");
                    }

                    return response.StatusCode;
                },
                $"{sidecarName}{path}",
                [HttpStatusCode.OK],
                DaprSecretFailClosedStatusCodes,
                timeout,
                DaprSecretProbeTimeout,
                pollInterval,
                cancellationToken);
        }
    }

    /// <summary>Gets the fingerprint of the configured access-telemetry clock secret.</summary>
    internal byte[] AccessTelemetryClockFingerprint => _accessTelemetryClockFingerprint
        ?? throw new InvalidOperationException("Access-telemetry clock seed evidence is unavailable.");

    /// <summary>Gets the fingerprint of the runtime canary without exposing its value.</summary>
    internal byte[] RuntimeCanaryFingerprint => FingerprintBytes(_openBaoRuntimeCanary);

    /// <summary>Gets the fingerprint of the access-telemetry marker without exposing its value.</summary>
    internal byte[] AccessTelemetryMarkerFingerprint => _accessTelemetryMarkerFingerprint
        ?? throw new InvalidOperationException("Access-telemetry marker seed evidence is unavailable.");

    /// <summary>Starts read-only diagnostics for the current topology's Docker lifecycle.</summary>
    /// <returns>The trace scoped to this topology.</returns>
    internal Task<AspireContainerRemovalTrace> ObserveContainerRemovalsAsync()
    {
        IHostApplicationLifetime lifetime = (_app ?? throw new InvalidOperationException("The topology is not running."))
            .Services.GetRequiredService<IHostApplicationLifetime>();
        return AspireContainerRemovalTrace.StartAsync(_falkorVolumeName, lifetime.ApplicationStopping);
    }

    /// <summary>Restarts only OpenBao inside the current AppHost and waits for a new usable generation.</summary>
    /// <returns><see langword="true"/> when identities, secret reads, and MCP-to-Server Dapr invocation recovered.</returns>
    internal async Task<bool> RestartOpenBaoGenerationInPlaceAsync()
    {
        DistributedApplication app = _app
            ?? throw new InvalidOperationException("The topology is not running.");
        string before = await ReadScopedTokenFingerprintAsync().ConfigureAwait(false);
        const string recoveryTenantId = OpenBaoRecoveryTenantId;
        bool recoveryTenantActive = false;
        string recoveryStage = "waiting for rotated OpenBao identities";
        HttpStatusCode? mcpRecoveryStatus = null;
        string? mcpRecoveryError = null;
        using var cts = new CancellationTokenSource(ResourceHealthyTimeout);
        int logStartIndex = _logProvider.Count;

        await ExecuteResourceCommandAsync(
            app,
            OpenBaoDevelopmentProfile.ResourceName,
            KnownResourceCommands.RestartCommand,
            cts.Token).ConfigureAwait(false);

        bool identitiesRotated = false;
        int boundListenerIndex = -1;
        while (!cts.IsCancellationRequested)
        {
            try
            {
                string after = await ReadScopedTokenFingerprintAsync().ConfigureAwait(false);
                identitiesRotated |= !string.Equals(before, after, StringComparison.Ordinal);
                if (identitiesRotated)
                {
                    mcpRecoveryStatus = null;
                    mcpRecoveryError = null;
                    OpenBaoEndpoint = app.GetEndpoint(OpenBaoDevelopmentProfile.ResourceName, OpenBaoDevelopmentProfile.EndpointName);
                    // Token files rotate before the primary sidecar restarts. Only a fresh listener
                    // occurrence proves that the clients are no longer bound to the old process.
                    int latestListenerIndex = ReconnectPrimaryDaprClientsForNewListener(
                        _logProvider, logStartIndex, boundListenerIndex, ReconnectPrimaryDaprClients);
                    if (latestListenerIndex != boundListenerIndex)
                    {
                        boundListenerIndex = latestListenerIndex;
                        PrimaryDaprBoundRestartListenerLogIndex = logStartIndex + boundListenerIndex;
                    }

                    recoveryStage = boundListenerIndex < 0
                        ? "waiting for a fresh primary Dapr HTTP listener"
                        : "waiting for scoped OpenBao secret reads";

                    if (boundListenerIndex >= 0 &&
                        await ProbePrimaryDaprSecretsAsync().ConfigureAwait(false))
                    {
                        (bool TenantActive, bool SearchReady, string Stage, HttpStatusCode? Status, string? Error) recovery =
                            await TryConfirmMcpDaprRecoveryAsync(
                            recoveryTenantId,
                            recoveryTenantActive,
                            cts.Token).ConfigureAwait(false);
                        recoveryTenantActive = recovery.TenantActive;
                        recoveryStage = recovery.Stage;
                        mcpRecoveryStatus = recovery.Status;
                        mcpRecoveryError = recovery.Error;
                        if (recovery.SearchReady)
                        {
                            recoveryStage = "waiting for auxiliary Dapr sidecar OpenBao secret reads";
                            // OpenBao restarts both auxiliary sidecars. Wait for their new listen
                            // evidence even if Aspire assigns the same ports to their new processes.
                            await WaitForOpenBaoSidecarMatrixReadinessAsync(logStartIndex, cts.Token).ConfigureAwait(false);
                            recoveryStage = "confirming scoped OpenBao reads on the current primary Dapr listener";
                            if (await ConfirmCurrentPrimaryDaprListenerAsync(
                                    _logProvider, logStartIndex, boundListenerIndex, ProbePrimaryDaprSecretsAsync).ConfigureAwait(false))
                            {
                                return true;
                            }
                        }
                    }
                }
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception) when (
                !cts.IsCancellationRequested &&
                exception is IOException or HttpRequestException or TaskCanceledException)
            {
                // Generation files and sidecar endpoints are replaced independently; retry until both converge.
            }

            IReadOnlyList<CapturedLogEntry> generationLogs = _logProvider.GetEntriesSince(logStartIndex);
            if (generationLogs.Any(entry =>
                    entry.Level >= LogLevel.Error &&
                    entry.Category.Contains("OpenBaoGeneration", StringComparison.Ordinal)))
            {
                throw new InvalidOperationException(
                    "OpenBao generation recovery failed while waiting for the in-place restart."
                    + $"{Environment.NewLine}{FormatRecentLogs(generationLogs, maxLines: 80)}");
            }

            try
            {
                await Task.Delay(EndpointPollInterval, cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
                break;
            }
        }

        string timeoutSummary = identitiesRotated
            ? "OpenBao installed rotated identities, but dependent recovery did not converge before the restart deadline."
            : "OpenBao did not install a rotated in-place generation before the restart deadline.";
        throw new TimeoutException(
            timeoutSummary +
            $" Last recovery stage: {recoveryStage}." +
            $" Last MCP status: {mcpRecoveryStatus?.ToString() ?? "n/a"}." +
            $" Last MCP error: {mcpRecoveryError ?? "n/a"}."
            + $"{Environment.NewLine}{FormatRecentLogs(_logProvider.GetEntriesSince(logStartIndex), maxLines: 80)}");
    }

    private async Task<bool> ProbePrimaryDaprSecretsAsync()
        => await CanReadOpenBaoRuntimeCanaryAsync().ConfigureAwait(false) &&
            await CanReadOpenBaoAccessMarkerAsync().ConfigureAwait(false);

    private async Task<(bool TenantActive, bool SearchReady, string Stage, HttpStatusCode? Status, string? Error)>
        TryConfirmMcpDaprRecoveryAsync(
        string tenantId,
        bool tenantActive,
        CancellationToken cancellationToken)
    {
        string stage = tenantActive ? "MCP Dapr search" : "recovery tenant activation";
        try
        {
            if (!tenantActive)
            {
                _ = await ProvisionActiveTenantAsync(
                    tenantId,
                    activationTimeout: TimeSpan.FromSeconds(20),
                    cancellationToken: cancellationToken).ConfigureAwait(false);
                tenantActive = true;
            }

            stage = "MCP Dapr search";
            using HttpClient mcpSidecar = CreateDaprSidecarClient("memories-mcp-dapr-cli");
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"/v1.0/invoke/{Uri.EscapeDataString(_daprAppId)}/method/api/v1/search"
                    + $"?tenantId={Uri.EscapeDataString(tenantId)}&query=openbao-recovery&axis=hybrid");
            _ = request.Headers.TryAddWithoutValidation(
                "Authorization",
                $"Bearer {MintDevBearer(tenantId)}");
            using HttpResponseMessage response = await mcpSidecar.SendAsync(
                request,
                cancellationToken).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                if (IsTransientMcpDaprInvokeStatus(response.StatusCode))
                {
                    return (tenantActive, false, stage, response.StatusCode, Error: null);
                }

                throw new InvalidOperationException(
                    $"MCP Dapr search returned non-transient status {(int)response.StatusCode} {response.StatusCode}.");
            }

            // The externally-addressed CLI probe above validates Dapr discovery, but the MCP
            // application has its own DAPR_HTTP_ENDPOINT. Require its real readiness endpoint so
            // an in-process invoke client cannot retain a transiently stale sidecar route.
            stage = "MCP readiness";
            using HttpResponseMessage mcpReadiness = await McpClient.GetAsync(
                "/ready",
                cancellationToken).ConfigureAwait(false);
            if (mcpReadiness.StatusCode == HttpStatusCode.OK)
            {
                return (tenantActive, true, stage, mcpReadiness.StatusCode, Error: null);
            }

            if (IsTransientMcpReadinessStatus(mcpReadiness.StatusCode))
            {
                return (tenantActive, false, stage, mcpReadiness.StatusCode, Error: null);
            }

            throw new InvalidOperationException(
                $"MCP readiness returned non-transient status {(int)mcpReadiness.StatusCode} {mcpReadiness.StatusCode}.");
        }
        catch (TimeoutException exception) when (!cancellationToken.IsCancellationRequested)
        {
            return (
                tenantActive,
                false,
                stage,
                Status: null,
                Error: RedactSensitiveDiagnostics(FormatException(exception)));
        }
        catch (HttpRequestException exception)
        {
            return (
                tenantActive,
                false,
                stage,
                exception.StatusCode,
                Error: RedactSensitiveDiagnostics(FormatException(exception)));
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            return (
                tenantActive,
                false,
                stage,
                Status: null,
                Error: RedactSensitiveDiagnostics(FormatException(exception)));
        }
    }

    /// <summary>Determines whether a Dapr service-invocation response is retryable during sidecar recovery.</summary>
    /// <param name="statusCode">HTTP status returned by the Dapr sidecar.</param>
    /// <returns><see langword="true"/> only for known registration, throttling, timeout, or availability statuses.</returns>
    internal static bool IsTransientMcpDaprInvokeStatus(HttpStatusCode statusCode)
        => statusCode is
            HttpStatusCode.NotFound or
            HttpStatusCode.RequestTimeout or
            HttpStatusCode.TooManyRequests or
            HttpStatusCode.InternalServerError or
            HttpStatusCode.BadGateway or
            HttpStatusCode.ServiceUnavailable or
            HttpStatusCode.GatewayTimeout;

    /// <summary>Determines whether the MCP readiness response is retryable during sidecar recovery.</summary>
    /// <param name="statusCode">HTTP status returned by the MCP readiness endpoint.</param>
    /// <returns><see langword="true"/> only for known throttling, timeout, or availability statuses.</returns>
    internal static bool IsTransientMcpReadinessStatus(HttpStatusCode statusCode)
        => statusCode is
            HttpStatusCode.RequestTimeout or
            HttpStatusCode.TooManyRequests or
            HttpStatusCode.BadGateway or
            HttpStatusCode.ServiceUnavailable or
            HttpStatusCode.GatewayTimeout;

    /// <summary>Determines whether a Dapr secret readiness response is a permanent boundary failure.</summary>
    /// <param name="statusCode">HTTP status returned by the Dapr secret endpoint.</param>
    /// <returns><see langword="true"/> for authentication, authorization, request, or method contract failures.</returns>
    internal static bool IsPermanentDaprSecretProbeStatus(HttpStatusCode statusCode)
        => DaprSecretFailClosedStatusCodes.Contains(statusCode);

    /// <summary>Uses each mounted identity directly against the opposite OpenBao prefix.</summary>
    /// <returns><c>true</c> only when both identity probes receive authorization denial.</returns>
    internal async Task<bool> AreOpenBaoCrossPrefixIdentitiesDeniedAsync()
    {
        string ownedDirectory = GetAppHostOwnedDaprDirectory();
        string runtimeToken = await File.ReadAllTextAsync(
            Path.Combine(ownedDirectory, "openbao-runtime.token"),
            TestContext.Current.CancellationToken).ConfigureAwait(false);
        string accessToken = await File.ReadAllTextAsync(
            Path.Combine(ownedDirectory, "openbao-access-telemetry.token"),
            TestContext.Current.CancellationToken).ConfigureAwait(false);
        using var client = new HttpClient { BaseAddress = OpenBaoEndpoint };
        HttpStatusCode runtimeToAccess = await ProbeOpenBaoStatusAsync(
            client,
            runtimeToken,
            "/v1/secret/data/hexalith/memories/access-telemetry/access-telemetry-marker-key")
            .ConfigureAwait(false);
        HttpStatusCode accessToRuntime = await ProbeOpenBaoStatusAsync(
            client,
            accessToken,
            $"/v1/secret/data/hexalith/memories/runtime/{OpenBaoRuntimeCanarySecretName}")
            .ConfigureAwait(false);
        return runtimeToAccess == HttpStatusCode.Forbidden && accessToRuntime == HttpStatusCode.Forbidden;
    }

    /// <summary>Reads initialized/unsealed status from the strict OpenBao health endpoint.</summary>
    /// <returns><c>true</c> only for HTTP 200 with initialized and unsealed state.</returns>
    internal async Task<bool> IsOpenBaoInitializedAndUnsealedAsync()
    {
        using var client = new HttpClient { BaseAddress = OpenBaoEndpoint };
        using HttpResponseMessage response = await client.GetAsync(
            "/v1/sys/health",
            TestContext.Current.CancellationToken).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            return false;
        }

        await using Stream stream = await response.Content.ReadAsStreamAsync(
            TestContext.Current.CancellationToken).ConfigureAwait(false);
        using JsonDocument document = await JsonDocument.ParseAsync(
            stream,
            cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(false);
        return document.RootElement.GetProperty("initialized").GetBoolean() &&
            !document.RootElement.GetProperty("sealed").GetBoolean();
    }

    /// <summary>Scans live logs, model annotations, and generated non-secret documents for disclosure.</summary>
    /// <returns><c>true</c> when a raw seed/token or bootstrap fingerprint match is found.</returns>
    internal async Task<bool> HasOpenBaoSensitiveDisclosureAsync()
    {
        OpenBaoSensitiveDisclosureSurface = null;
        DistributedApplication app = _app
            ?? throw new InvalidOperationException("The topology is not running.");
        IDistributedApplicationTestingBuilder builder = _builder
            ?? throw new InvalidOperationException("The topology model is unavailable.");
        string ownedDirectory = GetAppHostOwnedDaprDirectory();
        string runtimeToken = await File.ReadAllTextAsync(
            Path.Combine(ownedDirectory, "openbao-runtime.token"),
            TestContext.Current.CancellationToken).ConfigureAwait(false);
        string accessToken = await File.ReadAllTextAsync(
            Path.Combine(ownedDirectory, "openbao-access-telemetry.token"),
            TestContext.Current.CancellationToken).ConfigureAwait(false);
        string[] sensitiveValues =
        [
            _openBaoRuntimeCanary,
            .. _accessTelemetrySeedValues,
            runtimeToken,
            accessToken,
            .. _embeddingProviderSecret is null ? [] : new[] { _embeddingProviderSecret.Value },
        ];
        string fingerprintPath = Path.Combine(ownedDirectory, "openbao-sensitive.sha256");
        if (!File.Exists(fingerprintPath))
        {
            return Detected("missing bootstrap fingerprint evidence");
        }

        var bootstrapFingerprints = File.ReadLines(fingerprintPath)
            .Select(line => line.Split('=', 2))
            .Where(parts => parts.Length == 2)
            .Select(parts => parts[1])
            .ToHashSet(StringComparer.Ordinal);

        bool Leaks(string text) => ContainsSensitiveValue(text, sensitiveValues, bootstrapFingerprints);
        bool Detected(string surface)
        {
            OpenBaoSensitiveDisclosureSurface = surface;
            return true;
        }

        if (_logProvider.GetEntriesSince(0).Any(entry =>
            Leaks(entry.Category) || Leaks(entry.Message)))
        {
            return Detected("custom-provider AppHost logs");
        }

        ResourceLoggerService resourceLogs = app.Services.GetRequiredService<ResourceLoggerService>();
        DistributedApplicationModel model = app.Services.GetRequiredService<DistributedApplicationModel>();
        DistributedApplicationExecutionContext executionContext = app.Services
            .GetRequiredService<DistributedApplicationExecutionContext>();
        foreach (IResource resource in model.Resources)
        {
            if (Leaks(resource.Name) || resource.Annotations.Any(annotation =>
                Leaks(annotation.GetType().FullName ?? string.Empty) || Leaks(annotation.ToString() ?? string.Empty)))
            {
                return Detected($"model annotations for {resource.Name}");
            }

            await foreach (IReadOnlyList<LogLine> batch in resourceLogs.GetAllAsync(resource))
            {
                if (batch.Any(line => Leaks(line.Content)))
                {
                    return Detected($"resource logs for {resource.Name}");
                }
            }

            if (app.ResourceNotifications.TryGetCurrentState(resource.Name, out ResourceEvent? resourceEvent))
            {
                CustomResourceSnapshot snapshot = resourceEvent.Snapshot;
                if (snapshot.EnvironmentVariables.Any(variable =>
                        Leaks(variable.Name) || Leaks(variable.Value ?? string.Empty)) ||
                    snapshot.Properties.Where(property => !property.IsSensitive).Any(property =>
                        Leaks(property.Name) || Leaks(property.Value?.ToString() ?? string.Empty)) ||
                    snapshot.Urls.Any(url => Leaks(url.ToString())) ||
                    snapshot.Volumes.Any(volume => Leaks(volume.ToString())) ||
                    snapshot.Commands.Any(command => Leaks(command.ToString())))
                {
                    return Detected($"resolved diagnostics snapshot for {resource.Name}");
                }
            }

            var resolvedEnvironment = new Dictionary<string, object>(StringComparer.Ordinal);
            var environmentContext = new EnvironmentCallbackContext(
                executionContext,
                resource,
                resolvedEnvironment,
                TestContext.Current.CancellationToken);
            foreach (EnvironmentCallbackAnnotation annotation in resource.Annotations
                .OfType<EnvironmentCallbackAnnotation>())
            {
                await annotation.Callback(environmentContext).ConfigureAwait(false);
            }

            if (resolvedEnvironment.Any(variable =>
                    Leaks(variable.Key) || Leaks(variable.Value?.ToString() ?? string.Empty)))
            {
                return Detected($"resolved environment for {resource.Name}");
            }

            foreach (ManifestPublishingCallbackAnnotation annotation in resource.Annotations
                .OfType<ManifestPublishingCallbackAnnotation>()
                .Where(annotation => annotation.Callback is not null))
            {
                using var manifestStream = new MemoryStream();
                await using (var writer = new Utf8JsonWriter(manifestStream))
                {
                    writer.WriteStartObject();
                    var manifestContext = new ManifestPublishingContext(
                        executionContext,
                        "aspire-manifest.json",
                        writer,
                        TestContext.Current.CancellationToken);
                    await annotation.Callback!(manifestContext).ConfigureAwait(false);
                    writer.WriteEndObject();
                }

                if (Leaks(Encoding.UTF8.GetString(manifestStream.ToArray())))
                {
                    return Detected($"manifest callback for {resource.Name}");
                }
            }
        }

        IEnumerable<string> generatedDocuments = Directory.EnumerateFiles(ownedDirectory)
            .Where(path => Path.GetExtension(path) is ".yaml" or ".hcl")
            .Append(_tempDaprConfigPath ?? string.Empty)
            .Where(File.Exists);
        foreach (string path in generatedDocuments)
        {
            string content = await File.ReadAllTextAsync(
                path,
                TestContext.Current.CancellationToken).ConfigureAwait(false);
            if (Leaks(content))
            {
                return Detected($"generated document {Path.GetFileName(path)}");
            }
        }

        return false;
    }

    private async Task<bool> DaprSecretMatchesAsync(
        string storeName,
        string secretName,
        string fieldName,
        byte[] expectedFingerprint)
        => await DaprSecretMatchesAsync(
            _daprStateClient
                ?? throw new InvalidOperationException("The Dapr client is unavailable before topology startup."),
            disposeClient: false,
            storeName,
            secretName,
            fieldName,
            expectedFingerprint).ConfigureAwait(false);

    private static async Task<bool> DaprSecretMatchesAsync(
        HttpClient client,
        bool disposeClient,
        string storeName,
        string secretName,
        string fieldName,
        byte[] expectedFingerprint)
    {
        try
        {
            using HttpResponseMessage response = await client.GetAsync(
                $"/v1.0/secrets/{Uri.EscapeDataString(storeName)}/{Uri.EscapeDataString(secretName)}",
                TestContext.Current.CancellationToken).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return false;
            }

            return await MatchesDaprSecretFingerprintAsync(
                response.Content, fieldName, expectedFingerprint, TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            if (disposeClient)
            {
                client.Dispose();
            }
        }
    }

    private static async Task<bool> MatchesDaprSecretFingerprintAsync(
        HttpContent content,
        string fieldName,
        byte[] expectedFingerprint,
        CancellationToken cancellationToken)
    {
        await using Stream stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using JsonDocument document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty(fieldName, out JsonElement value) &&
                value.ValueKind == JsonValueKind.String &&
                CryptographicOperations.FixedTimeEquals(FingerprintBytes(value.GetString()!), expectedFingerprint);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static async Task<HttpStatusCode> ProbeOpenBaoStatusAsync(
        HttpClient client,
        string token,
        string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("X-Vault-Token", token);
        using HttpResponseMessage response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken).ConfigureAwait(false);
        return response.StatusCode;
    }

    private void CaptureAccessTelemetrySeedEvidence(string accessSeedJson)
    {
        using JsonDocument document = JsonDocument.Parse(accessSeedJson);
        string[] values = document.RootElement.EnumerateObject()
            .Select(property => property.Value.GetString()
                ?? throw new InvalidOperationException("An access-telemetry seed value is not a string."))
            .ToArray();
        string marker = document.RootElement.GetProperty("access-telemetry-marker-key").GetString()
            ?? throw new InvalidOperationException("The access-telemetry marker seed is unavailable.");
        string clock = document.RootElement.GetProperty("access-telemetry-clock-key").GetString()
            ?? throw new InvalidOperationException("The access-telemetry clock seed is unavailable.");
        byte[] seedFingerprint = FingerprintBytes(accessSeedJson);
        if (_accessTelemetrySeedFingerprint is not null &&
            !CryptographicOperations.FixedTimeEquals(_accessTelemetrySeedFingerprint, seedFingerprint))
        {
            throw new InvalidOperationException("The protected access-telemetry seed changed across topology restart.");
        }

        _accessTelemetrySeedValues = values;
        _accessTelemetrySeedFingerprint = seedFingerprint;
        _accessTelemetryMarkerFingerprint = FingerprintBytes(marker);
        _accessTelemetryClockFingerprint = FingerprintBytes(clock);
    }

    private static DateTimeOffset GetOpenBaoContainersRunningBoundary(DistributedApplication app)
    {
        string[] containers = ["memories-vectors", "memories-graphs", "openbao"];
        DateTime[] startTimes = containers.Select(name =>
        {
            if (!app.ResourceNotifications.TryGetCurrentState(name, out ResourceEvent? resourceEvent) ||
                resourceEvent.Snapshot.StartTimeStamp is not DateTime started)
            {
                throw new InvalidOperationException($"Container '{name}' has no recorded start boundary.");
            }

            return started;
        }).ToArray();
        return new DateTimeOffset(startTimes.Max());
    }

    private string GetAppHostOwnedDaprDirectory()
        => Path.GetDirectoryName(_builder!.Resources.OfType<IDaprComponentResource>()
            .Single(resource => resource.Name == "statestore").Options!.LocalPath!)!;

    internal static bool ContainsSensitiveValue(
        string text,
        IEnumerable<string> sensitiveValues,
        IReadOnlySet<string> bootstrapFingerprints)
    {
        if (sensitiveValues.Any(value => !string.IsNullOrEmpty(value) && text.Contains(value, StringComparison.Ordinal)))
        {
            return true;
        }

        foreach (Match match in SensitiveTokenRegex.Matches(text))
        {
            if (bootstrapFingerprints.Contains(Convert.ToHexString(FingerprintBytes(match.Groups["token"].Value))))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Creates a direct daprd HTTP client for one exact named sidecar by resolving that
    /// sidecar's log-based daprd loopback endpoint. Clock and lifecycle callers must call
    /// <see cref="WaitForOpenBaoSidecarMatrixReadinessAsync"/> first.
    /// </summary>
    /// <param name="sidecarResourceName">The exact Aspire Dapr CLI resource name.</param>
    /// <returns>A loopback client targeting the sidecar's real daprd HTTP port.</returns>
    internal HttpClient CreateDaprSidecarClient(string sidecarResourceName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sidecarResourceName);
        _ = _app ?? throw new InvalidOperationException("The topology is not running.");
        Uri endpoint = ResolveDaprSidecarHttpEndpoint(
            sidecarResourceName,
            _logProvider.GetEntriesSince(_topologyLogStartIndex));
        return sidecarResourceName == "memories-dapr-cli"
            ? CreateDaprSidecarClient(endpoint, _trustedWorkerApiToken ?? DaprApiToken)
            : CreateDaprSidecarClient(endpoint, DaprApiToken);
    }

    /// <summary>Creates an authenticated direct client for a sidecar in this fixture.</summary>
    /// <param name="endpoint">The IPv4-loopback daprd HTTP endpoint.</param>
    /// <returns>A client using this fixture's token when enabled.</returns>
    internal HttpClient CreateDaprSidecarClient(Uri endpoint)
        => CreateDaprSidecarClient(endpoint, endpoint == DaprSidecarHttpEndpoint
            ? _trustedWorkerApiToken ?? DaprApiToken
            : DaprApiToken);

    /// <summary>Creates a direct application client, leaving bearer authentication to the caller.</summary>
    /// <param name="endpoint">The local application endpoint allocated by the fixture.</param>
    /// <returns>A client using this fixture's application token when enabled.</returns>
    internal HttpClient CreateDirectApplicationClient(Uri endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);

        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = endpoint,
            Timeout = TimeSpan.FromSeconds(60),
        };
        if (AppApiToken is not null)
        {
            client.DefaultRequestHeaders.Add("dapr-api-token", AppApiToken);
        }

        return client;
    }

    /// <summary>Creates a direct daprd HTTP client for an already resolved loopback endpoint.</summary>
    /// <param name="endpoint">The IPv4-loopback daprd HTTP endpoint.</param>
    /// <param name="daprApiToken">The explicit token, if the sidecar requires one.</param>
    /// <returns>A client with a 30-second timeout and optional Dapr API token header.</returns>
    internal static HttpClient CreateDaprSidecarClient(Uri endpoint, string? daprApiToken)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = endpoint,
            Timeout = TimeSpan.FromSeconds(30),
        };
        if (!string.IsNullOrWhiteSpace(daprApiToken))
        {
            client.DefaultRequestHeaders.TryAddWithoutValidation("dapr-api-token", daprApiToken);
        }

        return client;
    }

    private void ReconnectPrimaryDaprClients(Uri endpoint)
        => ReconnectPrimaryDaprClients(
            endpoint,
            address => CreateDaprSidecarClient(address, _trustedWorkerApiToken ?? DaprApiToken),
            static () => new HttpClientHandler { AllowAutoRedirect = false },
            static (options, handler) => new ActorProxyFactory(options, handler));

    /// <summary>Rebinds to the latest exact primary listener in this restart's log window.</summary>
    /// <param name="logProvider">The fixture's captured logs.</param>
    /// <param name="logStartIndex">The cursor captured before requesting the restart.</param>
    /// <param name="boundListenerIndex">The currently bound listener index within that window, or -1.</param>
    /// <param name="reconnect">Replaces the primary Dapr clients for the newly observed listener.</param>
    /// <returns>The index of the bound listener within the restart window, or -1 until one is observed.</returns>
    internal static int ReconnectPrimaryDaprClientsForNewListener(
        TestLogProvider logProvider,
        int logStartIndex,
        int boundListenerIndex,
        Action<Uri> reconnect)
    {
        if (FindPrimaryDaprSidecarListener(logProvider, logStartIndex) is { } listener &&
            listener.Index > boundListenerIndex)
        {
            reconnect(listener.Endpoint);
            return listener.Index;
        }

        return boundListenerIndex;
    }

    /// <summary>Confirms that the bound listener is current before and after the final primary readiness probe.</summary>
    /// <param name="logProvider">The fixture's captured logs.</param>
    /// <param name="logStartIndex">The cursor captured before requesting the restart.</param>
    /// <param name="boundListenerIndex">The index of the bound listener within the restart window.</param>
    /// <param name="probeAsync">Probes the primary Dapr clients bound to that listener.</param>
    /// <returns>Whether both the probe and the listener-generation confirmation succeeded.</returns>
    internal static async Task<bool> ConfirmCurrentPrimaryDaprListenerAsync(
        TestLogProvider logProvider,
        int logStartIndex,
        int boundListenerIndex,
        Func<Task<bool>> probeAsync)
        => FindPrimaryDaprSidecarListener(logProvider, logStartIndex)?.Index == boundListenerIndex &&
            await probeAsync().ConfigureAwait(false) &&
            FindPrimaryDaprSidecarListener(logProvider, logStartIndex)?.Index == boundListenerIndex;

    private static (Uri Endpoint, int Index)? FindPrimaryDaprSidecarListener(TestLogProvider logProvider, int logStartIndex)
        => FindDaprSidecarHttpListener("memories-dapr-cli", logProvider.GetEntriesSince(logStartIndex));

    /// <summary>Builds a complete client generation before replacing the active generation.</summary>
    /// <param name="endpoint">The resolved Dapr sidecar HTTP endpoint.</param>
    /// <param name="createStateClient">Creates the new state client.</param>
    /// <param name="createActorHandler">Creates the new actor transport.</param>
    /// <param name="createActorProxyFactory">Creates the new factory using that transport.</param>
    internal void ReconnectPrimaryDaprClients(
        Uri endpoint,
        Func<Uri, HttpClient> createStateClient,
        Func<HttpMessageHandler> createActorHandler,
        Func<ActorProxyOptions, HttpMessageHandler, ActorProxyFactory> createActorProxyFactory)
    {
        ArgumentNullException.ThrowIfNull(endpoint);

        HttpClient nextStateClient = createStateClient(endpoint);
        ActorProxyOptions nextActorOptions;
        HttpMessageHandler? nextActorHttpMessageHandler = null;
        ActorProxyFactory nextActorProxyFactory;
        try
        {
            nextActorOptions = new ActorProxyOptions
            {
                HttpEndpoint = endpoint.ToString(),
                RequestTimeout = TimeSpan.FromSeconds(30),
                JsonSerializerOptions = MemoriesJsonContext.Options,
                DaprApiToken = _trustedWorkerApiToken ?? DaprApiToken ?? string.Empty,
            };
            nextActorHttpMessageHandler = createActorHandler();
            nextActorProxyFactory = createActorProxyFactory(nextActorOptions, nextActorHttpMessageHandler);
        }
        catch
        {
            nextActorHttpMessageHandler?.Dispose();
            nextStateClient.Dispose();
            throw;
        }

        _daprStateClient?.Dispose();
        _actorProxyFactory = null;
        _actorProxyOptions = null;
        _actorHttpMessageHandler?.Dispose();

        DaprSidecarHttpEndpoint = endpoint;
        PrimaryDaprClientGeneration++;
        _daprStateClient = nextStateClient;
        _actorProxyOptions = nextActorOptions;
        _actorHttpMessageHandler = nextActorHttpMessageHandler;
        _actorProxyFactory = nextActorProxyFactory;
    }

    private async Task<string> ReadScopedTokenFingerprintAsync()
    {
        string directory = GetAppHostOwnedDaprDirectory();
        byte[] runtimeToken = await File.ReadAllBytesAsync(
            Path.Combine(directory, "openbao-runtime.token"),
            TestContext.Current.CancellationToken).ConfigureAwait(false);
        byte[] accessToken = await File.ReadAllBytesAsync(
            Path.Combine(directory, "openbao-access-telemetry.token"),
            TestContext.Current.CancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(SHA256.HashData(runtimeToken)) + Convert.ToHexString(SHA256.HashData(accessToken));
    }

    private static byte[] FingerprintBytes(string value)
        => SHA256.HashData(Encoding.UTF8.GetBytes(value));

    /// <inheritdoc/>
    public ValueTask InitializeAsync() => InitializeAsync(CancellationToken.None);

    /// <summary>Starts the fixture-owned topology with cancellation.</summary>
    /// <param name="cancellationToken">Cancellation token for topology startup.</param>
    /// <returns>A task that completes when the topology is ready.</returns>
    internal async ValueTask InitializeAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _daprAppId = $"memories-it-{Guid.NewGuid():N}";
        _redisVolumeName = $"hexalith-memories-it-{Guid.NewGuid():N}";
        _falkorVolumeName = $"hexalith-memories-falkor-it-{Guid.NewGuid():N}";
        _eventStoreMappedTenantId = NewTenantId();
        EventStoreRestoreTenantId = NewTenantId();

        // If anything after the env-var scopes are acquired fails, xUnit does NOT call DisposeAsync
        // (the fixture failed to initialize). Acquire every process-wide override via EnvVarScope so
        // the shared serialization helper protects cross-assembly tests from snapshot/restore races,
        // then tear the scopes down on failure.
        try
        {
            // The profile measures the normal telemetry path, without serializing every Redis
            // span to stderr through the exhaustive test-only breadcrumb processor.
            _telemetryInMemoryScope = EnvVarScope.Set(
                InMemoryTelemetryEnvironment.EnvVar,
                AdmissionProfileRequested ? null : InMemoryTelemetryEnvironment.EnabledValue);
            _aspNetCoreEnvironmentScope = EnvVarScope.Set("ASPNETCORE_ENVIRONMENT", "Development");
            _dotNetEnvironmentScope = EnvVarScope.Set("DOTNET_ENVIRONMENT", "Development");
            _fakeEmbeddingScope = EnvVarScope.Set(
                "Memories__Testing__UseFakeEmbedding",
                _providerMode == EmbeddingProviderTestMode.GoogleFake ? "true" : "false");
            _inMemoryCommandStoreScope = EnvVarScope.Set("Memories__Testing__UseInMemoryCommandStore", _enableTrustedAdmission ? "false" : "true");
            _daprAppIdScope = EnvVarScope.Set("MEMORIES_DAPR_APP_ID", _daprAppId);
            _redisVolumeNameScope = EnvVarScope.Set("MEMORIES_REDIS_VOLUME_NAME", _redisVolumeName);
            _falkorVolumeNameScope = EnvVarScope.Set("MEMORIES_FALKOR_VOLUME_NAME", _falkorVolumeName);
            _eventStoreSourceMapScope = EnvVarScope.Set(
                "EventStoreIntegration__Routing__SourceToTenantMap__enterprise.claims",
                _eventStoreMappedTenantId);
            _eventStoreRestoreSourceMapScope = EnvVarScope.Set(
                $"EventStoreIntegration__Routing__SourceToTenantMap__{EventStoreRestoreSourcePrefix}",
                EventStoreRestoreTenantId);
            _enableKeycloakScope = EnvVarScope.Set("EnableKeycloak", "false");
            _workflowReplaySafetyScope = EnvVarScope.Set("WorkflowReplaySafety__Enabled", "false");
            _randomizeProjectPortsScope = EnvVarScope.Set("MEMORIES_ASPIRE_RANDOMIZE_PROJECT_PORTS", "true");

            if (_captureMcpTrace)
            {
                _daprTraceCapture = await DaprTraceCapture.StartAsync().ConfigureAwait(false);
            }

            _daprConfigPathScope = CreateDaprConfigOverrideIfNeeded();

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TopologyStartupTimeout);
            if (_enableTrustedAdmission)
            {
                await PrepareTrustedAdmissionAsync(cts.Token).ConfigureAwait(false);
            }

            await StartTopologyAsync(cts.Token).ConfigureAwait(false);
        }
        catch (Exception startupException)
        {
            await RethrowAfterInitializationFailureAsync(
                startupException,
                _app,
                _providerMode,
                CreateFixtureCleanupActions()).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Captures owned Ollama backend readiness evidence before tearing down failed startup.</summary>
    /// <param name="startupException">The original fixture startup exception.</param>
    /// <param name="app">The partially started fixture-owned AppHost, if constructed.</param>
    /// <param name="providerMode">The provider selected by the fixture.</param>
    /// <param name="cleanupActions">Ordered best-effort cleanup actions for fixture-owned resources.</param>
    /// <returns>A task that always rethrows <paramref name="startupException"/> after cleanup.</returns>
    internal static async Task RethrowAfterInitializationFailureAsync(
        Exception startupException,
        DistributedApplication? app,
        EmbeddingProviderTestMode providerMode,
        IReadOnlyList<KeyValuePair<string, Func<Task>?>> cleanupActions)
    {
        if (providerMode == EmbeddingProviderTestMode.OllamaOidcFake)
        {
            await ReportBackendPortsAsync(
                app,
                startupException,
                OllamaStartupOpenBaoPortDataKey,
                (OpenBaoDevelopmentProfile.ResourceName, OpenBaoDevelopmentProfile.EndpointName)).ConfigureAwait(false);
            await ReportBackendPortsAsync(
                app,
                startupException,
                OllamaStartupRedisPortDataKey,
                ("memories-vectors", "redis")).ConfigureAwait(false);
        }

        await RethrowAfterCleanupAsync(startupException, cleanupActions).ConfigureAwait(false);
    }

    /// <summary>Creates the ordered cleanup plan for fixture-owned resources.</summary>
    /// <returns>The same cleanup slots for normal disposal and partial topology startup.</returns>
    internal IReadOnlyList<KeyValuePair<string, Func<Task>?>> CreateFixtureCleanupActions()
        =>
        [
            new("topology", () => DisposeTopologyAsync(CancellationToken.None)),
            new("dapr-trace-capture", DisposeDaprTraceCaptureAsync),
            .. (_enableTrustedAdmission
                ? new[] { new KeyValuePair<string, Func<Task>?>("trusted-admission-processes", DisposeTrustedAdmissionAsync) }
                : []),
            new(
                "environment-scopes",
                () =>
                {
                    DisposeEnvVarScopes();
                    return Task.CompletedTask;
                }),
            new(
                "temporary-dapr-config",
                () =>
                {
                    DeleteTempDaprConfig();
                    return Task.CompletedTask;
                }),
            new("fixture-containers", () => RemoveFixtureDockerContainersAsync(_falkorVolumeName, RunProcessCommandAsync)),
            new("falkor-volume", () => RemoveDockerVolumeIfPresentAsync(_falkorVolumeName)),
            new("redis-volume", () => RemoveDockerVolumeIfPresentAsync(_redisVolumeName)),
        ];

    /// <summary>
    /// Runs every failed-startup cleanup action and rethrows the original startup exception without
    /// allowing a cleanup failure to replace it.
    /// </summary>
    /// <param name="startupException">The original fixture startup exception.</param>
    /// <param name="cleanupActions">Ordered best-effort cleanup actions for fixture-owned resources.</param>
    /// <returns>A task that always rethrows <paramref name="startupException"/> after cleanup.</returns>
    internal static Task RethrowAfterCleanupAsync(
        Exception startupException,
        IReadOnlyList<KeyValuePair<string, Func<Task>?>> cleanupActions)
        => RethrowAfterCleanupCoreAsync(startupException, cleanupActions, TryAttachCleanupFailures);

    /// <summary>Runs failed-startup cleanup with an injectable best-effort diagnostics sink.</summary>
    /// <param name="startupException">The original fixture startup exception.</param>
    /// <param name="cleanupActions">Ordered named cleanup actions for fixture-owned resources.</param>
    /// <param name="attachCleanupFailures">Attaches captured cleanup failures to the original exception.</param>
    /// <returns>A task that always rethrows <paramref name="startupException"/> after cleanup.</returns>
    internal static async Task RethrowAfterCleanupCoreAsync(
        Exception startupException,
        IReadOnlyList<KeyValuePair<string, Func<Task>?>> cleanupActions,
        Action<Exception, IReadOnlyList<Exception>> attachCleanupFailures)
    {
        ArgumentNullException.ThrowIfNull(startupException);
        ArgumentNullException.ThrowIfNull(cleanupActions);
        ArgumentNullException.ThrowIfNull(attachCleanupFailures);

        IReadOnlyList<Exception> cleanupFailures = await RunFixtureCleanupAsync(cleanupActions).ConfigureAwait(false);
        if (cleanupFailures.Count > 0)
        {
            try
            {
                attachCleanupFailures(startupException, cleanupFailures);
            }
            catch (Exception)
            {
                // Cleanup diagnostics are best-effort and must never replace the startup failure.
            }
        }

        ExceptionDispatchInfo.Capture(startupException).Throw();
    }

    private static async Task<IReadOnlyList<Exception>> RunFixtureCleanupAsync(
        IReadOnlyList<KeyValuePair<string, Func<Task>?>> cleanupActions)
    {
        List<Exception> cleanupFailures = [];
        foreach (KeyValuePair<string, Func<Task>?> cleanupSlot in cleanupActions)
        {
            if (cleanupSlot.Value is null)
            {
                cleanupFailures.Add(new InvalidOperationException(
                    $"Fixture cleanup slot '{cleanupSlot.Key}' has no action."));
                continue;
            }

            try
            {
                await cleanupSlot.Value().ConfigureAwait(false);
            }
            catch (Exception cleanupException)
            {
                cleanupFailures.Add(cleanupException);
            }
        }

        return cleanupFailures;
    }

    private static void TryAttachCleanupFailures(
        Exception startupException,
        IReadOnlyList<Exception> cleanupFailures)
    {
        try
        {
            string dataKey = FailedInitializationCleanupFailuresDataKey;
            int suffix = 2;
            while (startupException.Data.Contains(dataKey))
            {
                dataKey = $"{FailedInitializationCleanupFailuresDataKey}.{suffix++}";
            }

            startupException.Data.Add(
                dataKey,
                new AggregateException("One or more fixture cleanup actions failed.", cleanupFailures));
        }
        catch (Exception)
        {
            // Exception.Data implementations may reject reads or writes. Preserve startup identity.
        }
    }

    private void DisposeEnvVarScopes()
    {
        _eventStoreRestoreSourceMapScope?.Dispose();
        _eventStoreRestoreSourceMapScope = null;
        _eventStoreSourceMapScope?.Dispose();
        _eventStoreSourceMapScope = null;
        _enableKeycloakScope?.Dispose();
        _enableKeycloakScope = null;
        _workflowReplaySafetyScope?.Dispose();
        _workflowReplaySafetyScope = null;
        _randomizeProjectPortsScope?.Dispose();
        _randomizeProjectPortsScope = null;
        _redisVolumeNameScope?.Dispose();
        _redisVolumeNameScope = null;
        _falkorVolumeNameScope?.Dispose();
        _falkorVolumeNameScope = null;
        _daprAppIdScope?.Dispose();
        _daprAppIdScope = null;
        _daprConfigPathScope?.Dispose();
        _daprConfigPathScope = null;
        _inMemoryCommandStoreScope?.Dispose();
        _inMemoryCommandStoreScope = null;
        _fakeEmbeddingScope?.Dispose();
        _fakeEmbeddingScope = null;
        _dotNetEnvironmentScope?.Dispose();
        _dotNetEnvironmentScope = null;
        _aspNetCoreEnvironmentScope?.Dispose();
        _aspNetCoreEnvironmentScope = null;
        _telemetryInMemoryScope?.Dispose();
        _telemetryInMemoryScope = null;
    }

    /// <summary>Returns a snapshot of current-topology log entries at or after the specified index.</summary>
    /// <param name="startIndex">The 0-based index from which to read newly-captured log entries.</param>
    /// <returns>The captured log entries from the current topology.</returns>
    public IReadOnlyList<CapturedLogEntry> GetLogEntriesSince(int startIndex) => _logProvider.GetEntriesSince(startIndex);

    /// <summary>Default wait budget for a tenant to reach <see cref="TenantStatus.Active"/>.</summary>
    public static readonly TimeSpan DefaultTenantActivationTimeout = TimeSpan.FromMinutes(2);

    /// <summary>Creates a unique V1 tenant identifier for provisioning and authenticated requests.</summary>
    internal static string NewTenantId() => "a" + Guid.NewGuid().ToString("N")[..19];

    /// <summary>
    /// Provisions a new tenant via <c>POST /api/v1/tenants</c> and waits for it to reach
    /// <see cref="TenantStatus.Active"/>. Use in tests that need a tenant in place before
    /// calling case, search, or ingestion endpoints — <see cref="Hexalith.Memories.Server.Tenants.TenantStatusGuard"/>
    /// rejects operations against unknown or non-Active tenants with 404/409.
    /// </summary>
    /// <param name="tenantId">Optional tenant identifier. When null, a random one is generated.</param>
    /// <param name="displayName">Optional display name. Defaults to the tenant id.</param>
    /// <param name="vectorDimensions">Optional semantic vector dimensions to provision for the tenant.</param>
    /// <param name="activationTimeout">Max wait for Active status. Defaults to <see cref="DefaultTenantActivationTimeout"/>.</param>
    /// <param name="cancellationToken">Cooperative cancellation.</param>
    /// <returns>The provisioned tenant id.</returns>
    public async Task<string> ProvisionActiveTenantAsync(
        string? tenantId = null,
        string? displayName = null,
        int? vectorDimensions = null,
        TimeSpan? activationTimeout = null,
        CancellationToken cancellationToken = default)
    {
        int logStartIndex = _logProvider.Count;
        string id = tenantId ?? NewTenantId();
        string name = displayName ?? $"Tenant {id}";

        TenantProvisioningInput payload = new(id, name);
        if (_enrollPubSub && id == PubSubTenant)
        {
            payload = payload with { GrantAppIds = [TrustedCallerAppId] };
        }
        else if (GrantLocalWorker)
        {
            payload = payload with { GrantAppIds = [_daprAppId] };
        }
        if (vectorDimensions is { } dimensions)
        {
            payload = payload with { VectorDimensions = dimensions };
        }

        // A listening sidecar and readable state store do not imply that the SDK workflow
        // worker has reconnected. Require its registration before the single provisioning POST.
        HttpClient sidecarClient = _daprStateClient
            ?? throw new InvalidOperationException("DAPR state client is unavailable before the topology has started.");
        CancellationToken appStopping = _app?.Services.GetService<IHostApplicationLifetime>()?.ApplicationStopping
            ?? CancellationToken.None;
        using CancellationTokenSource readinessCts = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, appStopping);
        try
        {
            await WaitForWorkflowWorkerReadyAsync(
                async token =>
                {
                    using HttpResponseMessage response = await sidecarClient.GetAsync(
                        "/v1.0/metadata", token).ConfigureAwait(false);
                    response.EnsureSuccessStatusCode();
                    return JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
                },
                _daprAppId,
                EndpointReadyTimeout,
                EndpointPollInterval,
                readinessCts.Token).ConfigureAwait(false);
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException(
                $"{exception.Message}{Environment.NewLine}"
                + FormatRecentLogs(_logProvider.GetEntriesSince(logStartIndex), maxLines: 40),
                exception);
        }

        using HttpResponseMessage provisionResponse = await MemoriesClient.PostAsJsonAsync(
            "/api/v1/tenants",
            payload,
            MemoriesJsonContext.Options,
            cancellationToken).ConfigureAwait(false);

        // 202 Accepted on fresh provision; 409 Conflict when the caller passed a pre-existing id —
        // treat both as "tenant exists" so callers can idempotently re-use a deterministic id.
        if (provisionResponse.StatusCode is not (HttpStatusCode.Accepted or HttpStatusCode.Conflict))
        {
            string body = await provisionResponse.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            throw new InvalidOperationException(
                RedactSensitiveDiagnostics(
                    $"Unexpected POST /api/v1/tenants response for '{id}': {(int)provisionResponse.StatusCode} {provisionResponse.ReasonPhrase}. Body: {body}")
                + $"{Environment.NewLine}{FormatRecentLogs(_logProvider.GetEntriesSince(logStartIndex), maxLines: 40)}");
        }

        await WaitForTenantActiveAsync(
            id,
            activationTimeout ?? DefaultTenantActivationTimeout,
            logStartIndex,
            cancellationToken).ConfigureAwait(false);
        return id;
    }

    /// <summary>
    /// Seeds a tenant registry entry without provisioning backend indexes. Use this for endpoint
    /// tests that need a specific lifecycle state such as Provisioning or Failed.
    /// </summary>
    /// <param name="tenantId">Tenant identifier.</param>
    /// <param name="status">Lifecycle status to write.</param>
    /// <param name="workflowInstanceId">Optional workflow instance id associated with the state.</param>
    /// <param name="cancellationToken">Cooperative cancellation.</param>
    public async Task SeedTenantRegistryEntryAsync(
        string tenantId,
        TenantStatus status,
        string? workflowInstanceId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        HttpClient client = _daprStateClient
            ?? throw new InvalidOperationException("DAPR state client is unavailable before the topology has started.");

        DateTimeOffset now = DateTimeOffset.UtcNow;
        TenantRegistryEntry entry = new(
            new TenantInfo(tenantId, $"Tenant {tenantId}", status, now),
            workflowInstanceId,
            now);

        await SaveDaprStateAsync(
            client,
            $"tenant-registry-{tenantId}",
            PersistenceModelMapper.ToStored(entry),
            cancellationToken).ConfigureAwait(false);

        (List<string>? existing, string? etag) = await GetDaprStateAsync<List<string>>(
            client,
            TenantRegistryIndexKey,
            cancellationToken).ConfigureAwait(false);
        List<string> index = existing ?? [];
        if (!index.Contains(tenantId, StringComparer.Ordinal))
        {
            index.Add(tenantId);
            await SaveDaprStateAsync(
                client,
                TenantRegistryIndexKey,
                index,
                cancellationToken,
                etag).ConfigureAwait(false);
        }
    }

    /// <summary>Polls <c>GET /api/v1/tenants/{tenantId}</c> until the tenant reports <see cref="TenantStatus.Active"/>.</summary>
    /// <param name="tenantId">Tenant identifier.</param>
    /// <param name="timeout">Max wait duration.</param>
    /// <param name="cancellationToken">Cooperative cancellation.</param>
    public async Task WaitForTenantActiveAsync(
        string tenantId,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
        => await WaitForTenantActiveAsync(
            tenantId,
            timeout,
            _logProvider.Count,
            cancellationToken).ConfigureAwait(false);

    /// <summary>Polls the tenant route until the tenant has been removed from the registry.</summary>
    /// <param name="tenantId">Tenant identifier.</param>
    /// <param name="cancellationToken">Cooperative cancellation.</param>
    internal async Task WaitForTenantDeletedAsync(string tenantId, CancellationToken cancellationToken = default)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(2));
        try
        {
            while (true)
            {
                using HttpResponseMessage response = await MemoriesClient.GetAsync(
                    $"/api/v1/tenants/{tenantId}", deadline.Token).ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return;
                }

                await Task.Delay(EndpointPollInterval, deadline.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested && deadline.IsCancellationRequested)
        {
            throw new TimeoutException($"Tenant '{tenantId}' was not deleted in time.", exception);
        }
    }

    /// <summary>Deletes a test-owned tenant through the lifecycle API and waits for registry removal.</summary>
    /// <param name="tenantId">Identifier allocated for the test.</param>
    /// <param name="provisioningConfirmed">Whether the test observed the tenant become active.</param>
    /// <param name="cancellationToken">Cooperative cancellation.</param>
    internal async Task DeleteOwnedTenantAsync(
        string tenantId,
        bool provisioningConfirmed,
        CancellationToken cancellationToken = default)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(2));
        // A queued provisioning workflow may not have created the registry entry yet.
        bool waitingForRegistration = !provisioningConfirmed;
        try
        {
            while (true)
            {
                using HttpResponseMessage response = await MemoriesClient.DeleteAsync(
                    $"/api/v1/tenants/{tenantId}", deadline.Token).ConfigureAwait(false);
                switch (response.StatusCode)
                {
                    case HttpStatusCode.Accepted:
                        await WaitForTenantDeletedAsync(tenantId, deadline.Token).ConfigureAwait(false);
                        return;
                    case HttpStatusCode.NotFound when !waitingForRegistration:
                        return;
                    case HttpStatusCode.Conflict:
                        waitingForRegistration = false;
                        break;
                    case HttpStatusCode.NotFound:
                        break;
                    default:
                        throw new HttpRequestException(
                            $"Deletion of test tenant '{tenantId}' returned HTTP {(int)response.StatusCode}.",
                            inner: null,
                            response.StatusCode);
                }

                await Task.Delay(EndpointPollInterval, deadline.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested && deadline.IsCancellationRequested)
        {
            throw new TimeoutException($"Test tenant '{tenantId}' was not deleted in time.", exception);
        }
    }

    private async Task WaitForTenantActiveAsync(
        string tenantId,
        TimeSpan? timeout,
        int logStartIndex,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);

        TimeSpan budget = timeout ?? DefaultTenantActivationTimeout;
        DateTimeOffset deadline = DateTimeOffset.UtcNow.Add(budget);
        HttpStatusCode? lastStatusCode = null;
        TenantStatus? lastTenantStatus = null;
        Exception? lastException = null;

        while (DateTimeOffset.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                using HttpResponseMessage tenantResponse = await MemoriesClient.GetAsync(
                    $"/api/v1/tenants/{tenantId}",
                    cancellationToken).ConfigureAwait(false);
                lastStatusCode = tenantResponse.StatusCode;
                if (tenantResponse.StatusCode == HttpStatusCode.OK)
                {
                    TenantInfo? tenant = await tenantResponse.Content.ReadFromJsonAsync<TenantInfo>(
                        MemoriesJsonContext.Options,
                        cancellationToken).ConfigureAwait(false);
                    lastTenantStatus = tenant?.Status;
                    if (tenant?.Status == TenantStatus.Active)
                    {
                        return;
                    }

                    if (tenant?.Status is TenantStatus.Failed or TenantStatus.CompensationFailed)
                    {
                        throw new InvalidOperationException(
                            $"Tenant '{tenantId}' entered terminal provisioning state {tenant.Status} before becoming Active."
                            + $"{Environment.NewLine}{FormatRecentLogs(_logProvider.GetEntriesSince(logStartIndex), maxLines: 40)}");
                    }
                }
            }
            catch (InvalidOperationException)
            {
                throw;
            }
            catch (Exception ex)
            {
                lastException = ex;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken).ConfigureAwait(false);
        }

        throw new TimeoutException(
            $"Tenant '{tenantId}' did not reach Active state within {budget}. " +
            $"Last status: {lastStatusCode?.ToString() ?? "n/a"}. " +
            $"Last tenant status: {lastTenantStatus?.ToString() ?? "n/a"}. " +
            $"Last error: {FormatException(lastException)}." +
            $"{Environment.NewLine}{FormatRecentLogs(_logProvider.GetEntriesSince(logStartIndex), maxLines: 40)}");
    }

    /// <summary>Changes the fixture-owned Redis Stack resource state in place.</summary>
    /// <param name="running">Whether to start the resource.</param>
    /// <param name="cancellationToken">Cancellation for the resource command and convergence wait.</param>
    internal async Task SetRedisStackRunningAsync(bool running, CancellationToken cancellationToken)
    {
        DistributedApplication app = _app
            ?? throw new InvalidOperationException("The Aspire topology has not been started.");
        const string resource = "memories-vectors";
        using CancellationTokenSource commandCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        commandCts.CancelAfter(ResourceHealthyTimeout);
        await ExecuteResourceCommandAsync(
            app,
            resource,
            running ? KnownResourceCommands.StartCommand : KnownResourceCommands.StopCommand,
            commandCts.Token).ConfigureAwait(false);

        if (running)
        {
            _ = await app.ResourceNotifications.WaitForResourceHealthyAsync(resource, commandCts.Token)
                .ConfigureAwait(false);
            while (true)
            {
                try
                {
                    _ = await RedisConnection.GetDatabase().PingAsync().WaitAsync(commandCts.Token)
                        .ConfigureAwait(false);
                    return;
                }
                catch (Exception ex) when (ex is RedisConnectionException or RedisTimeoutException)
                {
                    await Task.Delay(EndpointPollInterval, commandCts.Token).ConfigureAwait(false);
                }
            }
        }

        _ = await app.ResourceNotifications.WaitForResourceAsync(
            resource, [KnownResourceStates.Exited, KnownResourceStates.Finished], commandCts.Token)
            .ConfigureAwait(false);
    }

    /// <summary>Stops the FalkorDB resource in place through the Aspire resource command service.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when Aspire reports the resource stopped.</returns>
    public async Task StopFalkorDbContainerAsync(CancellationToken cancellationToken = default)
    {
        DistributedApplication app = _app
            ?? throw new InvalidOperationException("The Aspire topology has not been started.");
        using CancellationTokenSource commandCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        commandCts.CancelAfter(ResourceHealthyTimeout);
        bool stopCommandSucceeded = false;

        try
        {
            await ExecuteResourceCommandAsync(
                app,
                "memories-graphs",
                KnownResourceCommands.StopCommand,
                commandCts.Token).ConfigureAwait(false);
            stopCommandSucceeded = true;
            _ = await app.ResourceNotifications
                .WaitForResourceAsync(
                    "memories-graphs",
                    [KnownResourceStates.Exited, KnownResourceStates.Finished],
                    commandCts.Token)
                .ConfigureAwait(false);
        }
        catch (Exception stopException) when (stopCommandSucceeded)
        {
            try
            {
                await RecoverFalkorDbAfterPartialStopAsync(app).ConfigureAwait(false);
            }
            catch (Exception recoveryException)
            {
                throw new AggregateException(
                    "FalkorDB stop convergence failed after Aspire accepted the command, and automatic recovery also failed.",
                    stopException,
                    recoveryException);
            }

            throw;
        }
    }

    /// <summary>Reads the durable tenant registry entry directly through the DAPR state API.</summary>
    /// <param name="tenantId">Tenant identifier.</param>
    /// <param name="cancellationToken">Cooperative cancellation.</param>
    /// <returns>The durable entry, or <see langword="null"/> when absent.</returns>
    public async Task<TenantRegistryEntry?> GetTenantRegistryEntryAsync(
        string tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        HttpClient client = _daprStateClient
            ?? throw new InvalidOperationException("DAPR state client is unavailable before the topology has started.");
        (StoredTenantRegistryEntry? entry, _) = await GetDaprStateAsync<StoredTenantRegistryEntry>(
            client,
            $"tenant-registry-{tenantId}",
            cancellationToken).ConfigureAwait(false);
        return entry is null ? null : PersistenceModelMapper.ToContract(entry);
    }

    /// <summary>Starts the stopped FalkorDB resource in place and waits for backend and API recovery.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes once the resource, connection, and Memories readiness endpoint recover.</returns>
    public async Task StartFalkorDbContainerAsync(CancellationToken cancellationToken = default)
    {
        DistributedApplication app = _app
            ?? throw new InvalidOperationException("The Aspire topology has not been started.");
        using CancellationTokenSource commandCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        commandCts.CancelAfter(ResourceHealthyTimeout);

        await ExecuteResourceCommandAsync(
            app,
            "memories-graphs",
            KnownResourceCommands.StartCommand,
            commandCts.Token).ConfigureAwait(false);
        _ = await app.ResourceNotifications
            .WaitForResourceHealthyAsync("memories-graphs", commandCts.Token)
            .ConfigureAwait(false);

        await WaitForFalkorConnectionAsync(commandCts.Token).ConfigureAwait(false);
        await WaitForEndpointAsync(
            MemoriesClient,
            "/ready",
            [HttpStatusCode.OK],
            ResourceHealthyTimeout,
            EndpointPollInterval,
            _logProvider.Count,
            commandCts.Token).ConfigureAwait(false);
    }

    private async Task RecoverFalkorDbAfterPartialStopAsync(DistributedApplication app)
    {
        using CancellationTokenSource recoveryCts = new(ResourceHealthyTimeout);
        try
        {
            _ = await app.ResourceNotifications
                .WaitForResourceAsync(
                    "memories-graphs",
                    [KnownResourceStates.Exited, KnownResourceStates.Finished],
                    recoveryCts.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (
            app.ResourceNotifications.TryGetCurrentState("memories-graphs", out ResourceEvent? current) &&
            string.Equals(current?.Snapshot.State?.Text, KnownResourceStates.Running, StringComparison.Ordinal))
        {
            using CancellationTokenSource readinessCts = new(ResourceHealthyTimeout);
            _ = await app.ResourceNotifications
                .WaitForResourceHealthyAsync("memories-graphs", readinessCts.Token)
                .ConfigureAwait(false);
            await WaitForFalkorConnectionAsync(readinessCts.Token).ConfigureAwait(false);
            await WaitForEndpointAsync(
                MemoriesClient,
                "/ready",
                [HttpStatusCode.OK],
                ResourceHealthyTimeout,
                EndpointPollInterval,
                _logProvider.Count,
                readinessCts.Token).ConfigureAwait(false);
            return;
        }

        await StartFalkorDbContainerAsync(CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>Stops the Dapr sidecar process for the Memories Server resource.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the sidecar has stopped.</returns>
    public Task StopDaprSidecarAsync(CancellationToken cancellationToken = default)
        => StopProcessListeningOnPortAsync(
            DaprSidecarHttpEndpoint.Port,
            "Memories Server Dapr sidecar",
            cancellationToken);

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        IReadOnlyList<Exception> cleanupFailures = await RunFixtureCleanupAsync(CreateFixtureCleanupActions()).ConfigureAwait(false);
        if (cleanupFailures.Count > 0)
        {
            throw new AggregateException("The Aspire fixture could not release all owned resources.", cleanupFailures);
        }
    }

    private async Task DisposeDaprTraceCaptureAsync()
    {
        if (_daprTraceCapture is { } capture)
        {
            _daprTraceCapture = null;
            await capture.DisposeAsync().ConfigureAwait(false);
        }
    }

    private TActor CreateActorProxy<TActor>(string actorId, string actorType)
        where TActor : IActor
    {
        if (_actorProxyFactory is null || _actorProxyOptions is null)
        {
            throw new InvalidOperationException("Actor proxies are unavailable before the topology has started.");
        }

        return _actorProxyFactory.CreateActorProxy<TActor>(new ActorId(actorId), actorType, _actorProxyOptions);
    }

    private EnvVarScope? CreateDaprConfigOverrideIfNeeded()
    {
        string tempDirectory = Path.Combine(Path.GetTempPath(), "hexalith-memories-dapr", _daprAppId);
        Directory.CreateDirectory(tempDirectory);
        _tempDaprConfigPath = Path.Combine(tempDirectory, "config.yaml");
        string providerSecretEntry = _embeddingProviderSecret is null
            ? string.Empty
            : $"{Environment.NewLine}          - {_embeddingProviderSecret.Name}";
        string baseConfig = $$"""
            apiVersion: dapr.io/v1alpha1
            kind: Configuration
            metadata:
              name: memories-config
            spec:
              features:
                - name: HotReload
                  enabled: false
              secrets:
                scopes:
                  - storeName: secretstore
                    defaultAccess: deny
                    allowedSecrets:
                      - embedding-api-key
                      - llm-secret
                      - {{OpenBaoRuntimeCanarySecretName}}{{providerSecretEntry}}
                  - storeName: access-telemetry-secrets
                    defaultAccess: deny
                    allowedSecrets:
                      - access-telemetry-marker-key
                  - storeName: {{OperatorIdentityArtifactOptions.DefaultSecretStoreName}}
                    defaultAccess: deny
                    allowedSecrets:
                      - {{OperatorIdentityArtifactOptions.DefaultArtifactSecretKey}}
            """;
        File.WriteAllText(_tempDaprConfigPath, baseConfig);

        if (_daprTraceCapture is { } capture)
        {
            _daprTraceConfigs = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["memories-mcp"] = WriteTraceConfig("config-mcp.yaml", capture.McpExportEndpoint),
                [_daprAppId] = WriteTraceConfig("config-server.yaml", capture.ServerExportEndpoint),
            };
        }

        return EnvVarScope.Set("MEMORIES_DAPR_CONFIG_PATH", _tempDaprConfigPath);

        string WriteTraceConfig(string fileName, Uri endpoint)
        {
            string path = Path.Combine(tempDirectory, fileName);
            // The probe supplies a sampled parent. Keep the fixture's existing Dapr sampler defaults.
            File.WriteAllText(path, baseConfig + Environment.NewLine + $$"""
              tracing:
                zipkin:
                  endpointAddress: "{{endpoint}}"
            """);
            return path;
        }
    }

    /// <summary>Writes the fixture operator artifact and its isolated Dapr component manifest.</summary>
    /// <param name="tempDirectory">The fixture-owned temporary directory.</param>
    /// <param name="daprAppId">The sole sidecar app ID permitted to use the component.</param>
    /// <param name="publishedAtUtc">The publication time of the fixture artifact.</param>
    /// <returns>The component manifest path for the Memories sidecar.</returns>
    internal static string WriteOperatorSecretsComponent(
        string tempDirectory,
        string daprAppId,
        DateTimeOffset publishedAtUtc,
        IReadOnlyList<OperatorWorkloadEntry>? trustedWorkloads = null,
        IReadOnlyList<PubSubChannelRouteEntry>? channelRoutes = null)
    {
        string componentDirectory = Path.Combine(tempDirectory, "operator-secrets-component");
        OpenBaoProtectedFileSystem.CreateDirectory(componentDirectory);

        var artifact = new OperatorIdentityArtifact(
            OperatorIdentityArtifact.SupportedSchemaVersion,
            Revision: 1,
            OperatorIdentityArtifact.RequiredRevocationMaxAgeSeconds,
            publishedAtUtc,
            publishedAtUtc.AddDays(1),
            new OperatorPrincipalIdentity(ServerDevIssuer, "integration-test-artifact-writer"),
            new OperatorArtifactReviewRecord("34.44", "integration-tests", publishedAtUtc, "Provision integration-test tenants."),
            Workloads:
            [
                new OperatorWorkloadEntry(ProvisioningGrantAppId, "system:integration-grant-workload", false, []),
                .. trustedWorkloads ?? [],
            ],
            HumanOperators:
            [
                new OperatorHumanPrincipalEntry(
                    ServerDevIssuer,
                    ProvisioningOperatorSubject,
                    OperatorIdentityArtifact.CanonicalSystemPrincipalPrefix + ProvisioningOperatorSubject,
                    OperatorScoped: true,
                    [OperatorLifecycleOperation.TenantProvisioning]),
                new OperatorHumanPrincipalEntry(
                    ServerDevIssuer,
                    LifecycleOperatorSubject,
                    OperatorIdentityArtifact.CanonicalSystemPrincipalPrefix + LifecycleOperatorSubject,
                    OperatorScoped: true,
                    [OperatorLifecycleOperation.TenantDeletion, OperatorLifecycleOperation.TenantVerification]),
                new OperatorHumanPrincipalEntry(
                    ServerDevIssuer,
                    GrantOperatorSubject,
                    OperatorIdentityArtifact.CanonicalSystemPrincipalPrefix + GrantOperatorSubject,
                    OperatorScoped: true,
                    [OperatorLifecycleOperation.GrantAmendment]),
            ],
            ChannelRoutes: channelRoutes ?? []);
        string secretPath = Path.GetFullPath(Path.Combine(tempDirectory, "operator-secrets.json"));
        OpenBaoProtectedFileSystem.WriteAllTextAtomically(
            secretPath,
            JsonSerializer.Serialize(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(artifact),
            }));

        string componentPath = Path.Combine(componentDirectory, "operator-secrets.yaml");
        OpenBaoProtectedFileSystem.WriteAllTextAtomically(componentPath, $$"""
            apiVersion: dapr.io/v1alpha1
            kind: Component
            metadata:
              name: {{OperatorIdentityArtifactOptions.DefaultSecretStoreName}}
            spec:
              type: {{OperatorSecretStoreType}}
              version: v1
              metadata:
                - name: secretsFile
                  value: {{JsonSerializer.Serialize(secretPath)}}
            scopes:
              - {{JsonSerializer.Serialize(daprAppId)}}
            """);
        return componentPath;
    }

    private void DeleteTempDaprConfig()
    {
        DeleteFixtureOwnedTempDaprDirectory(_tempDaprConfigPath, _daprAppId);
        _tempDaprConfigPath = null;
        _daprTraceConfigs = null;
    }

    /// <summary>
    /// Removes the fixture-owned <c>%TEMP%/hexalith-memories-dapr/{daprAppId}</c> directory
    /// (containing <c>config.yaml</c> plus any AppHost-generated component yamls). The caller's
    /// <paramref name="fixtureAppId"/> must match the leaf directory name; otherwise the directory
    /// is left in place. The shared parent <c>%TEMP%/hexalith-memories-dapr</c> is never deleted.
    /// </summary>
    /// <param name="configFilePath">Path to <c>config.yaml</c>, or <c>null</c> if it was never set.</param>
    /// <param name="fixtureAppId">The fixture-owned DAPR app id used as the leaf directory name.</param>
    internal static void DeleteFixtureOwnedTempDaprDirectory(string? configFilePath, string? fixtureAppId)
    {
        if (string.IsNullOrEmpty(configFilePath))
        {
            return;
        }

        string? parentDir = Path.GetDirectoryName(configFilePath);
        if (string.IsNullOrEmpty(parentDir) || string.IsNullOrEmpty(fixtureAppId))
        {
            return;
        }

        // Anchor cleanup to the fixture-owned leaf so a misconfigured caller cannot accidentally
        // delete the shared %TEMP%/hexalith-memories-dapr root or anything outside its own dir.
        if (!string.Equals(Path.GetFileName(parentDir), fixtureAppId, StringComparison.Ordinal))
        {
            return;
        }

        string expectedParentDir = Path.Combine(Path.GetTempPath(), "hexalith-memories-dapr", fixtureAppId);
        if (!string.Equals(
            Path.GetFullPath(parentDir),
            Path.GetFullPath(expectedParentDir),
            StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (File.Exists(configFilePath))
        {
            try
            {
                File.Delete(configFilePath);
            }
            catch (IOException)
            {
                // Best-effort cleanup; another process may still hold a handle to config.yaml.
            }
            catch (UnauthorizedAccessException)
            {
                // Same rationale as IOException.
            }
        }

        if (!Directory.Exists(parentDir))
        {
            return;
        }

        try
        {
            Directory.Delete(parentDir, recursive: true);
        }
        catch (IOException)
        {
            // AppHost-generated component yamls may briefly be locked during teardown. The temp
            // root is already namespaced per-fixture, so leftovers do not leak across fixtures.
        }
        catch (UnauthorizedAccessException)
        {
            // Same rationale as IOException.
        }
    }

    /// <summary>Selects the fixture's intended symmetric authentication mode without weakening SDK validation.</summary>
    internal static void ConfigureGatewayTestAuthentication(IResource gateway)
    {
        gateway.Annotations.Add(new EnvironmentCallbackAnnotation(context =>
        {
            context.EnvironmentVariables["Authentication__JwtBearer__Authority"] = string.Empty;
            context.EnvironmentVariables["Authentication__JwtBearer__SigningKey"] = ServerDevSigningKey;
            SetSingleSymmetricAlgorithm(context.EnvironmentVariables, "Authentication__JwtBearer__AllowedAlgorithms");
            context.EnvironmentVariables["Authentication__JwtBearer__Issuer"] = ServerDevIssuer;
            context.EnvironmentVariables["Authentication__JwtBearer__Audience"] = ServerDevAudience;
            context.EnvironmentVariables["Authentication__JwtBearer__RequireHttpsMetadata"] = "false";
        }));
    }

    internal static void SetSingleSymmetricAlgorithm(IDictionary<string, object> environment, string keyPrefix)
    {
        foreach (string key in environment.Keys
            .Where(existing => existing.Equals(keyPrefix, StringComparison.OrdinalIgnoreCase)
                || existing.StartsWith(keyPrefix + "__", StringComparison.OrdinalIgnoreCase))
            .ToArray())
        {
            _ = environment.Remove(key);
        }

        environment[keyPrefix + "__0"] = "HS256";
    }

    /// <summary>Allocates fixture-owned sidecar listeners without opening default-port proxies before daprd starts.</summary>
    /// <param name="resources">Resources in the fixture's application model.</param>
    /// <param name="traceConfigs">Optional Dapr config overrides keyed by the exporting application ID.</param>
    internal static void ConfigureOwnedDaprPorts(IEnumerable<IResource> resources, IReadOnlyDictionary<string, string>? traceConfigs = null)
    {
        foreach (IResource resource in resources.OfType<IDaprSidecarResource>())
        {
            foreach (DaprSidecarOptionsAnnotation annotation in resource.Annotations.OfType<DaprSidecarOptionsAnnotation>().ToArray())
            {
                DaprSidecarOptions options = annotation.Options;
                string? config = options.AppId is { } appId && traceConfigs?.TryGetValue(appId, out string? traceConfig) == true
                    ? traceConfig
                    : options.Config;
                resource.Annotations.Remove(annotation);
                resource.Annotations.Add(annotation with
                {
                    Options = options with { DaprHttpPort = null, DaprGrpcPort = null, MetricsPort = null, Config = config },
                });
            }
        }
    }

    /// <summary>Allocates direct, distinct host ports for the fixture-owned Redis, FalkorDB, and OpenBao containers.</summary>
    /// <param name="resources">The test application model before endpoint allocation.</param>
    internal static void ConfigureOwnedBackendPorts(IEnumerable<IResource> resources)
    {
        Configure("memories-vectors", "redis");
        Configure("memories-graphs", "falkordb");
        Configure("openbao", "http");

        void Configure(string resourceName, string endpointName)
        {
            ContainerResource resource = resources.OfType<ContainerResource>()
                .Single(resource => resource.Name == resourceName);
            EndpointAnnotation endpoint = resource.Annotations.OfType<EndpointAnnotation>()
                .Single(endpoint => endpoint.Name == endpointName);
            // A direct Docker binding avoids a DCP proxy accepting TCP before its replacement route works.
            // Port zero requests a distinct allocated host port while retaining the container target.
            endpoint.IsExplicitlyProxied = false;
            endpoint.Port = 0;
        }
    }

    private static bool AdmissionProfileRequested
        => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MEMORIES_ADMISSION_PACKET_PATH"));

    private async Task StartTopologyAsync(CancellationToken cancellationToken)
    {
        int logStartIndex = _logProvider.Count;
        var logProvider = new TestLogProvider(logStartIndex);
        _logProvider = logProvider;
        _topologyLogStartIndex = logStartIndex;

        _builder = await DistributedApplicationTestingBuilder
            .CreateAsync<Projects.Hexalith_Memories_AppHost>(
                [],
                (_, settings) =>
                {
                    var initialConfiguration = new ConfigurationManager();
                    initialConfiguration.AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        ["Parameters:openbao-runtime-seeds"] = _openBaoRuntimeSeedJson,
                        [DaprApiTokenConfiguration.ScopedModeKey] = _daprTokenMode,
                        [DaprApiTokenConfiguration.ScopedDaprTokenKey] = DaprApiToken,
                        [DaprApiTokenConfiguration.ScopedAppTokenKey] = AppApiToken,
                    });
                    if (_trustedAdmissionConfiguration is not null)
                    {
                        initialConfiguration.AddInMemoryCollection(_trustedAdmissionConfiguration);
                    }

                    settings.Configuration = initialConfiguration;
                },
                cancellationToken)
            .ConfigureAwait(false);
        IResource gateway = _builder.Resources.Single(resource => resource.Name == "eventstore");
        ConfigureGatewayTestAuthentication(gateway);
        IResource memories = _builder.Resources.Single(resource => resource.Name == "memories");
        var ring = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(_tempDaprConfigPath)!, "workflow-keys"));
        WorkflowKeys = DataProtectionProvider.Create(ring, options => options.SetApplicationName("Hexalith.Memories.Server"));
        // Pre-provision one test key. The Server consumes the ring read-only.
        _ = WorkflowKeys.CreateProtector("fixture-initialization").Protect("ready");
        string operatorSecretsPath = WriteOperatorSecretsComponent(
            Path.GetDirectoryName(_tempDaprConfigPath)!,
            _daprAppId,
            DateTimeOffset.UtcNow,
            _enableTrustedAdmission
                ? [
                    new OperatorWorkloadEntry(TrustedCallerAppId, "system:fixture-case-reader", false, []),
                    new OperatorWorkloadEntry(_daprAppId, WorkerPrincipal, true,
                        [OperatorLifecycleOperation.TenantVerification]),
                ]
                : null,
            _enrollPubSub ? [new(PubSubComponent, PubSubTopic, TrustedCallerAppId, PubSubTenant)] : null);
        if (_enableTrustedAdmission)
        {
            ConfigureTrustedAdmissionGateway(gateway, memories);
        }
        IDaprSidecarResource serverSidecar = memories.Annotations.OfType<DaprSidecarAnnotation>().Single().Sidecar;
        IResourceBuilder<IDaprSidecarResource> sidecarBuilder = _builder.CreateResourceBuilder(serverSidecar);
        IResourceBuilder<IDaprComponentResource> operatorSecrets = sidecarBuilder.ApplicationBuilder.AddDaprComponent(
            OperatorIdentityArtifactOptions.DefaultSecretStoreName,
            OperatorSecretStoreType,
            new DaprComponentOptions { LocalPath = operatorSecretsPath });
        _ = sidecarBuilder.WithReference(operatorSecrets);

        memories.Annotations.Add(new EnvironmentCallbackAnnotation(context =>
        {
            // This topology owns a fresh Redis volume. Retain the same issuance evidence across worker restarts.
            context.EnvironmentVariables["DataProtection__SharedKeyRingPath"] = ring.FullName;
            context.EnvironmentVariables["Ingestion__OwnershipGeneration"] = _ownershipGeneration;
            context.EnvironmentVariables["Ingestion__OwnershipWriterExclusionEvidenceId"] = _redisVolumeName;
            context.EnvironmentVariables["Ingestion__UrlFetcher__AllowPrivateHosts"] = _allowPrivateHosts ? "true" : "false";
            context.EnvironmentVariables["Logging__LogLevel__System.Net.Http.HttpClient"] = "Warning";
            context.EnvironmentVariables["Logging__LogLevel__Polly"] = "Warning";
            if (AdmissionProfileRequested)
            {
                context.EnvironmentVariables["Memories__Testing__TraceWorkAdmissionReference"] = "true";
                context.EnvironmentVariables["InboundRateLimiting__PermitLimit"] =
                    AdmissionBenchmarkInboundPermits.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            if (_googleHttpEndpoint is not null)
            {
                context.EnvironmentVariables["EmbeddingProviders__Google__ApiBaseUrl"] = _googleHttpEndpoint.ToString();
            }
        }));
        ConfigureOwnedDaprPorts(_builder.Resources, _daprTraceConfigs);
        ConfigureOwnedBackendPorts(_builder.Resources);
        UseTrustedFixtureRedisPort(_builder.Resources);
        ParameterResource accessSeedParameter = _builder.Resources
            .OfType<ParameterResource>()
            .Single(resource => resource.Name == "openbao-access-telemetry-seeds");
        ParameterResource runtimeSeedParameter = _builder.Resources
            .OfType<ParameterResource>()
            .Single(resource => resource.Name == "openbao-runtime-seeds");
        string resolvedRuntimeSeedJson = await runtimeSeedParameter.GetValueAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The protected runtime test seed is unavailable.");
        if (!CryptographicOperations.FixedTimeEquals(
            FingerprintBytes(resolvedRuntimeSeedJson),
            FingerprintBytes(_openBaoRuntimeSeedJson)))
        {
            throw new InvalidOperationException("The protected runtime test seed was not bound before AppHost composition.");
        }

        string accessSeedJson = await accessSeedParameter.GetValueAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The protected access-telemetry test seed is unavailable.");
        CaptureAccessTelemetrySeedEvidence(accessSeedJson);

        _ = _builder.Services.AddLogging(logging =>
        {
            _ = logging.SetMinimumLevel(LogLevel.Warning);
            _ = logging.AddFilter((category, level) =>
            {
                if (IsMemoriesServerCategory(category)
                    || (_enableTrustedAdmission && category is "Hexalith.Memories.AppHost.Resources.eventstore"
                        or "Hexalith.Memories.AppHost.Resources.eventstore-dapr-cli"))
                {
                    return level >= LogLevel.Information;
                }

                if (category?.StartsWith("Aspire.", StringComparison.Ordinal) == true)
                {
                    return level >= LogLevel.Warning;
                }

                return level >= LogLevel.Warning;
            });
            _ = logging.AddProvider(logProvider);
        });

        _app = await _builder.BuildAsync().ConfigureAwait(false);
        await _app.StartAsync(cancellationToken).ConfigureAwait(false);
        OpenBaoEndpoint = _app.GetEndpoint("openbao", "http");

        _ = await _app.ResourceNotifications
            .WaitForResourceHealthyAsync("memories", cancellationToken)
            .WaitAsync(ResourceHealthyTimeout, cancellationToken)
            .ConfigureAwait(false);

        if (_enableTrustedAdmission)
        {
            using HttpClient readiness = _app.CreateHttpClient("eventstore");
            // The host can still be building when the other resources become healthy.
            // Wait for liveness before starting the writer-protocol activation deadline.
            await WaitForEndpointAsync(
                readiness, "/alive", [HttpStatusCode.OK], EndpointReadyTimeout, EndpointPollInterval,
                logStartIndex, cancellationToken).ConfigureAwait(false);
            await ActivateTrustedFixtureWriterProtocolAsync(readiness, cancellationToken).ConfigureAwait(false);
            await WaitForEndpointAsync(
                readiness, "/ready", [HttpStatusCode.OK], EndpointReadyTimeout, EndpointPollInterval,
                logStartIndex, cancellationToken).ConfigureAwait(false);
        }

        if (_enrollPubSub && _trustedCallerEndpoint is null)
        {
            await StartPubSubCallersAsync(cancellationToken).ConfigureAwait(false);
        }

        if (_beforeClientSetup is not null)
        {
            await _beforeClientSetup(_app, cancellationToken).ConfigureAwait(false);
        }

        // Reuse Aspire's endpoint resolution and attach the server-realm bearer per request.
        // Provisioning uses the fixture operator, and tenant-scoped calls use the matching tenant claim.
        Uri memoriesBaseAddress;
        using (HttpClient endpointProbe = _app.CreateHttpClient("memories"))
        {
            memoriesBaseAddress = endpointProbe.BaseAddress
                ?? throw new InvalidOperationException("The 'memories' resource did not expose an HTTP endpoint.");
        }

        MemoriesClient = new HttpClient(new ServerBearerAuthHandler(new HttpClientHandler { AllowAutoRedirect = false }))
        {
            BaseAddress = memoriesBaseAddress,
            Timeout = TimeSpan.FromSeconds(60),
        };
        // The fixture calls the application port directly. In token mode, present the same
        // application token that daprd would attach when forwarding a request to the app.
        if (AppApiToken is not null)
        {
            MemoriesClient.DefaultRequestHeaders.Add("dapr-api-token", _trustedReceiverToken ?? AppApiToken);
        }

        // The AppHost resource-health wait above is the backend readiness gate. Use the liveness
        // endpoint here so a slow aggregate health check cannot fail fixture initialization for
        // unrelated API tests.
        await WaitForEndpointAsync(
            MemoriesClient,
            "/alive",
            [HttpStatusCode.OK],
            EndpointReadyTimeout,
            EndpointPollInterval,
            logStartIndex,
            cancellationToken).ConfigureAwait(false);

        // Story 10.1 — wait for the MCP service and expose its endpoint + client. The upstream
        // Memories Server checks remain covered by MCP API tests; fixture startup only needs the
        // MCP HTTP surface and sidecar to be reachable.
        _ = await _app.ResourceNotifications
            .WaitForResourceHealthyAsync("memories-mcp", cancellationToken)
            .WaitAsync(ResourceHealthyTimeout, cancellationToken)
            .ConfigureAwait(false);

        McpEndpoint = _app.GetEndpoint("memories-mcp", "http");
        McpClient = AppApiToken is null
            ? _app.CreateHttpClient("memories-mcp")
            : CreateDirectApplicationClient(McpEndpoint);
        McpClient.Timeout = TimeSpan.FromSeconds(60);

        await WaitForEndpointAsync(
            McpClient,
            "/alive",
            [HttpStatusCode.OK],
            EndpointReadyTimeout,
            EndpointPollInterval,
            logStartIndex,
            cancellationToken).ConfigureAwait(false);

        Uri daprSidecarHttpEndpoint = await WaitForDaprSidecarHttpEndpointAsync(
            "memories-dapr-cli",
            () => _logProvider.GetEntriesSince(logStartIndex),
            EndpointReadyTimeout,
            EndpointPollInterval,
            cancellationToken).ConfigureAwait(false);
        ReconnectPrimaryDaprClients(daprSidecarHttpEndpoint);

        // Clock and lifecycle sidecars WaitFor(openBao) and can start minutes after the Server
        // sidecar. Later tests that probe them must not race a post-restart HTTP listen.
        string[] auxiliarySidecarResourceNames =
        [
            "memories-access-telemetry-clock-dapr-cli",
            "memories-access-telemetry-dapr-cli",
        ];
        foreach (string sidecarResourceName in auxiliarySidecarResourceNames)
        {
            _ = await WaitForDaprSidecarHttpEndpointAsync(
                sidecarResourceName,
                () => _logProvider.GetEntriesSince(logStartIndex),
                EndpointReadyTimeout,
                EndpointPollInterval,
                cancellationToken).ConfigureAwait(false);
        }

        Uri redisEndpoint = _app.GetEndpoint("memories-vectors", "redis");
        Uri falkorEndpoint = _app.GetEndpoint("memories-graphs", "falkordb");

        RedisConnection = await ConnectionMultiplexer.ConnectAsync(redisEndpoint.Authority).ConfigureAwait(false);
        // Complete case discovery requires the server to reject timed-out queries instead of returning partial pages.
        await RedisConnection.GetDatabase().ExecuteAsync("FT.CONFIG", "SET", "ON_TIMEOUT", "FAIL").ConfigureAwait(false);
        FalkorDbConnection = await ConnectionMultiplexer.ConnectAsync(falkorEndpoint.Authority).ConfigureAwait(false);

        await WaitForEndpointAsync(
            MemoriesClient,
            "/api/v1/tenants",
            [HttpStatusCode.OK],
            EndpointReadyTimeout,
            EndpointPollInterval,
            logStartIndex,
            cancellationToken).ConfigureAwait(false);
        if (!await CanReadOpenBaoRuntimeCanaryAsync().ConfigureAwait(false) ||
            !await CanReadOpenBaoAccessMarkerAsync().ConfigureAwait(false))
        {
            throw new InvalidOperationException(
                "The initial authenticated query boundary was reached before both scoped OpenBao reads succeeded.");
        }

        if (OpenBaoColdStartDuration == default)
        {
            OpenBaoColdStartDuration = DateTimeOffset.UtcNow - GetOpenBaoContainersRunningBoundary(_app);
        }
    }

    /// <summary>
    /// Accepts the Aspire resource-log category for the Memories Server resource. The Aspire runtime prefixes
    /// category names with either the resource id ("memories") or the AppHost resource-log
    /// category prefix ("Hexalith.Memories.AppHost.Resources.memories"), followed by either
    /// the end of the category or a "-" / "." separator (for related sub-resources such as
    /// "memories-dapr-cli"). A raw substring <c>Contains</c> match is too broad — any unrelated
    /// future test-runner category that happens to embed "memories" would be elevated above the
    /// Warning floor and add noise to the captured stream.
    /// </summary>
    /// <param name="category">The logger category name as provided by the logging pipeline.</param>
    /// <returns><c>true</c> when the category identifies the Memories Server resource or one of its sub-resources.</returns>
    private static bool IsMemoriesServerCategory(string? category)
    {
        if (string.IsNullOrEmpty(category))
        {
            return false;
        }

        const string resourceId = "memories";
        const string aspireResourceMarker = ".Resources." + resourceId;
        // Anchor the resource match to two well-known shapes so an unrelated category like
        // `Foo.Bar.SomeResource.memories` cannot collide with the real resource:
        //   1. Direct resource category: `memories[.|-]<sub>` (or exact match).
        //   2. AppHost resource category: `<assembly>.Resources.memories[.|-]<sub>`.
        int resourceIndex;
        if (category.StartsWith(resourceId, StringComparison.OrdinalIgnoreCase))
        {
            resourceIndex = 0;
        }
        else
        {
            resourceIndex = category.IndexOf(aspireResourceMarker, StringComparison.OrdinalIgnoreCase);
        }

        if (resourceIndex < 0)
        {
            return false;
        }

        int suffixStart = resourceIndex == 0
            ? resourceId.Length
            : resourceIndex + aspireResourceMarker.Length;

        if (category.Length == suffixStart)
        {
            return true;
        }

        char next = category[suffixStart];
        return next is '-' or '.';
    }

    /// <summary>Resolves the direct daprd HTTP endpoint for one exact named Dapr CLI resource.</summary>
    /// <param name="sidecarResourceName">The exact Aspire Dapr CLI resource name.</param>
    /// <param name="entries">Captured Aspire log entries for the current topology generation.</param>
    /// <returns>An IPv4-loopback URI for the latest valid daprd HTTP listening port.</returns>
    internal static Uri ResolveDaprSidecarHttpEndpoint(
        string sidecarResourceName,
        IReadOnlyList<CapturedLogEntry> entries)
        => FindDaprSidecarHttpListener(sidecarResourceName, entries)?.Endpoint
            ?? throw new InvalidOperationException(
                $"Could not determine the direct daprd HTTP endpoint for exact sidecar resource '{sidecarResourceName}' " +
                "from captured Aspire logs. Ensure the resource emitted a valid HTTP listening port.");

    /// <summary>Finds the latest exact listener in the supplied log window.</summary>
    /// <param name="sidecarResourceName">The exact Aspire Dapr CLI resource name.</param>
    /// <param name="entries">The captured log entries for the window to search.</param>
    /// <returns>The direct endpoint and its index in <paramref name="entries"/>, if found.</returns>
    internal static (Uri Endpoint, int Index)? FindDaprSidecarHttpListener(
        string sidecarResourceName,
        IReadOnlyList<CapturedLogEntry> entries)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sidecarResourceName);
        ArgumentNullException.ThrowIfNull(entries);
        if (!sidecarResourceName.EndsWith("-dapr-cli", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "The sidecar resource name must identify an exact Dapr CLI resource.",
                nameof(sidecarResourceName));
        }

        for (int i = entries.Count - 1; i >= 0; i--)
        {
            CapturedLogEntry entry = entries[i];
            if (!IsExactDaprSidecarLogCategory(entry.Category, sidecarResourceName))
            {
                continue;
            }

            Match match = DaprHttpPortRegex.Match(entry.Message);
            if (match.Success &&
                int.TryParse(match.Groups["port"].Value, out int port) &&
                port is > 0 and <= 65535)
            {
                return (new Uri($"http://127.0.0.1:{port}"), i);
            }
        }

        return null;
    }

    /// <summary>Waits within a bounded budget for one exact sidecar's direct daprd endpoint evidence.</summary>
    /// <param name="sidecarResourceName">The exact Aspire Dapr CLI resource name.</param>
    /// <param name="getEntries">Gets a fresh captured-log snapshot for each attempt.</param>
    /// <param name="timeout">The overall endpoint-resolution budget.</param>
    /// <param name="pollInterval">The delay between missing-evidence attempts.</param>
    /// <param name="cancellationToken">Cooperative cancellation.</param>
    /// <returns>The resolved IPv4-loopback daprd endpoint.</returns>
    internal static async Task<Uri> WaitForDaprSidecarHttpEndpointAsync(
        string sidecarResourceName,
        Func<IReadOnlyList<CapturedLogEntry>> getEntries,
        TimeSpan timeout,
        TimeSpan pollInterval,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sidecarResourceName);
        ArgumentNullException.ThrowIfNull(getEntries);
        if (timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), "The endpoint-resolution timeout must be positive.");
        }

        if (pollInterval < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(pollInterval), "The endpoint-resolution poll interval cannot be negative.");
        }

        DateTimeOffset deadline = DateTimeOffset.UtcNow.Add(timeout);
        InvalidOperationException? lastException = null;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return ResolveDaprSidecarHttpEndpoint(sidecarResourceName, getEntries());
            }
            catch (InvalidOperationException exception)
            {
                lastException = exception;
            }

            TimeSpan remaining = deadline - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                break;
            }

            TimeSpan delay = pollInterval < remaining ? pollInterval : remaining;
            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
        }

        throw new TimeoutException(
            $"Could not determine the direct daprd HTTP endpoint for exact sidecar resource '{sidecarResourceName}' " +
            $"within {timeout}. Last error: {FormatException(lastException)}.",
            lastException);
    }

    /// <summary>Checks whether a logger category belongs to one exact Dapr CLI resource.</summary>
    /// <param name="category">The logger category emitted by Aspire.</param>
    /// <param name="sidecarResourceName">The exact Aspire Dapr CLI resource name.</param>
    /// <returns><see langword="true"/> for the exact resource or one of its dot-delimited streams.</returns>
    internal static bool IsExactDaprSidecarLogCategory(string? category, string sidecarResourceName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sidecarResourceName);
        if (string.IsNullOrEmpty(category))
        {
            return false;
        }

        if (string.Equals(category, sidecarResourceName, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (category.StartsWith(sidecarResourceName, StringComparison.OrdinalIgnoreCase) &&
            category.Length > sidecarResourceName.Length &&
            category[sidecarResourceName.Length] == '.')
        {
            return true;
        }

        string resourceMarker = ".Resources." + sidecarResourceName;
        int resourceIndex = category.IndexOf(resourceMarker, StringComparison.OrdinalIgnoreCase);
        if (resourceIndex < 0)
        {
            return false;
        }

        int suffixStart = resourceIndex + resourceMarker.Length;
        return category.Length == suffixStart || category[suffixStart] == '.';
    }

    private static async Task SaveDaprStateAsync<T>(
        HttpClient client,
        string key,
        T value,
        CancellationToken cancellationToken,
        string? etag = null)
    {
        using MemoryStream stream = new();
        await using (Utf8JsonWriter writer = new(stream))
        {
            writer.WriteStartArray();
            writer.WriteStartObject();
            writer.WriteString("key", key);
            if (etag is not null)
            {
                writer.WriteString("etag", etag);
            }

            writer.WriteStartObject("options");
            writer.WriteString("concurrency", "first-write");
            writer.WriteEndObject();
            writer.WritePropertyName("value");
            JsonSerializer.Serialize(writer, value, MemoriesJsonContext.Options);
            writer.WriteEndObject();
            writer.WriteEndArray();
        }

        using ByteArrayContent content = new(stream.ToArray());
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
        using HttpResponseMessage response = await client.PostAsync(
            $"/v1.0/state/{StateStoreName}",
            content,
            cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    private static async Task<(T? Value, string? ETag)> GetDaprStateAsync<T>(
        HttpClient client,
        string key,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await client.GetAsync(
            $"/v1.0/state/{StateStoreName}/{Uri.EscapeDataString(key)}",
            cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NoContent || response.StatusCode == HttpStatusCode.NotFound)
        {
            return (default, null);
        }

        response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        string? etag = response.Headers.TryGetValues("ETag", out IEnumerable<string>? values)
            ? values.Single().Trim('"')
            : null;
        return (string.IsNullOrWhiteSpace(json) ? default : JsonSerializer.Deserialize<T>(json, MemoriesJsonContext.Options), etag);
    }

    private async Task DisposeTopologyAsync(CancellationToken cancellationToken)
    {
        if (MemoriesClient is not null)
        {
            MemoriesClient.Dispose();
            MemoriesClient = null!;
        }

        if (RedisConnection is not null)
        {
            await RedisConnection.CloseAsync().ConfigureAwait(false);
            RedisConnection.Dispose();
            RedisConnection = null!;
        }

        if (FalkorDbConnection is not null)
        {
            await FalkorDbConnection.CloseAsync().ConfigureAwait(false);
            FalkorDbConnection.Dispose();
            FalkorDbConnection = null!;
        }

        _daprStateClient?.Dispose();
        _daprStateClient = null;

        cancellationToken.ThrowIfCancellationRequested();

        if (_app is not null)
        {
            DistributedApplication ownedApplication = _app;
            _app = null;
            try
            {
                // Dispose releases host services; Stop runs the owned resource shutdown lifecycle.
                // A replacement CLI must not enumerate sidecars still attached to disposed proxies.
                await ownedApplication.StopAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                await ownedApplication.DisposeAsync().ConfigureAwait(false);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (_builder is not null)
        {
            await _builder.DisposeAsync().ConfigureAwait(false);
            _builder = null;
        }

        _actorProxyFactory = null;
        _actorProxyOptions = null;
        _actorHttpMessageHandler?.Dispose();
        _actorHttpMessageHandler = null;
    }

    private static async Task StopProcessListeningOnPortAsync(
        int port,
        string description,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(port);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        int processId = OperatingSystem.IsWindows()
            ? await FindWindowsListeningProcessIdAsync(port, cancellationToken).ConfigureAwait(false)
            : await FindUnixListeningProcessIdAsync(port, cancellationToken).ConfigureAwait(false);

        if (processId <= 0)
        {
            throw new InvalidOperationException(
                $"Could not find the {description} process listening on port {port}.");
        }

        using Process process = Process.GetProcessById(processId);
        process.Kill(entireProcessTree: false);
        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                    // The process exited between the state check and Kill.
                }
            }

            try
            {
                await process.WaitForExitAsync(CancellationToken.None)
                    .WaitAsync(TimeSpan.FromSeconds(5))
                    .ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                // Preserve the caller's cancellation; teardown diagnostics identify the command.
            }

            throw;
        }
    }

    private static async Task ExecuteResourceCommandAsync(
        DistributedApplication app,
        string resourceName,
        string commandName,
        CancellationToken cancellationToken)
    {
        ExecuteCommandResult result = await app.ResourceCommands
            .ExecuteCommandAsync(resourceName, commandName, cancellationToken)
            .ConfigureAwait(false);
        if (!result.Success)
        {
            throw new InvalidOperationException(
                $"Aspire command '{commandName}' failed for resource '{resourceName}': " +
                (result.Message ?? "no command detail was returned"));
        }
    }

    private async Task WaitForFalkorConnectionAsync(CancellationToken cancellationToken)
    {
        Exception? lastException = null;
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                _ = await FalkorDbConnection.GetDatabase().PingAsync().ConfigureAwait(false);
                return;
            }
            catch (Exception ex) when (ex is RedisConnectionException or RedisTimeoutException)
            {
                lastException = ex;
            }

            await Task.Delay(EndpointPollInterval, cancellationToken).ConfigureAwait(false);
        }

        throw new TimeoutException(
            $"FalkorDB connection did not recover before the resource-command deadline. Last error: {FormatException(lastException)}.");
    }

    private static async Task<int> FindWindowsListeningProcessIdAsync(int port, CancellationToken cancellationToken)
    {
        string output = await RunProcessCommandAsync("netstat", "-ano -p tcp", cancellationToken).ConfigureAwait(false);

        foreach (string line in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length < 5 || !parts[0].Equals("TCP", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!parts[1].EndsWith($":{port}", StringComparison.Ordinal) ||
                !parts[3].Equals("LISTENING", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (int.TryParse(parts[4], out int processId))
            {
                return processId;
            }
        }

        return 0;
    }

    private static async Task<int> FindUnixListeningProcessIdAsync(int port, CancellationToken cancellationToken)
    {
        string output = await RunProcessCommandAsync(
            "/bin/sh",
            $"-c \"lsof -ti tcp:{port} -sTCP:LISTEN\"",
            cancellationToken).ConfigureAwait(false);

        string firstLine = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault() ?? string.Empty;

        return int.TryParse(firstLine, out int processId) ? processId : 0;
    }

    /// <summary>Runs a command and returns its trimmed standard output when successful.</summary>
    /// <param name="fileName">Executable to start.</param>
    /// <param name="arguments">Command-line arguments.</param>
    /// <param name="cancellationToken">Cancellation token for waiting on the command.</param>
    /// <returns>The command's trimmed standard output.</returns>
    internal static async Task<string> RunProcessCommandAsync(
        string fileName,
        string arguments,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using Process process = new();
        process.StartInfo.FileName = fileName;
        process.StartInfo.Arguments = arguments;
        process.StartInfo.RedirectStandardOutput = true;
        process.StartInfo.RedirectStandardError = true;
        process.StartInfo.UseShellExecute = false;
        process.StartInfo.CreateNoWindow = true;

        if (!process.Start())
        {
            throw new InvalidOperationException($"Failed to start '{fileName} {arguments}'.");
        }

        Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
        Task<string> stderrTask = process.StandardError.ReadToEndAsync();

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException) when (process.HasExited)
            {
                // The command exited before termination was needed.
            }

            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            await Task.WhenAll(stdoutTask, stderrTask).ConfigureAwait(false);
            throw;
        }

        string stdout = (await stdoutTask.ConfigureAwait(false)).Trim();
        string stderr = (await stderrTask.ConfigureAwait(false)).Trim();

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"{fileName} {arguments} failed with exit code {process.ExitCode}: {stderr}");
        }

        return stdout;
    }

    private static async Task RemoveDockerVolumeIfPresentAsync(string volumeName)
    {
        if (string.IsNullOrWhiteSpace(volumeName))
        {
            return;
        }

        using CancellationTokenSource cleanupCts = new(DockerVolumeCleanupTimeout);
        try
        {
            while (true)
            {
                try
                {
                    _ = await RunProcessCommandAsync(
                        "docker",
                        $"volume rm {volumeName}",
                        cleanupCts.Token).ConfigureAwait(false);
                    return;
                }
                catch (InvalidOperationException ex) when (
                    ex.Message.Contains("No such volume", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
                catch (InvalidOperationException ex) when (
                    ex.Message.Contains("volume is in use", StringComparison.OrdinalIgnoreCase))
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(500), cleanupCts.Token).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException ex)
        {
            throw new TimeoutException(
                $"Docker volume removal timed out after {DockerVolumeCleanupTimeout} for fixture-owned volume '{volumeName}'.",
                ex);
        }
    }

    internal static async Task RemoveFixtureDockerContainersAsync(
        string volumeName,
        Func<string, string, CancellationToken, Task<string>> runCommand)
    {
        if (string.IsNullOrWhiteSpace(volumeName))
        {
            return;
        }

        using CancellationTokenSource cleanupCts = new(DockerVolumeCleanupTimeout);
        string volumeContainerOutput = await runCommand(
            "docker",
            $"ps --all --quiet --filter volume={volumeName}",
            cleanupCts.Token).ConfigureAwait(false);
        string[] volumeContainerIds = volumeContainerOutput.Split(
            ['\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var creators = new HashSet<(string ProcessId, string StartTime)>();
        foreach (string containerId in volumeContainerIds)
        {
            string inspectOutput;
            try
            {
                inspectOutput = await runCommand(
                    "docker",
                    $"container inspect {containerId}",
                    cleanupCts.Token).ConfigureAwait(false);
            }
            catch (InvalidOperationException ex) when (
                ex.Message.EndsWith($"No such container: {containerId}", StringComparison.OrdinalIgnoreCase))
            {
                // DCP removed this container after the volume query. Only inspectable labels can establish ownership.
                continue;
            }

            using JsonDocument inspect = JsonDocument.Parse(inspectOutput);
            JsonElement labels = inspect.RootElement[0]
                .GetProperty("Config")
                .GetProperty("Labels");
            if (labels.TryGetProperty(AspireContainerRemovalTrace.CreatorPidLabel, out JsonElement creatorProcessElement) &&
                creatorProcessElement.GetString() is { Length: > 0 } creatorProcessId &&
                labels.TryGetProperty(AspireContainerRemovalTrace.CreatorStartLabel, out JsonElement creatorStartTimeElement) &&
                creatorStartTimeElement.GetString() is { Length: > 0 } creatorStartTime)
            {
                _ = creators.Add((creatorProcessId, creatorStartTime));
            }
        }

        foreach ((string creatorProcessId, string creatorStartTime) in creators)
        {
            string fixtureContainerOutput = await runCommand(
                "docker",
                $"ps --all --quiet --filter label={AspireContainerRemovalTrace.CreatorPidLabel}={creatorProcessId} " +
                $"--filter label={AspireContainerRemovalTrace.CreatorStartLabel}={creatorStartTime}",
                cleanupCts.Token).ConfigureAwait(false);
            string[] fixtureContainerIds = fixtureContainerOutput.Split(
                ['\r', '\n'],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (string containerId in fixtureContainerIds)
            {
                try
                {
                    _ = await runCommand(
                        "docker",
                        $"container rm --force --volumes {containerId}",
                        cleanupCts.Token).ConfigureAwait(false);
                }
                catch (InvalidOperationException ex) when (
                    ex.Message.Contains("No such container", StringComparison.OrdinalIgnoreCase) ||
                    (ex.Message.Contains("removal of container", StringComparison.OrdinalIgnoreCase) &&
                        ex.Message.Contains("is already in progress", StringComparison.OrdinalIgnoreCase)))
                {
                    // DCP can remove the same owned container after enumeration. Volume cleanup still waits for release.
                }
            }
        }
    }

    private async Task WaitForEndpointAsync(
        HttpClient client,
        string url,
        IReadOnlyCollection<HttpStatusCode> expectedStatusCodes,
        TimeSpan timeout,
        TimeSpan pollInterval,
        int logStartIndex,
        CancellationToken cancellationToken,
        TimeSpan? probeTimeout = null,
        IReadOnlyCollection<HttpStatusCode>? failClosedStatusCodes = null)
    {
        CancellationToken appStopping = _app?.Services.GetService<IHostApplicationLifetime>()?.ApplicationStopping
            ?? CancellationToken.None;
        using CancellationTokenSource waitCts = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            appStopping);
        CancellationToken waitToken = waitCts.Token;

        try
        {
            await WaitForEndpointProbeAsync(
                async probeToken =>
                {
                    using HttpResponseMessage response = await client.GetAsync(
                        url,
                        HttpCompletionOption.ResponseHeadersRead,
                        probeToken).ConfigureAwait(false);
                    return response.StatusCode;
                },
                url,
                expectedStatusCodes,
                failClosedStatusCodes,
                timeout,
                probeTimeout ?? EndpointProbeTimeout,
                pollInterval,
                waitToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (
            appStopping.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new InvalidOperationException(
                $"The AppHost stopped while endpoint '{url}' was converging." +
                $"{Environment.NewLine}{FormatRecentLogs(_logProvider.GetEntriesSince(logStartIndex), maxLines: 40)}",
                exception);
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException(
                $"{exception.Message}" +
                $"{Environment.NewLine}{FormatRecentLogs(_logProvider.GetEntriesSince(logStartIndex), maxLines: 40)}",
                exception);
        }
    }

    /// <summary>Waits for an SDK workflow worker and its actor types on the fixture-owned sidecar.</summary>
    /// <param name="getMetadataAsync">Read-only Dapr metadata probe; response ownership passes to this method.</param>
    /// <param name="expectedAppId">Exact fixture-owned Dapr application identity.</param>
    /// <param name="timeout">Overall readiness budget, including an unresponsive metadata request.</param>
    /// <param name="pollInterval">Delay between observations without a registered worker.</param>
    /// <param name="cancellationToken">Cooperative caller or AppHost shutdown cancellation.</param>
    /// <returns>A task that completes only after the owned workflow worker is ready.</returns>
    internal static async Task WaitForWorkflowWorkerReadyAsync(
        Func<CancellationToken, Task<JsonDocument>> getMetadataAsync,
        string expectedAppId,
        TimeSpan timeout,
        TimeSpan pollInterval,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(getMetadataAsync);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedAppId);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(pollInterval, TimeSpan.Zero);
        using CancellationTokenSource readinessCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        readinessCts.CancelAfter(timeout);
        CancellationToken readinessToken = readinessCts.Token;
        Exception? lastException = null;
        string lastReadiness = "unobserved";
        try
        {
            while (true)
            {
                readinessToken.ThrowIfCancellationRequested();
                try
                {
                    using JsonDocument metadata = await getMetadataAsync(readinessToken)
                        .WaitAsync(readinessToken).ConfigureAwait(false);
                    JsonElement root = metadata.RootElement;
                    if (!root.TryGetProperty("id", out JsonElement id) ||
                        !string.Equals(id.GetString(), expectedAppId, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException("The workflow metadata is not from the fixture-owned Dapr app.");
                    }

                    lastReadiness = DescribeWorkflowWorkerReadiness(root, expectedAppId);

                    // Dapr 1.18.2 increments connectedWorkers just before registering actor types.
                    // Require both registration entries and placement readiness as well as the stream.
                    if (root.TryGetProperty("workflows", out JsonElement workflows) &&
                        workflows.TryGetProperty("connectedWorkers", out JsonElement workers) &&
                        workers.TryGetInt32(out int connectedWorkers) && connectedWorkers > 0 &&
                        root.TryGetProperty("actorRuntime", out JsonElement actorRuntime) &&
                        actorRuntime.TryGetProperty("hostReady", out JsonElement hostReady) && hostReady.GetBoolean() &&
                        root.TryGetProperty("actors", out JsonElement actors))
                    {
                        string actorPrefix = $"dapr.internal.default.{expectedAppId}.";
                        string[] registeredTypes = actors.EnumerateArray()
                            .Select(actor => actor.GetProperty("type").GetString() ?? string.Empty).ToArray();
                        if (registeredTypes.Contains(actorPrefix + "workflow", StringComparer.Ordinal) &&
                            registeredTypes.Contains(actorPrefix + "activity", StringComparer.Ordinal))
                        {
                            return;
                        }
                    }

                    lastException = null;
                }
                catch (OperationCanceledException exception) when (!readinessToken.IsCancellationRequested)
                {
                    lastException = exception;
                }
                catch (HttpRequestException exception) when (
                    exception.StatusCode is null || (int)exception.StatusCode is >= 500 and <= 599)
                {
                    lastException = exception;
                }

                await Task.Delay(pollInterval, readinessToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"The fixture-owned Dapr workflow worker did not become ready within {timeout}. "
                + $"Last error: {FormatException(lastException)}. Last readiness: {lastReadiness}.");
        }
    }

    /// <summary>Returns only bounded, non-secret facts about the existing readiness predicates.</summary>
    private static string DescribeWorkflowWorkerReadiness(JsonElement root, string expectedAppId)
    {
        string workers = "missing";
        if (root.TryGetProperty("workflows", out JsonElement workflows) &&
            workflows.ValueKind == JsonValueKind.Object &&
            workflows.TryGetProperty("connectedWorkers", out JsonElement connectedWorkers))
        {
            workers = connectedWorkers.ValueKind == JsonValueKind.Number && connectedWorkers.TryGetInt32(out int count)
                ? count.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : "invalid";
        }

        string hostReady = "missing";
        if (root.TryGetProperty("actorRuntime", out JsonElement actorRuntime) &&
            actorRuntime.ValueKind == JsonValueKind.Object &&
            actorRuntime.TryGetProperty("hostReady", out JsonElement ready))
        {
            hostReady = ready.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? ready.GetBoolean().ToString().ToLowerInvariant()
                : "invalid";
        }

        bool workflowActor = false;
        bool activityActor = false;
        if (root.TryGetProperty("actors", out JsonElement actors) && actors.ValueKind == JsonValueKind.Array)
        {
            string actorPrefix = $"dapr.internal.default.{expectedAppId}.";
            foreach (JsonElement actor in actors.EnumerateArray())
            {
                if (actor.ValueKind == JsonValueKind.Object && actor.TryGetProperty("type", out JsonElement type) &&
                    type.ValueKind == JsonValueKind.String)
                {
                    workflowActor |= string.Equals(type.GetString(), actorPrefix + "workflow", StringComparison.Ordinal);
                    activityActor |= string.Equals(type.GetString(), actorPrefix + "activity", StringComparison.Ordinal);
                }
            }
        }

        return $"connectedWorkers={workers}; hostReady={hostReady}; "
            + $"workflowActor={workflowActor.ToString().ToLowerInvariant()}; activityActor={activityActor.ToString().ToLowerInvariant()}";
    }

    /// <summary>Polls a status-only endpoint probe until it converges or reaches a bounded failure.</summary>
    /// <param name="probeAsync">Status-only probe that must not read or return a response body.</param>
    /// <param name="endpointLabel">Secret-safe endpoint label used in diagnostics.</param>
    /// <param name="expectedStatusCodes">Statuses that complete readiness.</param>
    /// <param name="failClosedStatusCodes">Statuses that represent a non-transient boundary failure.</param>
    /// <param name="timeout">Overall readiness budget.</param>
    /// <param name="probeTimeout">Per-request ceiling.</param>
    /// <param name="pollInterval">Delay between transient attempts.</param>
    /// <param name="cancellationToken">Cooperative cancellation.</param>
    /// <returns>A task that completes only after an expected readiness status is observed.</returns>
    internal static async Task WaitForEndpointProbeAsync(
        Func<CancellationToken, Task<HttpStatusCode>> probeAsync,
        string endpointLabel,
        IReadOnlyCollection<HttpStatusCode> expectedStatusCodes,
        IReadOnlyCollection<HttpStatusCode>? failClosedStatusCodes,
        TimeSpan timeout,
        TimeSpan probeTimeout,
        TimeSpan pollInterval,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(probeAsync);
        ArgumentException.ThrowIfNullOrWhiteSpace(endpointLabel);
        ArgumentNullException.ThrowIfNull(expectedStatusCodes);
        if (expectedStatusCodes.Count == 0)
        {
            throw new ArgumentException("At least one expected endpoint status is required.", nameof(expectedStatusCodes));
        }

        if (timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), "The readiness timeout must be positive.");
        }

        if (probeTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(probeTimeout), "The probe timeout must be positive.");
        }

        if (pollInterval < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(pollInterval), "The poll interval cannot be negative.");
        }

        if (failClosedStatusCodes?.Any(expectedStatusCodes.Contains) == true)
        {
            throw new ArgumentException(
                "Expected and fail-closed endpoint statuses cannot overlap.",
                nameof(failClosedStatusCodes));
        }

        DateTimeOffset deadline = DateTimeOffset.UtcNow.Add(timeout);
        Exception? lastException = null;
        HttpStatusCode? lastStatusCode = null;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            TimeSpan remaining = deadline - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                break;
            }

            HttpStatusCode? currentStatusCode = null;
            try
            {
                using CancellationTokenSource probeCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                TimeSpan probeBudget = probeTimeout < remaining ? probeTimeout : remaining;
                probeCts.CancelAfter(probeBudget);
                currentStatusCode = await probeAsync(probeCts.Token)
                    .WaitAsync(probeBudget, cancellationToken)
                    .ConfigureAwait(false);
                lastStatusCode = currentStatusCode;
                lastException = null;
                if (expectedStatusCodes.Contains(currentStatusCode.Value))
                {
                    return;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException exception)
            {
                lastException = exception;
            }
            catch (TimeoutException exception)
            {
                lastException = exception;
            }
            catch (HttpRequestException exception)
            {
                lastException = exception;
            }

            if (currentStatusCode is { } statusCode &&
                failClosedStatusCodes?.Contains(statusCode) == true)
            {
                throw new InvalidOperationException(
                    $"Endpoint '{endpointLabel}' returned non-transient status {(int)statusCode} {statusCode}.");
            }

            remaining = deadline - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                break;
            }

            TimeSpan delay = pollInterval < remaining ? pollInterval : remaining;
            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
        }

        throw new TimeoutException(
            $"Endpoint '{endpointLabel}' did not become ready within {timeout}. " +
            $"Last status: {lastStatusCode?.ToString() ?? "n/a"}. " +
            $"Last error: {FormatException(lastException)}.");
    }

    private static string FormatException(Exception? exception)
        => exception is null
            ? "n/a"
            : RedactSensitiveDiagnostics($"{exception.GetType().Name}: {exception.Message}");

    /// <summary>Removes token-like credential values from failure diagnostics.</summary>
    /// <param name="value">Potentially sensitive diagnostic text.</param>
    /// <returns>Diagnostic text with recognized credential values replaced by a sentinel.</returns>
    internal static string RedactSensitiveDiagnostics(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        string redacted = DiagnosticBearerRegex.Replace(value, "${prefix}[REDACTED]");
        redacted = DiagnosticCredentialRegex.Replace(redacted, "${prefix}[REDACTED]");
        redacted = DiagnosticJwtRegex.Replace(redacted, "[REDACTED]");
        return DiagnosticOpenBaoTokenRegex.Replace(redacted, "[REDACTED]");
    }

    private static string FormatRecentLogs(IReadOnlyList<CapturedLogEntry> entries, int maxLines)
    {
        if (entries.Count == 0)
        {
            return "Recent captured logs: n/a";
        }

        IEnumerable<CapturedLogEntry> recent = entries
            .Skip(Math.Max(0, entries.Count - maxLines));

        string formatted = "Recent captured logs:" + Environment.NewLine + string.Join(
            Environment.NewLine,
            recent.Select(e => $"[{e.Level}] {e.Category}: {e.Message}"));
        return RedactSensitiveDiagnostics(formatted);
    }

    /// <summary>Represents a captured integration-test log entry.</summary>
    public sealed record CapturedLogEntry(LogLevel Level, string Category, string Message);


    /// <summary>Captures logs for one topology lifetime while keeping cursors valid across restarts.</summary>
    /// <param name="firstEntryIndex">The cursor at the end of the preceding lifetime.</param>
    internal sealed class TestLogProvider(int firstEntryIndex) : ILoggerProvider
    {
        private readonly object _gate = new();
        private readonly List<CapturedLogEntry> _entries = [];

        /// <summary>Gets the cursor immediately after the latest entry.</summary>
        internal int Count
        {
            get
            {
                lock (_gate)
                {
                    return firstEntryIndex + _entries.Count;
                }
            }
        }

        ILogger ILoggerProvider.CreateLogger(string categoryName) => new TestLogger(categoryName, this);

        void IDisposable.Dispose()
        {
        }

        /// <summary>Gets a stable snapshot of entries at or after the specified index.</summary>
        /// <param name="startIndex">The first entry index to include.</param>
        /// <returns>The captured log snapshot.</returns>
        internal IReadOnlyList<CapturedLogEntry> GetEntriesSince(int startIndex)
        {
            lock (_gate)
            {
                int effectiveIndex = Math.Clamp(startIndex, firstEntryIndex, firstEntryIndex + _entries.Count) - firstEntryIndex;
                return _entries.Skip(effectiveIndex).ToList();
            }
        }

        private void Add(CapturedLogEntry entry)
        {
            lock (_gate)
            {
                _entries.Add(entry);
            }
        }

        private sealed class TestLogger(string categoryName, TestLogProvider owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                string message = formatter(state, exception);
                if (exception is not null)
                {
                    message += $" | {exception.GetType().Name}: {exception.Message}";
                }

                owner.Add(new CapturedLogEntry(logLevel, categoryName, message));
            }
        }
    }
}

[CollectionDefinition("AspireIngestionPipeline", DisableParallelization = true)]
public sealed class AspireIngestionPipelineCollection : ICollectionFixture<AspireIngestionPipelineFixture>;
