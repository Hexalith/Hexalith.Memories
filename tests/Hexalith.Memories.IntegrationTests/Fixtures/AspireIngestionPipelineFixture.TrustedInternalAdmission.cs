// <copyright file="AspireIngestionPipelineFixture.TrustedInternalAdmission.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Fixtures;

using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

using Dapr.Workflow;
using Dapr.Workflow.Client;
using Dapr.Workflow.Registration;

using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

using StackExchange.Redis;

using Aspire.Hosting.ApplicationModel;

using Hexalith.EventStore.Contracts.Routing;
using Hexalith.Memories.AppHost;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.Server.Serialization;
using Hexalith.Memories.Server.Tenants;

/// <summary>Isolated mTLS, native EventStore and exact workload ACL resources for trusted admission tests.</summary>
public sealed partial class AspireIngestionPipelineFixture
{
    private const string TrustedFixtureSection = "TrustedInternalAdmissionFixture:";
    private const string WorkloadIssuer = "https://fixture.memories.test/workload";
    private const string DaprImage = "daprio/dapr:1.19.3@sha256:06e325497e887fb2f410ac5f398dc8f48d54673a7a60d536ceaddf0fc56618fa";
    private const string SentryImage = "daprio/sentry:1.19.3@sha256:da43dbb534adbf32bf34e4b3be7bafd591ea5aa83f34e553aba7eec95a145eeb";

    internal const string PubSubComponent = "memories-intake";
    internal const string PubSubTopic = "memories-events";


    private readonly bool _enableTrustedAdmission;
    private readonly bool _enrollPubSub;
    private readonly bool _pubSubRestoreTenant;
    private string? _pubSubCallerDirectory;
    private string? _pubSubLauncher;
    private string? _pubSubPeerConfig;
    private string? _pubSubCredentials;
    private IContainer? _pubSubBroker;
    private ConnectionMultiplexer? _pubSubBrokerObserver;

    /// <summary>Gets the fixture's stream-only broker observer.</summary>
    internal IDatabase PubSubBrokerObserver => (_pubSubBrokerObserver
        ?? throw new InvalidOperationException("The enrolled broker has not started.")).GetDatabase();

    internal string? WorkerDaprApiToken => _trustedWorkerApiToken ?? DaprApiToken;

    private string PubSubTenant => _pubSubRestoreTenant ? EventStoreRestoreTenantId : EventStoreMappedTenantId;

    /// <summary>Creates a client for the isolated publisher; the receiver token never reaches this client.</summary>
    internal HttpClient CreateScopedPublisherClient() => CreateTrustedInvocationClient(allowlisted: true);

    internal DaprWorkflowClient CreateWorkflowClient()
    {
        Match? listener = GetLogEntriesSince(0)
            .Where(entry => AspireIngestionPipelineFixture.IsExactDaprSidecarLogCategory(entry.Category, "memories-dapr-cli"))
            .Select(entry => Regex.Match(entry.Message, @"API gRPC server is running on port (?<port>\d+)"))
            .LastOrDefault(match => match.Success);
        if (listener is null)
        {
            throw new InvalidOperationException("The fixture sidecar did not report its gRPC API port.");
        }

        int port = int.Parse(listener.Groups["port"].Value, CultureInfo.InvariantCulture);
        var builder = new DaprWorkflowClientBuilder();
        builder.UseGrpcEndpoint($"http://127.0.0.1:{port}");
        if (WorkerDaprApiToken is { } apiToken)
        {
            builder.UseDaprApiToken(apiToken);
        }

        return builder.Build();
    }

    internal static async Task<string[]> SnapshotWorkflowIdsAsync(DaprWorkflowClient workflows, CancellationToken token)
    {
        List<string> ids = [];
        string? cursor = null;
        do
        {
            WorkflowInstancePage page = await workflows.ListInstanceIdsAsync(cursor, cancellation: token);
            ids.AddRange(page.InstanceIds);
            cursor = page.ContinuationToken;
        }
        while (!string.IsNullOrEmpty(cursor));

        return ids.Order(StringComparer.Ordinal).ToArray();
    }

