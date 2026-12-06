// <copyright file="PublicV1ErrorCodes.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

using Hexalith.Memories.Contracts.V1;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

/// <summary>Finds the finite set of codes that the public Server emits in a V1 error envelope.</summary>
internal static class PublicV1ErrorCodes
{
    private const string _errorResponse = "Hexalith.Memories.Contracts.V1.ErrorResponse";
    private const string _derivedStore = "Hexalith.Memories.Server.DerivedStores.RedisDerivedStoreService";
    private const string _derivedStoreException = "Hexalith.Memories.Server.DerivedStores.DerivedStoreStateException";
    private const string _importException = "Hexalith.Memories.Server.Import.ImportEnvelopeException";
    private const string _reIngestionResult = "Hexalith.Memories.Server.Ingestion.ReIngestionAttemptResult";

    /// <summary>The reserved public error vocabulary, independent of where the codes are used.</summary>
    internal const string Catalogue = "Public V1 error codes";
    /// <summary>Stable reasons for case export not-found responses.</summary>
    internal const string ExportBindings = "Public V1 case export error bindings";
    /// <summary>Stable reasons for tenant lifecycle status not-found responses.</summary>
    internal const string LifecycleBindings = "Public V1 tenant workflow status error bindings";
    /// <summary>Stable reasons for public graph-scoped search backend responses.</summary>
    internal const string SearchBindings = "Public V1 graph-scoped search backend error bindings";

