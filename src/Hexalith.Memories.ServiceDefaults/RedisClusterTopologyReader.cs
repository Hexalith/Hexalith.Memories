// <copyright file="RedisClusterTopologyReader.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.ServiceDefaults;

using System.Net;

using Microsoft.Extensions.Configuration;

using StackExchange.Redis;

/// <summary>Reads slot ownership without exposing the diagnostic Redis connection.</summary>
public static class RedisClusterTopologyReader
{
    private const int SlotCount = 16384;
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

    /// <summary>Returns the connected primaries of a complete, agreed slot map.</summary>
    /// <param name="configuration">The trusted Redis connection configuration.</param>
    /// <param name="connectedEndpoints">The live endpoints discovered by the product Redis connection.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The current primaries, or null when slot coverage cannot be confirmed.</returns>
    public static async Task<IReadOnlyList<EndPoint>?> ReadPrimaryEndpointsAsync(
        IConfiguration configuration,
        IReadOnlyCollection<EndPoint> connectedEndpoints,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(connectedEndpoints);
        cancellationToken.ThrowIfCancellationRequested();
        string? connectionString = configuration.GetConnectionString(Extensions.RedisConnectionKey);
        if (connectionString is null || connectedEndpoints.Count == 0)
        {
            return null;
        }

        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(_timeout);
        try
        {
            ConfigurationOptions options = ConfigurationOptions.Parse(connectionString);
            AddEndpoints(options, connectedEndpoints);

            // The client's CLUSTER command gate is local to this disposable connection.
            // Redis still authorizes each operation using the existing credentials and server ACL.
            options.AllowAdmin = true;
            options.AbortOnConnectFail = false;
            options.ConnectRetry = 0;
            options.ConnectTimeout = Math.Min(2000, options.ConnectTimeout);
            options.AsyncTimeout = Math.Min(2000, options.AsyncTimeout);
            using ConnectionMultiplexer connection = await ConnectAsync(options, deadline.Token).ConfigureAwait(false);
            IServer[] servers = ReadConnectedPrimaries(connection);
            IServer? seed = servers.FirstOrDefault();
            if (seed is null || await ReadMapAsync(seed, deadline.Token).ConfigureAwait(false) is not { } expected)
            {
                return null;
            }

            // The client may omit a zero-slot primary from discovery. Its local view can still
            // report an importing slot. Add advertised peers to a private connection when needed.
            using ConnectionMultiplexer? expanded = expected.HealthyPrimaries.All(endpoint => FindPrimary(servers, endpoint) is not null)
                ? null
                : await ConnectExpandedAsync(options, expected.HealthyPrimaries, deadline.Token).ConfigureAwait(false);
            if (expanded is not null)
            {
                servers = ReadConnectedPrimaries(expanded);
            }

            foreach (EndPoint endpoint in expected.HealthyPrimaries)
            {
                IServer? primary = FindPrimary(servers, endpoint);
                if (primary is null)
                {
                    return null;
                }

                if (primary != seed
                    && (await ReadMapAsync(primary, deadline.Token).ConfigureAwait(false) is not { } observed
                        || !expected.Owners.SequenceEqual(observed.Owners)
                        || !expected.HealthyPrimaries.SetEquals(observed.HealthyPrimaries)))
                {
                    return null;
                }
            }

            deadline.Token.ThrowIfCancellationRequested();
            return expected.Owners.Select(range => range.Owner).Distinct().ToArray();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception exception) when (exception is RedisException or ArgumentException or FormatException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
    }

    private static void AddEndpoints(ConfigurationOptions options, IEnumerable<EndPoint> endpoints)
    {
        foreach (EndPoint endpoint in endpoints)
        {
            if (!options.EndPoints.Contains(endpoint))
            {
                options.EndPoints.Add(endpoint);
            }
        }
    }

    private static IServer[] ReadConnectedPrimaries(ConnectionMultiplexer connection)
        => connection.GetEndPoints().Select(endpoint => connection.GetServer(endpoint))
            .Where(server => server.IsConnected && !server.IsReplica && server.ServerType == ServerType.Cluster)
            .ToArray();

    private static IServer? FindPrimary(IServer[] servers, EndPoint endpoint)
        => Array.Find(servers, server => server.EndPoint.Equals(endpoint));

    private static Task<ConnectionMultiplexer> ConnectExpandedAsync(
        ConfigurationOptions options,
        IEnumerable<EndPoint> endpoints,
        CancellationToken cancellationToken)
    {
        ConfigurationOptions expanded = options.Clone();
        AddEndpoints(expanded, endpoints);
        return ConnectAsync(expanded, cancellationToken);
    }

    private static async Task<ConnectionMultiplexer> ConnectAsync(ConfigurationOptions options, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Task<ConnectionMultiplexer> connect = ConnectionMultiplexer.ConnectAsync(options);
        try
        {
            return await connect.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            _ = DisposePendingConnectionAsync(connect);
            throw;
        }
    }

    private static async Task<((SlotRange Slots, EndPoint Owner, string NodeId)[] Owners, HashSet<EndPoint> HealthyPrimaries)?> ReadMapAsync(
        IServer server,
        CancellationToken cancellationToken)
    {
        ClusterConfiguration? topology = await server.ClusterNodesAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
        if (topology is null || topology.Nodes.Any(node => node.Raw.Contains("->-", StringComparison.Ordinal)
            || node.Raw.Contains("-<-", StringComparison.Ordinal)))
        {
            return null;
        }

        HashSet<EndPoint> healthyPrimaries = [];
        foreach (ClusterNode primary in topology.Nodes.Where(IsHealthyPrimary))
        {
            if (primary.EndPoint is not EndPoint endpoint)
            {
                return null;
            }

            _ = healthyPrimaries.Add(endpoint);
        }

        var ranges = topology.Nodes.Where(node => !node.IsReplica)
            .SelectMany(node => node.Slots.Select(slots => (Slots: slots, Node: node)))
            .OrderBy(range => range.Slots.From);
        List<(SlotRange Slots, EndPoint Owner, string NodeId)> map = [];
        int nextSlot = 0;
        foreach ((SlotRange slots, ClusterNode node) in ranges)
        {
            if (slots.From != nextSlot || slots.To < slots.From || slots.To >= SlotCount
                || !IsHealthyPrimary(node)
                || node.EndPoint is not EndPoint owner || string.IsNullOrWhiteSpace(node.NodeId))
            {
                return null;
            }

            map.Add((slots, owner, node.NodeId));
            nextSlot = slots.To + 1;
        }

        return nextSlot == SlotCount ? ([.. map], healthyPrimaries) : null;
    }

    private static bool IsHealthyPrimary(ClusterNode node)
        => !node.IsReplica && node.IsConnected && !node.IsFail && !node.IsPossiblyFail && !node.IsNoAddr;

    private static async Task DisposePendingConnectionAsync(Task<ConnectionMultiplexer> connect)
    {
        await ((Task)connect).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (connect.IsCompletedSuccessfully)
        {
            connect.Result.Dispose();
        }
    }
}
