// <copyright file="ProductionDeploymentArtifactsTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Deployment;

using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

using Shouldly;

using YamlDotNet.RepresentationModel;

/// <summary>Executable contracts for the Story 26.1 production container and Kustomize artifacts.</summary>
public sealed class ProductionDeploymentArtifactsTests
{
    [Fact]
    public void ContainerProjects_UseCentralNumericNonRootPort8080Defaults()
    {
        string root = GetRepoRoot();
        string targets = Read(root, "Directory.Build.targets");
        string server = Read(root, "src/Hexalith.Memories.Server/Hexalith.Memories.Server.csproj");
        string mcp = Read(root, "src/Hexalith.Memories.Mcp/Hexalith.Memories.Mcp.csproj");

        targets.ShouldContain("<ContainerUser>1654</ContainerUser>");
        targets.ShouldContain("<ContainerPort Include=\"8080\" Type=\"tcp\" />");
        targets.ShouldContain("<ContainerEnvironmentVariable Include=\"ASPNETCORE_HTTP_PORTS\" Value=\"8080\" />");
        server.ShouldContain("<EnableContainer>true</EnableContainer>");
        server.ShouldContain("<ContainerRepository>memories</ContainerRepository>");
        server.ShouldContain("Hexalith.Memories.Server.QualificationCurl.targets");
        server.ShouldContain("<Content Update=\"appsettings.Development.json\" CopyToPublishDirectory=\"Never\" />");
        mcp.ShouldContain("<EnableContainer>true</EnableContainer>");
        mcp.ShouldContain("<ContainerRepository>memories-mcp</ContainerRepository>");
        mcp.ShouldContain("<Content Update=\"appsettings.Development.json\" CopyToPublishDirectory=\"Never\" />");
    }

    [Fact]
    public void ServerContainer_StagesPinnedMuslCurlAtPublish()
    {
        string root = GetRepoRoot();
        string targets = Read(root, "src/Hexalith.Memories.Server/Hexalith.Memories.Server.QualificationCurl.targets");
        string stager = Read(root, "tools/stage-qualification-curl.py");

        targets.ShouldContain("AfterTargets=\"Publish\"");
        targets.ShouldContain("BeforeTargets=\"PublishContainer\"");
        targets.ShouldContain("linux-musl-x64");
        targets.ShouldContain("linux-musl-arm64");
        targets.ShouldContain("ContainerRuntimeIdentifiers");
        targets.ShouldContain("stage-qualification-curl.py");
        targets.ShouldContain("Value=\"/app:/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin\"");
        stager.ShouldContain("curl-linux-x86_64-musl-8.20.0.tar.xz");
        stager.ShouldContain("7a12a4c460967e769fad9ddae2de4fce6679633b5a1891628e657dad8df57f3d");
        stager.ShouldContain("curl-linux-aarch64-musl-8.20.0.tar.xz");
        stager.ShouldContain("b5dde6790a33f55dee04e965d5b0fcd9c82493b72e1e5608c09ce1483359fb81");
    }

    [Theory]
    [InlineData("production")]
    [InlineData("qualification")]
    public void KubernetesOverlay_ServerCanReadOnlyItsNamedConversationComponent(string overlay)
    {
        string root = GetRepoRoot();
        string rendered = Run(root, "kubectl", "kustomize", $"deploy/kubernetes/overlays/{overlay}");
        var yaml = new YamlStream();
        yaml.Load(new StringReader(rendered));
        YamlMappingNode[] resources = yaml.Documents.Select(document => (YamlMappingNode)document.RootNode).ToArray();
        YamlMappingNode deployment = resources.Single(resource =>
            resource["kind"].ToString() == "Deployment" && resource["metadata"]["name"].ToString() == "memories");
        YamlNode pod = deployment["spec"]["template"]["spec"];
        YamlNode app = ((YamlSequenceNode)pod["containers"]).Single(container => container["name"].ToString() == "memories");
        YamlSequenceNode env = (YamlSequenceNode)app["env"];

        env.Single(item => item["name"].ToString() == "NaturalLanguage__ValidateDeployedComponent")["value"]
            .ToString().ShouldBe("true");
        string componentName = env.Single(item => item["name"].ToString() == "NaturalLanguage__DaprComponentName")["value"].ToString();
        YamlMappingNode component = resources.Single(resource =>
            resource["kind"].ToString() == "Component" && resource["metadata"]["name"].ToString() == componentName);
        component["metadata"]["namespace"].ShouldBe(deployment["metadata"]["namespace"]);

        YamlMappingNode role = resources.Single(resource =>
            resource["kind"].ToString() == "Role" && resource["metadata"]["name"].ToString() == "memories-conversation-component-reader");
        YamlNode rule = ((YamlSequenceNode)role["rules"]).Single(item =>
            ((YamlSequenceNode)item["apiGroups"]).Any(group => group.ToString() == "dapr.io"));
        ((YamlSequenceNode)rule["resources"]).Select(item => item.ToString()).ShouldBe(["components"]);
        ((YamlSequenceNode)rule["resourceNames"]).Select(item => item.ToString()).ShouldBe([componentName]);
        ((YamlSequenceNode)rule["verbs"]).Select(item => item.ToString()).ShouldBe(["get"]);
        YamlMappingNode binding = resources.Single(resource =>
            resource["kind"].ToString() == "RoleBinding" && resource["roleRef"]["name"].Equals(role["metadata"]["name"]));
        var subject = (YamlMappingNode)((YamlSequenceNode)binding["subjects"]).Single();
        subject["name"].ShouldBe(pod["serviceAccountName"]);
        subject["namespace"].ShouldBe(binding["metadata"]["namespace"]);
        binding["metadata"]["namespace"].ShouldBe(deployment["metadata"]["namespace"]);
    }

    [Theory]
    [InlineData("base", "redis-stack", "redis", "REDIS_PASSWORD")]
    [InlineData("base", "falkordb", "falkordb", "FALKORDB_PASSWORD")]
    [InlineData("overlays/qualification", "redis-stack", "redis", "REDIS_PASSWORD")]
    [InlineData("overlays/qualification", "falkordb", "falkordb", "FALKORDB_PASSWORD")]
    [InlineData("overlays/production", "redis-stack", "redis", "REDIS_PASSWORD")]
    [InlineData("overlays/production", "falkordb", "falkordb", "FALKORDB_PASSWORD")]
    public void KubernetesOverlay_DataStoreProbesNormalizeTrailingPasswordLineFeeds(
        string overlay,
        string statefulSetName,
        string containerName,
        string passwordVariable)
    {
        string rendered = Run(GetRepoRoot(), "kubectl", "kustomize", $"deploy/kubernetes/{overlay}");
        var yaml = new YamlStream();
        yaml.Load(new StringReader(rendered));
        YamlMappingNode statefulSet = yaml.Documents.Select(document => (YamlMappingNode)document.RootNode)
            .Single(resource => resource["kind"].ToString() == "StatefulSet"
                && resource["metadata"]["name"].ToString() == statefulSetName);
        var containers = (YamlSequenceNode)statefulSet["spec"]["template"]["spec"]["containers"];
        YamlNode container = containers.Single(item => item["name"].ToString() == containerName);
        string command = $$"""REDISCLI_AUTH="$(printf '%s' "${{{passwordVariable}}}")" redis-cli ping | grep -qx PONG""";

        foreach (string probe in new[] { "startupProbe", "readinessProbe", "livenessProbe" })
        {
            var arguments = (YamlSequenceNode)container[probe]["exec"]["command"];
            arguments.Select(argument => argument.ToString()).ShouldBe(["/bin/sh", "-ec", command]);
        }
    }

