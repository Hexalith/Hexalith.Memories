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

    /// <summary>Returns the public wire tokens with their ordinal logical identities.</summary>
    /// <param name="root">The repository root.</param>
    /// <returns>Public codes, keyed by wire token.</returns>
    internal static IReadOnlyDictionary<string, string> Discover(string root)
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

        return codes;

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

                    AddCode(OnlyValue(choice.WhenTrue), compared[0]);
                    AddCode(OnlyValue(choice.WhenFalse), reasons.Single(reason => reason != compared[0]));
                    return;
                }
            }

            foreach (string token in Values(expression, []))
            {
                AddCode(token, token);
            }
        }

        string OnlyValue(ExpressionSyntax expression)
        {
            IReadOnlyList<string> values = Values(expression, []);
            return values.Count == 1 ? values[0] : throw Unresolved(expression);
        }

        void AddCode(string token, string identity)
        {
            if (!codes.TryAdd(token, identity) && codes[token] != identity)
            {
                throw new InvalidOperationException($"V1 public error catalogue: '{token}' identifies both '{codes[token]}' and '{identity}'.");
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
                return [.. Values(conditional.WhenTrue, active, allowedCallers), .. Values(conditional.WhenFalse, active, allowedCallers)];
            }

            if (expression is SwitchExpressionSyntax choice)
            {
                return [.. choice.Arms.SelectMany(arm => Values(arm.Expression, active, allowedCallers))];
            }

            if (expression is BinaryExpressionSyntax coalescing && coalescing.IsKind(SyntaxKind.CoalesceExpression))
            {
                return [.. Values(coalescing.Left, active, allowedCallers), .. Values(coalescing.Right, active, allowedCallers)];
            }

            switch (Model(expression).GetSymbolInfo(expression).Symbol)
            {
                case ILocalSymbol local:
                    return Values(LocalInitializer(expression, local), active, allowedCallers);
                case IParameterSymbol parameter when parameter.ContainingSymbol is IMethodSymbol owner:
                    // This includes ErrorResults helper arguments/defaults and the public derived-store deserialization helper.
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
            // A mutable local would need control-flow analysis (including closure calls and ref
            // aliases). Fail closed rather than blessing only its initializer as the emitted code.
            IdentifierNameSyntax? write = writes[(use.SyntaxTree, local.Name)].FirstOrDefault(item =>
                SymbolEqualityComparer.Default.Equals(Model(item).GetSymbolInfo(item).Symbol, local));
            if (write is not null)
            {
                throw Unresolved(write);
            }

            return local.DeclaringSyntaxReferences.SingleOrDefault()?.GetSyntax() is VariableDeclaratorSyntax { Initializer.Value: { } initializer }
                ? initializer
                : throw Unresolved(use);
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
}
