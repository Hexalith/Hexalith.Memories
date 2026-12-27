// <copyright file="BenchmarkFixture.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Benchmarks.Fixtures;

using System.Net;

using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

using Hexalith.Memories.Benchmarks.Data;
using Hexalith.Memories.Benchmarks.Infrastructure;
using Hexalith.Memories.Benchmarks.Models;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Adapters.Redis;
using Hexalith.Memories.Server.Search;

using Microsoft.Extensions.Logging.Abstractions;

using StackExchange.Redis;

/// <summary>
/// Benchmark fixture providing Redis Stack + FalkorDB containers, seeded corpus data, and corpus statistics.
/// Implements IAsyncLifetime for xUnit async setup/teardown.
/// </summary>
public sealed class BenchmarkFixture : IAsyncLifetime
{
    private const string FalkorDbImage = "falkordb/falkordb:latest@sha256:4b7c79901ad409a39655f049b772adbc499b92ee2e01db80c3502572444df84d";
    private const string RedisStackImage = "redis/redis-stack:latest@sha256:880df9c228597cb0d15b585f39a4327d6ee2d8b0d0f155e3f75dba9a761d4ec3";
    private const int RedisPort = 6379;
    private const string TenantId = "benchmark-tenant";
    private static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(5);

    private bool _disposed;
    private IContainer? _falkorDbContainer;
    private IContainer? _redisStackContainer;

    /// <summary>Gets the Redis connection (for syntactic + semantic search).</summary>
    public IConnectionMultiplexer Redis { get; private set; } = null!;

    /// <summary>Gets the FalkorDB connection (for graph traversal).</summary>
    public IConnectionMultiplexer FalkorDb { get; private set; } = null!;

    /// <summary>Gets the loaded benchmark corpus.</summary>
    public BenchmarkCorpus Corpus { get; private set; } = null!;

    /// <summary>Gets the loaded ground truth queries.</summary>
    public IReadOnlyList<BenchmarkQuery> GroundTruth { get; private set; } = null!;

    /// <summary>Gets the pre-computed corpus statistics for BM25 normalization.</summary>
    public CorpusStatistics CorpusStats { get; private set; } = null!;

    /// <summary>Gets the benchmark tenant ID.</summary>
    public string BenchmarkTenantId => TenantId;

    private BenchmarkSuiteResult? _cachedBenchmarkResult;

