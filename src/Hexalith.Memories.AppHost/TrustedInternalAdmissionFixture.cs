// <copyright file="TrustedInternalAdmissionFixture.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.AppHost;

using System.Text.Json;
using System.Text.Json.Nodes;

using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

using Hexalith.EventStore.Aspire;
using Hexalith.EventStore.Contracts.Routing;

/// <summary>Scopes the isolated Dapr mTLS fixture to an explicitly configured Aspire Testing run.</summary>
internal sealed class TrustedInternalAdmissionFixture : IDisposable
{
    private const string Section = "TrustedInternalAdmissionFixture:";
    private const string WorkloadIssuer = "https://fixture.memories.test/workload";

    /// <summary>The DomainService app ID enrolled in the fixture's gateway routes.</summary>
    internal const string DomainAppId = "memories-admission-domain";

    private readonly ParameterResource _trustAnchors;
    private readonly ParameterResource _issuerCertificate;
    private readonly ParameterResource _issuerKey;
    private readonly ParameterResource _workloadSigningKey;
    private readonly string _catalogDigestKey;
    private readonly string _workingDirectory;
    private readonly string _namespace;
    private readonly ushort _redisPort;
    private readonly RouteCatalogDeclaredInvocation[] _externalInvocations;
    private DevelopmentRouteCatalogPreparedOwner? _catalogOwner;
    private DevelopmentRouteCatalogComposition? _catalog;

    private TrustedInternalAdmissionFixture(
        IDistributedApplicationBuilder builder,
        Func<string, string?> read,
        string runtimePath,
        string sharedDaprToken,
        string sharedApplicationToken)
    {
        RuntimePath = runtimePath;
        ReceiverConfig = RequireFile(read, "ReceiverConfig");
        GatewayConfig = RequireFile(read, "GatewayConfig");
        DomainConfig = RequireFile(read, "DomainConfig");
        PeerConfig = RequireFile(read, "PeerConfig");
        PubSubComponentPath = read(Section + "PubSubComponentPath");
        PubSubBindingPath = read(Section + "PubSubBindingPath");
        PlacementAddress = read(Section + "PlacementAddress");
        SchedulerAddress = read(Section + "SchedulerAddress");
        _namespace = Require(read, "Namespace");
        if (!ushort.TryParse(Require(read, "RedisPort"), out _redisPort) || _redisPort == 0)
        {
            throw new InvalidOperationException("The trusted admission fixture requires a valid Redis port.");
        }

        _externalInvocations = JsonSerializer.Deserialize<RouteCatalogDeclaredInvocation[]>(
            Require(read, "ReceiverInvocations"), JsonSerializerOptions.Web)
            ?? throw new InvalidOperationException("The receiver requires explicit test invocations.");
        string credentials = Require(read, "CredentialsDirectory");
        _workingDirectory = Path.GetFullPath(credentials);
        _catalogDigestKey = Require(read, "CatalogDigestKey");
        string receiverToken = Require(read, "ReceiverChannelToken");
        string workerToken = Require(read, "WorkerApiToken");
        if (receiverToken.Length < 32 || workerToken.Length < 32
            || receiverToken == sharedApplicationToken || receiverToken == sharedDaprToken
            || workerToken == sharedApplicationToken || workerToken == sharedDaprToken || workerToken == receiverToken)
        {
            throw new InvalidOperationException("The trusted admission fixture requires separate receiver app and worker API tokens.");
        }

        _trustAnchors = builder.AddParameter(
            "trusted-admission-trust-anchors", File.ReadAllText(Path.Combine(credentials, "ca.crt")), secret: true).Resource;
        _issuerCertificate = builder.AddParameter(
            "trusted-admission-issuer-cert", File.ReadAllText(Path.Combine(credentials, "issuer.crt")), secret: true).Resource;
        _issuerKey = builder.AddParameter(
            "trusted-admission-issuer-key", File.ReadAllText(Path.Combine(credentials, "issuer.key")), secret: true).Resource;
        ReceiverChannelToken = builder.AddParameter(
            "trusted-admission-receiver-token", receiverToken, secret: true).Resource;
        WorkerApiToken = builder.AddParameter(
            "trusted-admission-worker-api-token", workerToken, secret: true).Resource;
        _workloadSigningKey = builder.AddParameter(
            "trusted-admission-workload-key", Require(read, "WorkloadSigningKey"), secret: true).Resource;
    }

