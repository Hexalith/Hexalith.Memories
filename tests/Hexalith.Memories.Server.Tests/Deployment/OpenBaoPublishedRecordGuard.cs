// <copyright file="OpenBaoPublishedRecordGuard.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Deployment;

using System.Text.RegularExpressions;

using Shouldly;

/// <summary>Detects secret-shaped material while keeping scanned content private.</summary>
internal static class OpenBaoPublishedRecordGuard
{
    /// <summary>Context labels that identify a long run as a digest, hash, or commit these records publish
    /// on purpose.
    /// <para>
    /// Story 31.1 code review replaced an exact-value allow-list with this context test. The literal set
    /// failed closed on every legitimately added hash — a new method-set SHA-256, a full commit SHA — and
    /// reported it as "long key-shaped run(s) that are not allow-listed published digests", which reads as
    /// a security incident for a routine documentation edit and could only be cleared by editing test
    /// source. The trade is explicit: a pasted secret evades this check only if it is placed on a line, or
    /// in a paragraph, that also labels it as a digest or hash.
    /// </para>
    /// <para>
    /// Story 31.1 second-pass code review 2026-07-28 anchored these to whole words. They were matched as
    /// case-insensitive substrings, so <c>hash</c> fired inside <c>hashicorp</c> and <c>head</c> inside
    /// <c>headless</c>/<c>headers</c> — which exempted the entire paragraph introducing
    /// <c>secretstores.hashicorp.vault</c>, the one place an OpenBao token would plausibly be pasted.
    /// Proven by inserting a 44-character base64 payload there and observing it excused.
    /// </para></summary>
    internal static readonly string[] PublishedDigestMarkers =
    [
        "sha256",
        "sha-256",
        "digest",
        "digests",
        "hash",
        "hashes",
        "hashed",
        "method-set",
        "manifest",
        "manifests",
        "profile-id",
        "chart",

        // Git object ids are labelled by the vocabulary around them rather than by the word "sha".
        "commit",
        "commits",
        "baseline",
        "revision",
        "revisions",
        "git",
        "head",
    ];

