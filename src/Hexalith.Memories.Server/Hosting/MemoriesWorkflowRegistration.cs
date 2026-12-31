// <copyright file="MemoriesWorkflowRegistration.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Hosting;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Activities.Restore;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.DerivedStores;
using Hexalith.Memories.Server.Admission;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.NaturalLanguage;
using Hexalith.Memories.Server.Workflows;

using Microsoft.Extensions.DependencyInjection.Extensions;

/// <summary>Registers the workflows and activities supported by the Memories Server.</summary>
internal static class MemoriesWorkflowRegistration
{
    /// <summary>Registers the Server workflow runtime and client.</summary>
    internal static void AddMemoriesWorkflows(this IServiceCollection services)
    {
        services.AddDaprWorkflow(options =>
        {
            options.RegisterActivity<AuthorizedActivity<StartAdmittedWorkActivity>>(nameof(StartAdmittedWorkActivity));
            options.RegisterActivity<AuthorizedActivity<StartAdmittedWorkBatchActivity>>(nameof(StartAdmittedWorkBatchActivity));
            options.RegisterActivity<AuthorizedActivity<CompleteAdmittedWorkActivity>>(nameof(CompleteAdmittedWorkActivity));
            options.RegisterActivity<AuthorizedActivity<CompleteAdmittedWorkBatchActivity>>(nameof(CompleteAdmittedWorkBatchActivity));
            options.RegisterActivity<AuthorizedActivity<ExtractContentActivity>>(nameof(ExtractContentActivity));
            options.RegisterActivity<AuthorizedActivity<GenerateEmbeddingActivity>>(nameof(GenerateEmbeddingActivity));
            options.RegisterActivity<AuthorizedActivity<GenerateChunkEmbeddingsActivity>>(nameof(GenerateChunkEmbeddingsActivity));
            options.RegisterActivity<AuthorizedActivity<IndexSyntacticActivity>>(nameof(IndexSyntacticActivity));
            options.RegisterActivity<AuthorizedActivity<IndexSemanticActivity>>(nameof(IndexSemanticActivity));
            options.RegisterActivity<AuthorizedActivity<IndexSemanticChunksActivity>>(nameof(IndexSemanticChunksActivity));
            options.RegisterActivity<AuthorizedActivity<IndexGraphActivity>>(nameof(IndexGraphActivity));

            // Story 9.2 Task 2.6: NL description activity (dual-embedding pipeline, SourceType.Event).
            options.RegisterActivity<AuthorizedActivity<GenerateNaturalLanguageDescriptionActivity>>(nameof(GenerateNaturalLanguageDescriptionActivity));

            // Story 9.2 Task 4.4: NL semantic index activity (writes to {tenant}:memories:vec:nl).
            options.RegisterActivity<AuthorizedActivity<IndexNaturalLanguageSemanticActivity>>(nameof(IndexNaturalLanguageSemanticActivity));

            // Story 9.2 Task 5.4: enqueue activity for the degraded path (LLM unavailable → queue for retry).
            options.RegisterActivity<AuthorizedActivity<QueueNaturalLanguageEmbeddingRetryActivity>>(nameof(QueueNaturalLanguageEmbeddingRetryActivity));

            // Story 9.2 Task 8.4a: retry guard activity that prevents recreating orphan NL hashes after delete/rollback.
            options.RegisterActivity<AuthorizedActivity<CheckMemoryUnitExistsActivity>>(nameof(CheckMemoryUnitExistsActivity));

            // Story 9.2 Task 8.4: retry workflow that re-runs NL description + embedding + index.
            options.RegisterActivity<AuthorizedActivity<RetryNaturalLanguageEmbeddingActivity>>(nameof(RetryNaturalLanguageEmbeddingActivity));
            options.RegisterWorkflow<AuthorizedWorkflow<NaturalLanguageEmbeddingRetryWorkflow>>(nameof(NaturalLanguageEmbeddingRetryWorkflow));

            options.RegisterWorkflow<AuthorizedWorkflow<IngestionWorkflow>>(nameof(IngestionWorkflow));
            options.RegisterWorkflow<AuthorizedWorkflow<DerivedStoreCorrectionWorkflow>>(nameof(DerivedStoreCorrectionWorkflow));
            options.RegisterActivity<AuthorizedActivity<PromoteDerivedStoreSourceArtifactActivity>>(nameof(PromoteDerivedStoreSourceArtifactActivity));
            options.RegisterActivity<AuthorizedActivity<ApplyDerivedStoreCorrectionActivity>>(nameof(ApplyDerivedStoreCorrectionActivity));
            options.RegisterWorkflow<AuthorizedWorkflow<CaseCreationProjectionWorkflow>>(nameof(CaseCreationProjectionWorkflow));
            options.RegisterWorkflow<AuthorizedWorkflow<AnnotationProjectionWorkflow>>(nameof(AnnotationProjectionWorkflow));
            options.RegisterWorkflow<AuthorizedWorkflow<MemoryUnitDeletionProjectionWorkflow>>(nameof(MemoryUnitDeletionProjectionWorkflow));
            options.RegisterWorkflow<AuthorizedWorkflow<CaseDeletionProjectionWorkflow>>(nameof(CaseDeletionProjectionWorkflow));
            options.RegisterActivity<AuthorizedActivity<ValidateContentActivity>>(nameof(ValidateContentActivity));
            options.RegisterActivity<AuthorizedActivity<CheckIdempotencyActivity>>(nameof(CheckIdempotencyActivity));
            options.RegisterActivity<AuthorizedActivity<RecordSourceInventoryOutputActivity>>(nameof(RecordSourceInventoryOutputActivity));
            options.RegisterActivity<AuthorizedActivity<RecordSourceInventoryCandidateActivity>>(nameof(RecordSourceInventoryCandidateActivity));
            options.RegisterActivity<AuthorizedActivity<PauseSourceInventoryProducerActivity>>(nameof(PauseSourceInventoryProducerActivity));
            options.RegisterActivity<AuthorizedActivity<AdmitSourceInventoryActivity>>(nameof(AdmitSourceInventoryActivity));
            options.RegisterActivity<AuthorizedActivity<SetSourceInventorySchedulingActivity>>(nameof(SetSourceInventorySchedulingActivity));
            options.RegisterActivity<AuthorizedActivity<PublishRefreshActivity>>(nameof(PublishRefreshActivity));
            options.RegisterActivity<AuthorizedActivity<ReconcileRefreshPublicationActivity>>(nameof(ReconcileRefreshPublicationActivity));
            options.RegisterActivity<AuthorizedActivity<SaveDedupKeyActivity>>(nameof(SaveDedupKeyActivity));
            options.RegisterActivity<AuthorizedActivity<ReleaseDedupKeyIfOwnedActivity>>(nameof(ReleaseDedupKeyIfOwnedActivity));
            options.RegisterActivity<AuthorizedActivity<VerifyConsistencyActivity>>(nameof(VerifyConsistencyActivity));
            options.RegisterActivity<AuthorizedActivity<CleanupSyntacticActivity>>(nameof(CleanupSyntacticActivity));
            options.RegisterActivity<AuthorizedActivity<CleanupSemanticActivity>>(nameof(CleanupSemanticActivity));
            options.RegisterActivity<AuthorizedActivity<CleanupGraphActivity>>(nameof(CleanupGraphActivity));
            options.RegisterActivity<AuthorizedActivity<CleanupWorkflowPayloadsActivity>>(nameof(CleanupWorkflowPayloadsActivity));
            options.RegisterActivity<AuthorizedActivity<RecordCaseActivityActivity>>(nameof(RecordCaseActivityActivity));
            options.RegisterActivity<AuthorizedActivity<ProjectCaseHashActivity>>(nameof(ProjectCaseHashActivity));
            options.RegisterActivity<AuthorizedActivity<ProjectCaseGraphActivity>>(nameof(ProjectCaseGraphActivity));
            options.RegisterActivity<AuthorizedActivity<CleanupCaseProjectionActivity>>(nameof(CleanupCaseProjectionActivity));
            options.RegisterActivity<AuthorizedActivity<ProjectAnnotationGraphActivity>>(nameof(ProjectAnnotationGraphActivity));
            options.RegisterActivity<AuthorizedActivity<ScheduleAnnotationIngestionActivity>>(nameof(ScheduleAnnotationIngestionActivity));
            options.RegisterActivity<AuthorizedActivity<DeleteMemoryUnitProjectionActivity>>(nameof(DeleteMemoryUnitProjectionActivity));
            options.RegisterActivity<AuthorizedActivity<MarkCaseDeletingActivity>>(nameof(MarkCaseDeletingActivity));
            options.RegisterActivity<AuthorizedActivity<DeleteCaseProjectionActivity>>(nameof(DeleteCaseProjectionActivity));
            options.RegisterActivity<AuthorizedActivity<DeleteCaseRouteMappingsActivity>>(nameof(DeleteCaseRouteMappingsActivity));

            options.RegisterActivity<AuthorizedActivity<FetchUrlActivity>>(nameof(FetchUrlActivity));

            options.RegisterActivity<AuthorizedActivity<PersistFailedUnitActivity>>(nameof(PersistFailedUnitActivity));
            options.RegisterActivity<AuthorizedActivity<UpdateCaseIngestionCounterActivity>>(nameof(UpdateCaseIngestionCounterActivity));

            options.RegisterWorkflow<AuthorizedWorkflow<TenantGrantAmendmentWorkflow>>(nameof(TenantGrantAmendmentWorkflow));
            options.RegisterActivity<AuthorizedActivity<AmendTenantGrantActivity>>(nameof(AmendTenantGrantActivity));
            options.RegisterWorkflow<AuthorizedWorkflow<TenantProvisioningWorkflow>>(nameof(TenantProvisioningWorkflow));
            options.RegisterActivity<AuthorizedActivity<ProvisionRediSearchActivity>>(nameof(ProvisionRediSearchActivity));
            options.RegisterActivity<AuthorizedActivity<ProvisionRedisVectorActivity>>(nameof(ProvisionRedisVectorActivity));
            options.RegisterActivity<AuthorizedActivity<ProvisionFalkorDbActivity>>(nameof(ProvisionFalkorDbActivity));
            options.RegisterActivity<AuthorizedActivity<VerifyTenantActivity>>(nameof(VerifyTenantActivity));
            options.RegisterActivity<AuthorizedActivity<DeleteRediSearchIndexActivity>>(nameof(DeleteRediSearchIndexActivity));
            options.RegisterActivity<AuthorizedActivity<DeleteRedisVectorIndexActivity>>(nameof(DeleteRedisVectorIndexActivity));
            options.RegisterActivity<AuthorizedActivity<DeleteFalkorDbGraphActivity>>(nameof(DeleteFalkorDbGraphActivity));
            options.RegisterActivity<AuthorizedActivity<InitializeTenantRegistryActivity>>(nameof(InitializeTenantRegistryActivity));
            options.RegisterActivity<AuthorizedActivity<ValidateTenantProvisioningGrantActivity>>(nameof(ValidateTenantProvisioningGrantActivity));
            options.RegisterActivity<AuthorizedActivity<MaterializeTenantProvisioningGrantActivity>>(nameof(MaterializeTenantProvisioningGrantActivity));
            options.RegisterActivity<AuthorizedActivity<VerifyTenantProvisioningGrantActivity>>(nameof(VerifyTenantProvisioningGrantActivity));
            options.RegisterActivity<AuthorizedActivity<RemoveTenantProvisioningGrantActivity>>(nameof(RemoveTenantProvisioningGrantActivity));
            options.RegisterActivity<AuthorizedActivity<UpdateTenantStatusActivity>>(nameof(UpdateTenantStatusActivity));
            options.RegisterActivity<AuthorizedActivity<ReconcileTenantProvisioningMutationActivity>>(nameof(ReconcileTenantProvisioningMutationActivity));
            options.RegisterActivity<AuthorizedActivity<RemoveTenantRegistryActivity>>(nameof(RemoveTenantRegistryActivity));

            options.RegisterWorkflow<AuthorizedWorkflow<TenantDeletionWorkflow>>(nameof(TenantDeletionWorkflow));
            options.RegisterActivity<AuthorizedActivity<DeleteRediSearchActivity>>(nameof(DeleteRediSearchActivity));
            options.RegisterActivity<AuthorizedActivity<DeleteRedisVectorActivity>>(nameof(DeleteRedisVectorActivity));
            options.RegisterActivity<AuthorizedActivity<DeleteFalkorDbBatchActivity>>(nameof(DeleteFalkorDbBatchActivity));
            options.RegisterActivity<AuthorizedActivity<DeleteFalkorDbGraphFinalizerActivity>>(nameof(DeleteFalkorDbGraphFinalizerActivity));
            options.RegisterActivity<AuthorizedActivity<DeleteTenantDataKeysActivity>>(nameof(DeleteTenantDataKeysActivity));
            options.RegisterActivity<AuthorizedActivity<GetTenantRegistryActivity>>(nameof(GetTenantRegistryActivity));

            // Story 8.2: consistency verification & repair.
            options.RegisterWorkflow<AuthorizedWorkflow<ConsistencyVerificationWorkflow>>(nameof(ConsistencyVerificationWorkflow));
            options.RegisterWorkflow<AuthorizedWorkflow<ConsistencyRepairWorkflow>>(nameof(ConsistencyRepairWorkflow));
            options.RegisterActivity<AuthorizedActivity<EnumerateMemoryUnitIdsActivity>>(nameof(EnumerateMemoryUnitIdsActivity));
            options.RegisterActivity<AuthorizedActivity<RepairUnitActivity>>(nameof(RepairUnitActivity));

            // Story 26.2: backup/restore — durable restore orchestration + activities.
            options.RegisterWorkflow<AuthorizedWorkflow<RestoreWorkflow>>(nameof(RestoreWorkflow));
            options.RegisterActivity<AuthorizedActivity<RestoreDataPlaneActivity>>(nameof(RestoreDataPlaneActivity));
            options.RegisterActivity<AuthorizedActivity<RestoreReindexUnitActivity>>(nameof(RestoreReindexUnitActivity));
            options.RegisterActivity<AuthorizedActivity<RestoreReindexBatchActivity>>(nameof(RestoreReindexBatchActivity));
            options.RegisterActivity<AuthorizedActivity<DeleteRestoreStagingActivity>>(nameof(DeleteRestoreStagingActivity));
        });
        services.AddTransient<WorkflowAuthority>();
        services.AddSingleton<WorkflowAuthorityCapture>();
        services.TryAddSingleton<IDaprWorkflowClient>(sp => new AuthorizedWorkflowClient(
            sp.GetRequiredService<DaprWorkflowClient>(), sp.GetRequiredService<WorkflowAuthorityCapture>()));
    }
}
