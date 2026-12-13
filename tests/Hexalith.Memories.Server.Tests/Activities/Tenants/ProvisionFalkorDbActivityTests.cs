// <copyright file="ProvisionFalkorDbActivityTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Activities.Tenants;

using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.Tenants;

using Microsoft.Extensions.Logging;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

public class ProvisionFalkorDbActivityTests
{
    [Fact]
    public async Task RunAsync_ShouldReturnTrue()
    {
        (IConnectionMultiplexer falkorDb, _) = CreateMockFalkorDb();
        ILogger<ProvisionFalkorDbActivity> logger = Substitute.For<ILogger<ProvisionFalkorDbActivity>>();
        var input = new TenantProvisioningInput("test-tenant", "Test");
        (TenantRegistryService registry, WorkflowActivityContext context) = ProvisioningActivityTestSetup.CreateOwnedAttempt();

        ProvisionFalkorDbActivity activity = new(falkorDb, registry, logger);

        bool result = await activity.RunAsync(context, input);

        result.ShouldBeTrue();
    }

    [Fact]
    public async Task RunAsync_NonemptyGraph_ShouldRejectWithoutClaimingGraph()
    {
        (IConnectionMultiplexer falkorDb, _) = CreateMockFalkorDb(graphInitialized: false);
        ILogger<ProvisionFalkorDbActivity> logger = Substitute.For<ILogger<ProvisionFalkorDbActivity>>();
        var input = new TenantProvisioningInput("test-tenant", "Test");
        (TenantRegistryService registry, WorkflowActivityContext context) = ProvisioningActivityTestSetup.CreateOwnedAttempt();
        ProvisionFalkorDbActivity activity = new(falkorDb, registry, logger);

        InvalidOperationException error = await Should.ThrowAsync<InvalidOperationException>(
            () => activity.RunAsync(context, input));

        error.Message.ShouldBe("The existing FalkorDB graph contains data.");
    }

    [Fact]
    public async Task RunAsync_NullInput_ShouldThrowArgumentNullException()
    {
        (IConnectionMultiplexer falkorDb, _) = CreateMockFalkorDb();
        ILogger<ProvisionFalkorDbActivity> logger = Substitute.For<ILogger<ProvisionFalkorDbActivity>>();
        (TenantRegistryService registry, WorkflowActivityContext context) = ProvisioningActivityTestSetup.CreateOwnedAttempt();

        ProvisionFalkorDbActivity activity = new(falkorDb, registry, logger);

        await Should.ThrowAsync<ArgumentNullException>(() => activity.RunAsync(context, null!));
    }

    private static (IConnectionMultiplexer, IDatabase) CreateMockFalkorDb(bool graphInitialized = true)
    {
        IDatabase db = Substitute.For<IDatabase>();
        IConnectionMultiplexer falkorDb = Substitute.For<IConnectionMultiplexer>();
        falkorDb.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);

        // FalkorDB.QueryAsync calls db.ExecuteAsync("GRAPH.QUERY", ...) internally.
        // The result must be a 3-element array: [headers, data, statistics].
        RedisResult headers = RedisResult.Create(
        [
            RedisResult.Create(
            [
                RedisResult.Create((RedisValue)1),
                RedisResult.Create(new RedisValue("1")),
            ]),
        ]);
        RedisResult returnedValue = RedisResult.Create([RedisResult.Create((RedisValue)3), RedisResult.Create((RedisValue)1)]);
        RedisResult row = RedisResult.Create([returnedValue]);
        RedisResult data = RedisResult.Create(graphInitialized ? [row] : Array.Empty<RedisResult>());
        RedisResult statistics = RedisResult.Create([RedisResult.Create(new RedisValue("Query internal execution time: 0.1 milliseconds"))]);
        RedisResult fakeGraphResult = RedisResult.Create([headers, data, statistics]);

        db.ExecuteAsync(Arg.Any<string>(), Arg.Any<object[]>())
            .Returns(fakeGraphResult);
        db.ExecuteAsync(Arg.Any<string>(), Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>())
            .Returns(fakeGraphResult);

        return (falkorDb, db);
    }
}
