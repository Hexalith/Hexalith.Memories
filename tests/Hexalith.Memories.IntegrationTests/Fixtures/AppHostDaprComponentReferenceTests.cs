// <copyright file="AppHostDaprComponentReferenceTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Fixtures;

using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;

using CommunityToolkit.Aspire.Hosting.Dapr;

using Hexalith.Memories.AppHost;
using Hexalith.Memories.TestHelpers.Process;

using Microsoft.Extensions.Configuration;

using Shouldly;

/// <summary>
/// Builds, but never starts, the AppHost model and verifies the Dapr component wiring of every sidecar.
/// The CommunityToolkit Dapr lifecycle hook reads component references only from the sidecar resource,
/// so a reference left on a project resource would be silently ignored.
/// </summary>
[Trait("Category", "Integration")]
public sealed class AppHostDaprComponentReferenceTests
{
    private static readonly Dictionary<string, string[]> _expectedSidecarComponents = new(StringComparer.Ordinal)
    {
        ["eventstore"] = ["pubsub", "statestore"],
        ["memories"] = ["access-telemetry-config", "access-telemetry-secrets", "llm", "pubsub", "secretstore", "statestore"],
        ["memories-access-telemetry"] = ["access-telemetry-config", "access-telemetry-secrets", "access-telemetry-store"],
        ["memories-access-telemetry-clock"] = ["access-telemetry-secrets"],
        ["memories-mcp"] = [],
    };

    [Fact]
    public async Task AppHosts_WithIdenticalAppIds_OwnSeparateComponentFiles()
    {
        using EnvVarScope appId = EnvVarScope.Set("MEMORIES_DAPR_APP_ID", $"memories-shared-{Guid.NewGuid():N}");
        using EnvVarScope keycloak = EnvVarScope.Set("EnableKeycloak", "false");
        using EnvVarScope ports = EnvVarScope.Set("MEMORIES_ASPIRE_RANDOMIZE_PROJECT_PORTS", "true");
        await using IDistributedApplicationTestingBuilder first = await DistributedApplicationTestingBuilder
            .CreateAsync<Projects.Hexalith_Memories_AppHost>();
        string stateStorePath = StateStorePath(first);
        await using (IDistributedApplicationTestingBuilder second = await DistributedApplicationTestingBuilder
            .CreateAsync<Projects.Hexalith_Memories_AppHost>())
        {
            string secondPath = StateStorePath(second);
            Path.GetDirectoryName(secondPath).ShouldNotBe(Path.GetDirectoryName(stateStorePath));
            File.Exists(secondPath).ShouldBeTrue();
        }

        File.Exists(stateStorePath).ShouldBeTrue();
        File.Exists(Path.Combine(Path.GetDirectoryName(stateStorePath)!, "llm.yaml")).ShouldBeTrue();

        static string StateStorePath(IDistributedApplicationTestingBuilder builder)
            => builder.Resources.OfType<IDaprComponentResource>()
                .Single(resource => resource.Name == "statestore").Options!.LocalPath!;
    }

    [Fact]
    public async Task DaprComponentReferences_AreDeclaredOnlyOnTheExpectedSidecars()
    {
        using EnvVarScope aspNetCoreEnvironment = EnvVarScope.Set("ASPNETCORE_ENVIRONMENT", "Development");
        using EnvVarScope dotNetEnvironment = EnvVarScope.Set("DOTNET_ENVIRONMENT", "Development");
        using EnvVarScope enableKeycloak = EnvVarScope.Set("EnableKeycloak", "false");
        using EnvVarScope randomizePorts = EnvVarScope.Set("MEMORIES_ASPIRE_RANDOMIZE_PROJECT_PORTS", "true");

        await using IDistributedApplicationTestingBuilder builder = await DistributedApplicationTestingBuilder
            .CreateAsync<Projects.Hexalith_Memories_AppHost>();

        // Inspect the declarations before Aspire's build lifecycle can add generated resources.
        IResource[] resources = [.. builder.Resources];
        IResource[] sidecarOwners = [.. resources.Where(static r => r.Annotations.OfType<DaprSidecarAnnotation>().Any())];
        sidecarOwners.Select(static r => r.Name).Order(StringComparer.Ordinal)
            .ShouldBe(_expectedSidecarComponents.Keys.Order(StringComparer.Ordinal));

        foreach (IResource owner in sidecarOwners)
        {
            IDaprSidecarResource sidecar = owner.Annotations.OfType<DaprSidecarAnnotation>().ShouldHaveSingleItem().Sidecar;
            string[] componentNames = [.. sidecar.Annotations
                .OfType<DaprComponentReferenceAnnotation>()
                .Select(static a => a.Component.Name)
                .Order(StringComparer.Ordinal)];
            componentNames.ShouldBe(
                _expectedSidecarComponents[owner.Name],
                $"Dapr sidecar of '{owner.Name}' must reference exactly its owned components.");
        }

        resources
            .Where(static r => r is not IDaprSidecarResource)
            .Where(static r => r.Annotations.OfType<DaprComponentReferenceAnnotation>().Any())
            .Select(static r => r.Name)
            .ShouldBeEmpty("Only sidecar resources may carry Dapr component references.");

        await using DistributedApplication app = await builder.BuildAsync();
    }

