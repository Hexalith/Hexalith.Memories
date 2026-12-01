// <copyright file="ReadOnlyDataProtectionProbe.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Verification;

using System.Reflection;

using Hexalith.EventStore.Client.Queries;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

/// <summary>Exercises the Server cursor registration in an isolated runtime container.</summary>
internal static class ReadOnlyDataProtectionProbe
{
    private const string QueryType = "memories-source-inventory-v1";
    private const string Tenant = "test-tenant-a";
    private const string Source = "https://example.invalid/inventory";
    private const string Version = "fixture-v1";

    /// <summary>Issues a synthetic continuation or verifies a prior process's continuation is refused.</summary>
    /// <param name="args">Issue mode or replica mode.</param>
    /// <returns>A task that completes after the host and its services are disposed.</returns>
    internal static async Task Main(string[] args)
    {
        if (args is not ["issue"] and not ["replica"])
        {
            throw new ArgumentException("Expected issue or replica mode.", nameof(args));
        }

        Assembly server = typeof(global::Program).Assembly;
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = server.GetName().Name,
            EnvironmentName = Environments.Production,
            Args = [],
        });

        // Use the real internal Server bootstrap without adding a product endpoint or a test hook.
        Type registration = server.GetType(
            "Hexalith.Memories.Server.Hosting.MemoriesServerServiceCollectionExtensions", throwOnError: true)!;
        MethodInfo addServerServices = registration.GetMethod(
            "AddMemoriesServerServices", BindingFlags.Public | BindingFlags.Static, [typeof(WebApplicationBuilder)])
            ?? throw new InvalidOperationException("The Server service registration was not found.");
        _ = addServerServices.Invoke(null, [builder]);

        await using WebApplication app = builder.Build();
        _ = app.Services.GetRequiredService<IDataProtectionProvider>();
        IQueryCursorCodec codec = app.Services.GetRequiredService<IQueryCursorCodec>();
        if (codec is not QueryCursorCodec)
        {
            throw new InvalidOperationException("The Server did not resolve the EventStore cursor codec.");
        }

        string scope = BuildScope(Tenant, Source, Version);
        if (args[0] == "replica")
        {
            string priorCursor = Console.ReadLine() ?? throw new InvalidOperationException("Expected a prior cursor.");
            RequireRejection(codec, priorCursor, scope, "tamper-or-key-rotation");
            Console.WriteLine("Fresh process: previous cursor rejected (tamper-or-key-rotation).");
        }

        string cursor = codec.Encode(QueryType, scope, "1");
        if (!codec.TryDecode(cursor, QueryType, scope, out string? position, out _) || position != "1")
        {
            throw new InvalidOperationException("Same-host continuation did not round-trip.");
        }

        RequireRejection(codec, cursor, BuildScope("test-tenant-b", Source, Version), "wrong-scope");
        RequireRejection(codec, cursor, BuildScope(Tenant, Source + "/other", Version), "wrong-scope");
        RequireRejection(codec, cursor, BuildScope(Tenant, Source, "fixture-v2"), "wrong-scope");
        Console.WriteLine("Same host: continuation round-tripped and foreign tenant, source, and version were rejected.");

        if (app.Services.GetRequiredService<IKeyManager>().GetAllKeys().Count != 1)
        {
            throw new InvalidOperationException("Expected a single key in the private probe key ring.");
        }

        if (args[0] == "issue")
        {
            Console.WriteLine($"probe-continuation={cursor}");
        }
    }

    private static string BuildScope(string tenant, string source, string version)
        => QueryCursorScope.Create().Add("tenant", tenant).Add("source", source).Add("version", version).Build();

    private static void RequireRejection(IQueryCursorCodec codec, string cursor, string scope, string expectedReason)
    {
        if (codec.TryDecode(cursor, QueryType, scope, out string? position, out string? reason)
            || position is not null || reason != expectedReason)
        {
            throw new InvalidOperationException($"Expected cursor rejection with {expectedReason}.");
        }
    }
}
