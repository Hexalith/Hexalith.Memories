// <copyright file="MemoriesServerServiceCollectionExtensions.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Hosting;

using System.Globalization;
using System.Threading.RateLimiting;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.AI.Conversation.Extensions;
using Dapr.Client;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Registration;
using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.AccessTelemetry.Contracts;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Activities.Restore;
using Hexalith.Memories.Server.Adapters.FalkorDb;
using Hexalith.Memories.Server.Adapters.Redis;
using Hexalith.Memories.Server.Import;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Admission;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Cases;
using Hexalith.Memories.Server.Consistency;
using Hexalith.Memories.Server.Diagnostics;
using Hexalith.Memories.Server.DerivedStores;
using Hexalith.Memories.Server.Endpoints;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.HealthChecks;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.NaturalLanguage;
using Hexalith.Memories.Server.RateLimiting;
using Hexalith.Memories.Server.Search;
using Hexalith.Memories.Server.Telemetry;
using Hexalith.Memories.Server.Telemetry.AccessTelemetryLifecycle;
using Hexalith.Memories.Server.Telemetry.Retention;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.ServiceDefaults;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using OpenTelemetry.Metrics;

using StackExchange.Redis;

/// <summary>Registers the Memories Server composition-root services.</summary>
internal static class MemoriesServerServiceCollectionExtensions
{
    private const string DefaultGatewayWorkload = "memories";
    private const string DefaultGatewayAppId = "eventstore";
    private const string DefaultGatewayAudience = "eventstore";
    private const string DefaultDaprHttpPort = "3500";
    private const int MaximumWorkloadLength = 200;

