// <copyright file="AspireOperatorSecretsFixtureTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Fixtures;

using System.Security.Claims;
using System.Text;
using System.Text.Json;

using Hexalith.Memories.Server.Authentication.OperatorArtifact;

using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using Shouldly;

/// <summary>Exercises the test-only operator authority setup without starting the Aspire topology.</summary>
[Trait("Category", "Integration")]
public sealed class AspireOperatorSecretsFixtureTests
{
    [Fact]
    public async Task WriteOperatorSecretsComponent_SeparatesProvisioningAndGrantAmendmentAuthority()
    {
        DirectoryInfo temp = Directory.CreateTempSubdirectory("memories-operator-secrets-");
        try
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            _ = AspireIngestionPipelineFixture.WriteOperatorSecretsComponent(temp.FullName, "memories-it", now);
            using JsonDocument secrets = JsonDocument.Parse(File.ReadAllText(Path.Combine(temp.FullName, "operator-secrets.json")));
            JsonProperty secret = secrets.RootElement.EnumerateObject().ShouldHaveSingleItem();
            secret.Name.ShouldBe(OperatorIdentityArtifactOptions.DefaultArtifactSecretKey);

            OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> validation =
                OperatorIdentityArtifactValidator.ParseAndValidate(secret.Value.GetString(), now);
            validation.Succeeded.ShouldBeTrue(validation.SanitizedMessage);
            ValidatedOperatorIdentityArtifact artifact = validation.Value.ShouldNotBeNull();
            artifact.Revision.ShouldBe(1L);
            artifact.RevocationMaxAgeSeconds.ShouldBe(60);
            WorkloadIdentityResolution workload = artifact.WorkloadsByAppId.Values.ShouldHaveSingleItem();
            workload.AppId.ShouldBe(AspireIngestionPipelineFixture.ProvisioningGrantAppId);
            workload.CanonicalPrincipal.ShouldBe("system:integration-grant-workload");
            workload.OperatorScoped.ShouldBeFalse();
            workload.AllowedLifecycleOperations.ShouldBeEmpty();
            artifact.RoutesByChannel.ShouldBeEmpty();
            artifact.HumanOperatorsByIdentity.Count.ShouldBe(3);
            HumanOperatorResolution lifecycle = artifact.HumanOperatorsByIdentity.Values
                .Single(human => human.CanonicalPrincipal == "system:integration-test-lifecycle-operator");
            lifecycle.OperatorScoped.ShouldBeTrue();
            lifecycle.AllowedLifecycleOperations.Order().ShouldBe(
                [OperatorLifecycleOperation.TenantVerification, OperatorLifecycleOperation.TenantDeletion]);
            JsonWebToken grantBearer = new(AspireIngestionPipelineFixture.MintGrantOperatorBearer());
            grantBearer.Claims.Any(claim => claim.Type == "tenant_id").ShouldBeFalse();
            HumanOperatorResolution amendment = artifact.HumanOperatorsByIdentity[new(grantBearer.Issuer, grantBearer.Subject)];
            amendment.OperatorScoped.ShouldBeTrue();
            amendment.CanonicalPrincipal.ShouldBe("system:integration-test-grant-operator");
            amendment.AllowedLifecycleOperations.ShouldHaveSingleItem().ShouldBe(OperatorLifecycleOperation.GrantAmendment);

            string bearer = AspireIngestionPipelineFixture.MintProvisioningOperatorBearer();
            TokenValidationResult validatedBearer = await new JsonWebTokenHandler().ValidateTokenAsync(
                bearer,
                new TokenValidationParameters
                {
                    ValidAudience = AspireIngestionPipelineFixture.ServerDevAudience,
                    ValidIssuer = AspireIngestionPipelineFixture.ServerDevIssuer,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(AspireIngestionPipelineFixture.ServerDevSigningKey)),
                    ValidateIssuerSigningKey = true,
                });
            validatedBearer.IsValid.ShouldBeTrue();
            ClaimsPrincipal operatorPrincipal = new(validatedBearer.ClaimsIdentity);
            OperatorPrincipalClaimHelper.TryExtractOperatorPrincipal(
                operatorPrincipal, "tenant_id", out OperatorPrincipalIdentity? identity, out _, out _).ShouldBeTrue();
            artifact.TryGetHumanOperator(identity, out HumanOperatorResolution? resolution).ShouldBeTrue();
            HumanOperatorResolution authorizedOperator = resolution.ShouldNotBeNull();
            authorizedOperator.OperatorScoped.ShouldBeTrue();
            authorizedOperator.CanonicalPrincipal.ShouldBe("system:integration-test-provisioning-operator");
            authorizedOperator.AllowedLifecycleOperations.ShouldHaveSingleItem().ShouldBe(OperatorLifecycleOperation.TenantProvisioning);

            JsonWebToken regularBearer = new(AspireIngestionPipelineFixture.MintServerBearer());
            artifact.TryGetHumanOperator(
                new OperatorPrincipalIdentity(regularBearer.Issuer, regularBearer.Subject), out _).ShouldBeFalse();
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    [Fact]
    public void WriteOperatorSecretsComponent_IsolatesTheManifestFromTheConfigurationAndSecretFiles()
    {
        DirectoryInfo temp = Directory.CreateTempSubdirectory("memories-operator-component-");
        try
        {
            string configPath = Path.Combine(temp.FullName, "config.yaml");
            File.WriteAllText(configPath, "kind: Configuration");

            string componentPath = AspireIngestionPipelineFixture.WriteOperatorSecretsComponent(
                temp.FullName, "memories-it", DateTimeOffset.UtcNow);
            string componentDirectory = Path.Combine(temp.FullName, "operator-secrets-component");
            componentPath.ShouldBe(Path.Combine(componentDirectory, "operator-secrets.yaml"));
            Directory.GetFileSystemEntries(componentDirectory).ShouldBe([componentPath]);
            File.Exists(Path.Combine(temp.FullName, "operator-secrets.json")).ShouldBeTrue();
            File.ReadAllText(configPath).ShouldBe("kind: Configuration");

            string manifest = File.ReadAllText(componentPath).ReplaceLineEndings("\n");
            manifest.ShouldContain("kind: Component");
            manifest.ShouldContain("name: operator-secrets");
            manifest.ShouldContain("type: secretstores.local.file");
            manifest.ShouldContain($"- name: secretsFile\n      value: {JsonSerializer.Serialize(Path.Combine(temp.FullName, "operator-secrets.json"))}");
            manifest.ShouldEndWith("scopes:\n  - \"memories-it\"");
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }
}
