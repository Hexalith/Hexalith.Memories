// <copyright file="CaseAndMemoryUnitIdIssuanceTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Architecture;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using Shouldly;

/// <summary>Inventories the production paths responsible for allocating case and unit IDs.</summary>
public sealed class CaseAndMemoryUnitIdIssuanceTests
{
    [Fact]
    public void EveryReviewedIssuanceSiteUsesTheSharedIssuer()
    {
        string serverRoot = FindServerRoot();
        var sourceFiles = Directory.EnumerateFiles(serverRoot, "*.cs", SearchOption.AllDirectories)
            .Select(path => (Path: path, Relative: Path.GetRelativePath(serverRoot, path).Replace('\\', '/')))
            .Where(file => !file.Relative.StartsWith("obj/", StringComparison.Ordinal)
                && !file.Relative.StartsWith("bin/", StringComparison.Ordinal))
            .Select(file => (file.Relative, Root: CSharpSyntaxTree.ParseText(File.ReadAllText(file.Path)).GetRoot()))
            .ToArray();

        var issuerCalls = sourceFiles.SelectMany(file => file.Root.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Where(invocation => invocation.Expression is MemberAccessExpressionSyntax member
                && member.Expression is IdentifierNameSyntax issuer && issuer.Identifier.ValueText == "CaseAndMemoryUnitIdIssuer")
            .Select(invocation => (file.Relative, Invocation: invocation)))
            .ToArray();

        string[] actual = issuerCalls.Select(site => DescribeSite(site.Relative, site.Invocation)).Order(StringComparer.Ordinal).ToArray();

        actual.ShouldBe(
        [
            "Cases/CaseService.cs:CreateAnnotationAsync:annotationMuId:Issue",
            "Cases/CaseService.cs:CreateCaseAsync:caseId:Issue",
            "EventStoreIntegration/EventIngestionWorkflowSchedulerAdapter.cs:ScheduleAsync:issuedId:Derive",
            "Ingestion/DirectoryIngestionService.cs:IngestAsync:requestedInstanceId:Issue",
            "Ingestion/IngestionAcceptanceIdentity.cs:Derive:freshUnitId:Issue",
            "Ingestion/IngestionAcceptanceIdentity.cs:Derive:memoryUnitId:Derive",
            "Workflows/IngestionWorkflow.cs:ResolveMemoryUnitId:return:IssueForWorkflow",
        ]);

        foreach (var (file, invocation) in issuerCalls)
        {
            if (invocation.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax variable })
            {
                AssertNoWrites(file, invocation.Ancestors().OfType<MethodDeclarationSyntax>().First(), variable.Identifier.ValueText);
            }
        }

        AssertHandoff("Ingestion/V1IngestionAcceptanceCoordinator.cs", "ExecuteAsync", "memoryUnitId", "instanceId");
        AssertHandoff("Ingestion/V1IngestionAcceptanceCoordinator.cs", "ResumeAsync", "memoryUnitId", "operationId", "instanceId");
        AssertHandoff("Ingestion/DaprIngestionWorkflowScheduler.cs", "ScheduleAsync", "instanceId");
        AssertHandoff("Ingestion/DaprIngestionWorkflowScheduler.cs", "ScheduleAdmittedAsync", "instanceId");
        AssertHandoff("Ingestion/DaprIngestionWorkflowScheduler.cs", "ScheduleCoreAsync", "instanceId");
        AssertHandoff("Workflows/IngestionWorkflow.cs", "RunAsync", "memoryUnitId");
        AssertHandoff("Workflows/AnnotationProjectionWorkflow.cs", "RunAsync", "input");
        AssertHandoff("Activities/Cases/ScheduleAnnotationIngestionActivity.cs", "RunActivityAsync", "input");

        sourceFiles.SelectMany(file => FindAcceptanceSinks(file.Relative, file.Root)).Order(StringComparer.Ordinal)
            .ShouldBe(
            [
                "Cases/CaseService.cs:CreateCaseCommand:caseId",
                "Cases/CaseService.cs:RequestAnnotationCommand:annotationMuId",
                "Ingestion/V1IngestionAcceptanceCoordinator.cs:AcceptMemoryUnitIngestionCommand:memoryUnitId",
            ]);

        sourceFiles.SelectMany(file => FindFreshSchedulingSinks(file.Relative, file.Root)).Order(StringComparer.Ordinal)
            .ShouldBe(
            [
                "EventStoreIntegration/EventIngestionWorkflowSchedulerAdapter.cs:ScheduleAsync:issuedId",
                "Ingestion/DirectoryIngestionService.cs:ScheduleAdmittedAsync:requestedInstanceId",
                "Ingestion/DirectoryIngestionService.cs:ScheduleAsync:requestedInstanceId",
                "Ingestion/V1IngestionAcceptanceCoordinator.cs:ScheduleAcceptedAdmittedAsync:memoryUnitId",
                "Ingestion/V1IngestionAcceptanceCoordinator.cs:ScheduleAcceptedAsync:memoryUnitId",
                "Ingestion/V1IngestionAcceptanceCoordinator.cs:ScheduleAcceptedAsync:memoryUnitId",
                "Ingestion/V1IngestionAcceptanceCoordinator.cs:ScheduleAcceptedAsync:memoryUnitId",
            ]);

