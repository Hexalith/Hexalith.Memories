// <copyright file="ProviderBoundaryAllowlist.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Architecture;

/// <summary>
/// Explicit ratcheting allowlist for Story 34.37 (NFR15 / AD-8).
/// Entries may only shrink as follow-up stories (34.59 and 34.61) extract provider access into
/// <c>Adapters.Redis</c> and <c>Adapters.FalkorDb</c>. Growing <see cref="Entries"/> or leaving
/// stale entries fails <see cref="ProviderBoundaryGuardTests"/>.
/// </summary>
internal static class ProviderBoundaryAllowlist
{
    /// <summary>Maximum number of allowlisted legacy files permitted outside composition roots and adapter namespaces.</summary>
    internal const int MaximumAllowedFiles = 109;

    /// <summary>Directory prefix reserved for Redis / RediSearch / Redis Vector adapters.</summary>
    internal const string RedisAdapterDirectoryPrefix = "Adapters/Redis/";

    /// <summary>Directory prefix reserved for FalkorDB adapters.</summary>
    internal const string FalkorDbAdapterDirectoryPrefix = "Adapters/FalkorDb/";

    /// <summary>Namespace reserved for Redis / RediSearch / Redis Vector adapters.</summary>
    internal const string RedisAdapterNamespace = "Hexalith.Memories.Server.Adapters.Redis";

    /// <summary>Namespace reserved for FalkorDB adapters.</summary>
    internal const string FalkorDbAdapterNamespace = "Hexalith.Memories.Server.Adapters.FalkorDb";

    /// <summary>Composition-root source files permitted to wire concrete provider connections and adapters.</summary>
    internal static IReadOnlySet<string> CompositionRootFiles { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "Program.cs",
        "Hosting/MemoriesServerServiceCollectionExtensions.cs",
        "Hosting/MemoriesWorkflowRegistration.cs",
    };

