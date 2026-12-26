// <copyright file="MemoriesBoundProofDeploymentManifestTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Deployment;

using System.Text.Json;
using System.Text.RegularExpressions;

using Hexalith.Memories.TestHelpers.Documentation;

using Shouldly;

using YamlDotNet.RepresentationModel;

using static DeploymentRepositoryFiles;
using static DeploymentYaml;
using static ProductionDeploymentArtifactsTests;

/// <summary>Proves Story 34.3 Server-only secret delivery, manifest scoping, and non-propagation across auxiliary workloads.</summary>
public sealed class MemoriesBoundProofDeploymentManifestTests
{
    private const string BoundProofSecretName = "memories-eventstore-bound-proof";
    private const string BoundProofSecretKey = "private-key-pkcs8-base64";
    private const string StreamReadEnvVar = "Authentication__BoundStreamRead__PrivateKey";
    private const string CommandProofEnvVar = "EventStore__CommandGateway__BoundCommand__PrivateKeyPkcs8Base64";

    private static readonly Regex IdentifierPattern = new(
        "^[a-z][a-z0-9]*(?:-[a-z0-9]+)*$",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(5));

    private static readonly Regex ConfigurationKeyPattern = new(
        "^[A-Za-z][A-Za-z0-9]*(?:_[A-Za-z0-9]+)*(?::[A-Za-z][A-Za-z0-9]*(?:_[A-Za-z0-9]+)*)*$",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(5));

