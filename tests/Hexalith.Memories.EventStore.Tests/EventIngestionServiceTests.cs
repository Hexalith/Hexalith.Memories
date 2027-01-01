// <copyright file="EventIngestionServiceTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Tests;

using System.Net;
using System.Net.Sockets;
using System.Text.Json;

using Dapr.Workflow;
using Dapr.Workflow.Client;
using Dapr.Workflow.Registration;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

public sealed class EventIngestionServiceTests
{
    private static readonly TenantEventRoute Route = new("tenant-1", "case-1", "Claims");

    private static readonly string ValidEnvelopeJson = """
        {
          "id": "evt-1",
          "source": "/enterprise/hr",
          "type": "MyApp.Claims.ClaimSubmittedV2",
          "subject": "agg-1",
          "time": "2026-04-22T10:00:00Z",
          "datacontenttype": "application/json",
          "data": { "claimId": "abc" }
        }
        """;

    private static JsonElement Envelope(string json = null!)
        => JsonDocument.Parse(json ?? ValidEnvelopeJson).RootElement;

    private static (
        EventIngestionService Service,
        ITenantEventRouter Router,
        IEventIngestionWorkflowScheduler Scheduler,
        IPreflightDedupStore Dedup,
        IEventIngestionTelemetry Telemetry,
        TenantEventRoutingOptions Options) Build(
            TenantEventRouteResolution? resolution = null,
            bool preflightEnabled = true,
            IPreflightDedupStore? dedupOverride = null,
            ISearchIndexMaintenance? searchIndexOverride = null,
            IPubSubDeliveryAdmission? admissionOverride = null,
            bool enrollChannel = true)
    {
        TenantEventRoutingOptions opts = new()
        {
            Topic = "t",
            PreflightDedupEnabled = preflightEnabled,
        };

        IOptionsMonitor<TenantEventRoutingOptions> optionsMonitor = Substitute.For<IOptionsMonitor<TenantEventRoutingOptions>>();
        optionsMonitor.CurrentValue.Returns(opts);

        ITenantEventRouter router = Substitute.For<ITenantEventRouter>();
        router.ResolveAsync(Arg.Any<string>(), Arg.Any<CloudEventEnvelope>(), Arg.Any<CancellationToken>())
            .Returns(resolution ?? TenantEventRouteResolution.Accepted(Route));

        IEventIngestionWorkflowScheduler scheduler = Substitute.For<IEventIngestionWorkflowScheduler>();
        scheduler.ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => callInfo.ArgAt<string>(0));

        IPreflightDedupStore dedup = dedupOverride ?? Substitute.For<IPreflightDedupStore>();
        if (dedupOverride is null)
        {
            dedup.TryReserveAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
                .Returns(PreflightReservationResult.Reserved);
        }

        IEventIngestionTelemetry telemetry = Substitute.For<IEventIngestionTelemetry>();

        ISearchIndexMaintenance searchIndex = searchIndexOverride ?? Substitute.For<ISearchIndexMaintenance>();

        IPubSubDeliveryAdmission admission = admissionOverride ?? Substitute.For<IPubSubDeliveryAdmission>();
        if (admissionOverride is null)
        {
            admission.AdmitAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(new PubSubDeliveryAdmissionResult(resolution?.Route?.TenantId ?? Route.TenantId, false, null));
        }

        EventIngestionService service = new(
            router, scheduler, dedup, searchIndex, telemetry, optionsMonitor, NullLogger<EventIngestionService>.Instance, enrollChannel ? admission : null);

