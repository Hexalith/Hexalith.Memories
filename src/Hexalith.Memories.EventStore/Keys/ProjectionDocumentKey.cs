// <copyright file="ProjectionDocumentKey.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Keys;

using System.Globalization;

/// <summary>Renders checked, pair-specific projection document identities from issued identifiers.</summary>
internal static class ProjectionDocumentKey
{
    /// <summary>Builds a graph identity for a unit in the specified tenant, case and pair.</summary>
    internal static string? ForGraph(string tenantId, string caseId, string unitId, int schemaGeneration, int embeddingConfigurationEpoch)
        => Build(KeyFamily.Graph.Tag, tenantId, caseId, unitId, schemaGeneration, embeddingConfigurationEpoch);

    /// <summary>Builds an identity only if the selected registered projection family admits every component.</summary>
    internal static string? Build(string tag, string tenantId, string caseId, string unitId, int schemaGeneration, int embeddingConfigurationEpoch)
    {
        KeyFamily? family = KeyFamilyRegistry.Default.Find(tag);
        if (family?.Destination is not (KeyFamily.RedisProjectionDestination or KeyFamily.GraphProjectionDestination))
        {
            return null;
        }

        string[] values =
        [
            tenantId, caseId, unitId,
            schemaGeneration.ToString(CultureInfo.InvariantCulture),
            embeddingConfigurationEpoch.ToString(CultureInfo.InvariantCulture),
        ];
        for (int i = 0; i < values.Length; i++)
        {
            KeyComponent part = family.Components[i];
            if (!part.Accepts(values[i]))
            {
                return null;
            }

            values[i] = part.Encode(part.Canonical(values[i]));
        }

        string key = family.Tag + "u" + string.Join('u', values);
        return key.Length <= family.MaxBytes ? key : null;
    }
}