    private readonly List<Process> _trustedProcesses = [];
    private readonly string _trustedCallerToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private readonly string _unknownCallerToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private Dictionary<string, string?>? _trustedAdmissionConfiguration;
    private string? _trustedReceiverToken;
    private string? _trustedWorkerApiToken;
    private string? _trustedGatewaySigner;
    private int? _trustedRedisPort;
    private Uri? _trustedCallerEndpoint;
    private Uri? _unknownCallerEndpoint;

    /// <summary>Gets the fixture's receiving Server and local workflow identity.</summary>
    internal string TrustedReceiverAppId => _daprAppId;

    /// <summary>Gets the test-only allowlisted caller.</summary>
    internal string TrustedCallerAppId => _daprAppId + "-allowed";

    private bool _enableResume;

    /// <summary>Enables bound ingestion commands for the dedicated native resume fixture only.</summary>
    internal void EnableNativeResume() => _enableResume = true;

    /// <summary>Gets a fixture tenant intended to admit the test-only caller.</summary>
    internal string TrustedTenant => _enableResume
        ? "a" + _daprAppId.Substring("memories-it-".Length, 19)
        : "admission-a-" + _daprAppId["memories-it-".Length..];

    /// <summary>Gets a second fixture tenant with independently committed membership.</summary>
    internal string OtherTrustedTenant => "admission-b-" + _daprAppId["memories-it-".Length..];

    /// <summary>Gets an allowed ACL path whose tenant has no EventStore lifecycle stream.</summary>
    internal string MissingTrustedTenant => "admission-c-" + _daprAppId["memories-it-".Length..];

    private string UnknownCallerAppId => _daprAppId + "-unknown";

    /// <summary>Creates a client for an authenticated Dapr caller sidecar, without the receiver application token.</summary>
    internal HttpClient CreateTrustedInvocationClient(bool allowlisted)
    {
        Uri endpoint = (allowlisted ? _trustedCallerEndpoint : _unknownCallerEndpoint)
            ?? throw new InvalidOperationException("The trusted invocation sidecar has not been started.");
        return CreateDaprSidecarClient(endpoint, allowlisted ? _trustedCallerToken : _unknownCallerToken);
    }

    /// <summary>Builds the fixture invocation URL for the exact receiving app and tenant case list.</summary>
    internal string TrustedCaseListPath(string tenantId) => TrustedInvocationPath(TrustedCaseOperation(tenantId));

    /// <summary>Builds a Dapr invocation URL targeting the fixture receiver.</summary>
    internal string TrustedInvocationPath(string operation) => $"/v1.0/invoke/{_daprAppId}/method/{operation.TrimStart('/')}";

    /// <summary>Restores only the fixture's stale compatibility projection, leaving EventStore untouched.</summary>
    internal async Task RestoreStaleTenantProjectionAsync(TenantRegistryEntry captured, CancellationToken cancellationToken)
    {
        HttpClient client = _daprStateClient ?? throw new InvalidOperationException("The Dapr state client has not started.");
        string key = $"tenant-registry-{captured.Tenant.Id}";
        (_, string? etag) = await GetDaprStateAsync<StoredTenantRegistryEntry>(client, key, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrEmpty(etag))
        {
            throw new InvalidOperationException("The tenant projection has no current ETag.");
        }

        await SaveDaprStateAsync(client, key, PersistenceModelMapper.ToStored(captured), cancellationToken, etag).ConfigureAwait(false);
    }

    private async Task PrepareTrustedAdmissionAsync(CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsLinux())
        {
            throw new PlatformNotSupportedException("Trusted admission requires the Linux Dapr fixture.");
        }

        string root = Path.Combine(Path.GetDirectoryName(_tempDaprConfigPath)!, "trusted-admission");
        OpenBaoProtectedFileSystem.CreateDirectory(root);
        string credentials = Path.Combine(root, "credentials");
        OpenBaoProtectedFileSystem.CreateDirectory(credentials);
        string runtimePath = Path.Combine(root, "runtime");
        string runtimeBin = Path.Combine(runtimePath, ".dapr", "bin");
        Directory.CreateDirectory(runtimeBin);
        Directory.CreateDirectory(Path.Combine(runtimePath, ".dapr", "components"));
        string daprd = Path.Combine(root, "daprd");