    /// <summary>
    /// Sorted list of legacy Server files still referencing <c>StackExchange.Redis</c>, <c>NRedisStack</c>,
    /// or <c>NFalkorDB</c>. Contains zero <c>Search/</c> or <c>Consistency/</c> entries.
    /// </summary>
    internal static IReadOnlyList<ProviderBoundaryAllowlistEntry> Entries { get; } =
    [
        new("Activities/Cases/CleanupCaseProjectionActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Cases/DeleteCaseProjectionActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Cases/DeleteMemoryUnitProjectionActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Cases/MarkCaseDeletingActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Cases/ProjectAnnotationGraphActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Cases/ProjectCaseGraphActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Cases/ProjectCaseHashActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Indexing/CheckMemoryUnitExistsActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Indexing/CleanupGraphActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Indexing/CleanupSemanticActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Indexing/CleanupSyntacticActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Indexing/EnumerateMemoryUnitIdsActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Indexing/IndexGraphActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Indexing/IndexNaturalLanguageSemanticActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Indexing/IndexSemanticActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Indexing/IndexSemanticChunksActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Indexing/IndexSyntacticActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Indexing/RepairUnitActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Indexing/SyntacticHashProjection.cs", "34.59", "Legacy indexing projection helper."),
        new("Activities/Indexing/VerifyConsistencyActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Ingestion/CheckIdempotencyActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Ingestion/GenerateChunkEmbeddingsActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Ingestion/GenerateEmbeddingActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Ingestion/PersistFailedUnitActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Ingestion/ReleaseDedupKeyIfOwnedActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Ingestion/SaveDedupKeyActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Restore/RestoreDataPlaneActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Restore/RestoreReindexUnitActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Tenants/DeleteFalkorDbBatchActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Tenants/DeleteFalkorDbGraphActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Tenants/DeleteFalkorDbGraphFinalizerActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Tenants/DeleteRediSearchActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Tenants/DeleteRediSearchIndexActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Tenants/DeleteRedisVectorActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Tenants/DeleteRedisVectorIndexActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Tenants/DeleteTenantDataKeysActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Tenants/ProvisionFalkorDbActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Tenants/ProvisionRediSearchActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Tenants/ProvisionRedisVectorActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Activities/Tenants/ProvisioningActivityOwnership.cs", "34.59", "Legacy tenant provisioning helper."),
        new("Activities/Tenants/VerifyTenantActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("Actors/CorpusStatisticsActor.cs", "34.61", "Legacy actor direct Redis call."),
        new("Actors/TenantConfigurationActor.cs", "34.61", "Legacy actor direct Redis call."),
        new("Cases/CaseActivityService.cs", "34.61", "Legacy service direct Redis call."),
        new("Cases/CaseService.cs", "34.61", "Legacy service direct Redis and FalkorDB call."),
        new("DerivedStores/RedisDerivedStoreService.cs", "34.61", "Legacy store direct Redis and FalkorDB call."),
        new("Endpoints/CasesEndpoints.cs", "34.61", "Legacy endpoint Redis exception handling."),
        new("Endpoints/ConsistencyEndpoints.cs", "34.61", "Legacy endpoint Redis exception handling."),
        new("Endpoints/ExportEndpoints.cs", "34.61", "Legacy endpoint Redis exception handling."),
        new("Endpoints/GraphEndpoints.cs", "34.61", "Legacy endpoint Redis exception handling."),
        new("Endpoints/ImportEndpoints.cs", "34.61", "Legacy endpoint Redis exception handling."),
        new("Endpoints/IngestionEndpoints.cs", "34.61", "Legacy endpoint direct Redis call."),
        new("Endpoints/MemoryUnitLookupEndpoint.cs", "34.61", "Legacy endpoint Redis exception handling."),
        new("Endpoints/SearchEndpoints.cs", "34.61", "Legacy endpoint Redis exception and FalkorDB enrichment wiring."),
        new("Endpoints/SearchResultEnrichment.cs", "34.61", "Legacy endpoint FalkorDB annotation enrichment."),
        new("Endpoints/SourceInventoryQualificationEndpoints.cs", "34.61", "Legacy endpoint direct Redis and FalkorDB call."),
        new("Endpoints/TenantDiagnosticsEndpoints.cs", "34.61", "Legacy endpoint direct Redis call."),
        new("Endpoints/TenantLifecycleEndpoints.cs", "34.61", "Legacy endpoint direct Redis call."),
        new("EventStoreIntegration/EventIngestionTelemetryAdapter.cs", "34.61", "Legacy telemetry adapter direct Redis call."),
        new("EventStoreIntegration/RedisPreflightDedupStore.cs", "34.61", "Legacy preflight dedup store direct Redis call."),
        new("EventStoreIntegration/RedisSearchIndexMaintenanceAdapter.cs", "34.61", "Legacy index maintenance adapter direct Redis call."),
        new("Export/TenantExportService.cs", "34.61", "Legacy export service direct Redis and FalkorDB call."),
        new("Graph/GraphQueryBuilder.cs", "34.61", "Legacy Cypher query builder NFalkorDB ResultSet inspection."),
        new("Graph/GraphTraversalService.cs", "34.61", "Legacy graph traversal service direct FalkorDB and Redis call."),
        new("Handlers/HandlerRegistryService.cs", "34.61", "Legacy handler registry direct Redis call."),
        new("HealthChecks/FalkorDbHealthCheck.cs", "34.61", "Legacy health check direct FalkorDB call."),
        new("HealthChecks/RediSearchHealthCheck.cs", "34.61", "Legacy health check direct RediSearch call."),
        new("HealthChecks/RedisVectorHealthCheck.cs", "34.61", "Legacy health check direct Redis Vector call."),
        new("Hosting/OrphanSemanticIndexReconciler.cs", "34.61", "Legacy hosted worker direct Redis call."),
        new("Import/RedisChunkReadStream.cs", "34.61", "Legacy import stream direct Redis call."),
        new("Import/RedisImportStagingStore.cs", "34.61", "Legacy import staging store direct Redis call."),
        new("Import/RestoreTargetGuard.cs", "34.61", "Legacy restore guard direct Redis and FalkorDB call."),
        new("Infrastructure/ITenantIndexReadinessVerifier.cs", "34.61", "Legacy readiness verifier interface exposing IDatabase."),
        new("Infrastructure/IndexSchemaDefinitions.cs", "34.61", "Legacy schema definitions referencing NRedisStack and RedisKey."),
        new("Infrastructure/SemanticKeyFamilyClassifier.cs", "34.61", "Legacy key classifier referencing RedisKey."),
        new("Infrastructure/TenantIndexReadinessVerifier.cs", "34.61", "Legacy readiness verifier direct Redis call."),
        new("Ingestion/DaprWorkflowPayloadStore.cs", "34.61", "Legacy payload store direct Redis call."),
        new("Ingestion/FailedUnitRecord.cs", "34.61", "Legacy failed-unit record referencing HashEntry."),
        new("Ingestion/FailedUnitsRegistry.cs", "34.61", "Legacy failed-units registry direct Redis call."),
        new("Ingestion/GraphPublicationReadGate.cs", "34.61", "Legacy publication read gate direct Redis call."),
        new("Ingestion/GraphSourcePublication.cs", "34.61", "Legacy source publication direct FalkorDB and Redis call."),
        new("Ingestion/IngestDedupReservation.cs", "34.61", "Legacy dedup reservation direct Redis call."),
        new("Ingestion/RedisIngestionWorkflowInFlightRegistry.cs", "34.61", "Legacy in-flight workflow registry direct Redis call."),
        new("Ingestion/RedisProjectionFence.cs", "34.61", "Legacy projection fence direct Redis call."),
        new("Ingestion/RefreshPublicationStore.cs", "34.61", "Legacy refresh publication store direct Redis call."),
        new("Ingestion/SemanticKeyDiscovery.cs", "34.61", "Legacy semantic key discovery direct Redis call."),
        new("Ingestion/SourceInventoryFailureReconciler.cs", "34.61", "Legacy source inventory reconciler direct Redis and FalkorDB call."),
        new("Ingestion/SourceInventoryStore.cs", "34.61", "Legacy source inventory store direct Redis call."),
        new("Ingestion/SourcePublicationVisibility.Revision.cs", "34.61", "Legacy publication visibility revision helper direct Redis call."),
        new("Ingestion/SourcePublicationVisibility.cs", "34.61", "Legacy publication visibility direct Redis call."),
        new("Ingestion/SourceUriMemoryUnitLookup.cs", "34.61", "Legacy source-URI lookup direct Redis call."),
        new("Ingestion/TenantIngestionOwnership.cs", "34.61", "Legacy ingestion ownership direct Redis call."),
        new("Ingestion/UnitOwnershipAuthority.cs", "34.61", "Legacy unit ownership authority direct Redis call."),
        new("Ingestion/WorkflowPayloadLedger.cs", "34.61", "Legacy payload ledger direct Redis call."),
        new("Migration/EmbeddingMigrationMarkerReader.cs", "34.61", "Legacy migration marker reader direct Redis call."),
        new("Migration/OwnedEmbeddingMigrationMarker.cs", "34.61", "Legacy migration marker helper direct Redis call."),
        new("Migration/RedisEmbeddingMigrationStore.Recovery.cs", "34.61", "Legacy migration store recovery direct Redis call."),
        new("Migration/RedisEmbeddingMigrationStore.cs", "34.61", "Legacy migration store direct RediSearch and Redis call."),
        new("Migration/RedisNaturalLanguageNamespaceMigrator.cs", "34.61", "Legacy NL namespace migrator direct Redis call."),
        new("Migrations/IsStubBackfillMigration.cs", "34.61", "Legacy graph migration direct FalkorDB and Redis call."),
        new("NaturalLanguage/FailedNaturalLanguageEmbeddingRegistry.cs", "34.61", "Legacy NL retry registry direct Redis call."),
        new("NaturalLanguage/NaturalLanguageEmbeddingRetryHostedService.cs", "34.61", "Legacy NL retry worker direct Redis call."),
        new("NaturalLanguage/RetryBackpressureStore.cs", "34.61", "Legacy NL retry backpressure store direct Redis call."),
        new("NaturalLanguage/RetryNaturalLanguageEmbeddingActivity.cs", "34.59", "Legacy workflow activity provider call."),
        new("NaturalLanguage/RetryWorkflowHistory.cs", "34.61", "Legacy NL retry workflow history direct Redis call."),
        new("Telemetry/EmbeddingMigrationMarkerMonitor.cs", "34.61", "Legacy telemetry monitor direct Redis call."),
        new("Tenants/TenantIsolationVerifier.IsolationScanEvidence.cs", "34.61", "Legacy isolation scan evidence direct Redis call."),
        new("Tenants/TenantIsolationVerifier.cs", "34.61", "Legacy tenant isolation verifier direct Redis call."),
        new("Tenants/TenantMetricsService.cs", "34.61", "Legacy tenant metrics service direct Redis and FalkorDB call."),
    ];
}