        void AssertHandoff(string file, string methodName, params string[] identifiers)
        {
            MethodDeclarationSyntax method = sourceFiles.Single(source => source.Relative == file).Root
                .DescendantNodes().OfType<MethodDeclarationSyntax>()
                .Single(candidate => candidate.Identifier.ValueText == methodName);
            AssertNoWrites(file, method, identifiers);
        }
    }

    private static void AssertNoWrites(string file, MethodDeclarationSyntax method, params string[] identifiers)
    {
        bool IsIdentifier(ExpressionSyntax expression) => expression switch
        {
            IdentifierNameSyntax name => identifiers.Contains(name.Identifier.ValueText, StringComparer.Ordinal),
            ParenthesizedExpressionSyntax parenthesized => IsIdentifier(parenthesized.Expression),
            TupleExpressionSyntax tuple => tuple.Arguments.Any(argument => IsIdentifier(argument.Expression)),
            _ => false,
        };

        string[] writes = method.DescendantNodes().Where(node => node switch
        {
            AssignmentExpressionSyntax assignment => IsIdentifier(assignment.Left),
            ArgumentSyntax argument when argument.RefKindKeyword.Kind() is SyntaxKind.RefKeyword or SyntaxKind.OutKeyword
                => IsIdentifier(argument.Expression),
            RefExpressionSyntax reference => IsIdentifier(reference.Expression),
            _ => false,
        }).Select(node => node.ToString()).ToArray();

        writes.ShouldBeEmpty($"Identifier writes in {file}:{method.Identifier} can replace an issued or handed-off ID.");
    }

    private static IEnumerable<string> FindFreshSchedulingSinks(string file, SyntaxNode root)
    {
        static bool IsSchedulerType(TypeSyntax? type)
            => type is IdentifierNameSyntax name
                && name.Identifier.ValueText is "IIngestionWorkflowScheduler" or "DaprIngestionWorkflowScheduler";

        var schedulerNames = root.DescendantNodes().OfType<VariableDeclarationSyntax>()
            .Where(declaration => IsSchedulerType(declaration.Type))
            .SelectMany(declaration => declaration.Variables.Select(variable => variable.Identifier.ValueText))
            .Concat(root.DescendantNodes().OfType<ParameterSyntax>()
                .Where(parameter => IsSchedulerType(parameter.Type))
                .Select(parameter => parameter.Identifier.ValueText))
            .Concat(root.DescendantNodes().OfType<DeclarationPatternSyntax>()
                .Where(pattern => IsSchedulerType(pattern.Type))
                .Select(pattern => pattern.Designation)
                .OfType<SingleVariableDesignationSyntax>()
                .Select(variable => variable.Identifier.ValueText))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var invocation in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Expression is MemberAccessExpressionSyntax access
                && (access.Name.Identifier.ValueText is "ScheduleAdmittedAsync" or "ScheduleAcceptedAdmittedAsync"
                    || (access.Name.Identifier.ValueText is "ScheduleAsync" or "ScheduleAcceptedAsync"
                        && schedulerNames.Contains(access.Expression.ToString().Replace("this.", string.Empty, StringComparison.Ordinal)))))
            {
                yield return $"{file}:{access.Name}:{invocation.ArgumentList.Arguments[0].Expression}";
            }
        }
    }

    private static IEnumerable<string> FindAcceptanceSinks(string file, SyntaxNode root)
    {
        foreach (var creation in root.DescendantNodes().OfType<BaseObjectCreationExpressionSyntax>())
        {
            string? type = creation switch
            {
                ObjectCreationExpressionSyntax explicitCreation => explicitCreation.Type.ToString(),
                ImplicitObjectCreationExpressionSyntax => creation.Ancestors().OfType<VariableDeclarationSyntax>().FirstOrDefault()?.Type.ToString(),
                _ => null,
            };
            int argument = type switch
            {
                "CreateCaseCommand" => 1,
                "RequestAnnotationCommand" or "AcceptMemoryUnitIngestionCommand" => 2,
                _ => -1,
            };
            if (argument >= 0)
            {
                yield return $"{file}:{type}:{creation.ArgumentList!.Arguments[argument].Expression}";
            }
        }
    }

    private static string DescribeSite(string file, InvocationExpressionSyntax invocation)
    {
        string method = invocation.Ancestors().OfType<MethodDeclarationSyntax>().First().Identifier.ValueText;
        string? assignedTo = invocation.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax variable }
            ? variable.Identifier.ValueText
            : null;
        string destination = assignedTo ?? (invocation.Ancestors().OfType<ReturnStatementSyntax>().Any() ? "return" : "unused");
        string issuerMethod = ((MemberAccessExpressionSyntax)invocation.Expression).Name.Identifier.ValueText;
        return $"{file}:{method}:{destination}:{issuerMethod}";
    }

    private static string FindServerRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Hexalith.Memories.slnx")))
            {
                return Path.Combine(directory.FullName, "src", "Hexalith.Memories.Server");
            }
        }

        throw new DirectoryNotFoundException("Could not locate the Hexalith.Memories solution.");
    }
}
