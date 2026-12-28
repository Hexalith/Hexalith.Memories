// <copyright file="TrustedInternalAdmissionTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Authentication;

using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;

using Dapr.Client;
using Dapr.Workflow;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Hosting;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Tests.EventStoreIntegration;
using Hexalith.Memories.Server.Tests.Hosting;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;

using NSubstitute;
using Shouldly;

using static Hexalith.Memories.Server.Tests.EventStoreIntegration.CommittedTenantAdmissionReaderTests;

/// <summary>Proves the independent admission checks and that denials never dispatch.</summary>
public sealed class TrustedInternalAdmissionTests
{
    private const string ChannelToken = "test-receiver-channel-token-00000001";
    private static readonly IOptions<MemoriesServerAuthenticationOptions> _authentication = Options.Create(new MemoriesServerAuthenticationOptions());

    [Fact]
    public async Task AdmittedWorkloadKeepsCanonicalIdentityAndValidatedDelegationSeparate()
    {
        DefaultHttpContext request = Request();
        request.User = Bearer(Tenant);
        var delegated = (ClaimsIdentity)request.User.Identity!;
        delegated.AddClaim(new Claim("tenants", $" \t [\"{Tenant}\"]"));
        delegated.AddClaim(new Claim("tid", Tenant));
        request.Request.Headers.Authorization = "Bearer independently-validated";
        DaprClient dapr = LocalDapr();
        IAuthoritativeEventStreamReader source = Source(Stream(Registration([Worker]), Status(TenantStatus.Active)));
        TrustedInternalPrincipal? observed = null;
        var middleware = new TrustedInternalAdmissionMiddleware(context =>
        {
            observed = TrustedInternalAdmissionMiddleware.GetPrincipal(context);
            context.User.FindFirstValue("sub").ShouldBe("delegated-user");
            return Task.CompletedTask;
        });

        var clock = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        await middleware.InvokeAsync(request, Transport(dapr), Gate(source), _authentication, clock);

        observed.ShouldBe(new TrustedInternalPrincipal(
            Tenant,
            "system:canonical-worker",
            "delegated-user",
            DateTimeOffset.UnixEpoch.AddSeconds(60),
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            TenantObservedTimestamp: clock.GetTimestamp(),
            TenantMonotonicWindow: TimeSpan.FromSeconds(60)));
        await source.Received(1).ReadAsync(Arg.Is<AggregateIdentity>(identity => identity.TenantId == Tenant), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("unknown-app", 0)]
    [InlineData("missing-grant", 1)]
    [InlineData("different-tenant-grant", 1)]
    [InlineData("different-case-app", 1)]
    [InlineData("non-active", 1)]
    [InlineData("missing-source", 1)]
    [InlineData("unverified-source", 1)]
    [InlineData("source-timeout", 1)]
    [InlineData("unvalidated-delegation", 0)]
    [InlineData("delegation-conflict", 0)]
    [InlineData("raw-delegation-conflict", 0)]
    [InlineData("delegation-array-conflict", 0)]
    [InlineData("delegation-space-conflict", 0)]
    [InlineData("duplicate-caller", 0)]
    [InlineData("missing-caller", 0)]
    [InlineData("callee-only", 0)]
    [InlineData("wrong-worker", 0)]
    [InlineData("old-runtime", 0)]
    [InlineData("unprotected-app-hop", 0)]
    public async Task DeniedWorkloadsProduceNoRestrictedOutputOrDownstreamCall(string failure, int expectedReads)
    {
        DefaultHttpContext request = Request();
        IOperatorIdentityArtifactLookup artifact = Artifact();
        AuthoritativeEventStream? stream = Stream(Registration([Worker]), Status(TenantStatus.Active));
        DaprClient dapr = failure switch
        {
            "wrong-worker" => LocalDapr("other-worker"),
            "old-runtime" => LocalDapr(runtime: "1.19.2"),
            _ => LocalDapr(),
        };
        switch (failure)
        {
            case "unknown-app":
                artifact.ResolveWorkloadAsync(Worker).ReturnsForAnyArgs(
                    OperatorArtifactLookupResult<WorkloadIdentityResolution>.Failure(
                        OperatorArtifactDiagnosticCode.UnknownIdentity, "withheld artifact detail"));
                break;
            case "missing-grant":
                stream = Stream(Registration([]), Status(TenantStatus.Active));
                break;
            case "different-tenant-grant":
                stream = Stream(Registration([Worker]), Status(TenantStatus.Active)) with
                {
                    Identity = new("tenant-b", "memories-tenants", "tenant-b"),
                };
                break;
            case "different-case-app":
                stream = Stream(Registration([Worker.ToUpperInvariant()]), Status(TenantStatus.Active));
                break;
            case "non-active":
                stream = Stream(Registration([Worker]), Status(TenantStatus.Failed));
                break;
            case "missing-source":
                stream = null;
                break;
            case "unverified-source":
                stream = stream with { NativeProof = null };
                break;
            case "unvalidated-delegation":
                request.Request.Headers.Authorization = "Bearer unvalidated";
                break;
            case "delegation-conflict":
                request.User = Bearer(Tenant, "tenant-b");
                request.Request.Headers.Authorization = "Bearer independently-validated";
                break;
            case "raw-delegation-conflict":
            case "delegation-array-conflict":
            case "delegation-space-conflict":
                request.User = Bearer(Tenant);
                request.Request.Headers.Authorization = "Bearer independently-validated";
                var identity = (ClaimsIdentity)request.User.Identity!;
                identity.AddClaim(new Claim("tenant_id", Tenant));
                identity.AddClaim(failure switch
                {
                    "raw-delegation-conflict" => new Claim("tenant_id", "tenant-b"),
                    "delegation-array-conflict" => new Claim("tenants", $"[\"{Tenant}\", \"tenant-b\"]"),
                    _ => new Claim("tenants", $"{Tenant} tenant-b"),
                });
                break;
            case "duplicate-caller":
                request.Request.Headers["dapr-caller-app-id"] = new(new[] { Worker, "another" });
                break;
            case "missing-caller":
                request.Request.Headers.Remove("dapr-caller-app-id");
                break;
            case "callee-only":
                request.User = Bearer(Tenant);
                request.Request.Headers.Authorization = "Bearer independently-validated";
                request.Request.Headers.Remove("dapr-caller-app-id");
                request.Request.Headers.Remove("dapr-caller-namespace");
                break;
            case "unprotected-app-hop":
                request.Request.Headers.Remove("dapr-api-token");
                break;
        }

        IAuthoritativeEventStreamReader source = Source(stream);
        if (failure == "source-timeout")
        {
            source.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>())
                .Returns(_ => Task.FromException<AuthoritativeStreamReadResult>(new OperationCanceledException()));
        }

        var middleware = new TrustedInternalAdmissionMiddleware(_ => throw new InvalidOperationException("Handler dispatched"));

        await middleware.InvokeAsync(request, Transport(dapr), Gate(source, artifact), _authentication, new FakeTimeProvider(DateTimeOffset.UnixEpoch));

        request.Response.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        request.Response.Body.Position = 0;
        using var reader = new StreamReader(request.Response.Body);
        string body = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
        body.ShouldContain("TENANT_FORBIDDEN");
        body.ShouldNotContain(Tenant);
        body.ShouldNotContain(Worker);
        body.ShouldNotContain("withheld artifact detail");
        TrustedInternalAdmissionMiddleware.GetPrincipal(request).ShouldBeNull();
        source.ReceivedCalls().Count().ShouldBe(expectedReads);
    }

