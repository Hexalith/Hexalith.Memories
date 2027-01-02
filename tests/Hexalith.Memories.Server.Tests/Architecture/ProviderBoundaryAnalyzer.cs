// <copyright file="ProviderBoundaryAnalyzer.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Architecture;

using System.Reflection;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

/// <summary>
/// Roslyn syntax/semantic and compiled-assembly analyzer enforcing Story 34.37's Redis/FalkorDB
/// provider boundary across <c>Hexalith.Memories.Server</c>.
/// </summary>
internal static class ProviderBoundaryAnalyzer
{
    internal const string StackExchangeRedisProvider = "StackExchange.Redis";
    internal const string NRedisStackProvider = "NRedisStack";
    internal const string NFalkorDbProvider = "NFalkorDB";

    private static readonly string[] ForbiddenProviders =
    [
        StackExchangeRedisProvider,
        NRedisStackProvider,
        NFalkorDbProvider,
    ];

    /// <summary>Collects the effective namespaces of type declarations in <paramref name="tree"/>.</summary>
    /// <param name="tree">The parsed C# syntax tree.</param>
    /// <returns>Declared namespace names in source order.</returns>
    internal static IReadOnlyList<string> FindDeclaredNamespaces(SyntaxTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);

        // A block namespace can share a file with global types. Resolve each declaration
        // separately so an adapter namespace cannot exempt its global siblings.
        return [.. tree.GetRoot().DescendantNodes()
            .Where(static node => node is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax)
            .Select(static node => string.Join(".", node.Ancestors().OfType<BaseNamespaceDeclarationSyntax>()
                .Reverse().Select(static ns => ns.Name.ToString())))
            .Distinct(StringComparer.Ordinal)];
    }

    /// <summary>Finds forbidden provider SDK references in <paramref name="tree"/> using Roslyn syntax nodes.</summary>
    /// <param name="tree">The parsed C# syntax tree.</param>
    /// <returns>Sorted distinct provider names referenced by the tree.</returns>
    internal static IReadOnlyList<string> FindProviderReferencesInSyntax(SyntaxTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);

        HashSet<string> found = new(StringComparer.Ordinal);
        SyntaxNode root = tree.GetRoot();

        foreach (UsingDirectiveSyntax usingDirective in root.DescendantNodes().OfType<UsingDirectiveSyntax>())
        {
            if (usingDirective.NamespaceOrType is not null)
            {
                CollectProviderPrefix(usingDirective.NamespaceOrType.ToString(), found);
            }
        }

        foreach (AliasQualifiedNameSyntax aliasQualified in root.DescendantNodes().OfType<AliasQualifiedNameSyntax>())
        {
            CollectProviderPrefix(aliasQualified.Name.ToString(), found);
        }

        foreach (QualifiedNameSyntax qualifiedName in root.DescendantNodes().OfType<QualifiedNameSyntax>())
        {
            CollectProviderPrefix(qualifiedName.ToString(), found);
        }

        foreach (MemberAccessExpressionSyntax memberAccess in root.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
        {
            CollectProviderPrefix(memberAccess.ToString(), found);
        }

        return [.. found.OrderBy(static name => name, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Finds forbidden provider SDK references in <paramref name="tree"/> using both syntax inspection and
    /// Roslyn semantic binding (catching implicit conversions, inferred <c>var</c> types, and cross-file symbols).
    /// </summary>
    /// <param name="compilation">The Roslyn compilation containing <paramref name="tree"/>.</param>
    /// <param name="tree">The syntax tree to analyze.</param>
    /// <returns>Sorted distinct provider names referenced syntactically or semantically.</returns>
    internal static IReadOnlyList<string> FindProviderReferencesInCompilation(
        CSharpCompilation compilation,
        SyntaxTree tree)
    {
        ArgumentNullException.ThrowIfNull(compilation);
        ArgumentNullException.ThrowIfNull(tree);

        HashSet<string> found = new(FindProviderReferencesInSyntax(tree), StringComparer.Ordinal);
        SemanticModel model = compilation.GetSemanticModel(tree);
        SyntaxNode root = tree.GetRoot();

        foreach (SyntaxNode node in root.DescendantNodes())
        {
            switch (node)
            {
                case LiteralExpressionSyntax:
                    // Primitive and null literals cannot introduce Redis or FalkorDB SDK types.
                    break;

                case ExpressionSyntax expressionSyntax:
                    // Note: TypeSyntax derives from ExpressionSyntax in Roslyn, so handling ExpressionSyntax
                    // directly covers both type references and identifier/name expressions without shadowing
                    // ConvertedType or IConversionOperation checks.
                    Microsoft.CodeAnalysis.TypeInfo exprType = model.GetTypeInfo(expressionSyntax);
                    CollectFromTypeSymbol(exprType.Type, found);
                    CollectFromTypeSymbol(exprType.ConvertedType, found);
                    CollectFromSymbol(model.GetSymbolInfo(expressionSyntax).Symbol, found);

                    if (model.GetOperation(expressionSyntax) is IOperation operation)
                    {
                        CollectFromTypeSymbol(operation.Type, found);
                        if (operation is IInvocationOperation invocation)
                        {
                            CollectFromSymbol(invocation.TargetMethod, found);
                        }
                        else if (operation is IConversionOperation conversion)
                        {
                            CollectFromTypeSymbol(conversion.Operand.Type, found);
                            CollectFromSymbol(conversion.OperatorMethod, found);
                        }
                    }

                    break;

                case ConstructorInitializerSyntax constructorInitializer:
                    CollectFromSymbol(model.GetSymbolInfo(constructorInitializer).Symbol, found);
                    break;

                case PrimaryConstructorBaseTypeSyntax primaryBase:
                    CollectFromSymbol(model.GetSymbolInfo(primaryBase).Symbol, found);
                    break;
            }
        }

        return [.. found.OrderBy(static name => name, StringComparer.Ordinal)];
    }

    /// <summary>Evaluates provider-boundary policy and ratcheting allowlist invariants.</summary>
    /// <param name="fileProviderReferences">Map from Server-relative file path to referenced provider SDKs.</param>
    /// <param name="fileNamespaces">Map from Server-relative file path to declared namespaces.</param>
    /// <param name="allowlist">The allowlist entries under test.</param>
    /// <param name="maximumAllowedFiles">The pinned ceiling for <paramref name="allowlist"/>.</param>
    /// <returns>All detected boundary or allowlist violations.</returns>
    internal static IReadOnlyList<string> EvaluateBoundary(
        IReadOnlyDictionary<string, IReadOnlyList<string>> fileProviderReferences,
        IReadOnlyDictionary<string, IReadOnlyList<string>> fileNamespaces,
        IReadOnlyList<ProviderBoundaryAllowlistEntry> allowlist,
        int maximumAllowedFiles)
    {
        ArgumentNullException.ThrowIfNull(fileProviderReferences);
        ArgumentNullException.ThrowIfNull(fileNamespaces);
        ArgumentNullException.ThrowIfNull(allowlist);

        List<string> violations = [];

        if (allowlist.Count > maximumAllowedFiles)
        {
            violations.Add(
                $"Provider-boundary allowlist grew beyond its ratcheting ceiling: {allowlist.Count} entries > MaximumAllowedFiles ({maximumAllowedFiles}).");
        }
        else if (allowlist.Count < maximumAllowedFiles)
        {
            violations.Add(
                $"Provider-boundary allowlist shrank to {allowlist.Count} entries while MaximumAllowedFiles is still {maximumAllowedFiles}. Decrement MaximumAllowedFiles to lock in the reduction.");
        }

        Dictionary<string, ProviderBoundaryAllowlistEntry> allowlistMap = new(StringComparer.Ordinal);
        string? previousPath = null;
        foreach (ProviderBoundaryAllowlistEntry entry in allowlist)
        {
            if (string.IsNullOrWhiteSpace(entry.RelativePath))
            {
                violations.Add("Provider-boundary allowlist contains a blank RelativePath.");
                continue;
            }

            if (entry.RelativePath.Contains('\\', StringComparison.Ordinal))
            {
                violations.Add($"Allowlist entry '{entry.RelativePath}' must use forward slashes.");
            }

            if (string.IsNullOrWhiteSpace(entry.OwnerStory) || string.IsNullOrWhiteSpace(entry.Reason))
            {
                violations.Add($"Allowlist entry '{entry.RelativePath}' must declare both OwnerStory and Reason.");
            }

            if (previousPath is not null && string.CompareOrdinal(previousPath, entry.RelativePath) >= 0)
            {
                violations.Add($"Allowlist entries must be unique and sorted ordinally: '{entry.RelativePath}' cannot follow '{previousPath}'.");
            }

            previousPath = entry.RelativePath;

            if (!allowlistMap.TryAdd(entry.RelativePath, entry))
            {
                violations.Add($"Duplicate allowlist entry '{entry.RelativePath}'.");
            }

            if (entry.RelativePath.StartsWith("Search/", StringComparison.Ordinal)
                || entry.RelativePath.StartsWith("Consistency/", StringComparison.Ordinal))
            {
                violations.Add($"Allowlist entry '{entry.RelativePath}' is forbidden: Search/ and Consistency/ must have zero allowlisted provider references.");
            }

            if (ProviderBoundaryAllowlist.CompositionRootFiles.Contains(entry.RelativePath)
                || entry.RelativePath.StartsWith(ProviderBoundaryAllowlist.RedisAdapterDirectoryPrefix, StringComparison.Ordinal)
                || entry.RelativePath.StartsWith(ProviderBoundaryAllowlist.FalkorDbAdapterDirectoryPrefix, StringComparison.Ordinal))
            {
                violations.Add($"Allowlist entry '{entry.RelativePath}' must not list a composition root or adapter file.");
            }

            if (!fileProviderReferences.TryGetValue(entry.RelativePath, out IReadOnlyList<string>? providers))
            {
                violations.Add($"Stale allowlist entry '{entry.RelativePath}': file does not exist in Hexalith.Memories.Server. Remove it and lower MaximumAllowedFiles.");
            }
            else if (providers.Count == 0)
            {
                violations.Add($"Stale allowlist entry '{entry.RelativePath}': file no longer references any provider SDK. Remove it and lower MaximumAllowedFiles.");
            }
        }

        foreach ((string relativePath, IReadOnlyList<string> namespaces) in fileNamespaces.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
        {
            bool inRedisAdapterDir = relativePath.StartsWith(ProviderBoundaryAllowlist.RedisAdapterDirectoryPrefix, StringComparison.Ordinal);
            bool inFalkorAdapterDir = relativePath.StartsWith(ProviderBoundaryAllowlist.FalkorDbAdapterDirectoryPrefix, StringComparison.Ordinal);

            bool hasGlobalType = namespaces.Count == 0 || namespaces.Contains(string.Empty, StringComparer.Ordinal);
            if (inRedisAdapterDir && hasGlobalType)
            {
                violations.Add($"Adapter file '{relativePath}' must declare namespace '{ProviderBoundaryAllowlist.RedisAdapterNamespace}', found global namespace.");
            }

            if (inFalkorAdapterDir && hasGlobalType)
            {
                violations.Add($"Adapter file '{relativePath}' must declare namespace '{ProviderBoundaryAllowlist.FalkorDbAdapterNamespace}', found global namespace.");
            }

            foreach (string ns in namespaces.Where(static name => name.Length > 0))
            {
                bool isRedisAdapterNs = IsNamespaceOrChild(ns, ProviderBoundaryAllowlist.RedisAdapterNamespace);
                bool isFalkorAdapterNs = IsNamespaceOrChild(ns, ProviderBoundaryAllowlist.FalkorDbAdapterNamespace);

                if (isRedisAdapterNs && !inRedisAdapterDir)
                {
                    violations.Add($"File '{relativePath}' declares namespace '{ns}' outside '{ProviderBoundaryAllowlist.RedisAdapterDirectoryPrefix}'.");
                }

                if (isFalkorAdapterNs && !inFalkorAdapterDir)
                {
                    violations.Add($"File '{relativePath}' declares namespace '{ns}' outside '{ProviderBoundaryAllowlist.FalkorDbAdapterDirectoryPrefix}'.");
                }

                if (inRedisAdapterDir && !isRedisAdapterNs)
                {
                    violations.Add($"Adapter file '{relativePath}' must declare namespace '{ProviderBoundaryAllowlist.RedisAdapterNamespace}', found '{ns}'.");
                }

                if (inFalkorAdapterDir && !isFalkorAdapterNs)
                {
                    violations.Add($"Adapter file '{relativePath}' must declare namespace '{ProviderBoundaryAllowlist.FalkorDbAdapterNamespace}', found '{ns}'.");
                }
            }
        }

        foreach ((string relativePath, IReadOnlyList<string> providers) in fileProviderReferences.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
        {
            if (providers.Count == 0)
            {
                continue;
            }

            if (ProviderBoundaryAllowlist.CompositionRootFiles.Contains(relativePath))
            {
                continue;
            }

            if (relativePath.StartsWith(ProviderBoundaryAllowlist.RedisAdapterDirectoryPrefix, StringComparison.Ordinal))
            {
                if (providers.Contains(NFalkorDbProvider, StringComparer.Ordinal))
                {
                    violations.Add($"Redis adapter '{relativePath}' must not reference '{NFalkorDbProvider}'.");
                }

                continue;
            }

            if (relativePath.StartsWith(ProviderBoundaryAllowlist.FalkorDbAdapterDirectoryPrefix, StringComparison.Ordinal))
            {
                if (providers.Contains(NRedisStackProvider, StringComparer.Ordinal))
                {
                    violations.Add($"FalkorDB adapter '{relativePath}' must not reference '{NRedisStackProvider}'.");
                }

                continue;
            }

            if (!allowlistMap.ContainsKey(relativePath))
            {
                violations.Add(
                    $"Unallowlisted provider reference in '{relativePath}': [{string.Join(", ", providers)}]. Move provider access into Adapters.Redis or Adapters.FalkorDb.");
            }
        }

        return violations;
    }

    /// <summary>
    /// Inspects compiled reflection metadata for all types in <paramref name="assembly"/> matching
    /// <paramref name="protectedNamespacePrefixes"/> (including nested and compiler-generated types)
    /// to verify zero compiled references to Redis or FalkorDB SDK types.
    /// </summary>
    /// <param name="assembly">The compiled Server assembly.</param>
    /// <param name="protectedNamespacePrefixes">Namespace prefixes that must be provider-free.</param>
    /// <param name="inspectedTypeCount">The number of matching compiled types inspected.</param>
    /// <returns>All detected compiled-type violations.</returns>
    internal static IReadOnlyList<string> FindCompiledAssemblyViolations(
        Assembly assembly,
        IReadOnlyList<string> protectedNamespacePrefixes,
        out int inspectedTypeCount)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(protectedNamespacePrefixes);

        List<string> violations = [];
        inspectedTypeCount = 0;

        const BindingFlags AllDeclared =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        foreach (Type type in assembly.GetTypes())
        {
            string? ns = GetRootNamespace(type);
            if (ns is null || !protectedNamespacePrefixes.Any(prefix => IsNamespaceOrChild(ns, prefix)))
            {
                continue;
            }

            inspectedTypeCount++;
            CheckRuntimeType(type, type.BaseType, "base type", violations);

            foreach (Type iface in type.GetInterfaces())
            {
                CheckRuntimeType(type, iface, "interface", violations);
            }

            foreach (FieldInfo field in type.GetFields(AllDeclared))
            {
                CheckRuntimeType(type, field.FieldType, $"field '{field.Name}'", violations);
            }

            foreach (PropertyInfo property in type.GetProperties(AllDeclared))
            {
                CheckRuntimeType(type, property.PropertyType, $"property '{property.Name}'", violations);
            }

            foreach (EventInfo ev in type.GetEvents(AllDeclared))
            {
                CheckRuntimeType(type, ev.EventHandlerType, $"event '{ev.Name}'", violations);
            }

            foreach (ConstructorInfo ctor in type.GetConstructors(AllDeclared))
            {
                CheckMethodBase(type, ctor, ".ctor", violations);
            }

            foreach (MethodInfo method in type.GetMethods(AllDeclared))
            {
                CheckRuntimeType(type, method.ReturnType, $"method '{method.Name}' return type", violations);
                CheckMethodBase(type, method, $"method '{method.Name}'", violations);
            }

            foreach (CustomAttributeData attr in type.CustomAttributes)
            {
                CheckRuntimeType(type, attr.AttributeType, "custom attribute", violations);
            }
        }

        return [.. violations.Distinct(StringComparer.Ordinal).OrderBy(static v => v, StringComparer.Ordinal)];
    }

    private static void CheckMethodBase(Type owner, MethodBase method, string label, List<string> violations)
    {
        foreach (ParameterInfo parameter in method.GetParameters())
        {
            CheckRuntimeType(owner, parameter.ParameterType, $"{label} parameter '{parameter.Name}'", violations);
        }

        if (method.IsGenericMethod)
        {
            foreach (Type genericArg in method.GetGenericArguments())
            {
                CheckRuntimeType(owner, genericArg, $"{label} generic argument", violations);
            }
        }

        MethodBody? body = null;
        try
        {
            body = method.GetMethodBody();
        }
        catch (InvalidOperationException)
        {
        }

        if (body is null)
        {
            return;
        }

        foreach (LocalVariableInfo local in body.LocalVariables)
        {
            CheckRuntimeType(owner, local.LocalType, $"{label} local variable #{local.LocalIndex}", violations);
        }

        foreach (ExceptionHandlingClause clause in body.ExceptionHandlingClauses)
        {
            if (clause.Flags == ExceptionHandlingClauseOptions.Clause)
            {
                CheckRuntimeType(owner, clause.CatchType, $"{label} catch clause", violations);
            }
        }
    }

    private static void CheckRuntimeType(Type owner, Type? candidate, string site, List<string> violations)
    {
        if (candidate is null)
        {
            return;
        }

        if (candidate.IsByRef || candidate.IsArray || candidate.IsPointer)
        {
            CheckRuntimeType(owner, candidate.GetElementType(), site, violations);
            return;
        }

        string? provider = MatchForbiddenRuntimeType(candidate);
        if (provider is not null)
        {
            violations.Add($"{owner.FullName} ({site}) references forbidden provider type '{candidate.FullName}' ({provider}).");
        }

        if (candidate.IsGenericType)
        {
            foreach (Type arg in candidate.GetGenericArguments())
            {
                CheckRuntimeType(owner, arg, site, violations);
            }
        }
    }

    private static string? MatchForbiddenRuntimeType(Type type)
    {
        string? assemblyName = type.Assembly.GetName().Name;
        string? ns = type.Namespace;

        foreach (string provider in ForbiddenProviders)
        {
            if ((!string.IsNullOrEmpty(assemblyName) && IsNamespaceOrChild(assemblyName, provider))
                || (!string.IsNullOrEmpty(ns) && IsNamespaceOrChild(ns, provider)))
            {
                return provider;
            }
        }

        return null;
    }

    private static string? GetRootNamespace(Type type)
    {
        Type current = type;
        while (current.DeclaringType is not null)
        {
            current = current.DeclaringType;
        }

        return current.Namespace;
    }

    private static void CollectProviderPrefix(string candidate, HashSet<string> found)
    {
        string normalized = candidate.Replace("global::", string.Empty, StringComparison.Ordinal).Trim();
        foreach (string provider in ForbiddenProviders)
        {
            if (IsNamespaceOrChild(normalized, provider))
            {
                _ = found.Add(provider);
            }
        }
    }

    private static void CollectFromSymbol(ISymbol? symbol, HashSet<string> found)
    {
        if (symbol is null)
        {
            return;
        }

        if (symbol is ITypeSymbol typeSymbol)
        {
            CollectFromTypeSymbol(typeSymbol, found);
            return;
        }

        CollectFromContaining(symbol.ContainingAssembly?.Name, symbol.ContainingNamespace?.ToDisplayString(), found);

        switch (symbol)
        {
            case IMethodSymbol method:
                CollectFromTypeSymbol(method.ReturnType, found);
                CollectFromTypeSymbol(method.ContainingType, found);
                foreach (IParameterSymbol parameter in method.Parameters)
                {
                    CollectFromTypeSymbol(parameter.Type, found);
                }

                foreach (ITypeSymbol typeArg in method.TypeArguments)
                {
                    CollectFromTypeSymbol(typeArg, found);
                }

                break;

            case IPropertySymbol property:
                CollectFromTypeSymbol(property.Type, found);
                CollectFromTypeSymbol(property.ContainingType, found);
                break;

            case IFieldSymbol field:
                CollectFromTypeSymbol(field.Type, found);
                CollectFromTypeSymbol(field.ContainingType, found);
                break;

            case ILocalSymbol local:
                CollectFromTypeSymbol(local.Type, found);
                break;

            case IParameterSymbol parameter:
                CollectFromTypeSymbol(parameter.Type, found);
                break;
        }
    }

    private static void CollectFromTypeSymbol(ITypeSymbol? typeSymbol, HashSet<string> found)
    {
        if (typeSymbol is null || typeSymbol.TypeKind == TypeKind.Error)
        {
            return;
        }

        switch (typeSymbol)
        {
            case IArrayTypeSymbol arrayType:
                CollectFromTypeSymbol(arrayType.ElementType, found);
                return;

            case IPointerTypeSymbol pointerType:
                CollectFromTypeSymbol(pointerType.PointedAtType, found);
                return;
        }

        CollectFromContaining(typeSymbol.ContainingAssembly?.Name, typeSymbol.ContainingNamespace?.ToDisplayString(), found);

        if (typeSymbol is INamedTypeSymbol named)
        {
            foreach (ITypeSymbol arg in named.TypeArguments)
            {
                CollectFromTypeSymbol(arg, found);
            }
        }
    }

    private static void CollectFromContaining(string? assemblyName, string? namespaceName, HashSet<string> found)
    {
        foreach (string provider in ForbiddenProviders)
        {
            if ((!string.IsNullOrEmpty(assemblyName) && IsNamespaceOrChild(assemblyName, provider))
                || (!string.IsNullOrEmpty(namespaceName) && IsNamespaceOrChild(namespaceName, provider)))
            {
                _ = found.Add(provider);
            }
        }
    }

    private static bool IsNamespaceOrChild(string value, string prefix)
        => string.Equals(value, prefix, StringComparison.Ordinal)
        || (value.Length > prefix.Length
            && value.StartsWith(prefix, StringComparison.Ordinal)
            && value[prefix.Length] == '.');
}
