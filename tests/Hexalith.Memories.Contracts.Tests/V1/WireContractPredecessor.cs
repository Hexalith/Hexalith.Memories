// <copyright file="WireContractPredecessor.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>Reads comparison data from Git objects, never from a candidate-supplied snapshot on disk.</summary>
internal static partial class WireContractPredecessor
{
    /// <summary>Reads the trusted hosted base or the available local Git predecessors.</summary>
    internal static IEnumerable<WireContractRegister> Read(string root)
    {
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true")
        {
            string eventName = Environment.GetEnvironmentVariable("GITHUB_EVENT_NAME") ?? string.Empty;
            string eventPath = Environment.GetEnvironmentVariable("GITHUB_EVENT_PATH")
                ?? throw new InvalidOperationException("The GitHub event path is required for the V1 wire contract predecessor.");
            string revision = ReadHostedRevision(eventName, File.ReadAllText(eventPath));
            if (ReadRegister(root, Git(root, "rev-parse", "--verify", $"{revision}^{{commit}}")) is { } register)
            {
                yield return register;
            }

            yield break;
        }

        foreach (WireContractRegister register in ReadLocal(root))
        {
            yield return register;
        }
    }

    /// <summary>Reads all independently available local reservations, even if the branch base predates the register.</summary>
    internal static IEnumerable<WireContractRegister> ReadLocal(string root)
    {
        string head = Git(root, "rev-parse", "--verify", "HEAD^{commit}");
        string refs = Git(root, "for-each-ref", "--format=%(refname)", "refs/remotes/origin/main");
        string? mergeBase = refs.Split('\n').Any(reference => reference == "refs/remotes/origin/main")
            ? Git(root, "merge-base", "HEAD", "refs/remotes/origin/main")
            : null;
        // Read the commit object, so a shallow checkout cannot disguise an unreadable parent as a root commit.
        const string parentPrefix = "parent ";
        string? parent = Git(root, "cat-file", "-p", head).Split('\n')
            .TakeWhile(line => !string.IsNullOrWhiteSpace(line))
            .FirstOrDefault(line => line.StartsWith(parentPrefix, StringComparison.Ordinal));
        string? firstParent = parent?[parentPrefix.Length..].Trim();

        // HEAD covers worktree edits. Both the branch base and the first parent can hold reservations
        // that are absent from the other, so neither substitutes for the other.
        foreach (string revision in new[] { head, mergeBase, firstParent }.OfType<string>().Distinct(StringComparer.Ordinal))
        {
            if (ReadRegister(root, revision) is { } register)
            {
                yield return register;
            }
        }
    }

    /// <summary>Reads the exact base SHA from the hosted event payload, rejecting unsupported or empty predecessors.</summary>
    internal static string ReadHostedRevision(string eventName, string eventJson)
    {
        using JsonDocument document = JsonDocument.Parse(eventJson);
        JsonElement payload = document.RootElement;
        string? revision = eventName switch
        {
            "pull_request" => payload.GetProperty("pull_request").GetProperty("base").GetProperty("sha").GetString(),
            "push" => payload.GetProperty("before").GetString(),
            _ => throw new InvalidOperationException($"Unsupported GitHub event '{eventName}' for the V1 wire contract predecessor."),
        };

        if (revision is null || !CommitId().IsMatch(revision) || revision.All(character => character == '0'))
        {
            throw new InvalidOperationException($"The GitHub {eventName} event has no valid preceding commit for the V1 wire contract.");
        }

        return revision;
    }

    private static WireContractRegister? ReadRegister(string root, string revision)
    {
        const string path = WireContractRegisterGuard.RegisterPath;
        string entry = Git(root, "ls-tree", revision, "--", path);
        if (entry.Length == 0)
        {
            if (Git(root, "rev-parse", "--is-shallow-repository") != "false")
            {
                throw new InvalidOperationException($"Cannot establish the initial V1 wire contract register from shallow predecessor {revision}.");
            }

            if (Git(root, "log", "--full-history", "--max-count=1", "--format=%H", revision, "--", path).Length != 0)
            {
                throw new InvalidOperationException($"V1 wire contract predecessor {revision} is missing the previously reserved register '{path}'.");
            }

            // A readable commit with complete history and no current or earlier path is first introduction.
            return null;
        }

        if (!entry.StartsWith("100644 blob ", StringComparison.Ordinal) || !entry.EndsWith($"\t{path}", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Expected V1 wire contract predecessor {revision} to contain '{path}' as a regular file, observed '{entry}'.");
        }

        return WireContractRegisterGuard.Parse(Git(root, "cat-file", "blob", $"{revision}:{path}"));
    }

    private static string Git(string root, params string[] arguments)
    {
        ProcessStartInfo start = new("git")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add("--no-replace-objects");
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start) ?? throw new InvalidOperationException("Could not start Git for the V1 wire contract predecessor.");
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        string stdout = output.GetAwaiter().GetResult().Trim();
        string stderr = error.GetAwaiter().GetResult().Trim();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"V1 wire contract predecessor failed: git {string.Join(' ', arguments)} exited {process.ExitCode}: {stderr}");
        }

        return stdout;
    }

    [GeneratedRegex(@"\A[a-fA-F0-9]{40}\z", RegexOptions.CultureInvariant)]
    private static partial Regex CommitId();
}
