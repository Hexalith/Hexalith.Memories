// <copyright file="OpenBaoPublicationRecords.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Deployment;

using System.Text.RegularExpressions;

using Hexalith.Memories.TestHelpers.Documentation;

using Shouldly;

using static DeploymentRepositoryFiles;

/// <summary>Resolves and normalizes the Story 31.1 source records for its guards.</summary>
internal static class OpenBaoPublicationRecords
{
    /// <summary>The operator-facing platform runbook.</summary>
    internal const string DocRelativePath = "docs/operations/openbao.md";

    /// <summary>The recorded platform evidence for Story 31.1.</summary>
    internal const string EvidenceRelativePath =
        "_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md";

    /// <summary>The authoritative review evidence table.</summary>
    internal const string ReviewerEvaluationHeading =
        "4. Security reviewer evaluation (Task 6, checkpoint C7)";

    /// <summary>The parent Story 31.1 specification.</summary>
    internal const string StoryRelativePath =
        "_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md";

    /// <summary>The authoritative implementation checkpoint table.</summary>
    internal const string CheckpointsHeading = "Implementation Checkpoints";

    /// <summary>Placeholder cell contents that record an acceptance nobody owns.</summary>
    internal static readonly string[] PlaceholderCells = ["TBD", "TODO", "N/A", "-", "—", "?", "none"];

    /// <summary>Changes one selected table cell in a synthetic control, retaining exact section scope.</summary>
    internal static string ReplaceTableCell(string text, string heading, string key, int cell, string value)
    {
        string section = new MarkdownContractDocument(text).GetSection(heading);
        string line = section.Split('\n').Single(candidate => candidate.StartsWith($"| {key} |", StringComparison.Ordinal));
        string[] cells = line.Split('|');
        cells[cell + 1] = $" {value} ";
        return ReplaceSectionText(text, heading, line, string.Join('|', cells));
    }

    /// <summary>Changes text within exactly one Markdown section for in-memory controls.</summary>
    internal static string ReplaceSectionText(string text, string heading, string before, string after)
    {
        string section = new MarkdownContractDocument(text).GetSection(heading);
        section.ShouldContain(before, Case.Sensitive);
        return text.Replace(section, section.Replace(before, after, StringComparison.Ordinal), StringComparison.Ordinal);
    }

    /// <summary>Collapses every whitespace run to one space so a narrative assertion is independent of
    /// where the hard-wrapped document happens to break a line.</summary>
    internal static string NormalizeWhitespace(string text)
        => Regex.Replace(text, @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(5)).Trim();

    /// <summary>Requires a concrete statement in the selected document cell.</summary>
    internal static void ShouldBeSubstantiveCell(string cell, string rowKey, string heading)
    {
        // A blank or placeholder cell records an acceptance nobody owns.
        cell.ShouldNotBeNullOrWhiteSpace($"Row '{rowKey}' under '{heading}' has an empty cell.");
        cell.Trim().ShouldNotBeOneOf(
            PlaceholderCells,
            $"Row '{rowKey}' under '{heading}' has placeholder cell '{cell}'.");
        cell.Trim().Length.ShouldBeGreaterThan(
            12,
            $"Row '{rowKey}' under '{heading}' has cell '{cell}', too short to be a substantive record.");
    }

    /// <summary>Reads the OpenBao operations runbook.</summary>
    internal static string ReadDoc() => ReadOpenBaoRecord(DocRelativePath);

    /// <summary>Reads an OpenBao source record with normalized line endings.</summary>
    internal static string ReadOpenBaoRecord(string relativePath)
    {
        string path = ResolveRepoPath(relativePath);
        File.Exists(path).ShouldBeTrue($"Authoritative file not found at {path}");
        // Story 31.1 second-pass code review 2026-07-28: the chained form
        // `.Replace("\r\n","\n").Replace('\r','\n')` turned a `\r\r\n`-corrupted file into `\n\n`, inserting
        // a blank line that splits every Markdown table and reports as `GetTable ... found 0`. That is
        // exactly the corruption a bare append-CR normalization produces, which this repo's own CRLF
        // guidance warns about. One regex collapses any CR run plus optional LF to a single LF.
        return CarriageReturnRuns.Replace(File.ReadAllText(path), "\n");
    }

    private static readonly Regex CarriageReturnRuns =
        new(@"\r+\n?", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));
}