    /// <summary>Gets the fixture's Dapr CLI runtime root containing its sidecar launcher.</summary>
    internal string RuntimePath { get; }

    /// <summary>Gets the receiving Memories sidecar's access-control configuration.</summary>
    internal string ReceiverConfig { get; }

    /// <summary>Gets the gateway sidecar's access-control configuration.</summary>
    internal string GatewayConfig { get; }

    /// <summary>Gets the DomainService sidecar's access-control configuration.</summary>
    internal string DomainConfig { get; }

    /// <summary>Gets the common mTLS configuration for the rest of the fixture.</summary>
    internal string PeerConfig { get; }

    /// <summary>Gets the optional scoped fixture-only broker component manifest.</summary>
    internal string? PubSubComponentPath { get; }

    /// <summary>Gets the corresponding application transport binding.</summary>
    internal string? PubSubBindingPath { get; }

    /// <summary>Gets the fixture's isolated placement endpoint, when supplied.</summary>
    internal string? PlacementAddress { get; }

    /// <summary>Gets the fixture's isolated scheduler endpoint, when supplied.</summary>
    internal string? SchedulerAddress { get; }

    /// <summary>Gets the application token available only to the receiver and its local sidecar.</summary>
    internal ParameterResource ReceiverChannelToken { get; }

    /// <summary>Gets the SDK API token available only to the worker and its local sidecar.</summary>
    internal ParameterResource WorkerApiToken { get; }

    /// <summary>Loads the optional fixture from the Aspire Testing in-memory provider.</summary>
    internal static TrustedInternalAdmissionFixture? Read(
        IDistributedApplicationBuilder builder,
        Func<string, string?> read,
        string? sharedDaprToken,
        string? sharedApplicationToken)
    {
        string? runtimePath = read(Section + "RuntimePath");
        if (runtimePath is null)
        {
            return null;
        }

        string daprd = OperatingSystem.IsWindows() ? "daprd.exe" : "daprd";
        if (string.IsNullOrWhiteSpace(sharedDaprToken) || string.IsNullOrWhiteSpace(sharedApplicationToken)
            || !File.Exists(Path.Combine(runtimePath, ".dapr", "bin", daprd)))
        {
            throw new InvalidOperationException("The trusted admission fixture requires scoped Dapr tokens and its local runtime.");
        }

        return new(builder, read, runtimePath, sharedDaprToken, sharedApplicationToken);
    }