    /// <summary>Gets or sets the cached benchmark suite result for this shared test collection.</summary>
    public BenchmarkSuiteResult? CachedBenchmarkResult
    {
        get => Volatile.Read(ref _cachedBenchmarkResult);
        set => Volatile.Write(ref _cachedBenchmarkResult, value);
    }

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        try
        {
            using var startup = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            startup.CancelAfter(StartupTimeout);
            await Task.WhenAll(StartFalkorDbAsync(startup.Token), StartRedisStackAsync(startup.Token)).ConfigureAwait(false);

            // Load and validate corpus + ground truth
            Corpus = BenchmarkCorpusLoader.LoadCorpus();
            GroundTruth = BenchmarkCorpusLoader.LoadGroundTruth();
            BenchmarkCorpusLoader.CrossValidate(Corpus, GroundTruth);

            // Seed all data into backends
            await BenchmarkSeeder.SeedAsync(Corpus, Redis, FalkorDb, TenantId).ConfigureAwait(false);

            // Compute corpus statistics from the seeded RediSearch index using the production parser.
            CorpusStats = await LoadCorpusStatisticsAsync().ConfigureAwait(false);

            // Smoke test: verify syntactic search works
            await VerifySyntacticSearchSmokeTestAsync().ConfigureAwait(false);
        }
        catch
        {
            await DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private async Task StartFalkorDbAsync(CancellationToken cancellationToken)
        => (_falkorDbContainer, FalkorDb) = await StartBackendAsync(FalkorDbImage, cancellationToken).ConfigureAwait(false);

    private async Task StartRedisStackAsync(CancellationToken cancellationToken)
        => (_redisStackContainer, Redis) = await StartBackendAsync(RedisStackImage, cancellationToken).ConfigureAwait(false);

    private static async Task<(IContainer Container, ConnectionMultiplexer Connection)> StartBackendAsync(
        string image,
        CancellationToken cancellationToken)
    {
        try
        {
            return await StartAttemptAsync().ConfigureAwait(false);
        }
        catch (TimeoutException) when (!cancellationToken.IsCancellationRequested)
        {
            // Docker can report a published host port that remains unreachable.
            // A fresh container gets a new port for the retry.
            return await StartAttemptAsync().ConfigureAwait(false);
        }

        async Task<(IContainer Container, ConnectionMultiplexer Connection)> StartAttemptAsync()
        {
            cancellationToken.ThrowIfCancellationRequested();
            IContainer container = new ContainerBuilder(image)
                .WithPortBinding(0, RedisPort)
                .Build();
            try
            {
                await container.StartAsync(cancellationToken).ConfigureAwait(false);
                ConnectionMultiplexer connection = await ConnectWhenReadyAsync(container, cancellationToken).ConfigureAwait(false);
                return (container, connection);
            }
            catch (Exception startupFailure)
            {
                try
                {
                    await container.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception cleanupFailure)
                {
                    throw new AggregateException("Failed to discard a benchmark container after startup failed.", startupFailure, cleanupFailure);
                }

                throw;
            }
        }
    }

    private static async Task<ConnectionMultiplexer> ConnectWhenReadyAsync(IContainer container, CancellationToken cancellationToken)
    {
        using var readiness = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        readiness.CancelAfter(HandshakeTimeout);
        var endpoint = new IPEndPoint(IPAddress.Loopback, container.GetMappedPublicPort(RedisPort));
        var options = new ConfigurationOptions
        {
            AbortOnConnectFail = true,
            ConnectRetry = 1,
            ConnectTimeout = 2000,
            EndPoints = { endpoint },
        };

        RedisConnectionException? lastFailure = null;
        try
        {
            while (true)
            {
                readiness.Token.ThrowIfCancellationRequested();
                try
                {
                    return await ConnectionMultiplexer.ConnectAsync(options).ConfigureAwait(false);
                }
                catch (RedisConnectionException ex)
                {
                    lastFailure = ex;
                    await Task.Delay(TimeSpan.FromMilliseconds(250), readiness.Token).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"Benchmark Redis container {container.Id} did not accept a handshake at {endpoint} within {HandshakeTimeout}.",
                lastFailure ?? (Exception)ex);
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (Redis is not null)
        {
            await Redis.CloseAsync().ConfigureAwait(false);
            Redis.Dispose();
        }

        if (FalkorDb is not null)
        {
            await FalkorDb.CloseAsync().ConfigureAwait(false);
            FalkorDb.Dispose();
        }

        if (_falkorDbContainer is not null)
        {
            await _falkorDbContainer.StopAsync().ConfigureAwait(false);
            await _falkorDbContainer.DisposeAsync().ConfigureAwait(false);
        }

        if (_redisStackContainer is not null)
        {
            await _redisStackContainer.StopAsync().ConfigureAwait(false);
            await _redisStackContainer.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Loads corpus statistics from the seeded RediSearch index using the same FT.INFO parser as production.
    /// </summary>
    private async Task<CorpusStatistics> LoadCorpusStatisticsAsync()
    {
        IDatabase db = Redis.GetDatabase();
        RedisResult raw = await db.ExecuteAsync("FT.INFO", $"{TenantId}:memories:idx").ConfigureAwait(false);
        return CorpusStatisticsActor.ParseFtInfoResult(raw, DateTimeOffset.UtcNow);
    }

    /// <summary>
    /// Smoke test: search for a term that appears in exactly one document to verify index is functional.
    /// Catches schema mismatches that would silently produce all-zero NDCG scores.
    /// </summary>
    private async Task VerifySyntacticSearchSmokeTestAsync()
    {
        SyntacticSearchService service = new(
            new RedisSyntacticSearchAdapter(Redis, NullLogger<RedisSyntacticSearchAdapter>.Instance),
            NullLogger<SyntacticSearchService>.Instance);
        SearchResult result = await service.SearchAsync(new SearchQuery
        {
            TenantId = TenantId,
            Query = "invoice",
            MaxResults = 5,
        }).ConfigureAwait(false);

        if (result.TotalCount != 1 || result.Results.Count != 1)
        {
            throw new InvalidOperationException(
                $"Smoke test failed: expected exactly one result for 'invoice' but found {result.TotalCount}. " +
                "The benchmark search path may have schema mismatches, broken query construction, or failed seeding.");
        }

        if (!string.Equals(result.Results[0].MemoryUnitId, "mu-005", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Smoke test failed: expected 'mu-005' for the unique term 'invoice' but got '{result.Results[0].MemoryUnitId}'.");
        }

        if (!result.Results[0].ContentSnippet.Contains("invoice", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Smoke test failed: the expected invoice document snippet was not returned for 'invoice'.");
        }
    }
}

/// <summary>xUnit collection definition for benchmark tests sharing the BenchmarkFixture.</summary>
[CollectionDefinition("Benchmark")]
public class BenchmarkCollection : ICollectionFixture<BenchmarkFixture>;