        return (service, router, scheduler, dedup, telemetry, opts);
    }

    private static JsonElement CuratedChangedEnvelope(
        string id = "tenant:t-1",
        string aggregateId = "t-1",
        string text = "Acme t-1",
        string status = "Active")
        => JsonDocument.Parse($$"""
            {
              "id": "{{id}}",
              "source": "hexalith-tenants",
              "type": "SearchIndexEntryChanged",
              "data": {
                "tenantId": "tenants-index",
                "aggregateId": "{{aggregateId}}",
                "text": "{{text}}",
                "attributes": { "status": "{{status}}" }
              }
            }
            """).RootElement;

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task RefusalPrecedesRoutingDedupDispatchAndTenantTelemetry(bool enrollChannel, bool retry)
    {
        var admission = Substitute.For<IPubSubDeliveryAdmission>();
        admission.AdmitAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new PubSubDeliveryAdmissionResult(null, retry, "opaque-refusal"));
        var index = Substitute.For<ISearchIndexMaintenance>();
        var (service, router, scheduler, dedup, telemetry, _) =
            Build(searchIndexOverride: index, admissionOverride: admission, enrollChannel: enrollChannel);

        foreach (JsonElement envelope in new[] { Envelope(), CuratedChangedEnvelope() })
        {
            EventIngestionProcessResult result = await service.ProcessAsync(envelope, TestContext.Current.CancellationToken);

            result.Outcome.ShouldBe(retry ? EventIngestionOutcome.AdmissionRetry : EventIngestionOutcome.DeliveryDropped);
        }

        router.ReceivedCalls().ShouldBeEmpty();
        scheduler.ReceivedCalls().ShouldBeEmpty();
        dedup.ReceivedCalls().ShouldBeEmpty();
        telemetry.ReceivedCalls().ShouldBeEmpty();
        index.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(""" "tenantid":"Tenant-1", "data":{} """)]
    [InlineData(""" "tenantid":"foreign", "data":{} """)]
    [InlineData(""" "tenantid":"tenant-1","tenantid":"tenant-1","data":{} """)]
    [InlineData(""" "tenantid":null,"data":{} """)]
    [InlineData(""" "data":{"metadata":{"tenantId":[]},"payload":{}} """)]
    [InlineData(""" "data":{"metadata":{"tenantId":"tenant-1","tenantId":"tenant-1"},"payload":{}} """)]
    [InlineData(""" "tenantid":"tenant-1","data":{"metadata":{"tenantId":"foreign"},"payload":{}} """)]
    [InlineData(""" "data":{"eventTypeName":"Synthetic","tenantId":"foreign","payload":""} """)]
    public async Task MalformedOrForeignTenantDeclarationDropsWithoutEffects(string body)
    {
        var (service, router, scheduler, dedup, telemetry, _) = Build();
        JsonElement envelope = Envelope($$""" {"id":"private-id","source":"private-source","type":"private-type",{{body}}} """);

        EventIngestionProcessResult result = await service.ProcessAsync(envelope, TestContext.Current.CancellationToken);

        result.Outcome.ShouldBe(EventIngestionOutcome.DeliveryDropped);
        router.ReceivedCalls().ShouldBeEmpty();
        scheduler.ReceivedCalls().ShouldBeEmpty();
        dedup.ReceivedCalls().ShouldBeEmpty();
        telemetry.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task BothValidDeclarationsUseTheAdmittedTenant()
    {
        var (service, router, _, _, _, _) = Build();
        JsonElement envelope = Envelope("""
            {"id":"id","source":"/legacy-foreign","type":"MyApp.Claims.ClaimSubmittedV2",
             "tenantid":"tenant-1","data":{"metadata":{"tenantId":"tenant-1"},"payload":{}}}
            """);

        EventIngestionProcessResult result = await service.ProcessAsync(envelope, TestContext.Current.CancellationToken);

        result.Outcome.ShouldBe(EventIngestionOutcome.Accepted);
        await router.Received(1).ResolveAsync(
            "tenant-1", Arg.Is<CloudEventEnvelope>(value => value.Source == "/legacy-foreign"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_HappyPath_ReturnsAcceptedWithInstanceId()
    {
        (EventIngestionService service, _, _, _, IEventIngestionTelemetry telemetry, _) = Build();

        EventIngestionProcessResult result = await service.ProcessAsync(Envelope(), CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.Accepted);
        result.Response.Status.ShouldBe(EventIngestionResponse.StatusAccepted);
        result.Response.InstanceId.ShouldNotBeNullOrEmpty();
        telemetry.Received(1).RecordIngestion(
            "tenant-1", "case-1", "evt-1", "Claims", "MyApp.Claims.ClaimSubmittedV2",
            EventIngestionOutcome.Accepted, Arg.Any<long>());
    }

    [Fact]
    public async Task ProcessAsync_RecordsResolvedPrefixWithoutRematchingConfiguredSource()
    {
        (EventIngestionService service, _, _, _, IEventIngestionTelemetry telemetry, TenantEventRoutingOptions options) =
            Build(resolution: TenantEventRouteResolution.Accepted(Route with { MatchedSourcePrefix = "/enterprise" }));
        options.SourceToTenantMap["/enterprise/hr"] = "tenant-1";

        EventIngestionProcessResult result = await service.ProcessAsync(Envelope(), CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.Accepted);
        telemetry.Received(1).RecordIngestion(
            "tenant-1", "case-1", "evt-1", "Claims", "MyApp.Claims.ClaimSubmittedV2",
            EventIngestionOutcome.Accepted, Arg.Any<long>(), "/enterprise");
    }

    [Fact]
    public async Task ProcessAsync_MalformedEnvelope_ReturnsInvalidCloudEvent()
    {
        (EventIngestionService service, _, _, _, _, _) = Build();

        JsonElement missingId = JsonDocument.Parse("""
            { "source": "/x", "type": "a.b.c", "data": {} }
            """).RootElement;

        EventIngestionProcessResult result = await service.ProcessAsync(missingId, CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.InvalidCloudEvent);
        result.Response.Status.ShouldBe(EventIngestionResponse.StatusInvalidCloudEvent);
        result.Response.InstanceId.ShouldBeNull();
    }

    [Fact]
    public async Task ProcessAsync_MissingData_ReturnsInvalidCloudEvent()
    {
        (EventIngestionService service, _, _, _, _, _) = Build();

        JsonElement missingData = JsonDocument.Parse("""
            { "id": "evt-1", "source": "/x", "type": "a.b.c" }
            """).RootElement;

        EventIngestionProcessResult result = await service.ProcessAsync(missingData, CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.InvalidCloudEvent);
        result.Response.Reason.ShouldBe("cloudevent.data missing");
    }

    [Fact]
    public async Task ProcessAsync_PreflightReservation_ReturnsDuplicate_WhenKeyAlreadyExists()
    {
        (EventIngestionService service, _, IEventIngestionWorkflowScheduler scheduler, IPreflightDedupStore dedup, _, _) = Build();
        dedup.TryReserveAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(PreflightReservationResult.Duplicate);

        EventIngestionProcessResult result = await service.ProcessAsync(Envelope(), CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.Duplicate);
        result.Response.Status.ShouldBe(EventIngestionResponse.StatusDuplicate);
        result.Response.WasDuplicate.ShouldBeTrue();
        result.Response.InstanceId.ShouldBeNull();
        await scheduler.DidNotReceive().ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_PreflightReservation_ReleasesKey_WhenSchedulingFails()
    {
        (EventIngestionService service, _, IEventIngestionWorkflowScheduler scheduler, IPreflightDedupStore dedup, _, _) = Build();
        scheduler.ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>())
            .Returns<string>(_ => throw new InvalidOperationException("dapr sidecar down"));

        EventIngestionProcessResult result = await service.ProcessAsync(Envelope(), CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.ScheduleFailed);
        await dedup.Received(1).ReleaseAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_DuplicateWorkflowInstance_ReturnsDuplicateWithoutReservationRelease()
    {
        (EventIngestionService service, _, IEventIngestionWorkflowScheduler scheduler, IPreflightDedupStore dedup, _, _) = Build();
        scheduler.ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>())
            .Returns<Task<string>>(callInfo => throw new DuplicateWorkflowInstanceException(
                callInfo.ArgAt<string>(0),
                new InvalidOperationException("workflow instance already exists")));

        EventIngestionProcessResult result = await service.ProcessAsync(Envelope(), CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.Duplicate);
        result.Response.Status.ShouldBe(EventIngestionResponse.StatusDuplicate);
        result.Response.WasDuplicate.ShouldBeTrue();
        await dedup.DidNotReceive().ReleaseAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_PreflightFailOpen_StillSchedules()
    {
        (EventIngestionService service, _, IEventIngestionWorkflowScheduler scheduler, IPreflightDedupStore dedup, _, _) = Build();
        dedup.TryReserveAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(PreflightReservationResult.FailOpen);

        EventIngestionProcessResult result = await service.ProcessAsync(Envelope(), CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.Accepted);
        await scheduler.Received(1).ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_PreflightFailOpen_DoesNotReleaseOnScheduleFailure()
    {
        (EventIngestionService service, _, IEventIngestionWorkflowScheduler scheduler, IPreflightDedupStore dedup, _, _) = Build();
        dedup.TryReserveAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(PreflightReservationResult.FailOpen);
        scheduler.ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>())
            .Returns<string>(_ => throw new InvalidOperationException("boom"));

        _ = await service.ProcessAsync(Envelope(), CancellationToken.None);

        await dedup.DidNotReceive().ReleaseAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_ReleaseFailure_DoesNotBlockRetryWhenStoreFallsBackToFailOpen()
    {
        ReleaseFailureDedupStore dedup = new();
        (EventIngestionService service, _, IEventIngestionWorkflowScheduler scheduler, _, _, _) =
            Build(dedupOverride: dedup);

        int scheduleAttempts = 0;
        scheduler.ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                scheduleAttempts++;
                return scheduleAttempts == 1
                    ? throw new InvalidOperationException("dapr sidecar down")
                    : callInfo.ArgAt<string>(0);
            });

        EventIngestionProcessResult first = await service.ProcessAsync(Envelope(), CancellationToken.None);
        EventIngestionProcessResult second = await service.ProcessAsync(Envelope(), CancellationToken.None);

        first.Outcome.ShouldBe(EventIngestionOutcome.ScheduleFailed);
        second.Outcome.ShouldBe(EventIngestionOutcome.Accepted);
        second.Response.InstanceId.ShouldBe(EventStoreDedupKey.Build("tenant-1", "case-1", "evt-1"));
    }

    [Fact]
    public async Task ProcessAsync_UnknownSource_ReturnsDropNoInstanceId()
    {
        (EventIngestionService service, _, IEventIngestionWorkflowScheduler scheduler, _, _, _) =
            Build(TenantEventRouteResolution.UnknownSource());

        EventIngestionProcessResult result = await service.ProcessAsync(Envelope(), CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.UnknownSource);
        result.Response.Status.ShouldBe(EventIngestionResponse.StatusUnknownSource);
        result.Response.InstanceId.ShouldBeNull();
        await scheduler.DidNotReceive().ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_TenantProvisioning_ReturnsRetryableOutcome()
    {
        (EventIngestionService service, _, _, _, _, _) =
            Build(TenantEventRouteResolution.TenantProvisioning("hr-tenant"));

        EventIngestionProcessResult result = await service.ProcessAsync(Envelope(), CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.TenantProvisioning);
        result.Response.InstanceId.ShouldBeNull();
    }

    [Fact]
    public async Task ProcessAsync_TenantNotFound_ReturnsRetryableOutcomeWithoutDedupOrScheduling()
    {
        (EventIngestionService service, _, IEventIngestionWorkflowScheduler scheduler, IPreflightDedupStore dedup, _, _) =
            Build(TenantEventRouteResolution.TenantNotFound("hr-tenant"));

        EventIngestionProcessResult result = await service.ProcessAsync(Envelope(), CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.TenantNotFound);
        result.Response.Status.ShouldBe(EventIngestionResponse.StatusTenantNotFound);
        result.Response.InstanceId.ShouldBeNull();
        await dedup.DidNotReceive().TryReserveAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
        await scheduler.DidNotReceive().ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_RouteResolutionThrows_ReturnsRetryableScheduleFailedOutcome()
    {
        (EventIngestionService service, ITenantEventRouter router, IEventIngestionWorkflowScheduler scheduler, _, _, _) = Build();
        router.ResolveAsync(Arg.Any<string>(), Arg.Any<CloudEventEnvelope>(), Arg.Any<CancellationToken>())
            .Returns<Task<TenantEventRouteResolution>>(_ => throw new InvalidOperationException("case lease timeout"));

        EventIngestionProcessResult result = await service.ProcessAsync(Envelope(), CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.ScheduleFailed);
        result.Response.Status.ShouldBe("routing-failed");
        await scheduler.DidNotReceive().ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_TenantDeleting_ReturnsRetryableOutcomeWithoutDedupOrScheduling()
    {
        (EventIngestionService service, _, IEventIngestionWorkflowScheduler scheduler, IPreflightDedupStore dedup, _, _) =
            Build(TenantEventRouteResolution.TenantDeleting("hr-tenant"));

        EventIngestionProcessResult result = await service.ProcessAsync(Envelope(), CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.TenantDeleting);
        result.Response.Status.ShouldBe(EventIngestionResponse.StatusTenantDeleting);
        result.Response.InstanceId.ShouldBeNull();
        await dedup.DidNotReceive().TryReserveAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
        await scheduler.DidNotReceive().ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_AutoCreateDisabled_ReturnsDropOutcome()
    {
        (EventIngestionService service, _, _, _, _, _) =
            Build(TenantEventRouteResolution.AutoCreateDisabled("hr-tenant"));

        EventIngestionProcessResult result = await service.ProcessAsync(Envelope(), CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.AutoCreateDisabled);
    }

    [Fact]
    public async Task ProcessAsync_CaseCapExceeded_ReturnsDropOutcome()
    {
        (EventIngestionService service, _, _, _, _, _) =
            Build(TenantEventRouteResolution.CaseCapExceeded("hr-tenant"));

        EventIngestionProcessResult result = await service.ProcessAsync(Envelope(), CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.CaseCapExceeded);
    }

    [Fact]
    public async Task ProcessAsync_PreflightDisabled_NeverCallsReserveOrRelease()
    {
        (EventIngestionService service, _, _, IPreflightDedupStore dedup, _, _) = Build(preflightEnabled: false);

        _ = await service.ProcessAsync(Envelope(), CancellationToken.None);

        await dedup.DidNotReceive().TryReserveAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
        await dedup.DidNotReceive().ReleaseAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_InstanceIdMatchesDedupKeyFormat_ForIdempotentScheduling()
    {
        (EventIngestionService service, _, _, _, _, _) = Build();

        EventIngestionProcessResult result = await service.ProcessAsync(Envelope(), CancellationToken.None);

        string expectedKey = EventStoreDedupKey.Build("tenant-1", "case-1", "evt-1");
        result.Response.InstanceId.ShouldBe(expectedKey);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProcessAsync_CuratedChanged_UpsertsViaMaintenance_BypassingDedupAndScheduler(bool withMatchedPrefix)
    {
        ISearchIndexMaintenance maintenance = Substitute.For<ISearchIndexMaintenance>();
        (EventIngestionService service, _, IEventIngestionWorkflowScheduler scheduler, IPreflightDedupStore dedup, IEventIngestionTelemetry telemetry, _) =
            Build(
                resolution: TenantEventRouteResolution.Accepted(new TenantEventRoute("tenants-index", string.Empty, "SearchIndexEntryChanged")
                {
                    MatchedSourcePrefix = withMatchedPrefix ? "HEXALITH-TEN" : null,
                }),
                searchIndexOverride: maintenance);

        EventIngestionProcessResult result = await service.ProcessAsync(CuratedChangedEnvelope(), CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.Accepted);

        // Routed (index) tenant wins over the event payload; sourceUri is the verbatim cloudevent.id.
        await maintenance.Received(1).ApplyEntryChangedAsync(
            "tenants-index",
            "tenant:t-1",
            Arg.Is<SearchIndexEntryChanged>(e => e!.AggregateId == "t-1" && e.Text == "Acme t-1" && e.Attributes["status"] == "Active"),
            string.Empty,
            Arg.Any<CancellationToken>());

        if (withMatchedPrefix)
        {
            telemetry.Received(1).RecordIngestion("tenants-index", string.Empty, "tenant:t-1", "SearchIndexEntryChanged",
                "SearchIndexEntryChanged", EventIngestionOutcome.Accepted, Arg.Any<long>(), "HEXALITH-TEN");
        }
        else
        {
            telemetry.Received(1).RecordIngestion("tenants-index", string.Empty, "tenant:t-1", "SearchIndexEntryChanged",
                "SearchIndexEntryChanged", EventIngestionOutcome.Accepted, Arg.Any<long>());
            telemetry.DidNotReceive().RecordIngestion("tenants-index", string.Empty, "tenant:t-1", "SearchIndexEntryChanged",
                "SearchIndexEntryChanged", EventIngestionOutcome.Accepted, Arg.Any<long>(), Arg.Any<string>());
        }

        // Curated maintenance must NOT go through the cloudevent.id dedup or the generic workflow.
        await dedup.DidNotReceive().TryReserveAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
        await scheduler.DidNotReceive().ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_CuratedRemoved_DeletesViaMaintenance()
    {
        ISearchIndexMaintenance maintenance = Substitute.For<ISearchIndexMaintenance>();
        (EventIngestionService service, _, IEventIngestionWorkflowScheduler scheduler, _, _, _) =
            Build(
                resolution: TenantEventRouteResolution.Accepted(new TenantEventRoute("tenants-index", "case-1", "SearchIndexEntryRemoved")),
                searchIndexOverride: maintenance);

        JsonElement removed = JsonDocument.Parse("""
            {
              "id": "tenant:t-9",
              "source": "hexalith-tenants",
              "type": "SearchIndexEntryRemoved",
              "data": { "tenantId": "tenants-index", "aggregateId": "t-9" }
            }
            """).RootElement;

        EventIngestionProcessResult result = await service.ProcessAsync(removed, CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.Accepted);
        await maintenance.Received(1).ApplyEntryRemovedAsync(
            "tenants-index",
            Arg.Is<SearchIndexEntryRemoved>(e => e!.AggregateId == "t-9"),
            Arg.Any<CancellationToken>());
        await scheduler.DidNotReceive().ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_CuratedChanged_MissingAggregateId_ReturnsInvalidCloudEventWithoutCallingMaintenance()
    {
        ISearchIndexMaintenance maintenance = Substitute.For<ISearchIndexMaintenance>();
        (EventIngestionService service, _, _, _, _, _) =
            Build(
                resolution: TenantEventRouteResolution.Accepted(new TenantEventRoute("tenants-index", "case-1", "SearchIndexEntryChanged")),
                searchIndexOverride: maintenance);

        JsonElement malformed = JsonDocument.Parse("""
            {
              "id": "tenant:t-1",
              "source": "hexalith-tenants",
              "type": "SearchIndexEntryChanged",
              "data": { "tenantId": "tenants-index", "text": "Acme" }
            }
            """).RootElement;

        EventIngestionProcessResult result = await service.ProcessAsync(malformed, CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.InvalidCloudEvent);
        await maintenance.DidNotReceive().ApplyEntryChangedAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SearchIndexEntryChanged>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_CuratedMaintenanceThrows_ReturnsRetryableScheduleFailed()
    {
        ISearchIndexMaintenance maintenance = Substitute.For<ISearchIndexMaintenance>();
        maintenance
            .ApplyEntryChangedAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SearchIndexEntryChanged>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("redis down")));

        (EventIngestionService service, _, _, _, _, _) =
            Build(
                resolution: TenantEventRouteResolution.Accepted(new TenantEventRoute("tenants-index", "case-1", "SearchIndexEntryChanged")),
                searchIndexOverride: maintenance);

        EventIngestionProcessResult result = await service.ProcessAsync(CuratedChangedEnvelope(), CancellationToken.None);

        // A transient maintenance fault is retryable so DAPR redelivers; the upsert is idempotent.
        result.Outcome.ShouldBe(EventIngestionOutcome.ScheduleFailed);
    }

    [Fact]
    public async Task DefaultHostService_WithoutAuthenticatedSchedulerOverride_RefusesAcceptanceAndReleasesDedupReservation()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["EventStoreIntegration:Routing:Topic"] = "memories-events",
                ["EventStoreIntegration:Routing:AutoCreateCases"] = "true",
                ["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "true",
                ["EventStoreIntegration:Routing:SourceToTenantMap:/enterprise/hr"] = "tenant-1",
            })
            .Build();
        TrackingDedupStore dedup = new();
        IPubSubDeliveryAdmission admission = Substitute.For<IPubSubDeliveryAdmission>();
        admission.AdmitAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new PubSubDeliveryAdmissionResult("tenant-1", false, null));

        ServiceCollection services = new();
        services.AddLogging();
        services.AddSingleton<IPreflightDedupStore>(dedup);
        services.AddSingleton(admission);
        services.AddMemoriesEventStoreIntegration(configuration, builder => builder
            .AddTenantStatusAccessor<ActiveTenantStatusAccessor>()
            .AddCaseCreationService<StaticCaseCreationService>()
            .AddAggregateCaseMappingStore<InMemoryAggregateCaseMappingStore>());

        await using ServiceProvider provider = services.BuildServiceProvider();
        IEventIngestionService service = provider.GetRequiredService<IEventIngestionService>();

        EventIngestionProcessResult first = await service.ProcessAsync(Envelope(), CancellationToken.None);

        first.Outcome.ShouldBe(EventIngestionOutcome.ScheduleFailed);
        first.Response.Status.ShouldBe("schedule-failed");
        string expectedKey = EventStoreDedupKey.Build("tenant-1", "case-created-1", "evt-1");
        dedup.ReservedKeys.ShouldBe([expectedKey]);
        dedup.ReleasedKeys.ShouldBe([expectedKey]);
        dedup.IsHeld(expectedKey).ShouldBeFalse();
    }

    [Fact]
    public async Task StandaloneDaprScheduler_UnsignedMappedInput_RefusesBeforeDaprAndReleasesDedupReservation()
    {
        using TcpListener probe = new(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        await using DaprWorkflowClient workflowClient = new DaprWorkflowClientBuilder()
            .UseGrpcEndpoint($"http://127.0.0.1:{port}")
            .Build();
        DaprEventIngestionWorkflowScheduler scheduler = new(workflowClient);
        TrackingDedupStore dedup = new();
        TenantEventRoutingOptions opts = new() { Topic = "t", PreflightDedupEnabled = true };
        IOptionsMonitor<TenantEventRoutingOptions> optionsMonitor = Substitute.For<IOptionsMonitor<TenantEventRoutingOptions>>();
        optionsMonitor.CurrentValue.Returns(opts);
        ITenantEventRouter router = Substitute.For<ITenantEventRouter>();
        router.ResolveAsync(Arg.Any<string>(), Arg.Any<CloudEventEnvelope>(), Arg.Any<CancellationToken>())
            .Returns(TenantEventRouteResolution.Accepted(Route));
        IPubSubDeliveryAdmission admission = Substitute.For<IPubSubDeliveryAdmission>();
        admission.AdmitAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new PubSubDeliveryAdmissionResult(Route.TenantId, false, null));
        EventIngestionService service = new(
            router,
            scheduler,
            dedup,
            Substitute.For<ISearchIndexMaintenance>(),
            Substitute.For<IEventIngestionTelemetry>(),
            optionsMonitor,
            NullLogger<EventIngestionService>.Instance,
            admission);

        EventIngestionProcessResult result = await service.ProcessAsync(Envelope(), CancellationToken.None);

        result.Outcome.ShouldBe(EventIngestionOutcome.ScheduleFailed);
        result.Response.Reason.ShouldNotBeNull().ShouldContain("requires explicit workflow authority");
        probe.Pending().ShouldBeFalse();
        string expectedKey = EventStoreDedupKey.Build(Route.TenantId, Route.CaseId, "evt-1");
        dedup.ReservedKeys.ShouldBe([expectedKey]);
        dedup.ReleasedKeys.ShouldBe([expectedKey]);
        dedup.IsHeld(expectedKey).ShouldBeFalse();

        IngestionInput whitespaceAuthority = new()
        {
            TenantId = Route.TenantId,
            CaseId = Route.CaseId,
            SourceUri = "event://source",
            ContentType = "application/json",
            SourceType = SourceType.Event,
            IngestedBy = "eventstore",
            WorkflowAuthority = "   ",
        };
        await Should.ThrowAsync<UnauthorizedAccessException>(() =>
            scheduler.ScheduleAsync(expectedKey, whitespaceAuthority, CancellationToken.None));
        probe.Pending().ShouldBeFalse();
    }

    private sealed class ActiveTenantStatusAccessor : ITenantStatusAccessor
    {
        public Task<EventStoreTenantStatus?> GetStatusAsync(string tenantId, CancellationToken cancellationToken)
            => Task.FromResult<EventStoreTenantStatus?>(EventStoreTenantStatus.Active);
    }

    private sealed class StaticCaseCreationService : ICaseCreationService
    {
        public Task<string> CreateCaseAsync(string tenantId, string caseName, CancellationToken cancellationToken)
            => Task.FromResult("case-created-1");
    }

    private sealed class InMemoryAggregateCaseMappingStore : IAggregateCaseMappingStore
    {
        private readonly Dictionary<string, string> _cases = new(StringComparer.Ordinal);

        public Task<string?> GetCaseIdAsync(string tenantId, string aggregateType, CancellationToken cancellationToken)
            => Task.FromResult(_cases.TryGetValue($"{tenantId}:{aggregateType}", out string? caseId) ? caseId : null);

        public Task<long> GetAggregateCountAsync(string tenantId, CancellationToken cancellationToken)
            => Task.FromResult((long)_cases.Count);

        public Task<bool> TryAcquireCreationLockAsync(string tenantId, string aggregateType, TimeSpan leaseTtl, CancellationToken cancellationToken)
            => Task.FromResult(true);

        public Task ReleaseCreationLockAsync(string tenantId, string aggregateType, CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task<bool> TryStoreCaseIdAsync(string tenantId, string aggregateType, string caseId, CancellationToken cancellationToken)
            => Task.FromResult(_cases.TryAdd($"{tenantId}:{aggregateType}", caseId));

        public Task<long> DeleteCaseMappingsAsync(string tenantId, string caseId, CancellationToken cancellationToken)
            => Task.FromResult(0L);

        public Task DeleteAllTenantDataAsync(string tenantId, CancellationToken cancellationToken)
            => Task.CompletedTask;
    }

    private sealed class TrackingDedupStore : IPreflightDedupStore
    {
        private readonly HashSet<string> _held = new(StringComparer.Ordinal);

        public List<string> ReservedKeys { get; } = [];

        public List<string> ReleasedKeys { get; } = [];

        public bool IsHeld(string dedupKey) => _held.Contains(dedupKey);

        public Task<PreflightReservationResult> TryReserveAsync(string dedupKey, TimeSpan ttl, CancellationToken cancellationToken)
        {
            ReservedKeys.Add(dedupKey);
            return Task.FromResult(_held.Add(dedupKey) ? PreflightReservationResult.Reserved : PreflightReservationResult.Duplicate);
        }

        public Task ReleaseAsync(string dedupKey, CancellationToken cancellationToken)
        {
            ReleasedKeys.Add(dedupKey);
            _held.Remove(dedupKey);
            return Task.CompletedTask;
        }
    }

    private sealed class ReleaseFailureDedupStore : IPreflightDedupStore
    {
        private int _reserveAttempts;

        public Task<PreflightReservationResult> TryReserveAsync(
            string dedupKey,
            TimeSpan ttl,
            CancellationToken cancellationToken)
            => Task.FromResult(++_reserveAttempts == 1
                ? PreflightReservationResult.Reserved
                : PreflightReservationResult.FailOpen);

        public Task ReleaseAsync(string dedupKey, CancellationToken cancellationToken)
            => throw new TimeoutException("redis unavailable");
    }
}
