// <copyright file="TelemetryRetentionTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Telemetry.Retention;

using System.Globalization;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Client.Projections;
using Hexalith.Memories.AccessTelemetry.Contracts;
using Hexalith.Memories.Contracts.V1.Identifiers;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Hosting;
using Hexalith.Memories.Server.Telemetry.Retention;
using Hexalith.Memories.Server.Tests.Authentication.OperatorArtifact;
using Hexalith.Memories.ServiceDefaults;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Shouldly;

using static Hexalith.Memories.Server.Tests.Telemetry.Retention.RetentionScenario;

/// <summary>One generation's locator use, expiry, authorization and durable cleanup protocol.</summary>
public sealed class TelemetryRetentionTests
{
    [Fact]
    public async Task OriginalExpiriesGovernEveryUseAndOnlyTheLastPurgeRetiresAccess()
    {
        var scenario = new RetentionScenario { Version = "raw-provider-etag-9f8e7d" };
        scenario.Records.Add(Start.AddMinutes(1));
        var later = Subject with { LastExpiryUtc = Start.AddMinutes(1) };
        scenario.Receipts[0] = new(later, TelemetryPurgeStage.Accepted, null);
        scenario.Locator = scenario.Locator! with { Owner = later };
        scenario.Locator.ToString().ShouldNotContain(Alias);

        (await scenario.RunAsync(later)).ShouldBe(TelemetryRetentionResult.Pending);
        scenario.Records.ShouldBe([Start.AddMinutes(1)]);
        scenario.Locator.ShouldNotBeNull().Readers.ShouldBe([Reader]);
        scenario.Retired.ShouldBeFalse();
        scenario.Uses.Single().ShouldBe(new(later, Reader, 7, TelemetryPurgeStage.Accepted, Start));
        scenario.Clock.Advance(TimeSpan.FromMinutes(1));

        (await scenario.RunAsync(later)).ShouldBe(TelemetryRetentionResult.Purged);
        scenario.Records.ShouldBeEmpty();
        scenario.Retired.ShouldBeTrue();
        scenario.Locator.ShouldBeNull();
        scenario.Calls.ShouldBe(["use", "read", "sweep", "use", "read", "sweep", "VerifiedEmpty",
            "use", "read", "retire", "erase", "readback", "Purged"]);
        scenario.Uses.ShouldBe([
            new(later, Reader, 7, TelemetryPurgeStage.Accepted, Start),
            new(later, Reader, 7, TelemetryPurgeStage.Accepted, Start.AddMinutes(1)),
            new(later, Reader, 7, TelemetryPurgeStage.VerifiedEmpty, Start.AddMinutes(1)),
        ]);
        scenario.UseKeys.Count.ShouldBe(3);
        scenario.UseKeys.ShouldAllBe(key => CaseAndMemoryUnitIdentifierValidator.IsValid(key));
        scenario.UseTtls.ShouldBe([later.Retention, later.Retention, later.Retention]);
        scenario.CapturedReaders.ShouldNotBeEmpty();
        scenario.CapturedReaders.ShouldAllBe(reader =>
            reader.AppId == Worker && reader.CanonicalPrincipal == Reader && reader.OperatorScoped && reader.ArtifactRevision == 7);
        scenario.Receipts.Last().ShouldBe(scenario.Receipts[1] with { Stage = TelemetryPurgeStage.Purged });
        scenario.Receipts.Last().EmptyVerifiedAtUtc.ShouldBe(Start.AddMinutes(1));
        string retained = JsonSerializer.Serialize(new { scenario.Receipts, scenario.Uses });
        retained.ShouldNotContain(new string('a', 64));
        retained.ShouldNotContain(Alias);
        retained.ShouldNotContain("raw-provider-etag-9f8e7d");

        (await scenario.RunAsync(later)).ShouldBe(TelemetryRetentionResult.Purged);
        scenario.Receipts.Count.ShouldBe(3);
        scenario.Uses.Count.ShouldBe(3);
    }

    [Fact]
    public async Task OnlyAnEnumeratedRetentionWorkerCanResume()
    {
        var scenario = new RetentionScenario { Permission = OperatorLifecycleOperation.AccessTelemetryPartitionLifecycle };
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        scenario.Stream.ReceivedCalls().ShouldBeEmpty();
        scenario.Permission = OperatorLifecycleOperation.RetentionAccounting;
        scenario.DenyRetirement = true;
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        scenario.Receipts.Last().Stage.ShouldBe(TelemetryPurgeStage.VerifiedEmpty);
        scenario.Locator.ShouldNotBeNull();
        scenario.Permission = OperatorLifecycleOperation.TenantErasure;
        scenario.DenyRetirement = false;
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        scenario.Uses.Count.ShouldBe(2);
        scenario.Retired.ShouldBeFalse();
    }

