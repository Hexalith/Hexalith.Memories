namespace Hexalith.Memories.Server.Tests.Hosting;

using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Results;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Hosting;
using Hexalith.Memories.Server.Tenants;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using NSubstitute;
using Shouldly;

/// <summary>Executes the actual Memories SDK registration with configured target and independent per-domain authority.</summary>
public sealed class MemoriesGatewayCompositionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfiguredAndLegacyPrefixesRetainWorkloadAndSidecarCredentials(bool legacy)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:JwtBearer:Issuer"] = "synthetic-issuer",
            ["Authentication:JwtBearer:Audience"] = "synthetic-gateway",
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
            ["Authentication:JwtBearer:SigningKey"] = "synthetic-signing-key-with-at-least-32-bytes",
            [(legacy ? "EventStoreIntegration" : "EventStore") + ":CommandGateway:BaseAddress"] = "http://configured.invalid/target",
            ["EventStore:CommandGateway:AppId"] = "owned-gateway",
            ["EventStore:CommandGateway:Audience"] = "owned-audience",
            ["DAPR_API_TOKEN"] = "owned-sidecar-token",
        });
        builder.AddMemoriesEventStoreGateway();
        var capture = new MemoriesGatewayCapturingHandler();
        builder.Services.AddHttpClient<IEventStoreGatewayClient, EventStoreGatewayClient>().ConfigurePrimaryHttpMessageHandler(() => capture);
        await using ServiceProvider services = builder.Services.BuildServiceProvider();
        IEventStoreGatewayClient client = services.GetRequiredService<IEventStoreGatewayClient>();
#if HEXALITH_EVENTSTORE_MULTI_DOMAIN_WORKLOAD
        string[] domains = [MemoriesDomain.Tenants, MemoriesDomain.Cases, MemoriesDomain.MemoryUnits];
#else
        string[] domains = [MemoriesDomain.Tenants];
#endif
        foreach (string domain in domains)
        {
            _ = await client.SubmitCommandAsync(new SubmitCommandRequest("message", "tenant-a", domain, "unit", "Command",
                JsonSerializer.SerializeToElement(new { })), TestContext.Current.CancellationToken);
            capture.Address.ShouldBe("http://configured.invalid/target/api/v1/commands/workload");
            capture.AppId.ShouldBe("owned-gateway");
            capture.SidecarToken.ShouldBe("owned-sidecar-token");
            capture.Authorization.ShouldBeNull();
            var assertion = new JsonWebToken(capture.Assertion!);
            assertion.Audiences.ShouldBe(["owned-audience"]);
            assertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.CallerClaimType).Value.ShouldBe("memories");
            assertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType).Value.ShouldBe(domain);
            assertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType).Value.ShouldBe("tenant-a");
        }
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task LegacyInvocationRootSelectsOneSdkRoutingModeAndRejectsConflictingTarget(bool explicitTarget, bool conflict)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:JwtBearer:Issuer"] = "synthetic-issuer",
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
            ["Authentication:JwtBearer:SigningKey"] = "synthetic-signing-key-with-at-least-32-bytes",
            ["EventStoreIntegration:CommandGateway:BaseAddress"] = "http://sidecar.invalid/proxy/v1.0/invoke/owned-gateway/method/",
            ["EventStoreIntegration:CommandGateway:AppId"] = explicitTarget ? conflict ? "other-gateway" : "owned-gateway" : null,
            ["EventStoreIntegration:CommandGateway:Audience"] = "owned-audience", ["DAPR_API_TOKEN"] = "owned-sidecar-token",
        });
        if (conflict)
        {
            Should.Throw<InvalidOperationException>(() => builder.AddMemoriesEventStoreGateway()).Message.ShouldContain("conflicts");
            return;
        }
        builder.AddMemoriesEventStoreGateway();
        var capture = new MemoriesGatewayCapturingHandler();
        builder.Services.AddHttpClient<IEventStoreGatewayClient, EventStoreGatewayClient>().ConfigurePrimaryHttpMessageHandler(() => capture);
        await using ServiceProvider services = builder.Services.BuildServiceProvider();
        _ = await services.GetRequiredService<IEventStoreGatewayClient>().SubmitCommandAsync(new SubmitCommandRequest("message", "tenant-a", MemoriesDomain.Tenants,
            "unit", "Command", JsonSerializer.SerializeToElement(new { })), TestContext.Current.CancellationToken);
        capture.Address.ShouldBe("http://sidecar.invalid/proxy/api/v1/commands/workload");
        capture.AppId.ShouldBe("owned-gateway");
        new JsonWebToken(capture.Assertion!).Audiences.ShouldBe(["owned-audience"]);
    }

    [Fact]
    public async Task DefaultDaprRoutingUsesSidecarRootWithSdkOwnedTargetHeader()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:JwtBearer:Issuer"] = "synthetic-issuer",
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
            ["Authentication:JwtBearer:SigningKey"] = "synthetic-signing-key-with-at-least-32-bytes",
            ["EventStore:CommandGateway:AppId"] = "owned-gateway", ["DAPR_API_TOKEN"] = "owned-sidecar-token",
        });
        builder.AddMemoriesEventStoreGateway();
        var capture = new MemoriesGatewayCapturingHandler();
        builder.Services.AddHttpClient<IEventStoreGatewayClient, EventStoreGatewayClient>().ConfigurePrimaryHttpMessageHandler(() => capture);
        await using ServiceProvider services = builder.Services.BuildServiceProvider();
        _ = await services.GetRequiredService<IEventStoreGatewayClient>().SubmitCommandAsync(new SubmitCommandRequest("message", "tenant-a", MemoriesDomain.Tenants,
            "unit", "Command", JsonSerializer.SerializeToElement(new { })), TestContext.Current.CancellationToken);
        new Uri(capture.Address!).AbsolutePath.ShouldBe("/api/v1/commands/workload");
        capture.AppId.ShouldBe("owned-gateway");
        capture.SidecarToken.ShouldBe("owned-sidecar-token");
    }

