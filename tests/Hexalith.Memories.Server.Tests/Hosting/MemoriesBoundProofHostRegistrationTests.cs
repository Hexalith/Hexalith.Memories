// <copyright file="MemoriesBoundProofHostRegistrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Hosting;

using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Hosting;
using Hexalith.Memories.Server.Tests.Admission;
using Hexalith.Memories.Server.Tests.Infrastructure;
using Hexalith.Memories.Server.Tests.Telemetry.Infrastructure;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

using NSubstitute;
using Shouldly;

using StackExchange.Redis;

/// <summary>Proves Story 34.3 production Server registration, B3-F35 startup validation, proof scopes, and gateway routing alignment.</summary>
public sealed class MemoriesBoundProofHostRegistrationTests
{
    private const string AuthoritativeSourceHttpClientName = "Hexalith.EventStore.AuthoritativeSource";
    private const string DefaultIssuer = "synthetic-issuer";
    private const string DefaultAudience = "synthetic-server-audience";
    private const string DefaultSigningKey = "synthetic-signing-key-with-at-least-32-bytes";

    [Theory]
    [InlineData("defaults", null, null, null, null, null, null, "memories", "eventstore", "eventstore", "http://localhost:3500/")]
    [InlineData("explicit-base-address", "custom-memories", "custom-gw", "custom-aud", "http://configured.invalid/target", null, null, "custom-memories", "custom-gw", "custom-aud", "http://configured.invalid/target/")]
    [InlineData("explicit-dapr-endpoint", "custom-memories", "custom-gw", "custom-aud", null, "http://127.0.0.1:3599/", null, "custom-memories", "custom-gw", "custom-aud", "http://127.0.0.1:3599/")]
    [InlineData("explicit-dapr-port", null, null, null, null, null, "3544", "memories", "eventstore", "eventstore", "http://localhost:3544/")]
    [InlineData("padded-dapr-port", null, null, null, null, null, " 3544 ", "memories", "eventstore", "eventstore", "http://localhost:3544/")]
    [InlineData("padded-dapr-endpoint", null, null, null, null, " http://127.0.0.1:3599/ ", null, "memories", "eventstore", "eventstore", "http://127.0.0.1:3599/")]
    public async Task ProductionRegistration_WithMatchingKey_ResolvesAllServicesAndVerifiesAgainstOneSpki(
        string scenario,
        string? workload,
        string? appId,
        string? audience,
        string? baseAddress,
        string? daprEndpoint,
        string? daprPort,
        string expectedWorkload,
        string expectedAppId,
        string expectedAudience,
        string expectedOrigin)
    {
        _ = scenario;
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RSA rsa = RSA.Create(2048);
        string pkcs8 = Convert.ToBase64String(rsa.ExportPkcs8PrivateKey());
        string singleSpki = Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo());
        DateTimeOffset now = DateTimeOffset.UtcNow;

        Dictionary<string, string?> config = CreateBaseProductionConfig();
        config[BoundProofKeyValidator.StreamReadPrivateKeyConfigKey] = pkcs8;
        config[BoundProofKeyValidator.CommandPrivateKeyConfigKey] = pkcs8;
        config["DAPR_API_TOKEN"] = "owned-sidecar-token";
        if (workload is not null)
        {
            config["Authentication:WorkloadIssuer:Workload"] = workload;
        }

        if (appId is not null)
        {
            config["EventStore:CommandGateway:AppId"] = appId;
        }

        if (audience is not null)
        {
            config["EventStore:CommandGateway:Audience"] = audience;
        }

        if (baseAddress is not null)
        {
            config["EventStore:CommandGateway:BaseAddress"] = baseAddress;
        }

        if (daprEndpoint is not null)
        {
            config["DAPR_HTTP_ENDPOINT"] = daprEndpoint;
        }

        if (daprPort is not null)
        {
            config["DAPR_HTTP_PORT"] = daprPort;
        }

        var logs = new CapturingAuditLoggerProvider();
        var commandCapture = new MemoriesGatewayCapturingHandler();
        var readCapture = new MemoriesGatewayCapturingHandler();
        List<(string Address, string? AppId, string? SidecarToken, string? Assertion, string? Proof, StreamReadRequest Request)> readRequests = [];

        AcceptMemoryUnitIngestionCommand acceptCommand = CreateAcceptCommand("tenant-a", "case-1", "unit-1");
        MemoryUnitIngestionAcceptedEvent acceptedEvent = (MemoryUnitIngestionAcceptedEvent)MemoryUnitAggregate.Handle(acceptCommand, state: null).Events[0];
        CaseCreatedEvent caseCreated = new("tenant-a", "case-1", "Case 1", null, now);

        readCapture.CustomResponse = request =>
        {
            StreamReadRequest parsed = JsonSerializer.Deserialize<StreamReadRequest>(readCapture.Body!, JsonSerializerOptions.Web)!;
            string? proof = request.Headers.TryGetValues(BoundStreamReadProof.HeaderName, out IEnumerable<string>? values)
                ? values.Single()
                : null;
            readRequests.Add((request.RequestUri!.ToString(), readCapture.AppId, readCapture.SidecarToken, readCapture.Assertion, proof, parsed));

            if (parsed.Domain == MemoriesDomain.Tenants)
            {
                return new HttpResponseMessage(HttpStatusCode.Forbidden);
            }

            if (parsed.Domain == MemoriesDomain.MemoryUnits)
            {
                return CreateStreamPageResponse(parsed, acceptedEvent, "op-happy-1", "actor-a", now);
            }

            if (parsed.Domain == MemoriesDomain.Cases)
            {
                return CreateStreamPageResponse(parsed, caseCreated, "op-case-1", "actor-a", now);
            }

            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        };

