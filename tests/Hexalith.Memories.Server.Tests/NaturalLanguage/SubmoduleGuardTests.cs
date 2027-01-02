// <copyright file="SubmoduleGuardTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.NaturalLanguage;

using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Xml.Linq;

using Hexalith.Memories.TestHelpers.Documentation;

using Shouldly;

/// <summary>Exercises the source checkout guard in disposable MSBuild projects.</summary>
public sealed partial class SubmoduleGuardTests
{
    private const string _commonsName = "Hexalith.Commons";
    private const string _commonsFile = "src/libraries/Hexalith.Commons/Hexalith.Commons.csproj";
    private const string _eventStoreName = "Hexalith.EventStore";
    private const string _eventStoreFile = "src/Hexalith.EventStore.Aspire/Hexalith.EventStore.Aspire.csproj";
    private const string _frontComposerName = "Hexalith.FrontComposer";
    private const string _frontComposerFile = "src/Hexalith.FrontComposer.Contracts/Hexalith.FrontComposer.Contracts.csproj";
    private const string _platformName = "Hexalith.Platform";
    private const string _platformFile = "Hexalith.Platform.slnx";
    private const string _gitMarker = ".git";

    private static readonly (string Name, string RequiredFile)[] _dependencies =
    [
        (_commonsName, _commonsFile),
        (_eventStoreName, _eventStoreFile),
        ("Hexalith.Tenants", "src/Hexalith.Tenants.Contracts/Hexalith.Tenants.Contracts.csproj"),
        (_frontComposerName, _frontComposerFile),
        ("Hexalith.Builds", "Props/Directory.Packages.props"),
        ("Hexalith.McpCli", "src/Hexalith.McpCli.Abstractions/Hexalith.McpCli.Abstractions.csproj"),
        (_platformName, _platformFile),
    ];

    [Fact]
    public void DirectoryBuildProps_CheckSubmodulesIncludesEveryRequiredGitmodulePath()
    {
        string gitmodules = File.ReadAllText(Path.Combine(TestRepository.Root, ".gitmodules"));
        XDocument props = XDocument.Load(Path.Combine(TestRepository.Root, "Directory.Build.props"));

        string[] modulePaths = [.. GitmodulePathRegex()
            .Matches(gitmodules)
            .Select(match => match.Groups["path"].Value.Trim())
            .Where(path => path is not ("references/Hexalith.AI.Tools" or "references/Hexalith.PolymorphicSerializations" or "references/Hexalith.CiCd"))];
        string[] guardedModules = [.. props
            .Descendants("RequiredRootSubmodule")
            .Select(element => element.Attribute("Include")?.Value)
            .OfType<string>()];

        guardedModules.ShouldBe(
            modulePaths,
            ignoreOrder: true,
            customMessage: "CheckSubmodules must guard every required path; AI.Tools, PolymorphicSerializations, and CiCd have no source build dependency.");
    }