        string peerConfig = Path.Combine(root, "peers.yaml");
        string serverConfig = Path.Combine(root, "receiver.yaml");
        string gatewayConfig = Path.Combine(root, "gateway.yaml");
        string domainConfig = Path.Combine(root, "domain.yaml");
        string baseConfig = await File.ReadAllTextAsync(_tempDaprConfigPath!, cancellationToken).ConfigureAwait(false);
        string accessControl = """
              mtls:
                enabled: true
              accessControl:
                defaultAction: deny
                trustDomain: public
            """;
        string[] routes = [TrustedTenant, OtherTrustedTenant, MissingTrustedTenant];
        string receiverPolicies = Policy(TrustedCallerAppId, "GET", [.. routes.Select(TrustedCaseOperation)])
            + Environment.NewLine + Policy(UnknownCallerAppId, "GET", [.. routes.Select(TrustedCaseOperation)]);
        string gatewayPolicy = Policy(_daprAppId, "POST",
            ["/api/v1/streams/read/workload", "/api/v1/commands/workload", "/api/v1/commands/bound/workload"]);
        await File.WriteAllTextAsync(peerConfig, baseConfig + Environment.NewLine + accessControl, cancellationToken);
        await File.WriteAllTextAsync(serverConfig,
            baseConfig + Environment.NewLine + accessControl + "\n    policies:\n" + receiverPolicies, cancellationToken);
        await File.WriteAllTextAsync(gatewayConfig,
            baseConfig + Environment.NewLine + accessControl + "\n    policies:\n" + gatewayPolicy, cancellationToken);
        await File.WriteAllTextAsync(domainConfig,
            baseConfig + Environment.NewLine + accessControl + "\n    policies:\n"
                + Policy("eventstore", "POST", ["/process", "/replay-state", "/query", "/project", "/admin/operational-index-metadata"]),
            cancellationToken);