    /// <summary>Returns the public vocabulary and independently observed reason bindings.</summary>
    /// <param name="root">The repository root.</param>
    /// <returns>Named groups keyed by wire token with ordinal logical identities.</returns>
    internal static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Discover(string root)
    {
        string server = Path.Combine(root, "src", "Hexalith.Memories.Server");
        SyntaxTree[] source = Directory.EnumerateFiles(server, "*.cs", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(server, path).Split(Path.DirectorySeparatorChar)
                .Any(static part => part is "bin" or "obj"))
            // This route is enabled only with the non-Production qualification switches.
            .Where(static path => Path.GetFileName(path) != "SourceInventoryQualificationEndpoints.cs")
            .Order(StringComparer.Ordinal)
            .Select(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path), path: Path.GetRelativePath(root, path)))
            .ToArray();

        SyntaxTree imports = CSharpSyntaxTree.ParseText("""
            global using System;
            global using System.Collections.Generic;
            global using System.IO;
            global using System.Linq;
            global using System.Threading;
            global using System.Threading.Tasks;
            global using Hexalith.Memories.Contracts.V1;
            global using Hexalith.Memories.Server.Workflows.Contracts;
            """);
        string platformAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        IEnumerable<MetadataReference> references = platformAssemblies.Split(Path.PathSeparator)
            .Append(typeof(ErrorResponse).Assembly.Location)
            .Distinct(StringComparer.Ordinal)
            .Select(static path => MetadataReference.CreateFromFile(path));
        // Only bind the source constructions, local values and producer calls we need.
        // The Server itself is not built or referenced by Contracts.Tests.
        CSharpCompilation compilation = CSharpCompilation.Create("PublicV1ErrorCodeInventory", source.Append(imports), references);
        Dictionary<SyntaxTree, SemanticModel> models = [];
        SyntaxNode[] nodes = source.SelectMany(static tree => tree.GetRoot().DescendantNodes()).ToArray();
        ILookup<string, InvocationExpressionSyntax> calls = nodes.OfType<InvocationExpressionSyntax>().ToLookup(CallName);
        ILookup<(SyntaxTree Tree, string Name), IdentifierNameSyntax> writes = nodes.OfType<IdentifierNameSyntax>()
            .Where(IsWriteOrReference).ToLookup(static item => (item.SyntaxTree, item.Identifier.ValueText));
        ILookup<string?, BaseObjectCreationExpressionSyntax> constructions = nodes.OfType<BaseObjectCreationExpressionSyntax>()
            .ToLookup(creation => Model(creation).GetTypeInfo(creation).Type?.ToDisplayString());
        SortedDictionary<string, string> codes = new(StringComparer.Ordinal);
        Dictionary<string, SortedDictionary<string, string>> groups = new(StringComparer.Ordinal) { [Catalogue] = codes };

        foreach (BaseObjectCreationExpressionSyntax creation in constructions[_errorResponse])
        {
            // The import manifest validator uses ErrorResponse as an internal intermediate.
            // ImportEndpoints maps its exceptions to IMPORT_MANIFEST_UNREADABLE instead of carrying these codes.
            if (Path.GetFileName(creation.SyntaxTree.FilePath) != "ImportRequestValidator.cs")
            {
                AddResponseCodes(Argument(creation.ArgumentList, "Code", 0) ?? throw Unresolved(creation));
            }
        }

        foreach (AssignmentExpressionSyntax assignment in nodes.OfType<AssignmentExpressionSyntax>()
            .Where(static item => item.Parent is InitializerExpressionSyntax initial &&
                (initial.IsKind(SyntaxKind.WithInitializerExpression) || initial.IsKind(SyntaxKind.ObjectInitializerExpression))))
        {
            if (Model(assignment).GetSymbolInfo(assignment.Left).Symbol is IPropertySymbol { Name: "Code" } property
                && property.ContainingType.ToDisplayString() == _errorResponse)
            {
                AddResponseCodes(assignment.Right);
            }
        }

        foreach (AnonymousObjectCreationExpressionSyntax payload in nodes.OfType<AnonymousObjectCreationExpressionSyntax>())
        {
            foreach (AnonymousObjectMemberDeclaratorSyntax member in payload.Initializers
                .Where(static item => (item.NameEquals?.Name.Identifier.ValueText ?? LastName(item.Expression)) is "error" or "code"))
            {
                if (IsConflictPayload(payload))
                {
                    AddResponseCodes(member.Expression);
                }
            }
        }

        if (codes.Count == 0)
        {
            throw new InvalidOperationException("V1 public error catalogue discovery found no Server error codes.");
        }

        foreach (MethodDeclarationSyntax producer in nodes.OfType<MethodDeclarationSyntax>()
            .Where(static method => method.Identifier.ValueText == "BuildGraphScopedAxisFailureResponse"
                && method.Parent is ClassDeclarationSyntax { Identifier.ValueText: "SearchEndpointDegradationResponses" }))
        {
            if (Unwrap(ReturnedExpression(producer)) is not ConditionalExpressionSyntax decision
                || !BooleanSelector(decision.Condition, out bool inverted, out IParameterSymbol? selector)
                || selector is not { Name: "innerSearchStarted", Type.SpecialType: SpecialType.System_Boolean })
            {
                throw Unaccounted(SearchBindings, producer);
            }

            VerifySearchCallers(producer, selector);
            AddBinding(SearchBindings, ReturnedWireCode(decision.WhenTrue, [], []), inverted ? "graph-scope-backend" : "inner-search-backend");
            AddBinding(SearchBindings, ReturnedWireCode(decision.WhenFalse, [], []), inverted ? "inner-search-backend" : "graph-scope-backend");
        }

        return groups.ToDictionary(group => group.Key, group => (IReadOnlyDictionary<string, string>)group.Value, StringComparer.Ordinal);

        void AddResponseCodes(ExpressionSyntax expression)
        {
            // The refresh exception reasons are the semantic identities. Registering only the two
            // tokens would not detect a swap of the wire codes in the conditional below their filter.
            if (Path.GetFileName(expression.SyntaxTree.FilePath) == "IngestionEndpoints.cs"
                && expression.Ancestors().OfType<CatchClauseSyntax>().FirstOrDefault()?.Filter?.FilterExpression
                    is IsPatternExpressionSyntax { Expression: MemberAccessExpressionSyntax selector } filter
                && selector.Name.Identifier.ValueText == nameof(Exception.Message))
            {
                string[] reasons = filter.Pattern.DescendantNodesAndSelf().OfType<ConstantPatternSyntax>()
                    .SelectMany(pattern => Values(pattern.Expression, [])).Distinct(StringComparer.Ordinal).ToArray();
                if (reasons.Any(static reason => reason.StartsWith("source-refresh-", StringComparison.Ordinal)))
                {
                    ExpressionSyntax mapped = Model(expression).GetSymbolInfo(expression).Symbol is ILocalSymbol local
                        ? LocalInitializer(expression, local)
                        : expression;
                    if (reasons.Length != 2 || filter.Pattern is not BinaryPatternSyntax disjunction
                        || !disjunction.IsKind(SyntaxKind.OrPattern) || disjunction.Left is not ConstantPatternSyntax
                        || disjunction.Right is not ConstantPatternSyntax
                        || mapped is not ConditionalExpressionSyntax { Condition: BinaryExpressionSyntax comparison } choice
                        || !comparison.IsKind(SyntaxKind.EqualsExpression))
                    {
                        throw Unresolved(mapped);
                    }

                    ExpressionSyntax reasonSyntax = SyntaxFactory.AreEquivalent(filter.Expression, comparison.Left)
                        ? comparison.Right
                        : SyntaxFactory.AreEquivalent(filter.Expression, comparison.Right) ? comparison.Left : throw Unresolved(comparison);
                    IReadOnlyList<string> compared = Values(reasonSyntax, []);
                    if (compared.Count != 1 || !reasons.Contains(compared[0], StringComparer.Ordinal))
                    {
                        throw Unresolved(reasonSyntax);
                    }

                    AddCode(codes, Catalogue, OnlyValue(choice.WhenTrue), compared[0]);
                    AddCode(codes, Catalogue, OnlyValue(choice.WhenFalse), reasons.Single(reason => reason != compared[0]));
                    return;
                }
            }

            foreach (string token in Values(expression, []))
            {
                AddCode(codes, Catalogue, token, token);
            }
        }

        string OnlyValue(ExpressionSyntax expression)
        {
            IReadOnlyList<string> values = Values(expression, []);
            return values.Count == 1 ? values[0] : throw Unresolved(expression);
        }

        void AddBinding(string group, string token, string reason)
        {
            if (!groups.TryGetValue(group, out SortedDictionary<string, string>? entries))
            {
                entries = new SortedDictionary<string, string>(StringComparer.Ordinal);
                groups.Add(group, entries);
            }

            AddCode(entries, group, token, reason);
        }

        string[] ConditionalCodes(ConditionalExpressionSyntax decision, HashSet<SyntaxNode> active, ISet<SyntaxNode>? allowedCallers)
        {
            string[] yes = Values(decision.WhenTrue, active, allowedCallers).Distinct(StringComparer.Ordinal).ToArray();
            string[] no = Values(decision.WhenFalse, active, allowedCallers).Distinct(StringComparer.Ordinal).ToArray();
            string[] tokens = yes.Union(no, StringComparer.Ordinal).ToArray();
            if (tokens.Length == 1)
            {
                return tokens;
            }

            if (yes.Length != 1 || no.Length != 1)
            {
                throw Unaccounted(Catalogue, decision);
            }

            string file = Path.GetFileName(decision.SyntaxTree.FilePath);
            if (file == "ExportEndpoints.cs")
            {
                BindExport(decision, yes[0], no[0]);
            }
            else if (file == "TenantLifecycleEndpoints.cs")
            {
                BindWorkflowStatus(decision, yes[0], no[0]);
            }
            else
            {
                throw Unaccounted(Catalogue, decision);
            }

            return tokens;
        }

        void BindExport(ConditionalExpressionSyntax decision, string yes, string no)
        {
            ExpressionSyntax selector = BooleanCondition(decision.Condition, out bool inverted);
            CatchClauseSyntax? clause = decision.Ancestors().OfType<CatchClauseSyntax>().FirstOrDefault();
            if (selector is not InvocationExpressionSyntax
                {
                    Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: nameof(string.Contains),
                        Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: nameof(Exception.Message) } message },
                    ArgumentList.Arguments.Count: 2,
                } contains
                || clause is not { Parent: TryStatementSyntax attempt, Declaration: { } caught }
                || Model(caught.Type).GetTypeInfo(caught.Type).Type?.ToDisplayString() != typeof(KeyNotFoundException).FullName
                || !SymbolEqualityComparer.Default.Equals(Model(message).GetSymbolInfo(message.Expression).Symbol, Model(caught).GetDeclaredSymbol(caught))
                || Model(contains).GetSymbolInfo(contains).Symbol is not IMethodSymbol method
                || method.ContainingType.SpecialType != SpecialType.System_String
                || Model(contains).GetConstantValue(contains.ArgumentList.Arguments[1].Expression) is not { HasValue: true, Value: int comparison }
                || comparison is not ((int)StringComparison.Ordinal) and not ((int)StringComparison.OrdinalIgnoreCase))
            {
                throw Unaccounted(ExportBindings, decision);
            }

            string needle = OnlyValue(contains.ArgumentList.Arguments[0].Expression);
            Dictionary<string, bool> branches = new(StringComparer.Ordinal);
            IEnumerable<MethodDeclarationSyntax> captures = attempt.Block.DescendantNodes().OfType<InvocationExpressionSyntax>()
                .Where(static call => CallName(call) == "CaptureSnapshotAsync").SelectMany(Methods)
                .Where(static method => method.ContainingType.Name == "TenantExportService")
                .SelectMany(static method => method.OriginalDefinition.DeclaringSyntaxReferences)
                .Select(static reference => reference.GetSyntax()).OfType<MethodDeclarationSyntax>().Distinct();
            foreach (MethodDeclarationSyntax capture in captures)
            {
                foreach (ThrowStatementSyntax thrown in capture.DescendantNodes().OfType<ThrowStatementSyntax>())
                {
                    if (thrown.Expression is not { } expression || Model(expression).GetTypeInfo(expression).Type?.ToDisplayString() != typeof(KeyNotFoundException).FullName)
                    {
                        continue;
                    }

                    if (expression is not BaseObjectCreationExpressionSyntax { ArgumentList.Arguments: [{ Expression: InterpolatedStringExpressionSyntax template }] })
                    {
                        throw Unaccounted(ExportBindings, thrown);
                    }

                    // Infer the missing scope from the referenced service inputs, then evaluate its actual
                    // message discriminator. No private message text becomes part of the register.
                    string?[] inputs = template.Contents.OfType<InterpolationSyntax>()
                        .Select(item => Model(item).GetSymbolInfo(item.Expression).Symbol is IParameterSymbol parameter
                            && item.AlignmentClause is null && item.FormatClause is null ? parameter.Name : null).ToArray();
                    string reason = inputs.Contains("caseId", StringComparer.Ordinal) && inputs.All(static input => input is "caseId" or "tenantId") ? "case-not-found"
                        : inputs is ["tenantId"] ? "tenant-not-found" : throw Unaccounted(ExportBindings, thrown);
                    string sample = string.Concat(template.Contents.Select(part => part is InterpolatedStringTextSyntax text
                        ? text.TextToken.ValueText : "wire-probe"));
                    if (!branches.TryAdd(reason, sample.Contains(needle, (StringComparison)comparison) != inverted))
                    {
                        throw Unaccounted(ExportBindings, thrown);
                    }
                }
            }

            AddBranches(ExportBindings, branches, yes, no, decision);
        }

        void BindWorkflowStatus(ConditionalExpressionSyntax decision, string yes, string no)
        {
            if (!BooleanSelector(decision.Condition, out bool inverted, out IParameterSymbol? selector)
                || selector is not { Type.SpecialType: SpecialType.System_Boolean, ContainingSymbol: IMethodSymbol owner })
            {
                throw Unaccounted(LifecycleBindings, decision);
            }

            Dictionary<string, bool> branches = new(StringComparer.Ordinal);
            foreach (InvocationExpressionSyntax call in calls[owner.Name].Where(call => Methods(call)
                .Any(method => SymbolEqualityComparer.Default.Equals(method.OriginalDefinition, owner.OriginalDefinition))))
            {
                InvocationExpressionSyntax? map = call.Ancestors().OfType<InvocationExpressionSyntax>().FirstOrDefault(static item => CallName(item) == "MapGet");
                string? reason = map?.ArgumentList.Arguments.FirstOrDefault()?.Expression is MemberAccessExpressionSyntax route
                    && LastName(route.Expression) == nameof(MemoriesRoutes) ? route.Name.Identifier.ValueText switch
                    {
                        nameof(MemoriesRoutes.TenantDeletionStatus) => "deletion-workflow-not-found",
                        nameof(MemoriesRoutes.TenantProvisionStatus) => "provisioning-workflow-not-found",
                        _ => null,
                    } : null;
                ExpressionSyntax? argument = Argument(call.ArgumentList, selector.Name, selector.Ordinal);
                if (reason is null || argument is null || Model(argument).GetConstantValue(argument) is not { HasValue: true, Value: bool value }
                    || !branches.TryAdd(reason, value != inverted))
                {
                    throw Unaccounted(LifecycleBindings, call);
                }
            }

            AddBranches(LifecycleBindings, branches, yes, no, decision);
        }

        void AddBranches(string group, Dictionary<string, bool> branches, string yes, string no, ExpressionSyntax decision)
        {
            if (branches.Count != 2 || branches.Values.Distinct().Count() != 2)
            {
                throw Unaccounted(group, decision);
            }

            foreach ((string reason, bool branch) in branches)
            {
                AddBinding(group, branch ? yes : no, reason);
            }
        }

        bool BooleanSelector(ExpressionSyntax condition, out bool inverted, out IParameterSymbol? selector)
        {
            ExpressionSyntax use = BooleanCondition(condition, out inverted);
            selector = Model(use).GetSymbolInfo(use).Symbol as IParameterSymbol;
            if (selector is null)
            {
                return false;
            }

            RejectWrites(use, selector);
            return true;
        }

        void VerifySearchCallers(MethodDeclarationSyntax producer, IParameterSymbol selector)
        {
            InvocationExpressionSyntax[] callers = calls[producer.Identifier.ValueText].ToArray();
            if (callers.Length == 0)
            {
                throw Unaccounted(SearchBindings, producer);
            }

            foreach (InvocationExpressionSyntax call in callers)
            {
                ExpressionSyntax? argument = Argument(call.ArgumentList, selector.Name, selector.Ordinal);
                if (!Methods(call).Any(method => SymbolEqualityComparer.Default.Equals(method.OriginalDefinition, selector.ContainingSymbol))
                    || argument is null || Model(argument).GetSymbolInfo(Unwrap(argument)).Symbol is not ILocalSymbol
                        { Name: "innerSearchStarted" or "innerSyntacticStarted", Type.SpecialType: SpecialType.System_Boolean } flag
                    || flag.DeclaringSyntaxReferences.SingleOrDefault()?.GetSyntax() is not VariableDeclaratorSyntax { Initializer.Value: { } initializer }
                    || Model(initializer).GetConstantValue(initializer) is not { HasValue: true, Value: false }
                    || call.Ancestors().OfType<CatchClauseSyntax>().FirstOrDefault()?.Parent is not TryStatementSyntax attempt)
                {
                    throw Unaccounted(SearchBindings, argument ?? call);
                }

                // The selector must be the positive flag set by the scoped inner search itself. A
                // telemetry selector or an untracked write would not establish the public meaning.
                IdentifierNameSyntax[] flagWrites = SymbolWrites(argument, flag).ToArray();
                if (flagWrites is not [{ Parent: AssignmentExpressionSyntax assignment }]
                    || !assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                    || Model(assignment.Right).GetConstantValue(assignment.Right) is not { HasValue: true, Value: true }
                    || assignment.Parent is not ExpressionStatementSyntax { Parent: BlockSyntax block } statement
                    || block.Statements[0] != statement
                    || block.Parent is not AnonymousFunctionExpressionSyntax
                        { Parent: ArgumentSyntax { NameColon.Name.Identifier.ValueText: "scopedInnerSearch" } } callback
                    || !callback.Ancestors().Contains(attempt.Block))
                {
                    throw Unaccounted(SearchBindings, argument);
                }
            }
        }

        string ReturnedWireCode(ExpressionSyntax expression, Dictionary<ISymbol, Func<string>> bindings, HashSet<ISymbol> active)
        {
            expression = Unwrap(expression);
            if (expression is BaseObjectCreationExpressionSyntax creation && Model(creation).GetTypeInfo(creation).Type?.ToDisplayString() == _errorResponse)
            {
                return BoundValue(Argument(creation.ArgumentList, "Code", 0) ?? throw Unaccounted(SearchBindings, creation));
            }

            if (expression is not InvocationExpressionSyntax call)
            {
                throw Unaccounted(SearchBindings, expression);
            }

            if (call.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Json" } json
                && LastName(json.Expression) is "Results" or "TypedResults")
            {
                return ReturnedWireCode(Argument(call.ArgumentList, "data", 0) ?? throw Unaccounted(SearchBindings, call), bindings, active);
            }

            IMethodSymbol? method = Methods(call).Select(static symbol => symbol.OriginalDefinition)
                .Where(symbol => symbol.DeclaringSyntaxReferences.Length == 1).SingleOrDefault();
            if (method?.DeclaringSyntaxReferences[0].GetSyntax() is not MethodDeclarationSyntax producer || !active.Add(method))
            {
                throw Unaccounted(SearchBindings, call);
            }

            try
            {
                Dictionary<ISymbol, Func<string>> arguments = new(SymbolEqualityComparer.Default);
                foreach (IParameterSymbol parameter in method.Parameters)
                {
                    ExpressionSyntax? argument = Argument(call.ArgumentList, parameter.Name, parameter.Ordinal);
                    arguments.Add(parameter, () => argument is not null ? BoundValue(argument)
                        : parameter is { HasExplicitDefaultValue: true, ExplicitDefaultValue: string fallback } ? fallback
                        : throw Unaccounted(SearchBindings, call));
                }

                return ReturnedWireCode(ReturnedExpression(producer), arguments, active);
            }
            finally
            {
                _ = active.Remove(method);
            }

            string BoundValue(ExpressionSyntax value)
            {
                value = Unwrap(value);
                if (Model(value).GetSymbolInfo(value).Symbol is IParameterSymbol parameter && bindings.TryGetValue(parameter, out Func<string>? bound))
                {
                    RejectWrites(value, parameter);
                    return bound();
                }

                return OnlyValue(value);
            }
        }

        bool IsConflictPayload(AnonymousObjectCreationExpressionSyntax payload)
        {
            if (IsConflictArgument(payload))
            {
                return true;
            }

            // Some 409 routes return their versioned envelope through a local static factory.
            return payload.Parent is ReturnStatementSyntax or ArrowExpressionClauseSyntax
                && payload.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault() is { } factory
                && Model(factory).GetDeclaredSymbol(factory) is IMethodSymbol symbol
                && calls[factory.Identifier.ValueText].Any(call => IsConflictArgument(call)
                    && Methods(call).Any(candidate => SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, symbol)));
        }

        SemanticModel Model(SyntaxNode node)
        {
            if (!models.TryGetValue(node.SyntaxTree, out SemanticModel? model))
            {
                model = compilation.GetSemanticModel(node.SyntaxTree);
                models.Add(node.SyntaxTree, model);
            }

            return model;
        }

        IEnumerable<IMethodSymbol> Methods(InvocationExpressionSyntax call)
        {
            SymbolInfo info = Model(call).GetSymbolInfo(call);
            return info.Symbol is IMethodSymbol method ? [method] : info.CandidateSymbols.OfType<IMethodSymbol>();
        }

        IReadOnlyList<string> Values(ExpressionSyntax expression, HashSet<SyntaxNode> active, ISet<SyntaxNode>? allowedCallers = null)
        {
            if (!active.Add(expression))
            {
                throw Unresolved(expression);
            }

            try
            {
                return ReadValues(expression, active, allowedCallers);
            }
            finally
            {
                _ = active.Remove(expression);
            }
        }

        IReadOnlyList<string> ReadValues(ExpressionSyntax expression, HashSet<SyntaxNode> active, ISet<SyntaxNode>? allowedCallers)
        {
            Optional<object?> constant = Model(expression).GetConstantValue(expression);
            if (constant is { HasValue: true, Value: string text } && !string.IsNullOrWhiteSpace(text))
            {
                return [text];
            }

            if (expression is ParenthesizedExpressionSyntax parens)
            {
                return Values(parens.Expression, active, allowedCallers);
            }

            if (expression is ConditionalExpressionSyntax conditional)
            {
                return ConditionalCodes(conditional, active, allowedCallers);
            }

            if (expression is SwitchExpressionSyntax choice)
            {
                return SingleDecisionValue(choice, choice.Arms.SelectMany(arm => Values(arm.Expression, active, allowedCallers)));
            }

            if (expression is BinaryExpressionSyntax coalescing && coalescing.IsKind(SyntaxKind.CoalesceExpression))
            {
                return SingleDecisionValue(coalescing, Values(coalescing.Left, active, allowedCallers).Concat(Values(coalescing.Right, active, allowedCallers)));
            }

            switch (Model(expression).GetSymbolInfo(expression).Symbol)
            {
                case ILocalSymbol local:
                    return Values(LocalInitializer(expression, local), active, allowedCallers);
                case IParameterSymbol parameter when parameter.ContainingSymbol is IMethodSymbol owner:
                    // This includes ErrorResults helper arguments/defaults and the public derived-store deserialization helper.
                    RejectWrites(expression, parameter);
                    return calls[owner.Name]
                        .Where(call => (allowedCallers is null || call.Ancestors().Any(allowedCallers.Contains))
                            && Methods(call).Any(method => SymbolEqualityComparer.Default.Equals(method.OriginalDefinition, owner.OriginalDefinition)))
                        .SelectMany(call =>
                        {
                            ExpressionSyntax? argument = Argument(call.ArgumentList, parameter.Name, parameter.Ordinal);
                            return argument is not null ? Values(argument, active, allowedCallers)
                                : parameter is { HasExplicitDefaultValue: true, ExplicitDefaultValue: string fallback } ? [fallback]
                                : throw Unresolved(call);
                        })
                        .ToArray();
                case IPropertySymbol { Name: "ErrorCode" } property when property.ContainingType.ToDisplayString() == _reIngestionResult:
                    return constructions[_reIngestionResult]
                        .Select(item => Argument(item.ArgumentList, property.Name, 3))
                        .Where(static item => item is not null && !item.IsKind(SyntaxKind.NullLiteralExpression))
                        .SelectMany(item => Values(item!, active, allowedCallers))
                        .ToArray();
                case IPropertySymbol { Name: "Code" } property when property.ContainingType.ToDisplayString() == _importException:
                    return RestoreCodes(expression, active);
                case IPropertySymbol { Name: "Code" } property when property.ContainingType.ToDisplayString() == _derivedStoreException:
                    ISet<SyntaxNode> reachable = DerivedStoreMethods(expression);
                    return constructions[_derivedStoreException].Where(item => item.Ancestors().Any(reachable.Contains))
                        .SelectMany(item => Values(Argument(item.ArgumentList, "code", 0) ?? throw Unresolved(item), active, reachable))
                        .ToArray();
                default:
                    throw Unresolved(expression);
            }
        }

        ExpressionSyntax LocalInitializer(ExpressionSyntax use, ILocalSymbol local)
        {
            RejectWrites(use, local);
            return local.DeclaringSyntaxReferences.SingleOrDefault()?.GetSyntax() is VariableDeclaratorSyntax { Initializer.Value: { } initializer }
                ? initializer
                : throw Unresolved(use);
        }

        IEnumerable<IdentifierNameSyntax> SymbolWrites(ExpressionSyntax use, ISymbol symbol)
            => writes[(use.SyntaxTree, symbol.Name)].Where(item => SymbolEqualityComparer.Default.Equals(Model(item).GetSymbolInfo(item).Symbol, symbol));

        void RejectWrites(ExpressionSyntax use, ISymbol symbol)
        {
            // Mutation (including closure calls and ref aliases) would need control-flow analysis.
            if (SymbolWrites(use, symbol).FirstOrDefault() is { } write)
            {
                throw Unresolved(write);
            }
        }

        IReadOnlyList<string> RestoreCodes(ExpressionSyntax expression, HashSet<SyntaxNode> active)
        {
            // The clean-target exception only reaches a V1 response when the catch filter permits it.
            // Other import exception codes are intentionally replaced with the public manifest error.
            if (expression is not MemberAccessExpressionSyntax propagated
                || expression.Ancestors().OfType<CatchClauseSyntax>().FirstOrDefault()?.Filter?.FilterExpression
                    is not InvocationExpressionSyntax filter
                || CallName(filter) != nameof(string.Equals)
                || filter.ArgumentList.Arguments.Count < 2
                || !SyntaxFactory.AreEquivalent(filter.ArgumentList.Arguments[0].Expression, propagated))
            {
                throw Unresolved(expression);
            }

            IReadOnlyList<string> admitted = Values(filter.ArgumentList.Arguments[1].Expression, active);
            return constructions[_importException].Where(item => Path.GetFileName(item.SyntaxTree.FilePath) == "RestoreTargetGuard.cs")
                .SelectMany(item => Values(Argument(item.ArgumentList, "code", 0) ?? throw Unresolved(item), active))
                .Intersect(admitted, StringComparer.Ordinal)
                .ToArray();
        }

        ISet<SyntaxNode> DerivedStoreMethods(ExpressionSyntax expression)
        {
            // Follow only service methods reached by the error-mapping endpoints. Workflow-only
            // failures are stored as status diagnostics and must not enter the error envelope catalogue.
            Queue<InvocationExpressionSyntax> pending = new(expression.SyntaxTree.GetRoot()
                .DescendantNodes().OfType<InvocationExpressionSyntax>());
            HashSet<SyntaxNode> reached = [];
            while (pending.TryDequeue(out InvocationExpressionSyntax? call))
            {
                foreach (SyntaxNode method in Methods(call)
                    .Where(static method => method.ContainingType.ToDisplayString() == _derivedStore)
                    .SelectMany(static method => method.OriginalDefinition.DeclaringSyntaxReferences)
                    .Select(static declaration => declaration.GetSyntax()))
                {
                    if (reached.Add(method))
                    {
                        foreach (InvocationExpressionSyntax nested in method.DescendantNodes().OfType<InvocationExpressionSyntax>())
                        {
                            pending.Enqueue(nested);
                        }
                    }
                }
            }

            return reached.Count == 0 ? throw Unresolved(expression) : reached;
        }
    }

    private static void AddCode(SortedDictionary<string, string> entries, string group, string token, string identity)
    {
        if (!entries.TryAdd(token, identity) && entries[token] != identity)
        {
            throw new InvalidOperationException($"{group}: '{token}' identifies both '{entries[token]}' and '{identity}'.");
        }
    }

    private static string[] SingleDecisionValue(ExpressionSyntax decision, IEnumerable<string> values)
    {
        string[] tokens = values.Distinct(StringComparer.Ordinal).ToArray();
        return tokens.Length == 1 ? tokens : throw Unaccounted(Catalogue, decision);
    }

    private static ExpressionSyntax ReturnedExpression(MethodDeclarationSyntax producer)
        => producer.ExpressionBody?.Expression
            ?? (producer.Body?.Statements.OfType<ReturnStatementSyntax>().ToArray() is [{ Expression: { } expression }]
                && producer.Body.DescendantNodes().OfType<ReturnStatementSyntax>().Count() == 1
                ? expression : throw Unaccounted(SearchBindings, producer));

    private static ExpressionSyntax BooleanCondition(ExpressionSyntax condition, out bool inverted)
    {
        ExpressionSyntax selector = Unwrap(condition);
        inverted = false;
        while (selector is PrefixUnaryExpressionSyntax negation && negation.IsKind(SyntaxKind.LogicalNotExpression))
        {
            selector = Unwrap(negation.Operand);
            inverted = !inverted;
        }

        return selector;
    }

    private static ExpressionSyntax Unwrap(ExpressionSyntax expression)
        => expression is ParenthesizedExpressionSyntax parenthesized ? Unwrap(parenthesized.Expression) : expression;

    private static ExpressionSyntax? Argument(ArgumentListSyntax? arguments, string parameter, int ordinal)
        => arguments?.Arguments.FirstOrDefault(argument => argument.NameColon?.Name.Identifier.ValueText == parameter)?.Expression
            ?? (arguments is not null && arguments.Arguments.Count > ordinal && arguments.Arguments[ordinal].NameColon is null
                ? arguments.Arguments[ordinal].Expression
                : null);

    private static bool IsConflictArgument(ExpressionSyntax payload)
        => payload.Parent is ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax call }
            && call.Expression is MemberAccessExpressionSyntax method
            && method.Name.Identifier.ValueText == "Conflict"
            && LastName(method.Expression) is "Results" or "TypedResults";

    private static bool IsWriteOrReference(IdentifierNameSyntax identifier)
    {
        SyntaxNode value = identifier;
        while (value.Parent is ParenthesizedExpressionSyntax
            || value.Parent is ArgumentSyntax { Parent: TupleExpressionSyntax } tupleArgument && tupleArgument.Expression == value)
        {
            value = value.Parent is ArgumentSyntax argument ? argument.Parent! : value.Parent;
        }

        return value.Parent switch
        {
            AssignmentExpressionSyntax assignment => assignment.Left == value,
            ArgumentSyntax argument => argument.Expression == value && argument.RefKindKeyword.RawKind != 0,
            RefExpressionSyntax reference => reference.Expression == value,
            _ => false,
        };
    }

    private static string CallName(InvocationExpressionSyntax call)
        => LastName(call.Expression);

    private static string LastName(ExpressionSyntax expression)
        => expression switch
        {
            SimpleNameSyntax name => name.Identifier.ValueText,
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
            _ => string.Empty,
        };

    private static InvalidOperationException Unresolved(SyntaxNode site)
        => new($"V1 public error catalogue: cannot determine the finite wire code set for '{site}' at {site.GetLocation().GetLineSpan()}.");

    private static InvalidOperationException Unaccounted(string group, SyntaxNode site)
        => new($"{group}: unaccounted public code decision '{site}' at {site.GetLocation().GetLineSpan()}.");
}
