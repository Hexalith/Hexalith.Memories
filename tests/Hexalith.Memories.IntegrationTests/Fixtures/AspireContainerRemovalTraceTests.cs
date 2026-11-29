// <copyright file="AspireContainerRemovalTraceTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Fixtures;

using System.Globalization;

using DotNet.Testcontainers.Builders;

using Shouldly;

/// <summary>Exercises the Docker lifecycle evidence against disposable, independently identified containers.</summary>
[Trait("Category", "Integration")]
public sealed class AspireContainerRemovalTraceTests
{
    [Fact]
    public async Task Describe_WhenAnOwnedContainerIsDestroyed_ReportsTheEventAndAppHostStopBoundary()
    {
        string suffix = Guid.NewGuid().ToString("N");
        string ownedName = $"dw813-owned-{suffix}";
        string otherName = $"dw813-other-{suffix}";
        string creatorPid = Environment.ProcessId.ToString(CultureInfo.InvariantCulture);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        using var applicationStopping = new CancellationTokenSource();

        await using var volume = new VolumeBuilder().WithName($"dw813-{suffix}").Build();
        await volume.CreateAsync(cancellationToken);
        await using var owned = new ContainerBuilder(RedisStackFixture.RedisStackImage)
            .WithName(ownedName)
            .WithVolumeMount(volume, "/data")
            .WithLabel(AspireContainerRemovalTrace.CreatorPidLabel, creatorPid)
            .WithLabel(AspireContainerRemovalTrace.CreatorStartLabel, "0001-01-02T12:04:24.410Z")
            .Build();
        await using var other = new ContainerBuilder(RedisStackFixture.RedisStackImage)
            .WithName(otherName)
            .WithLabel(AspireContainerRemovalTrace.CreatorPidLabel, creatorPid)
            .WithLabel(AspireContainerRemovalTrace.CreatorStartLabel, "0001-01-02T12:04:24.411Z")
            .Build();
        await owned.StartAsync(cancellationToken);
        await other.StartAsync(cancellationToken);
        string ownedId = owned.Id;

        await using AspireContainerRemovalTrace trace = await AspireContainerRemovalTrace.StartAsync(
            volume.Name, applicationStopping.Token);
        await other.DisposeAsync();
        await owned.DisposeAsync();

        string expectedRemoval = $"destroy {ownedName} {ownedId}";
        string active = await trace.DescribeAsync();
        active.ShouldContain(expectedRemoval);
        active.ShouldContain("fixture active");
        active.ShouldContain("recent history read");
        active.Split(expectedRemoval, StringSplitOptions.None).Length.ShouldBe(2);
        active.ShouldNotContain(otherName);
        await applicationStopping.CancelAsync();
        (await trace.DescribeAsync()).ShouldContain("fixture stopping since ");
    }
}