#if HEXALITH_EVENTSTORE_MULTI_DOMAIN_WORKLOAD
    [Fact]
    public async Task ActualCommandStoreRejectsMissingPrincipalProofBeforeHttp()
    {
        var gateway = NSubstitute.Substitute.For<IEventStoreGatewayClient>();
        var store = new EventStoreMemoriesCommandStore(gateway);
        await Should.ThrowAsync<InvalidOperationException>(() => store.AcceptAsync("tenant-a",
            new RegisterTenantCommand("tenant-a", "Synthetic", DateTimeOffset.UtcNow), "actor", TestContext.Current.CancellationToken));
        NSubstitute.SubstituteExtensions.ReceivedCalls(gateway).ShouldBeEmpty();
    }

    [Fact]
    public async Task ActualCommandStoreSignsActorSourceAndExactCommandForEveryDomain()
    {
        using RSA rsa = RSA.Create(2048);
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:JwtBearer:Issuer"] = "synthetic-issuer",
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
            ["Authentication:JwtBearer:SigningKey"] = "synthetic-signing-key-with-at-least-32-bytes",
            ["Authentication:WorkloadIssuer:Workload"] = "memories",
            ["EventStore:CommandGateway:BaseAddress"] = "http://configured.invalid/target/",
            ["EventStore:CommandGateway:BoundCommand:PrivateKeyPkcs8Base64"] = Convert.ToBase64String(rsa.ExportPkcs8PrivateKey()),
            ["DAPR_API_TOKEN"] = "owned-sidecar-token",
        });
        builder.AddMemoriesEventStoreGateway();
        var capture = new MemoriesGatewayCapturingHandler();
        builder.Services.AddHttpClient<IEventStoreGatewayClient, EventStoreGatewayClient>().ConfigurePrimaryHttpMessageHandler(() => capture);
        await using ServiceProvider services = builder.Services.BuildServiceProvider();
        var store = new EventStoreMemoriesCommandStore(services.GetRequiredService<IEventStoreGatewayClient>(),
            services.GetRequiredService<IEventStoreGatewayBoundCommandProofSource>());
        await AssertCommand(new RegisterTenantCommand("tenant-a", "Synthetic", DateTimeOffset.UtcNow), MemoriesDomain.Tenants);
        await AssertCommand(new CreateCaseCommand("tenant-a", "case", "Synthetic", null, DateTimeOffset.UtcNow), MemoriesDomain.Cases);
        await AssertCommand(new DeleteMemoryUnitCommand("tenant-a", "case", "unit", [], DateTimeOffset.UtcNow), MemoriesDomain.MemoryUnits);
        AcceptMemoryUnitIngestionCommand acceptCommand = new(
            "tenant-a",
            "case",
            "unit-ing",
            "ingest-file",
            "tok-bound",
            "file:///bound.txt",
            Hexalith.Memories.Contracts.V1.SourceType.File,
            "text/plain",
            "user-a",
            new string('a', 64),
            12,
            "cause-1",
            "corr-1",
            new string('e', 64));
        await AssertCommand(acceptCommand, MemoriesDomain.MemoryUnits);

        // Also exercise AcceptIdempotentAsync through the real EventStoreGatewayClient + BoundWorkloadCommandProof.Verify + aggregate pure handler.
        CommandAcceptanceResult boundAccepted = await store.AcceptIdempotentAsync(
            "tenant-a",
            acceptCommand,
            "actor-a",
            "ing-0123456789abcdef0123456789abcdef",
            "v1ing-0123456789abcdef0123456789abcdef",
            TestContext.Current.CancellationToken);
        boundAccepted.Outcome.ShouldBe(CommandAcceptanceOutcome.Accepted);
        boundAccepted.OperationId.ShouldBe("ing-0123456789abcdef0123456789abcdef");
        BoundWorkloadCommandRequest verifiedBound = JsonSerializer.Deserialize<BoundWorkloadCommandRequest>(capture.Body!, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        verifiedBound.Command.MessageId.ShouldBe("ing-0123456789abcdef0123456789abcdef");
        verifiedBound.Command.IdempotencyKey.ShouldBe("v1ing-0123456789abcdef0123456789abcdef");
        verifiedBound.Command.Domain.ShouldBe(MemoriesDomain.MemoryUnits);
        verifiedBound.Command.AggregateId.ShouldBe("unit-ing");
        string verifyPubKey = Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo());
        BoundWorkloadCommandProof.Verify(verifiedBound, capture.CommandProof, "memories", verifyPubKey, DateTimeOffset.UtcNow).ShouldBeTrue();
        AcceptMemoryUnitIngestionCommand deserializedCommand = verifiedBound.Command.Payload.Deserialize<AcceptMemoryUnitIngestionCommand>(JsonSerializerOptions.Web)!;
        Hexalith.Memories.EventStore.Domain.Aggregates.MemoryUnitAggregate.Handle(deserializedCommand, state: null)
            .IsSuccess.ShouldBeTrue();

        async Task AssertCommand<T>(T command, string domain) where T : IMemoriesCommandContract
        {
            (await store.AcceptAsync("tenant-a", command, "actor-a", TestContext.Current.CancellationToken)).ShouldBe("correlation");
            capture.Address.ShouldBe("http://configured.invalid/target/api/v1/commands/bound/workload");
            capture.Authorization.ShouldBeNull();
            capture.SidecarToken.ShouldBe("owned-sidecar-token");
            BoundWorkloadCommandRequest bound = JsonSerializer.Deserialize<BoundWorkloadCommandRequest>(capture.Body!, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            bound.PrincipalId.ShouldBe("actor-a");
            bound.Command.Extensions.ShouldNotBeNull()["actorId"].ShouldBe("actor-a");
            bound.Command.Extensions["source"].ShouldBe("Hexalith.Memories.Server");
            string publicKey = Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo());
            BoundWorkloadCommandProof.Verify(bound, capture.CommandProof, "memories", publicKey, DateTimeOffset.UtcNow).ShouldBeTrue();
            BoundWorkloadCommandProof.Verify(bound with { PrincipalId = "other" }, capture.CommandProof, "memories", publicKey, DateTimeOffset.UtcNow).ShouldBeFalse();
            BoundWorkloadCommandProof.Verify(bound with { Command = bound.Command with { Domain = "other" } }, capture.CommandProof, "memories", publicKey, DateTimeOffset.UtcNow).ShouldBeFalse();
            BoundWorkloadCommandProof.Verify(bound, capture.CommandProof + "x", "memories", publicKey, DateTimeOffset.UtcNow).ShouldBeFalse();
            var assertion = new JsonWebToken(capture.Assertion!);
            assertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType).Value.ShouldBe(domain);
            assertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType).Value.ShouldBe("tenant-a");
        }
    }

    [Theory]
    [InlineData("committed")]
    [InlineData("explicit-noop")]
    [InlineData("unmarked-omission")]
    [InlineData("in-flight")]
    [InlineData("publish-failed")]
    [InlineData("gateway-unavailable")]
    [InlineData("gateway-transport-failed")]
    [InlineData("gateway-forbidden")]
    [InlineData("wrong-message")]
    [InlineData("wrong-correlation")]
    [InlineData("wrong-correlation-with-omission")]
    [InlineData("wrong-tenant")]
    [InlineData("wrong-operator")]
    [InlineData("wrong-fingerprint")]
    [InlineData("wrong-revision")]
    [InlineData("wrong-attempt")]
    [InlineData("wrong-status")]
    [InlineData("missing-status")]
    public async Task CommitTenantLifecycleAsync_RequiresExactStructuredGatewayReceipt(string scenario)
    {
        const string tenant = "tenant-a";
        const string actor = "system:provision-operator";
        const string attempt = "provision-tenant-a-1";
        string identityFingerprint = new('A', 64);
        using RSA rsa = RSA.Create(2048);
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:JwtBearer:Issuer"] = "synthetic-issuer",
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
            ["Authentication:JwtBearer:SigningKey"] = "synthetic-signing-key-with-at-least-32-bytes",
            ["Authentication:WorkloadIssuer:Workload"] = "memories",
            ["EventStore:CommandGateway:BaseAddress"] = "http://configured.invalid/target/",
            ["EventStore:CommandGateway:AppId"] = "owned-gateway",
            ["EventStore:CommandGateway:Audience"] = "owned-audience",
            ["EventStore:CommandGateway:BoundCommand:PrivateKeyPkcs8Base64"] = Convert.ToBase64String(rsa.ExportPkcs8PrivateKey()),
        });
        builder.AddMemoriesEventStoreGateway();
        builder.Services.AddSingleton<IMemoriesCommandStore, EventStoreMemoriesCommandStore>();
        var handler = new MemoriesGatewayCapturingHandler();
        builder.Services.AddHttpClient<IEventStoreGatewayClient, EventStoreGatewayClient>()
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        await using ServiceProvider services = builder.Services.BuildServiceProvider();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var command = new RegisterTenantCommand(tenant, "Synthetic", now)
        {
            InitiatingPrincipal = actor,
            InitiatingIdentityFingerprint = identityFingerprint,
            OperatorArtifactRevision = 42,
            ProvisioningAttemptId = attempt,
        };
        var expected = new TenantProvisioningReceipt(tenant, actor, 42, attempt, TenantStatus.Provisioning, "Synthetic", now, false)
        {
            InitiatingIdentityFingerprint = identityFingerprint,
        };
        handler.CustomResponse = _ =>
        {
            BoundWorkloadCommandRequest request = JsonSerializer.Deserialize<BoundWorkloadCommandRequest>(
                handler.Body!, JsonSerializerOptions.Web)!;
            request.PrincipalId.ShouldBe(actor);
            request.Command.Tenant.ShouldBe(tenant);
            if (scenario == "gateway-transport-failed")
            {
                throw new HttpRequestException("Connection to the synthetic gateway failed.");
            }

            if (scenario is "gateway-unavailable" or "gateway-forbidden")
            {
                return new HttpResponseMessage(scenario == "gateway-unavailable" ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.Forbidden);
            }

            string messageId = request.Command.MessageId!;
            TenantProvisioningReceipt receipt = scenario switch
            {
                "wrong-tenant" => expected with { TenantId = "other-tenant" },
                "wrong-operator" => expected with { InitiatingPrincipal = "system:other" },
                "wrong-fingerprint" => expected with { InitiatingIdentityFingerprint = new string('B', 64) },
                "wrong-revision" => expected with { OperatorArtifactRevision = 43 },
                "wrong-attempt" => expected with { ProvisioningAttemptId = "other-run" },
                "wrong-status" => expected with { Status = TenantStatus.Active },
                _ => expected,
            };
            JsonElement? payload = scenario switch
            {
                "explicit-noop" => JsonSerializer.SerializeToElement(false),
                "unmarked-omission" or "in-flight" or "publish-failed" or "wrong-correlation-with-omission" => null,
                "missing-status" => JsonSerializer.SerializeToElement(new
                {
                    receipt.TenantId,
                    receipt.InitiatingPrincipal,
                    receipt.OperatorArtifactRevision,
                    receipt.ProvisioningAttemptId,
                    receipt.DisplayName,
                    receipt.RegisteredAt,
                }, JsonSerializerOptions.Web),
                _ => JsonSerializer.SerializeToElement(receipt, JsonSerializerOptions.Web),
            };
            return new HttpResponseMessage(HttpStatusCode.Accepted)
            {
                Content = JsonContent.Create(new SubmitCommandResponse(
                    scenario is "wrong-correlation" or "wrong-correlation-with-omission" ? "wrong" : messageId,
                    payload,
                    scenario == "wrong-message" ? "wrong" : messageId)
                {
                    ResultPayloadOmissionReason = scenario switch
                    {
                        "in-flight" => ResultPayloadOmissionReason.InFlight,
                        "publish-failed" => ResultPayloadOmissionReason.PublishFailed,
                        _ => null,
                    },
                }),
            };
        };

        IMemoriesCommandStore store = services.GetRequiredService<IMemoriesCommandStore>();
        if (scenario is "wrong-message" or "gateway-forbidden")
        {
            await Should.ThrowAsync<EventStoreGatewayException>(() =>
                store.CommitTenantLifecycleAsync(tenant, command, actor, TestContext.Current.CancellationToken));
        }
        else if (scenario is "unmarked-omission" or "in-flight" or "publish-failed" or "gateway-unavailable" or "gateway-transport-failed")
        {
            await Should.ThrowAsync<TenantProvisioningProjectionException>(() =>
                store.CommitTenantLifecycleAsync(tenant, command, actor, TestContext.Current.CancellationToken));
        }
        else
        {
            TenantProvisioningReceipt? result = await store.CommitTenantLifecycleAsync(
                tenant, command, actor, TestContext.Current.CancellationToken);
            result.ShouldBe(scenario == "committed" ? expected : null);
        }

        handler.CallCount.ShouldBe(1);
    }

    [Fact]
    public async Task AcceptIdempotentAsync_ClassifiesInFlightRejectionsConflictsTimeoutsAndStatusReconciliation()
    {
        IEventStoreGatewayClient gateway = NSubstitute.Substitute.For<IEventStoreGatewayClient>();
        IEventStoreGatewayClient statusClient = NSubstitute.Substitute.For<IEventStoreGatewayClient>();
        IEventStoreGatewayBoundCommandProofSource proofs = NSubstitute.Substitute.For<IEventStoreGatewayBoundCommandProofSource>();
        BoundWorkloadCommandRequest? capturedBound = null;
        proofs.IssueAsync(NSubstitute.Arg.Do<BoundWorkloadCommandRequest>(b => capturedBound = b), NSubstitute.Arg.Any<CancellationToken>())
            .Returns("signed-proof");
        var store = new EventStoreMemoriesCommandStore(gateway, proofs, statusClient);
        AcceptMemoryUnitIngestionCommand command = new(
            "tenant-a", "case-1", "mu-1", "ingest-file", "tok-1",
            "file:///doc.txt", Hexalith.Memories.Contracts.V1.SourceType.File, "text/plain", "user-1", new string('a', 64), 10, null, null);
        CancellationToken ct = TestContext.Current.CancellationToken;

        // 0. Normal non-InFlight Accepted response + outbound BoundWorkloadCommandRequest inspection.
        gateway.SubmitBoundWorkloadCommandAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), "signed-proof", ct)
            .Returns(new SubmitCommandResponse("corr-0", MessageId: "ing-0"));
        CommandAcceptanceResult directAccepted = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-0", "v1ing-0", ct);
        directAccepted.Outcome.ShouldBe(CommandAcceptanceOutcome.Accepted);
        directAccepted.OperationId.ShouldBe("ing-0");
        capturedBound.ShouldNotBeNull();
        capturedBound.PrincipalId.ShouldBe("actor-1");
        capturedBound.Command.MessageId.ShouldBe("ing-0");
        capturedBound.Command.CorrelationId.ShouldBe("ing-0");
        capturedBound.Command.IdempotencyKey.ShouldBe("v1ing-0");
        capturedBound.Command.Domain.ShouldBe(MemoriesDomain.MemoryUnits);
        capturedBound.Command.AggregateId.ShouldBe("mu-1");
        capturedBound.Command.Extensions.ShouldNotBeNull()["actorId"].ShouldBe("actor-1");
        capturedBound.Command.Extensions["source"].ShouldBe("Hexalith.Memories.Server");

        // 1. ResultPayloadOmissionReason.InFlight with pending status -> Uncertain (NEVER Accepted!).
        gateway.SubmitBoundWorkloadCommandAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), "signed-proof", ct)
            .Returns(new SubmitCommandResponse("corr-1", MessageId: "ing-1") { ResultPayloadOmissionReason = ResultPayloadOmissionReason.InFlight });
        statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-1", ct)
            .Returns(new CommandStatusQueryResponse("corr-1", nameof(CommandStatus.Processing), (int)CommandStatus.Processing, MessageId: "ing-1")
            { Domain = MemoriesDomain.MemoryUnits, AggregateId = "mu-1" });
        CommandAcceptanceResult inFlightUncertain = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct);
        inFlightUncertain.Outcome.ShouldBe(CommandAcceptanceOutcome.Uncertain);

        // 2. ResultPayloadOmissionReason.InFlight reconciled via EventsStored, EventsPublished, and Completed -> Accepted!
        foreach (CommandStatus acceptedStatus in new[] { CommandStatus.EventsStored, CommandStatus.EventsPublished, CommandStatus.Completed })
        {
            statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-1", ct)
                .Returns(new CommandStatusQueryResponse("corr-1", acceptedStatus.ToString(), (int)acceptedStatus, MessageId: "ing-1")
                { Domain = MemoriesDomain.MemoryUnits, AggregateId = "mu-1", TenantId = "tenant-a" });
            CommandAcceptanceResult inFlightConfirmed = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct);
            inFlightConfirmed.Outcome.ShouldBe(CommandAcceptanceOutcome.Accepted);
            inFlightConfirmed.OperationId.ShouldBe("ing-1");
        }

        // 2b. Reconciled status with mismatched Domain or AggregateId fails closed to Uncertain.
        statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-1", ct)
            .Returns(new CommandStatusQueryResponse("corr-1", nameof(CommandStatus.Completed), (int)CommandStatus.Completed, MessageId: "ing-1")
            { Domain = MemoriesDomain.Cases, AggregateId = "mu-1" });
        (await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct))
            .Outcome.ShouldBe(CommandAcceptanceOutcome.Uncertain);

        statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-1", ct)
            .Returns(new CommandStatusQueryResponse("corr-1", nameof(CommandStatus.Completed), (int)CommandStatus.Completed, MessageId: "ing-1")
            { Domain = MemoriesDomain.MemoryUnits, AggregateId = "mu-wrong" });
        (await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct))
            .Outcome.ShouldBe(CommandAcceptanceOutcome.Uncertain);

        // 2c. InFlight when statusClient throws InvalidOperationException or ArgumentException -> Uncertain (never leaks).
        foreach (Exception statusEx in new Exception[] { new InvalidOperationException("bad credentials"), new ArgumentException("bad tenant") })
        {
            statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-1", ct)
                .Returns(Task.FromException<CommandStatusQueryResponse?>(statusEx));
            CommandAcceptanceResult uncertain = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct);
            uncertain.Outcome.ShouldBe(CommandAcceptanceOutcome.Uncertain);
        }

        // 2d. InFlight reconciled via IsRejected or terminal non-retryable CommandStatus.Rejected (FailureReason) -> Rejected.
        statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-1", ct)
            .Returns(new CommandStatusQueryResponse("corr-1", nameof(CommandStatus.Rejected), (int)CommandStatus.Rejected, RejectionEventType: "MemoryUnitIngestionConflictRejectionEvent", MessageId: "ing-1"));
        CommandAcceptanceResult reconciledDomainRejected = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct);
        reconciledDomainRejected.Outcome.ShouldBe(CommandAcceptanceOutcome.Rejected);
        reconciledDomainRejected.IsConflict.ShouldBeFalse();
        reconciledDomainRejected.ReasonCode.ShouldBe("MemoryUnitIngestionConflictRejectionEvent");

        statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-1", ct)
            .Returns(new CommandStatusQueryResponse("corr-1", nameof(CommandStatus.Rejected), (int)CommandStatus.Rejected, MessageId: "ing-1")
            { FailureReason = "actor-validation-failed", Retryable = false });
        CommandAcceptanceResult reconciledInfraRejected = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct);
        reconciledInfraRejected.Outcome.ShouldBe(CommandAcceptanceOutcome.Rejected);
        reconciledInfraRejected.ReasonCode.ShouldBe("actor-validation-failed");

        // 2e. ResultPayloadOmissionReason.PublishFailed is NEVER Accepted; PublishFailed with RejectionEventType -> Rejected, otherwise Uncertain.
        gateway.SubmitBoundWorkloadCommandAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), "signed-proof", ct)
            .Returns(new SubmitCommandResponse("corr-pf", MessageId: "ing-pf") { ResultPayloadOmissionReason = ResultPayloadOmissionReason.PublishFailed });
        statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-pf", ct)
            .Returns(new CommandStatusQueryResponse("corr-pf", nameof(CommandStatus.PublishFailed), (int)CommandStatus.PublishFailed, MessageId: "ing-pf"));
        CommandAcceptanceResult publishFailedUncertain = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-pf", "v1ing-pf", ct);
        publishFailedUncertain.Outcome.ShouldBe(CommandAcceptanceOutcome.Uncertain);
        publishFailedUncertain.ReasonCode.ShouldBe("command-publish-failed");

        statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-pf", ct)
            .Returns(new CommandStatusQueryResponse("corr-pf", nameof(CommandStatus.PublishFailed), (int)CommandStatus.PublishFailed, RejectionEventType: "MemoryUnitIngestionConflictRejectionEvent", MessageId: "ing-pf"));
        CommandAcceptanceResult publishFailedRejected = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-pf", "v1ing-pf", ct);
        publishFailedRejected.Outcome.ShouldBe(CommandAcceptanceOutcome.Rejected);
        publishFailedRejected.ReasonCode.ShouldBe("MemoryUnitIngestionConflictRejectionEvent");

        // 3. 400 / 401 / 403 / 404 / 422 -> Rejected(isConflict: false).
        foreach (int status in new[] { 400, 401, 403, 404, 422 })
        {
            gateway.SubmitBoundWorkloadCommandAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), "signed-proof", ct)
                .Returns(Task.FromException<SubmitCommandResponse>(new EventStoreGatewayException(status, $"HTTP {status}")));
            CommandAcceptanceResult rejected = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct);
            rejected.Outcome.ShouldBe(CommandAcceptanceOutcome.Rejected);
            rejected.IsConflict.ShouldBeFalse();
        }

        // 4. Non-retryable 409 -> Rejected(isConflict: true).
        gateway.SubmitBoundWorkloadCommandAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), "signed-proof", ct)
            .Returns(Task.FromException<SubmitCommandResponse>(new EventStoreGatewayException(409, "Conflict", reasonCode: "idempotency-conflict", retryable: false)));
        CommandAcceptanceResult conflict = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct);
        conflict.Outcome.ShouldBe(CommandAcceptanceOutcome.Rejected);
        conflict.IsConflict.ShouldBeTrue();

        // 5. Tokenized retryable 409 and 5xx NEVER query payload-independent messageId status (prevents false acceptance of conflicting payload).
        statusClient.ClearReceivedCalls();
        statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-tok-fail", ct)
            .Returns(new CommandStatusQueryResponse("corr-x", nameof(CommandStatus.Completed), (int)CommandStatus.Completed, MessageId: "ing-tok-fail"));
        gateway.SubmitBoundWorkloadCommandAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), "signed-proof", ct)
            .Returns(Task.FromException<SubmitCommandResponse>(new EventStoreGatewayException(409, "Conflict", reasonCode: "idempotency_outcome_unknown", retryAfter: "7", retryable: true)));
        CommandAcceptanceResult tokenized409 = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-tok-fail", "v1ing-1", ct);
        tokenized409.Outcome.ShouldBe(CommandAcceptanceOutcome.Uncertain);
        tokenized409.RetryAfterSeconds.ShouldBe(7);

        string httpDateRetryAfter = DateTimeOffset.UtcNow.AddSeconds(15).ToString("R");
        gateway.SubmitBoundWorkloadCommandAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), "signed-proof", ct)
            .Returns(Task.FromException<SubmitCommandResponse>(new EventStoreGatewayException(503, "Service Unavailable", retryAfter: httpDateRetryAfter, retryable: true)));
        CommandAcceptanceResult tokenized503 = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-tok-fail", "v1ing-1", ct);
        tokenized503.Outcome.ShouldBe(CommandAcceptanceOutcome.Uncertain);
        tokenized503.RetryAfterSeconds.ShouldNotBeNull();
        tokenized503.RetryAfterSeconds!.Value.ShouldBeGreaterThanOrEqualTo(1);
        await statusClient.DidNotReceive().GetWorkloadCommandStatusAsync("tenant-a", "ing-tok-fail", ct);

        // 5b. Non-retryable 503 (idempotency_admission_corrupt / idempotency_key_collision) -> Rejected(isConflict: false), never reconciles or advises retry.
        foreach (string fatalCode in new[] { "idempotency_admission_corrupt", "idempotency_key_collision" })
        {
            gateway.SubmitBoundWorkloadCommandAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), "signed-proof", ct)
                .Returns(Task.FromException<SubmitCommandResponse>(new EventStoreGatewayException(503, "Admission Corrupt", reasonCode: fatalCode, retryable: false)));
            CommandAcceptanceResult fatal = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-fatal", null, ct);
            fatal.Outcome.ShouldBe(CommandAcceptanceOutcome.Rejected);
            fatal.IsConflict.ShouldBeFalse();
            fatal.ReasonCode.ShouldBe(fatalCode);
            fatal.RetryAfterSeconds.ShouldBeNull();
        }

        // 6. Tokenless (fresh per-attempt ULID, idempotencyKey: null) retryable 409 CAN reconcile via status lookup.
        gateway.SubmitBoundWorkloadCommandAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), "signed-proof", ct)
            .Returns(Task.FromException<SubmitCommandResponse>(new EventStoreGatewayException(
                409,
                "Concurrency Conflict",
                type: "https://hexalith.io/problems/concurrency-conflict",
                retryAfter: "1")));
        statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-tokenless-1", ct)
            .Returns(new CommandStatusQueryResponse("corr-t", nameof(CommandStatus.Rejected), (int)CommandStatus.Rejected, RejectionEventType: "MemoryUnitIngestionConflictRejectionEvent", MessageId: "ing-tokenless-1"));
        CommandAcceptanceResult reconciledTokenless = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-tokenless-1", null, ct);
        reconciledTokenless.Outcome.ShouldBe(CommandAcceptanceOutcome.Rejected);
        reconciledTokenless.IsConflict.ShouldBeFalse();
        reconciledTokenless.ReasonCode.ShouldBe("MemoryUnitIngestionConflictRejectionEvent");

        // 7. Tokenized ConcurrencyConflictException 409 (type ends with /concurrency-conflict, Retry-After: 1) -> Uncertain with RetryAfter=1.
        CommandAcceptanceResult concurrencyUncertain = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct);
        concurrencyUncertain.Outcome.ShouldBe(CommandAcceptanceOutcome.Uncertain);
        concurrencyUncertain.RetryAfterSeconds.ShouldBe(1);

        // 8. HttpRequestException, TimeoutException, internal-timeout OCE -> Uncertain; caller-canceled OCE -> propagates!
        gateway.SubmitBoundWorkloadCommandAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), "signed-proof", ct)
            .Returns(Task.FromException<SubmitCommandResponse>(new HttpRequestException("connection refused")));
        CommandAcceptanceResult unreachable = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct);
        unreachable.Outcome.ShouldBe(CommandAcceptanceOutcome.Uncertain);
        unreachable.ReasonCode.ShouldBe("gateway-unreachable");

        gateway.SubmitBoundWorkloadCommandAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), "signed-proof", ct)
            .Returns(Task.FromException<SubmitCommandResponse>(new TimeoutException("gateway timeout")));
        CommandAcceptanceResult timedOut = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct);
        timedOut.Outcome.ShouldBe(CommandAcceptanceOutcome.Uncertain);
        timedOut.ReasonCode.ShouldBe("gateway-timeout");

        gateway.SubmitBoundWorkloadCommandAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), "signed-proof", ct)
            .Returns(Task.FromException<SubmitCommandResponse>(new OperationCanceledException("http client timeout")));
        CommandAcceptanceResult httpClientTimeout = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct);
        httpClientTimeout.Outcome.ShouldBe(CommandAcceptanceOutcome.Uncertain);
        httpClientTimeout.ReasonCode.ShouldBe("gateway-timeout");

        using CancellationTokenSource callerCts = new();
        callerCts.Cancel();
        gateway.SubmitBoundWorkloadCommandAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), "signed-proof", callerCts.Token)
            .Returns(Task.FromException<SubmitCommandResponse>(new OperationCanceledException(callerCts.Token)));
        await Should.ThrowAsync<OperationCanceledException>(() =>
            store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", callerCts.Token));
    }
