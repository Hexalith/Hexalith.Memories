// <copyright file="PubSubDeliveryAdmissionTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.EventStoreIntegration;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Tests.Authentication;
using Hexalith.Memories.ServiceDefaults.Security;

using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using NSubstitute;
using Shouldly;

using static Hexalith.Memories.Server.Tests.EventStoreIntegration.CommittedTenantAdmissionReaderTests;

[Collection(DaprTokenEnvironmentCollection.Name)]
public sealed class PubSubDeliveryAdmissionTests
{
    private const string Publisher = "eventstore";
    private const string PrivateId = "private-event-id";
    private const string ForeignTenant = "private-tenant-b";

    [Theory]
    [InlineData("missing-route", "DROP")]
    [InlineData("ambiguous-route", "DROP")]
    [InlineData("artifact-offline", "RETRY")]
    [InlineData("foreign-declaration", "DROP")]
    [InlineData("foreign-curated-payload", "DROP")]
    [InlineData("missing-curated-payload-tenant", "DROP")]
    [InlineData("duplicate-curated-payload-tenant", "DROP")]
    [InlineData("binary-foreign", "DROP")]
    [InlineData("duplicate-binary", "DROP")]
    [InlineData("native-foreign", "DROP")]
    [InlineData("publisher-unlisted", "RETRY")]
    [InlineData("revision-drift", "RETRY")]
    [InlineData("missing-grant", "RETRY")]
    [InlineData("inactive", "RETRY")]
    [InlineData("missing-proof", "RETRY")]
    public async Task BothDeliveryBranchesRefuseWithoutTenantEffects(string failure, string status)
    {
        using var root = new EventStoreWebAppFactory();
        root.EnrollChannel();
        IOperatorIdentityArtifactLookup artifacts = Artifact(failure);
        IAuthoritativeEventStreamReader source = Source(failure);
        ISearchIndexMaintenance index = Substitute.For<ISearchIndexMaintenance>();
        using var app = root.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAuthoritativeEventStreamReader>();
            services.RemoveAll<IOperatorIdentityArtifactLookup>();
            services.RemoveAll<ISearchIndexMaintenance>();
            services.AddSingleton(artifacts);
            services.AddSingleton(source);
            services.AddSingleton(index);
        }));

        string[] types = failure.Contains("curated-payload", StringComparison.Ordinal)
            ? ["SearchIndexEntryChanged", "SearchIndexEntryRemoved"]
            : ["MyApp.Claims.ClaimSubmittedV2", "SearchIndexEntryChanged"];
        foreach (string type in types)
        {
            using HttpClient client = app.CreateClient();
            client.DefaultRequestHeaders.Remove(DaprApplicationTokenMiddleware.DaprApiTokenHeader);
            client.DefaultRequestHeaders.Add(DaprApplicationTokenMiddleware.DaprApiTokenHeader, EventStoreWebAppFactory.ReceiverToken);
            string tenantDeclaration = failure == "foreign-declaration" ? $$""" "tenantid":"{{ForeignTenant}}", """ : string.Empty;
            string payloadTenant = failure switch
            {
                "foreign-curated-payload" => $$""" "tenantId":"{{ForeignTenant}}", """,
                "missing-curated-payload-tenant" => string.Empty,
                "duplicate-curated-payload-tenant" => $$""" "tenantId":"{{Tenant}}","tenantId":"{{Tenant}}", """,
                _ => $$""" "tenantId":"{{Tenant}}", """,
            };
            string data = failure == "native-foreign"
                ? $$""" {"metadata":{"tenantId":"{{ForeignTenant}}"},"payload":{} } """
                : $$""" { {{payloadTenant}}"id":"inner","source":"inner","type":"inner","data":{},"aggregateId":"curated-test","text":"curated text"} """;
            string envelope = $$"""
                {"id":"{{PrivateId}}","specversion":"1.0","source":"private-source","type":"{{type}}",{{tenantDeclaration}}"data":{{data}}}
                """;
            using var request = new HttpRequestMessage(HttpMethod.Post, "/events/ingest")
            {
                Content = new StringContent(envelope, Encoding.UTF8, "application/cloudevents+json"),
            };
            request.Headers.TryAddWithoutValidation("dapr-caller-app-id", "forged-app-id");
            if (failure == "binary-foreign")
            {
                request.Headers.TryAddWithoutValidation("ce-tenantid", ForeignTenant);
            }
            else if (failure == "duplicate-binary")
            {
                request.Headers.TryAddWithoutValidation("ce-tenantid", new[] { Tenant, Tenant });
            }

            using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            using JsonDocument document = JsonDocument.Parse(body);
            document.RootElement.GetProperty("status").GetString().ShouldBe(status);
            body.ShouldNotContain(PrivateId);
            body.ShouldNotContain(ForeignTenant);
            body.ShouldNotContain(EventStoreWebAppFactory.ReceiverToken);
        }

        root.Router.ReceivedCalls().ShouldBeEmpty();
        root.CaseCreator.ReceivedCalls().ShouldBeEmpty();
        root.PreflightDedup.ReceivedCalls().ShouldBeEmpty();
        root.Scheduler.ReceivedCalls().ShouldBeEmpty();
        root.Telemetry.ReceivedCalls().ShouldBeEmpty();
        index.ReceivedCalls().ShouldBeEmpty();
        string[] logs = root.EventStoreLogs.EventStoreCaptures.Where(entry => entry.EventId == 9129)
            .Select(entry => entry.Message).ToArray();
        logs.Length.ShouldBe(types.Length);
        foreach (string log in logs)
        {
            log.ShouldNotContain(PrivateId);
            log.ShouldNotContain(ForeignTenant);
            log.ShouldNotContain(Tenant);
            log.ShouldNotContain(EventStoreWebAppFactory.ReceiverToken);
        }
    }

    [Theory]
    [InlineData(false, HttpStatusCode.NotFound)]
    [InlineData(true, HttpStatusCode.Unauthorized)]
    public async Task CallbackRequiresEnrollmentAndPositiveTokenVerification(bool enrolled, HttpStatusCode expected)
    {
        using var factory = new EventStoreWebAppFactory();
        if (enrolled)
        {
            factory.EnrollChannel();
        }

        using HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Clear();
        using HttpResponseMessage response = await client.PostAsJsonAsync("/events/ingest", new { ignored = "anything" });
        response.StatusCode.ShouldBe(expected);
        factory.Router.ReceivedCalls().ShouldBeEmpty();
    }

    private static IOperatorIdentityArtifactLookup Artifact(string failure)
    {
        var artifacts = Substitute.For<IOperatorIdentityArtifactLookup>();
        var channel = new PubSubChannelRouteKey("pubsub", "memories-events", Publisher);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var route = new PubSubCandidateRouteResolution(channel, Tenant, 3, now, now.AddMinutes(10), 60, now);
        var workload = new WorkloadIdentityResolution(
            Publisher, "system:publisher", false, new HashSet<OperatorLifecycleOperation>(),
            failure == "revision-drift" ? 4 : 3, now, now.AddMinutes(10), 60, now);
        artifacts.ResolvePubSubCandidateRouteAsync(
            channel.SubscribingComponent, channel.Topic, Publisher, Arg.Any<CancellationToken>())
            .Returns(failure switch
            {
                "missing-route" => OperatorArtifactLookupResult<PubSubCandidateRouteResolution>.Failure(OperatorArtifactDiagnosticCode.UnknownChannelRoute, "withheld"),
                "ambiguous-route" => OperatorArtifactLookupResult<PubSubCandidateRouteResolution>.Failure(OperatorArtifactDiagnosticCode.AmbiguousMapping, "withheld"),
                "artifact-offline" => OperatorArtifactLookupResult<PubSubCandidateRouteResolution>.Failure(OperatorArtifactDiagnosticCode.ArtifactUnavailable, "withheld"),
                _ => OperatorArtifactLookupResult<PubSubCandidateRouteResolution>.Success(route),
            });
        artifacts.ResolveWorkloadAsync(Publisher, Arg.Any<CancellationToken>()).Returns(
            failure == "publisher-unlisted"
                ? OperatorArtifactLookupResult<WorkloadIdentityResolution>.Failure(OperatorArtifactDiagnosticCode.UnknownIdentity, "withheld")
                : OperatorArtifactLookupResult<WorkloadIdentityResolution>.Success(workload));
        return artifacts;
    }

    private static IAuthoritativeEventStreamReader Source(string failure)
    {
        var source = Substitute.For<IAuthoritativeEventStreamReader>();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        AuthoritativeEventStream stream = StreamAt(
            now,
            Registration(failure == "missing-grant" ? [] : [Publisher]) with { RegisteredAt = now.AddSeconds(-10) },
            Status(failure == "inactive" ? TenantStatus.Provisioning : TenantStatus.Active) with { UpdatedAt = now.AddSeconds(-5) });
        if (failure == "missing-proof")
        {
            stream = stream with { NativeProof = null };
        }

        source.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>())
            .Returns(new AuthoritativeStreamReadResult(stream, null));
        return source;
    }
}