        ITenantConfigurationActor tenantActor = Substitute.For<ITenantConfigurationActor>();
        tenantActor.GetProjectionPairAsync(Arg.Any<CancellationToken>()).Returns(new TenantProjectionPair(2, 3));

        await using WebApplication app = await StartComposedHostAsync(
            config,
            logs,
            commandCapture,
            readCapture,
            tenantActor,
            ct);
        try
        {
            logs.Captures.ShouldNotContain(static entry => entry.Category == typeof(BoundStreamReadKeyMissingWarning).FullName);

            IMemoriesCommandStore commandStore = app.Services.GetRequiredService<IMemoriesCommandStore>();
            commandStore.ShouldBeOfType<EventStoreMemoriesCommandStore>();
            IAcceptedProjectionRevisionReader projectionReader = app.Services.GetRequiredService<IAcceptedProjectionRevisionReader>();
            projectionReader.ShouldBeOfType<CommittedMemoryUnitProjectionReader>();
            IAuthoritativeEventStreamReader tenantReader = app.Services.GetRequiredService<IAuthoritativeEventStreamReader>();

            // 1. Tenant authoritative stream read
            _ = await tenantReader.ReadAsync(new AggregateIdentity("tenant-a", MemoriesDomain.Tenants, "tenant-a"), ct);
            readRequests.Count.ShouldBe(1);
            var tenantRead = readRequests[0];
            tenantRead.Address.ShouldBe($"{expectedOrigin}api/v1/streams/read/workload");
            tenantRead.AppId.ShouldBe(expectedAppId);
            tenantRead.SidecarToken.ShouldBe("owned-sidecar-token");
            var tenantAssertion = new JsonWebToken(tenantRead.Assertion.ShouldNotBeNull());
            tenantAssertion.Audiences.ShouldBe([expectedAudience]);
            tenantAssertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.CallerClaimType).Value.ShouldBe(expectedWorkload);
            tenantAssertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType).Value.ShouldBe(MemoriesDomain.Tenants);
            tenantAssertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType).Value.ShouldBe("tenant-a");
            BoundStreamReadProof.Verify(tenantRead.Proof, tenantRead.Request, expectedWorkload, singleSpki, DateTimeOffset.UtcNow).ShouldBeTrue();

            // 2. MemoryUnit + Case authoritative projection reads
            readRequests.Clear();
            (ProjectionRevision? revision, bool refused) = await projectionReader.ReadAsync(acceptCommand, "op-happy-1", "actor-a", ct);
            refused.ShouldBeFalse();
            revision.ShouldBe(new ProjectionRevision(1, 2, 3));
            readRequests.Select(static r => r.Request.Domain).Distinct(StringComparer.Ordinal).ShouldBe(
                [MemoriesDomain.MemoryUnits, MemoriesDomain.Cases],
                ignoreOrder: true);
            foreach (var capturedRead in readRequests)
            {
                capturedRead.Address.ShouldBe($"{expectedOrigin}api/v1/streams/read/workload");
                capturedRead.AppId.ShouldBe(expectedAppId);
                capturedRead.SidecarToken.ShouldBe("owned-sidecar-token");
                var readAssertion = new JsonWebToken(capturedRead.Assertion.ShouldNotBeNull());
                readAssertion.Audiences.ShouldBe([expectedAudience]);
                readAssertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.CallerClaimType).Value.ShouldBe(expectedWorkload);
                readAssertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType).Value.ShouldBe(capturedRead.Request.Domain);
                readAssertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType).Value.ShouldBe("tenant-a");
                BoundStreamReadProof.Verify(capturedRead.Proof, capturedRead.Request, expectedWorkload, singleSpki, DateTimeOffset.UtcNow).ShouldBeTrue();
            }

            // 3. Bound commands across all three domains verify against the exact same SPKI
            string? capturedCommandProof = null;
            BoundWorkloadCommandRequest? capturedBoundCommand = null;

            async Task AssertCommandAsync<TCommand>(TCommand cmd, string expectedDomain)
                where TCommand : IMemoriesCommandContract
            {
                _ = await commandStore.AcceptAsync("tenant-a", cmd, "actor-a", ct);
                commandCapture.Address.ShouldBe($"{expectedOrigin}api/v1/commands/bound/workload");
                commandCapture.AppId.ShouldBe(expectedAppId);
                commandCapture.SidecarToken.ShouldBe("owned-sidecar-token");
                commandCapture.Authorization.ShouldBeNull();
                var cmdAssertion = new JsonWebToken(commandCapture.Assertion.ShouldNotBeNull());
                cmdAssertion.Audiences.ShouldBe([expectedAudience]);
                cmdAssertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.CallerClaimType).Value.ShouldBe(expectedWorkload);
                cmdAssertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType).Value.ShouldBe(expectedDomain);
                cmdAssertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType).Value.ShouldBe("tenant-a");

                BoundWorkloadCommandRequest bound = JsonSerializer.Deserialize<BoundWorkloadCommandRequest>(commandCapture.Body!, JsonSerializerOptions.Web)!;
                BoundWorkloadCommandProof.Verify(bound, commandCapture.CommandProof, expectedWorkload, singleSpki, DateTimeOffset.UtcNow).ShouldBeTrue();
                capturedCommandProof = commandCapture.CommandProof;
                capturedBoundCommand = bound;
            }

            await AssertCommandAsync(new RegisterTenantCommand("tenant-a", "Synthetic", now), MemoriesDomain.Tenants);
            await AssertCommandAsync(new CreateCaseCommand("tenant-a", "case-1", "Case 1", null, now), MemoriesDomain.Cases);
            await AssertCommandAsync(acceptCommand, MemoriesDomain.MemoryUnits);

            // 4. Cross-purpose replay fails verification under the same SPKI
            BoundWorkloadCommandProof.Verify(capturedBoundCommand!, tenantRead.Proof, expectedWorkload, singleSpki, DateTimeOffset.UtcNow).ShouldBeFalse();
            BoundStreamReadProof.Verify(capturedCommandProof, tenantRead.Request, expectedWorkload, singleSpki, DateTimeOffset.UtcNow).ShouldBeFalse();
        }
        finally
        {
            await app.StopAsync(ct);
        }
    }

    [Fact]
    public async Task DistinctDomainProofScopes_TenantReaderAndProjectionSourceEnforceExactDomainsWithZeroDispatch()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RSA rsa = RSA.Create(2048);
        string pkcs8 = Convert.ToBase64String(rsa.ExportPkcs8PrivateKey());
        string singleSpki = Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo());

        Dictionary<string, string?> config = CreateBaseProductionConfig();
        config[BoundProofKeyValidator.StreamReadPrivateKeyConfigKey] = pkcs8;
        config[BoundProofKeyValidator.CommandPrivateKeyConfigKey] = pkcs8;

        var logs = new CapturingAuditLoggerProvider();
        var commandCapture = new MemoriesGatewayCapturingHandler();
        var readCapture = new MemoriesGatewayCapturingHandler();

        await using WebApplication app = await StartComposedHostAsync(config, logs, commandCapture, readCapture, tenantActor: null, ct);
        try
        {
            IAuthoritativeEventStreamReader tenantReader = app.Services.GetRequiredService<IAuthoritativeEventStreamReader>();

            // Tenant reader refuses memories-cases, memories-memory-units, and foreign domains with zero HTTP dispatch.
            foreach (string disallowedDomain in new[] { MemoriesDomain.Cases, MemoriesDomain.MemoryUnits, "foreign-domain" })
            {
                AuthoritativeStreamReadResult result = await tenantReader.ReadAsync(
                    new AggregateIdentity("tenant-a", disallowedDomain, "agg-1"), ct);
                result.IsAuthoritative.ShouldBeFalse();
                result.Stream.ShouldBeNull();
            }

            readCapture.CallCount.ShouldBe(0);

            // Projection proof source signs ONLY memories-memory-units and memories-cases, and refuses memories-tenants and foreign.
            ILogger<MemoryUnitStreamReadProofSource> proofLogger =
                app.Services.GetRequiredService<ILogger<MemoryUnitStreamReadProofSource>>();
            var proofSource = new MemoryUnitStreamReadProofSource("memories", pkcs8, TimeProvider.System, proofLogger);

            var unitRequest = new StreamReadRequest("tenant-a", MemoriesDomain.MemoryUnits, "unit-1");
            var caseRequest = new StreamReadRequest("tenant-a", MemoriesDomain.Cases, "case-1");
            var tenantRequest = new StreamReadRequest("tenant-a", MemoriesDomain.Tenants, "tenant-a");
            var foreignRequest = new StreamReadRequest("tenant-a", "foreign-domain", "agg-1");

            string? unitProof = await proofSource.IssueAsync(unitRequest, ct);
            string? caseProof = await proofSource.IssueAsync(caseRequest, ct);
            unitProof.ShouldNotBeNull();
            caseProof.ShouldNotBeNull();
            BoundStreamReadProof.Verify(unitProof, unitRequest, "memories", singleSpki, DateTimeOffset.UtcNow).ShouldBeTrue();
            BoundStreamReadProof.Verify(caseProof, caseRequest, "memories", singleSpki, DateTimeOffset.UtcNow).ShouldBeTrue();

            // Cross-domain replay fails verification.
            BoundStreamReadProof.Verify(unitProof, caseRequest, "memories", singleSpki, DateTimeOffset.UtcNow).ShouldBeFalse();
            BoundStreamReadProof.Verify(caseProof, unitRequest, "memories", singleSpki, DateTimeOffset.UtcNow).ShouldBeFalse();
            BoundStreamReadProof.Verify(unitProof, tenantRequest, "memories", singleSpki, DateTimeOffset.UtcNow).ShouldBeFalse();

            // Disallowed domains fail closed (null) and emit secret-safe warning diagnostics.
            (await proofSource.IssueAsync(tenantRequest, ct)).ShouldBeNull();
            (await proofSource.IssueAsync(foreignRequest, ct)).ShouldBeNull();

            AuditLogCapture[] disallowedWarnings =
            [
                .. logs.Captures.Where(static c =>
                    c.Category == typeof(MemoryUnitStreamReadProofSource).FullName
                    && c.EventId == 34302
                    && c.Level == LogLevel.Warning),
            ];
            disallowedWarnings.Length.ShouldBe(2);
            foreach (AuditLogCapture warning in disallowedWarnings)
            {
                warning.Message.ShouldNotContain(pkcs8, Shouldly.Case.Sensitive);
                warning.Message.ShouldNotContain(singleSpki, Shouldly.Case.Sensitive);
            }
        }
        finally
        {
            await app.StopAsync(ct);
        }
    }

    [Theory]
    [InlineData("invalid-base64", false)]
    [InlineData("non-pkcs8-der", false)]
    [InlineData("trailing-bytes", false)]
    [InlineData("rsa-1024", false)]
    [InlineData("ecdsa-pkcs8", false)]
    [InlineData("oversize", false)]
    [InlineData("invalid-base64", true)]
    [InlineData("trailing-bytes", true)]
    [InlineData("rsa-1024", true)]
    public async Task Startup_AbortsOnInvalidBoundStreamReadKey_WithoutDisclosingKeyMaterial(
        string faultKind,
        bool trustedAdmissionWithInMemoryCommands)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (string badKey, string canary) = CreateInvalidKeyMaterial(faultKind);

        Dictionary<string, string?> config = CreateBaseProductionConfig();
        config[BoundProofKeyValidator.StreamReadPrivateKeyConfigKey] = badKey;
        if (trustedAdmissionWithInMemoryCommands)
        {
            config["Memories:Testing:UseInMemoryCommandStore"] = "true";
            config["TrustedInternalAdmission:Enabled"] = "true";
        }

        var commandCapture = new MemoriesGatewayCapturingHandler();
        var readCapture = new MemoriesGatewayCapturingHandler();
        WebApplicationBuilder builder = CreateComposedBuilder(config, new CapturingAuditLoggerProvider(), commandCapture, readCapture, tenantActor: null);
        await using WebApplication app = builder.Build();

        OptionsValidationException ex = await Should.ThrowAsync<OptionsValidationException>(() => app.StartAsync(ct));
        ex.Message.ShouldContain(BoundProofKeyValidator.StreamReadPrivateKeyConfigKey, Shouldly.Case.Sensitive);
        ex.Message.ShouldNotContain(canary, Shouldly.Case.Sensitive);
        commandCapture.CallCount.ShouldBe(0);
        readCapture.CallCount.ShouldBe(0);
    }

    [Theory]
    [InlineData("invalid-base64", false)]
    [InlineData("non-pkcs8-der", false)]
    [InlineData("trailing-bytes", false)]
    [InlineData("rsa-1024", false)]
    [InlineData("ecdsa-pkcs8", false)]
    [InlineData("oversize", false)]
    [InlineData("trailing-bytes", true)]
    [InlineData("rsa-1024", true)]
    public async Task Startup_AbortsOnInvalidBoundCommandKey_WithoutDisclosingKeyMaterial(
        string faultKind,
        bool legacyPrefix)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (string badKey, string canary) = CreateInvalidKeyMaterial(faultKind);
        string expectedKeyName = legacyPrefix
            ? BoundProofKeyValidator.LegacyCommandPrivateKeyConfigKey
            : BoundProofKeyValidator.CommandPrivateKeyConfigKey;

        Dictionary<string, string?> config = CreateBaseProductionConfig();
        config[expectedKeyName] = badKey;

        var commandCapture = new MemoriesGatewayCapturingHandler();
        var readCapture = new MemoriesGatewayCapturingHandler();

        Exception ex = await Should.ThrowAsync<Exception>(async () =>
        {
            WebApplicationBuilder builder = CreateComposedBuilder(config, new CapturingAuditLoggerProvider(), commandCapture, readCapture, tenantActor: null);
            await using WebApplication app = builder.Build();
            await app.StartAsync(ct);
        });

        (ex is InvalidOperationException or OptionsValidationException).ShouldBeTrue($"Unexpected exception type: {ex.GetType().FullName}");
        ex.Message.ShouldContain(expectedKeyName, Shouldly.Case.Sensitive);
        ex.Message.ShouldNotContain(canary, Shouldly.Case.Sensitive);
        commandCapture.CallCount.ShouldBe(0);
        readCapture.CallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Startup_AbortsWhenBoundStreamReadAndBoundCommandKeysDiffer_WithoutDisclosingKeyMaterial()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RSA rsaA = RSA.Create(2048);
        using RSA rsaB = RSA.Create(2048);
        string keyA = Convert.ToBase64String(rsaA.ExportPkcs8PrivateKey());
        string keyB = Convert.ToBase64String(rsaB.ExportPkcs8PrivateKey());
        string spkiA = Convert.ToBase64String(rsaA.ExportSubjectPublicKeyInfo());
        string spkiB = Convert.ToBase64String(rsaB.ExportSubjectPublicKeyInfo());

        Dictionary<string, string?> config = CreateBaseProductionConfig();
        config[BoundProofKeyValidator.StreamReadPrivateKeyConfigKey] = keyA;
        config[BoundProofKeyValidator.CommandPrivateKeyConfigKey] = keyB;

        var commandCapture = new MemoriesGatewayCapturingHandler();
        var readCapture = new MemoriesGatewayCapturingHandler();
        WebApplicationBuilder builder = CreateComposedBuilder(config, new CapturingAuditLoggerProvider(), commandCapture, readCapture, tenantActor: null);
        await using WebApplication app = builder.Build();

        OptionsValidationException ex = await Should.ThrowAsync<OptionsValidationException>(() => app.StartAsync(ct));
        ex.Message.ShouldContain(BoundProofKeyValidator.StreamReadPrivateKeyConfigKey, Shouldly.Case.Sensitive);
        ex.Message.ShouldContain(BoundProofKeyValidator.CommandPrivateKeyConfigKey, Shouldly.Case.Sensitive);
        ex.Message.ShouldNotContain(keyA[..24], Shouldly.Case.Sensitive);
        ex.Message.ShouldNotContain(keyB[..24], Shouldly.Case.Sensitive);
        ex.Message.ShouldNotContain(spkiA[..24], Shouldly.Case.Sensitive);
        ex.Message.ShouldNotContain(spkiB[..24], Shouldly.Case.Sensitive);
        commandCapture.CallCount.ShouldBe(0);
        readCapture.CallCount.ShouldBe(0);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   \t ", false)]
    [InlineData(null, true)]
    public async Task AbsentOrWhitespaceStreamReadKey_BootsWithSingleStartupWarningAndFailsClosedWithZeroHttpDispatch(
        string? streamReadKey,
        bool configureValidCommandKey)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RSA commandRsa = RSA.Create(2048);
        string commandPkcs8 = Convert.ToBase64String(commandRsa.ExportPkcs8PrivateKey());

        Dictionary<string, string?> config = CreateBaseProductionConfig();
        if (streamReadKey is not null)
        {
            config[BoundProofKeyValidator.StreamReadPrivateKeyConfigKey] = streamReadKey;
        }

        if (configureValidCommandKey)
        {
            config[BoundProofKeyValidator.CommandPrivateKeyConfigKey] = commandPkcs8;
        }

        var logs = new CapturingAuditLoggerProvider();
        var commandCapture = new MemoriesGatewayCapturingHandler();
        var readCapture = new MemoriesGatewayCapturingHandler();

        await using WebApplication app = await StartComposedHostAsync(config, logs, commandCapture, readCapture, tenantActor: null, ct);
        try
        {
            AuditLogCapture startupWarning = logs.Captures
                .Where(static c => c.Category == typeof(BoundStreamReadKeyMissingWarning).FullName)
                .ShouldHaveSingleItem();
            startupWarning.Level.ShouldBe(LogLevel.Warning);
            startupWarning.EventId.ShouldBe(34301);
            startupWarning.Message.ShouldContain(BoundProofKeyValidator.StreamReadPrivateKeyConfigKey, Shouldly.Case.Sensitive);
            startupWarning.Message.ShouldContain(BoundProofKeyValidator.StreamReadPrivateKeyEnvVar, Shouldly.Case.Sensitive);
            startupWarning.Message.ShouldNotContain(commandPkcs8[..24], Shouldly.Case.Sensitive);

            // Tenant read fails closed with zero HTTP dispatch and logs secret-safe/tenant-safe B3-F36 diagnostic warning.
            IAuthoritativeEventStreamReader tenantReader = app.Services.GetRequiredService<IAuthoritativeEventStreamReader>();
            AuthoritativeStreamReadResult tenantResult = await tenantReader.ReadAsync(
                new AggregateIdentity("tenant-a", MemoriesDomain.Tenants, "tenant-a"), ct);
            tenantResult.IsAuthoritative.ShouldBeFalse();
            tenantResult.Stream.ShouldBeNull();
            readCapture.CallCount.ShouldBe(0);

            AuditLogCapture tenantReadWarning = logs.Captures
                .Where(static c => c.Category == typeof(LoggingAuthoritativeEventStreamReader).FullName && c.EventId == 34305)
                .ShouldHaveSingleItem();
            tenantReadWarning.Level.ShouldBe(LogLevel.Warning);
            tenantReadWarning.Message.ShouldContain(MemoriesDomain.Tenants, Shouldly.Case.Sensitive);
            tenantReadWarning.Message.ShouldNotContain("tenant-a", Shouldly.Case.Sensitive);
            tenantReadWarning.Message.ShouldNotContain(commandPkcs8[..24], Shouldly.Case.Sensitive);

            // Case/unit projection read fails closed with zero HTTP dispatch and logs B3-F36 diagnostic warnings.
            IAcceptedProjectionRevisionReader projectionReader = app.Services.GetRequiredService<IAcceptedProjectionRevisionReader>();
            AcceptMemoryUnitIngestionCommand acceptCommand = CreateAcceptCommand("tenant-a", "case-1", "unit-1");
            (ProjectionRevision? revision, bool refused) = await projectionReader.ReadAsync(acceptCommand, "op-absent-1", "actor-a", ct);
            revision.ShouldBeNull();
            refused.ShouldBeFalse();
            readCapture.CallCount.ShouldBe(0);

            AuditLogCapture proofMissingWarning = logs.Captures
                .Where(static c => c.Category == typeof(MemoryUnitStreamReadProofSource).FullName && c.EventId == 34303)
                .ShouldHaveSingleItem();
            proofMissingWarning.Level.ShouldBe(LogLevel.Warning);
            proofMissingWarning.Message.ShouldContain(BoundProofKeyValidator.StreamReadPrivateKeyConfigKey, Shouldly.Case.Sensitive);
            proofMissingWarning.Message.ShouldContain(MemoriesDomain.MemoryUnits, Shouldly.Case.Sensitive);

            AuditLogCapture projectionReadWarning = logs.Captures
                .Where(static c => c.Category == typeof(LoggingAuthoritativeEventStreamReader).FullName
                    && c.EventId == 34305
                    && c.Message.Contains(MemoriesDomain.MemoryUnits, StringComparison.Ordinal))
                .ShouldHaveSingleItem();
            projectionReadWarning.Level.ShouldBe(LogLevel.Warning);
            projectionReadWarning.Message.ShouldNotContain("tenant-a", Shouldly.Case.Sensitive);
            projectionReadWarning.Message.ShouldNotContain(commandPkcs8[..24], Shouldly.Case.Sensitive);

            // When command key is also absent, command submission throws InvalidOperationException with zero HTTP dispatch.
            if (!configureValidCommandKey)
            {
                IMemoriesCommandStore commandStore = app.Services.GetRequiredService<IMemoriesCommandStore>();
                await Should.ThrowAsync<InvalidOperationException>(() =>
                    commandStore.AcceptAsync("tenant-a", new RegisterTenantCommand("tenant-a", "Synthetic", DateTimeOffset.UtcNow), "actor-a", ct));
                commandCapture.CallCount.ShouldBe(0);
            }
        }
        finally
        {
            await app.StopAsync(ct);
        }
    }

    [Theory]
    [InlineData("invalid-base64")]
    [InlineData("trailing-bytes")]
    [InlineData("rsa-1024")]
    public async Task MemoryUnitStreamReadProofSource_InvalidDirectKey_LogsDiagnosticWithoutSecretAndReturnsNull(string faultKind)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var logs = new CapturingAuditLoggerProvider();
        using ILoggerFactory factory = LoggerFactory.Create(builder => builder.AddProvider(logs));
        (string badKey, string canary) = CreateInvalidKeyMaterial(faultKind);

        var source = new MemoryUnitStreamReadProofSource(
            "memories",
            badKey,
            TimeProvider.System,
            factory.CreateLogger<MemoryUnitStreamReadProofSource>());

        string? proof = await source.IssueAsync(new StreamReadRequest("tenant-a", MemoriesDomain.MemoryUnits, "unit-1"), ct);
        proof.ShouldBeNull();

        AuditLogCapture entry = logs.Captures
            .Where(static c => c.Category == typeof(MemoryUnitStreamReadProofSource).FullName && c.EventId == 34304)
            .ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.Message.ShouldContain(BoundProofKeyValidator.StreamReadPrivateKeyConfigKey, Shouldly.Case.Sensitive);
        entry.Message.ShouldContain(MemoriesDomain.MemoryUnits, Shouldly.Case.Sensitive);
        entry.Message.ShouldNotContain(canary, Shouldly.Case.Sensitive);
    }

    [Fact]
    public async Task WhitespaceGatewayConfiguration_NormalizesToDefaultsAndSkipsEmptyInMemoryCollection()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RSA rsa = RSA.Create(2048);
        string pkcs8 = Convert.ToBase64String(rsa.ExportPkcs8PrivateKey());
        string singleSpki = Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo());

        Dictionary<string, string?> whitespaceConfig = CreateBaseProductionConfig();
        whitespaceConfig[BoundProofKeyValidator.StreamReadPrivateKeyConfigKey] = pkcs8;
        whitespaceConfig[BoundProofKeyValidator.CommandPrivateKeyConfigKey] = pkcs8;
        whitespaceConfig["Authentication:WorkloadIssuer:Workload"] = "   ";
        whitespaceConfig["EventStore:Gateway:AppId"] = "   ";
        whitespaceConfig["EventStore:CommandGateway:AppId"] = "   ";
        whitespaceConfig["EventStore:CommandGateway:Audience"] = "   ";
        whitespaceConfig["EventStore:CommandGateway:BaseAddress"] = "   ";
        whitespaceConfig["DAPR_HTTP_ENDPOINT"] = "   ";
        whitespaceConfig["DAPR_HTTP_PORT"] = "   ";
        whitespaceConfig["DAPR_API_TOKEN"] = "sidecar-token";

        var commandCapture = new MemoriesGatewayCapturingHandler();
        var readCapture = new MemoriesGatewayCapturingHandler();
        string? capturedReadProof = null;
        readCapture.CustomResponse = request =>
        {
            capturedReadProof = request.Headers.GetValues(BoundStreamReadProof.HeaderName).Single();
            return new HttpResponseMessage(HttpStatusCode.Forbidden);
        };

        await using WebApplication app = await StartComposedHostAsync(
            whitespaceConfig,
            new CapturingAuditLoggerProvider(),
            commandCapture,
            readCapture,
            tenantActor: null,
            ct);
        try
        {
            _ = await app.Services.GetRequiredService<IAuthoritativeEventStreamReader>()
                .ReadAsync(new AggregateIdentity("tenant-a", MemoriesDomain.Tenants, "tenant-a"), ct);
            readCapture.Address.ShouldBe("http://localhost:3500/api/v1/streams/read/workload");
            readCapture.AppId.ShouldBe("eventstore");
            new JsonWebToken(readCapture.Assertion!).Audiences.ShouldBe(["eventstore"]);
            new JsonWebToken(readCapture.Assertion!).GetClaim(EventStoreWorkloadAuthenticationDefaults.CallerClaimType).Value.ShouldBe("memories");
            BoundStreamReadProof.Verify(
                capturedReadProof,
                new StreamReadRequest("tenant-a", MemoriesDomain.Tenants, "tenant-a"),
                "memories",
                singleSpki,
                DateTimeOffset.UtcNow).ShouldBeTrue();

            _ = await app.Services.GetRequiredService<IMemoriesCommandStore>()
                .AcceptAsync("tenant-a", new RegisterTenantCommand("tenant-a", "Synthetic", DateTimeOffset.UtcNow), "actor-a", ct);
            commandCapture.Address.ShouldBe("http://localhost:3500/api/v1/commands/bound/workload");
            commandCapture.AppId.ShouldBe("eventstore");
            new JsonWebToken(commandCapture.Assertion!).Audiences.ShouldBe(["eventstore"]);
        }
        finally
        {
            await app.StopAsync(ct);
        }

        // B3-F38: when Gateway:AppId and Workload are already explicitly set and trimmed, no empty in-memory source is appended.
        WebApplicationBuilder explicitBuilder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        explicitBuilder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["EventStore:Gateway:AppId"] = "explicit-gw",
            ["Authentication:WorkloadIssuer:Workload"] = "explicit-workload",
            ["DAPR_HTTP_ENDPOINT"] = null,
            ["DAPR_HTTP_PORT"] = null,
        });
        int sourceCountBefore = ((IConfigurationBuilder)explicitBuilder.Configuration).Sources.Count;
        _ = explicitBuilder.AddMemoriesTenantAdmissionReader();
        ((IConfigurationBuilder)explicitBuilder.Configuration).Sources.Count.ShouldBe(sourceCountBefore);
    }

    [Theory]
    [InlineData("conflicting-legacy-appid")]
    [InlineData("malformed-legacy-invoke")]
    [InlineData("malformed-base-address")]
    [InlineData("non-http-base-address")]
    [InlineData("query-in-base-address")]
    [InlineData("malformed-dapr-endpoint")]
    [InlineData("https-dapr-endpoint")]
    [InlineData("path-in-dapr-endpoint")]
    [InlineData("non-numeric-dapr-port")]
    [InlineData("out-of-range-dapr-port")]
    [InlineData("base-address-with-invalid-dapr-port")]
    [InlineData("invalid-gateway-appid")]
    [InlineData("invalid-command-gateway-appid")]
    public async Task InvalidOrConflictingGatewayRouting_FailsFastWithZeroDispatch(string scenario)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Dictionary<string, string?> config = CreateBaseProductionConfig();

        switch (scenario)
        {
            case "conflicting-legacy-appid":
                config["EventStore:CommandGateway:BaseAddress"] = "http://sidecar.invalid/proxy/v1.0/invoke/owned-gateway/method/";
                config["EventStore:CommandGateway:AppId"] = "other-gateway";
                break;
            case "malformed-legacy-invoke":
                config["EventStore:CommandGateway:BaseAddress"] = "http://sidecar.invalid/v1.0/invoke/owned-gateway/wrong/";
                break;
            case "malformed-base-address":
                config["EventStore:CommandGateway:BaseAddress"] = "not a valid uri";
                break;
            case "non-http-base-address":
                config["EventStore:CommandGateway:BaseAddress"] = "ftp://configured.invalid/target";
                break;
            case "query-in-base-address":
                config["EventStore:CommandGateway:BaseAddress"] = "http://configured.invalid/target?x=1";
                break;
            case "malformed-dapr-endpoint":
                config["DAPR_HTTP_ENDPOINT"] = "not a valid uri";
                break;
            case "https-dapr-endpoint":
                config["DAPR_HTTP_ENDPOINT"] = "https://localhost:3500/";
                break;
            case "path-in-dapr-endpoint":
                config["DAPR_HTTP_ENDPOINT"] = "http://localhost:3500/extra";
                break;
            case "non-numeric-dapr-port":
                config["DAPR_HTTP_PORT"] = "not-a-port";
                break;
            case "out-of-range-dapr-port":
                config["DAPR_HTTP_PORT"] = "70000";
                break;
            case "base-address-with-invalid-dapr-port":
                config["EventStore:CommandGateway:BaseAddress"] = "http://configured.invalid/target";
                config["DAPR_HTTP_PORT"] = "not-a-port";
                break;
            case "invalid-gateway-appid":
                config["EventStore:Gateway:AppId"] = "bad/app";
                break;
            case "invalid-command-gateway-appid":
                config["EventStore:CommandGateway:AppId"] = "bad app";
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null);
        }

        var commandCapture = new MemoriesGatewayCapturingHandler();
        var readCapture = new MemoriesGatewayCapturingHandler();

        Exception ex = await Should.ThrowAsync<Exception>(async () =>
        {
            WebApplicationBuilder builder = CreateComposedBuilder(config, new CapturingAuditLoggerProvider(), commandCapture, readCapture, tenantActor: null);
            await using WebApplication app = builder.Build();
            await app.StartAsync(ct);
        });

        (ex is InvalidOperationException or OptionsValidationException).ShouldBeTrue($"Unexpected exception type: {ex.GetType().FullName}");
        commandCapture.CallCount.ShouldBe(0);
        readCapture.CallCount.ShouldBe(0);
    }

    [Fact]
    public async Task InMemoryCommandStoreMode_WithoutTrustedAdmission_DoesNotEmitMissingKeyWarning()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Dictionary<string, string?> config = CreateBaseProductionConfig();
        config["Memories:Testing:UseInMemoryCommandStore"] = "true";

        var logs = new CapturingAuditLoggerProvider();
        await using WebApplication app = await StartComposedHostAsync(
            config,
            logs,
            new MemoriesGatewayCapturingHandler(),
            new MemoriesGatewayCapturingHandler(),
            tenantActor: null,
            ct);
        try
        {
            app.Services.GetRequiredService<IMemoriesCommandStore>().ShouldBeOfType<InMemoryMemoriesCommandStore>();
            app.Services.GetRequiredService<IAcceptedProjectionRevisionReader>().ShouldBeOfType<InMemoryMemoriesCommandStore>();
            logs.Captures.ShouldNotContain(static c => c.Category == typeof(BoundStreamReadKeyMissingWarning).FullName);
        }
        finally
        {
            await app.StopAsync(ct);
        }
    }

    private static Dictionary<string, string?> CreateBaseProductionConfig()
        => new(StringComparer.OrdinalIgnoreCase)
        {
            ["ConnectionStrings:redis"] = "localhost:0,abortConnect=false,connectTimeout=1",
            ["ConnectionStrings:falkordb"] = "localhost:0,abortConnect=false,connectTimeout=1",
            ["Authentication:JwtBearer:Issuer"] = DefaultIssuer,
            ["Authentication:JwtBearer:Audience"] = DefaultAudience,
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
            ["Authentication:JwtBearer:SigningKey"] = DefaultSigningKey,
            ["Authentication:JwtBearer:RequireHttpsMetadata"] = "false",
            ["Memories:Testing:UseInMemoryCommandStore"] = "false",
            ["DAPR_HTTP_ENDPOINT"] = null,
            ["DAPR_HTTP_PORT"] = null,
        };

    private static WebApplicationBuilder CreateComposedBuilder(
        Dictionary<string, string?> configuration,
        CapturingAuditLoggerProvider logs,
        MemoriesGatewayCapturingHandler commandCapture,
        MemoriesGatewayCapturingHandler readCapture,
        ITenantConfigurationActor? tenantActor)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development,
        });
        builder.Configuration.AddInMemoryCollection(configuration);
        builder.Logging.AddProvider(logs);
        builder.AddMemoriesServerServices();

        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(Substitute.For<IDatabase>());
        IConnectionMultiplexer falkor = Substitute.For<IConnectionMultiplexer>();
        falkor.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(Substitute.For<IDatabase>());
        builder.Services.AddKeyedSingleton<IConnectionMultiplexer>("redis", (_, _) => redis);
        builder.Services.AddKeyedSingleton<IConnectionMultiplexer>("falkordb", (_, _) => falkor);

        builder.Services.RemoveAll<DaprClient>();
        builder.Services.AddSingleton(Substitute.For<DaprClient>());

        IActorProxyFactory actorProxyFactory = Substitute.For<IActorProxyFactory>();
        WorkAdmissionActorSubstitute.Install(actorProxyFactory);
        if (tenantActor is not null)
        {
            actorProxyFactory.CreateActorProxy<ITenantConfigurationActor>(
                Arg.Any<ActorId>(),
                nameof(TenantConfigurationActor)).Returns(tenantActor);
        }

        builder.Services.RemoveAll<IActorProxyFactory>();
        builder.Services.AddSingleton(actorProxyFactory);

        builder.Services.RemoveInfrastructureHostedServices();

        builder.Services.AddHttpClient<IEventStoreGatewayClient, EventStoreGatewayClient>(nameof(IEventStoreGatewayClient))
            .ConfigurePrimaryHttpMessageHandler(() => commandCapture);
        builder.Services.AddHttpClient(AuthoritativeSourceHttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => readCapture);

        return builder;
    }

    private static async Task<WebApplication> StartComposedHostAsync(
        Dictionary<string, string?> configuration,
        CapturingAuditLoggerProvider logs,
        MemoriesGatewayCapturingHandler commandCapture,
        MemoriesGatewayCapturingHandler readCapture,
        ITenantConfigurationActor? tenantActor,
        CancellationToken cancellationToken)
    {
        WebApplicationBuilder builder = CreateComposedBuilder(configuration, logs, commandCapture, readCapture, tenantActor);
        WebApplication app = builder.Build();
        await app.StartAsync(cancellationToken).ConfigureAwait(false);
        return app;
    }

    private static (string RawKey, string Canary) CreateInvalidKeyMaterial(string faultKind)
    {
        switch (faultKind)
        {
            case "invalid-base64":
                const string badBase64 = "!!!not-valid-base64-canary-019283!!!";
                return (badBase64, "canary-019283");
            case "non-pkcs8-der":
                string randomDer = Convert.ToBase64String([0x30, 0x06, 0x02, 0x01, 0x01, 0x02, 0x01, 0x02, 0xAA, 0xBB, 0xCC, 0xDD]);
                return (randomDer, randomDer);
            case "trailing-bytes":
                using (RSA rsa = RSA.Create(2048))
                {
                    byte[] pkcs8 = rsa.ExportPkcs8PrivateKey();
                    byte[] withTrailing = [.. pkcs8, 0x00];
                    string encoded = Convert.ToBase64String(withTrailing);
                    return (encoded, encoded[..24]);
                }

            case "rsa-1024":
                using (RSA weakRsa = RSA.Create(1024))
                {
                    string encoded = Convert.ToBase64String(weakRsa.ExportPkcs8PrivateKey());
                    return (encoded, encoded[..24]);
                }

            case "ecdsa-pkcs8":
                using (ECDsa ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256))
                {
                    string encoded = Convert.ToBase64String(ecdsa.ExportPkcs8PrivateKey());
                    return (encoded, encoded[..24]);
                }

            case "oversize":
                string oversize = new('A', BoundProofKeyValidator.MaximumEncodedKeyLength + 4);
                return (oversize, oversize[..32]);
            default:
                throw new ArgumentOutOfRangeException(nameof(faultKind), faultKind, null);
        }
    }

    private static AcceptMemoryUnitIngestionCommand CreateAcceptCommand(string tenantId, string caseId, string unitId)
        => new(
            tenantId,
            caseId,
            unitId,
            "ingest-file",
            "tok-bound-1",
            "file:///bound.txt",
            SourceType.File,
            "text/plain",
            "actor-a",
            new string('a', 64),
            12,
            "cause-1",
            "corr-1",
            new string('e', 64));

    private static HttpResponseMessage CreateStreamPageResponse(
        StreamReadRequest request,
        object domainEvent,
        string operationId,
        string actorId,
        DateTimeOffset timestamp)
    {
        var identity = new AggregateIdentity(request.Tenant, request.Domain, request.AggregateId!);
        const string incarnation = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
        const string messageId = "event-1";
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(domainEvent, JsonSerializerOptions.Web);
        string eventTypeName = domainEvent.GetType().FullName!;
        string eventDigest = Convert.ToHexStringLower(SHA256.HashData(payload));
        NativeSourceProof seed = NativeSourceProofCodec.CreateSeed(identity, incarnation);
        NativeSourceProof nativeProof = NativeSourceProofCodec.ExtendDigest(seed, identity, 1, messageId, eventDigest);

        bool headOnly = request.ToSequence == 0;
        StreamReadEvent[] events = headOnly
            ? []
            :
            [
                new StreamReadEvent(1, eventTypeName, payload, "json", 1, messageId, operationId, null, timestamp, actorId)
                {
                    NativeEventDigest = eventDigest,
                },
            ];
        var metadata = new StreamReadMetadata(
            FromSequence: request.FromSequence,
            ToSequence: request.ToSequence,
            LastSequenceReturned: headOnly ? null : 1,
            LatestSequence: 1,
            EventCount: events.Length,
            IsTruncated: false,
            NextContinuationToken: null)
        {
            NativeProof = nativeProof,
        };
        var page = new StreamReadPage(request.Tenant, request.Domain, request.AggregateId!, events, metadata);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(page, options: JsonSerializerOptions.Web),
        };
    }
}
