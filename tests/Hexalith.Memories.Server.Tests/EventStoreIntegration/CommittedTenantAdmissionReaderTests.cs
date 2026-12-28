// <copyright file="CommittedTenantAdmissionReaderTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.EventStoreIntegration;

using System.Text.Json;

using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.EventStoreIntegration;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;
using Shouldly;

/// <summary>Exercises the admission fold without a registry or status projection.</summary>
public sealed class CommittedTenantAdmissionReaderTests
{
    internal const string Tenant = "tenant-a";
    internal const string Worker = "fixture-worker";
    internal const string Owner = "system:operator";
    internal const string Instance = "provision-tenant-a-0001";
    private static readonly string _fingerprint = new('A', 64);
    private static readonly DateTimeOffset _now = DateTimeOffset.UnixEpoch;

    [Fact]
    public async Task EmptyAmendmentSupersedesProvisioningGrant()
    {
        TenantGrantAmendedEvent amendment = Amend(Tenant, [Worker], [], [Worker]);
        AuthoritativeEventStream stream = Stream(Registration([Worker]), Status(TenantStatus.Active), amendment);
        CommittedTenantAdmissionState? result = await ReadAsync(stream);

        result.ShouldNotBeNull().Status.ShouldBe(TenantStatus.Active);
        result.GrantedAppIds.ShouldBeEmpty();
        result.ProvisioningAttemptId.ShouldBe(Instance);
        result.InitiatingPrincipal.ShouldBe(Owner);
    }

    [Fact]
    public async Task LegacyRegistrationHasZeroMembershipUntilAmended()
    {
        var registered = new TenantRegisteredEvent(Tenant, "Legacy", _now);
        TenantLifecycleStatusUpdatedEvent active = new(Tenant, TenantStatus.Active, _now);
        TenantLifecycleStatusUpdatedEvent failed = new(Tenant, TenantStatus.Failed, _now);
        TenantLifecycleStatusUpdatedEvent provisioning = new(Tenant, TenantStatus.Provisioning, _now);
        CommittedTenantAdmissionState? before = await ReadAsync(Stream(registered, active, failed, provisioning, active));
        before.ShouldNotBeNull().GrantedAppIds.ShouldBeEmpty();
        CommittedTenantAdmissionState? registeredBeforeGrants = await ReadAsync(
            Stream(Registration([]) with { GrantAppIds = null }, Status(TenantStatus.Active)));
        registeredBeforeGrants.ShouldNotBeNull().GrantedAppIds.ShouldBeEmpty();

        CommittedTenantAdmissionState? after = await ReadAsync(
            Stream(registered, active, failed, provisioning, active, Amend(Tenant, null, [Worker], [])));
        after.ShouldNotBeNull().GrantedAppIds.ShouldBe([Worker]);
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(1, null, false)]
    [InlineData(null, 1, false)]
    [InlineData(0, 1, false)]
    [InlineData(null, null, false)]
    public async Task OnlyReadsAnExplicitCompleteProjectionPair(int? schema, int? epoch, bool valid)
    {
        TenantRegisteredEvent registration = Registration([Worker]) with
        {
            SchemaGeneration = schema,
            EmbeddingConfigurationEpoch = epoch,
        };
        CommittedTenantAdmissionState? committed = await ReadAsync(Stream(registration, Status(TenantStatus.Active)));
        if (!valid && (schema.HasValue || epoch.HasValue))
        {
            committed.ShouldBeNull();
            return;
        }

        committed.ShouldNotBeNull().ProjectionPair.ShouldBe(valid ? new TenantProjectionPair(schema!.Value, epoch!.Value) : null);
    }

    [Theory]
    [InlineData("tenant")]
    [InlineData("domain")]
    [InlineData("aggregate")]
    [InlineData("proof")]
    [InlineData("gap")]
    [InlineData("unavailable")]
    public async Task RejectsMissingOrMismatchedStreamEvidence(string mismatch)
    {
        AuthoritativeEventStream stream = Stream(Registration([Worker]), Status(TenantStatus.Active));
        AuthoritativeEventStream? input = mismatch switch
        {
            "tenant" => stream with { Identity = new("tenant-b", MemoriesDomain.Tenants, Tenant) },
            "domain" => stream with { Identity = new(Tenant, MemoriesDomain.Cases, Tenant) },
            "aggregate" => stream with { Identity = new(Tenant, MemoriesDomain.Tenants, "tenant-b") },
            "proof" => stream with { NativeProof = null },
            "gap" => stream with { Events = [stream.Events[0], stream.Events[1] with { SequenceNumber = 3 }] },
            _ => null,
        };

        (await ReadAsync(input)).ShouldBeNull();
    }

