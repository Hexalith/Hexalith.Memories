namespace Hexalith.Memories.Server.Tests.Hosting;

using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Hosting;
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

    [Fact]
    public async Task AcceptIdempotentAsync_ClassifiesInFlightRejectionsConflictsTimeoutsAndStatusReconciliation()
    {
        IEventStoreGatewayClient gateway = NSubstitute.Substitute.For<IEventStoreGatewayClient>();
        IEventStoreGatewayClient statusClient = NSubstitute.Substitute.For<IEventStoreGatewayClient>();
        IEventStoreGatewayBoundCommandProofSource proofs = NSubstitute.Substitute.For<IEventStoreGatewayBoundCommandProofSource>();
        proofs.IssueAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), NSubstitute.Arg.Any<CancellationToken>())
            .Returns("signed-proof");
        var store = new EventStoreMemoriesCommandStore(gateway, proofs, statusClient);
        AcceptMemoryUnitIngestionCommand command = new(
            "tenant-a", "case-1", "mu-1", "ingest-file", "tok-1",
            "file:///doc.txt", Hexalith.Memories.Contracts.V1.SourceType.File, "text/plain", "user-1", new string('a', 64), 10, null, null);
        CancellationToken ct = TestContext.Current.CancellationToken;

        // 1. ResultPayloadOmissionReason.InFlight with pending status -> Uncertain (NEVER Accepted!).
        gateway.SubmitBoundWorkloadCommandAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), "signed-proof", ct)
            .Returns(new SubmitCommandResponse("corr-1", MessageId: "ing-1") { ResultPayloadOmissionReason = ResultPayloadOmissionReason.InFlight });
        statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-1", ct)
            .Returns(new CommandStatusQueryResponse("corr-1", nameof(CommandStatus.Processing), (int)CommandStatus.Processing, MessageId: "ing-1"));
        CommandAcceptanceResult inFlightUncertain = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct);
        inFlightUncertain.Outcome.ShouldBe(CommandAcceptanceOutcome.Uncertain);

        // 2. ResultPayloadOmissionReason.InFlight reconciled via EventsStored status -> Accepted!
        statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-1", ct)
            .Returns(new CommandStatusQueryResponse("corr-1", nameof(CommandStatus.EventsStored), (int)CommandStatus.EventsStored, MessageId: "ing-1"));
        CommandAcceptanceResult inFlightConfirmed = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct);
        inFlightConfirmed.Outcome.ShouldBe(CommandAcceptanceOutcome.Accepted);
        inFlightConfirmed.OperationId.ShouldBe("ing-1");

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

        // 5. Retryable 409 idempotency_outcome_unknown when statusClient throws InvalidOperationException or ArgumentException -> Uncertain (never leaks).
        gateway.SubmitBoundWorkloadCommandAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), "signed-proof", ct)
            .Returns(Task.FromException<SubmitCommandResponse>(new EventStoreGatewayException(409, "Conflict", reasonCode: "idempotency_outcome_unknown", retryAfter: "7", retryable: true)));
        foreach (Exception statusEx in new Exception[] { new InvalidOperationException("bad credentials"), new ArgumentException("bad tenant") })
        {
            statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-1", ct)
                .Returns(Task.FromException<CommandStatusQueryResponse?>(statusEx));
            CommandAcceptanceResult uncertain = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct);
            uncertain.Outcome.ShouldBe(CommandAcceptanceOutcome.Uncertain);
            uncertain.RetryAfterSeconds.ShouldBe(7);
        }

        // 6. Retryable 409 reconciled via IsRejected status -> Rejected.
        statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-1", ct)
            .Returns(new CommandStatusQueryResponse("corr-1", nameof(CommandStatus.Rejected), (int)CommandStatus.Rejected, RejectionEventType: "MemoryUnitIngestionConflictRejectionEvent", MessageId: "ing-1"));
        CommandAcceptanceResult reconciledRejected = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct);
        reconciledRejected.Outcome.ShouldBe(CommandAcceptanceOutcome.Rejected);
        reconciledRejected.IsConflict.ShouldBeFalse();

        // 7. ConcurrencyConflictException 409 (type ends with /concurrency-conflict, Retry-After: 1, null reasonCode/code/category/retryable) -> reconciles / Uncertain.
        gateway.SubmitBoundWorkloadCommandAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), "signed-proof", ct)
            .Returns(Task.FromException<SubmitCommandResponse>(new EventStoreGatewayException(
                409,
                "Concurrency Conflict",
                type: "https://hexalith.io/problems/concurrency-conflict",
                retryAfter: "1")));
        statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-1", ct)
            .Returns((CommandStatusQueryResponse?)null);
        CommandAcceptanceResult concurrencyUncertain = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct);
        concurrencyUncertain.Outcome.ShouldBe(CommandAcceptanceOutcome.Uncertain);
        concurrencyUncertain.RetryAfterSeconds.ShouldBe(1);

        // 8. Timeout -> Uncertain.
        gateway.SubmitBoundWorkloadCommandAsync(NSubstitute.Arg.Any<BoundWorkloadCommandRequest>(), "signed-proof", ct)
            .Returns(Task.FromException<SubmitCommandResponse>(new TimeoutException("gateway timeout")));
        CommandAcceptanceResult timedOut = await store.AcceptIdempotentAsync("tenant-a", command, "actor-1", "ing-1", "v1ing-1", ct);
        timedOut.Outcome.ShouldBe(CommandAcceptanceOutcome.Uncertain);
        timedOut.ReasonCode.ShouldBe("gateway-timeout");
    }

    [Fact]
    public async Task SingleDomainMemoryUnitsStatusGatewayClient_CreatesFreshHttpClientPerCallAndBindsMemoryUnitsDomain()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:JwtBearer:Issuer"] = "synthetic-issuer",
            ["Authentication:JwtBearer:SigningKey"] = "synthetic-signing-key-with-at-least-32-bytes",
            ["EventStore:CommandGateway:BaseAddress"] = "http://configured.invalid/target/",
            ["EventStore:CommandGateway:AppId"] = "owned-gateway",
            ["EventStore:CommandGateway:Audience"] = "owned-audience",
            ["DAPR_API_TOKEN"] = "owned-sidecar-token",
        });
        builder.AddMemoriesEventStoreGateway();
        var capture = new MemoriesGatewayCapturingHandler();
        builder.Services.AddHttpClient<IEventStoreGatewayClient, EventStoreGatewayClient>().ConfigurePrimaryHttpMessageHandler(() => capture);
        await using ServiceProvider services = builder.Services.BuildServiceProvider();

        IEventStoreGatewayClient statusClient = services.GetRequiredKeyedService<IEventStoreGatewayClient>(
            EventStoreMemoriesCommandStore.MemoryUnitsStatusClientKey);
        statusClient.ShouldBeOfType<MemoryUnitsStatusGatewayClient>();

        // Status call uses SingleDomainWorkloadAssertionAdapter bound to MemoriesDomain.MemoryUnits.
        // MemoriesGatewayCapturingHandler captures the GET request headers and assertion JWT before
        // attempting to parse a command body (null for GET).
        _ = await Should.ThrowAsync<ArgumentNullException>(() =>
            statusClient.GetWorkloadCommandStatusAsync("tenant-a", "ing-1234", TestContext.Current.CancellationToken));

        capture.Address.ShouldBe("http://configured.invalid/target/api/v1/commands/status/workload/tenant-a/ing-1234");
        capture.AppId.ShouldBe("owned-gateway");
        capture.SidecarToken.ShouldBe("owned-sidecar-token");
        var assertion = new JsonWebToken(capture.Assertion!);
        assertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType).Value.ShouldBe(MemoriesDomain.MemoryUnits);
        assertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType).Value.ShouldBe("tenant-a");
    }
#endif

}