    /// <summary>Whole-word matcher for <see cref="PublishedDigestMarkers"/>. Substring matching excused a
    /// paste merely because an unrelated word happened to contain a marker.</summary>
    private static readonly Regex PublishedDigestMarkerPattern = new(
        @"(?<![A-Za-z0-9])(" + string.Join("|", PublishedDigestMarkers.Select(Regex.Escape)) + @")(?![A-Za-z0-9])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(5));

    /// <summary>Finds runs long enough and dense enough to be key material, minus the digests these
    /// records publish on purpose.
    /// <para>
    /// Two shapes are scanned. A hexadecimal run of 32 or more characters covers digests, hashes, and
    /// hex-encoded keys. A base64 run of 40 or more characters — now including <c>/</c> and trailing
    /// <c>=</c> padding, which real encoded key material contains and the previous character class
    /// excluded — covers encoded payloads, but only when it also mixes digits with upper and lower case.
    /// Encoded key material always does; a long PascalCase identifier such as a descriptive test-method
    /// name never does. Without that density requirement this guard reports its own test names, which
    /// would train a reader to ignore it.
    /// </para></summary>
    private static IReadOnlyList<string> FindUnexpectedLongRuns(string text)
    {
        var unexpected = new List<string>();
        foreach ((string pattern, bool requireMixedDensity) in new[] { ("[0-9a-fA-F]{32,}", false), ("[A-Za-z0-9+/_-]{40,}={0,2}", true) })
        {
            foreach (Match match in Regex.Matches(text, pattern, RegexOptions.None, TimeSpan.FromSeconds(5)))
            {
                string value = match.Value;
                if (requireMixedDensity && !(value.Any(char.IsDigit) && value.Any(char.IsUpper) && value.Any(char.IsLower)))
                {
                    continue;
                }

                if (!HasPublishedDigestContext(text, match.Index) && !unexpected.Contains(value))
                {
                    unexpected.Add(value);
                }
            }
        }

        return unexpected;
    }

    /// <summary>Non-secret UUID-bearing fields these records publish. A UUID on a line naming one of these
    /// is a cluster or object identifier; anywhere else it is treated as possible credential material.
    /// </summary>
    internal static readonly string[] PublishedIdentifierMarkers =
        ["cluster_id", "cluster id", "uid", "resourceversion", "deployment-id", "deployment id"];

    /// <summary>Whole-word matcher for <see cref="PublishedIdentifierMarkers"/>. Substring matching allowed
    /// <c>uid</c> to fire inside <c>uuid</c>, <c>guide</c>, <c>guidance</c>, and <c>guid</c>.</summary>
    private static readonly Regex PublishedIdentifierMarkerPattern = new(
        @"(?<![A-Za-z0-9])(" + string.Join("|", PublishedIdentifierMarkers.Select(Regex.Escape)) + @")(?![A-Za-z0-9])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(5));

    /// <summary>Finds UUID-shaped values that no identifier label on their own line accounts for.</summary>
    private static IReadOnlyList<string> FindUnexpectedUuids(string text)
    {
        var unexpected = new List<string>();
        foreach (Match match in Regex.Matches(
            text,
            @"\b[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\b",
            RegexOptions.None,
            TimeSpan.FromSeconds(5)))
        {
            int lineStart = text.LastIndexOf('\n', Math.Min(Math.Max(match.Index - 1, 0), text.Length - 1)) + 1;
            int lineEnd = text.IndexOf('\n', match.Index);
            string line = text[lineStart..(lineEnd < 0 ? text.Length : lineEnd)];

            if (!PublishedIdentifierMarkerPattern.IsMatch(line)
                && !unexpected.Contains(match.Value))
            {
                unexpected.Add(match.Value);
            }
        }

        return unexpected;
    }

    /// <summary>Decides whether a long run is labelled as a published digest, hash, or commit.
    /// <para>
    /// Inside a Markdown table the label must sit on the same row, which keeps one cell's digest from
    /// excusing an unlabelled paste in another. In flowing prose the enclosing blank-line-delimited
    /// paragraph is used instead, because these records are hard-wrapped and a label routinely lands one
    /// or two lines above the value it introduces.
    /// </para></summary>
    private static bool HasPublishedDigestContext(string text, int matchIndex)
    {
        int lineStart = text.LastIndexOf('\n', Math.Min(Math.Max(matchIndex - 1, 0), text.Length - 1)) + 1;
        int lineEnd = text.IndexOf('\n', matchIndex);
        lineEnd = lineEnd < 0 ? text.Length : lineEnd;
        string line = text[lineStart..lineEnd];

        if (line.TrimStart().StartsWith('|'))
        {
            return PublishedDigestMarkerPattern.IsMatch(line)
                || PublishedDigestMarkerPattern.IsMatch(ReadTableHeaderLine(text, lineStart));
        }

        string context = ReadParagraph(text, lineStart, lineEnd);
        return PublishedDigestMarkerPattern.IsMatch(context);
    }

    private static string ReadTableHeaderLine(string text, int lineStart)
    {
        int currentStart = lineStart;
        int headerStart = lineStart;
        while (currentStart > 0)
        {
            int prevEnd = currentStart - 1;
            int prevStart = prevEnd == 0 ? 0 : text.LastIndexOf('\n', prevEnd - 1) + 1;
            string prevLine = text[prevStart..prevEnd];
            if (!prevLine.TrimStart().StartsWith('|'))
            {
                break;
            }

            headerStart = prevStart;
            currentStart = prevStart;
        }

        int headerEnd = text.IndexOf('\n', headerStart);
        return text[headerStart..(headerEnd < 0 ? text.Length : headerEnd)];
    }

    private static string ReadParagraph(string text, int lineStart, int lineEnd)
    {
        int start = lineStart;
        while (start > 1)
        {
            // `start > 1` rather than `start > 0`: at start == 1 the index below is -1, which throws
            // ArgumentOutOfRangeException on a non-empty string, so the AC3 guard would error rather than
            // report. Reachable for any scanned record whose first character is a newline.
            int previousStart = text.LastIndexOf('\n', start - 2) + 1;
            if (previousStart >= start - 1 || string.IsNullOrWhiteSpace(text[previousStart..(start - 1)]))
            {
                break;
            }

            start = previousStart;
        }

        int end = lineEnd;
        while (end < text.Length)
        {
            int nextEnd = text.IndexOf('\n', end + 1);
            nextEnd = nextEnd < 0 ? text.Length : nextEnd;
            if (string.IsNullOrWhiteSpace(text[(end + 1)..nextEnd]))
            {
                break;
            }

            end = nextEnd;
        }

        return text[start..end];
    }

    /// <summary>Reports only a safe category and match count, never scanned input or matches.</summary>
    private static void ShouldHaveNoMatch(string text, string pattern, string relativePath, string description)
        => RejectSecretMatches(Regex.Matches(text, pattern, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(5)).Count,
            relativePath, description);

    /// <summary>Runs the actual published-record detector without handing scanned text or collections
    /// to an assertion formatter. A timeout also omits the regex exception's input and inner exception.</summary>
    internal static void ValidateSecretSafeRecord(string text, string relativePath)
    {
        try
        {
            ShouldHaveNoMatch(text, "-----BEGIN|-----END", relativePath, "PEM marker");
            ShouldHaveNoMatch(text, @"\bhv[sbr]\.[A-Za-z0-9_-]{8,}", relativePath, "OpenBao token");
            ShouldHaveNoMatch(text, @"\b[sbr]\.[A-Za-z0-9_-]{20,}", relativePath, "legacy token");
            RejectSecretMatches(FindUnexpectedUuids(text).Count, relativePath, "unlabelled UUID");
            ShouldHaveNoMatch(text, @"(?:Unseal|Recovery)\s+Key\s*\d*\s*:", relativePath, "init key label");
            ShouldHaveNoMatch(text, @"Initial\s+Root\s+Token\s*:", relativePath, "init root-token label");
            RejectSecretMatches(FindUnexpectedLongRuns(text).Count, relativePath, "unlabelled long run");
        }
        catch (RegexMatchTimeoutException)
        {
            throw new ShouldAssertException($"{relativePath}: credential detection timeout.");
        }
    }

    /// <summary>Constructs a failure from trusted metadata alone, bypassing expression capture.</summary>
    private static void RejectSecretMatches(int count, string relativePath, string category)
    {
        if (count != 0)
        {
            throw new ShouldAssertException($"{relativePath}: {category}; count {count}.");
        }
    }
}