    /// <summary>Shares the fixture's actor state store with its EventStore Gateway.</summary>
    internal void AllowGatewayStateStore(string path, string memoriesAppId, string gatewayAppId)
    {
        string component = File.ReadAllText(path);
        string expectedScope = $"\nscopes:\n  - {memoriesAppId}";
        if (!component.ReplaceLineEndings("\n").EndsWith(expectedScope, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The generated state store has an unexpected application scope.");
        }

        OpenBaoProtectedFileSystem.WriteAllTextAtomically(path, $"{component}\n  - {gatewayAppId}");
    }

    /// <summary>Applies the test CA and namespace to a sidecar process.</summary>
    internal void ConfigureSidecar(IResource resource)
        => resource.Annotations.Add(new EnvironmentCallbackAnnotation(context =>
        {
            context.EnvironmentVariables["NAMESPACE"] = _namespace;
            context.EnvironmentVariables["DAPR_TRUST_ANCHORS"] = _trustAnchors;
            context.EnvironmentVariables["DAPR_CERT_CHAIN"] = _issuerCertificate;
            context.EnvironmentVariables["DAPR_CERT_KEY"] = _issuerKey;
        }));

    /// <summary>Enables workload admission on the receiving Server in the fixture.</summary>
    internal void ConfigureReceiver(IResource resource, string appId)
        => resource.Annotations.Add(new EnvironmentCallbackAnnotation(context =>
        {
            if (PubSubBindingPath is { } binding)
            {
                context.EnvironmentVariables["EventStoreIntegration__Routing__PubSubName"] = "memories-intake";
                context.EnvironmentVariables["EventStoreIntegration__TransportBindingPath"] = binding;
            }

            context.EnvironmentVariables["TrustedInternalAdmission__Enabled"] = "true";
            context.EnvironmentVariables["TrustedInternalAdmission__WorkerAppId"] = appId;
            context.EnvironmentVariables["TrustedInternalAdmission__Namespace"] = _namespace;
            context.EnvironmentVariables["TrustedInternalAdmission__ReceiverChannelToken"] = ReceiverChannelToken;
        }));

    /// <summary>Accepts only the fixture gateway's workload assertions on the DomainService.</summary>
    internal void ConfigureDomainService(IResourceBuilder<ProjectResource> project)
    {
        project.Resource.Annotations.Add(new EnvironmentCallbackAnnotation(context =>
        {
            context.EnvironmentVariables["EventStore__DomainService__AppId"] = DomainAppId;
            context.EnvironmentVariables["EventStore__DomainService__ServiceVersion"] = "v1";
            context.EnvironmentVariables["Authentication__Workload__Audience"] = DomainAppId;
            context.EnvironmentVariables["Authentication__Workload__AllowedCallers__0"] = "eventstore";
            context.EnvironmentVariables["Authentication__WorkloadJwtBearer__Issuer"] = WorkloadIssuer;
            context.EnvironmentVariables["Authentication__WorkloadJwtBearer__Audience"] = DomainAppId;
            context.EnvironmentVariables["Authentication__WorkloadJwtBearer__SigningKey"] = _workloadSigningKey;
            foreach (string key in context.EnvironmentVariables.Keys
                .Where(existing => existing.Equals("Authentication__WorkloadJwtBearer__AllowedAlgorithms", StringComparison.OrdinalIgnoreCase)
                    || existing.StartsWith("Authentication__WorkloadJwtBearer__AllowedAlgorithms__", StringComparison.OrdinalIgnoreCase))
                .ToArray())
            {
                _ = context.EnvironmentVariables.Remove(key);
            }

            context.EnvironmentVariables["Authentication__WorkloadJwtBearer__AllowedAlgorithms__0"] = "HS256";
        }));

        // The SDK compares the owner's actual runtime assembly bytes with this AppHost.
        // In the fixture both use the same centrally pinned JSON package.
        string runtimeContract = Path.Combine(_workingDirectory, "catalog-owner-runtime.targets");
        File.WriteAllText(runtimeContract, """
            <Project>
              <ItemGroup Condition="'$(MSBuildProjectName)' == 'Hexalith.Memories.DomainService'">
                <PackageReference Include="System.Text.Json" />
              </ItemGroup>
            </Project>
            """);
        const string importProperty = "CustomAfterMicrosoftCommonTargets";
#pragma warning disable ASPIREEXTENSION001 // Use the effective project launch configuration inspected by the EventStore SDK.
        var launch = (ProjectLaunchConfiguration)project.Resource.CreateLaunchConfigurationAsync(ExecutableLaunchMode.NoDebug)
            .GetAwaiter().GetResult();
        launch.BuildEnvironment = new Dictionary<string, string>(launch.BuildEnvironment ?? [], StringComparer.Ordinal)
        {
            [importProperty] = runtimeContract,
        };
        _ = project.WithDebugSupport(_ => Task.FromResult(launch), "project");
#pragma warning restore ASPIREEXTENSION001
        _ = project.WithEnvironment(importProperty, runtimeContract);
    }

    /// <summary>Starts the SDK catalog for the isolated Gateway, DomainService and Memories Server.</summary>
    internal void ConfigureCatalog(
        IResourceBuilder<ProjectResource> gateway,
        IResourceBuilder<ProjectResource> domainService,
        IResourceBuilder<ProjectResource> receiver)
    {
        const string authorityStore = "trusted-admission-authority";
        const string generation = "fixture-v1";
        IDistributedApplicationBuilder builder = gateway.ApplicationBuilder;
        // The fixture owns this Redis endpoint. A literal host avoids introducing a second
        // default secretstore beside the existing OpenBao store when the toolkit renders metadata.
        string stateComponent = Path.Combine(_workingDirectory, "catalog-backend.yaml");
        File.WriteAllText(stateComponent, $$"""
            apiVersion: dapr.io/v1alpha1
            kind: Component
            metadata:
              name: admission-fixture-backend
            spec:
              type: state.redis
              version: v1
              metadata:
                - name: redisHost
                  value: "127.0.0.1:{{_redisPort}}"
            """);

        _catalogOwner = domainService.PrepareEventStoreDevelopmentOwnerAsync(
            "Hexalith.Memories.EventStore.dll",
            "Hexalith.Memories.EventStoreExtensions.dll",
            TimeSpan.FromMinutes(3)).GetAwaiter().GetResult();
        _catalog = builder.AddEventStoreDevelopmentRouteCatalog(
            gateway,
            [_catalogOwner.Owner],
            [
                gateway.CaptureEventStoreDevelopmentReceiver(receiver, domainService) with { TechnicalHttp = true },
                domainService.CaptureEventStoreDevelopmentReceiver(gateway),
                new DevelopmentRouteCatalogReceiver(receiver, []),
            ],
            stateComponent,
            new DevelopmentRouteCatalogCompositionOptions(
                Path.Combine(_workingDirectory, "catalog-custody"),
                authorityStore,
                "routing",
                generation,
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [generation] = _catalogDigestKey,
                },
                generation),
            _namespace);

        AttachExternalInvocationPolicies(receiver, _catalog.Directory);
    }