    [Fact]
    public async Task DifferentTenantGenerationPopulationOrHandoffCannotReachOperatorStorage()
    {
        var scenario = new RetentionScenario();
        foreach (TelemetryHandoff other in new[]
        {
            Subject with { TenantId = OtherTenant },
            Subject with { Generation = 4 },
            Subject with { DeletingRevision = 21 },
            Subject with { PopulationId = Alias },
            Subject with { HandoffId = Alias },
            Subject with { LastExpiryUtc = null },
            Subject with { Retention = TimeSpan.FromHours(1) },
        })
        {
            (await scenario.RunAsync(other)).ShouldBe(TelemetryRetentionResult.Blocked);
        }

        scenario.Store.ReceivedCalls().ShouldBeEmpty();
        scenario.Partition.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task InvalidScopeOrRetentionFailsBeforeAuthentication()
    {
        var scenario = new RetentionScenario();
        (await new TelemetryRetention(
            new TrustedInternalTransport(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build(), scenario.Dapr),
            Substitute.For<IOperatorIdentityArtifactLookup>(),
            scenario.Store,
            scenario.Clock,
            scenario.Stream,
            scenario.Partition).AdvanceAsync(null!, TestContext.Current.CancellationToken))
            .ShouldBe(TelemetryRetentionResult.Blocked);

        foreach (TelemetryHandoff malformed in new[]
        {
            Subject with { TenantId = Subject.TenantId.ToUpperInvariant() },
            Subject with { HandoffId = Subject.HandoffId.ToLowerInvariant() },
            Subject with { PopulationId = Subject.PopulationId + "\n" },
            Subject with { HandoffId = Subject.PopulationId },
            Subject with { Generation = 0 },
            Subject with { DeletingRevision = 0 },
            Subject with { Retention = TimeSpan.FromHours(1) - TimeSpan.FromTicks(1) },
            Subject with { Retention = TimeSpan.FromDays(7) + TimeSpan.FromTicks(1) },
            Subject with { LastExpiryUtc = DateTimeOffset.MinValue },
            Subject with { LastExpiryUtc = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.FromHours(1)) },
        })
        {
            (await scenario.RunAsync(malformed)).ShouldBe(TelemetryRetentionResult.Blocked);
        }

        scenario.Dapr.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task MissingForeignOrMalformedLocatorCannotBeUsedAsProof()
    {
        var scenario = new RetentionScenario();
        TelemetryLocator original = scenario.Locator!;
        foreach (TelemetryLocator? invalid in new TelemetryLocator?[]
        {
            null,
            original with { Owner = Subject with { TenantId = OtherTenant } },
            original with { Readers = ["system:Retention"] },
            original with { PartitionAlias = Subject.HandoffId },
            original with { Representation = "__rejected__" },
            original with { Representation = new string('A', 64) },
        })
        {
            scenario.Locator = invalid;
            (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        }

        scenario.Uses.Count.ShouldBe(6);
        scenario.Partition.ReceivedCalls().ShouldBeEmpty();
        scenario.Receipts.Count.ShouldBe(1);
    }

    [Fact]
    public async Task MissingUseReceiptOrUnboundStreamPreventsAnyLocatorRead()
    {
        var scenario = new RetentionScenario { RejectUse = true };
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        scenario.RejectUse = false;
        scenario.Receipts.Clear();
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        scenario.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task UnavailablePartitionPreservesMappingAndRecordsAttempt()
    {
        var scenario = new RetentionScenario();
        scenario.Partition.PurgeAndVerifyEmptyAsync(Arg.Any<TelemetryLocator>(), Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>()).ThrowsAsync(new IOException(Alias));
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        scenario.Locator.ShouldNotBeNull();
        scenario.Uses.Count.ShouldBe(1);
        scenario.Receipts.Count.ShouldBe(1);
    }

    [Fact]
    public async Task EmptyProofMustCoverTheExactScopeAndFinalExpiry()
    {
        var scenario = new RetentionScenario();
        foreach ((TelemetryHandoff Owner, long Remaining, DateTimeOffset VerifiedAtUtc)? proof in new (TelemetryHandoff, long, DateTimeOffset)?[]
        {
            null,
            (Subject, 0L, Start.AddMilliseconds(-1)),
            (Subject with { TenantId = OtherTenant }, 0L, Start),
            (Subject, -1L, Start),
            (Subject, 0L, Start.AddSeconds(2)),
            (Subject, 0L, new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.FromHours(1))),
        })
        {
            scenario.Partition.PurgeAndVerifyEmptyAsync(Arg.Any<TelemetryLocator>(), Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>()).Returns(proof);
            (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        }

        scenario.Receipts.Count.ShouldBe(1);
        scenario.Locator.ShouldNotBeNull();
    }

    [Fact]
    public async Task ExpiringAuthorityDuringTheSweepStopsBeforeAnyReceipt()
    {
        var scenario = new RetentionScenario();
        DateTimeOffset observedSweepDeadline = default;
        bool tokenCancelledOnExpiry = false;
        scenario.Partition.PurgeAndVerifyEmptyAsync(Arg.Any<TelemetryLocator>(), Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>()).Returns(call =>
            {
                observedSweepDeadline = call.ArgAt<DateTimeOffset>(1);
                CancellationToken sweepToken = call.ArgAt<CancellationToken>(2);
                sweepToken.IsCancellationRequested.ShouldBeFalse();
                scenario.Clock.Advance(TimeSpan.FromSeconds(60));
                tokenCancelledOnExpiry = sweepToken.IsCancellationRequested;
                return (Subject, 0L, Start);
            });

        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        observedSweepDeadline.ShouldBe(Start.AddSeconds(60));
        tokenCancelledOnExpiry.ShouldBeTrue();
        scenario.Receipts.Count.ShouldBe(1);
        scenario.Locator.ShouldNotBeNull();

        var retiring = new RetentionScenario();
        DateTimeOffset observedRetireDeadline = default;
        bool retireTokenCancelledOnExpiry = false;
        retiring.Partition.RetireAndVerifyAsync(Arg.Any<TelemetryPurgeReceipt>(), Arg.Any<TelemetryLocator?>(),
            Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(call =>
            {
                observedRetireDeadline = call.ArgAt<DateTimeOffset>(2);
                CancellationToken retireToken = call.ArgAt<CancellationToken>(3);
                retireToken.IsCancellationRequested.ShouldBeFalse();
                retiring.Clock.Advance(TimeSpan.FromSeconds(60));
                retireTokenCancelledOnExpiry = retireToken.IsCancellationRequested;
                return true;
            });

        (await retiring.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        observedRetireDeadline.ShouldBe(Start.AddSeconds(60));
        retireTokenCancelledOnExpiry.ShouldBeTrue();
        retiring.Receipts.Last().Stage.ShouldBe(TelemetryPurgeStage.VerifiedEmpty);
        retiring.Locator.ShouldNotBeNull();
    }

    [Fact]
    public async Task UnconfirmedEmptyReceiptBlocksDestruction()
    {
        var scenario = new RetentionScenario { RefuseAppend = TelemetryPurgeStage.VerifiedEmpty };
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        scenario.Retired.ShouldBeFalse();
        scenario.Locator.ShouldNotBeNull();
        scenario.Receipts.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ConditionalEraseConflictOrFailedReadbackPreventsCompletion()
    {
        var scenario = new RetentionScenario { Conflict = true };
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        scenario.Version.ShouldBe("v2");
        scenario.Locator.ShouldNotBeNull();
        scenario.Receipts.Last().Stage.ShouldBe(TelemetryPurgeStage.VerifiedEmpty);
        scenario = new RetentionScenario();
        ((IReadModelConditionalEraser)scenario.Store).TryReadEtagAsync(
            "telemetry-retention-locators", Subject.HandoffId, Arg.Any<CancellationToken>()).Returns((true, "v3"));
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        scenario.Receipts.Count.ShouldBe(2);
    }

    [Fact]
    public async Task LostAcknowledgementsAndMissingLocatorResumeOnlyFromVerifiedEvidence()
    {
        var scenario = new RetentionScenario { LostAck = TelemetryPurgeStage.VerifiedEmpty };
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        scenario.Locator.ShouldNotBeNull();
        scenario.Retired.ShouldBeFalse();
        scenario.RefuseAppend = TelemetryPurgeStage.Purged;
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        scenario.Locator.ShouldBeNull();
        scenario.Retired.ShouldBeTrue();
        scenario.RefuseAppend = null;
        scenario.DenyRetirement = true;
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        scenario.Receipts.Count.ShouldBe(2);
        scenario.DenyRetirement = false;
        scenario.LostAck = TelemetryPurgeStage.Purged;
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Purged);
        scenario.Receipts.Select(r => r.Stage).ShouldBe(
            [TelemetryPurgeStage.Accepted, TelemetryPurgeStage.VerifiedEmpty, TelemetryPurgeStage.Purged]);
        scenario.Calls.Count(c => c == "sweep").ShouldBe(1);
        scenario.Calls.Count(c => c == "erase").ShouldBe(1);
    }

    [Fact]
    public async Task VerifiedEmptyEvidenceCannotComeFromTheFuture()
    {
        var scenario = new RetentionScenario();
        scenario.LostAck = TelemetryPurgeStage.VerifiedEmpty;
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        scenario.Calls.Clear();
        TelemetryPurgeReceipt verified = scenario.Receipts.Last();
        foreach (TelemetryPurgeReceipt invalid in new[]
        {
            verified with { EmptyVerifiedAtUtc = Start.AddHours(1) },
            verified with { VersionProof = null },
            verified with { Stage = TelemetryPurgeStage.Purged, VersionProof = null },
            verified with { Stage = TelemetryPurgeStage.Purged, EmptyVerifiedAtUtc = Start.AddHours(1) },
            verified with { Stage = TelemetryPurgeStage.Purged, EmptyVerifiedAtUtc = Start.AddMilliseconds(-1) },
            new TelemetryPurgeReceipt(Subject, TelemetryPurgeStage.Accepted, Start, null),
            new TelemetryPurgeReceipt(Subject, TelemetryPurgeStage.Accepted, null, verified.VersionProof),
            verified with { Stage = (TelemetryPurgeStage)99 },
        })
        {
            scenario.Receipts[1] = invalid;
            (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        }

        scenario.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task AReplacementBetweenSweepAndRetirementMustSurvive()
    {
        var scenario = new RetentionScenario();
        scenario.Stream.When(s => s.AppendAsync(Arg.Any<WorkloadIdentityResolution>(), Arg.Any<TelemetryPurgeReceipt>(),
            Arg.Any<TelemetryPurgeReceipt>(), Arg.Any<CancellationToken>())).Do(_ => scenario.Version = "v2");
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        scenario.Locator.ShouldNotBeNull();
        scenario.Retired.ShouldBeFalse();
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        scenario.Version.ShouldBe("v2");
        scenario.Locator.ShouldNotBeNull();
        scenario.Retired.ShouldBeFalse();
    }

    [Fact]
    public async Task CancellationDuringTargetFailureDoesNotExposeTheLocator()
    {
        var scenario = new RetentionScenario();
        using var cancellation = new CancellationTokenSource();
        scenario.Partition.PurgeAndVerifyEmptyAsync(Arg.Any<TelemetryLocator>(), Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>()).Returns(_ =>
            {
                cancellation.Cancel();
                return Task.FromException<(TelemetryHandoff, long, DateTimeOffset)?>(new IOException(Alias));
            });

        var error = await Should.ThrowAsync<OperationCanceledException>(
            () => scenario.RunAsync(cancellation: cancellation.Token));
        error.CancellationToken.ShouldBe(cancellation.Token);
        error.ToString().ShouldNotContain(Alias);
        scenario.Receipts.Count.ShouldBe(1);
        scenario.Locator.ShouldNotBeNull();
    }

    [Fact]
    public async Task InitiallyEmptyPartitionStillNeedsPositiveVerification()
    {
        var scenario = new RetentionScenario();
        TelemetryHandoff empty = Subject with { LastExpiryUtc = null };
        scenario.Receipts[0] = new(empty, TelemetryPurgeStage.Accepted, null);
        scenario.Locator = scenario.Locator! with { Owner = empty };
        scenario.Records.Clear();
        (await scenario.RunAsync(empty)).ShouldBe(TelemetryRetentionResult.Purged);
        scenario.Receipts[1].Handoff.ShouldBe(empty);
        scenario.Receipts[1].Stage.ShouldBe(TelemetryPurgeStage.VerifiedEmpty);
        scenario.Receipts[1].EmptyVerifiedAtUtc.ShouldBe(Start);
        scenario.Receipts[1].VersionProof.ShouldNotBeNullOrEmpty();
        scenario.Locator.ShouldBeNull();
    }

    [Fact]
    public async Task TrustedVerificationTimeWithinOneSecondFutureSkewSucceedsAndLargerSkewBlocks()
    {
        var scenario = new RetentionScenario();
        DateTimeOffset skewedTrustedTime = Start.AddMilliseconds(500);
        scenario.Partition.PurgeAndVerifyEmptyAsync(Arg.Any<TelemetryLocator>(), Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>()).Returns(call =>
            {
                scenario.Records.Clear();
                return (call.Arg<TelemetryLocator>().Owner, 0L, skewedTrustedTime);
            });

        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Purged);
        scenario.Receipts.Last().Stage.ShouldBe(TelemetryPurgeStage.Purged);
        scenario.Receipts.Last().EmptyVerifiedAtUtc.ShouldBe(skewedTrustedTime);
        (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Purged);

        var peerResume = new RetentionScenario();
        peerResume.Records.Clear();
        peerResume.Receipts.Add(new(
            Subject,
            TelemetryPurgeStage.VerifiedEmpty,
            Start.AddSeconds(1),
            TelemetryPurgeReceipt.BindVersion(Subject, peerResume.Version)));
        (await peerResume.RunAsync()).ShouldBe(TelemetryRetentionResult.Purged);
        peerResume.Receipts.Last().EmptyVerifiedAtUtc.ShouldBe(Start.AddSeconds(1));

        var excess = new RetentionScenario();
        excess.Partition.PurgeAndVerifyEmptyAsync(Arg.Any<TelemetryLocator>(), Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>()).Returns(call =>
            {
                excess.Records.Clear();
                return (call.Arg<TelemetryLocator>().Owner, 0L, Start.AddSeconds(1).AddMilliseconds(1));
            });
        (await excess.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        excess.Receipts.Count.ShouldBe(1);
        excess.Locator.ShouldNotBeNull();
    }

    [Fact]
    public async Task GovernedRetentionLimitsForwardExactTtlAndRejectUnsupportedOrMalformedStoreStates()
    {
        foreach (TimeSpan retention in new[] { AccessTelemetryOptions.MinimumRetention, AccessTelemetryOptions.MaximumRetention })
        {
            var scenario = new RetentionScenario();
            TelemetryHandoff bounded = Subject with { Retention = retention };
            scenario.Receipts[0] = new(bounded, TelemetryPurgeStage.Accepted, null);
            scenario.Locator = scenario.Locator! with { Owner = bounded };
            (await scenario.RunAsync(bounded)).ShouldBe(TelemetryRetentionResult.Purged);
            scenario.UseTtls.ShouldBe([retention, retention]);
        }

        var missingEraser = new RetentionScenario();
        (await missingEraser.RunAsync(store: Substitute.For<IReadModelStore, IReadModelExpiringStore>()))
            .ShouldBe(TelemetryRetentionResult.Blocked);
        missingEraser.Dapr.ReceivedCalls().ShouldBeEmpty();

        var missingExpiring = new RetentionScenario();
        (await missingExpiring.RunAsync(store: Substitute.For<IReadModelStore, IReadModelConditionalEraser>()))
            .ShouldBe(TelemetryRetentionResult.Blocked);
        missingExpiring.Dapr.ReceivedCalls().ShouldBeEmpty();

        var nullWithEtag = new RetentionScenario
        {
            LocatorReadOverride = () => new ReadModelEntry<TelemetryLocator>(null, "v1"),
        };
        (await nullWithEtag.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        nullWithEtag.Partition.ReceivedCalls().ShouldBeEmpty();

        var emptyEtag = new RetentionScenario();
        emptyEtag.LocatorReadOverride = () => new ReadModelEntry<TelemetryLocator>(emptyEtag.Locator, string.Empty);
        (await emptyEtag.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        emptyEtag.Partition.ReceivedCalls().ShouldBeEmpty();

        var malformedReadback = new RetentionScenario
        {
            ReadbackOverride = () => (false, "v1"),
        };
        (await malformedReadback.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        malformedReadback.Receipts.Last().Stage.ShouldBe(TelemetryPurgeStage.VerifiedEmpty);
    }

    [Fact]
    public async Task DaprReadModelStoreSerializationTtlConditionalEraseAndMultiTenantSurvival()
    {
        var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var bytesStore = new Dictionary<(string Store, string Key), (byte[] Bytes, string ETag)>();
        var recordedTtls = new Dictionary<string, string>(StringComparer.Ordinal);
        long etagSequence = 0;

        var daprClient = Substitute.For<DaprClient>();
        daprClient.JsonSerializerOptions.Returns(jsonOptions);
        daprClient.GetByteStateAndETagAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ConsistencyMode?>(),
            Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string storeName = call.ArgAt<string>(0);
                string key = call.ArgAt<string>(1);
                return bytesStore.TryGetValue((storeName, key), out (byte[] Bytes, string ETag) entry)
                    ? Task.FromResult<(ReadOnlyMemory<byte>, string)>((entry.Bytes, entry.ETag))
                    : Task.FromResult<(ReadOnlyMemory<byte>, string)>((ReadOnlyMemory<byte>.Empty, string.Empty));
            });
        daprClient.TrySaveStateAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TelemetryLocatorUse>(), Arg.Any<string>(),
            Arg.Any<StateOptions>(), Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string storeName = call.ArgAt<string>(0);
                string key = call.ArgAt<string>(1);
                var value = call.ArgAt<TelemetryLocatorUse>(2);
                string etag = call.ArgAt<string>(3);
                var metadata = call.ArgAt<IReadOnlyDictionary<string, string>?>(5);
                bool exists = bytesStore.TryGetValue((storeName, key), out (byte[] Bytes, string ETag) existing);
                bool matches = exists ? string.Equals(existing.ETag, etag, StringComparison.Ordinal) : etag.Length == 0;
                if (!matches)
                {
                    return Task.FromResult(false);
                }

                byte[] payload = JsonSerializer.SerializeToUtf8Bytes(value, jsonOptions);
                bytesStore[(storeName, key)] = (payload, Interlocked.Increment(ref etagSequence).ToString(CultureInfo.InvariantCulture));
                if (metadata is not null && metadata.TryGetValue("ttlInSeconds", out string? ttl))
                {
                    recordedTtls[key] = ttl;
                }

                return Task.FromResult(true);
            });
        daprClient.TryDeleteStateAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<StateOptions>(), Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string storeName = call.ArgAt<string>(0);
                string key = call.ArgAt<string>(1);
                string etag = call.ArgAt<string>(2);
                if (!bytesStore.TryGetValue((storeName, key), out (byte[] Bytes, string ETag) existing))
                {
                    return Task.FromResult(true);
                }

                if (!string.Equals(existing.ETag, etag, StringComparison.Ordinal))
                {
                    return Task.FromResult(false);
                }

                bytesStore.Remove((storeName, key));
                return Task.FromResult(true);
            });

        var realStore = new DaprReadModelStore(daprClient);
        var scenario = new RetentionScenario { DenyRetirement = true };
        var otherHandoff = Subject with { TenantId = OtherTenant, HandoffId = "01ARZ3NDEKTSV4RRFFQ69G5FAY" };
        var otherLocator = new TelemetryLocator(otherHandoff, new string('b', 64), "01ARZ3NDEKTSV4RRFFQ69G5FAZ", [Reader]);
        bytesStore[(TelemetryLocator.Store, Subject.HandoffId)] = (
            JsonSerializer.SerializeToUtf8Bytes(scenario.Locator!, jsonOptions), "etag-a-1");
        bytesStore[(TelemetryLocator.Store, otherHandoff.HandoffId)] = (
            JsonSerializer.SerializeToUtf8Bytes(otherLocator, jsonOptions), "etag-b-1");

        (await scenario.RunAsync(store: realStore)).ShouldBe(TelemetryRetentionResult.Blocked);
        bytesStore.ContainsKey((TelemetryLocator.Store, Subject.HandoffId)).ShouldBeTrue();
        bytesStore.ContainsKey((TelemetryLocator.Store, otherHandoff.HandoffId)).ShouldBeTrue();

        scenario.DenyRetirement = false;
        (await scenario.RunAsync(store: realStore)).ShouldBe(TelemetryRetentionResult.Purged);

        bytesStore.ContainsKey((TelemetryLocator.Store, Subject.HandoffId)).ShouldBeFalse();
        bytesStore.ContainsKey((TelemetryLocator.Store, otherHandoff.HandoffId)).ShouldBeTrue();
        ReadModelEntry<TelemetryLocator> surviving = await realStore.GetAsync<TelemetryLocator>(
            TelemetryLocator.Store, otherHandoff.HandoffId, TestContext.Current.CancellationToken);
        surviving.Value.ShouldNotBeNull().Owner.ShouldBe(otherHandoff);
        surviving.Value.PartitionAlias.ShouldBe(otherLocator.PartitionAlias);

        recordedTtls.Count.ShouldBe(3);
        recordedTtls.Keys.ShouldAllBe(key => CaseAndMemoryUnitIdentifierValidator.IsValid(key));
        recordedTtls.Values.ShouldAllBe(ttl => ttl == "7200");
        foreach (string useKey in recordedTtls.Keys)
        {
            ReadModelEntry<TelemetryLocatorUse> persistedUse = await realStore.GetAsync<TelemetryLocatorUse>(
                TelemetryLocatorUse.Store, useKey, TestContext.Current.CancellationToken);
            persistedUse.Value.ShouldNotBeNull().Handoff.ShouldBe(Subject);
            persistedUse.Value.Principal.ShouldBe(Reader);
        }
    }

    [Fact]
    public async Task UnenrolledWorkerInvalidArtifactCachedFreshnessAndClockRegressionFailClosed()
    {
        foreach (Action<RetentionScenario> mutate in new Action<RetentionScenario>[]
        {
            s => s.Enrolled = false,
            s => s.RuntimeVersion = "1.19.2",
            s => s.MetadataAppId = "other-worker",
            s => s.OperatorScoped = false,
            s => s.ArtifactUnavailable = true,
        })
        {
            var scenario = new RetentionScenario();
            mutate(scenario);
            (await scenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
            scenario.Stream.ReceivedCalls().ShouldBeEmpty();
            scenario.Store.ReceivedCalls().ShouldBeEmpty();
            scenario.Partition.ReceivedCalls().ShouldBeEmpty();
        }

        WorkloadIdentityResolution validResolution = new(
            Worker,
            Reader,
            true,
            new HashSet<OperatorLifecycleOperation> { OperatorLifecycleOperation.RetentionAccounting },
            7,
            Start.AddMinutes(-5),
            Start.AddHours(1),
            OperatorIdentityArtifact.RequiredRevocationMaxAgeSeconds,
            Start);
        foreach (WorkloadIdentityResolution badResolution in new[]
        {
            validResolution with { AppId = "other-worker" },
            validResolution with { RevocationMaxAgeSeconds = 120 },
            validResolution with { LoadedAtUtc = Start.AddSeconds(1) },
            validResolution with { LoadedAtUtc = Start.AddSeconds(-60) },
        })
        {
            var scenario = new RetentionScenario();
            var badLookup = Substitute.For<IOperatorIdentityArtifactLookup>();
            badLookup.AuthorizeWorkloadLifecycleOperationAsync(
                Worker, OperatorLifecycleOperation.RetentionAccounting, Arg.Any<CancellationToken>())
                .Returns(OperatorArtifactLookupResult<WorkloadIdentityResolution>.Success(badResolution));
            (await scenario.RunAsync(lookupOverride: badLookup)).ShouldBe(TelemetryRetentionResult.Blocked);
            scenario.Stream.ReceivedCalls().ShouldBeEmpty();
            scenario.Store.ReceivedCalls().ShouldBeEmpty();
            scenario.Partition.ReceivedCalls().ShouldBeEmpty();
        }

        // Real DaprOperatorIdentityArtifactReader cached freshness truncation and reload-failure eviction.
        var cachedScenario = new RetentionScenario();
        cachedScenario.Records.Add(Start.AddHours(1));
        var artifact = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 7,
            workloads: [new OperatorWorkloadEntry(Worker, Reader, true, [OperatorLifecycleOperation.RetentionAccounting])],
            channelRoutes: []);
        string artifactJson = OperatorIdentityArtifactJson.Serialize(artifact);
        var secretDapr = Substitute.For<DaprClient>();
        int secretReads = 0;
        bool failSecretReload = false;
        secretDapr.GetSecretAsync(
            OperatorIdentityArtifactOptions.DefaultSecretStoreName,
            OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
            Arg.Any<IReadOnlyDictionary<string, string>>(),
            Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                secretReads++;
                if (failSecretReload)
                {
                    throw new IOException("secret store unavailable");
                }

                return Task.FromResult(new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = artifactJson,
                });
            });
        using var artifactReader = new DaprOperatorIdentityArtifactReader(
            secretDapr,
            Options.Create(new OperatorIdentityArtifactOptions()),
            cachedScenario.Clock,
            NullLogger<DaprOperatorIdentityArtifactReader>.Instance);
        cachedScenario.ArtifactReader = artifactReader;

        DateTimeOffset observedDeadline = default;
        cachedScenario.Partition.PurgeAndVerifyEmptyAsync(Arg.Any<TelemetryLocator>(), Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>()).Returns(call =>
            {
                observedDeadline = call.ArgAt<DateTimeOffset>(1);
                return (call.Arg<TelemetryLocator>().Owner, 1L, cachedScenario.Clock.GetUtcNow());
            });

        (await cachedScenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Pending);
        secretReads.ShouldBe(1);
        observedDeadline.ShouldBe(Start.AddSeconds(60));

        cachedScenario.Clock.Advance(TimeSpan.FromSeconds(40));
        (await cachedScenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Pending);
        secretReads.ShouldBe(1);
        observedDeadline.ShouldBe(Start.AddSeconds(60));

        failSecretReload = true;
        cachedScenario.Clock.Advance(TimeSpan.FromSeconds(21));
        (await cachedScenario.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        secretReads.ShouldBe(2);

        // Local clock regression during sweep fails closed.
        var regressed = new RetentionScenario();
        regressed.Partition.PurgeAndVerifyEmptyAsync(Arg.Any<TelemetryLocator>(), Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>()).Returns(_ =>
            {
                regressed.Clock.SetUtcNow(Start.AddSeconds(-1));
                return (Subject, 0L, Start);
            });
        (await regressed.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        regressed.Receipts.Count.ShouldBe(1);
        regressed.Locator.ShouldNotBeNull();
    }

    [Fact]
    public async Task ConcurrentWorkersRacingOnSameHandoffFailClosedWithoutDuplicateRetirement()
    {
        // Race A: Accepted -> VerifiedEmpty where a competing worker commits first with a distinct timestamp.
        var raceA = new RetentionScenario { DenyRetirement = true };
        var enteredAppend = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseLoser = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int appendCalls = 0;
        raceA.Stream.AppendAsync(Arg.Any<WorkloadIdentityResolution>(), Arg.Any<TelemetryPurgeReceipt>(),
            Arg.Any<TelemetryPurgeReceipt>(), Arg.Any<CancellationToken>()).Returns(async call =>
            {
                int ordinal = Interlocked.Increment(ref appendCalls);
                var expectedPrior = call.ArgAt<TelemetryPurgeReceipt>(1);
                var next = call.ArgAt<TelemetryPurgeReceipt>(2);
                if (ordinal == 1)
                {
                    enteredAppend.TrySetResult();
                    await releaseLoser.Task.ConfigureAwait(false);
                }

                if (raceA.Receipts.Last() == expectedPrior)
                {
                    raceA.Receipts.Add(next);
                    raceA.Calls.Add(next.Stage.ToString());
                }
            });

        Task<TelemetryRetentionResult> worker1 = raceA.RunAsync();
        await enteredAppend.Task;
        raceA.Clock.Advance(TimeSpan.FromMilliseconds(50));
        (await raceA.RunAsync()).ShouldBe(TelemetryRetentionResult.Blocked);
        raceA.Receipts.Last().Stage.ShouldBe(TelemetryPurgeStage.VerifiedEmpty);
        raceA.Receipts.Last().EmptyVerifiedAtUtc.ShouldBe(Start.AddMilliseconds(50));

        releaseLoser.TrySetResult();
        (await worker1).ShouldBe(TelemetryRetentionResult.Blocked);
        raceA.Receipts.Count.ShouldBe(2);
        raceA.Locator.ShouldNotBeNull();
        raceA.Retired.ShouldBeFalse();

        raceA.DenyRetirement = false;
        (await raceA.RunAsync()).ShouldBe(TelemetryRetentionResult.Purged);
        raceA.Receipts.Count(r => r.Stage == TelemetryPurgeStage.Purged).ShouldBe(1);
        raceA.Locator.ShouldBeNull();

        // Race B: VerifiedEmpty -> Purged where two workers race across idempotent erase and converge on one Purged receipt.
        var raceB = new RetentionScenario();
        raceB.Records.Clear();
        raceB.Receipts.Add(new(
            Subject,
            TelemetryPurgeStage.VerifiedEmpty,
            Start,
            TelemetryPurgeReceipt.BindVersion(Subject, raceB.Version)));
        var enteredErase = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSecondEraser = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int eraseCount = 0;
        ((IReadModelConditionalEraser)raceB.Store).TryEraseAsync(
            "telemetry-retention-locators", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                int ordinal = Interlocked.Increment(ref eraseCount);
                if (ordinal == 1)
                {
                    enteredErase.TrySetResult();
                    await releaseSecondEraser.Task.ConfigureAwait(false);
                }

                if (raceB.Locator is null)
                {
                    return true;
                }

                if (raceB.Version != call.ArgAt<string>(2))
                {
                    return false;
                }

                raceB.Locator = null;
                return true;
            });

        Task<TelemetryRetentionResult> concurrentWorker1 = raceB.RunAsync();
        await enteredErase.Task;
        (await raceB.RunAsync()).ShouldBe(TelemetryRetentionResult.Purged);
        releaseSecondEraser.TrySetResult();
        (await concurrentWorker1).ShouldBe(TelemetryRetentionResult.Purged);
        raceB.Receipts.Count(r => r.Stage == TelemetryPurgeStage.Purged).ShouldBe(1);
        raceB.Locator.ShouldBeNull();
    }

    [Fact]
    public async Task DefaultServerHasNoAuthorityToPurge()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Configuration.Sources.Clear();
        builder.AddServiceDefaults(configureRedisInstrumentation: false);
        builder.AddMemoriesServerServices();
        await using ServiceProvider provider = builder.Services.BuildServiceProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();

        scope.ServiceProvider.GetService<IRetentionPurgeStream>().ShouldBeNull();
        scope.ServiceProvider.GetService<IRetainedTelemetryPartition>().ShouldBeNull();
        IReadModelStore store = scope.ServiceProvider.GetRequiredService<IReadModelStore>();
        store.ShouldBeAssignableTo<IReadModelConditionalEraser>();
        store.ShouldBeAssignableTo<IReadModelExpiringStore>();

        var retention = scope.ServiceProvider.GetRequiredService<TelemetryRetention>();
        (await retention.AdvanceAsync(Subject, TestContext.Current.CancellationToken)).ShouldBe(TelemetryRetentionResult.Blocked);

        var stream = Substitute.For<IRetentionPurgeStream>();
        var partition = Substitute.For<IRetainedTelemetryPartition>();
        var withAdapters = new TelemetryRetention(
            scope.ServiceProvider.GetRequiredService<TrustedInternalTransport>(),
            scope.ServiceProvider.GetRequiredService<IOperatorIdentityArtifactLookup>(),
            store,
            scope.ServiceProvider.GetRequiredService<TimeProvider>(),
            stream,
            partition);
        (await withAdapters.AdvanceAsync(Subject, TestContext.Current.CancellationToken)).ShouldBe(TelemetryRetentionResult.Blocked);
        stream.ReceivedCalls().ShouldBeEmpty();
        partition.ReceivedCalls().ShouldBeEmpty();
    }
}
