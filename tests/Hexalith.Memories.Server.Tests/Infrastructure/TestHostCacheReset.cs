// <copyright file="TestHostCacheReset.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Infrastructure;

using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;

using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Tenants;

using Microsoft.Extensions.DependencyInjection;

/// <summary>Clears singleton read caches between tests sharing an in-memory <see cref="Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory{TEntryPoint}"/>.</summary>
internal static class TestHostCacheReset
{
    private static readonly FieldInfo TenantStatusCacheField =
        typeof(TenantRegistryService).GetField("_statusCache", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("TenantRegistryService._statusCache field was not found.");

    private static readonly FieldInfo TenantStatusGenerationsField =
        typeof(TenantRegistryService).GetField("_statusGenerations", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("TenantRegistryService._statusGenerations field was not found.");

    private static readonly FieldInfo TenantSummaryCacheField =
        typeof(TenantSummaryCache).GetField("_cache", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("TenantSummaryCache._cache field was not found.");

    private static readonly FieldInfo TenantSummaryGenerationsField =
        typeof(TenantSummaryCache).GetField("_generations", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("TenantSummaryCache._generations field was not found.");

    /// <summary>Invalidates operator-artifact and tenant read caches on the supplied host service provider.</summary>
    /// <param name="services">Root service provider of the shared test host.</param>
    public static void Reset(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.GetService<IOperatorIdentityArtifactReader>()?.InvalidateCache();

        if (services.GetService<TenantRegistryService>() is { } registry)
        {
            var statusCache = (IDictionary)TenantStatusCacheField.GetValue(registry)!;
            var statusGenerations = (ConcurrentDictionary<string, long>)TenantStatusGenerationsField.GetValue(registry)!;
            foreach (string key in statusCache.Keys.Cast<string>().Concat(statusGenerations.Keys).Distinct(StringComparer.Ordinal).ToArray())
            {
                statusGenerations.AddOrUpdate(key, 1L, static (_, current) => current + 1L);
            }

            statusCache.Clear();
        }

        if (services.GetService<TenantSummaryCache>() is { } summaryCache)
        {
            var summaryEntries = (IDictionary)TenantSummaryCacheField.GetValue(summaryCache)!;
            var summaryGenerations = (ConcurrentDictionary<string, long>)TenantSummaryGenerationsField.GetValue(summaryCache)!;
            foreach (string key in summaryEntries.Keys.Cast<string>().Concat(summaryGenerations.Keys).Distinct(StringComparer.Ordinal).ToArray())
            {
                summaryGenerations.AddOrUpdate(key, 1L, static (_, current) => current + 1L);
            }

            summaryEntries.Clear();
        }
    }
}
