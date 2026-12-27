using Dapr.AspNetCore;
using Dapr.Actors;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Endpoints;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Hosting;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.NaturalLanguage;
using Hexalith.Memories.Server.Telemetry;
using Hexalith.Memories.Server.Telemetry.AccessTelemetryLifecycle;
using Hexalith.Memories.ServiceDefaults;
using Hexalith.Memories.ServiceDefaults.Security;
using Hexalith.Memories.Telemetry;

using Microsoft.Extensions.Options;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddMemoriesServerServices();
#if MEMORIES_CANDIDATE
if (!builder.Environment.IsDevelopment())
{
    throw new InvalidOperationException("The private Memories candidate requires Development.");
}

// Exercise real syntactic indexing without contacting an external embedding provider.
builder.Configuration["Memories:Testing:UseFakeEmbedding"] = "true";
builder.Services.AddHostedService<CandidateCaseFixture>();
#endif
#if HEXALITH_DEVELOPMENT_CATALOG_SOURCE
Hexalith.EventStore.ServiceDefaults.Routing.DevelopmentRouteCatalogBootstrap.AddEventStoreDevelopmentRouteCatalogBootstrap(
    builder.Services, builder.Configuration, async (services, token) =>
    {
        var actual = await Hexalith.EventStore.ServiceDefaults.Routing.DevelopmentRouteCatalogInputs.CaptureAsync(
            builder.Configuration, builder.Configuration["EventStore:DomainService:AppId"] ?? "memories", [], [], [], [], [], token)
            .ConfigureAwait(false);
        if (actual.DeclaredInvocations is not { Count: > 0 })
        {
            return actual;
        }

        // Observe the mapped probe independently of the requested ACL. No SDK operations are enrolled.
        var probes = services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => string.Equals(endpoint.RoutePattern.RawText, Hexalith.Memories.ServiceDefaults.Health.HealthEndpointPaths.DaprApiHealth, StringComparison.OrdinalIgnoreCase))
            .Select(endpoint => new Hexalith.EventStore.Contracts.Routing.RouteCatalogReceiverEndpoint(
                endpoint.RoutePattern.RawText!,
                endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [],
                null,
                endpoint.Metadata.GetOrderedMetadata<Microsoft.AspNetCore.Authorization.IAuthorizeData>().Select(data => data.Policy ?? string.Empty).ToArray(),
                endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAllowAnonymous>() is not null,
                endpoint.RoutePattern.Parameters.Count > 0,
                false))
            .ToArray();
        return actual with { ReceiverSurface = new("development-health-v1", probes) };
    });
#endif

WebApplication app = builder.Build();

RetryPolicyBuilder.Initialize(app.Services.GetRequiredService<IOptions<IngestionSettings>>().Value);

// Story 9.2 Task 5.7: publish the NL options snapshot so IngestionWorkflow can read
// PersistInMetadata without constructor injection (DAPR activates workflows via new()).
NaturalLanguageDescriptionOptionsSnapshot.Initialize(
    app.Services.GetRequiredService<IOptions<NaturalLanguageDescriptionOptions>>());

app.UseMiddleware<DaprApplicationTokenMiddleware>();
PubSubTransportBinding pubSubBinding = app.Services.GetRequiredService<PubSubTransportBinding>();
app.Use(async (context, next) =>
{
    if (context.Request.Path.Equals("/events/ingest", StringComparison.OrdinalIgnoreCase))
    {
        if (pubSubBinding.Callback is null || context.GetEndpoint() != pubSubBinding.Callback
            || !context.Request.Path.Equals("/events/ingest", StringComparison.Ordinal))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        if (!DaprApplicationTokenMiddleware.IsVerified(context))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
    }
    else if (pubSubBinding.Callback is null
        && context.GetEndpoint()?.Metadata.Contains(EventStoreSubscriptionStartup.DiscoveryEndpointMarker) == true)
    {
        await context.Response.WriteAsJsonAsync(Array.Empty<object>(), context.RequestAborted);
        return;
    }

    await next(context);
});
app.MapDefaultEndpoints();
// Dapr actor runtime endpoints are sidecar-facing infrastructure routes, not API routes.
// ServerEndpointAuthorizationTests guards this anonymous exception against broad route drift.
app.MapActorsHandlers().AllowAnonymous();