    [Theory]
    [InlineData("enabled", true)]
    [InlineData("disabled", false)]
    public async Task DaprTokens_AreSecretParametersOnExactlyTheDeclaredApplicationsAndSidecars(string mode, bool enabled)
    {
        using EnvVarScope aspNetCoreEnvironment = EnvVarScope.Set("ASPNETCORE_ENVIRONMENT", "Development");
        using EnvVarScope dotNetEnvironment = EnvVarScope.Set("DOTNET_ENVIRONMENT", "Development");
        using EnvVarScope enableKeycloak = EnvVarScope.Set("EnableKeycloak", "false");
        using EnvVarScope randomizePorts = EnvVarScope.Set("MEMORIES_ASPIRE_RANDOMIZE_PROJECT_PORTS", "true");
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using IDistributedApplicationTestingBuilder builder = await DistributedApplicationTestingBuilder
            .CreateAsync<Projects.Hexalith_Memories_AppHost>(
                [],
                (_, settings) =>
                {
                    var initial = new ConfigurationManager();
                    initial.AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        [DaprApiTokenConfiguration.ScopedModeKey] = mode,
                        [DaprApiTokenConfiguration.ScopedDaprTokenKey] = "synthetic-sidecar",
                        [DaprApiTokenConfiguration.ScopedAppTokenKey] = "synthetic-application",
                    });
                    settings.Configuration = initial;
                },
                cancellationToken);

        IResource[] resources = [.. builder.Resources];
        var intended = new HashSet<IResource>(ReferenceEqualityComparer.Instance);
        foreach (IResource owner in resources.Where(resource => _expectedSidecarComponents.ContainsKey(resource.Name)))
        {
            intended.Add(owner);
            intended.Add(owner.Annotations.OfType<DaprSidecarAnnotation>().ShouldHaveSingleItem().Sidecar);
        }

        intended.Count.ShouldBe(2 * _expectedSidecarComponents.Count);
        var execution = new DistributedApplicationExecutionContext(new DistributedApplicationExecutionContextOptions(DistributedApplicationOperation.Run));
        foreach (IResource resource in resources.Concat(intended).Distinct())
        {
            var environment = new Dictionary<string, object>(StringComparer.Ordinal);
            var context = new EnvironmentCallbackContext(execution, resource, environment, cancellationToken);
            foreach (EnvironmentCallbackAnnotation callback in resource.Annotations.OfType<EnvironmentCallbackAnnotation>())
            {
                await callback.Callback(context);
            }

            bool expectsTokens = enabled && intended.Contains(resource);
            await AssertScopeAsync(DaprApiTokenConfiguration.DaprTokenVariable, "dapr-api-token", "synthetic-sidecar");
            await AssertScopeAsync(DaprApiTokenConfiguration.AppTokenVariable, "dapr-app-api-token", "synthetic-application");

            async Task AssertScopeAsync(string variable, string parameterName, string expectedValue)
            {
                environment.TryGetValue(variable, out object? value).ShouldBe(expectsTokens, resource.Name);
                if (expectsTokens)
                {
                    var parameter = value.ShouldBeOfType<ParameterResource>();
                    parameter.Name.ShouldBe(parameterName);
                    parameter.Secret.ShouldBeTrue();
                    string.Equals(await parameter.GetValueAsync(cancellationToken), expectedValue, StringComparison.Ordinal)
                        .ShouldBeTrue($"The scoped value for {variable} on {resource.Name} must match the configured input.");
                }
            }
        }
    }
}
