// <copyright file="OpenBaoDevelopmentProfile.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.AppHost;

using System.Text.Json;

/// <summary>Defines the disposable, development-only OpenBao server profile owned by the AppHost.</summary>
internal static class OpenBaoDevelopmentProfile
{
    /// <summary>Gets the container resource name.</summary>
    internal const string ResourceName = "openbao";

    /// <summary>Gets the OpenBao image repository.</summary>
    internal static string Image { get; }

    /// <summary>Gets the OpenBao image tag and digest for disposable development.</summary>
    internal static string ImageTag { get; }

    /// <summary>Gets the shared path for runtime secret maps.</summary>
    internal static string RuntimePrefix { get; }

    /// <summary>Gets the shared path for access-telemetry secret maps.</summary>
    internal static string AccessTelemetryPrefix { get; }

    /// <summary>Gets the stable Aspire endpoint name.</summary>
    internal const string EndpointName = "http";

    /// <summary>Gets the OpenBao API port inside the container.</summary>
    internal const int ContainerPort = 8200;

    /// <summary>Gets the strict post-bootstrap health endpoint.</summary>
    internal const string HealthPath = "/v1/sys/health";

    /// <summary>Gets the path at which the generated configuration is mounted in the container.</summary>
    internal const string ContainerConfigurationPath = "/openbao/config/openbao.hcl";

    /// <summary>Gets the normal-server configuration for disposable local development.</summary>
    internal const string Configuration = """
        ui = false
        disable_mlock = true

        listener "tcp" {
          address = "0.0.0.0:8200"
          tls_disable = 1
        }

        storage "inmem" {}
        """;

    static OpenBaoDevelopmentProfile()
    {
        using Stream stream = typeof(OpenBaoDevelopmentProfile).Assembly.GetManifestResourceStream("OpenBaoProfilePins.json")
            ?? throw new InvalidOperationException("OpenBao profile pins are missing from the AppHost assembly.");
        using var document = JsonDocument.Parse(stream);
        Image = ReadPin("imageRepository");
        ImageTag = ReadPin("developmentTag");
        RuntimePrefix = ReadPin("runtimeKvPrefix");
        AccessTelemetryPrefix = ReadPin("accessTelemetryKvPrefix");

        string ReadPin(string name)
        {
            string? value = document.RootElement.GetProperty(name).GetString();
            return string.IsNullOrWhiteSpace(value)
                ? throw new InvalidOperationException($"OpenBao profile pin '{name}' is empty.")
                : value;
        }
    }

    /// <summary>Rejects any attempt to select this disposable profile outside an explicit development run.</summary>
    /// <param name="isRunMode">Whether Aspire is evaluating the AppHost for a run operation.</param>
    /// <param name="isDevelopment">Whether the host environment is Development.</param>
    internal static void EnsureAllowed(bool isRunMode, bool isDevelopment)
    {
        if (!isRunMode || !isDevelopment)
        {
            throw new InvalidOperationException(
                "The disposable OpenBao in-memory profile is restricted to explicit Development run mode and cannot be published or selected for deployment.");
        }
    }

    /// <summary>Writes the non-secret OpenBao configuration into the AppHost-owned run directory.</summary>
    /// <param name="runDirectory">The process-unique AppHost run directory.</param>
    /// <returns>The absolute host path of the generated configuration.</returns>
    internal static string WriteConfiguration(string runDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(runDirectory);

        string path = Path.Combine(runDirectory, "openbao.hcl");
        File.WriteAllText(path, Configuration + Environment.NewLine);
        return path;
    }
}
