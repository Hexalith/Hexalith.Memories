// <copyright file="TenantProvisioningGrantReceiptTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.EventStoreIntegration;

#if HEXALITH_EVENTSTORE_MULTI_DOMAIN_WORKLOAD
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
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.EventStore.Domain.Results;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Hosting;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Tests.Hosting;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;

using NSubstitute;
using Shouldly;

/// <summary>Exercises the gateway proof and the provisioning receipt through the real command adapter.</summary>
public sealed class TenantProvisioningGrantReceiptTests
{
    [Theory]
    [InlineData(true, "exact")]
    [InlineData(false, "exact")]
    [InlineData(true, "case")]
    [InlineData(false, "missing")]
    public async Task GatewayCommandAndReceiptAreBoundToTheExactGrant(bool hasMembers, string responseKind)
    {
        const string tenant = "tenant-a";
        const string principal = "system:provision-operator";
        const string instance = "provision-tenant-a-1";
        DateTimeOffset now = DateTimeOffset.UtcNow;
        using RSA rsa = RSA.Create(2048);
        string publicKey = Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo());
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Authentication:JwtBearer:Issuer"] = "synthetic-issuer",
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
            ["Authentication:JwtBearer:SigningKey"] = "synthetic-signing-key-with-at-least-32-bytes",
            ["Authentication:WorkloadIssuer:Workload"] = "memories",
            ["EventStore:CommandGateway:BaseAddress"] = "http://configured.invalid/target/",
            ["EventStore:CommandGateway:BoundCommand:PrivateKeyPkcs8Base64"] = Convert.ToBase64String(rsa.ExportPkcs8PrivateKey()),
        });
        builder.AddMemoriesEventStoreGateway();
        var capture = new MemoriesGatewayCapturingHandler();
        builder.Services.AddHttpClient<IEventStoreGatewayClient, EventStoreGatewayClient>()
            .ConfigurePrimaryHttpMessageHandler(() => capture);
        await using ServiceProvider services = builder.Services.BuildServiceProvider();
        var store = new EventStoreMemoriesCommandStore(services.GetRequiredService<IEventStoreGatewayClient>(),
            services.GetRequiredService<IEventStoreGatewayBoundCommandProofSource>());

        var command = new RegisterTenantCommand(tenant, "Synthetic", now)
        {
            InitiatingPrincipal = principal,
            InitiatingIdentityFingerprint = new string('A', 64),
            OperatorArtifactRevision = 42,
            ProvisioningAttemptId = instance,
            GrantAppIds = hasMembers ? ["App-a", "worker-b"] : [],
        };
        capture.CustomResponse = _ =>
        {
            BoundWorkloadCommandRequest request = JsonSerializer.Deserialize<BoundWorkloadCommandRequest>(
                capture.Body!, JsonSerializerOptions.Web).ShouldNotBeNull();
            request.PrincipalId.ShouldBe(principal);
            var assertion = new JsonWebToken(capture.Assertion!);
            assertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType).Value.ShouldBe(MemoriesDomain.Tenants);
            assertion.GetClaim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType).Value.ShouldBe(tenant);
            BoundWorkloadCommandProof.Verify(request, capture.CommandProof, "memories", publicKey, DateTimeOffset.UtcNow).ShouldBeTrue();
            RegisterTenantCommand payload = request.Command.Payload.Deserialize<RegisterTenantCommand>(JsonSerializerOptions.Web).ShouldNotBeNull();
            payload.GrantAppIds.ShouldBe(command.GrantAppIds);
            var altered = request with { Command = request.Command with
            {
                Payload = JsonSerializer.SerializeToElement(payload with { GrantAppIds = ["different-app"] }, JsonSerializerOptions.Web),
            } };
            BoundWorkloadCommandProof.Verify(altered, capture.CommandProof, "memories", publicKey, DateTimeOffset.UtcNow).ShouldBeFalse();
            var receipt = new TenantProvisioningReceipt(tenant, principal, 42, instance, TenantStatus.Provisioning, "Synthetic", now, false)
            {
                InitiatingIdentityFingerprint = command.InitiatingIdentityFingerprint,
                GrantAppIds = responseKind switch
                {
                    "case" => ["app-a", "worker-b"],
                    "missing" => null,
                    _ => command.GrantAppIds,
                },
            };
            return new HttpResponseMessage(HttpStatusCode.Accepted)
            {
                Content = JsonContent.Create(new SubmitCommandResponse(request.Command.MessageId!,
                    JsonSerializer.SerializeToElement(receipt, JsonSerializerOptions.Web), request.Command.MessageId)),
            };
        };

        TenantProvisioningReceipt? result = await store.CommitTenantLifecycleAsync(
            tenant, command, principal, TestContext.Current.CancellationToken);

        if (responseKind == "exact")
        {
            result.ShouldNotBeNull().GrantAppIds.ShouldBe(command.GrantAppIds);
        }
        else
        {
            result.ShouldBeNull();
        }

        capture.CallCount.ShouldBe(1);
    }

    [Theory]
    [InlineData("exact")]
    [InlineData("tenant")]
    [InlineData("base")]
    [InlineData("principal")]
    [InlineData("projection")]
    [InlineData("revision")]
    [InlineData("correlation")]
    [InlineData("rotated")]
    [InlineData("tampered")]
    [InlineData("refused")]
    public async Task GrantReceiptMustMatchTheBoundDecision(string scenario)
    {
        var command = new AmendTenantGrantCommand("tenant-a", new("id", 1, [], ["worker"]), ["worker"],
            "system:grant", new string('A', 64), 7);
        var gateway = NSubstitute.Substitute.For<IEventStoreGatewayClient>();
        var proofs = NSubstitute.Substitute.For<IEventStoreGatewayBoundCommandProofSource>();
        proofs.IssueAsync(Arg.Any<BoundWorkloadCommandRequest>(), Arg.Any<CancellationToken>()).Returns("proof");
        gateway.SubmitBoundWorkloadCommandAsync(Arg.Any<BoundWorkloadCommandRequest>(), "proof", Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var bound = call.Arg<BoundWorkloadCommandRequest>();
                bound.PrincipalId.ShouldBe(command.InitiatingPrincipal);
                bound.Command.Tenant.ShouldBe(command.TenantId);
                bound.Command.Payload.Deserialize<AmendTenantGrantCommand>(JsonSerializerOptions.Web)
                    .ShouldNotBeNull().Matches(command).ShouldBeTrue();
                var receipt = new TenantGrantAmendedEvent(command, 2, []);
                receipt = scenario switch
                {
                    "tenant" => receipt with { Amendment = command with { TenantId = "tenant-b" } },
                    "base" => receipt with { Amendment = command with { PreviousAppIds = [] } },
                    "principal" => receipt with { Amendment = command with { InitiatingPrincipal = "system:other" } },
                    "projection" => receipt with { AppIds = ["worker"] },
                    "revision" => receipt with { Revision = 3 },
                    "rotated" => receipt with { Amendment = command with { OperatorArtifactRevision = 6 } },
                    _ => receipt,
                };
                TenantGrantReceipt compact = TenantGrantReceipt.From(receipt);
                if (scenario == "tampered")
                {
                    compact = compact with { Digest = new string('A', 64) };
                }

                return new SubmitCommandResponse(bound.Command.MessageId!,
                    scenario == "refused" ? JsonSerializer.SerializeToElement(false)
                        : JsonSerializer.SerializeToElement(compact, JsonSerializerOptions.Web),
                    scenario == "correlation" ? "wrong" : bound.Command.MessageId);
            });
        var store = new EventStoreMemoriesCommandStore(gateway, proofs);
        Task<TenantGrantAmendedEvent?> commit = store.CommitGrantAmendmentAsync(command, TestContext.Current.CancellationToken);
        if (scenario is "exact" or "rotated")
        {
            (await commit).ShouldNotBeNull().Amendment.OperatorArtifactRevision.ShouldBe(scenario == "rotated" ? 6 : 7);
        }
        else if (scenario == "refused")
        {
            (await commit).ShouldBeNull();
        }
        else
        {
            await Should.ThrowAsync<TenantProvisioningProjectionException>(() => commit);
        }
    }
}
#endif
