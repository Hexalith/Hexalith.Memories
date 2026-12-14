// <copyright file="TenantProvisioningGrant.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Domain;

using System.Security.Cryptography;

/// <summary>Defines exact ordinal equality and canonical ordering for provisioning grant evidence.</summary>
public static class TenantProvisioningGrant
{
    /// <summary>Checks that an app ID is an enumerated identifier without wildcard or pattern syntax.</summary>
    public static bool IsEnumeratedAppId(string? appId)
        => !string.IsNullOrEmpty(appId)
            && appId.AsSpan().IndexOfAny(@"*?[]{}|^$+()\".AsSpan()) < 0
            && !appId.Any(static character => char.IsWhiteSpace(character) || char.IsControl(character));

    /// <summary>Checks that supplied evidence consists of unique app IDs in ordinal order.</summary>
    public static bool IsCanonical(IReadOnlyList<string>? appIds)
    {
        if (appIds is null)
        {
            return true;
        }

        string? preceding = null;
        foreach (string appId in appIds)
        {
            if (!IsEnumeratedAppId(appId) || StringComparer.Ordinal.Compare(preceding, appId) >= 0)
            {
                return false;
            }

            preceding = appId;
        }

        return true;
    }

    /// <summary>Fingerprints each length-prefixed ordinal string in a canonical set.</summary>
    public static string? Fingerprint(IReadOnlyList<string>? appIds)
    {
        if (appIds is null)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write("hexalith.memories.provisioning-grant.v1");
        foreach (string appId in appIds)
        {
            writer.Write(appId.Length);
            foreach (char codeUnit in appId)
            {
                writer.Write((ushort)codeUnit);
            }
        }

        return Convert.ToHexString(SHA256.HashData(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)));
    }

    /// <summary>Compares canonical evidence, preserving the distinction between absent and empty.</summary>
    public static bool Matches(IReadOnlyList<string>? expected, IReadOnlyList<string>? actual)
        => expected is null ? actual is null : actual is not null && expected.SequenceEqual(actual, StringComparer.Ordinal);
}
