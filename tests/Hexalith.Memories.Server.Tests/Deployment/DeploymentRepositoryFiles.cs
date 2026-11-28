// <copyright file="DeploymentRepositoryFiles.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Deployment;

using Hexalith.Memories.AppHost;

internal static class DeploymentRepositoryFiles
{
    /// <summary>Locates the checkout of the test assembly before considering the caller's working directory.</summary>
    internal static string ResolveRepoRoot()
        => RepositoryRootLocator.Resolve(AppContext.BaseDirectory, Directory.GetCurrentDirectory());

    /// <summary>Resolves a repository-relative path expressed as a string or path segments.</summary>
    internal static string ResolveRepoPath(params string[] segments)
        => Path.Combine(ResolveRepoRoot(), Path.Combine(segments).Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Reads the exact source text, including authored line endings.</summary>
    internal static string ReadRepoFile(params string[] segments) => File.ReadAllText(ResolveRepoPath(segments));

    /// <summary>Reads source with LF line endings for assertions against multiline literals.</summary>
    internal static string ReadNormalizedRepoFile(string root, params string[] segments)
        => File.ReadAllText(Path.Combine(root, Path.Combine(segments).Replace('/', Path.DirectorySeparatorChar)))
            .Replace("\r\n", "\n", StringComparison.Ordinal);
}