    [Fact]
    public void ProductionOverlay_RendersExactSecurityPersistenceAndResourceContracts()
    {
        string root = GetRepoRoot();
        string rendered = Run(root, "kubectl", "kustomize", "deploy/kubernetes/overlays/production");

        string server = GetDocument(rendered, "Deployment", "memories");
        string mcp = GetDocument(rendered, "Deployment", "memories-mcp");
        string redis = GetDocument(rendered, "StatefulSet", "redis-stack");
        string falkordb = GetDocument(rendered, "StatefulSet", "falkordb");
        string accessTelemetryPostgresql = GetDocument(rendered, "StatefulSet", "access-telemetry-postgresql");
        string accessTelemetryPostgresqlConfig = GetDocument(rendered, "ConfigMap", "access-telemetry-postgresql-config");
        string accessTelemetryPostgresqlService = GetDocument(rendered, "Service", "access-telemetry-postgresql");
        string accessTelemetryPostgresqlPolicy = GetDocument(rendered, "NetworkPolicy", "access-telemetry-postgresql");
        string pubsub = GetDocument(rendered, "Component", "pubsub");
        string accessTelemetryStore = GetDocument(rendered, "Component", "access-telemetry-store");
        string conversation = GetDocument(rendered, "Component", "llm-openai");
        string secretStore = GetDocument(rendered, "Component", "secretstore");
        string accessTelemetrySecretStore = GetDocument(rendered, "Component", "access-telemetry-secrets");
        string configuration = GetDocument(rendered, "Configuration", "memories-config");
        string accessTelemetryConfiguration = GetDocument(rendered, "Configuration", "memories-access-telemetry-config");
        string productionConfig = GetDocumentByNamePrefix(rendered, "ConfigMap", "memories-production-config-");

        server.ShouldContain("dapr.io/app-id: memories");
        server.ShouldContain("dapr.io/sidecar-cpu-request: 250m");
        server.ShouldContain("dapr.io/sidecar-memory-limit: 512Mi");
        server.ShouldContain("cpu: 500m");
        server.ShouldContain("memory: 2Gi");
        server.ShouldContain("/ready");
        server.ShouldContain("\"status\"");
        server.ShouldContain("\"Healthy\"");
        server.ShouldContain("name: DAPR_API_TOKEN_MODE");
        server.ShouldContain("value: enabled");

        string accessTelemetryDeployment = GetDocument(rendered, "Deployment", "memories-access-telemetry");
        accessTelemetryDeployment.ShouldContain("dapr.io/volume-mounts: access-telemetry-postgresql-tls:/mnt/access-telemetry-postgresql");
        accessTelemetryDeployment.ShouldContain("secretName: access-telemetry-postgresql-tls");
        accessTelemetryDeployment.ShouldContain("key: ca.crt");

        mcp.ShouldContain("dapr.io/app-id: memories-mcp");
        mcp.ShouldContain("dapr.io/sidecar-cpu-request: 100m");
        mcp.ShouldContain("cpu: 100m");
        mcp.ShouldContain("memory: 512Mi");
        mcp.ShouldContain("/ready");
        mcp.ShouldContain("\"status\"");
        mcp.ShouldContain("\"Healthy\"");
        mcp.ShouldContain("name: DAPR_API_TOKEN_MODE");
        mcp.ShouldContain("value: enabled");

        productionConfig.ShouldContain("OIDC_AUTHORITY: https://identity.example.com");
        productionConfig.ShouldContain("OIDC_ISSUER: https://identity.example.com");
        productionConfig.ShouldContain("OIDC_AUDIENCE: hexalith-memories");
        productionConfig.ShouldContain("OIDC_TENANT_CLAIM: tenant_id");

        redis.ShouldContain("redis/redis-stack-server:7.4.0-v8@sha256:");
        redis.ShouldContain("storage: 20Gi");
        redis.ShouldContain("mountPath: /data");
        redis.ShouldContain("failureThreshold: 60");
        redis.ShouldContain("memory: 4Gi");

        falkordb.ShouldContain("falkordb/falkordb:v4.12.0@sha256:");
        falkordb.ShouldContain("storage: 10Gi");
        falkordb.ShouldContain("mountPath: /var/lib/falkordb/data");
        falkordb.ShouldContain("failureThreshold: 60");
        falkordb.ShouldContain("memory: 4Gi");

        foreach (string datastore in new[] { redis, falkordb })
        {
            datastore.ShouldContain(
                "securityContext:\n        fsGroup: 1654\n        fsGroupChangePolicy: Always\n"
                + "        runAsGroup: 1654\n        runAsNonRoot: true\n        runAsUser: 1654");
        }

        // Retro item 63: the disabled lifecycle's PostgreSQL is scaled to zero, not excluded (see
        // ProductionOverlay_DisabledLifecycleIsInert); its profile below still renders unchanged.
        ReadIntegerField(accessTelemetryPostgresql, "replicas").ShouldBe(0);
        accessTelemetryPostgresql.ShouldContain("postgres:18.6-trixie@sha256:5a5a84b19854a9ffaa54082c166ff4ec27473a361e496e5ea167f298f2da9722");
        accessTelemetryPostgresql.ShouldContain("hexalith.io/availability: single-node-non-ha");
        accessTelemetryPostgresql.ShouldContain("value: /var/lib/postgresql/18/docker");
        accessTelemetryPostgresql.ShouldContain("mountPath: /var/lib/postgresql");
        accessTelemetryPostgresql.ShouldContain("storageClassName: openebs-hostpath-retain");
        accessTelemetryPostgresql.ShouldContain("storage: 400Gi");
        accessTelemetryPostgresql.ShouldContain("ssl=on");
        accessTelemetryPostgresql.ShouldContain("ssl_min_protocol_version=TLSv1.2");
        accessTelemetryPostgresqlConfig.ShouldContain("peer map=container-postgres");
        accessTelemetryPostgresqlConfig.ShouldContain("container-postgres postgres memories_admin");
        accessTelemetryPostgresql.ShouldContain("ident_file=/etc/postgresql/pg_ident.conf");
        accessTelemetryPostgresql.ShouldContain("secretName: access-telemetry-postgresql-bootstrap");
        accessTelemetryPostgresql.ShouldContain("secretName: access-telemetry-postgresql-tls");
        accessTelemetryPostgresql.ShouldContain("cpu: \"4\"");
        accessTelemetryPostgresql.ShouldContain("memory: 8Gi");
        accessTelemetryPostgresql.ShouldContain("cpu: \"8\"");
        accessTelemetryPostgresql.ShouldContain("memory: 16Gi");
        accessTelemetryPostgresqlService.ShouldContain("type: ClusterIP");
        accessTelemetryPostgresqlService.ShouldContain("port: 5432");
        accessTelemetryPostgresqlPolicy.ShouldContain("app.kubernetes.io/name: memories-access-telemetry");
        accessTelemetryPostgresqlPolicy.ShouldContain("app.kubernetes.io/name: access-telemetry-postgresql-verifier");
        accessTelemetryPostgresqlPolicy.ShouldContain("egress: []");
        string accessTelemetryNetworkPolicy = GetDocument(rendered, "NetworkPolicy", "memories-access-telemetry");
        accessTelemetryNetworkPolicy.ShouldContain("kubernetes.io/metadata.name: openbao");
        accessTelemetryNetworkPolicy.ShouldContain("port: 8200");
        accessTelemetryNetworkPolicy.ShouldContain("cidr: 169.254.25.10/32");
        accessTelemetryNetworkPolicy.ShouldContain("app.kubernetes.io/name: redis-stack");
        accessTelemetryNetworkPolicy.ShouldContain("port: 6379");
        string accessTelemetryClockNetworkPolicy = GetDocument(rendered, "NetworkPolicy", "memories-access-telemetry-clock");
        accessTelemetryClockNetworkPolicy.ShouldContain("cidr: 169.254.25.10/32");

        accessTelemetryStore.ShouldContain("type: state.postgresql");
        accessTelemetryStore.ShouldContain("version: v2");
        accessTelemetryStore.ShouldContain("name: access-telemetry-postgresql");
        accessTelemetryStore.ShouldContain("value: access_telemetry.lifecycle_");
        accessTelemetryStore.ShouldNotContain("queryIndexes");

        // Chunk-2 review patch (2026-07-21): sslRootCert is not a recognised state.postgresql/v2
        // metadata field, so Dapr silently ignored it and it guaranteed nothing. TLS verify-full is
        // carried by the OpenBao-sourced connection string, so the dead field must stay removed and
        // the secret carrier is what this guard binds instead.
        //
        // Bound structurally, not by substring: connectionString must resolve from a secretKeyRef
        // (never an inline literal, which would put a credential in the manifest), from the exact
        // secret and key the OpenBao sync populates, through the verifying secret store.
        accessTelemetryStore.ShouldNotContain("sslRootCert");
        (string connectionSecret, string connectionKey) =
            ReadComponentMetadataSecretRef(accessTelemetryStore, "connectionString");
        connectionSecret.ShouldBe("access-telemetry-postgresql");
        connectionKey.ShouldBe("connectionString");
        accessTelemetryStore.ShouldContain("secretStore: access-telemetry-secrets");

        // ACCEPTED BLOCKER - `sslmode=verify-full` / `sslrootcert` content is not statically bindable.
        // The connection string lives only in OpenBao; no producer of it exists anywhere under
        // deploy/, tools/, or src/, so a string provisioned with `sslmode=require` would leave every
        // static guard in this file green. What is bindable is bound above (secret carrier, secret
        // store, no inline literal) plus the server-side rejection of plaintext in the pg_hba guard,
        // which is what actually makes a non-TLS connection fail.
        //   Owner: Hexalith Platform Operations (OpenBao secret content), with the security reviewer
        //     for AC4 sign-off.
        //   Consequence: gate C1.12 (encryption) cannot be discharged by any test in this assembly;
        //     it requires the running-profile observation in the C1 evidence packet.
        //   Reopen trigger: the connection string becomes observable to a checked-in producer or to
        //     the C1 verifier's captured component identity; bind `sslmode=verify-full` and
        //     `sslrootcert` then and delete this blocker.

        conversation.ShouldContain("type: conversation.openai");
        conversation.ShouldContain("value: gpt-4o-mini");
        conversation.ShouldContain("value: 0s");
        conversation.ShouldContain("name: llm-secret");
        conversation.ShouldContain("key: OPENAI_API_KEY");
        conversation.ShouldContain("- memories");

        pubsub.ShouldContain("allowedTopics");
        pubsub.ShouldContain("protectedTopics");
        pubsub.ShouldContain("eventstore=memories-events;memories=");
        pubsub.ShouldContain("eventstore=;memories=memories-events");
        pubsub.ShouldContain("- eventstore");
        pubsub.ShouldContain("- memories");
        pubsub.ShouldNotContain("publishAllowedTopics");

        secretStore.ShouldContain("type: secretstores.hashicorp.vault");
        secretStore.ShouldContain("value: https://hexalith-keys.openbao.svc.cluster.local:8200");
        secretStore.ShouldContain("name: openbao-runtime-bootstrap");
        secretStore.ShouldContain("value: hexalith/memories/runtime");
        secretStore.ShouldContain("name: skipVerify");
        secretStore.ShouldContain("value: \"false\"");
        secretStore.ShouldContain("- memories");
        secretStore.ShouldContain("- eventstore");

        accessTelemetrySecretStore.ShouldContain("type: secretstores.hashicorp.vault");
        accessTelemetrySecretStore.ShouldContain("name: openbao-access-telemetry-bootstrap");
        accessTelemetrySecretStore.ShouldContain("value: hexalith/memories/access-telemetry");

        // Structural ACL contract, not loose substring presence. kustomize re-serializes with sorted keys
        // and block-style lists, so the single operation renders as
        //   - action: allow / httpVerb: / - GET / - POST / name: /api/v1/**
        // Bind allow -> exact GET/POST verbs -> the /api/v1/** path in order, and require memories-mcp to
        // be the only allowed app-id, so widening the verbs, broadening the path, or adding a second
        // policy fails this test instead of passing on incidental substring presence.
        configuration.ShouldContain("defaultAction: deny");
        configuration.ShouldContain("appId: memories-mcp");
        int allowIndex = configuration.IndexOf("action: allow", StringComparison.Ordinal);
        int getIndex = configuration.IndexOf("- GET", StringComparison.Ordinal);
        int postIndex = configuration.IndexOf("- POST", StringComparison.Ordinal);
        int nameIndex = configuration.IndexOf("name: /api/v1/**", StringComparison.Ordinal);
        allowIndex.ShouldBeGreaterThanOrEqualTo(0);
        getIndex.ShouldBeGreaterThan(allowIndex);
        postIndex.ShouldBeGreaterThan(getIndex);
        nameIndex.ShouldBeGreaterThan(postIndex);
        (configuration.Split("action: allow").Length - 1).ShouldBe(1);
        (configuration.Split("appId:").Length - 1).ShouldBe(1);
        configuration.ShouldNotContain("name: /**");
        configuration.ShouldNotContain("DELETE");
        configuration.ShouldNotContain("PUT");
        configuration.ShouldNotContain("PATCH");

        foreach (string actorConfiguration in new[] { configuration, accessTelemetryConfiguration })
        {
            actorConfiguration.ShouldContain("features:");
            actorConfiguration.ShouldContain("name: HotReload");
            actorConfiguration.ShouldContain("enabled: false");
            (actorConfiguration.Split("name: HotReload").Length - 1).ShouldBe(1);
        }

        GetDocument(rendered, "ServiceAccount", "memories").ShouldContain("name: registry-credentials");
        GetDocument(rendered, "ServiceAccount", "memories-mcp").ShouldContain("name: registry-credentials");

        rendered.ShouldNotContain("conversation.echo", Case.Insensitive);
        rendered.ShouldNotContain("Authentication__ServerUpstream", Case.Insensitive);
        (server + mcp + productionConfig).ShouldNotContain("SigningKey", Case.Insensitive);
        rendered.ShouldNotContain("kind: Secret");
    }