#endif

    [Fact]
    public async Task SingleDomainMemoryUnitsStatusGatewayClient_CreatesFreshHttpClientPerCallBindsDomainAndWiresIntoCommandStore()
    {
        using RSA rsa = RSA.Create(2048);
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:JwtBearer:Issuer"] = "synthetic-issuer",
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
            ["Authentication:JwtBearer:SigningKey"] = "synthetic-signing-key-with-at-least-32-bytes",
            ["Authentication:WorkloadIssuer:Workload"] = "memories",
            ["EventStore:CommandGateway:BaseAddress"] = "http://configured.invalid/target/",
            ["EventStore:CommandGateway:AppId"] = "owned-gateway",
            ["EventStore:CommandGateway:Audience"] = "owned-audience",
            ["EventStore:CommandGateway:BoundCommand:PrivateKeyPkcs8Base64"] = Convert.ToBase64String(rsa.ExportPkcs8PrivateKey()),
            ["DAPR_API_TOKEN"] = "owned-sidecar-token",
        });
        builder.AddMemoriesEventStoreGateway();
        builder.Services.AddSingleton<IMemoriesCommandStore, EventStoreMemoriesCommandStore>();
        var capture = new MemoriesGatewayCapturingHandler();
        builder.Services.AddHttpClient<IEventStoreGatewayClient, EventStoreGatewayClient>().ConfigurePrimaryHttpMessageHandler(() => capture);
        await using ServiceProvider services = builder.Services.BuildServiceProvider();

        IEventStoreGatewayClient statusClient = services.GetRequiredKeyedService<IEventStoreGatewayClient>(
            EventStoreMemoriesCommandStore.MemoryUnitsStatusClientKey);
        statusClient.ShouldBeOfType<MemoryUnitsStatusGatewayClient>();

        // Complete two real HTTP 200 status calls verifying fresh HttpClient resolution and MemoriesDomain.MemoryUnits binding.
        CommandStatusQueryResponse? first = await statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-1234", TestContext.Current.CancellationToken);
        CommandStatusQueryResponse? second = await statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-5678", TestContext.Current.CancellationToken);
        first.ShouldNotBeNull();
        first.MessageId.ShouldBe("ing-1234");
        second.ShouldNotBeNull();
        second.MessageId.ShouldBe("ing-5678");
        capture.CallCount.ShouldBe(2);
        capture.Address.ShouldBe("http://configured.invalid/target/api/v1/commands/status/workload/tenant-a/ing-5678");
        capture.AppId.ShouldBe("owned-gateway");
        capture.SidecarToken.ShouldBe("owned-sidecar-token");
        var assertion = new JsonWebToken(capture.Assertion!);
        assertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType).Value.ShouldBe(MemoriesDomain.MemoryUnits);
        assertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType).Value.ShouldBe("tenant-a");

        // Verify GetCommandStatusAsync works and unsupported write/query/stream methods throw NotSupportedException.
        CommandStatusQueryResponse? legacyStatus = await statusClient.GetCommandStatusAsync("ing-legacy", TestContext.Current.CancellationToken);
        legacyStatus.ShouldNotBeNull();
        legacyStatus.MessageId.ShouldBe("ing-legacy");
        await Should.ThrowAsync<NotSupportedException>(() => statusClient.SubmitCommandAsync(
            new SubmitCommandRequest("m", "tenant-a", MemoriesDomain.MemoryUnits, "mu", "cmd", JsonSerializer.SerializeToElement(new { })), TestContext.Current.CancellationToken));
        await Should.ThrowAsync<NotSupportedException>(() => statusClient.SubmitQueryAsync(
            new Hexalith.EventStore.Contracts.Queries.SubmitQueryRequest("tenant-a", MemoriesDomain.MemoryUnits, "mu", "q", Payload: JsonSerializer.SerializeToElement(new { })), cancellationToken: TestContext.Current.CancellationToken));
        await Should.ThrowAsync<NotSupportedException>(() => statusClient.SubmitQueryAsync<object>(
            new Hexalith.EventStore.Contracts.Queries.SubmitQueryRequest("tenant-a", MemoriesDomain.MemoryUnits, "mu", "q", Payload: JsonSerializer.SerializeToElement(new { })), cancellationToken: TestContext.Current.CancellationToken));
        await Should.ThrowAsync<NotSupportedException>(() => statusClient.ReadStreamAsync(
            new Hexalith.EventStore.Contracts.Streams.StreamReadRequest("tenant-a", MemoriesDomain.MemoryUnits, "mu"), TestContext.Current.CancellationToken));

        // Verify fresh IHttpClientFactory.CreateClient call count directly (2 calls -> 2 CreateClient invocations) and null-assertion fallback.
        IHttpClientFactory countingFactory = Substitute.For<IHttpClientFactory>();
        countingFactory.CreateClient("status-client").Returns(_ => new HttpClient(capture, disposeHandler: false) { BaseAddress = new Uri("http://configured.invalid/target/") });
        var directClient = new MemoryUnitsStatusGatewayClient(
            countingFactory,
            "status-client",
            Microsoft.Extensions.Options.Options.Create(new EventStoreGatewayClientOptions { BaseAddress = new Uri("http://configured.invalid/target/") }),
            workloadAssertions: null);
        _ = await directClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-fallback-1", TestContext.Current.CancellationToken);
        _ = await directClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-fallback-2", TestContext.Current.CancellationToken);
        countingFactory.Received(2).CreateClient("status-client");

        // Verify SingleDomainWorkloadAssertionAdapter refuses foreign domains.
        var innerAssertions = Substitute.For<IEventStoreGatewayWorkloadAssertionSource>();
        var singleDomainAdapter = new SingleDomainWorkloadAssertionAdapter(innerAssertions, MemoriesDomain.MemoryUnits);
        await Should.ThrowAsync<InvalidOperationException>(async () =>
            await singleDomainAdapter.IssueAsync("command-status", "tenant-a", MemoriesDomain.Cases, TestContext.Current.CancellationToken));

        // Verify DI-resolved IMemoriesCommandStore uses the keyed MemoryUnitsStatusGatewayClient during InFlight reconciliation.
        IMemoriesCommandStore resolvedStore = services.GetRequiredService<IMemoriesCommandStore>();
        resolvedStore.ShouldBeOfType<EventStoreMemoriesCommandStore>();
        capture.CustomResponse = req => req.Method == HttpMethod.Post
            ? new HttpResponseMessage(HttpStatusCode.Accepted)
            {
                Content = JsonContent.Create(new SubmitCommandResponse("corr-di", MessageId: "ing-di-reconcile")
                {
                    ResultPayloadOmissionReason = ResultPayloadOmissionReason.InFlight,
                }),
            }
            : null;
        AcceptMemoryUnitIngestionCommand diCommand = new(
            "tenant-a", "case-1", "mu-di", "ingest-file", "tok-di",
            "file:///di.txt", Hexalith.Memories.Contracts.V1.SourceType.File, "text/plain", "user-a", new string('a', 64), 10, null, null);
        CommandAcceptanceResult diReconciled = await resolvedStore.AcceptIdempotentAsync(
            "tenant-a", diCommand, "actor-di", "ing-di-reconcile", "v1ing-di", TestContext.Current.CancellationToken);
        diReconciled.Outcome.ShouldBe(CommandAcceptanceOutcome.Accepted);
        capture.Address.ShouldBe("http://configured.invalid/target/api/v1/commands/status/workload/tenant-a/ing-di-reconcile");
    }

}