        int sentryPort = FreePort();
        await ExtractTrustedBinariesAsync(SentryImage, root, ["sentry"], cancellationToken);
        await ExtractTrustedBinariesAsync(DaprImage, root, ["daprd", "placement", "scheduler"], cancellationToken);
        string sentryBinary = Path.Combine(root, "sentry");
        Process sentry = StartTrustedProcess(sentryBinary,
            ["--issuer-credentials", credentials, "--trust-domain", "localhost", "--port", Port(sentryPort),
                "--listen-address", "127.0.0.1", "--healthz-port", Port(FreePort()), "--oidc-server-listen-port",
                Port(FreePort()), "--enable-metrics=false", "--config", peerConfig]);
        string[] files = ["ca.crt", "issuer.crt", "issuer.key"];
        while (files.Any(file => !File.Exists(Path.Combine(credentials, file))))
        {
            if (sentry.HasExited)
            {
                throw new InvalidOperationException($"The isolated Dapr Sentry exited with code {sentry.ExitCode}.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
        }

        (string placementAddress, string schedulerAddress) =
            await StartTrustedControlPlaneAsync(root, credentials, sentryPort, cancellationToken);

        string workflowPolicies = Path.Combine(root, "workflow-policies");
        Directory.CreateDirectory(workflowPolicies);
        await File.WriteAllTextAsync(Path.Combine(workflowPolicies, "worker.yaml"), $$"""
            apiVersion: dapr.io/v1alpha1
            kind: WorkflowAccessPolicy
            metadata:
              name: trusted-admission-worker
              namespace: default
            scopes:
              - {{_daprAppId}}
            spec:
              rules: []
            """, cancellationToken);

        string launcher = Path.Combine(runtimeBin, "daprd");
        string launchScript = $$"""
            #!/bin/sh
            previous=''
            for argument in "$@"; do
                if [ "$previous" = '--app-id' ] && [ "$argument" = '{{_daprAppId}}' ]; then
                    set -- "$@" --resources-path {{ShellArgument(workflowPolicies)}}
                    break
                fi
                previous="$argument"
            done
            exec {{ShellArgument(daprd)}} "$@" --enable-mtls --sentry-address 127.0.0.1:{{Port(sentryPort)}} --enable-metrics=false
            """;
        await File.WriteAllTextAsync(launcher, launchScript.ReplaceLineEndings("\n") + "\n", cancellationToken);
        File.SetUnixFileMode(launcher, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        _trustedReceiverToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _trustedWorkerApiToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _trustedGatewaySigner = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _trustedRedisPort = FreePort();
        RouteCatalogDeclaredInvocation[] receiverInvocations =
        [
            .. from caller in new[] { TrustedCallerAppId, UnknownCallerAppId }
               from tenant in routes
               select new RouteCatalogDeclaredInvocation(caller, TrustedCaseOperation(tenant), ["GET"]),
        ];
        _trustedAdmissionConfiguration = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [TrustedFixtureSection + "CredentialsDirectory"] = credentials,
            // The retained route catalog and its digest key share the same fixture lifetime.
            [TrustedFixtureSection + "CatalogDigestKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            [TrustedFixtureSection + "RedisPort"] = Port(_trustedRedisPort.Value),
            [TrustedFixtureSection + "RuntimePath"] = runtimePath,
            [TrustedFixtureSection + "ReceiverConfig"] = serverConfig,
            [TrustedFixtureSection + "ReceiverInvocations"] = JsonSerializer.Serialize(receiverInvocations, JsonSerializerOptions.Web),
            [TrustedFixtureSection + "GatewayConfig"] = gatewayConfig,
            [TrustedFixtureSection + "PeerConfig"] = peerConfig,
            [TrustedFixtureSection + "DomainConfig"] = domainConfig,
            [TrustedFixtureSection + "Namespace"] = "default",
            [TrustedFixtureSection + "PlacementAddress"] = placementAddress,
            [TrustedFixtureSection + "SchedulerAddress"] = schedulerAddress,
            [TrustedFixtureSection + "ReceiverChannelToken"] = _trustedReceiverToken,
            [TrustedFixtureSection + "WorkerApiToken"] = _trustedWorkerApiToken,
            [TrustedFixtureSection + "WorkloadSigningKey"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
        };

        if (_enrollPubSub)
        {
            _pubSubCallerDirectory = Path.Combine(root, "pubsub");
            Directory.CreateDirectory(_pubSubCallerDirectory);
            _pubSubLauncher = launcher;
            _pubSubPeerConfig = peerConfig;
            _pubSubCredentials = credentials;
            string writerPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            await StartPubSubBrokerAsync(writerPassword, cancellationToken);
            string component = Path.Combine(_pubSubCallerDirectory, "pubsub.yaml");
            await File.WriteAllTextAsync(component, $$"""
                apiVersion: dapr.io/v1alpha1
                kind: Component
                metadata:
                  name: {{PubSubComponent}}
                spec:
                  type: pubsub.redis
                  version: v1
                  metadata:
                    - name: redisHost
                      value: "127.0.0.1:{{_pubSubBroker!.GetMappedPublicPort(6379)}}"
                    - name: redisUsername
                      value: "sidecar"
                    - name: redisPassword
                      value: "{{writerPassword}}"
                    - name: allowedTopics
                      value: "{{PubSubTopic}}"
                    - name: protectedTopics
                      value: "{{PubSubTopic}}"
                    - name: publishingScopes
                      value: "{{TrustedCallerAppId}}={{PubSubTopic}};{{_daprAppId}}="
                    - name: subscriptionScopes
                      value: "{{TrustedCallerAppId}}=;{{_daprAppId}}={{PubSubTopic}}"
                scopes:
                  - {{TrustedCallerAppId}}
                  - {{_daprAppId}}
                """, cancellationToken);
            File.SetUnixFileMode(component, UnixFileMode.UserRead);
            string binding = Path.Combine(root, "pubsub-binding.json");
            await File.WriteAllTextAsync(binding, JsonSerializer.Serialize(new
            {
                component = PubSubComponent,
                topic = PubSubTopic,
                publisher = TrustedCallerAppId,
            }), cancellationToken);
            File.SetUnixFileMode(binding, UnixFileMode.UserRead);
            _trustedAdmissionConfiguration.Add(TrustedFixtureSection + "PubSubComponentPath", component);
            _trustedAdmissionConfiguration.Add(TrustedFixtureSection + "PubSubBindingPath", binding);

            await File.WriteAllTextAsync(Path.Combine(workflowPolicies, "pubsub-retry.yaml"), $$"""
                apiVersion: dapr.io/v1alpha1
                kind: Resiliency
                metadata:
                  name: memories-intake-retry
                scopes:
                  - {{_daprAppId}}
                spec:
                  policies:
                    retries:
                      delivery:
                        policy: constant
                        duration: 250ms
                        maxRetries: 4
                  targets:
                    components:
                      {{PubSubComponent}}:
                        inbound:
                          retry: delivery
                """, cancellationToken);
        }
        else
        {
            _trustedCallerEndpoint = await StartCallerAsync(TrustedCallerAppId, launcher, peerConfig, credentials, cancellationToken);
            _unknownCallerEndpoint = await StartCallerAsync(UnknownCallerAppId, launcher, peerConfig, credentials, cancellationToken);
        }
    }

    private async Task StartPubSubBrokerAsync(string writerPassword, CancellationToken cancellationToken)
    {
        const string aclPath = "/tmp/memories-pubsub.acl";
        string observerPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        string redisAcl = $"""
            user default off
            user sidecar on #{PasswordHash(writerPassword)} ~{PubSubTopic} +@all -@admin -@dangerous +info
            user observer on #{PasswordHash(observerPassword)} ~{PubSubTopic} +xrevrange +hello +ping +echo +info +select +client|setinfo +client|setname
            """;
        _pubSubBroker = new ContainerBuilder(RedisStackFixture.RedisStackImage)
            .WithPortBinding(0, 6379)
            .WithResourceMapping(Encoding.UTF8.GetBytes(redisAcl + "\n"), FilePath.Of(aclPath))
            .WithEnvironment("REDIS_ARGS", $"--aclfile {aclPath}")
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(6379))
            .Build();
        await _pubSubBroker.StartAsync(cancellationToken);
        _pubSubBrokerObserver = await ConnectionMultiplexer.ConnectAsync(new ConfigurationOptions
        {
            EndPoints = { { IPAddress.Loopback.ToString(), _pubSubBroker.GetMappedPublicPort(6379) } },
            User = "observer",
            Password = observerPassword,
            AllowAdmin = false,
        });

        static string PasswordHash(string password)
            => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(password)));
    }