    [Theory]
    [InlineData(null, "legacy-gateway", null, "memories")]
    [InlineData("read-gateway", "read-gateway", Worker, Worker)]
    public async Task CompatibilityBearerAndGatewayConfigurationArePreserved(
        string? readGateway, string expectedGateway, string? workload, string expectedWorkload)
    {
        DefaultHttpContext request = Request();
        request.User = Bearer(Tenant);
        int dispatched = 0;
        var middleware = new TrustedInternalAdmissionMiddleware(context =>
        {
            dispatched++;
            TrustedInternalAdmissionMiddleware.GetPrincipal(context).ShouldBeNull();
            context.User.FindFirstValue("sub").ShouldBe("delegated-user");
            return Task.CompletedTask;
        });
        IAuthoritativeEventStreamReader source = Source(null);

        var clock = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        await middleware.InvokeAsync(request, Transport(LocalDapr(), enrolled: false), Gate(source, clock: clock), _authentication, clock);
        request.SetEndpoint(new Endpoint(null, EndpointMetadataCollection.Empty, "other route"));
        await middleware.InvokeAsync(request, Transport(LocalDapr()), Gate(source, clock: clock), _authentication, clock);

        request.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(TrustedInternalAdmissionMiddleware.CaseList), "case list"));
        request.Request.Headers.Remove("dapr-caller-app-id");
        request.Request.Headers.Remove("dapr-caller-namespace");
        request.Request.Headers.Remove("dapr-callee-app-id");
        await middleware.InvokeAsync(request, Transport(LocalDapr()), Gate(source, clock: clock), _authentication, clock);

        dispatched.ShouldBe(3);
        source.ReceivedCalls().ShouldBeEmpty();

        using var proofKey = RSA.Create(2048);
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["TrustedInternalAdmission:Enabled"] = "true",
            ["EventStore:Gateway:AppId"] = readGateway,
            ["EventStoreIntegration:CommandGateway:BaseAddress"] = "http://legacy.invalid/v1.0/invoke/legacy-gateway/method/",
            ["EventStoreIntegration:CommandGateway:Audience"] = "legacy-audience",
            ["DAPR_HTTP_ENDPOINT"] = "http://localhost:3500/",
            ["DAPR_API_TOKEN"] = "sidecar-token",
            ["Authentication:WorkloadIssuer:Workload"] = workload,
            ["Authentication:WorkloadJwtBearer:Issuer"] = "https://fixture.memories.test/workload",
            ["Authentication:WorkloadJwtBearer:Audience"] = "legacy-audience",
            ["Authentication:WorkloadJwtBearer:AllowedAlgorithms:0"] = "HS256",
            ["Authentication:WorkloadJwtBearer:SigningKey"] = "fixture-signing-key-with-at-least-32-bytes",
            ["Authentication:BoundStreamRead:PrivateKey"] = Convert.ToBase64String(proofKey.ExportPkcs8PrivateKey()),
        });
        string? proof = null;
        var capture = new MemoriesGatewayCapturingHandler
        {
            CustomResponse = request =>
            {
                proof = request.Headers.GetValues(BoundStreamReadProof.HeaderName).Single();
                return new(HttpStatusCode.Forbidden);
            },
        };
        builder.AddMemoriesTenantAdmissionReader().ConfigurePrimaryHttpMessageHandler(() => capture);
        await using ServiceProvider services = builder.Services.BuildServiceProvider();
        _ = await services.GetRequiredService<IAuthoritativeEventStreamReader>().ReadAsync(
            new(Tenant, "memories-tenants", Tenant), TestContext.Current.CancellationToken);
        capture.AppId.ShouldBe(expectedGateway);
        capture.SidecarToken.ShouldBe("sidecar-token");
        var assertion = new JsonWebToken(capture.Assertion.ShouldNotBeNull());
        assertion.Audiences.ShouldBe(["legacy-audience"]);
        assertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.CallerClaimType).Value.ShouldBe(expectedWorkload);
        BoundStreamReadProof.Verify(proof, new(Tenant, "memories-tenants", Tenant), expectedWorkload,
            Convert.ToBase64String(proofKey.ExportSubjectPublicKeyInfo()), DateTimeOffset.UtcNow).ShouldBeTrue();
    }

    [Theory]
    [InlineData("match", true)]
    [InlineData("active-without-grant", false)]
    [InlineData("replacement", true)]
    [InlineData("predecessor", false)]
    [InlineData("deleting", false)]
    [InlineData("rollback", true)]
    [InlineData("foreign-instance", false)]
    [InlineData("foreign-tenant", false)]
    [InlineData("wrong-committed-attempt", false)]
    [InlineData("wrong-committed-principal", false)]
    [InlineData("unsealed", false)]
    [InlineData("nonoperator-workload", false)]
    [InlineData("unenumerated-operation", false)]
    [InlineData("unproven-ordinary-active-grant", true)]
    public async Task ProvisioningExceptionRequiresSealedRuntimeAndExactOperation(string scenario, bool expected)
    {
        var protection = new EphemeralDataProtectionProvider();
        const string replacement = "provision-tenant-a-0002";
        string instance = scenario == "replacement" ? replacement : Instance;
        var binding = new TrustedInternalProvisioningBinding(
            Worker, scenario == "foreign-tenant" ? "tenant-b" : Tenant, instance, Owner);
        string? proof = scenario is "unsealed" or "unproven-ordinary-active-grant" ? null : binding.Seal(protection);
        var request = new TenantProvisioningGrantInput(Tenant, instance, Owner) { VerificationProof = proof };
        TenantLifecycleStatusUpdatedEvent deleting = Status(TenantStatus.Deleting) with
        {
            AllowProvisioningRetry = null,
            NewDeletionWorkflowInstanceId = "delete-tenant-a-0001",
        };
        AuthoritativeEventStream stream = scenario switch
        {
            "active-without-grant" => Stream(Registration([]), Status(TenantStatus.Active)),
            "replacement" or "predecessor" => Stream(Registration([]), Status(TenantStatus.Failed),
                Status(TenantStatus.Provisioning) with { NewProvisioningAttemptId = replacement }),
            "deleting" => Stream(Registration([Worker]), Status(TenantStatus.Active), deleting),
            "rollback" => Stream(Registration([Worker]), Status(TenantStatus.Active), deleting,
                Status(TenantStatus.Active) with { DeletionSchedulingRollback = true }),
            "wrong-committed-attempt" => Stream(Registration([]) with { ProvisioningAttemptId = "other-attempt" }),
            "wrong-committed-principal" => Stream(Registration([]) with { InitiatingPrincipal = "system:other-operator" }),
            "unproven-ordinary-active-grant" => Stream(Registration([Worker]), Status(TenantStatus.Active)),
            _ => Stream(Registration([])),
        };
        IOperatorIdentityArtifactLookup artifact = scenario switch
        {
            "nonoperator-workload" => Artifact(),
            "unenumerated-operation" => Artifact(OperatorLifecycleOperation.TenantProvisioning),
            _ => Artifact(OperatorLifecycleOperation.TenantVerification),
        };
        TrustedInternalProvisioningAdmission activityAdmission = new(
            Transport(LocalDapr()), protection, Gate(Source(stream), artifact));

        (await activityAdmission.IsDispatchAuthorizedAsync(request,
            scenario == "foreign-instance" ? "foreign-instance" : instance)).ShouldBe(expected);
    }

    [Fact]
    public async Task ForeignRuntimeDispatchNeverReadsTheMaterializedGrant()
    {
        var protection = new EphemeralDataProtectionProvider();
        string proof = new TrustedInternalProvisioningBinding(Worker, Tenant, Instance, Owner).Seal(protection);
        var input = new TenantProvisioningGrantInput(Tenant, Instance, Owner) { VerificationProof = proof };
        DaprClient materialized = Substitute.For<DaprClient>();
        IMemoriesCommandStore commands = Substitute.For<IMemoriesCommandStore>();
        var registry = new TenantRegistryService(materialized, NullLogger<TenantRegistryService>.Instance, commands);
        var trustedAdmission = new TrustedInternalProvisioningAdmission(
            Transport(LocalDapr()), protection,
            Gate(Source(Stream(Registration([]))), Artifact(OperatorLifecycleOperation.TenantVerification)));
        var activity = new VerifyTenantProvisioningGrantActivity(registry, trustedAdmission);
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();
        context.InstanceId.Returns("provision-tenant-b-0001");

        InvalidOperationException denial = await Should.ThrowAsync<InvalidOperationException>(
            () => activity.RunAsync(context, input));

        denial.Message.ShouldBe("OPERATOR_FORBIDDEN");
        materialized.ReceivedCalls().ShouldBeEmpty();
        commands.ReceivedCalls().ShouldBeEmpty();
    }

    private static DefaultHttpContext Request()
    {
        var context = new DefaultHttpContext()
        {
            RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider(),
        };
        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        context.Request.Method = HttpMethods.Get;
        context.Request.RouteValues["tenantId"] = Tenant;
        context.Request.Headers["dapr-caller-app-id"] = Worker;
        context.Request.Headers["dapr-caller-namespace"] = "default";
        context.Request.Headers["dapr-callee-app-id"] = Worker;
        context.Request.Headers["dapr-api-token"] = ChannelToken;
        context.Response.Body = new MemoryStream();
        context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(TrustedInternalAdmissionMiddleware.CaseList), "case list"));
        return context;
    }

    private static ClaimsPrincipal Bearer(params string[] tenants)
        => new(new ClaimsIdentity(
            tenants.Select(tenant => new Claim(ServerTenantClaimsTransformation.TenantClaimType, tenant))
                .Append(new Claim("sub", "delegated-user")),
            "Bearer"));

    private static DaprClient LocalDapr(string worker = Worker, string runtime = "1.19.3")
    {
        DaprClient dapr = Substitute.For<DaprClient>();
        dapr.GetMetadataAsync(Arg.Any<CancellationToken>()).Returns(
            new DaprMetadata(worker, [], new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["daprRuntimeVersion"] = runtime,
            }, []));
        return dapr;
    }

    private static TrustedInternalTransport Transport(DaprClient dapr, bool enrolled = true)
        => new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["TrustedInternalAdmission:Enabled"] = enrolled.ToString(),
            ["TrustedInternalAdmission:WorkerAppId"] = Worker,
            ["TrustedInternalAdmission:Namespace"] = "default",
            ["TrustedInternalAdmission:ReceiverChannelToken"] = ChannelToken,
            ["APP_API_TOKEN"] = ChannelToken,
            ["DAPR_API_TOKEN"] = "different-local-token",
        }).Build(), dapr);

    private static IOperatorIdentityArtifactLookup Artifact(params OperatorLifecycleOperation[] operations)
    {
        IOperatorIdentityArtifactLookup artifact = Substitute.For<IOperatorIdentityArtifactLookup>();
        artifact.ResolveWorkloadAsync(Worker, Arg.Any<CancellationToken>()).Returns(
            OperatorArtifactLookupResult<WorkloadIdentityResolution>.Success(
                new(Worker, "system:canonical-worker", operations.Length != 0, operations.ToHashSet(),
                    1, DateTimeOffset.UnixEpoch, DateTimeOffset.MaxValue, 60, DateTimeOffset.UnixEpoch)));
        return artifact;
    }

    private static IAuthoritativeEventStreamReader Source(AuthoritativeEventStream? stream)
    {
        IAuthoritativeEventStreamReader reader = Substitute.For<IAuthoritativeEventStreamReader>();
        reader.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>())
            .Returns(new AuthoritativeStreamReadResult(stream, stream is null ? "missing" : null));
        return reader;
    }

    private static TrustedInternalAdmission Gate(
        IAuthoritativeEventStreamReader source,
        IOperatorIdentityArtifactLookup? artifact = null,
        TimeProvider? clock = null)
    {
        TimeProvider effectiveClock = clock ?? new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        return new(artifact ?? Artifact(), new CommittedTenantAdmissionReader(() => source, effectiveClock), effectiveClock);
    }
}
