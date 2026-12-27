// <copyright file="RetentionScenario.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Telemetry.Retention;

using Dapr.Client;

using Hexalith.EventStore.Client.Projections;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Telemetry.Retention;
using Hexalith.Memories.Server.Tests.Authentication.OperatorArtifact;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

/// <summary>One fenced partition and a separate compare-and-append receipt stream across worker restarts.</summary>
internal sealed class RetentionScenario
{
    internal const string Worker = "ops-worker";
    internal const string Reader = "system:retention";
    internal const string OtherTenant = "b0123456789abcdefghj";
    internal const string Alias = "01ARZ3NDEKTSV4RRFFQ69G5FAW";
    internal static readonly DateTimeOffset Start = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
    internal static readonly TelemetryHandoff Subject = new(
        "01ARZ3NDEKTSV4RRFFQ69G5FAV", "a0123456789abcdefghj", 19, 3,
        "01ARZ3NDEKTSV4RRFFQ69G5FAX", TimeSpan.FromHours(2), Start);
    private readonly Lock _gate = new();
    internal readonly FakeTimeProvider Clock = new(Start);
    internal readonly List<TelemetryLocatorUse> Uses = [];
    internal readonly HashSet<string> UseKeys = new(StringComparer.Ordinal);
    internal readonly List<TimeSpan> UseTtls = [];
    internal readonly List<WorkloadIdentityResolution> CapturedReaders = [];
    internal readonly List<string> Calls = [];
    internal readonly List<TelemetryPurgeReceipt> Receipts = [new(Subject, TelemetryPurgeStage.Accepted, null)];
    internal readonly List<DateTimeOffset> Records = [Start.AddHours(-1), Start];
    internal readonly IReadModelStore Store = Substitute.For<IReadModelStore, IReadModelConditionalEraser, IReadModelExpiringStore>();
    internal readonly IRetentionPurgeStream Stream = Substitute.For<IRetentionPurgeStream>();
    internal readonly IRetainedTelemetryPartition Partition = Substitute.For<IRetainedTelemetryPartition>();
    internal readonly DaprClient Dapr = Substitute.For<DaprClient>();
    internal TelemetryLocator? Locator = new(Subject, new string('a', 64), Alias, [Reader]);
    internal string Version = "v1";
    internal bool Retired;
    internal bool RejectUse;
    internal bool DenyRetirement;
    internal bool Conflict;
    internal bool Enrolled = true;
    internal bool OperatorScoped = true;
    internal bool ArtifactUnavailable;
    internal string MetadataAppId = Worker;
    internal string RuntimeVersion = "1.19.3";
    internal TelemetryPurgeStage? LostAck;
    internal TelemetryPurgeStage? RefuseAppend;
    internal OperatorLifecycleOperation Permission = OperatorLifecycleOperation.RetentionAccounting;
    internal IOperatorIdentityArtifactReader? ArtifactReader;
    internal Func<ReadModelEntry<TelemetryLocator>>? LocatorReadOverride;
    internal Func<(bool Present, string Etag)>? ReadbackOverride;

    internal RetentionScenario()
    {
        Dapr.GetMetadataAsync(Arg.Any<CancellationToken>()).Returns(_ =>
            new DaprMetadata(MetadataAppId, [], new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["daprRuntimeVersion"] = RuntimeVersion,
            }, []));