    /// <summary>Registers the services, workflows, actors, health checks, JSON options, and EventStore integration.</summary>
    /// <param name="builder">The web application builder.</param>
    /// <returns>The web application builder.</returns>
    public static WebApplicationBuilder AddMemoriesServerServices(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddDaprClient();
        builder.Services.AddSingleton<SourceInventoryStore>();
        builder.Services.AddSingleton<SourceInventoryFailureReconciler>();
        builder.Services.AddSingleton<RefreshPublicationStore>();
        IDataProtectionBuilder protection = builder.Services.AddDataProtection();
        if (builder.Configuration["DataProtection:SharedKeyRingPath"] is { Length: > 0 } path)
        {
            // The platform owns key generation, custody and rotation. Workers only consume retained keys.
            protection.SetApplicationName("Hexalith.Memories.Server")
                .PersistKeysToFileSystem(new DirectoryInfo(path))
                .DisableAutomaticKeyGeneration();
        }
        builder.Services.AddEventStoreQueryCursorCodec("Hexalith.Memories.SourceInventory.v1");
        builder.AddAccessTelemetryLifecycle();
        builder.Services.AddExceptionHandler<MemoriesServerExceptionHandler>();
        builder.Services.AddProblemDetails();
        builder.Services.TryAddTransient<TenantIdValidationEndpointFilter>();
        builder.Services.AddOptions<MemoriesServerAuthenticationOptions>()
            .BindConfiguration("Authentication:JwtBearer")
            .Configure<IConfiguration>((options, configuration) =>
            {
                IConfigurationSection section = configuration.GetSection("Authentication:JwtBearer");
                IConfigurationSection algorithms = section.GetSection(nameof(options.ValidAlgorithms));
                // ConfigurationBinder appends to initialized collections. Capture the explicit
                // list separately so an asymmetric-only policy cannot retain the HS256 default.
                string[]? configuredAlgorithms = algorithms.Get<string[]>();
                if (algorithms.Exists())
                {
                    options.ReplaceConfiguredAlgorithms(configuredAlgorithms ?? []);
                }
            })
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<MemoriesServerAuthenticationOptions>, ValidateServerAuthenticationOptions>();
        builder.Services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfigureServerJwtBearerOptions>();
        builder.Services.AddTransient<Microsoft.AspNetCore.Authentication.IClaimsTransformation, ServerTenantClaimsTransformation>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<IAuthorizedTenantAccessor, AuthorizedTenantAccessor>();
        builder.Services.AddOptions<OperatorIdentityArtifactOptions>()
            .BindConfiguration(OperatorIdentityArtifactOptions.SectionName)
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<OperatorIdentityArtifactOptions>, ValidateOperatorIdentityArtifactOptions>();
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IOperatorIdentityArtifactReader, DaprOperatorIdentityArtifactReader>();
        builder.Services.AddSingleton<IOperatorIdentityArtifactLookup>(static services => new OperatorIdentityArtifactLookupService(
            services.GetRequiredService<IOperatorIdentityArtifactReader>(),
            services.GetRequiredService<IOptions<MemoriesServerAuthenticationOptions>>(),
            services.GetRequiredService<ILogger<OperatorIdentityArtifactLookupService>>(),
            services.GetRequiredService<TimeProvider>()));
        IHttpClientBuilder authoritativeReads = builder.AddMemoriesTenantAdmissionReader();
        builder.Services.AddTransient<CommittedTenantAdmissionReader>(static services => new(
            services.GetRequiredService<IAuthoritativeEventStreamReader>,
            services.GetRequiredService<TimeProvider>()));
        builder.Services.AddTransient<TrustedInternalAdmission>();
        builder.Services.AddSingleton<IBackgroundTenantAuthority, BackgroundTenantAuthority>();
        builder.Services.AddSingleton<TrustedInternalTransport>();
        builder.Services.AddEventStoreReadModelStore();
        builder.Services.AddScoped<TelemetryRetention>();
        builder.Services.AddTransient<TrustedInternalProvisioningAdmission>();
        builder.Services.TryAddSingleton<IOperatorArtifactPublicationStore, ReadOnlyOperatorArtifactPublicationStore>();
        builder.Services.AddSingleton<IOperatorIdentityArtifactPublisher, OperatorIdentityArtifactPublisher>();
        // Story 21.2: authoritative case/memory-unit/tenant mutations are accepted by the EventStore
        // gateway (Hexalith.EventStore.Client SDK) before projection fan-out. The fast Aspire integration
        // fixture does not compose the EventStore gateway service, so it opts into the in-memory command
        // store explicitly with Memories:Testing:UseInMemoryCommandStore=true.
        if (builder.Configuration.GetValue("Memories:Testing:UseInMemoryCommandStore", false))
        {
            builder.Services.AddSingleton<InMemoryMemoriesCommandStore>();
            if (builder.Environment.IsDevelopment() && !builder.Configuration.GetValue<bool>("TrustedInternalAdmission:Enabled"))
            {
                // In the isolated development topology this store owns the actual lifecycle commits.
                builder.Services.AddSingleton<Func<string, CommittedTenantAdmissionState?>>(sp =>
                    sp.GetRequiredService<InMemoryMemoriesCommandStore>().ReadWorkflowTenant);
            }
            builder.Services.AddSingleton<IMemoriesCommandStore>(static services => services.GetRequiredService<InMemoryMemoriesCommandStore>());
            builder.Services.AddSingleton<IAcceptedProjectionRevisionReader>(static services => services.GetRequiredService<InMemoryMemoriesCommandStore>());
        }
        else
        {
            builder.AddMemoriesEventStoreGateway();
            builder.Services.AddSingleton<IMemoriesCommandStore, EventStoreMemoriesCommandStore>();
            builder.Services.AddHostedService<BoundStreamReadKeyMissingWarning>();

            authoritativeReads.AddTypedClient<IAcceptedProjectionRevisionReader>(static (client, services) =>
            {
                IConfiguration configuration = services.GetRequiredService<IConfiguration>();
                TimeProvider clock = services.GetRequiredService<TimeProvider>();
                var proofs = new MemoryUnitStreamReadProofSource(
                    ResolveGatewayWorkload(configuration),
                    configuration[BoundProofKeyValidator.StreamReadPrivateKeyConfigKey]?.Trim() ?? string.Empty,
                    clock,
                    services.GetService<ILogger<MemoryUnitStreamReadProofSource>>());
                var gateway = new EventStoreGatewayClient(
                    client, Options.Create(new EventStoreGatewayClientOptions { UseWorkloadTransport = true }),
                    services.GetRequiredService<IEventStoreGatewayWorkloadAssertionSource>(), proofs);
                IAuthoritativeEventStreamReader reader = new LoggingAuthoritativeEventStreamReader(
                    new AuthoritativeEventStreamReader(gateway, clock, requireNativeProof: true),
                    services.GetService<ILogger<LoggingAuthoritativeEventStreamReader>>()
                        ?? NullLogger<LoggingAuthoritativeEventStreamReader>.Instance);
                return new CommittedMemoryUnitProjectionReader(reader, services.GetRequiredService<IActorProxyFactory>(), gateway);
            });
        }
        builder.Services.AddScoped<ICaseProjectionWorkflowScheduler, DaprCaseProjectionWorkflowScheduler>();
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();
        builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, TrustedInternalAuthorizationResultHandler>();
        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(TrustedInternalAdmissionMiddleware.PolicyName, policy => policy.RequireAssertion(context =>
                context.Resource is HttpContext workloadContext
                && TrustedInternalAdmissionMiddleware.HasWorkloadAdmissionContext(workloadContext)
                    ? TrustedInternalAdmissionMiddleware.GetPrincipal(workloadContext) is not null
                    : context.User.Identities.Any(identity => identity.IsAuthenticated)))
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build());
        builder.Services.Configure<InboundRateLimitOptions>(
            builder.Configuration.GetSection(InboundRateLimitOptions.SectionName));
        builder.Services.AddSingleton<InboundRequestRateLimiter>();
        builder.Services.AddRateLimiter();
        builder.Services.AddOptions<RateLimiterOptions>()
            .Configure<InboundRequestRateLimiter>((options, limiter) =>
            {
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                    InboundRateLimitPartitionFactory.CreatePartition(httpContext, limiter));
                options.OnRejected = InboundRateLimitPartitionFactory.OnRejectedAsync;
            });

        // Story 9.2 Task 1: DAPR Conversation API registration — backs GenerateNaturalLanguageDescriptionActivity.
        // The component name (default "llm") is resolved at activity-call time from NaturalLanguageDescriptionOptions.
        // AddDaprConversationClient registers the DaprConversationClient; the activity injects it directly.
        builder.Services.AddDaprConversationClient();
        builder.Services.Configure<NaturalLanguageDescriptionOptions>(
            builder.Configuration.GetSection("NaturalLanguage"));
        builder.Services.Configure<CaseActivityOptions>(
            builder.Configuration.GetSection(CaseActivityOptions.SectionName));

        // Kubernetes hosts validate the applied Dapr Component. Standalone hosts use their local material.
        builder.Services.AddSingleton<IComponentYamlReader>(_ =>
        {
            if (builder.Configuration.GetValue<bool>("NaturalLanguage:ValidateDeployedComponent"))
            {
                return new KubernetesComponentCacheReader();
            }

            string publishedCandidate = Path.Combine(
                builder.Environment.ContentRootPath,
                "deploy",
                "dapr",
                "components");
            string repositoryCandidate = Path.Combine(
                builder.Environment.ContentRootPath,
                "..",
                "..",
                "deploy",
                "dapr",
                "components");
            string resolved = Directory.Exists(publishedCandidate)
                ? Path.GetFullPath(publishedCandidate)
                : Path.GetFullPath(repositoryCandidate);
            return new FileSystemComponentYamlReader(resolved);
        });
        builder.Services.AddSingleton<IValidateOptions<NaturalLanguageDescriptionOptions>,
            NaturalLanguageDescriptionOptionsValidator>();

        // Story 9.2 Task 8.2 / Story 24.5: Redis-backed NL retry registry. The live/dead sorted sets use
        // stable memory-unit members, companion hashes hold payloads, and a tenant backlog set avoids key scans.
        builder.Services.AddSingleton<FailedNaturalLanguageEmbeddingRegistry>();
        builder.Services.AddSingleton<IFailedNaturalLanguageEmbeddingRegistry>(sp =>
            sp.GetRequiredService<FailedNaturalLanguageEmbeddingRegistry>());

        // Story 9.2 Task 8.5: background retry service that drains the NL retry queue.
        builder.Services.AddHostedService<NaturalLanguageEmbeddingRetryHostedService>();

        TimeSpan healthCheckTimeout = TimeSpan.FromSeconds(3);
        _ = builder.Services.AddHealthChecks()
            .AddCheck<DaprSidecarHealthCheck>(
                "dapr-sidecar",
                failureStatus: HealthStatus.Unhealthy,
                tags: ["live", "ready"],
                timeout: healthCheckTimeout)
            .Add(new HealthCheckRegistration(
                "dapr-statestore",
                sp => new DaprStateStoreHealthCheck(
                    sp.GetRequiredService<DaprClient>(),
                    "statestore"),
                failureStatus: HealthStatus.Unhealthy,
                tags: ["ready"],
                timeout: healthCheckTimeout))
            .AddCheck<RediSearchHealthCheck>(
                "redisearch",
                failureStatus: HealthStatus.Degraded,
                tags: ["ready"],
                timeout: healthCheckTimeout)
            .AddCheck<RedisVectorHealthCheck>(
                "redis-vector",
                failureStatus: HealthStatus.Degraded,
                tags: ["ready"],
                timeout: healthCheckTimeout)
            .AddCheck<FalkorDbHealthCheck>(
                "falkordb",
                failureStatus: HealthStatus.Degraded,
                tags: ["ready"],
                timeout: healthCheckTimeout);

        builder.Services.AddSingleton<IContentExtractionClient, ContentExtractionClient>();
        builder.Services.AddHttpClient("EmbeddingClient", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(30);
            })
            // Provider responses are interpreted by EmbeddingClient and fed into the durable
            // workflow/tenant rate-limiter retry path. An outer HTTP resilience handler would
            // consume 429/5xx responses before that state machine can observe and persist them.
            .RemoveAllResilienceHandlers();

        // spec-infrastructure-dependency-abstraction (F1/F2, Decision D30; review P5): single binding
        // source — bind once from configuration, seed the static registry seam. EmbeddingClient and the
        // registry both consume that seam (no parallel Configure<> / re-bind).
        EmbeddingProviderDefaultsOptions embeddingProviderDefaults = new();
        builder.Configuration.GetSection(EmbeddingProviderDefaultsOptions.SectionName).Bind(embeddingProviderDefaults);
        EmbeddingProviderDefaults.Configure(embeddingProviderDefaults);

        builder.Services.AddSingleton<EmbeddingClient>();
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.Configure<TenantEmbeddingConfigCacheOptions>(
            builder.Configuration.GetSection(TenantEmbeddingConfigCacheOptions.SectionName));
        builder.Services.Configure<TenantReadCacheOptions>(
            builder.Configuration.GetSection(TenantReadCacheOptions.SectionName));
        builder.Services.AddSingleton<ITenantEmbeddingConfigProvider, TenantEmbeddingConfigProvider>();
        builder.Services.AddHttpClient(OidcTokenProvider.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
        });
        builder.Services.AddSingleton<OidcTokenProvider>(sp =>
            new OidcTokenProvider(
                sp.GetRequiredService<IHttpClientFactory>(),
                sp.GetRequiredService<TimeProvider>(),
                sp.GetRequiredService<ILogger<OidcTokenProvider>>()));
        builder.Services.AddSingleton<IOidcTokenProvider>(sp => sp.GetRequiredService<OidcTokenProvider>());

        // Story 6.1: URL and directory ingestion — settings, named HttpClient, and services.
        builder.Services.AddOptions<IngestionSettings>()
            .Bind(builder.Configuration.GetSection("Ingestion"))
            .Validate(settings => { UnitOwnershipAuthority.ValidateConfiguration(settings); return true; })
            .ValidateOnStart();
        builder.Services.Configure<WorkflowPayloadStoreOptions>(
            builder.Configuration.GetSection(WorkflowPayloadStoreOptions.SectionName));
        builder.Services.Configure<ContentChunkingOptions>(
            builder.Configuration.GetSection(ContentChunkingOptions.SectionName));
        builder.Services.Configure<UrlFetcherOptions>(builder.Configuration.GetSection("Ingestion:UrlFetcher"));
        builder.Services.AddHttpClient(UrlContentFetcher.HttpClientName)
            // HttpClientFactory request logs include the URL path. FetchUrlActivity logs the unit ID.
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = false,
            })
            // UrlContentFetcher owns the end-to-end timeout and the durable workflow owns retries.
            // Keeping the global standard resilience handler here adds a hidden 10-second attempt timeout
            // and nested transport retries; after a topology restart those retries can exhaust the fetch
            // activity even when the upstream responds within UrlFetcherOptions.TimeoutSeconds.
            .RemoveAllResilienceHandlers();
        builder.Services.AddSingleton<IUrlContentFetcher, UrlContentFetcher>();
        builder.Services.AddSingleton<IWorkflowPayloadStore, DaprWorkflowPayloadStore>();
        // Story 23.7 (A34): memoized, process-local tenant index-readiness verification shared across all indexing
        // activity invocations so the ingestion hot path stops issuing per-document FT.CREATE. Singleton so the cache
        // survives across activity instances (but never a process restart).
        builder.Services.AddSingleton<ITenantIndexReadinessVerifier, TenantIndexReadinessVerifier>();
        builder.Services.AddSingleton<DirectoryIngestionService>();
        builder.Services.AddSingleton<RedisDerivedStoreService>();

        // Story 6.2: per-tenant rate limiting and concurrency gate.
        builder.Services.AddSingleton<PerTenantConcurrencyGate>();
        builder.Services.AddSingleton<IJitterSource, ThreadSafeRandomJitterSource>();
        builder.Services.AddSingleton<CaseIngestionCounterLogic>();
        builder.Services.AddSingleton(sp => new FailedUnitsRegistry(
            sp.GetRequiredKeyedService<StackExchange.Redis.IConnectionMultiplexer>("redis"),
            sp.GetRequiredService<ILogger<FailedUnitsRegistry>>(), sp.GetRequiredService<IIngestionWorkflowScheduler>()));
        builder.Services.AddSingleton<IFailedUnitsRegistry>(sp => sp.GetRequiredService<FailedUnitsRegistry>());
        builder.Services.AddSingleton<IngestionWorkflowConfigurationCapture>();
        builder.Services.AddSingleton<WorkflowTraceContextCapture>();
        builder.Services.AddSingleton<IIngestionWorkflowInFlightRegistry, RedisIngestionWorkflowInFlightRegistry>();
        builder.Services.AddSingleton<IIngestionWorkflowScheduler, DaprIngestionWorkflowScheduler>();
        builder.Services.AddSingleton<IIngestionWorkflowStateReader, DaprIngestionWorkflowStateReader>();
        builder.Services.AddSingleton<ReIngestionCoordinator>();
        builder.Services.AddSingleton<IngestDedupReservation>();
        builder.Services.AddScoped<V1IngestionAcceptanceCoordinator>();

        // Story 18.5 — exact sourceUri → MemoryUnitId lookup seam over the permanent dedup record (reads the same
        // keyed-redis index SaveDedupKeyActivity/CheckIdempotencyActivity use; no parallel store).
        builder.Services.AddSingleton<SourceUriMemoryUnitLookup>();

        // spec-infrastructure-dependency-abstraction (F5, Decision D30): the keyed IConnectionMultiplexer
        // construction + fail-fast guard now live in the ServiceDefaults boundary project. Product code
        // only consumes the keyed "redis"/"falkordb" connections below.
        builder.AddKeyedRedisConnections();
        builder.Services.AddSingleton<IGraphQueryBuilder, GraphQueryBuilder>();
        builder.Services.AddSingleton<ISyntacticEnrichmentAdapter, RedisSyntacticEnrichmentAdapter>();
        builder.Services.AddSingleton<ISyntacticSearchAdapter, RedisSyntacticSearchAdapter>();
        builder.Services.AddSingleton<ISemanticSearchAdapter, RedisSemanticSearchAdapter>();
        builder.Services.AddSingleton<INaturalLanguageSemanticSearchAdapter, RedisNaturalLanguageSemanticSearchAdapter>();
        builder.Services.AddSingleton<IGraphSearchAdapter, FalkorDbGraphSearchAdapter>();
        builder.Services.AddSingleton<IConsistencyDocumentStoreAdapter, RedisConsistencyDocumentStoreAdapter>();
        builder.Services.AddSingleton<IConsistencyGraphStoreAdapter, FalkorDbConsistencyGraphStoreAdapter>();
        builder.Services.AddSingleton<SyntacticSearchService>();
        builder.Services.AddSingleton<SemanticSearchService>();
        // Story 9.2 Task 4.9 + Story 22.7: NL semantic search service used directly and by hybrid search.
        // (AC #7 staged rollout) — consumers opt in by requesting this type directly.
        builder.Services.AddSingleton<NaturalLanguageSemanticSearchService>();
        builder.Services.AddSingleton<IResultFuser, IdentityResultFuser>();

        // Sweep at startup and periodically for orphan NL indexes left when compensation cannot run.
        if (builder.Configuration.GetValue("OrphanSemanticIndex:Enabled", true))
        {
            builder.Services.AddHostedService<Hexalith.Memories.Server.Hosting.OrphanSemanticIndexReconciler>();
        }

        // Story 9.2 Task 7.6 / Review D3: one-shot isStub backfill migration — sets m.isStub=false on pre-9.2
        // MemoryUnit nodes with content so GraphTraversalService's content-absent fallback becomes redundant.
        // The migration class itself is not a hosted service; the wrapper enumerates tenants at startup and
        // calls RunAsync per graph. Each graph is gated by (:SchemaMigration {id: "9.2-isStub-backfill"}) so
        // repeated startups are idempotent no-ops.
        builder.Services.AddSingleton<Hexalith.Memories.Server.Migrations.IsStubBackfillMigration>();
        if (builder.Configuration.GetValue("IsStubBackfill:Enabled", true))
        {
            builder.Services.AddHostedService<Hexalith.Memories.Server.Hosting.IsStubBackfillMigrationHostedService>();
        }

        // Story 9.2 Task 5.9: startup gate that delays workflow-host startup until in-flight IngestionWorkflow
        // instances drain (Risk #13 replay determinism fail-safe). Uses IHostedLifecycleService (Spike 0.4)
        // so ordering is DI-registration-independent. Same-version integration restart tests disable this
        // gate because there is no second replica available to drain in-flight workflows before startup.
        if (builder.Configuration.GetValue("WorkflowReplaySafety:Enabled", true))
        {
            builder.Services.AddHostedService<Hexalith.Memories.Server.Hosting.WorkflowReplaySafetyHostedService>();
        }
        builder.Services.AddSingleton<GraphScopedSearch>();
        builder.Services.AddSingleton<GraphTraversalService>(sp =>
            new GraphTraversalService(
                sp.GetRequiredKeyedService<IConnectionMultiplexer>("falkordb"),
                sp.GetRequiredKeyedService<IConnectionMultiplexer>("redis"),
                sp.GetRequiredService<IGraphQueryBuilder>(),
                sp.GetRequiredService<ILogger<GraphTraversalService>>()));
        builder.Services.AddSingleton<HybridSearchService>(sp =>
        {
            var syntactic = sp.GetRequiredService<SyntacticSearchService>();
            var semantic = sp.GetRequiredService<SemanticSearchService>();
            var naturalLanguage = sp.GetRequiredService<NaturalLanguageSemanticSearchService>();
            var graph = sp.GetRequiredService<GraphScopedSearch>();
            return new HybridSearchService(
                syntactic.SearchCandidatesAsync,
                semantic.SearchCandidatesAsync,
                naturalLanguage.SearchCandidatesAsync,
                graph.SearchCandidatesAsync,
                sp.GetRequiredService<IResultFuser>(),
                sp.GetRequiredService<ILogger<HybridSearchService>>());
        });

        builder.Services.AddSingleton<CaseActivityService>(sp =>
            new CaseActivityService(
                sp.GetRequiredKeyedService<IConnectionMultiplexer>("redis"),
                sp.GetRequiredService<ILogger<CaseActivityService>>(),
                sp.GetRequiredService<IOptions<CaseActivityOptions>>()));
        builder.Services.AddScoped<CaseService>();
        // Story 8.3: streaming data exporter (case + tenant scope).
        builder.Services.AddScoped<Hexalith.Memories.Server.Export.TenantExportService>();
        builder.Services.AddSingleton<TenantRegistryService>();
        builder.Services.AddSingleton<TenantStatusGuard>();
        builder.Services.AddSingleton<TenantMetricsService>();
        builder.Services.AddSingleton<TenantSummaryCache>();
        builder.Services.AddSingleton<RollingCounterStore>();
        builder.Services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<RollingCounterStore>());
        builder.Services.AddSingleton<TelemetrySummaryService>();
        builder.Services.AddSingleton<TelemetrySnapshotCache>();
        builder.Services.AddHostedService<EmbeddingMigrationMarkerMonitor>();

        // Story 9.3 — handler registry + mismatch detector (scoped, mirror TelemetrySummaryService lifetime).
        builder.Services.AddSingleton<Hexalith.Memories.Server.Handlers.ProcessLifetimeClock>();
        builder.Services.AddScoped<Hexalith.Memories.Server.Handlers.HandlerRegistryService>();
        builder.Services.AddScoped<Hexalith.Memories.Server.Handlers.HandlerMismatchDetector>();
        builder.Services.AddSingleton<TenantIsolationVerifier>(sp =>
            new TenantIsolationVerifier(
                sp.GetRequiredService<TenantRegistryService>(),
                sp.GetRequiredService<ITenantEmbeddingConfigProvider>(),
                sp.GetRequiredKeyedService<IConnectionMultiplexer>("redis"),
                sp.GetRequiredKeyedService<IConnectionMultiplexer>("falkordb"),
                sp.GetRequiredService<ILogger<TenantIsolationVerifier>>(),
                TimeProvider.System,
                (endpoints, token) => RedisClusterTopologyReader.ReadPrimaryEndpointsAsync(builder.Configuration, endpoints, token)));

        builder.Services.AddMemoriesWorkflows();

        // Story 26.2: import/restore payload staging store.
        builder.Services.TryAddSingleton<IImportStagingStore, RedisImportStagingStore>();
        builder.Services.TryAddSingleton<IRestoreTargetGuard, RestoreTargetGuard>();
        builder.Services.TryAddTransient<IRestoreReindexUnitProcessor, RestoreReindexUnitActivity>();
        builder.Services.TryAddSingleton<IRestoreTargetGuard, RestoreTargetGuard>();

        // Story 8.2: consistency services.
        builder.Services.AddScoped<IConsistencyInspectionService, ConsistencyInspectionService>();
        builder.Services.AddScoped<IConsistencyWorkflowService, ConsistencyWorkflowService>();
        builder.Services.AddScoped<ISemanticIndexer, SemanticIndexer>();
        builder.Services.AddScoped<IGraphNodeMerger, GraphNodeMerger>();

        builder.Services.AddOptions<WorkAdmissionOptions>().BindConfiguration("WorkAdmission")
            .Validate(static limits => limits.IsValid(), "WorkAdmission limits must be ordered and leave interactive headroom.")
            .ValidateOnStart();
        builder.Services.AddSingleton<WorkAdmission>();
        if (builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Memories:Testing:TraceWorkAdmissionReference"))
        {
            builder.Services.AddSingleton<WorkAdmissionReferenceTrace>();
        }
        builder.Services.AddHostedService<WorkAdmissionReconciler>();
        builder.Services.AddActors(options =>
        {
            options.Actors.RegisterActor<DeploymentWorkQuotaActor>();
            options.Actors.RegisterActor<TenantWorkQuotaActor>();
            options.Actors.RegisterActor<EmbeddingRateLimiterActor>();
            options.Actors.RegisterActor<TenantConfigurationActor>();
            options.Actors.RegisterActor<CorpusStatisticsActor>();
            options.Actors.RegisterActor<CaseIngestionCounterActor>();
            options.ActorIdleTimeout = TimeSpan.FromMinutes(60);
            options.ActorScanInterval = TimeSpan.FromSeconds(30);
            options.ReentrancyConfig = new Dapr.Actors.ActorReentrancyConfig { Enabled = false };
        });

        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.PropertyNamingPolicy = MemoriesJsonContext.RestOptions.PropertyNamingPolicy;
            // Story 9.1: combine EventStore package's source-generated types so event subscription responses
            // serialize without falling back to reflection (AOT-safe path).
            options.SerializerOptions.TypeInfoResolver = System.Text.Json.Serialization.Metadata.JsonTypeInfoResolver.Combine(
                MemoriesJsonContext.RestOptions.TypeInfoResolver!,
                Hexalith.Memories.EventStore.EventStoreJsonContext.Default);
        });

        // Story 9.1: EventStore pub/sub subscription surface. Registers the controller (via application-part
        // discovery), the EventStore package, and the Server-side adapters (workflow scheduler, tenant status,
        // case creation, telemetry, preflight dedup). See deploy/dapr/components/pubsub.yaml for the broker
        // component definition and docs/dev/eventstore-integration.md for the operator guide.
        builder.Services.AddServerEventStoreIntegration(builder.Configuration);

        return builder;
    }

    private static void AddAccessTelemetryLifecycle(this WebApplicationBuilder builder)
    {
        IConfigurationSection section = builder.Configuration.GetSection(AccessTelemetryOptions.SectionName);

        // Only the switch is read up front. Binding the whole section first would let any malformed
        // value, including an unconvertible switch, crash a pod whose lifecycle is turned off.
        bool enabledValueConvertible = TryReadAccessTelemetryLifecycleEnabled(section, out bool enabled);
        var status = new AccessTelemetryLifecycleStatus(enabled);
        builder.Services.AddSingleton(status);

        // Diagnostic-only bootstrap progress is always registered so the qualification runner can report it.
        builder.Services.AddSingleton<AccessTelemetryLifecycleBootstrapProgress>();
        builder.Services.AddSingleton<AccessTelemetryQualificationAccounting>();
        builder.Services.AddSingleton<AccessTelemetryQualificationGate>();
        builder.Services.AddSingleton<AccessTelemetryQualificationWorkloadRunner>();
        _ = builder.Services.AddOpenTelemetry().WithMetrics(metrics =>
            metrics.AddMeter(ServerAccessTelemetryLifecycleMetrics.MeterName));
        _ = builder.Services.AddHealthChecks().AddCheck<AccessTelemetryLifecycleHealthCheck>(
            "access-telemetry-lifecycle",
            failureStatus: HealthStatus.Unhealthy,
            tags: ["lifecycle"],
            timeout: TimeSpan.FromSeconds(3));

        if (!enabled)
        {
            // A disabled lifecycle registers none of its services and never binds the rest of its
            // section, so no other lifecycle value can stop the pod from starting.
            builder.Services.AddSingleton(new AccessTelemetryOptions());
            if (!enabledValueConvertible)
            {
                builder.Services.AddHostedService<AccessTelemetryLifecycleEnabledValueWarning>();
            }

            return;
        }

        // Enabled: bind the full section. A malformed value still fails composition fast.
        AccessTelemetryOptions options = section.Get<AccessTelemetryOptions>() ?? new AccessTelemetryOptions();
        builder.Services.AddSingleton(options);
        AccessTelemetryOptions registrationOptions =
            options.RetentionSource == RetentionConfigurationSource.DaprConfiguration && options.Retention is null
                ? options with { Retention = AccessTelemetryOptions.DefaultRetention }
                : options;
        AccessTelemetryOptionsValidationResult registrationValidation = AccessTelemetryOptionsValidator.Validate(
            registrationOptions,
            builder.Environment.EnvironmentName);
        if (!registrationValidation.IsValid)
        {
            status.PublishTerminal(AccessTelemetryReason.ConfigurationInvalid);
            return;
        }

        builder.Services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        builder.Services.TryAddSingleton<MonotonicRecordIdGenerator>();
        builder.Services.AddSingleton<AccessTelemetryWriterIdentity>();
        builder.Services.AddSingleton(new BoundedAccessTelemetryQueue(options.QueueRecordLimit, options.QueueByteLimit));
        builder.Services.AddSingleton<AccessTelemetrySanitizerAccessor>();
        builder.Services.AddSingleton<AccessTelemetryLifecycleLoggerProvider>();
        builder.Services.AddSingleton<ILoggerProvider>(services => services.GetRequiredService<AccessTelemetryLifecycleLoggerProvider>());
        builder.Services.AddKeyedSingleton<HttpClient>(
            "access-telemetry-lifecycle",
            (_, _) => AccessTelemetryDaprHttpClientFactory.Create(options.LifecycleAppId));
        builder.Services.AddKeyedSingleton<HttpClient>(
            "access-telemetry-clock",
            (_, _) => AccessTelemetryDaprHttpClientFactory.Create(options.ClockAppId));
        builder.Services.AddSingleton<IAccessTelemetryClockEvidenceProvider>(services => new DaprAccessTelemetryClockEvidenceProvider(
            services.GetRequiredKeyedService<HttpClient>("access-telemetry-clock"),
            options,
            services.GetRequiredService<TimeProvider>(),
            services.GetRequiredService<AccessTelemetryWriterIdentity>()));
        builder.Services.AddSingleton<IAccessTelemetryDeliveryClient>(services => new DaprAccessTelemetryDeliveryClient(
            services.GetRequiredKeyedService<HttpClient>("access-telemetry-lifecycle"),
            services.GetRequiredService<IAccessTelemetryClockEvidenceProvider>(),
            options,
            services.GetRequiredService<AccessTelemetryWriterIdentity>()));
        builder.Services.AddSingleton<IAccessTelemetryHeartbeatClient>(services => new DaprAccessTelemetryHeartbeatClient(
            services.GetRequiredKeyedService<HttpClient>("access-telemetry-lifecycle"),
            services.GetRequiredService<IAccessTelemetryClockEvidenceProvider>()));
        builder.Services.AddHostedService<AccessTelemetryLifecycleBootstrapService>();
        builder.Services.AddHostedService<AccessTelemetryDeliveryWorker>();
        builder.Services.AddHostedService<AccessTelemetryHeartbeatWorker>();
    }

    /// <summary>Reads only the lifecycle switch.</summary>
    /// <param name="section">The lifecycle configuration section.</param>
    /// <param name="enabled">
    /// <see langword="true"/> only for a value <see cref="bool.TryParse(string?, out bool)"/> reads as true; an absent
    /// or unconvertible value is disabled.
    /// </param>
    /// <returns>
    /// <see langword="false"/> when a value is present but is not a Boolean, including an empty or whitespace value;
    /// only a <see langword="null"/> value counts as absent.
    /// </returns>
    private static bool TryReadAccessTelemetryLifecycleEnabled(IConfigurationSection section, out bool enabled)
    {
        string? configured = section[nameof(AccessTelemetryOptions.Enabled)];
        if (configured is null)
        {
            enabled = false;
            return true;
        }

        return bool.TryParse(configured, out enabled);
    }

    /// <summary>Composes the supported SDK gateway and workload authority without forwarding user credentials.</summary>
    internal static void AddMemoriesEventStoreGateway(this WebApplicationBuilder builder)
    {
        // The base address defaults to Dapr sidecar service invocation for the "eventstore" app so
        // deployments only need configuration when the gateway is reached directly.
        builder.Services.AddEventStoreWorkloadAssertionIssuer(builder.Configuration, options =>
        {
            options.Workload = string.IsNullOrWhiteSpace(options.Workload)
                ? DefaultGatewayWorkload
                : options.Workload.Trim();
        });
        (Uri baseAddress, string appId) = ResolveGatewayRouting(builder.Configuration);
        string audience = ResolveGatewayAudience(builder.Configuration);
        IHttpClientBuilder gateway = builder.Services.AddEventStoreGatewayClient(options => options.BaseAddress = baseAddress)
#if HEXALITH_EVENTSTORE_MULTI_DOMAIN_WORKLOAD
            .AddEventStoreGatewayMultiDomainWorkloadTransport([MemoriesDomain.Tenants, MemoriesDomain.Cases, MemoriesDomain.MemoryUnits],
                audience)
#else
            // The catalog package exposes only fixed-domain authority. Keep the package
            // build valid and fail closed for case/unit operations until owner publication.
            .AddEventStoreGatewayWorkloadTransport(MemoriesDomain.Tenants,
                audience)
#endif
            ;
        _ = gateway.AddEventStoreDaprServiceInvocation(appId, ResolveDaprApiToken(builder.Configuration));
        builder.Services.AddKeyedSingleton<IEventStoreGatewayClient>(
            EventStoreMemoriesCommandStore.MemoryUnitsStatusClientKey,
            static (services, _) =>
            {
                IHttpClientFactory httpClientFactory = services.GetRequiredService<IHttpClientFactory>();
                IOptions<EventStoreGatewayClientOptions> options = services.GetRequiredService<IOptions<EventStoreGatewayClientOptions>>();
                IEventStoreGatewayWorkloadAssertionSource? assertionSource = services.GetService<IEventStoreGatewayWorkloadAssertionSource>();
                IEventStoreGatewayWorkloadAssertionSource? singleDomainAssertions = assertionSource is null
                    ? null
                    : new SingleDomainWorkloadAssertionAdapter(assertionSource, MemoriesDomain.MemoryUnits);
                return new MemoryUnitsStatusGatewayClient(
                    httpClientFactory,
                    nameof(IEventStoreGatewayClient),
                    options,
                    singleDomainAssertions);
            });
#if HEXALITH_EVENTSTORE_MULTI_DOMAIN_WORKLOAD
        (string? proofKey, string? commandKeyName) = ResolveCommandProofKey(builder.Configuration);
        if (proofKey is not null && commandKeyName is not null)
        {
            _ = BoundProofKeyValidator.ValidatePrivateKey(proofKey, commandKeyName);
            _ = gateway.AddEventStoreGatewayBoundCommandProof(
                ResolveGatewayWorkload(builder.Configuration),
                proofKey.Trim(),
                [MemoriesDomain.Tenants, MemoriesDomain.Cases, MemoriesDomain.MemoryUnits]);
        }
#endif
    }

    /// <summary>Registers native tenant reads with the command gateway's defaults.</summary>
    internal static IHttpClientBuilder AddMemoriesTenantAdmissionReader(this WebApplicationBuilder builder)
    {
        const string readGatewayAppId = "EventStore:Gateway:AppId";
        const string gatewayWorkload = "Authentication:WorkloadIssuer:Workload";
        if (builder.Configuration.GetValue<bool>("TrustedInternalAdmission:Enabled")
            || !builder.Configuration.GetValue<bool>("Memories:Testing:UseInMemoryCommandStore"))
        {
            var defaults = new Dictionary<string, string?>(StringComparer.Ordinal);
            string? configuredReadAppId = builder.Configuration[readGatewayAppId];
            if (string.IsNullOrWhiteSpace(configuredReadAppId))
            {
                defaults[readGatewayAppId] = ResolveGatewayRouting(builder.Configuration).AppId;
            }
            else if (!string.Equals(configuredReadAppId, configuredReadAppId.Trim(), StringComparison.Ordinal))
            {
                defaults[readGatewayAppId] = configuredReadAppId.Trim();
            }

            // The SDK binds stream-read proofs to the configured issuer workload.
            string? configuredWorkload = builder.Configuration[gatewayWorkload];
            if (string.IsNullOrWhiteSpace(configuredWorkload))
            {
                defaults[gatewayWorkload] = DefaultGatewayWorkload;
            }
            else if (!string.Equals(configuredWorkload, configuredWorkload.Trim(), StringComparison.Ordinal))
            {
                defaults[gatewayWorkload] = configuredWorkload.Trim();
            }

            if (builder.Configuration["DAPR_HTTP_ENDPOINT"] is { } rawEndpoint)
            {
                if (string.IsNullOrWhiteSpace(rawEndpoint))
                {
                    defaults["DAPR_HTTP_ENDPOINT"] = null;
                }
                else if (!string.Equals(rawEndpoint, rawEndpoint.Trim(), StringComparison.Ordinal))
                {
                    defaults["DAPR_HTTP_ENDPOINT"] = rawEndpoint.Trim();
                }
            }

            if (builder.Configuration["DAPR_HTTP_PORT"] is { } rawPort)
            {
                if (string.IsNullOrWhiteSpace(rawPort))
                {
                    defaults["DAPR_HTTP_PORT"] = null;
                }
                else if (!string.Equals(rawPort, rawPort.Trim(), StringComparison.Ordinal))
                {
                    defaults["DAPR_HTTP_PORT"] = rawPort.Trim();
                }
            }

            if (defaults.Count > 0)
            {
                builder.Configuration.AddInMemoryCollection(defaults);
            }

            builder.Services.AddOptions<EventStoreGatewayClientOptions>().ValidateOnStart();
            builder.Services.TryAddEnumerable(
                ServiceDescriptor.Singleton<IValidateOptions<EventStoreGatewayClientOptions>, BoundProofConfigurationStartupValidator>());
        }

        IHttpClientBuilder authoritativeReads = builder.Services.AddEventStoreGatewayAuthoritativeEventStreamReader(
            MemoriesDomain.Tenants, ResolveGatewayAudience(builder.Configuration));
        ServiceDescriptor? readerDescriptor = builder.Services.LastOrDefault(static descriptor =>
            !descriptor.IsKeyedService && descriptor.ServiceType == typeof(IAuthoritativeEventStreamReader));
        if (readerDescriptor?.ImplementationFactory is { } innerReaderFactory)
        {
            _ = builder.Services.Remove(readerDescriptor);
            builder.Services.Add(ServiceDescriptor.Describe(
                typeof(IAuthoritativeEventStreamReader),
                provider =>
                {
                    var inner = (IAuthoritativeEventStreamReader)innerReaderFactory(provider);
                    if (inner is LoggingAuthoritativeEventStreamReader)
                    {
                        return inner;
                    }

                    ILogger<LoggingAuthoritativeEventStreamReader> logger =
                        provider.GetService<ILogger<LoggingAuthoritativeEventStreamReader>>()
                        ?? NullLogger<LoggingAuthoritativeEventStreamReader>.Instance;
                    return new LoggingAuthoritativeEventStreamReader(inner, logger);
                },
                readerDescriptor.Lifetime));
        }

        authoritativeReads.ConfigureHttpClient((provider, client) =>
        {
            IConfiguration configuration = provider.GetRequiredService<IConfiguration>();
            if (string.IsNullOrWhiteSpace(configuration["DAPR_HTTP_ENDPOINT"])
                && HasConfiguredCommandGatewayBaseAddress(configuration))
            {
                client.BaseAddress = ResolveGatewayRouting(configuration).Address;
            }
        });
        return authoritativeReads;
    }

    /// <summary>Resolves the trimmed workload identity for EventStore assertions and bound proofs, defaulting to <c>memories</c>.</summary>
    /// <param name="configuration">The application configuration.</param>
    /// <returns>The effective workload identity.</returns>
    internal static string ResolveGatewayWorkload(IConfiguration configuration)
    {
        string? configured = configuration["Authentication:WorkloadIssuer:Workload"];
        return string.IsNullOrWhiteSpace(configured) ? DefaultGatewayWorkload : configured.Trim();
    }

    /// <summary>Resolves the EventStore gateway audience from primary or legacy configuration, defaulting to <c>eventstore</c>.</summary>
    /// <param name="configuration">The application configuration.</param>
    /// <returns>The effective gateway audience.</returns>
    internal static string ResolveGatewayAudience(IConfiguration configuration)
    {
        string? primary = configuration["EventStore:CommandGateway:Audience"];
        if (!string.IsNullOrWhiteSpace(primary))
        {
            return primary.Trim();
        }

        string? legacy = configuration["EventStoreIntegration:CommandGateway:Audience"];
        return string.IsNullOrWhiteSpace(legacy) ? DefaultGatewayAudience : legacy.Trim();
    }

    /// <summary>Resolves the active bound-command PKCS#8 private key and its owning configuration key name.</summary>
    /// <param name="configuration">The application configuration.</param>
    /// <returns>The configured raw key and configuration key name, or <see langword="null"/> values when absent or whitespace.</returns>
    internal static (string? RawKey, string? ConfigKeyName) ResolveCommandProofKey(IConfiguration configuration)
    {
        string? primary = configuration[BoundProofKeyValidator.CommandPrivateKeyConfigKey];
        if (!string.IsNullOrWhiteSpace(primary))
        {
            return (primary, BoundProofKeyValidator.CommandPrivateKeyConfigKey);
        }

        string? legacy = configuration[BoundProofKeyValidator.LegacyCommandPrivateKeyConfigKey];
        if (!string.IsNullOrWhiteSpace(legacy))
        {
            return (legacy, BoundProofKeyValidator.LegacyCommandPrivateKeyConfigKey);
        }

        return (null, null);
    }

    /// <summary>Validates EventStore gateway routing, Dapr endpoint/port settings, app IDs, and workload identity.</summary>
    /// <param name="configuration">The application configuration.</param>
    internal static void ValidateGatewayConfiguration(IConfiguration configuration)
    {
        _ = ResolveGatewayRouting(configuration);

        string? readGatewayAppId = configuration["EventStore:Gateway:AppId"];
        if (!string.IsNullOrWhiteSpace(readGatewayAppId))
        {
            ValidateAppId(readGatewayAppId.Trim(), "EventStore:Gateway:AppId");
        }

        string? configuredEndpoint = configuration["DAPR_HTTP_ENDPOINT"];
        if (!string.IsNullOrWhiteSpace(configuredEndpoint))
        {
            _ = ValidateDaprHttpEndpoint(configuredEndpoint.Trim());
        }

        string? configuredPort = configuration["DAPR_HTTP_PORT"];
        if (!string.IsNullOrWhiteSpace(configuredPort))
        {
            _ = ValidateDaprHttpPort(configuredPort.Trim());
        }

        string workload = ResolveGatewayWorkload(configuration);
        if (workload.Length > MaximumWorkloadLength)
        {
            throw new InvalidOperationException(
                $"Configuration key 'Authentication:WorkloadIssuer:Workload' must be at most {MaximumWorkloadLength} characters.");
        }
    }

    /// <summary>Resolves the EventStore gateway base URI and target Dapr application ID from configuration.</summary>
    /// <param name="configuration">The application configuration.</param>
    /// <returns>The normalized gateway origin URI and Dapr application ID.</returns>
    internal static (Uri Address, string AppId) ResolveGatewayRouting(IConfiguration configuration)
    {
        string? target = FirstNonWhiteSpace(
            configuration["EventStore:CommandGateway:AppId"],
            configuration["EventStoreIntegration:CommandGateway:AppId"]);
        string? configured = FirstNonWhiteSpace(
            configuration["EventStore:CommandGateway:BaseAddress"],
            configuration["EventStoreIntegration:CommandGateway:BaseAddress"]);

        Uri address;
        if (configured is not null)
        {
            string normalizedBase = configured.TrimEnd('/') + "/";
            if (!Uri.TryCreate(normalizedBase, UriKind.Absolute, out Uri? parsedAddress)
                || (parsedAddress.Scheme != Uri.UriSchemeHttp && parsedAddress.Scheme != Uri.UriSchemeHttps)
                || !string.IsNullOrEmpty(parsedAddress.UserInfo)
                || !string.IsNullOrEmpty(parsedAddress.Query)
                || !string.IsNullOrEmpty(parsedAddress.Fragment))
            {
                throw new InvalidOperationException(
                    "The configured EventStore command gateway base address must be an absolute HTTP or HTTPS URI without user info, query, or fragment.");
            }

            address = parsedAddress;
            const string invocation = "/v1.0/invoke/";
            int marker = address.AbsolutePath.IndexOf(invocation, StringComparison.Ordinal);
            if (marker >= 0)
            {
                string tail = address.AbsolutePath[(marker + invocation.Length)..];
                string[] parts = tail.Split('/');
                if (parts.Length != 3 || parts[1] != "method" || parts[2].Length != 0 || parts[0].Length == 0)
                {
                    throw new InvalidOperationException("The legacy EventStore invocation base address is not an exact application method root.");
                }

                string legacyTarget = Uri.UnescapeDataString(parts[0]);
                if (target is not null && !string.Equals(target, legacyTarget, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("The configured EventStore application conflicts with its legacy invocation base address.");
                }

                target = legacyTarget;
                address = new UriBuilder(address) { Path = address.AbsolutePath[..(marker + 1)], Query = string.Empty, Fragment = string.Empty }.Uri;
            }
        }
        else
        {
            string? endpoint = FirstNonWhiteSpace(configuration["DAPR_HTTP_ENDPOINT"]);
            if (endpoint is not null)
            {
                address = ValidateDaprHttpEndpoint(endpoint);
            }
            else
            {
                string effectivePortText = FirstNonWhiteSpace(configuration["DAPR_HTTP_PORT"]) ?? DefaultDaprHttpPort;
                int port = ValidateDaprHttpPort(effectivePortText);
                address = new Uri($"http://localhost:{port}/");
            }
        }

        string resolvedAppId = target ?? DefaultGatewayAppId;
        ValidateAppId(resolvedAppId, "EventStore:CommandGateway:AppId");
        return (address, resolvedAppId);
    }

    private static bool HasConfiguredCommandGatewayBaseAddress(IConfiguration configuration)
        => FirstNonWhiteSpace(
            configuration["EventStore:CommandGateway:BaseAddress"],
            configuration["EventStoreIntegration:CommandGateway:BaseAddress"]) is not null;

    private static string? ResolveDaprApiToken(IConfiguration configuration)
    {
        string? configured = configuration["DAPR_API_TOKEN"];
        return string.IsNullOrWhiteSpace(configured) ? null : configured;
    }

    private static string? FirstNonWhiteSpace(params string?[] candidates)
    {
        foreach (string? candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return candidate.Trim();
            }
        }

        return null;
    }

    private static int ValidateDaprHttpPort(string portText)
    {
        if (!int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out int port)
            || port is < 1 or > 65535)
        {
            throw new InvalidOperationException("Configuration key 'DAPR_HTTP_PORT' must be an integer port number between 1 and 65535.");
        }

        return port;
    }

    private static Uri ValidateDaprHttpEndpoint(string endpoint)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out Uri? address)
            || address.Scheme != Uri.UriSchemeHttp
            || !string.IsNullOrEmpty(address.UserInfo)
            || !string.IsNullOrEmpty(address.Query)
            || !string.IsNullOrEmpty(address.Fragment)
            || address.AbsolutePath != "/")
        {
            throw new InvalidOperationException(
                "Configuration key 'DAPR_HTTP_ENDPOINT' must be an absolute HTTP root origin without user info, path, query, or fragment.");
        }

        return address;
    }

    private static void ValidateAppId(string appId, string configKeyName)
    {
        if (string.IsNullOrWhiteSpace(appId)
            || appId.Any(static character => !char.IsAsciiLetterOrDigit(character) && character is not '-' and not '.' and not '_'))
        {
            throw new InvalidOperationException(
                $"Configuration key '{configKeyName}' must contain only ASCII letters, digits, hyphens, dots, or underscores.");
        }
    }

}
