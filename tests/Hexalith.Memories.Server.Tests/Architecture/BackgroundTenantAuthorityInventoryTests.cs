// <copyright file="BackgroundTenantAuthorityInventoryTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Architecture;

using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.TestHelpers.Documentation;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.Extensions.Hosting;

using Shouldly;

/// <summary>Requires an explicit disposition for new Server workers and timer callbacks.</summary>
public sealed class BackgroundTenantAuthorityInventoryTests
{
    [Fact]
    public void EveryWorkerAndTimerHasAnAuthorityDisposition()
    {
        string[] guarded =
        [
            "EmbeddingMigrationMarkerMonitor", "IsStubBackfillMigrationHostedService",
            "NaturalLanguageEmbeddingRetryHostedService", "OrphanSemanticIndexReconciler", "WorkAdmissionReconciler",
        ];
        string[] infrastructure =
        [
            // Configuration, subscription setup, and refused startup provisioning.
            "BoundStreamReadKeyMissingWarning", "EventStoreObservationStartupActivator",
            "EventStoreRoutingConfigValidator", "RoutedTenantProvisioningStartupService",
            // Global workflow drain and in-process measurement listener.
            "WorkflowReplaySafetyHostedService", "RollingCounterStore",
            // Platform telemetry transport uses opaque markers and never selects a tenant resource.
            "AccessTelemetryDeliveryWorker", "AccessTelemetryHeartbeatWorker",
            "AccessTelemetryLifecycleBootstrapService", "AccessTelemetryLifecycleEnabledValueWarning",
        ];
        var hosted = typeof(BackgroundTenantAuthority).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(IHostedService).IsAssignableFrom(type))
            .Select(type => type.Name);
        hosted.ShouldBe(guarded.Concat(infrastructure), ignoreOrder: true);

        string root = Path.Combine(TestRepository.Root, "src", "Hexalith.Memories.Server");
        var options = CSharpParseOptions.Default.WithPreprocessorSymbols("MEMORIES_CANDIDATE");
        var calls = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar).Any(segment => segment is "bin" or "obj"))
            .SelectMany(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path), options).GetRoot()
                .DescendantNodes().OfType<InvocationExpressionSyntax>())
            .ToArray();
        var registrations = calls.Select(c => c.Expression).OfType<MemberAccessExpressionSyntax>()
            .Where(m => m.Name.Identifier.ValueText == "AddHostedService")
            .Select(m => ((GenericNameSyntax)m.Name).TypeArgumentList.Arguments.Single().GetLastToken().ValueText);
        registrations.ShouldBe(guarded.Concat(infrastructure.Except(["RollingCounterStore"])).Append("CandidateCaseFixture"), ignoreOrder: true);

        var timers = calls.Where(c => c.Expression.GetLastToken().ValueText is "RegisterTimerAsync" or "RegisterReminderAsync");
        var timer = timers.ShouldHaveSingleItem();
        timer.Ancestors().OfType<ClassDeclarationSyntax>().First().Identifier.ValueText.ShouldBe("CorpusStatisticsActor");
        timer.ArgumentList.Arguments[1].Expression.DescendantNodes().OfType<IdentifierNameSyntax>()
            .Last().Identifier.ValueText.ShouldBe("RefreshStatsCallbackAsync");

        // Require awaited admission in each work method before its first tenant dependency.
        Check("CorpusStatisticsActor", "RefreshStatsCallbackAsync", "AcquireAsync", "RefreshAsync");
        Check("IsStubBackfillMigrationHostedService", "ExecuteAsync", "AcquireAsync", "RunAsync");
        Check("OrphanSemanticIndexReconciler", "ReconcileAsync", "AcquireAsync", "ScriptEvaluateAsync");
        Check("NaturalLanguageEmbeddingRetryHostedService", "TickAsync", "AcquireAsync", "GetBacklogCountAsync");
        Check("NaturalLanguageEmbeddingRetryHostedService", "RunGuardedTenantAsync", "AcquireAsync", "GetBacklogCountAsync");
        Check("NaturalLanguageEmbeddingRetryHostedService", "ProcessGuardedBatchAsync", "AcquireAsync", "TryCommitRetryAsync");
        Check("FailedNaturalLanguageEmbeddingRegistry", "ReconcileLegacyTenantBacklogAsync", "AcquireAsync", "ScriptEvaluateAsync");
        Check("FailedNaturalLanguageEmbeddingRegistry", "ListTenantsWithBacklogAsync", "AcquireAsync", "SortedSetLengthAsync");
        Check("EmbeddingMigrationMarkerMonitor", "ObserveTenantAsync", "AcquireAsync", "ObserveLeaseAsync");
        Check("TelemetrySnapshotCache", "RefreshAsync", "AcquireAsync", "GetIndexSizesAsync");
        Check("WorkAdmissionReconciler", "ReconcilePartitionAsync", "AcquireAsync", "Tenant");
        Check("CandidateCaseFixture", "ExecuteAsync", "RequireLocalWorkerAsync", "CreateCaseAsync");

        void Check(string type, string method, string guard, string dependency)
        {
            var body = calls.Where(c => c.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault()?.Identifier.ValueText == method
                && c.Ancestors().OfType<ClassDeclarationSyntax>().FirstOrDefault()?.Identifier.ValueText == type).ToArray();
            int check = Array.FindIndex(body, c => c.Expression.GetLastToken().ValueText == guard
                && c.Ancestors().OfType<AwaitExpressionSyntax>().Any());
            check.ShouldBeGreaterThanOrEqualTo(0, type + "." + method);
            Array.FindIndex(body, c => c.Expression.GetLastToken().ValueText == dependency).ShouldBeGreaterThan(check, type + "." + method);
        }
    }
}
