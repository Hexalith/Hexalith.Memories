// <copyright file="IsStubBackfillMigration.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Migrations;

using Microsoft.Extensions.Logging;

using NFalkorDB;

using StackExchange.Redis;

/// <summary>Story 9.2 Task 7.6 — one-shot migration that sets <c>m.isStub = false</c> on pre-9.2
/// <c>MemoryUnit</c> nodes that have <c>content</c> populated. After the migration runs, the
/// content-absent fallback in <see cref="Graph.GraphTraversalService"/> becomes redundant for that
/// database (tracked in <c>deferred-work.md</c> as a post-migration cleanup).</summary>
public sealed partial class IsStubBackfillMigration
{
    internal const string MigrationId = "9.2-isStub-backfill";

    private readonly IConnectionMultiplexer _falkorDb;
    private readonly ILogger<IsStubBackfillMigration> _logger;

    public IsStubBackfillMigration(
        [FromKeyedServices("falkordb")] IConnectionMultiplexer falkorDb,
        ILogger<IsStubBackfillMigration> logger)
    {
        ArgumentNullException.ThrowIfNull(falkorDb);
        ArgumentNullException.ThrowIfNull(logger);
        _falkorDb = falkorDb;
        _logger = logger;
    }

    /// <summary>Runs the migration for a single tenant graph. Idempotent: a second run is a no-op
    /// because the migration gate node <c>(:SchemaMigration {id: "9.2-isStub-backfill"})</c>
    /// already exists.</summary>
    /// <param name="tenantId">The tenant graph identifier.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The number of nodes that were backfilled (0 if the migration had already run).</returns>
    public async Task<long> RunAsync(string tenantId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        cancellationToken.ThrowIfCancellationRequested();

        FalkorDB falkor = new(_falkorDb.GetDatabase());

        // Take the graph's writer lock before reading the marker. The unlabeled node is removed
        // in the same query and a failed backfill rolls back both the temporary node and the marker.
        ResultSet result = await falkor.SelectGraph(tenantId).QueryAsync(
            """
            CREATE (writer)
            WITH writer
            OPTIONAL MATCH (prior:SchemaMigration {id: $id})
            WITH writer, count(prior) > 0 AS alreadyRan
            FOREACH (_ IN CASE WHEN alreadyRan THEN [] ELSE [1] END |
                CREATE (:SchemaMigration {id: $id, ranAt: $ranAt}))
            WITH writer, alreadyRan
            OPTIONAL MATCH (m:MemoryUnit)
            WHERE NOT alreadyRan AND m.isStub IS NULL AND m.content IS NOT NULL
            FOREACH (_ IN CASE WHEN m IS NULL THEN [] ELSE [1] END | SET m.isStub = false)
            WITH writer, alreadyRan, count(m) AS backfilled
            DELETE writer
            RETURN backfilled, alreadyRan
            """,
            new Dictionary<string, object>
            {
                ["id"] = MigrationId,
                ["ranAt"] = DateTimeOffset.UtcNow.ToString("o"),
            }).ConfigureAwait(false);

        Record outcome = result.Single();
        if (outcome.GetValue<bool>("alreadyRan"))
        {
            LogAlreadyRan(_logger, tenantId);
            return 0;
        }

        long backfilled = outcome.GetValue<long>("backfilled");
        LogBackfillCompleted(_logger, tenantId, backfilled);
        return backfilled;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "IsStub backfill already ran for tenant {TenantId} — no-op.")]
    private static partial void LogAlreadyRan(ILogger logger, string tenantId);

    [LoggerMessage(Level = LogLevel.Information, Message = "IsStub backfill for tenant {TenantId} set {Backfilled} nodes to isStub=false.")]
    private static partial void LogBackfillCompleted(ILogger logger, string tenantId, long backfilled);
}