    [Fact]
    public void ModuleManifestV2_DeclaresServerScopedBoundProofWorkloadIssuerAndGatewayInputs()
    {
        string root = ResolveRepoRoot();
        string rawManifest = ReadNormalizedRepoFile(root, "module/hexalith.module-manifest.v2.json");

        rawManifest.ShouldNotContain("BEGIN PRIVATE KEY", Case.Insensitive);
        rawManifest.ShouldNotContain("BEGIN RSA PRIVATE KEY", Case.Insensitive);

        using JsonDocument document = JsonDocument.Parse(rawManifest);
        JsonElement rootElement = document.RootElement;
        rootElement.GetProperty("schema").GetString().ShouldBe("hexalith.module-manifest.v2");

        JsonElement module = rootElement.GetProperty("modules").EnumerateArray().Single();
        module.GetProperty("identity").GetProperty("moduleId").GetString().ShouldBe("memories");

        JsonElement[] extensions = [.. module.GetProperty("runtime").GetProperty("extensions").EnumerateArray()];
        extensions.Length.ShouldBe(2);

        // runtime.extensions[0] (Hexalith.Memories.Aspire) remains untouched and free of Server-only bound proof secrets.
        JsonElement aspireExtension = extensions[0];
        aspireExtension.GetProperty("packageId").GetString().ShouldBe("Hexalith.Memories.Aspire");
        string[] aspireKeys = [.. aspireExtension.GetProperty("configurationInputs").EnumerateArray().Select(static i => i.GetProperty("key").GetString()!)];
        aspireKeys.Length.ShouldBe(48);
        aspireKeys.ShouldNotContain("Authentication:BoundStreamRead:PrivateKey");
        aspireKeys.ShouldNotContain("EventStore:CommandGateway:BoundCommand:PrivateKeyPkcs8Base64");

        // runtime.extensions[1] (Hexalith.Memories.Server) scopes the 12 Server-only inputs for Platform Step 3 intake.
        JsonElement serverExtension = extensions[1];
        serverExtension.GetProperty("packageId").GetString().ShouldBe("Hexalith.Memories.Server");
        (string Key, string Source, string Reference)[] serverInputs =
        [
            .. serverExtension.GetProperty("configurationInputs").EnumerateArray().Select(static item => (
                Key: item.GetProperty("key").GetString()!,
                Source: item.GetProperty("source").GetString()!,
                Reference: item.GetProperty("reference").GetString()!)),
        ];

        (string Key, string Source, string Reference)[] expectedServerInputs =
        [
            ("Authentication:BoundStreamRead:PrivateKey", "secret", "memories-bound-stream-read-private-key"),
            ("EventStore:CommandGateway:BoundCommand:PrivateKeyPkcs8Base64", "secret", "memories-bound-command-private-key"),
            ("Authentication:WorkloadIssuer:Workload", "configuration", "workloadissuerworkload"),
            ("Authentication:WorkloadIssuer:LifetimeSeconds", "configuration", "workloadissuerlifetimeseconds"),
            ("Authentication:WorkloadIssuer:AudienceScopePrefix", "configuration", "workloadissueraudiencescopeprefix"),
            ("Authentication:WorkloadIssuer:OperationScopePrefix", "configuration", "workloadissueroperationscopeprefix"),
            ("Authentication:WorkloadIssuer:ClientId", "configuration", "workloadissuerclientid"),
            ("Authentication:WorkloadIssuer:ClientSecret", "secret", "workload-issuer-client-secret"),
            ("Authentication:WorkloadIssuer:TokenEndpoint", "configuration", "workloadissuertokenendpoint"),
            ("EventStore:Gateway:AppId", "configuration", "eventstore-gateway-appid"),
            ("EventStore:CommandGateway:AppId", "configuration", "eventstore-commandgateway-appid"),
            ("EventStore:CommandGateway:Audience", "configuration", "eventstore-commandgateway-audience"),
        ];

        serverInputs.ShouldBe(expectedServerInputs);

        // Optional runtime override must stay omitted from required manifest inputs.
        extensions.SelectMany(static ext => ext.GetProperty("configurationInputs").EnumerateArray())
            .Select(static item => item.GetProperty("key").GetString()!)
            .ShouldNotContain("EventStore:CommandGateway:BaseAddress");

        foreach ((string key, string _, string reference) in serverInputs)
        {
            ConfigurationKeyPattern.IsMatch(key).ShouldBeTrue($"Invalid configuration key '{key}'.");
            IdentifierPattern.IsMatch(reference).ShouldBeTrue($"Invalid reference identifier '{reference}'.");
        }

        // Every secret in runtime.extensions[1] must pair 1:1 in integration.secrets.
        (string Name, string ConfigurationKey)[] integrationSecrets =
        [
            .. module.GetProperty("integration").GetProperty("secrets").EnumerateArray().Select(static item => (
                Name: item.GetProperty("name").GetString()!,
                ConfigurationKey: item.GetProperty("configurationKey").GetString()!)),
        ];
        integrationSecrets.Length.ShouldBe(9);
        integrationSecrets.Select(static s => s.Name).Distinct(StringComparer.Ordinal).Count().ShouldBe(integrationSecrets.Length);
        integrationSecrets.Select(static s => s.ConfigurationKey).Distinct(StringComparer.Ordinal).Count().ShouldBe(integrationSecrets.Length);

        foreach ((string key, string _, string reference) in serverInputs.Where(static i => i.Source == "secret"))
        {
            integrationSecrets.ShouldContain((reference, key));
        }

        // Workload issuer token endpoints declared in integration.egress.
        (string Name, string Protocol, string Destination)[] egress =
        [
            .. module.GetProperty("integration").GetProperty("egress").EnumerateArray().Select(static item => (
                Name: item.GetProperty("name").GetString()!,
                Protocol: item.GetProperty("protocol").GetString()!,
                Destination: item.GetProperty("destination").GetString()!)),
        ];
        egress.ShouldContain(static e =>
            e.Name == "workload-issuer-explicit-token"
            && e.Protocol == "https"
            && e.Destination.Contains("Authentication:WorkloadIssuer:TokenEndpoint", StringComparison.Ordinal));
        egress.ShouldContain(static e =>
            e.Name == "workload-issuer-discovered-token"
            && e.Protocol == "https"
            && e.Destination.Contains("Authentication:JwtBearer:Authority", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("production")]
    [InlineData("qualification")]
    public void KubernetesOverlays_BindSharedProofSecretOnlyOnServerAndPreventPropagation(string overlay)
    {
        string root = ResolveRepoRoot();
        string rendered = Run(root, "kubectl", "kustomize", $"deploy/kubernetes/overlays/{overlay}");
        YamlMappingNode[] resources = [.. ParseDocuments(rendered)];

        resources.ShouldNotContain(static r => r["kind"].ToString() == "Secret");

        // 1. Deployment/memories carries both bound-proof secretKeyRefs pointing to one shared Secret/key, plus Server-only gateway/workload defaults.
        YamlMappingNode serverDeployment = resources.Single(static r =>
            r["kind"].ToString() == "Deployment" && r["metadata"]["name"].ToString() == "memories");
        YamlNode serverContainer = ReadNamedItem(serverDeployment["spec"]["template"]["spec"]["containers"], "memories");
        YamlNode serverEnv = serverContainer["env"];

        foreach (string proofVar in new[] { StreamReadEnvVar, CommandProofEnvVar })
        {
            var entry = (YamlMappingNode)ReadNamedItem(serverEnv, proofVar);
            entry.Children.ContainsKey(new YamlScalarNode("value")).ShouldBeFalse($"{proofVar} must never carry an inline literal value.");
            var secretKeyRef = (YamlMappingNode)entry["valueFrom"]["secretKeyRef"];
            secretKeyRef["name"].ToString().ShouldBe(BoundProofSecretName);
            secretKeyRef["key"].ToString().ShouldBe(BoundProofSecretKey);
            secretKeyRef["optional"].ToString().ShouldBe("true");
        }

        ReadNamedItem(serverEnv, "Authentication__WorkloadIssuer__Workload")["value"].ToString().ShouldBe("memories");
        ReadNamedItem(serverEnv, "EventStore__Gateway__AppId")["value"].ToString().ShouldBe("eventstore");
        ReadNamedItem(serverEnv, "EventStore__CommandGateway__AppId")["value"].ToString().ShouldBe("eventstore");
        ReadNamedItem(serverEnv, "EventStore__CommandGateway__Audience")["value"].ToString().ShouldBe("eventstore");

        // 2. Non-propagation: no other Deployment, StatefulSet, Job, Role, Component, Configuration, or ConfigMap may carry or reference the bound proof secret or keys.
        string[] forbiddenTokens =
        [
            BoundProofSecretName,
            BoundProofSecretKey,
            StreamReadEnvVar,
            CommandProofEnvVar,
            "BoundStreamRead",
            "BoundCommand",
            "WorkloadIssuer",
            "EventStore__Gateway__AppId",
            "EventStore__CommandGateway__",
        ];

        foreach (YamlMappingNode resource in resources)
        {
            string kind = resource["kind"].ToString();
            string name = resource["metadata"]["name"].ToString();
            if (kind == "Deployment" && name == "memories")
            {
                continue;
            }

            string serialized = SerializeNode(resource);
            foreach (string token in forbiddenTokens)
            {
                serialized.ShouldNotContain(
                    token,
                    Case.Insensitive,
                    $"{overlay}: {kind}/{name} must not receive Server-only proof binding token '{token}'.");
            }
        }

        // Explicitly confirm the three auxiliary deployments exist in the rendered overlay and received zero proof bindings.
        foreach (string auxiliary in new[] { "memories-mcp", "memories-access-telemetry", "memories-access-telemetry-clock" })
        {
            YamlMappingNode deployment = resources.Single(r =>
                r["kind"].ToString() == "Deployment" && r["metadata"]["name"].ToString() == auxiliary);
            string serialized = SerializeNode(deployment);
            serialized.ShouldNotContain(BoundProofSecretName, Case.Insensitive);
            serialized.ShouldNotContain("BoundStreamRead", Case.Insensitive);
            serialized.ShouldNotContain("BoundCommand", Case.Insensitive);
        }

        // Preserve SigningKey prohibition on rendered Server, MCP, and production ConfigMap.
        foreach (YamlMappingNode resource in resources.Where(static r =>
            (r["kind"].ToString() == "Deployment" && r["metadata"]["name"].ToString() is "memories" or "memories-mcp")
            || (r["kind"].ToString() == "ConfigMap" && r["metadata"]["name"].ToString().StartsWith("memories-production-config-", StringComparison.Ordinal))))
        {
            SerializeNode(resource).ShouldNotContain("SigningKey", Case.Insensitive);
        }
    }

    [Fact]
    public void AuxiliaryHosts_DoNotReferenceServerBoundProofKeysOrSecretBindings()
    {
        string root = ResolveRepoRoot();
        string[] auxiliaryProjectDirectories =
        [
            "src/Hexalith.Memories.DomainService",
            "src/Hexalith.Memories.AccessTelemetry",
            "src/Hexalith.Memories.AccessTelemetry.Clock",
            "src/Hexalith.Memories.Mcp",
        ];
        string[] forbiddenTokens =
        [
            "BoundStreamRead:PrivateKey",
            "BoundCommand:PrivateKeyPkcs8Base64",
            BoundProofSecretName,
            StreamReadEnvVar,
            CommandProofEnvVar,
        ];

        foreach (string relativeDir in auxiliaryProjectDirectories)
        {
            string fullDir = Path.Combine(root, relativeDir.Replace('/', Path.DirectorySeparatorChar));
            Directory.Exists(fullDir).ShouldBeTrue($"Expected auxiliary host directory {relativeDir} to exist.");
            string[] files =
            [
                .. Directory.EnumerateFiles(fullDir, "*", SearchOption.AllDirectories)
                    .Where(static path =>
                        !path.Split(Path.DirectorySeparatorChar).Any(static s => s is "bin" or "obj")
                        && Path.GetExtension(path) is ".cs" or ".json"),
            ];
            files.ShouldNotBeEmpty($"Expected source files under {relativeDir}.");
            foreach (string file in files)
            {
                string content = File.ReadAllText(file);
                foreach (string token in forbiddenTokens)
                {
                    content.ShouldNotContain(
                        token,
                        Case.Insensitive,
                        $"Auxiliary host file {Path.GetRelativePath(root, file)} must not reference Server-only proof token '{token}'.");
                }
            }
        }
    }

    [Fact]
    public void DeploymentConfigurationDoc_DocumentsServerOnlyBoundProofSecretInput()
    {
        string root = ResolveRepoRoot();
        var doc = new MarkdownContractDocument(ReadNormalizedRepoFile(root, "docs/operations/deployment-configuration.md"));
        IReadOnlyList<IReadOnlyList<string>> rows = doc.GetTableRows("Required external inputs");

        IReadOnlyList<string> boundProofRow = rows.Single(static row =>
            row[0].Contains(BoundProofSecretName, StringComparison.Ordinal));
        boundProofRow[1].ShouldContain(BoundProofSecretKey, Case.Sensitive);
        boundProofRow[2].ShouldContain("Server (`memories`) only", Case.Sensitive);
        boundProofRow[2].ShouldContain(StreamReadEnvVar, Case.Sensitive);
        boundProofRow[2].ShouldContain(CommandProofEnvVar, Case.Sensitive);

        string section = doc.GetSection("Required external inputs");
        section.ShouldContain("module/hexalith.module-manifest.v2.json", Case.Sensitive);
        section.ShouldContain("Hexalith.Memories.Server", Case.Sensitive);
        section.ShouldContain("memories/server", Case.Sensitive);
        section.ShouldContain("memories-domain-service", Case.Sensitive);
        section.ShouldContain("memories-access-telemetry", Case.Sensitive);
        section.ShouldContain("memories-access-telemetry-clock", Case.Sensitive);
    }

    private static string SerializeNode(YamlNode node)
    {
        var stream = new YamlStream(new YamlDocument(node));
        using var writer = new StringWriter();
        stream.Save(writer, assignAnchors: false);
        return writer.ToString();
    }
}