    [Theory]
    [InlineData("unrecognized-registration")]
    [InlineData("duplicate-registration")]
    [InlineData("partial-registration-evidence")]
    [InlineData("missing-retry-evidence")]
    [InlineData("cross-tenant-status")]
    [InlineData("cross-tenant-amendment")]
    [InlineData("unknown-status")]
    [InlineData("invalid-transition")]
    [InlineData("invalid-grant")]
    [InlineData("bad-predecessor")]
    public async Task RejectsInvalidHistory(string corruption)
    {
        TenantRegisteredEvent registration = Registration([Worker]);
        TenantLifecycleStatusUpdatedEvent active = Status(TenantStatus.Active);
        AuthoritativeEventStream stream = corruption switch
        {
            "unrecognized-registration" => Stream(new { TenantId = Tenant }, active),
            "duplicate-registration" => Stream(registration, registration, active),
            "partial-registration-evidence" => Stream(registration with { GrantAppIds = null, OperatorArtifactRevision = null }, active),
            "missing-retry-evidence" => Stream(registration, active with { AllowProvisioningRetry = null }),
            "cross-tenant-status" => Stream(registration, active with { TenantId = "tenant-b" }),
            "cross-tenant-amendment" => Stream(registration, active, Amend("tenant-b", [Worker], [], [Worker])),
            "unknown-status" => InvalidStatus(registration, active),
            "invalid-transition" => Stream(registration, active, Status(TenantStatus.Provisioning)),
            "bad-predecessor" => Stream(registration, active, Amend(Tenant, [], ["other"], [])),
            _ => Stream(Registration(["*"]), active),
        };

        (await ReadAsync(stream)).ShouldBeNull();
    }

    [Fact]
    public async Task RefusesNoncanonicalTenantBeforeRequestingSource()
    {
        IAuthoritativeEventStreamReader source = Substitute.For<IAuthoritativeEventStreamReader>();
        var reader = new CommittedTenantAdmissionReader(() => source, new FakeTimeProvider(_now));

        (await reader.ReadAsync("Tenant-A", TestContext.Current.CancellationToken)).ShouldBeNull();
        source.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("missing-clock")]
    [InlineData("missing-observed-at")]
    [InlineData("future-observed-at")]
    [InlineData("stale-observed-at")]
    [InlineData("missing-event-timestamp")]
    [InlineData("future-event-timestamp")]
    [InlineData("missing-registered-at")]
    [InlineData("missing-updated-at")]
    [InlineData("invalid-revocation-bound")]
    [InlineData("slow-read-exceeds-60s")]
    [InlineData("clock-regression")]
    public async Task RejectsMissingChangeTimeMissingClockOrStaleObservation(string failure)
    {
        var clock = new FakeTimeProvider(_now.AddMinutes(10));
        DateTimeOffset now = clock.GetUtcNow();
        TenantRegisteredEvent registration = failure == "missing-registered-at"
            ? Registration([Worker]) with { RegisteredAt = default }
            : Registration([Worker]) with { RegisteredAt = now.AddSeconds(-10) };
        TenantLifecycleStatusUpdatedEvent active = failure == "missing-updated-at"
            ? Status(TenantStatus.Active) with { UpdatedAt = default }
            : Status(TenantStatus.Active) with { UpdatedAt = now.AddSeconds(-5) };
        AuthoritativeEventStream stream = StreamAt(now, registration, active);
        stream = failure switch
        {
            "missing-observed-at" => stream with { ObservedAt = default },
            "future-observed-at" => stream with { ObservedAt = now.AddSeconds(1) },
            "stale-observed-at" => stream with { ObservedAt = now.AddSeconds(-60) },
            "missing-event-timestamp" => stream with { Events = [stream.Events[0], stream.Events[1] with { Timestamp = default }] },
            "future-event-timestamp" => stream with { Events = [stream.Events[0], stream.Events[1] with { Timestamp = now.AddSeconds(2) }] },
            _ => stream,
        };

        DateTimeOffset mutableNow = now;
        TimeProvider? effectiveClock = failure switch
        {
            "missing-clock" => null,
            "clock-regression" => CreateMutableClock(() => mutableNow),
            _ => clock,
        };
        IAuthoritativeEventStreamReader source = Substitute.For<IAuthoritativeEventStreamReader>();
        source.ReadAsync(new AggregateIdentity(Tenant, MemoriesDomain.Tenants, Tenant), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (failure == "slow-read-exceeds-60s")
                {
                    clock.Advance(TimeSpan.FromSeconds(60));
                }
                else if (failure == "clock-regression")
                {
                    mutableNow = now.AddSeconds(-1);
                }

                return Task.FromResult(new AuthoritativeStreamReadResult(stream, null));
            });