    [Fact]
    public void ServerAndMcpHosts_RegisterDaprApplicationTokenMiddleware()
    {
        // Guards the sidecar-to-app token boundary's pipeline registration. The middleware's accept/reject
        // logic is unit-tested in DaprApplicationTokenMiddlewareTests, but nothing else fails if the
        // UseMiddleware call is dropped from a host -- which would silently open the application port.
        string root = GetRepoRoot();
        string serverProgram = Read(root, "src/Hexalith.Memories.Server/Program.cs");
        string mcpProgram = Read(root, "src/Hexalith.Memories.Mcp/Program.cs");

        serverProgram.ShouldContain("UseMiddleware<DaprApplicationTokenMiddleware>");
        mcpProgram.ShouldContain("UseMiddleware<DaprApplicationTokenMiddleware>");
    }

    [Fact]
    public void ProductionOverlay_ServicesNeverTargetApplicationPort()
    {
        string root = GetRepoRoot();
        string rendered = Run(root, "kubectl", "kustomize", "deploy/kubernetes/overlays/production");

        GetDocument(rendered, "Service", "memories").ShouldContain("targetPort: 3500");
        GetDocument(rendered, "Service", "memories").ShouldNotContain("targetPort: 8080");
        GetDocument(rendered, "Service", "memories-mcp").ShouldContain("targetPort: 3500");
        GetDocument(rendered, "Service", "memories-mcp").ShouldNotContain("targetPort: 8080");
    }

