// <copyright file="ProviderBoundaryGuardTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Architecture;

using System.Reflection;

using Hexalith.Memories.Server.Consistency;
using Hexalith.Memories.Server.Search;
using Hexalith.Memories.TestHelpers.Documentation;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using Shouldly;

/// <summary>
/// Story 34.37 (NFR15 / AD-8) ratcheting architecture guard ensuring <c>StackExchange.Redis</c>,
/// <c>NRedisStack</c>, and <c>NFalkorDB</c> client references in <c>Hexalith.Memories.Server</c>
/// live only in composition roots, <c>Adapters.Redis</c>, <c>Adapters.FalkorDb</c>, or the
/// explicit shrinking allowlist (with zero <c>Search/</c> or <c>Consistency/</c> entries).
/// </summary>
public sealed class ProviderBoundaryGuardTests
{
    private static readonly CSharpParseOptions ServerParseOptions = CSharpParseOptions.Default.WithPreprocessorSymbols(
        typeof(SyntacticSearchService).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(static attribute => attribute.Key == "ServerDefineConstants").Value!
            .Split([';', ',', ' '], StringSplitOptions.RemoveEmptyEntries));

    private static readonly MetadataReference[] References = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator)
        .Where(static path => !string.Equals(
            Path.GetFileNameWithoutExtension(path),
            "Hexalith.Memories.Server",
            StringComparison.OrdinalIgnoreCase))
        .Select(static path => MetadataReference.CreateFromFile(path))
        .ToArray();

    private static readonly SyntaxTree ImplicitServerGlobalUsings = CSharpSyntaxTree.ParseText("""
        global using System;
        global using System.Collections.Generic;
        global using System.IO;
        global using System.Linq;
        global using System.Net.Http;
        global using System.Threading;
        global using System.Threading.Tasks;
        global using Microsoft.AspNetCore.Builder;
        global using Microsoft.AspNetCore.Http;
        global using Microsoft.AspNetCore.Routing;
        global using Microsoft.Extensions.Configuration;
        global using Microsoft.Extensions.DependencyInjection;
        global using Microsoft.Extensions.Hosting;
        global using Microsoft.Extensions.Logging;
        global using Hexalith.Memories.Contracts.V1;
        global using Hexalith.Memories.Server.Workflows.Contracts;
        """);

    [Fact]
    public void ServerSources_EnforceProviderBoundaryWithShrinkingAllowlist()
    {
        string repoRoot = TestRepository.Root;
        string serverRoot = Path.Combine(repoRoot, "src", "Hexalith.Memories.Server");
        IEnumerable<string> linkedSources = typeof(SyntacticSearchService).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Where(static attribute => attribute.Key == "ServerLinkedSource")
            .Select(static attribute => attribute.Value!);
        (string RelativePath, string Text)[] sources = ServerSourcePaths(serverRoot, linkedSources)
            .Select(path => (NormalizeRelativePath(serverRoot, path), File.ReadAllText(path)))
            .ToArray();

        sources.Length.ShouldBeGreaterThan(0);

        SyntaxTree[] trees = sources
            .Select(static s => ParseServerSource(s.Text, s.RelativePath))
            .ToArray();
        CSharpCompilation compilation = CSharpCompilation.Create(
            "ProviderBoundaryGuard",
            [ImplicitServerGlobalUsings, .. trees],
            References);

        IReadOnlyList<string>[] providerResults = new IReadOnlyList<string>[sources.Length];
        IReadOnlyList<string>[] namespaceResults = new IReadOnlyList<string>[sources.Length];

        _ = Parallel.For(0, sources.Length, i =>
        {
            providerResults[i] = ProviderBoundaryAnalyzer.FindProviderReferencesInCompilation(compilation, trees[i]);
            namespaceResults[i] = ProviderBoundaryAnalyzer.FindDeclaredNamespaces(trees[i]);
        });

        Dictionary<string, IReadOnlyList<string>> providerReferences = new(sources.Length, StringComparer.Ordinal);
        Dictionary<string, IReadOnlyList<string>> declaredNamespaces = new(sources.Length, StringComparer.Ordinal);

        for (int i = 0; i < sources.Length; i++)
        {
            string relativePath = sources[i].RelativePath;
            providerReferences[relativePath] = providerResults[i];
            declaredNamespaces[relativePath] = namespaceResults[i];
        }

        IReadOnlyList<string> violations = ProviderBoundaryAnalyzer.EvaluateBoundary(
            providerReferences,
            declaredNamespaces,
            ProviderBoundaryAllowlist.Entries,
            ProviderBoundaryAllowlist.MaximumAllowedFiles);

        violations.ShouldBeEmpty(
            "Provider SDK references in Hexalith.Memories.Server must live only in composition roots, Adapters.Redis, Adapters.FalkorDb, or the shrinking allowlist:\n"
            + string.Join("\n", violations));
    }

    [Fact]
    public void ServerSourcePaths_LinkedProviderOutsideServer_IsCheckedByPhysicalPath()
    {
        string root = Path.Combine(TestRepository.Root, "src", "Hexalith.Memories.Server");
        const string Linked = "../Shared/LinkedProvider.cs";
        string path = ServerSourcePaths(root, [Linked])
            .Select(file => NormalizeRelativePath(root, file))
            .Single(file => file == Linked);
        SyntaxTree tree = ParseServerSource("""
            namespace Hexalith.Memories.Server.Search;
            internal static class LinkedProvider
            {
                internal static object Open() => StackExchange.Redis.ConnectionMultiplexer.Connect("localhost");
            }
            """, path);

        IReadOnlyList<string> violations = ProviderBoundaryAnalyzer.EvaluateBoundary(
            new Dictionary<string, IReadOnlyList<string>> { [path] = ProviderBoundaryAnalyzer.FindProviderReferencesInSyntax(tree) },
            new Dictionary<string, IReadOnlyList<string>> { [path] = ProviderBoundaryAnalyzer.FindDeclaredNamespaces(tree) },
            allowlist: [],
            maximumAllowedFiles: 0);

        violations.ShouldHaveSingleItem().ShouldContain(Linked);
    }

    [Fact]
    public void ServerParseOptions_IncludeActiveFrameworkBranches()
    {
        SyntaxTree tree = ParseServerSource("""
            namespace Hexalith.Memories.Server.Search;
            internal static class ConditionalReference
            {
            #if NET11_0
                internal static System.Type Key() => typeof(StackExchange.Redis.RedisKey);
            #endif
            }
            """, "Search/ConditionalReference.cs");

        ProviderBoundaryAnalyzer.FindProviderReferencesInSyntax(tree)
            .ShouldContain(ProviderBoundaryAnalyzer.StackExchangeRedisProvider);
    }

    [Fact]
    public void ServerCompiledAssembly_SearchAndConsistencyNamespacesHaveZeroProviderSdkReferences()
    {
        IReadOnlyList<string> violations = ProviderBoundaryAnalyzer.FindCompiledAssemblyViolations(
            typeof(SyntacticSearchService).Assembly,
            [
                typeof(SyntacticSearchService).Namespace!,
                typeof(ConsistencyInspectionService).Namespace!,
            ],
            out int inspectedTypeCount);

        inspectedTypeCount.ShouldBeGreaterThan(20, "Compiled assembly scan must inspect Search and Consistency types.");
        violations.ShouldBeEmpty(
            "Compiled types in Hexalith.Memories.Server.Search and Hexalith.Memories.Server.Consistency must contain zero Redis/NRedisStack/FalkorDB SDK references:\n"
            + string.Join("\n", violations));
    }

    [Fact]
    public void ProviderBoundaryAllowlist_ContainsOnlyApprovedLegacyPaths()
    {
        // Independent of the mutable ceiling. Remove the matching fixture line when
        // retiring an exception, so a later swap cannot restore the retired path.
        string[] approved = File.ReadAllLines(Path.Combine(
            AppContext.BaseDirectory, "Fixtures", "Architecture", "ProviderBoundaryApprovedPaths.txt"));
        string[] current = [.. ProviderBoundaryAllowlist.Entries.Select(static entry => entry.RelativePath)];

        current.Except(approved, StringComparer.Ordinal).ShouldBeEmpty("New provider exceptions are forbidden.");
        approved.Except(current, StringComparer.Ordinal).ShouldBeEmpty("Remove retired paths from the approved fixture.");
    }

    [Fact]
    public void ProviderBoundaryAllowlist_ContainsZeroSearchOrConsistencyEntries()
    {
        ProviderBoundaryAllowlist.Entries
            .Where(static entry =>
                entry.RelativePath.StartsWith("Search/", StringComparison.Ordinal)
                || entry.RelativePath.StartsWith("Consistency/", StringComparison.Ordinal))
            .ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Search/NewSearchViolation.cs", "namespace Hexalith.Memories.Server.Search; using StackExchange.Redis; internal sealed class X { }", ProviderBoundaryAnalyzer.StackExchangeRedisProvider)]
    [InlineData("Consistency/NewConsistencyViolation.cs", "namespace Hexalith.Memories.Server.Consistency; using NRedisStack.Search; internal sealed class X { }", ProviderBoundaryAnalyzer.NRedisStackProvider)]
    [InlineData("Workflows/NewWorkflowViolation.cs", "namespace Hexalith.Memories.Server.Workflows; using NFalkorDB; internal sealed class X { }", ProviderBoundaryAnalyzer.NFalkorDbProvider)]
    [InlineData("Search/FullyQualifiedViolation.cs", "namespace Hexalith.Memories.Server.Search; internal sealed class X { public StackExchange.Redis.RedisKey Key { get; } }", ProviderBoundaryAnalyzer.StackExchangeRedisProvider)]
    [InlineData("Consistency/GlobalQualifiedViolation.cs", "namespace Hexalith.Memories.Server.Consistency; internal sealed class X { public global::NFalkorDB.FalkorDB? Graph { get; } }", ProviderBoundaryAnalyzer.NFalkorDbProvider)]
    public void EvaluateBoundary_UnallowlistedProviderReference_ShouldFail(
        string relativePath,
        string sourceCode,
        string expectedProvider)
    {
        SyntaxTree tree = CSharpSyntaxTree.ParseText(sourceCode, path: relativePath);
        Dictionary<string, IReadOnlyList<string>> refs = new(StringComparer.Ordinal)
        {
            [relativePath] = ProviderBoundaryAnalyzer.FindProviderReferencesInSyntax(tree),
        };
        Dictionary<string, IReadOnlyList<string>> namespaces = new(StringComparer.Ordinal)
        {
            [relativePath] = ProviderBoundaryAnalyzer.FindDeclaredNamespaces(tree),
        };

        IReadOnlyList<string> violations = ProviderBoundaryAnalyzer.EvaluateBoundary(
            refs,
            namespaces,
            allowlist: [],
            maximumAllowedFiles: 0);

        violations.Count.ShouldBe(1);
        violations[0].ShouldContain(relativePath);
        violations[0].ShouldContain(expectedProvider);
    }

    [Fact]
    public void EvaluateBoundary_IndirectSemanticProviderReferenceWithoutUsing_ShouldFail()
    {
        const string helperPath = "Adapters/Redis/KeyFactory.cs";
        const string consumerPath = "Search/IndirectLeak.cs";

        SyntaxTree helperTree = CSharpSyntaxTree.ParseText(
            """
            namespace Hexalith.Memories.Server.Adapters.Redis;
            using StackExchange.Redis;
            internal static class KeyFactory
            {
                internal static RedisKey Create(string raw) => raw;
            }
            """,
            path: helperPath);
        SyntaxTree consumerTree = CSharpSyntaxTree.ParseText(
            """
            namespace Hexalith.Memories.Server.Search;
            using Hexalith.Memories.Server.Adapters.Redis;
            internal sealed class IndirectLeak
            {
                public string Read()
                {
                    var key = KeyFactory.Create("tenant-a:mu:1");
                    return key.ToString();
                }
            }
            """,
            path: consumerPath);

        CSharpCompilation compilation = CSharpCompilation.Create(
            "SemanticLeakGuardTest",
            [ImplicitServerGlobalUsings, helperTree, consumerTree],
            References);

        Dictionary<string, IReadOnlyList<string>> refs = new(StringComparer.Ordinal)
        {
            [helperPath] = ProviderBoundaryAnalyzer.FindProviderReferencesInCompilation(compilation, helperTree),
            [consumerPath] = ProviderBoundaryAnalyzer.FindProviderReferencesInCompilation(compilation, consumerTree),
        };
        Dictionary<string, IReadOnlyList<string>> namespaces = new(StringComparer.Ordinal)
        {
            [helperPath] = ProviderBoundaryAnalyzer.FindDeclaredNamespaces(helperTree),
            [consumerPath] = ProviderBoundaryAnalyzer.FindDeclaredNamespaces(consumerTree),
        };

        IReadOnlyList<string> violations = ProviderBoundaryAnalyzer.EvaluateBoundary(
            refs,
            namespaces,
            allowlist: [],
            maximumAllowedFiles: 0);

        violations.Count.ShouldBe(1);
        violations[0].ShouldContain(consumerPath);
        violations[0].ShouldContain(ProviderBoundaryAnalyzer.StackExchangeRedisProvider);
    }

    [Theory]
    [InlineData("Adapters/Redis/MixedScope.cs", "namespace Hexalith.Memories.Server.Adapters.Redis { } internal class GlobalHelper { public System.Type Key() => typeof(StackExchange.Redis.RedisKey); }", ProviderBoundaryAllowlist.RedisAdapterNamespace)]
    [InlineData("Adapters/Redis/GlobalRedisHelper.cs", "using StackExchange.Redis; internal static class GlobalRedisHelper { public static RedisKey Key(string k) => k; }", ProviderBoundaryAllowlist.RedisAdapterNamespace)]
    [InlineData("Adapters/FalkorDb/GlobalFalkorHelper.cs", "using NFalkorDB; internal static class GlobalFalkorHelper { public static FalkorDB? Graph => null; }", ProviderBoundaryAllowlist.FalkorDbAdapterNamespace)]
    public void EvaluateBoundary_NamespaceLessFileInsideAdapterDirectory_ShouldFail(
        string relativePath,
        string sourceCode,
        string expectedNamespace)
    {
        SyntaxTree tree = CSharpSyntaxTree.ParseText(sourceCode, path: relativePath);
        Dictionary<string, IReadOnlyList<string>> refs = new(StringComparer.Ordinal)
        {
            [relativePath] = ProviderBoundaryAnalyzer.FindProviderReferencesInSyntax(tree),
        };
        Dictionary<string, IReadOnlyList<string>> namespaces = new(StringComparer.Ordinal)
        {
            [relativePath] = ProviderBoundaryAnalyzer.FindDeclaredNamespaces(tree),
        };

        IReadOnlyList<string> violations = ProviderBoundaryAnalyzer.EvaluateBoundary(
            refs,
            namespaces,
            allowlist: [],
            maximumAllowedFiles: 0);

        violations.ShouldContain(v => v.Contains(relativePath, StringComparison.Ordinal)
            && v.Contains(expectedNamespace, StringComparison.Ordinal)
            && v.Contains("global namespace", StringComparison.Ordinal));
    }

    [Fact]
    public void EvaluateBoundary_ImplicitRedisKeyConversionInBaseConstructors_ShouldFail()
    {
        const string basePath = "Adapters/Redis/KeyedBase.cs";
        const string classicDerivedPath = "Search/ClassicDerivedLeak.cs";
        const string primaryDerivedPath = "Consistency/PrimaryDerivedLeak.cs";

        SyntaxTree baseTree = CSharpSyntaxTree.ParseText(
            """
            namespace Hexalith.Memories.Server.Adapters.Redis;
            using StackExchange.Redis;
            internal abstract class KeyedBase
            {
                protected KeyedBase(RedisKey key) => Key = key;
                protected RedisKey Key { get; }
            }
            """,
            path: basePath);
        SyntaxTree classicDerivedTree = CSharpSyntaxTree.ParseText(
            """
            namespace Hexalith.Memories.Server.Search;
            using Hexalith.Memories.Server.Adapters.Redis;
            internal sealed class ClassicDerivedLeak : KeyedBase
            {
                public ClassicDerivedLeak(string raw) : base(raw)
                {
                }
            }
            """,
            path: classicDerivedPath);
        SyntaxTree primaryDerivedTree = CSharpSyntaxTree.ParseText(
            """
            namespace Hexalith.Memories.Server.Consistency;
            using Hexalith.Memories.Server.Adapters.Redis;
            internal sealed class PrimaryDerivedLeak(string raw) : KeyedBase(raw);
            """,
            path: primaryDerivedPath);

        CSharpCompilation compilation = CSharpCompilation.Create(
            "BaseCtorConversionGuardTest",
            [ImplicitServerGlobalUsings, baseTree, classicDerivedTree, primaryDerivedTree],
            References);

        Dictionary<string, IReadOnlyList<string>> refs = new(StringComparer.Ordinal)
        {
            [basePath] = ProviderBoundaryAnalyzer.FindProviderReferencesInCompilation(compilation, baseTree),
            [classicDerivedPath] = ProviderBoundaryAnalyzer.FindProviderReferencesInCompilation(compilation, classicDerivedTree),
            [primaryDerivedPath] = ProviderBoundaryAnalyzer.FindProviderReferencesInCompilation(compilation, primaryDerivedTree),
        };
        Dictionary<string, IReadOnlyList<string>> namespaces = new(StringComparer.Ordinal)
        {
            [basePath] = ProviderBoundaryAnalyzer.FindDeclaredNamespaces(baseTree),
            [classicDerivedPath] = ProviderBoundaryAnalyzer.FindDeclaredNamespaces(classicDerivedTree),
            [primaryDerivedPath] = ProviderBoundaryAnalyzer.FindDeclaredNamespaces(primaryDerivedTree),
        };

        IReadOnlyList<string> violations = ProviderBoundaryAnalyzer.EvaluateBoundary(
            refs,
            namespaces,
            allowlist: [],
            maximumAllowedFiles: 0);

        violations.Count.ShouldBe(2);
        violations.ShouldContain(static v => v.Contains(classicDerivedPath, StringComparison.Ordinal)
            && v.Contains(ProviderBoundaryAnalyzer.StackExchangeRedisProvider, StringComparison.Ordinal));
        violations.ShouldContain(static v => v.Contains(primaryDerivedPath, StringComparison.Ordinal)
            && v.Contains(ProviderBoundaryAnalyzer.StackExchangeRedisProvider, StringComparison.Ordinal));
    }

    [Fact]
    public void EvaluateBoundary_GrowingAllowlistPastCeiling_ShouldFail()
    {
        Dictionary<string, IReadOnlyList<string>> refs = new(StringComparer.Ordinal)
        {
            ["Legacy/One.cs"] = [ProviderBoundaryAnalyzer.StackExchangeRedisProvider],
            ["Legacy/Two.cs"] = [ProviderBoundaryAnalyzer.StackExchangeRedisProvider],
        };
        Dictionary<string, IReadOnlyList<string>> namespaces = new(StringComparer.Ordinal)
        {
            ["Legacy/One.cs"] = ["Hexalith.Memories.Server.Legacy"],
            ["Legacy/Two.cs"] = ["Hexalith.Memories.Server.Legacy"],
        };
        ProviderBoundaryAllowlistEntry[] grownAllowlist =
        [
            new("Legacy/One.cs", "34.61", "Legacy file one."),
            new("Legacy/Two.cs", "34.61", "Legacy file two."),
        ];

        IReadOnlyList<string> violations = ProviderBoundaryAnalyzer.EvaluateBoundary(
            refs,
            namespaces,
            grownAllowlist,
            maximumAllowedFiles: 1);

        violations.ShouldContain(static v => v.Contains("grew beyond its ratcheting ceiling", StringComparison.Ordinal));
    }

    [Fact]
    public void EvaluateBoundary_StaleAllowlistEntry_ShouldFail()
    {
        Dictionary<string, IReadOnlyList<string>> refs = new(StringComparer.Ordinal)
        {
            ["Legacy/AlreadyExtracted.cs"] = [],
        };
        Dictionary<string, IReadOnlyList<string>> namespaces = new(StringComparer.Ordinal)
        {
            ["Legacy/AlreadyExtracted.cs"] = ["Hexalith.Memories.Server.Legacy"],
        };
        ProviderBoundaryAllowlistEntry[] staleAllowlist =
        [
            new("Legacy/AlreadyExtracted.cs", "34.61", "Already extracted."),
        ];

        IReadOnlyList<string> violations = ProviderBoundaryAnalyzer.EvaluateBoundary(
            refs,
            namespaces,
            staleAllowlist,
            maximumAllowedFiles: 1);

        violations.ShouldContain(static v => v.Contains("Stale allowlist entry", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Search/Leaked.cs")]
    [InlineData("Consistency/Leaked.cs")]
    public void EvaluateBoundary_AllowlistContainingSearchOrConsistency_ShouldFail(string forbiddenPath)
    {
        Dictionary<string, IReadOnlyList<string>> refs = new(StringComparer.Ordinal)
        {
            [forbiddenPath] = [ProviderBoundaryAnalyzer.StackExchangeRedisProvider],
        };
        Dictionary<string, IReadOnlyList<string>> namespaces = new(StringComparer.Ordinal)
        {
            [forbiddenPath] = ["Hexalith.Memories.Server.Search"],
        };
        ProviderBoundaryAllowlistEntry[] allowlist =
        [
            new(forbiddenPath, "34.37", "Forbidden test entry."),
        ];

        IReadOnlyList<string> violations = ProviderBoundaryAnalyzer.EvaluateBoundary(
            refs,
            namespaces,
            allowlist,
            maximumAllowedFiles: 1);

        violations.ShouldContain(static v => v.Contains("Search/ and Consistency/ must have zero allowlisted provider references", StringComparison.Ordinal));
    }

    [Fact]
    public void EvaluateBoundary_AdapterNamespaceOutsideAdapterDirectory_ShouldFail()
    {
        const string smuggledPath = "Search/SmuggledRedisAdapter.cs";
        SyntaxTree tree = CSharpSyntaxTree.ParseText(
            "namespace Hexalith.Memories.Server.Adapters.Redis; using StackExchange.Redis; internal sealed class Smuggled { }",
            path: smuggledPath);
        Dictionary<string, IReadOnlyList<string>> refs = new(StringComparer.Ordinal)
        {
            [smuggledPath] = ProviderBoundaryAnalyzer.FindProviderReferencesInSyntax(tree),
        };
        Dictionary<string, IReadOnlyList<string>> namespaces = new(StringComparer.Ordinal)
        {
            [smuggledPath] = ProviderBoundaryAnalyzer.FindDeclaredNamespaces(tree),
        };

        IReadOnlyList<string> violations = ProviderBoundaryAnalyzer.EvaluateBoundary(
            refs,
            namespaces,
            allowlist: [],
            maximumAllowedFiles: 0);

        violations.ShouldContain(static v => v.Contains("declares namespace", StringComparison.Ordinal));
        violations.ShouldContain(static v => v.Contains("Unallowlisted provider reference", StringComparison.Ordinal));
    }

    [Fact]
    public void EvaluateBoundary_CrossProviderLeakageInsideAdapters_ShouldFail()
    {
        Dictionary<string, IReadOnlyList<string>> refs = new(StringComparer.Ordinal)
        {
            ["Adapters/Redis/BadRedisAdapter.cs"] = [ProviderBoundaryAnalyzer.StackExchangeRedisProvider, ProviderBoundaryAnalyzer.NFalkorDbProvider],
            ["Adapters/FalkorDb/BadFalkorAdapter.cs"] = [ProviderBoundaryAnalyzer.NFalkorDbProvider, ProviderBoundaryAnalyzer.NRedisStackProvider],
        };
        Dictionary<string, IReadOnlyList<string>> namespaces = new(StringComparer.Ordinal)
        {
            ["Adapters/Redis/BadRedisAdapter.cs"] = [ProviderBoundaryAllowlist.RedisAdapterNamespace],
            ["Adapters/FalkorDb/BadFalkorAdapter.cs"] = [ProviderBoundaryAllowlist.FalkorDbAdapterNamespace],
        };

        IReadOnlyList<string> violations = ProviderBoundaryAnalyzer.EvaluateBoundary(
            refs,
            namespaces,
            allowlist: [],
            maximumAllowedFiles: 0);

        violations.Count.ShouldBe(2);
        violations.ShouldContain(static v => v.Contains("BadRedisAdapter.cs", StringComparison.Ordinal));
        violations.ShouldContain(static v => v.Contains("BadFalkorAdapter.cs", StringComparison.Ordinal));
    }

    [Fact]
    public void EvaluateBoundary_CommentsStringLiteralsCompositionRootsAndAdapters_ShouldPass()
    {
        const string commentOnlyCode = """
            namespace Hexalith.Memories.Server.Search;
            // Mentions StackExchange.Redis, NRedisStack, and NFalkorDB only in comments and strings.
            internal static class DocOnly
            {
                public const string Note = "StackExchange.Redis NRedisStack NFalkorDB";
            }
            """;
        SyntaxTree commentTree = CSharpSyntaxTree.ParseText(commentOnlyCode, path: "Search/DocOnly.cs");
        SyntaxTree redisAdapterTree = CSharpSyntaxTree.ParseText(
            "namespace Hexalith.Memories.Server.Adapters.Redis; using StackExchange.Redis; using NRedisStack.Search; internal sealed class OkRedis { }",
            path: "Adapters/Redis/OkRedis.cs");
        SyntaxTree falkorAdapterTree = CSharpSyntaxTree.ParseText(
            "namespace Hexalith.Memories.Server.Adapters.FalkorDb; using StackExchange.Redis; using NFalkorDB; internal sealed class OkFalkor { }",
            path: "Adapters/FalkorDb/OkFalkor.cs");
        SyntaxTree compositionRootTree = CSharpSyntaxTree.ParseText(
            "namespace Hexalith.Memories.Server.Hosting; using StackExchange.Redis; internal static class OkRoot { }",
            path: "Hosting/MemoriesServerServiceCollectionExtensions.cs");

        Dictionary<string, IReadOnlyList<string>> refs = new(StringComparer.Ordinal)
        {
            ["Search/DocOnly.cs"] = ProviderBoundaryAnalyzer.FindProviderReferencesInSyntax(commentTree),
            ["Adapters/Redis/OkRedis.cs"] = ProviderBoundaryAnalyzer.FindProviderReferencesInSyntax(redisAdapterTree),
            ["Adapters/FalkorDb/OkFalkor.cs"] = ProviderBoundaryAnalyzer.FindProviderReferencesInSyntax(falkorAdapterTree),
            ["Hosting/MemoriesServerServiceCollectionExtensions.cs"] = ProviderBoundaryAnalyzer.FindProviderReferencesInSyntax(compositionRootTree),
        };
        Dictionary<string, IReadOnlyList<string>> namespaces = new(StringComparer.Ordinal)
        {
            ["Search/DocOnly.cs"] = ProviderBoundaryAnalyzer.FindDeclaredNamespaces(commentTree),
            ["Adapters/Redis/OkRedis.cs"] = ProviderBoundaryAnalyzer.FindDeclaredNamespaces(redisAdapterTree),
            ["Adapters/FalkorDb/OkFalkor.cs"] = ProviderBoundaryAnalyzer.FindDeclaredNamespaces(falkorAdapterTree),
            ["Hosting/MemoriesServerServiceCollectionExtensions.cs"] = ProviderBoundaryAnalyzer.FindDeclaredNamespaces(compositionRootTree),
        };

        IReadOnlyList<string> violations = ProviderBoundaryAnalyzer.EvaluateBoundary(
            refs,
            namespaces,
            allowlist: [],
            maximumAllowedFiles: 0);

        violations.ShouldBeEmpty();
    }

    private static SyntaxTree ParseServerSource(string text, string path)
        => CSharpSyntaxTree.ParseText(text, ServerParseOptions, path);

    private static IEnumerable<string> ServerSourcePaths(string serverRoot, IEnumerable<string> linkedSources)
        => Directory.EnumerateFiles(serverRoot, "*.cs", SearchOption.AllDirectories)
            .Where(path => !IsBuildOutputPath(NormalizeRelativePath(serverRoot, path)))
            .Concat(linkedSources.Select(path => Path.GetFullPath(path.Replace('\\', '/'), serverRoot)))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);

    private static string NormalizeRelativePath(string rootPath, string fullPath)
        => Path.GetRelativePath(rootPath, fullPath).Replace('\\', '/');

    private static bool IsBuildOutputPath(string relativePath)
        => relativePath.Split('/').Any(static segment => segment is "bin" or "obj");
}