    private async Task StartPubSubCallersAsync(CancellationToken cancellationToken)
    {
        _trustedCallerEndpoint = await StartCallerAsync(
            TrustedCallerAppId, _pubSubLauncher!, _pubSubPeerConfig!, _pubSubCredentials!, cancellationToken, _pubSubCallerDirectory);
        _unknownCallerEndpoint = await StartCallerAsync(
            UnknownCallerAppId, _pubSubLauncher!, _pubSubPeerConfig!, _pubSubCredentials!, cancellationToken);
    }

    private void UseTrustedFixtureRedisPort(IEnumerable<IResource> resources)
    {
        if (_trustedRedisPort is { } port)
        {
            ContainerResource redis = resources.OfType<ContainerResource>().Single(resource => resource.Name == "memories-vectors");
            redis.Annotations.OfType<EndpointAnnotation>().Single(endpoint => endpoint.Name == "redis").Port = port;
        }
    }

    private async Task ActivateTrustedFixtureWriterProtocolAsync(HttpClient gateway, CancellationToken cancellationToken)
    {
        using var probe = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        probe.CancelAfter(TimeSpan.FromMinutes(2));
        bool? requiresActivation;
        while ((requiresActivation = await RequiresWriterProtocolActivationAsync(gateway, probe.Token).ConfigureAwait(false)) is null)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250), probe.Token).ConfigureAwait(false);
        }

        if (!requiresActivation.Value)
        {
            return;
        }

        // This fixture owns a new Redis volume and has admitted no EventStore commands or projection work.
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/projections/delivery-writer-protocol/activate")
        {
            Content = JsonContent.Create(new
            {
                CutoverCommit = "trusted-admission-" + _daprAppId,
                BackupReference = "new-empty-fixture-store-" + _daprAppId,
                WritersQuiesced = true,
                RetryWorkersQuiesced = true,
                DowngradeProhibitedAcknowledged = true,
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",
            MintServerBearer("integration-test-admission-bootstrap", tenantId: null,
                lifetime: TimeSpan.FromMinutes(2), eventStoreGlobalAdministrator: true, signingKey: _trustedGatewaySigner));
        using HttpResponseMessage response = await gateway.SendAsync(request, probe.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    private static async Task<bool?> RequiresWriterProtocolActivationAsync(HttpClient gateway, CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage health = await gateway.GetAsync("/ready", cancellationToken).ConfigureAwait(false);
            if (health.IsSuccessStatusCode)
            {
                return false;
            }

            if (health.StatusCode != HttpStatusCode.ServiceUnavailable)
            {
                return null;
            }

            JsonElement body = await health.Content.ReadFromJsonAsync<JsonElement>(cancellationToken).ConfigureAwait(false);
            return body.TryGetProperty("results", out JsonElement checks)
                && checks.EnumerateObject()
                    .Where(check => check.Value.TryGetProperty("status", out JsonElement status) && status.GetString() == "Unhealthy")
                    .Select(check => check.Name)
                    .SequenceEqual(["projection-delivery-writer-protocol"], StringComparer.Ordinal)
                ? true
                : null;
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException)
        {
            return null;
        }
    }

    private static async Task ExtractTrustedBinariesAsync(
        string image, string root, string[] binaries, CancellationToken cancellationToken)
    {
        try
        {
            _ = await RunProcessCommandAsync("docker", $"image inspect --format {{{{.Id}}}} {image}", cancellationToken);
        }
        catch (InvalidOperationException exception) when (exception.Message.Contains("No such image", StringComparison.OrdinalIgnoreCase))
        {
            await RunProcessCommandAsync("docker", $"pull {image}", cancellationToken);
        }

        string container = $"memories-trusted-admission-{Guid.NewGuid():N}";
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            // Give the daemon a bounded window to finish creating the named container before cleanup.
            using var createTimeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
            await RunProcessCommandAsync("docker", $"create --pull=never --name {container} --entrypoint /{binaries[0]} {image}",
                createTimeout.Token);
            foreach (string binary in binaries)
            {
                string destination = Path.Combine(root, binary);
                await RunProcessCommandAsync("docker", $"cp {container}:/{binary} \"{destination}\"", cancellationToken);
            }
        }
        finally
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            try
            {
                await RunProcessCommandAsync("docker", $"rm --force --volumes {container}", timeout.Token);
            }
            catch (InvalidOperationException exception) when (exception.Message.Contains("No such container", StringComparison.OrdinalIgnoreCase))
            {
                // An unsuccessful create can leave no container to remove.
            }
        }
    }

    private async Task<(string Placement, string Scheduler)> StartTrustedControlPlaneAsync(
        string root, string credentials, int sentryPort, CancellationToken cancellationToken)
    {
        int placementPort = FreePort();
        int schedulerPort = FreePort();
        int placementHealth = FreePort();
        int schedulerHealth = FreePort();
        string placementAddress = $"127.0.0.1:{Port(placementPort)}";
        string schedulerAddress = $"127.0.0.1:{Port(schedulerPort)}";
        string[] tls =
        [
            "--tls-enabled", $"--sentry-address=127.0.0.1:{Port(sentryPort)}", "--trust-domain=localhost",
            $"--trust-anchors-file={Path.Combine(credentials, "ca.crt")}", "--listen-address=127.0.0.1",
            "--healthz-listen-address=127.0.0.1", "--enable-metrics=false",
        ];
        // Placement also binds a Raft peer listener. Its default port 8201 is shared across test processes.
        Process placement = StartTrustedProcess(Path.Combine(root, "placement"),
            [.. tls, $"--port={Port(placementPort)}", $"--healthz-port={Port(placementHealth)}",
                $"--initial-cluster=dapr-placement-0=127.0.0.1:{Port(FreePort())}"]);
        Process scheduler = StartTrustedProcess(Path.Combine(root, "scheduler"),
            [.. tls, $"--port={Port(schedulerPort)}", $"--healthz-port={Port(schedulerHealth)}",
                $"--etcd-data-dir={Path.Combine(root, "scheduler-data")}",
                $"--override-broadcast-host-port={schedulerAddress}", $"--etcd-client-port={Port(FreePort())}",
                $"--etcd-initial-cluster=dapr-scheduler-server-0=http://127.0.0.1:{Port(FreePort())}"]);

        await Task.WhenAll(WaitReadyAsync(placement, placementHealth), WaitReadyAsync(scheduler, schedulerHealth));
        return (placementAddress, schedulerAddress);

        async Task WaitReadyAsync(Process peer, int healthPort)
        {
            using var readiness = new HttpClient { Timeout = TimeSpan.FromSeconds(1) };
            while (!peer.HasExited)
            {
                try
                {
                    using HttpResponseMessage response = await readiness.GetAsync(
                        $"http://127.0.0.1:{Port(healthPort)}/healthz", cancellationToken);
                    if (response.IsSuccessStatusCode)
                    {
                        return;
                    }
                }
                catch (Exception exception) when (exception is HttpRequestException
                    || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
                {
                    // The fixture control plane has not opened its health listener yet.
                }

                await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
            }

            throw new InvalidOperationException($"The isolated Dapr {Path.GetFileName(peer.StartInfo.FileName)} exited with code {peer.ExitCode}.");
        }
    }

    /// <summary>Keeps Dapr from querying the proxy for actor registrations while the gateway builds.</summary>
    internal static void ConfigureDirectGatewayEndpoint(IResource gateway)
    {
        EndpointAnnotation http = gateway.Annotations.OfType<EndpointAnnotation>().Single(endpoint => endpoint.Name == "http");
        http.IsExplicitlyProxied = false;
        http.Port = http.TargetPort = FreePort();
    }

    private void ConfigureTrustedAdmissionGateway(IResource gateway, IResource receiver)
    {
        ConfigureDirectGatewayEndpoint(gateway);
        using RSA rsa = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(rsa.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo());
        string signingKey = _trustedAdmissionConfiguration![TrustedFixtureSection + "WorkloadSigningKey"]!;
        string[] commandDomains = (_enrollPubSub && _pubSubRestoreTenant) || _enableResume
            ? [MemoriesDomain.Tenants, MemoriesDomain.Cases, MemoriesDomain.MemoryUnits]
            : [MemoriesDomain.Tenants, MemoriesDomain.Cases];
        gateway.Annotations.Add(new EnvironmentCallbackAnnotation(context =>
        {
            ConfigureWorkloadAuthentication(context, signingKey, "eventstore", "eventstore");
            context.EnvironmentVariables["Authentication__JwtBearer__SigningKey"] = _trustedGatewaySigner
                ?? throw new InvalidOperationException("The fixture Gateway signer is unavailable.");
            SetSingleSymmetricAlgorithm(context.EnvironmentVariables, "Authentication__JwtBearer__AllowedAlgorithms");
            context.EnvironmentVariables["Authentication__DaprInternal__AllowedCallers__0"] = _daprAppId;
            context.EnvironmentVariables[$"Authentication__BoundStreamRead__AllowedDomains__{_daprAppId}"] =
                string.Join(',', MemoriesDomain.Tenants, MemoriesDomain.MemoryUnits, MemoriesDomain.Cases);
            context.EnvironmentVariables[$"Authentication__BoundStreamRead__PublicKeys__{_daprAppId}"] = publicKey;
            context.EnvironmentVariables[$"Authentication__BoundCommand__AllowedDomains__{_daprAppId}"] =
                string.Join(',', commandDomains);

            foreach (string domain in commandDomains)
            {
                string prefix = $"EventStore__DomainServices__Registrations__*|{domain}|v1__";
                context.EnvironmentVariables[prefix + "AppId"] = "memories-admission-domain";
                context.EnvironmentVariables[prefix + "MethodName"] = "process";
                context.EnvironmentVariables[prefix + "TenantId"] = "*";
                context.EnvironmentVariables[prefix + "Domain"] = domain;
                context.EnvironmentVariables[prefix + "Version"] = "v1";
            }
        }));
        receiver.Annotations.Add(new EnvironmentCallbackAnnotation(context =>
        {
            ConfigureWorkloadAuthentication(context, signingKey, "eventstore", _daprAppId);
            context.EnvironmentVariables["Authentication__BoundStreamRead__PrivateKey"] = privateKey;
            context.EnvironmentVariables["EventStore__CommandGateway__BoundCommand__PrivateKeyPkcs8Base64"] = privateKey;
            context.EnvironmentVariables["AccessTelemetryLifecycle__Enabled"] = "false";
        }));
    }

    internal static void ConfigureWorkloadAuthentication(
        EnvironmentCallbackContext context, string signingKey, string audience, string workload)
    {
        context.EnvironmentVariables["Authentication__WorkloadJwtBearer__Issuer"] = WorkloadIssuer;
        context.EnvironmentVariables["Authentication__WorkloadJwtBearer__SigningKey"] = signingKey;
        SetSingleSymmetricAlgorithm(context.EnvironmentVariables, "Authentication__WorkloadJwtBearer__AllowedAlgorithms");
        context.EnvironmentVariables["Authentication__WorkloadJwtBearer__Audience"] = audience;
        context.EnvironmentVariables["Authentication__WorkloadIssuer__Workload"] = workload;
    }

    private async Task<Uri> StartCallerAsync(
        string appId, string launcher, string config, string credentials, CancellationToken cancellationToken,
        string? componentDirectory = null)
    {
        int http = FreePort();
        string apiToken = appId == TrustedCallerAppId ? _trustedCallerToken : _unknownCallerToken;
        var endpoint = new Uri($"http://127.0.0.1:{Port(http)}");
        var environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["NAMESPACE"] = "default",
            ["DAPR_API_TOKEN"] = apiToken,
            ["DAPR_TRUST_ANCHORS"] = await File.ReadAllTextAsync(Path.Combine(credentials, "ca.crt"), cancellationToken),
            ["DAPR_CERT_CHAIN"] = await File.ReadAllTextAsync(Path.Combine(credentials, "issuer.crt"), cancellationToken),
            ["DAPR_CERT_KEY"] = await File.ReadAllTextAsync(Path.Combine(credentials, "issuer.key"), cancellationToken),
        };
        Process process = StartTrustedProcess(launcher,
            [.. componentDirectory is null ? [] : new[] { "--resources-path", componentDirectory }, "--app-id", appId, "--dapr-http-port", Port(http), "--dapr-grpc-port", Port(FreePort()),
                "--dapr-internal-grpc-port", Port(FreePort()), "--config", config], environment);
        using HttpClient readiness = CreateDaprSidecarClient(endpoint, apiToken);
        while (!process.HasExited)
        {
            try
            {
                using HttpResponseMessage response = await readiness.GetAsync("/v1.0/healthz/outbound", cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return endpoint;
                }
            }
            catch (HttpRequestException)
            {
                // daprd has not bound the fixture's HTTP listener yet.
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
        }

        throw new InvalidOperationException($"The isolated caller daprd exited with code {process.ExitCode}.");
    }

    private Process StartTrustedProcess(string executable, string[] arguments, Dictionary<string, string>? environment = null)
    {
        var info = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        if (environment is not null)
        {
            foreach ((string key, string value) in environment)
            {
                info.Environment[key] = value;
            }
        }

        Process process = Process.Start(info) ?? throw new InvalidOperationException($"Unable to start {Path.GetFileName(executable)}.");
        _trustedProcesses.Add(process);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }

    private async Task DisposeTrustedAdmissionAsync()
    {
        foreach (Process process in _trustedProcesses.AsEnumerable().Reverse())
        {
            using (process)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException) when (process.HasExited)
                {
                    // The fixture process already exited.
                }

                await process.WaitForExitAsync().ConfigureAwait(false);
            }
        }

        _trustedProcesses.Clear();
        _pubSubBrokerObserver?.Dispose();
        if (_pubSubBroker is not null)
        {
            await _pubSubBroker.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static string TrustedCaseOperation(string tenantId) => $"/{MemoriesRoutes.CasesPath(tenantId)}";

    private static string Port(int port) => port.ToString(CultureInfo.InvariantCulture);

    private static string ShellArgument(string value) => "'" + value.Replace("'", "'\"'\"'", StringComparison.Ordinal) + "'";

    private static string Policy(string appId, string verb, string[] paths)
        => $"      - appId: {appId}\n        namespace: default\n        trustDomain: public\n        defaultAction: deny\n        operations:\n"
            + string.Join('\n', paths.Select(path => $"          - name: {path}\n            httpVerb: [{verb}]\n            action: allow"));
}