    private void AttachExternalInvocationPolicies(IResourceBuilder<ProjectResource> receiver, string directory)
    {
        // The two actual peer sidecars are started by the integration fixture outside Aspire.
        // Keep their exact grants in both the loaded ACL and the SDK's observed declaration.
        string path = Path.Combine(directory, receiver.Resource.Name + ".configuration.json");
        JsonObject configuration = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        JsonNode accessControl = configuration["spec"]!["accessControl"]!;
        string trustDomain = accessControl["trustDomain"]!.GetValue<string>();
        accessControl["policies"] = JsonSerializer.SerializeToNode(_externalInvocations
            .GroupBy(invocation => invocation.CallerAppId, StringComparer.Ordinal)
            .Select(caller => new
            {
                appId = caller.Key,
                defaultAction = "deny",
                trustDomain,
                @namespace = _namespace,
                operations = caller.Select(invocation => new
                {
                    name = invocation.Method,
                    httpVerb = invocation.HttpMethods,
                    action = "allow",
                }),
            }));
        OpenBaoProtectedFileSystem.WriteAllTextAtomically(path, configuration.ToJsonString());

        _ = receiver.WithEnvironment(
            "EventStore__RouteCatalog__DevelopmentBootstrap__DeclaredInvocations", JsonSerializer.Serialize(_externalInvocations));
        _ = receiver.WithEventStoreAppChannelToken(receiver.ApplicationBuilder.CreateResourceBuilder(ReceiverChannelToken));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        try
        {
            _catalog?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        finally
        {
            _catalogOwner?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }

    private static string Require(Func<string, string?> read, string key)
        => read(Section + key) is { Length: > 0 } value && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new InvalidOperationException($"The trusted admission fixture requires {key}.");

    private static string RequireFile(Func<string, string?> read, string key)
    {
        string path = Require(read, key);
        return File.Exists(path)
            ? path
            : throw new InvalidOperationException($"The trusted admission fixture file for {key} is unavailable.");
    }
}