app.UseExceptionHandler();
// Story 9.1: DAPR pub/sub subscription middleware order. UseCloudEvents() is a no-op for plain-JSON
// requests (guards the /api/v1/ingest POST from accidental envelope unwrapping). EventStore now supplies
// environment-backed topic metadata on the controller action, so the canonical MapSubscribeHandler()
// route emits the resolved topic without a handwritten /dapr/subscribe endpoint.
app.UseMiddleware<Hexalith.Memories.EventStore.CloudEventEnvelopeCaptureMiddleware>();
app.UseCloudEvents();
// Preserve normal 404 semantics for unmatched API paths before the fallback authorization policy runs.
// This is especially important for the intentional V1 cutover: unversioned REST paths are not aliases and
// must not be mistaken for mapped endpoints merely because fallback authentication would otherwise challenge.
app.Use(async (context, next) =>
{
    if (context.GetEndpoint() is null && context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    await next(context);
});
app.UseAuthentication();
app.UseMiddleware<TrustedInternalAdmissionMiddleware>();
app.UseAuthorization();
app.UseMiddleware<TenantAuthorizationMiddleware>();
app.UseRateLimiter();
app.MapControllers();
if (!app.Configuration.GetValue<bool>("Dapr:DeclarativeSubscriptions"))
{
    app.MapSubscribeHandler().AllowAnonymous().WithMetadata(EventStoreSubscriptionStartup.DiscoveryEndpointMarker);
}

TelemetrySnapshotCache telemetrySnapshotCache = app.Services.GetRequiredService<TelemetrySnapshotCache>();
MemoriesMeter.EnsureObservableGaugesCreated(
    telemetrySnapshotCache.GetIndexSizeMeasurements,
    telemetrySnapshotCache.GetQueueDepthMeasurements,
    telemetrySnapshotCache.GetNaturalLanguageEmbeddingQueueDepthMeasurements,
    telemetrySnapshotCache.GetNaturalLanguageEmbeddingQueueBytesMeasurements);

// Story 9.3 — handler registry per-tenant count gauge. Reads the singleton routing options directly
// (no Redis round-trip) — the gauge reports HOW MANY sources are registered per tenant, which is a
// pure function of TenantEventRoutingOptions.SourceToTenantMap.
IOptionsMonitor<Hexalith.Memories.EventStore.TenantEventRoutingOptions> handlerRoutingOptions =
    app.Services.GetRequiredService<IOptionsMonitor<Hexalith.Memories.EventStore.TenantEventRoutingOptions>>();
MemoriesMeter.EnsureHandlerGaugeCreated(() =>
{
    Hexalith.Memories.EventStore.TenantEventRoutingOptions options = handlerRoutingOptions.CurrentValue;
    return options.SourceToTenantMap
        .GroupBy(kvp => kvp.Value, StringComparer.Ordinal)
        .Select(g => new System.Diagnostics.Metrics.Measurement<int>(
            g.Count(),
            new KeyValuePair<string, object?>("tenant_id", g.Key)))
        .ToList();
});

app.MapIngestionEndpoints();
app.MapSourceInventoryEndpoints();
app.MapSourceInventoryQualificationEndpoints();
app.MapTenantLifecycleEndpoints();
app.MapExportEndpoints();
app.MapImportEndpoints();
app.MapConsistencyEndpoints();
app.MapCasesEndpoints();
app.MapSearchEndpoints();
app.MapGraphEndpoints();
app.MapDerivedStoreEndpoints();
app.MapAccessTelemetryQualificationEndpoint();
EventStoreSubscriptionStartup.Validate(app);

app.Run();

// Story 7.5 Rev 1.3 (Task 11.1/11.2): partial Program sentinel enables
// WebApplicationFactory<Program> to reference the top-level-statement program
// class by name from the Server.Tests project (InternalsVisibleTo is already
// granted on Server.csproj). Do NOT add members here — keep it empty.
#pragma warning disable SA1649, SA1402 // file-name-match + one-type-per-file: top-level statement convention
public partial class Program { }
#pragma warning restore SA1649, SA1402