        var reader = new CommittedTenantAdmissionReader(() => source, effectiveClock);
        int maxAge = failure == "invalid-revocation-bound" ? 61 : 60;
        (await reader.ReadAsync(Tenant, TestContext.Current.CancellationToken, maxAge)).ShouldBeNull();
    }

    [Fact]
    public async Task CancelsHangingStreamReadAtFreshnessBoundAndHandlesClockFaultsAndNearMaxSkew()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var clock = new FakeTimeProvider(_now.AddMinutes(10));

        // (a) Hanging stream read cancels at tighter maxReadWindow (10s) and returns null.
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        IAuthoritativeEventStreamReader hangingSource = Substitute.For<IAuthoritativeEventStreamReader>();
        hangingSource.ReadAsync(new AggregateIdentity(Tenant, MemoriesDomain.Tenants, Tenant), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                entered.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, call.Arg<CancellationToken>());
                return new AuthoritativeStreamReadResult(null, "unreachable");
            });

        var reader = new CommittedTenantAdmissionReader(() => hangingSource, clock);
        Task<CommittedTenantAdmissionState?> readTask = reader.ReadAsync(Tenant, ct, 60, TimeSpan.FromSeconds(10));
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        clock.Advance(TimeSpan.FromSeconds(10));
        (await readTask.WaitAsync(TimeSpan.FromSeconds(5), ct)).ShouldBeNull();

        // (b) Invalid maxReadWindow (<= 0 or > 60s) fails closed without touching source.
        hangingSource.ClearReceivedCalls();
        (await reader.ReadAsync(Tenant, ct, 60, TimeSpan.Zero)).ShouldBeNull();
        (await reader.ReadAsync(Tenant, ct, 60, TimeSpan.FromSeconds(61))).ShouldBeNull();
        hangingSource.ReceivedCalls().ShouldBeEmpty();

        // (c) Faulted TimeProvider.CreateTimer fails closed without throwing.
        TimeProvider badTimerClock = Substitute.For<TimeProvider>();
        badTimerClock.TimestampFrequency.Returns(TimeSpan.TicksPerSecond);
        badTimerClock.GetUtcNow().Returns(_now.AddMinutes(10));
        badTimerClock.GetTimestamp().Returns(1_000_000);
        badTimerClock.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(_ => throw new NotSupportedException("timer-fault"));
        var badTimerReader = new CommittedTenantAdmissionReader(() => hangingSource, badTimerClock);
        (await badTimerReader.ReadAsync(Tenant, ct)).ShouldBeNull();

        // (d) F7/F30: Near-MaxValue ObservedAt / event Timestamp actually reaches Fold:138 without throwing ArgumentOutOfRangeException on ObservedAt + MaxEventClockSkew.
        DateTimeOffset nearMaxStart = DateTimeOffset.MaxValue.AddMilliseconds(-60_500);
        var nearMaxClock = new FakeTimeProvider(nearMaxStart);
        IAuthoritativeEventStreamReader nearMaxSource = Substitute.For<IAuthoritativeEventStreamReader>();
        nearMaxSource.ReadAsync(new AggregateIdentity(Tenant, MemoriesDomain.Tenants, Tenant), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                nearMaxClock.Advance(TimeSpan.FromMilliseconds(59_900)); // now = MaxValue - 600ms (< FreshUntilUtc MaxValue - 500ms), ObservedAt + 1s would overflow!
                DateTimeOffset nearMaxObserved = nearMaxClock.GetUtcNow();
                AuthoritativeEventStream nearMaxStream = StreamAt(
                    nearMaxObserved,
                    Registration([Worker]) with { RegisteredAt = nearMaxStart.AddSeconds(-10) },
                    Status(TenantStatus.Active) with { UpdatedAt = nearMaxStart.AddSeconds(-5) });
                return Task.FromResult(new AuthoritativeStreamReadResult(nearMaxStream, null));
            });
        var nearMaxReader = new CommittedTenantAdmissionReader(() => nearMaxSource, nearMaxClock);
        CommittedTenantAdmissionState? nearMaxResult = await nearMaxReader.ReadAsync(Tenant, ct);
        nearMaxResult.ShouldNotBeNull();
        nearMaxResult.FreshUntilUtc.ShouldBe(DateTimeOffset.MaxValue.AddMilliseconds(-500));

        // (e) Backward wall-clock step during slow stream read still enforces 60 real monotonic seconds.
        DateTimeOffset stepWall = _now.AddMinutes(10);
        long stepTicks = 1_000_000;
        TimeProvider stepClock = Substitute.For<TimeProvider>();
        stepClock.TimestampFrequency.Returns(TimeSpan.TicksPerSecond);
        stepClock.GetUtcNow().Returns(_ => stepWall);
        stepClock.GetTimestamp().Returns(_ => stepTicks);
        stepClock.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(_ => Substitute.For<ITimer>());
        IAuthoritativeEventStreamReader slowStepSource = Substitute.For<IAuthoritativeEventStreamReader>();
        slowStepSource.ReadAsync(new AggregateIdentity(Tenant, MemoriesDomain.Tenants, Tenant), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                // 50 real seconds pass while NTP steps wall clock back 30s -> wall reads +20s (> readStartedUtc, < +60s)!
                stepWall = stepWall.AddSeconds(20);
                stepTicks += 50 * TimeSpan.TicksPerSecond;
                return Task.FromResult(new AuthoritativeStreamReadResult(
                    StreamAt(stepWall, Registration([Worker]) with { RegisteredAt = _now }, Status(TenantStatus.Active) with { UpdatedAt = _now.AddSeconds(1) }),
                    null));
            });
        var stepReader = new CommittedTenantAdmissionReader(() => slowStepSource, stepClock);
        CommittedTenantAdmissionState? steppedState = await stepReader.ReadAsync(Tenant, ct);
        steppedState.ShouldNotBeNull();
        // Advance 15 more real seconds (65 real seconds since read start, wall reads only +35s < +60s!): MUST be expired!
        stepWall = stepWall.AddSeconds(15);
        stepTicks += 15 * TimeSpan.TicksPerSecond;
        AdmissionAuthorityFreshness.IsFresh(steppedState, stepClock, out _, out _).ShouldBeFalse();

        // (f) F28: Pre-aged stream snapshot (stream.ObservedAt = t0 - 40s, FreshUntilUtc = t0 + 20s) enforces its tighter 20s monotonic window across a backward wall-clock step.
        DateTimeOffset preAgedBase = _now.AddMinutes(20);
        DateTimeOffset preAgedWall = preAgedBase;
        long preAgedTicks = 2_000_000;
        TimeProvider preAgedClock = Substitute.For<TimeProvider>();
        preAgedClock.TimestampFrequency.Returns(TimeSpan.TicksPerSecond);
        preAgedClock.GetUtcNow().Returns(_ => preAgedWall);
        preAgedClock.GetTimestamp().Returns(_ => preAgedTicks);
        preAgedClock.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(_ => Substitute.For<ITimer>());
        IAuthoritativeEventStreamReader preAgedSource = Substitute.For<IAuthoritativeEventStreamReader>();
        preAgedSource.ReadAsync(new AggregateIdentity(Tenant, MemoriesDomain.Tenants, Tenant), Arg.Any<CancellationToken>())
            .Returns(new AuthoritativeStreamReadResult(
                StreamAt(preAgedBase.AddSeconds(-40), Registration([Worker]) with { RegisteredAt = preAgedBase.AddMinutes(-2) }, Status(TenantStatus.Active) with { UpdatedAt = preAgedBase.AddMinutes(-1) }),
                null));
        var preAgedReader = new CommittedTenantAdmissionReader(() => preAgedSource, preAgedClock);
        CommittedTenantAdmissionState? preAgedState = await preAgedReader.ReadAsync(Tenant, ct);
        preAgedState.ShouldNotBeNull();
        // 25 real seconds elapse while NTP steps wall back 10s (wall = base + 15s < FreshUntilUtc base + 20s): MUST be expired (65s since ObservedAt)!
        preAgedWall = preAgedBase.AddSeconds(15);
        preAgedTicks += 25 * TimeSpan.TicksPerSecond;
        AdmissionAuthorityFreshness.IsFresh(preAgedState, preAgedClock, out _, out _).ShouldBeFalse();
    }

    internal static AuthoritativeEventStream StreamAt(DateTimeOffset at, params object[] payloads)
    {
        StreamReadEvent[] events = [.. payloads.Select((payload, index) => new StreamReadEvent(
            index + 1, payload.GetType().FullName!, JsonSerializer.SerializeToUtf8Bytes(payload, JsonSerializerOptions.Web),
            "json", 1, $"id-{index}", null, null, at, null))];
        return new(new(Tenant, MemoriesDomain.Tenants, Tenant), events.Length, at, events, "observation")
        {
            NativeProof = new(1, Tenant, MemoriesDomain.Tenants, Tenant, "incarnation", events.Length,
                events[^1].MessageId, "digest", 1, false),
        };
    }

    internal static TenantRegisteredEvent Registration(IReadOnlyList<string> apps)
        => new(Tenant, "Tenant A", _now)
        {
            GrantAppIds = apps,
            InitiatingIdentityFingerprint = _fingerprint,
            InitiatingPrincipal = Owner,
            OperatorArtifactRevision = 1,
            ProvisioningAttemptId = Instance,
        };

    internal static TenantLifecycleStatusUpdatedEvent Status(TenantStatus status)
        => new(Tenant, status, _now) { AllowProvisioningRetry = MemoriesTenantAggregate.IsFailedProvisioning(status) };

    internal static AuthoritativeEventStream Stream(params object[] payloads)
    {
        StreamReadEvent[] events = [.. payloads.Select((payload, index) => new StreamReadEvent(
            index + 1, payload.GetType().FullName!, JsonSerializer.SerializeToUtf8Bytes(payload, JsonSerializerOptions.Web),
            "json", 1, $"id-{index}", null, null, _now, null))];
        return new(new(Tenant, MemoriesDomain.Tenants, Tenant), events.Length, _now, events, "observation")
        {
            NativeProof = new(1, Tenant, MemoriesDomain.Tenants, Tenant, "incarnation", events.Length,
                events[^1].MessageId, "digest", 1, false),
        };
    }

    private static AuthoritativeEventStream InvalidStatus(
        TenantRegisteredEvent registered, TenantLifecycleStatusUpdatedEvent active)
    {
        AuthoritativeEventStream stream = Stream(registered, active);
        return stream with
        {
            Events = [stream.Events[0], stream.Events[1] with
            {
                Payload = JsonSerializer.SerializeToUtf8Bytes(
                    new { TenantId = Tenant, Status = "unknown", UpdatedAt = _now }, JsonSerializerOptions.Web),
            }],
        };
    }

    private static TenantGrantAmendedEvent Amend(
        string tenant, IReadOnlyList<string>? previous, IReadOnlyList<string> add, IReadOnlyList<string> remove)
    {
        var command = new AmendTenantGrantCommand(tenant, new("amend-1", 0, add, remove), previous, Owner, _fingerprint, 1);
        return new(command, 1, command.ResultingAppIds());
    }

    private static async Task<CommittedTenantAdmissionState?> ReadAsync(AuthoritativeEventStream? stream)
    {
        IAuthoritativeEventStreamReader source = Substitute.For<IAuthoritativeEventStreamReader>();
        source.ReadAsync(new AggregateIdentity(Tenant, MemoriesDomain.Tenants, Tenant), Arg.Any<CancellationToken>())
            .Returns(new AuthoritativeStreamReadResult(stream, stream is null ? "unavailable" : null));
        return await new CommittedTenantAdmissionReader(() => source, new FakeTimeProvider(_now))
            .ReadAsync(Tenant, TestContext.Current.CancellationToken);
    }

    private static TimeProvider CreateMutableClock(Func<DateTimeOffset> getNow)
    {
        long monotonicTicks = 1_000_000;
        TimeProvider provider = Substitute.For<TimeProvider>();
        provider.TimestampFrequency.Returns(TimeSpan.TicksPerSecond);
        provider.GetUtcNow().Returns(_ => getNow());
        provider.GetTimestamp().Returns(_ => Interlocked.Add(ref monotonicTicks, TimeSpan.TicksPerMillisecond));
        provider.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(_ => Substitute.For<ITimer>());
        return provider;
    }
}