    [Fact]
    public void ProductionOverlay_AccessTelemetryDeploymentsAreScaledToZero()
    {
        // Story 27.3 is not yet delivered: no memories-access-telemetry(-clock) container image is
        // published anywhere in this repo's build/release pipeline. If the disabled-patch overlay ever
        // stops scaling these Deployments to 0, applying this overlay schedules pods that can never
        // pull their image -- exactly the disposable-cluster verification failure this guards against.
        string root = GetRepoRoot();
        string rendered = Run(root, "kubectl", "kustomize", "deploy/kubernetes/overlays/production");

        GetDocument(rendered, "Deployment", "memories-access-telemetry").ShouldContain("replicas: 0");
        GetDocument(rendered, "Deployment", "memories-access-telemetry-clock").ShouldContain("replicas: 0");
    }

    [Fact]
    public void ProductionOverlay_DisabledLifecycleIsInert()
    {
        // Epic 27 retro item 63. The Production overlay disables the lifecycle, so its render (attached to
        // every release) must not run the lifecycle PostgreSQL, keep a disruption budget for it, load the
        // lifecycle components into the Server sidecar, or let the Server read the lifecycle bootstrap secret.
        string root = GetRepoRoot();
        string rendered = Run(root, "kubectl", "kustomize", "deploy/kubernetes/overlays/production");

        // The switch and the unproven profile hash stay pinned, so the lifecycle stays off.
        string productionConfig = GetDocumentByNamePrefix(rendered, "ConfigMap", "memories-production-config-");
        productionConfig.ShouldContain("ACCESS_TELEMETRY_ENABLED: \"false\"\n");
        productionConfig.ShouldContain("ACCESS_TELEMETRY_COMPONENT_PROFILE_HASH: unproven\n");

        // Scaled to zero, not excluded: `kubectl apply` does not prune, and volumeClaimTemplates are
        // immutable on a live StatefulSet. Keeping them drains the pod and keeps the Retain PVC.
        string postgresql = GetDocument(rendered, "StatefulSet", "access-telemetry-postgresql");
        ReadIntegerField(postgresql, "replicas").ShouldBe(0);
        postgresql.ShouldContain("volumeClaimTemplates:");
        postgresql.ShouldContain("storageClassName: openebs-hostpath-retain");
        postgresql.ShouldContain("storage: 400Gi");
        postgresql.ShouldNotContain("persistentVolumeClaimRetentionPolicy");
        postgresql.ShouldContain("memories.hexalith.io/access-telemetry-status: disabled-pending-dw-730");
        foreach (string kind in new[] { "PodDisruptionBudget", "PersistentVolumeClaim" })
        {
            GetDocuments(rendered, kind).ShouldNotContain(
                document => document.Contains("access-telemetry-postgresql", StringComparison.Ordinal),
                $"The Production render must not carry a {kind} for the disabled lifecycle PostgreSQL.");
        }

        // Both lifecycle Deployments stay at zero replicas.
        foreach (string lifecycle in new[] { "memories-access-telemetry", "memories-access-telemetry-clock" })
        {
            string deployment = GetDocument(rendered, "Deployment", lifecycle);
            ReadIntegerField(deployment, "replicas").ShouldBe(0, lifecycle);
            deployment.ShouldContain("memories.hexalith.io/access-telemetry-status: disabled-pending-dw-730");
        }

        GetDocument(rendered, "Deployment", "memories")
            .ShouldContain("memories.hexalith.io/access-telemetry-provider: disabled-pending-dw-730");
        rendered.ShouldNotContain("disabled-pending-story-27-3");

        // No lifecycle component is loaded by the Server app-id; each still serves its lifecycle apps.
        string[] lifecycleComponents = [.. GetDocuments(rendered, "Component")
            .Select(ReadMetadataName)
            .Where(static name => name.StartsWith("access-telemetry", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)];
        lifecycleComponents.ShouldBe(["access-telemetry-config", "access-telemetry-secrets", "access-telemetry-store"]);
        foreach (string component in lifecycleComponents)
        {
            ReadYamlSequence(GetDocument(rendered, "Component", component), "scopes")
                .ShouldNotContain("memories", $"Component {component} must not be scoped to the Server app-id.");
        }

        ReadYamlSequence(GetDocument(rendered, "Component", "access-telemetry-secrets"), "scopes")
            .ShouldBe(["memories-access-telemetry", "memories-access-telemetry-clock"]);
        ReadYamlSequence(GetDocument(rendered, "Component", "access-telemetry-config"), "scopes")
            .ShouldBe(["memories-access-telemetry"]);

        // The Server Role keeps its own secrets but not the lifecycle bootstrap secret.
        IReadOnlyList<string> serverSecrets = ReadYamlSequence(GetDocument(rendered, "Role", "memories-dapr-secret-reader"), "resourceNames");
        serverSecrets.ShouldNotContain("openbao-access-telemetry-bootstrap");
        serverSecrets.ShouldContain("openbao-runtime-bootstrap");
        serverSecrets.ShouldContain("redis-secret");
    }

    [Fact]
    public void QualificationOverlay_KeepsLifecycleScopesStorageAndRbac()
    {
        // The inert Production patches live only in the Production overlay. Qualification builds on the
        // base, where the enabled lifecycle still needs the Server scopes, the bootstrap grant and storage.
        string root = GetRepoRoot();
        string rendered = Run(root, "kubectl", "kustomize", "deploy/kubernetes/overlays/qualification");

        ReadYamlSequence(GetDocument(rendered, "Component", "access-telemetry-secrets"), "scopes")
            .ShouldBe(["memories", "memories-access-telemetry", "memories-access-telemetry-clock"]);
        ReadYamlSequence(GetDocument(rendered, "Component", "access-telemetry-config"), "scopes")
            .ShouldBe(["memories", "memories-access-telemetry"]);
        ReadYamlSequence(GetDocument(rendered, "Role", "memories-dapr-secret-reader"), "resourceNames")
            .ShouldContain("openbao-access-telemetry-bootstrap");

        string postgresql = GetDocument(rendered, "StatefulSet", "access-telemetry-postgresql");
        ReadIntegerField(postgresql, "replicas").ShouldBe(1);
        postgresql.ShouldContain("storage: 400Gi");
        string budget = GetDocument(rendered, "PodDisruptionBudget", "access-telemetry-postgresql");
        ReadIntegerField(budget, "minAvailable").ShouldBe(1);
        rendered.ShouldNotContain("disabled-pending-dw-730");
    }

    [Fact]
    public void ProductionOverlay_TelemetryVerifierMatchesClockSigner()
    {
        string root = GetRepoRoot();
        string rendered = Run(root, "kubectl", "kustomize", "deploy/kubernetes/overlays/production");
        string clock = GetDocument(rendered, "Deployment", "memories-access-telemetry-clock");
        string telemetry = GetDocument(rendered, "Deployment", "memories-access-telemetry");

        // Telemetry verifies clock attestations, so its verifier must name the clock signer's epoch and key secret.
        ReadScalar(ReadComponentMetadataItem(telemetry, "AccessTelemetryLifecycle__ClockSignerKeyEpoch"), "value:")
            .ShouldBe(ReadScalar(ReadComponentMetadataItem(clock, "Clock__SignerKeyEpoch"), "value:"));
        (string secretName, string secretKey) = ReadComponentMetadataSecretRef(
            telemetry, "AccessTelemetryLifecycle__AttestationVerificationKey");
        secretName.ShouldBe(ReadScalar(ReadComponentMetadataItem(clock, "Clock__SigningKeySecretName"), "value:"));
        secretKey.ShouldBe("verification-public-key");
    }

    [Fact]
    public void ProductionOverlay_SecretRoleIsResourceNameBound()
    {
        string root = GetRepoRoot();
        string rendered = Run(root, "kubectl", "kustomize", "deploy/kubernetes/overlays/production");
        string role = GetDocument(rendered, "Role", "memories-dapr-secret-reader");

        role.ShouldContain("resourceNames:");
        ReadYamlSequence(role, "resourceNames").ShouldBe(
            ["app-api-token", "dapr-api-token", "redis-secret", "openbao-runtime-bootstrap"],
            ignoreOrder: true);

        // Epic 31 retro A1 / DW-787: Production grants neither the disabled lifecycle bootstrap nor the four residue Secrets.
        foreach (string excluded in new[]
        {
            "openbao-access-telemetry-bootstrap",
            "llm-secret",
            "google-embedding-api-key",
            "memories-embedding-client-secret",
            "access-telemetry-marker-key",
        })
        {
            ReadYamlSequence(role, "resourceNames").ShouldNotContain(excluded);
        }

        role.ShouldContain("verbs:");
        role.ShouldContain("- get");
        role.ShouldNotContain("- list");
        role.ShouldNotContain("- watch");
    }

    [Fact]
    public void OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal()
    {
        string root = GetRepoRoot();
        string values = Read(root, "deploy/openbao/values.yaml");
        string openBaoNamespace = Read(root, "deploy/openbao/namespace.yaml");
        string serviceAccountHardening = Read(root, "deploy/openbao/service-account-hardening.yaml");
        string smokeTest = Read(root, "deploy/openbao/smoke-test.yaml");

        values.ShouldContain("fullnameOverride: hexalith-keys");
        values.ShouldContain("tlsDisable: false");
        values.ShouldContain("2.6.4@sha256:cf2340fc9a22cb9358ca0defd1f39b65673836bd23fe2bb8984a07e11fe13ef4");
        values.ShouldContain("type: ClusterIP");
        values.ShouldContain("storage \"raft\"");
        values.ShouldContain("storageClass: openebs-hostpath-retain");

        // Story 31.1 reconciled values.yaml to the deployed release, which runs three Raft voters, not
        // the single standalone voter this file used to declare. The two `size: 10Gi` declarations are
        // the `data` and `audit` volumeClaimTemplates; the StatefulSet materializes one of each per
        // replica, so the deployed platform has 2 x 3 = 6 retained 10Gi PVCs. The declaration count is
        // asserted here and the replica count immediately below, so neither half can drift alone.
        (values.Split("size: 10Gi").Length - 1).ShouldBe(2);
        values.ShouldContain("  ha:\n    enabled: true\n    replicas: 3\n");
        values.ShouldContain("    raft:\n      enabled: true");
        values.ShouldContain("      setNodeId: true");
        values.ShouldContain("  standalone:\n    enabled: false");
        values.ShouldNotContain("  standalone:\n    enabled: true");
        values.ShouldNotContain("  ha:\n    enabled: false");

        // The HA shape brings its own required surfaces: leader/standby routing, the discovery RBAC that
        // `service_registration "kubernetes"` needs, and the token-review binding. All three were
        // measured on the deployed platform while this file still declared them off.
        values.ShouldContain("    active:\n      enabled: true");
        values.ShouldContain("    standby:\n      enabled: true");
        values.ShouldContain("    serviceDiscovery:\n      enabled: true");
        values.ShouldContain("  authDelegator:\n    enabled: true");
        values.ShouldContain("service_registration \"kubernetes\" {}");
        values.ShouldContain("retry_join");

        // The application namespace is the NetworkPolicy's only justified ingress source and stays pinned.
        // The `cert-manager` source is deliberately NOT pinned: Story 31.1 measured that no cert-manager
        // `Certificate` or `Issuer` exists in namespace `openbao`, and the operations document names
        // removing that source as the limitation's reopen trigger. Asserting its presence here would have
        // made executing the documented remediation a test failure. Document/manifest agreement about it is
        // asserted instead by
        // `OpenBaoPlatformDocumentationTests.OwnedManifests_EachHaveADocumentedSectionTiedToTheirSource`,
        // so the two records cannot drift apart while the rule is either kept or removed.
        values.ShouldContain("kubernetes.io/metadata.name: hexalith-memories");

        values.ShouldContain("audit \"file\" \"persistent\"");
        values.ShouldContain("tls_min_version = \"tls12\"");
        values.ShouldContain("seal \"static\"");
        values.ShouldNotContain("tls_disable = 1");
        // Story 31.1 second-pass code review 2026-07-28: the previous literal
        // "enabled: true\n  publishNotReadyAddresses" could never match — the key is indented four spaces
        // and `type: ClusterIP` sits between the two lines — so this negative was dead while eleven
        // assertions were added around it. Assert the reconciled value instead.
        values.ShouldContain("publishNotReadyAddresses: false", Case.Sensitive);
        values.ShouldNotContain("publishNotReadyAddresses: true", Case.Sensitive);
        values.ShouldContain("injector:\n  enabled: false");
        values.ShouldContain("csi:\n  enabled: false");
        values.ShouldContain("ui:\n  enabled: false");

        openBaoNamespace.ShouldContain("name: openbao");
        openBaoNamespace.ShouldContain("pod-security.kubernetes.io/enforce: restricted");
        openBaoNamespace.ShouldContain("hexalith.io/platform-owner: jpiquot");
        openBaoNamespace.ShouldContain("hexalith.io/security-reviewer: murat-tea-for-jpiquot");

        serviceAccountHardening.ShouldContain("kind: ServiceAccount");
        serviceAccountHardening.ShouldContain("name: hexalith-keys");
        serviceAccountHardening.ShouldContain("automountServiceAccountToken: false");

        smokeTest.ShouldContain("kind: Job");
        smokeTest.ShouldContain("name: hexalith-keys-smoke-test");
        smokeTest.ShouldContain("automountServiceAccountToken: false");
        smokeTest.ShouldContain("runAsNonRoot: true");
        smokeTest.ShouldContain("allowPrivilegeEscalation: false");
        smokeTest.ShouldContain("- ALL");
        smokeTest.ShouldContain("value: https://hexalith-keys.openbao.svc.cluster.local:8200");
        smokeTest.ShouldContain("value: /openbao/tls/ca.crt");
        smokeTest.ShouldNotContain("tls-skip-verify");
    }

    [Fact]
    public void ProductionOverlay_AccessTelemetryConnectionPoolFitsPostgreSqlMaxConnections()
    {
        // Story 27.3 C1 load-probe precondition. The ADR two-writer envelope scales the lifecycle
        // deployment to two replicas, and each replica's Dapr sidecar opens its own state-store pool of
        // maxConns connections. PostgreSQL must seat every pooled connection plus the superuser reserve
        // and the evidence sessions the probe itself runs, otherwise the 500 events/s run fails on
        // connection exhaustion instead of on a real capacity limit.
        //
        // Every operand except the two documented ADR constants is read out of the rendered overlay.
        // Hardcoding the replica count bound the arithmetic to nothing: the shipped overlay is scaled
        // to zero, so a later scale-up or a default RollingUpdate surge pod would have added a third
        // pool (3 x 40 + 13 = 133 > 100) with the guard still green.
        const int c1ProbeReplicas = 2;
        const int superuserReservedConnections = 3;
        const int evidenceSessionHeadroom = 10;

        string root = GetRepoRoot();
        string rendered = Run(root, "kubectl", "kustomize", "deploy/kubernetes/overlays/production");
        string store = GetDocument(rendered, "Component", "access-telemetry-store");
        string lifecycle = GetDocument(rendered, "Deployment", "memories-access-telemetry");

        int maxConns = ReadComponentMetadataInt32(store, "maxConns");
        int maxConnections = ReadServerParameterInt32(rendered, "max_connections");

        // The reserve arithmetic above is only valid while the server keeps the defaults it is derived
        // from. This also catches an override of superuser_reserved_connections, which ends with the
        // same token, wherever in the rendered manifest it is set.
        rendered.ShouldNotContain("reserved_connections=");

        // Peak concurrent pods, not the declared replica count: a rolling update may run
        // maxSurge extra pods, each with its own sidecar pool. maxSurge must be pinned, because the
        // Kubernetes default is 25% and would round up to an extra pod at two replicas.
        int declaredReplicas = ReadIntegerField(lifecycle, "replicas");
        int maxSurge = ReadIntegerField(lifecycle, "maxSurge");
        int plannedReplicas = Math.Max(declaredReplicas, c1ProbeReplicas);
        int peakPods = plannedReplicas + maxSurge;

        ((peakPods * maxConns) + superuserReservedConnections + evidenceSessionHeadroom)
            .ShouldBeLessThanOrEqualTo(
                maxConnections,
                $"{peakPods} peak lifecycle pods (declared {declaredReplicas}, C1 probe {c1ProbeReplicas}, maxSurge {maxSurge}) x maxConns {maxConns}, plus {superuserReservedConnections} superuser-reserved and {evidenceSessionHeadroom} evidence connections, must fit max_connections {maxConnections}.");

        // maxUnavailable does not affect the peak-pod pool math above (it bounds old pods torn down,
        // not new pods added), but it is pinned here structurally so a drift is caught rather than
        // silently accepted, matching the deployment manifest's own pool-math comment.
        ReadIntegerField(lifecycle, "maxUnavailable").ShouldBe(1);
    }

    [Fact]
    public void ProductionOverlay_AccessTelemetryProfileSecurityContractsAreBound()
    {
        // Story 27.3 C1 immutability. AC4 requires an independent security reviewer to approve identity,
        // secrets, TLS, authorization, and encryption for the exact PG-ONPREM-1 profile, but until now
        // nothing failed when any of these drifted -- a silently weakened profile shipped green and would
        // have been certified. Each block below binds one property the C1 evidence packet certifies.
        string root = GetRepoRoot();
        string rendered = Run(root, "kubectl", "kustomize", "deploy/kubernetes/overlays/production");

        // The access-telemetry secret store must verify OpenBao's TLS identity, never skip it.
        string secrets = GetDocument(rendered, "Component", "access-telemetry-secrets");
        ReadComponentMetadata(secrets, "skipVerify").ShouldBe("false");
        ReadComponentMetadata(secrets, "tlsServerName").ShouldBe("hexalith-keys.openbao.svc.cluster.local");

        // The store must stay an actor state store; losing this disables reminders at runtime only.
        string store = GetDocument(rendered, "Component", "access-telemetry-store");
        ReadComponentMetadata(store, "actorStateStore").ShouldBe("true");

        // PostgreSQL must reject every plaintext path and keep the runtime role least-privileged.
        // pg_hba is first-match-wins, so presence assertions alone are not enough: a bare
        // `host ... scram-sha-256` line inserted above the reject rules accepts plaintext TCP while
        // every presence assertion still passes. Every TCP rule is therefore checked in order.
        string postgresqlConfig = GetDocument(rendered, "ConfigMap", "access-telemetry-postgresql-config");
        IReadOnlyList<string> hostBasedAuthenticationRules = ReadHostBasedAuthenticationRules(postgresqlConfig);
        hostBasedAuthenticationRules
            .Where(static rule => rule.StartsWith("host", StringComparison.OrdinalIgnoreCase))
            .ShouldBe(
                [
                    "hostssl all all 0.0.0.0/0 scram-sha-256",
                    "hostssl all all ::/0 scram-sha-256",
                    "hostnossl all all 0.0.0.0/0 reject",
                    "hostnossl all all ::/0 reject",
                ],
                "pg_hba TCP rules must appear exactly in this order: no rule may precede them, and no "
                    + "connection-type-agnostic `host` rule may exist at all.");

        // Weak authentication methods are excluded from the pg_hba rules themselves, not from the
        // whole ConfigMap: the init SQL legitimately contains `LOGIN PASSWORD`.
        foreach (string weak in new[] { "trust", "md5", "password" })
        {
            hostBasedAuthenticationRules.ShouldNotContain(
                rule => rule.Split(' ').Contains(weak, StringComparer.OrdinalIgnoreCase),
                $"No pg_hba rule may authenticate with '{weak}'.");
        }

        postgresqlConfig.ShouldContain("CREATE ROLE memories_access_telemetry_runtime LOGIN");
        postgresqlConfig.ShouldNotContain("SUPERUSER");
        postgresqlConfig.ShouldContain("REVOKE ALL ON DATABASE memories_access_telemetry FROM PUBLIC;");
        postgresqlConfig.ShouldContain("REVOKE ALL ON SCHEMA public FROM PUBLIC;");
        postgresqlConfig.ShouldContain("GRANT CONNECT ON DATABASE memories_access_telemetry TO memories_access_telemetry_runtime;");
        postgresqlConfig.ShouldContain("GRANT USAGE, CREATE ON SCHEMA access_telemetry TO memories_access_telemetry_runtime;");

        // Each workload reads exactly its own secrets, and only by get.
        foreach ((string role, string[] resourceNames) in new[]
        {
            ("memories-access-telemetry-secret-reader", new[] { "redis-secret", "app-api-token", "dapr-api-token", "openbao-access-telemetry-bootstrap" }),
            ("memories-access-telemetry-clock-secret-reader", new[] { "access-telemetry-clock-key", "app-api-token", "dapr-api-token", "openbao-access-telemetry-bootstrap" }),
        })
        {
            string document = GetDocument(rendered, "Role", role);
            ReadYamlSequence(document, "resourceNames").ShouldBe(resourceNames, ignoreOrder: true);
            ReadYamlSequence(document, "resources").ShouldBe(["secrets"]);
            ReadYamlSequence(document, "verbs").ShouldBe(["get"]);
        }

        // The lifecycle ACL stays deny-default with the named operations (including the Story 27.4
        // qualification adapter physical-reclamation evidence route). The verb exclusions are
        // case-insensitive: Dapr matches HTTP verbs case-insensitively, so a case-sensitive
        // substring check let `httpVerb: ["delete"]` through.
        string lifecycleConfiguration = GetDocument(rendered, "Configuration", "memories-access-telemetry-config");
        (lifecycleConfiguration.Split("defaultAction: deny").Length - 1).ShouldBe(4);
        (lifecycleConfiguration.Split("appId:").Length - 1).ShouldBe(3);
        (lifecycleConfiguration.Split("action: allow").Length - 1).ShouldBe(5);
        lifecycleConfiguration.ShouldContain("appId: memories\n");
        lifecycleConfiguration.ShouldContain("appId: memories-access-telemetry-inspector");
        lifecycleConfiguration.ShouldContain("appId: access-telemetry-adapter");
        lifecycleConfiguration.ShouldContain("name: /v1/access-telemetry/write");
        lifecycleConfiguration.ShouldContain("name: /v1/access-telemetry/heartbeat");
        lifecycleConfiguration.ShouldContain("name: /v1/access-telemetry/validate");
        lifecycleConfiguration.ShouldContain("name: /v1/access-telemetry/inspect");
        lifecycleConfiguration.ShouldContain("name: /v1/access-telemetry/physical-reclamation-evidence");
        lifecycleConfiguration.ShouldNotContain("name: /**");
        lifecycleConfiguration.ShouldNotContain("DELETE", Case.Insensitive);
        lifecycleConfiguration.ShouldNotContain("PUT", Case.Insensitive);
        lifecycleConfiguration.ShouldNotContain("PATCH", Case.Insensitive);
        lifecycleConfiguration.ShouldContain("defaultAccess: deny");
        ReadYamlSequence(lifecycleConfiguration, "allowedSecrets")
            .ShouldBe(["access-telemetry-marker-key", "redis-secret", "access-telemetry-postgresql"], ignoreOrder: true);
    }

    /// <summary>
    /// Returns every pg_hba rule in file order, with runs of whitespace collapsed. pg_hba is
    /// first-match-wins, so rule order is the security property and a presence check is not.
    /// </summary>
    private static IReadOnlyList<string> ReadHostBasedAuthenticationRules(string configMap)
    {
        string[] lines = configMap.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        int start = Array.FindIndex(lines, static line => line.TrimStart().StartsWith("pg_hba.conf:", StringComparison.Ordinal));
        start.ShouldBeGreaterThanOrEqualTo(0, "pg_hba.conf is missing from the config map.");
        int blockIndent = Indent(lines[start]);

        var rules = new List<string>();
        for (int index = start + 1; index < lines.Length; index++)
        {
            // Normalize tabs before computing indent too, so a tab-indented pg_hba.conf line is
            // measured on the same basis as the space-indented block key that bounds it.
            string raw = lines[index].Replace('\t', ' ');
            if (raw.Trim().Length == 0)
            {
                continue;
            }

            // The literal block ends at the first line that dedents back to the key's own level.
            if (Indent(raw) <= blockIndent)
            {
                break;
            }

            string rule = CollapseSpaces(raw).Trim();
            if (rule.StartsWith('#'))
            {
                continue;
            }

            if (rule.StartsWith("local", StringComparison.OrdinalIgnoreCase) ||
                rule.StartsWith("host", StringComparison.OrdinalIgnoreCase))
            {
                rules.Add(rule);
            }
        }

        rules.ShouldNotBeEmpty("pg_hba.conf declared no authentication rules.");

        return rules;
    }

    private static string CollapseSpaces(string value)
    {
        while (value.Contains("  ", StringComparison.Ordinal))
        {
            value = value.Replace("  ", " ", StringComparison.Ordinal);
        }

        return value;
    }

    /// <summary>
    /// Reads a YAML block sequence bound to its own key by indentation. The previous
    /// terminator-string form ran to end-of-document whenever the terminator was absent, silently
    /// absorbing every later sequence in the manifest, and it matched only the first occurrence of
    /// the key. This form requires the key to occur exactly once and stops at the first line that
    /// dedents out of the key's block.
    /// </summary>
    private static IReadOnlyList<string> ReadYamlSequence(string document, string key)
    {
        string[] lines = document.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        int[] keyLines = [.. lines
            .Select(static (line, index) => (line, index))
            .Where(candidate => IsKeyLine(candidate.line, key))
            .Select(static candidate => candidate.index)];
        keyLines.Length.ShouldBe(1, $"Sequence '{key}' must occur exactly once; found {keyLines.Length}.");

        int keyIndex = keyLines[0];

        // A key can be the first key of a sequence item (`- allowedSecrets:`), in which case its
        // effective indent is past the `- ` marker.
        int keyIndent = Indent(lines[keyIndex]) +
            (lines[keyIndex].TrimStart().StartsWith("- ", StringComparison.Ordinal) ? 2 : 0);
        var items = new List<string>();
        for (int index = keyIndex + 1; index < lines.Length; index++)
        {
            string line = lines[index];
            if (line.Trim().Length == 0)
            {
                continue;
            }

            string trimmed = line.Trim();

            // A comment at or past the sequence's own indent does not end the block.
            if (trimmed.StartsWith('#') && Indent(line) >= keyIndent)
            {
                continue;
            }

            // A block sequence may sit at the key's own indent or deeper; anything shallower, or any
            // line that is not a sequence item, ends the block.
            if (Indent(line) < keyIndent || !trimmed.StartsWith("- ", StringComparison.Ordinal))
            {
                break;
            }

            items.Add(trimmed[2..].Trim().Trim('"'));
        }

        items.ShouldNotBeEmpty($"Sequence '{key}' is empty.");

        return items;
    }

    /// <summary>
    /// Reads one <c>spec.metadata</c> item's inline value, bound to that item. The previous form
    /// took the next <c>value:</c> anywhere after the name, so a <c>secretKeyRef</c>-backed entry
    /// silently returned a later, unrelated entry's value.
    /// </summary>
    private static string ReadComponentMetadata(string component, string metadataName)
    {
        IReadOnlyList<string> item = ReadComponentMetadataItem(component, metadataName);
        string[] values = [.. item
            .Where(static line => line.StartsWith("value:", StringComparison.Ordinal))
            .Select(static line => line["value:".Length..].Trim().Trim('"'))];
        values.Length.ShouldBe(
            1,
            $"Component metadata '{metadataName}' must carry exactly one inline value; found {values.Length}.");

        return values[0];
    }

    /// <summary>Reads the secret name and key a <c>secretKeyRef</c>-backed metadata entry resolves from.</summary>
    private static (string SecretName, string Key) ReadComponentMetadataSecretRef(string component, string metadataName)
    {
        IReadOnlyList<string> item = ReadComponentMetadataItem(component, metadataName);
        int reference = item.ToList().IndexOf("secretKeyRef:");
        reference.ShouldBeGreaterThanOrEqualTo(0, $"Component metadata '{metadataName}' is not secretKeyRef-backed.");
        item.ShouldNotContain(
            static line => line.StartsWith("value:", StringComparison.Ordinal),
            $"Component metadata '{metadataName}' must not carry an inline value beside its secretKeyRef.");

        // Read the reference's own name/key, never the item's `name: {metadataName}` line.
        IReadOnlyList<string> body = [.. item.Skip(reference + 1)];

        return (ReadScalar(body, "name:"), ReadScalar(body, "key:"));
    }

    /// <summary>
    /// Returns the trimmed lines of one <c>spec.metadata</c> item, from its <c>- name:</c> line up
    /// to the next item or the end of the sequence.
    /// </summary>
    private static IReadOnlyList<string> ReadComponentMetadataItem(string component, string metadataName)
    {
        string[] lines = component.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        int start = -1;
        int itemIndent = -1;
        for (int index = 0; index < lines.Length; index++)
        {
            string trimmed = lines[index].Trim();
            if (trimmed.StartsWith("- ", StringComparison.Ordinal) &&
                string.Equals(trimmed[2..].Trim(), $"name: {metadataName}", StringComparison.Ordinal))
            {
                start.ShouldBe(-1, $"Component metadata '{metadataName}' must occur exactly once.");
                start = index;
                itemIndent = Indent(lines[index]);
            }
        }

        start.ShouldBeGreaterThanOrEqualTo(0, $"Component metadata '{metadataName}' is missing.");

        var item = new List<string> { $"name: {metadataName}" };
        for (int index = start + 1; index < lines.Length; index++)
        {
            string line = lines[index];
            if (line.Trim().Length == 0)
            {
                continue;
            }

            // A dedent, or the next `- ` item at the same indent, ends this item.
            if (Indent(line) <= itemIndent)
            {
                break;
            }

            item.Add(line.Trim());
        }

        return item;
    }

    private static string ReadScalar(IReadOnlyList<string> item, string key)
    {
        string[] values = [.. item
            .Where(line => line.StartsWith(key, StringComparison.Ordinal) && line.Length > key.Length)
            .Select(line => line[key.Length..].Trim().Trim('"'))];
        values.Length.ShouldBe(1, $"Expected exactly one '{key}' in the item; found {values.Length}.");

        return values[0];
    }

    private static int ReadComponentMetadataInt32(string component, string metadataName)
        => int.Parse(ReadComponentMetadata(component, metadataName), CultureInfo.InvariantCulture);

    /// <summary>
    /// Reads a PostgreSQL server parameter from the whole rendered manifest, not from one document.
    /// The parameter can be set from the StatefulSet command line or from the config ConfigMap, and
    /// the previous single-document, first-occurrence form was voided by either.
    /// </summary>
    private static int ReadServerParameterInt32(string rendered, string parameterName)
    {
        MatchCollection matches = Regex.Matches(
            rendered,
            $@"(?<![A-Za-z0-9_]){Regex.Escape(parameterName)}\s*=\s*(?<value>\d+)",
            RegexOptions.None,
            TimeSpan.FromSeconds(5));
        matches.Count.ShouldBe(
            1,
            $"PostgreSQL server parameter '{parameterName}' must be set exactly once across the rendered manifest; found {matches.Count}.");

        return int.Parse(matches[0].Groups["value"].Value, CultureInfo.InvariantCulture);
    }

    private static int ReadIntegerField(string document, string key)
    {
        MatchCollection matches = Regex.Matches(
            document,
            $@"^\s*{Regex.Escape(key)}:\s*(?<value>\d+)\s*$",
            RegexOptions.Multiline,
            TimeSpan.FromSeconds(5));
        matches.Count.ShouldBe(1, $"Field '{key}' must occur exactly once; found {matches.Count}.");

        return int.Parse(matches[0].Groups["value"].Value, CultureInfo.InvariantCulture);
    }

    private static int Indent(string line) => line.Length - line.TrimStart().Length;

    private static bool IsKeyLine(string line, string key)
    {
        string trimmed = line.TrimStart();
        if (trimmed.StartsWith("- ", StringComparison.Ordinal))
        {
            trimmed = trimmed[2..].TrimStart();
        }

        return trimmed.StartsWith($"{key}:", StringComparison.Ordinal) &&
            trimmed[(key.Length + 1)..].Trim().Length == 0;
    }

    private static string GetDocument(string rendered, string kind, string name)
    {
        foreach (string document in rendered.Split("\n---", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if ((document.StartsWith($"kind: {kind}\n", StringComparison.Ordinal)
                    || document.Contains($"\nkind: {kind}\n", StringComparison.Ordinal))
                && document.Contains($"\n  name: {name}\n", StringComparison.Ordinal))
            {
                return document;
            }
        }

        throw new ShouldAssertException($"Rendered manifest did not contain {kind}/{name}.");
    }

    /// <summary>Returns every rendered document of the given top-level kind, in render order.</summary>
    private static IEnumerable<string> GetDocuments(string rendered, string kind)
        => rendered
            .Split("\n---", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(document => document.StartsWith($"kind: {kind}\n", StringComparison.Ordinal)
                || document.Contains($"\nkind: {kind}\n", StringComparison.Ordinal));

    /// <summary>
    /// Reads <c>metadata.name</c>: the only two-space-indented <c>name:</c> key that is not a sequence item.
    /// </summary>
    private static string ReadMetadataName(string document)
    {
        MatchCollection names = Regex.Matches(
            document.Replace("\r\n", "\n", StringComparison.Ordinal),
            @"^  name: (?<name>\S+)$",
            RegexOptions.Multiline,
            TimeSpan.FromSeconds(5));
        names.Count.ShouldBe(1, $"Expected exactly one metadata name; found {names.Count}.");

        return names[0].Groups["name"].Value;
    }

    private static string GetDocumentByNamePrefix(string rendered, string kind, string namePrefix)
    {
        foreach (string document in rendered.Split("\n---", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if ((document.StartsWith($"kind: {kind}\n", StringComparison.Ordinal)
                    || document.Contains($"\nkind: {kind}\n", StringComparison.Ordinal))
                && document.Contains($"\n  name: {namePrefix}", StringComparison.Ordinal))
            {
                return document;
            }
        }

        throw new ShouldAssertException($"Rendered manifest did not contain {kind} named with prefix {namePrefix}.");
    }

    internal static string Read(string root, string relativePath)
        // Line endings are normalized here so multi-line literal assertions (for example the
        // `  ha:\n    enabled: true\n    replicas: 3\n` block) hold regardless of how the working tree
        // materializes the file. `.gitattributes` pins `*.yaml` to LF today, which is the only reason the
        // un-normalized form worked; the sibling OpenBaoPlatformDocumentationTests already normalized, so
        // the pair would otherwise fail asymmetrically if that ever changed.
        => File.ReadAllText(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)))
            .Replace("\r\n", "\n", StringComparison.Ordinal);

    [Fact]
    public void QualificationOverlay_AdoptsExactApprovedBytesAndKeepsDerivedEvidenceDisabled()
    {
        string root = GetRepoRoot();
        const string candidateRoot = "_bmad-output/planning-artifacts/c1-security-prerequisites-2026-10-04/profile-candidate/";
        const string currentHash = "95aa36e8aba8d9914566f6df894c33098739251040dd0cc4b2917f76a994ccdb";
        (string Candidate, string Active)[] copies =
        [
            ("openbao-values.candidate.yaml", "deploy/openbao/values.yaml"),
            ("postgresql.candidate.yaml", "deploy/kubernetes/base/access-telemetry-postgresql.yaml"),
            ("lifecycle-deployments.candidate.yaml", "deploy/kubernetes/base/access-telemetry-deployments.yaml"),
            ("physical-reporter.candidate.yaml", "deploy/kubernetes/overlays/qualification/physical-evidence-reporter-job.yaml"),
        ];
        foreach ((string candidate, string active) in copies)
        {
            File.ReadAllBytes(Path.Combine(root, active)).ShouldBe(File.ReadAllBytes(Path.Combine(root, candidateRoot + candidate)));
        }

        string qualification = Run(root, "kubectl", "kustomize", "deploy/kubernetes/overlays/qualification");
        qualification.ShouldContain("ACCESS_TELEMETRY_COMPONENT_PROFILE_HASH: " + currentHash);
        qualification.ShouldContain("hexalith.io/profile-id: postgresql-v2-dapr-1.18.1-postgresql-18.6-onprem-k8s1-openebs-local-retain-400g-qualification-kvm-v3");
        Match gate = Regex.Match(qualification, @"(?m)^  gate\.json: '(?<json>\{[^\r\n]+\})'$");
        gate.Success.ShouldBeTrue();
        using JsonDocument gateDocument = JsonDocument.Parse(gate.Groups["json"].Value);
        gateDocument.RootElement.EnumerateObject().Count().ShouldBe(4);
        gateDocument.RootElement.GetProperty("profileSha256").GetString().ShouldBe(currentHash);
        gateDocument.RootElement.GetProperty("state").GetString().ShouldBe("disabled");
        gateDocument.RootElement.GetProperty("expiresUtcMs").GetInt64().ShouldBe(0);
        Match evidence = Regex.Match(qualification, @"(?m)^  evidence\.json: '(?<json>\{[^\r\n]+\})'$");
        evidence.Success.ShouldBeTrue();
        using JsonDocument report = JsonDocument.Parse(evidence.Groups["json"].Value);
        report.RootElement.GetProperty("componentProfileHash").GetString().ShouldBe(currentHash);
        report.RootElement.GetProperty("observedAtUnixMilliseconds").GetInt64().ShouldBe(0);
        qualification.ShouldContain("\"state\":\"disabled\"");
        qualification.ShouldContain("holderIdentity: \"\"");
        qualification.ShouldContain("leaseDurationSeconds: 0");
        Regex.Matches(qualification, @"(?m)^  replicas: 0$").Count.ShouldBeGreaterThanOrEqualTo(2);
        qualification.ShouldContain("suspend: true");
        Read(root, "deploy/openbao/smoke-test.yaml").ShouldContain("2.6.0@sha256:900bb64d0671cd1d82b693c56206f7263b582445f3a3bb6ba6e5213f524a6653");
    }

    internal static string Run(string root, string fileName, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = root,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Failed to start {fileName}.");
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        process.ExitCode.ShouldBe(0, error);
        return output;
    }

    internal static string GetRepoRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null && !File.Exists(Path.Combine(current.FullName, "Hexalith.Memories.slnx")))
        {
            current = current.Parent;
        }

        return current?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }
}
