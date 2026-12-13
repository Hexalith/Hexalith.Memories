// <copyright file="ProviderDeadlineTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Admission;

using System.Net.Http.Headers;
using System.Reflection;

using Dapr.Actors;
using Dapr.Actors.Runtime;

using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

public sealed class ProviderDeadlineTests
{
    [Fact]
    public void HttpDateRetainsItsAbsoluteDeadlineWithoutRoundingAndLongDeltaIsNotClipped()
    {
        DateTimeOffset now = new(2026, 12, 8, 0, 0, 0, TimeSpan.Zero);
        now = now.AddMilliseconds(700);
        DateTimeOffset header = new(2026, 12, 8, 0, 0, 1, TimeSpan.Zero);
        EmbeddingProviderTransport.GetRetryDeadline(new RetryConditionHeaderValue(header), now).ShouldBe(header);
        TimeSpan longDelay = TimeSpan.FromHours(2);
        EmbeddingProviderTransport.GetRetryDeadline(new RetryConditionHeaderValue(longDelay), now).ShouldBe(now + longDelay);
        EmbeddingProviderTransport.GetRetryDeadline(new RetryConditionHeaderValue(TimeSpan.Zero), now).ShouldBe(now);
        EmbeddingRateLimitRetryAfter.TryExtractDeadline(EmbeddingRateLimitRetryAfter.FormatDeadline(header), out DateTimeOffset observed).ShouldBeTrue();
        observed.ShouldBe(header);
    }

    [Fact]
    public void RestoredCooldownCannotBeShortenedAndDoesNotBlockAnotherTenant()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 0, 0, 0, TimeSpan.Zero));
        RateLimiterLogic first = new(clock);
        DateTimeOffset expected = clock.GetUtcNow().AddHours(2);
        RateLimitState persisted = first.ReportProviderRateLimited(first.CreateDefaultState(), expected);
        RateLimiterLogic restarted = new(clock);
        RateLimitState control = restarted.CreateDefaultState();
        clock.Advance(TimeSpan.FromMinutes(90));
        persisted = restarted.ReportProviderRateLimited(persisted, clock.GetUtcNow().AddSeconds(3));
        persisted.ProviderNotBeforeUtc.ShouldBe(expected);
        restarted.TryConsume(control).Allowed.ShouldBeTrue();
        clock.Advance(TimeSpan.FromMinutes(30) - TimeSpan.FromTicks(1));
        restarted.TryConsume(persisted).Allowed.ShouldBeFalse();
        clock.Advance(TimeSpan.FromTicks(1));
        (bool allowed, RateLimitState newState) = restarted.TryConsume(persisted);
        allowed.ShouldBeTrue();
        newState.ProviderNotBeforeUtc.ShouldBeNull();
    }

    [Fact]
    public async Task RateLimiterActorCachesMissingAndUpdatedStateUntilFailedWriteOrDeactivation()
    {
        IActorStateManager stateManager = Substitute.For<IActorStateManager>();
        RateLimitState? saved = null;
        RateLimitState? staged = null;
        stateManager.TryGetStateAsync<RateLimitState>("rateState", Arg.Any<CancellationToken>())
            .Returns(_ => saved is { } current ? new ConditionalValue<RateLimitState>(true, current) : new ConditionalValue<RateLimitState>(false, default!));
        stateManager.SetStateAsync("rateState", Arg.Any<RateLimitState>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                staged = call.Arg<RateLimitState>();
                return Task.CompletedTask;
            });
        bool failNextSave = false;
        stateManager.SaveStateAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (failNextSave)
                {
                    return Task.FromException(new TimeoutException("Transient actor state commit failure."));
                }

                saved = staged;
                return Task.CompletedTask;
            });

        ActorHost host = ActorHost.CreateForTest<EmbeddingRateLimiterActor>(new ActorTestOptions { ActorId = new ActorId("tenant-cache") });
        EmbeddingRateLimiterActor actor = new(host, NullLogger<EmbeddingRateLimiterActor>.Instance);
        typeof(Actor).GetProperty(nameof(Actor.StateManager), BindingFlags.Public | BindingFlags.Instance)!.SetValue(actor, stateManager);

        _ = await actor.GetStateAsync();
        _ = await actor.GetStateAsync();
        await stateManager.Received(1).TryGetStateAsync<RateLimitState>("rateState", Arg.Any<CancellationToken>());

        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        (await actor.ReportProviderRateLimitedAsync(deadline)).ShouldBe(deadline);
        (await actor.GetStateAsync()).ProviderNotBeforeUtc.ShouldBe(deadline);
        (await actor.GetRetryPressureAsync()).ProviderCooldownActive.ShouldBeTrue();
        await stateManager.Received(1).SaveStateAsync(Arg.Any<CancellationToken>());
        await stateManager.Received(1).TryGetStateAsync<RateLimitState>("rateState", Arg.Any<CancellationToken>());

        failNextSave = true;
        await Should.ThrowAsync<TimeoutException>(() => actor.ResetAsync());
        failNextSave = false;
        (await actor.GetStateAsync()).ProviderNotBeforeUtc.ShouldBe(deadline);
        await stateManager.Received(2).TryGetStateAsync<RateLimitState>("rateState", Arg.Any<CancellationToken>());

        MethodInfo deactivate = typeof(EmbeddingRateLimiterActor).GetMethod("OnDeactivateAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await ((Task)deactivate.Invoke(actor, null)!);
        (await actor.GetStateAsync()).ProviderNotBeforeUtc.ShouldBe(deadline);
        await stateManager.Received(3).TryGetStateAsync<RateLimitState>("rateState", Arg.Any<CancellationToken>());
    }
}