    [Theory]
    [InlineData("Memories/references", false)]
    [InlineData("references", false)]
    [InlineData(".", true)]
    public async Task CheckSubmodulesTarget_AcceptsCompleteCheckoutsInSupportedLayoutsAsync(string relativeCheckoutDirectory, bool directoryMarkers)
    {
        DirectoryInfo workspace = Directory.CreateTempSubdirectory("memories-submodule-guard-");
        try
        {
            string project = CreateProject(workspace.FullName);
            PopulateCheckouts(Path.Combine(workspace.FullName, relativeCheckoutDirectory), directoryMarkers);

            (int exitCode, string output) = await RunGuardAsync(project);
            exitCode.ShouldBe(0, output);
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("missing marker")]
    [InlineData("missing file")]
    [InlineData("directory in place of file")]
    [InlineData("file in different checkout")]
    public async Task CheckSubmodulesTarget_RejectsIncompleteCheckoutAsync(string missingContent)
    {
        DirectoryInfo workspace = Directory.CreateTempSubdirectory("memories-submodule-guard-");
        try
        {
            string project = CreateProject(workspace.FullName);
            string directCheckouts = Path.Combine(workspace.FullName, "Memories", "references");
            PopulateCheckouts(directCheckouts);
            string commons = Path.Combine(directCheckouts, _commonsName);
            string requiredFile = Path.Combine(commons, _commonsFile);

            switch (missingContent)
            {
                case "missing marker":
                    File.Delete(Path.Combine(commons, _gitMarker));
                    break;
                case "missing file":
                    File.Delete(requiredFile);
                    break;
                case "directory in place of file":
                    File.Delete(requiredFile);
                    _ = Directory.CreateDirectory(requiredFile);
                    break;
                case "file in different checkout":
                    string sibling = Path.Combine(workspace.FullName, _commonsName);
                    string siblingFile = Path.Combine(sibling, _commonsFile);
                    _ = Directory.CreateDirectory(Path.GetDirectoryName(siblingFile)!);
                    File.Move(requiredFile, siblingFile);
                    break;
            }

            (int exitCode, string output) = await RunGuardAsync(project);
            exitCode.ShouldNotBe(0, output);
            if (missingContent == "missing marker")
            {
                output.ShouldContain($"Git submodule 'references/{_commonsName}' is missing.");
                output.ShouldContain($"git submodule update --init references/{_commonsName}");
            }
            else
            {
                output.ShouldContain($"Git submodule 'references/{_commonsName}' is incomplete (expected file '{_commonsFile}')");
                output.ShouldContain("Check git status in the checkout");
                output.ShouldNotContain("git submodule update --init");
            }
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task CheckSubmodulesTarget_UsesCompleteSiblingWhenPreferredCheckoutIsIncompleteAsync()
    {
        DirectoryInfo workspace = Directory.CreateTempSubdirectory("memories-submodule-guard-");
        try
        {
            string project = CreateProject(workspace.FullName);
            PopulateCheckouts(workspace.FullName);
            string directCheckouts = Path.Combine(workspace.FullName, "Memories", "references");
            foreach ((string name, string requiredFile) in new[] { (_eventStoreName, _eventStoreFile), (_frontComposerName, _frontComposerFile) })
            {
                string checkout = Path.Combine(directCheckouts, name);
                _ = Directory.CreateDirectory(Path.Combine(checkout, Path.GetDirectoryName(requiredFile)!));
                File.WriteAllText(Path.Combine(checkout, _gitMarker), "");
            }

            (int exitCode, string output) = await RunGuardAsync(project);
            exitCode.ShouldBe(0, output);
            output.ShouldContain($"EventStore source: {Path.Combine(workspace.FullName, _eventStoreName)}");
            output.ShouldContain($"FrontComposer source: {Path.Combine(workspace.FullName, _frontComposerName)}");
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task CheckSubmodulesTarget_AcceptsExplicitlyResolvedRootsAsync()
    {
        DirectoryInfo workspace = Directory.CreateTempSubdirectory("memories-submodule-guard-");
        try
        {
            string project = CreateProject(workspace.FullName);
            string directCheckouts = Path.Combine(workspace.FullName, "Memories", "references");
            PopulateCheckouts(directCheckouts);
            string eventStoreRoot = Path.Combine(workspace.FullName, "resolved-eventstore");
            string frontComposerRoot = Path.Combine(workspace.FullName, "resolved-frontcomposer");
            string platformRoot = Path.Combine(workspace.FullName, "resolved-platform");
            Directory.Move(Path.Combine(directCheckouts, _eventStoreName), eventStoreRoot);
            Directory.Move(Path.Combine(directCheckouts, _frontComposerName), frontComposerRoot);
            Directory.Move(Path.Combine(directCheckouts, _platformName), platformRoot);

            (int exitCode, string output) = await RunGuardAsync(
                project,
                fromSource: true,
                "-p:HexalithEventStoreRoot=../resolved-eventstore",
                $"-p:HexalithFrontComposerRoot={frontComposerRoot}",
                $"-p:HexalithPlatformRoot={platformRoot}");
            exitCode.ShouldBe(0, output);
            output.ShouldContain($"EventStore source: {eventStoreRoot}");
            output.ShouldContain($"FrontComposer source: {frontComposerRoot}");
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(_eventStoreName, "HexalithEventStoreRoot", false)]
    [InlineData(_eventStoreName, "HexalithEventStoreRoot", true)]
    [InlineData(_frontComposerName, "HexalithFrontComposerRoot", true)]
    [InlineData(_platformName, "HexalithPlatformRoot", false)]
    public async Task CheckSubmodulesTarget_RejectsIncompleteResolvedRootDespiteCompleteDefaultAsync(
        string dependencyName,
        string rootProperty,
        bool fileIsDirectory)
    {
        DirectoryInfo workspace = Directory.CreateTempSubdirectory("memories-submodule-guard-");
        try
        {
            string project = CreateProject(workspace.FullName);
            PopulateCheckouts(Path.Combine(workspace.FullName, "Memories", "references"));
            string resolvedRoot = Path.Combine(workspace.FullName, "selected-root");
            _ = Directory.CreateDirectory(resolvedRoot);
            File.WriteAllText(Path.Combine(resolvedRoot, _gitMarker), "");
            if (fileIsDirectory)
            {
                string dependencyFile = _dependencies.Single(dependency => dependency.Name == dependencyName).RequiredFile;
                _ = Directory.CreateDirectory(Path.Combine(resolvedRoot, dependencyFile));
            }

            (int exitCode, string output) = await RunGuardAsync(project, fromSource: true, $"-p:{rootProperty}={resolvedRoot}");
            exitCode.ShouldNotBe(0, output);
            output.ShouldContain($"Git submodule 'references/{dependencyName}' is incomplete at selected root '{resolvedRoot}'");
            output.ShouldContain("Check git status in that checkout");
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(_eventStoreName, _eventStoreFile)]
    [InlineData(_platformName, _platformFile)]
    [InlineData(_frontComposerName, _frontComposerFile)]
    [InlineData("Hexalith.Tenants", null)]
    public async Task CheckSubmodulesTarget_AcceptsEnclosingSourceAndHostedExemptionsAsync(string owner, string? requiredFile)
    {
        DirectoryInfo workspace = Directory.CreateTempSubdirectory("memories-submodule-guard-");
        try
        {
            string project = CreateProject(workspace.FullName, "references/Memories");
            string directCheckouts = Path.Combine(Path.GetDirectoryName(project)!, "references");
            PopulateCheckouts(directCheckouts);
            Directory.Delete(Path.Combine(directCheckouts, owner), recursive: true);
            WriteFixtureFile(Path.Combine(workspace.FullName, $"{owner}.slnx"));
            if (requiredFile is not null)
            {
                WriteFixtureFile(Path.Combine(workspace.FullName, requiredFile));
                WriteFixtureFile(Path.Combine(workspace.FullName, _gitMarker));
            }

            if (owner == _frontComposerName)
            {
                Directory.Delete(Path.Combine(directCheckouts, "Hexalith.McpCli"), recursive: true);
                Directory.Delete(Path.Combine(directCheckouts, _platformName), recursive: true);
            }

            (int exitCode, string output) = await RunGuardAsync(project);
            exitCode.ShouldBe(0, output);
            if (owner == _eventStoreName)
            {
                output.ShouldContain($"EventStore source: {workspace.FullName}");
            }
            else if (owner == _frontComposerName)
            {
                output.ShouldContain($"FrontComposer source: {workspace.FullName}");
            }
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task CheckSubmodulesTarget_DoesNotRequireSourceCheckoutsForPackageBuildsAsync()
    {
        DirectoryInfo workspace = Directory.CreateTempSubdirectory("memories-submodule-guard-");
        try
        {
            string project = CreateProject(workspace.FullName);

            (int exitCode, string output) = await RunGuardAsync(project, fromSource: false);
            exitCode.ShouldBe(0, output);
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }

    private static string CreateProject(string workspace, string relativeProjectDirectory = "Memories")
    {
        string projectDirectory = Path.Combine(workspace, relativeProjectDirectory);
        _ = Directory.CreateDirectory(projectDirectory);
        foreach (string file in new[] { "Directory.Build.props", "global.json" })
        {
            File.Copy(Path.Combine(TestRepository.Root, file), Path.Combine(projectDirectory, file));
        }

        string project = Path.Combine(projectDirectory, "Check.proj");
        File.WriteAllText(project, """
            <Project>
              <Import Project="Directory.Build.props" />
              <Target Name="ReportSourceRoots" AfterTargets="CheckSubmodules">
                <Message Condition="'$(HexalithEventStoreFromSource)' == 'true'" Text="EventStore source: $([MSBuild]::NormalizePath('$(HexalithEventStoreRoot)'))" Importance="high" />
                <Message Condition="'$(HexalithFrontComposerFromSource)' == 'true'" Text="FrontComposer source: $([MSBuild]::NormalizePath('$(HexalithFrontComposerRoot)'))" Importance="high" />
              </Target>
            </Project>
            """);
        return project;
    }

    private static void PopulateCheckouts(string checkoutDirectory, bool directoryMarkers = false)
    {
        foreach ((string name, string requiredFile) in _dependencies)
        {
            string checkout = Path.Combine(checkoutDirectory, name);
            WriteFixtureFile(Path.Combine(checkout, requiredFile));
            string marker = Path.Combine(checkout, _gitMarker);
            if (directoryMarkers)
            {
                _ = Directory.CreateDirectory(marker);
            }
            else
            {
                File.WriteAllText(marker, "");
            }
        }
    }

    private static void WriteFixtureFile(string path)
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "");
    }

    private static async Task<(int ExitCode, string Output)> RunGuardAsync(
        string project,
        bool fromSource = true,
        params string[] additionalArguments)
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = Path.GetDirectoryName(project)!,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        string[] sourceSelectionProperties =
        [
            "HexalithEventStoreRoot",
            "HexalithFrontComposerRoot",
            "HexalithPlatformRoot",
            "HexalithMemoriesHostedInTenantsRepo",
            "HexalithMemoriesHostedInFrontComposerRepo",
            "HexalithEventStoreFromSource",
            "HexalithFrontComposerFromSource",
        ];
        foreach (string key in start.Environment.Keys.Where(key => sourceSelectionProperties.Contains(key, StringComparer.OrdinalIgnoreCase)).ToArray())
        {
            start.Environment.Remove(key);
        }

        start.Environment["DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER"] = "1";
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        start.ArgumentList.Add("msbuild");
        start.ArgumentList.Add(project);
        start.ArgumentList.Add("-t:CheckSubmodules");
        start.ArgumentList.Add("-nologo");
        start.ArgumentList.Add("-m:1");
        start.ArgumentList.Add("-nr:false");
        start.ArgumentList.Add(fromSource ? "-p:Configuration=Debug" : "-p:Configuration=Release");
        start.ArgumentList.Add(fromSource ? "-p:UseHexalithProjectReferences=true" : "-p:UseHexalithProjectReferences=false");
        foreach (string argument in additionalArguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start) ?? throw new InvalidOperationException("Failed to start dotnet msbuild.");
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            throw;
        }

        return (process.ExitCode, await output + await error);
    }

    [GeneratedRegex(@"^\s*path\s*=\s*(?<path>[^\r\n]+)", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex GitmodulePathRegex();
}
