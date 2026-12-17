// <copyright file="CloudEventSource.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Keys;

using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

/// <summary>Checks an already canonical RFC 3986 URI-reference without resolving or rewriting it.</summary>
internal static partial class CloudEventSource
{
    // Keep percent triplets intact even in a reg-name. Only literal scheme/host letters must be lowercase.
    private const string Lower = @"[a-z0-9._~!$&'()*+,;=-]";
    private const string Name = @"(?:[a-zA-Z0-9._~!$&'()*+,;=-]|%[0-9A-Fa-f]{2})";
    private const string Path = "(?:" + Name + "|[:@/])";
    private const string Query = "(?:" + Path + "|[?])";

    /// <summary>Accepts absolute and relative references of one through 2048 ASCII bytes.</summary>
    internal static bool IsValid(string? source)
    {
        if (source is not { Length: >= 1 and <= 2048 })
        {
            return false;
        }

        ReadOnlySpan<char> rest = source;
        int first = rest.IndexOfAny(":/?#");
        if (first >= 0 && rest[first] == ':')
        {
            // A relative path's first segment cannot contain a colon.
            if (!Scheme().IsMatch(rest[..first]))
            {
                return false;
            }

            rest = rest[(first + 1)..];
        }

        if (rest.StartsWith("//", StringComparison.Ordinal))
        {
            rest = rest[2..];
            int end = rest.IndexOfAny('/', '?', '#');
            if (end < 0)
            {
                end = rest.Length;
            }

            Match authority = Authority().Match(rest[..end].ToString());
            if (!authority.Success)
            {
                return false;
            }

            if (authority.Groups["ipv6"] is { Success: true } literal
                && (!IPAddress.TryParse(literal.ValueSpan, out IPAddress? address)
                    || address.AddressFamily != AddressFamily.InterNetworkV6))
            {
                return false;
            }

            rest = rest[end..];
        }

        return PathQueryFragment().IsMatch(rest);
    }

    [GeneratedRegex(@"\A[a-z][a-z0-9+.-]*\z")]
    private static partial Regex Scheme();

    [GeneratedRegex(@"\A(?:(?:" + Name + @"|:)*@)?(?:(?:" + Lower + @"|%[0-9a-fA-F]{2})*"
        + @"|\[(?:(?<ipv6>[a-f0-9:.]+)|v[a-f0-9]+\.(?:" + Lower + @"|:)+)\])(?::[0-9]*)?\z")]
    private static partial Regex Authority();

    [GeneratedRegex(@"\A" + Path + @"*(?:\?" + Query + @"*)?(?:#" + Query + @"*)?\z")]
    private static partial Regex PathQueryFragment();
}