        Stream.ReadBoundAsync(Arg.Any<WorkloadIdentityResolution>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                lock (_gate)
                {
                    CapturedReaders.Add(call.ArgAt<WorkloadIdentityResolution>(0));
                    return Receipts.LastOrDefault();
                }
            });
        Stream.AppendAsync(Arg.Any<WorkloadIdentityResolution>(), Arg.Any<TelemetryPurgeReceipt>(),
            Arg.Any<TelemetryPurgeReceipt>(), Arg.Any<CancellationToken>()).Returns(call =>
            {
                lock (_gate)
                {
                    CapturedReaders.Add(call.ArgAt<WorkloadIdentityResolution>(0));
                    var next = call.ArgAt<TelemetryPurgeReceipt>(2);
                    if (Receipts.Last() == call.ArgAt<TelemetryPurgeReceipt>(1) && RefuseAppend != next.Stage)
                    {
                        Receipts.Add(next);
                        Calls.Add(next.Stage.ToString());
                        if (LostAck == next.Stage)
                        {
                            throw new IOException("lost acknowledgement");
                        }
                    }
                }

                return Task.CompletedTask;
            });
        ((IReadModelExpiringStore)Store).TrySaveWithTimeToLiveAsync(
            "telemetry-retention-uses", Arg.Any<string>(), Arg.Any<TelemetryLocatorUse>(),
            string.Empty, Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns(call =>
            {
                string key = call.ArgAt<string>(1);
                TimeSpan ttl = call.ArgAt<TimeSpan>(4);
                if (string.IsNullOrWhiteSpace(key) || ttl <= TimeSpan.Zero)
                {
                    throw new ArgumentException("Use key must be non-empty and TTL positive.");
                }

                lock (_gate)
                {
                    if (RejectUse || !UseKeys.Add(key))
                    {
                        return false;
                    }

                    UseTtls.Add(ttl);
                    Uses.Add(call.Arg<TelemetryLocatorUse>());
                    Calls.Add("use");
                    return true;
                }
            });
        Store.GetAsync<TelemetryLocator>("telemetry-retention-locators", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                lock (_gate)
                {
                    Calls.Add("read");
                    if (LocatorReadOverride is not null)
                    {
                        return LocatorReadOverride();
                    }

                    string key = call.ArgAt<string>(1);
                    return Locator is not null && string.Equals(key, Locator.Owner.HandoffId, StringComparison.Ordinal)
                        ? new ReadModelEntry<TelemetryLocator>(Locator, Version)
                        : new ReadModelEntry<TelemetryLocator>(null, null);
                }
            });
        var eraser = (IReadModelConditionalEraser)Store;
        eraser.TryEraseAsync("telemetry-retention-locators", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                lock (_gate)
                {
                    Calls.Add("erase");
                    string key = call.ArgAt<string>(1);
                    if (Locator is null || !string.Equals(key, Locator.Owner.HandoffId, StringComparison.Ordinal))
                    {
                        return true;
                    }

                    if (Conflict)
                    {
                        Version = "v2";
                    }

                    if (Version != call.ArgAt<string>(2))
                    {
                        return false;
                    }

                    Locator = null;
                    return true;
                }
            });
        eraser.TryReadEtagAsync("telemetry-retention-locators", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                lock (_gate)
                {
                    Calls.Add("readback");
                    if (ReadbackOverride is not null)
                    {
                        return ReadbackOverride();
                    }

                    string key = call.ArgAt<string>(1);
                    return Locator is not null && string.Equals(key, Locator.Owner.HandoffId, StringComparison.Ordinal)
                        ? (true, Version)
                        : (false, string.Empty);
                }
            });

        Partition.PurgeAndVerifyEmptyAsync(Arg.Any<TelemetryLocator>(), Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>()).Returns(call =>
            {
                lock (_gate)
                {
                    Calls.Add("sweep");
                    var locator = call.Arg<TelemetryLocator>();
                    if (locator.PartitionAlias != Alias || locator.Representation != new string('a', 64))
                    {
                        return null;
                    }

                    Records.RemoveAll(expiry => expiry <= Clock.GetUtcNow());
                    return (locator.Owner, Records.Count, Clock.GetUtcNow());
                }
            });
        Partition.RetireAndVerifyAsync(Arg.Any<TelemetryPurgeReceipt>(), Arg.Any<TelemetryLocator?>(),
            Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(call =>
            {
                lock (_gate)
                {
                    Calls.Add("retire");
                    if (DenyRetirement || Receipts.Last() != call.Arg<TelemetryPurgeReceipt>() || Records.Count != 0)
                    {
                        return false;
                    }

                    Retired |= call.ArgAt<TelemetryLocator?>(1) is not null;
                    return Retired;
                }
            });
    }

    /// <summary>Reconstructs the worker from current Dapr identity, validated artifact and durable state.</summary>
    internal Task<TelemetryRetentionResult> RunAsync(
        TelemetryHandoff? subject = null,
        IReadModelStore? store = null,
        CancellationToken? cancellation = null,
        IOperatorIdentityArtifactLookup? lookupOverride = null)
    {
        string channel = new('c', 32);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["TrustedInternalAdmission:Enabled"] = Enrolled ? "true" : "false",
            ["TrustedInternalAdmission:WorkerAppId"] = Worker,
            ["TrustedInternalAdmission:Namespace"] = "default",
            ["TrustedInternalAdmission:ReceiverChannelToken"] = channel,
            ["APP_API_TOKEN"] = channel,
            ["DAPR_API_TOKEN"] = "local-sidecar",
        }).Build();
        IOperatorIdentityArtifactLookup lookup = lookupOverride ?? CreateLookup();
        var service = new TelemetryRetention(new TrustedInternalTransport(config, Dapr), lookup, store ?? Store, Clock, Stream, Partition);
        return service.AdvanceAsync(subject ?? Subject, cancellation ?? TestContext.Current.CancellationToken);
    }

    private OperatorIdentityArtifactLookupService CreateLookup()
    {
        IOperatorIdentityArtifactReader reader = ArtifactReader ?? CreateMockReader();
        return new OperatorIdentityArtifactLookupService(
            reader,
            Options.Create(new MemoriesServerAuthenticationOptions()),
            NullLogger<OperatorIdentityArtifactLookupService>.Instance,
            Clock);
    }

    private IOperatorIdentityArtifactReader CreateMockReader()
    {
        var reader = Substitute.For<IOperatorIdentityArtifactReader>();
        if (ArtifactUnavailable)
        {
            reader.GetCurrentAsync(Arg.Any<CancellationToken>()).Returns(
                OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>.Failure(
                    OperatorArtifactDiagnosticCode.ArtifactUnavailable,
                    "Operator identity artifact is unavailable."));
            return reader;
        }

        var artifact = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 7,
            workloads: [new OperatorWorkloadEntry(Worker, Reader, OperatorScoped, OperatorScoped ? [Permission] : [])],
            channelRoutes: []);
        reader.GetCurrentAsync(Arg.Any<CancellationToken>())
            .Returns(_ => OperatorIdentityArtifactValidator.Validate(artifact, Clock.GetUtcNow()));
        return reader;
    }
}
