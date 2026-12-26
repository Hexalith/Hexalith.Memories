// <copyright file="BoundProofConfigurationStartupValidator.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Hosting;

using Hexalith.EventStore.Client.Gateway;

using Microsoft.Extensions.Options;

/// <summary>Validates configured EventStore bound-proof private keys and gateway routing at host startup.</summary>
/// <param name="configuration">The application configuration.</param>
internal sealed class BoundProofConfigurationStartupValidator(IConfiguration configuration)
    : IValidateOptions<EventStoreGatewayClientOptions>
{
    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, EventStoreGatewayClientOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];

        try
        {
            MemoriesServerServiceCollectionExtensions.ValidateGatewayConfiguration(configuration);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            failures.Add(exception.Message);
        }

        byte[]? readSpki = null;
        string? rawStreamReadKey = configuration[BoundProofKeyValidator.StreamReadPrivateKeyConfigKey];
        if (!string.IsNullOrWhiteSpace(rawStreamReadKey))
        {
            if (!BoundProofKeyValidator.TryValidatePrivateKey(
                rawStreamReadKey,
                BoundProofKeyValidator.StreamReadPrivateKeyConfigKey,
                out readSpki,
                out string? readError))
            {
                failures.Add(readError);
            }
        }

        byte[]? commandSpki = null;
        (string? rawCommandKey, string? commandKeyName) =
            MemoriesServerServiceCollectionExtensions.ResolveCommandProofKey(configuration);
        if (rawCommandKey is not null && commandKeyName is not null)
        {
            if (!BoundProofKeyValidator.TryValidatePrivateKey(
                rawCommandKey,
                commandKeyName,
                out commandSpki,
                out string? commandError))
            {
                failures.Add(commandError);
            }
        }

        if (readSpki is not null
            && commandSpki is not null
            && commandKeyName is not null
            && !BoundProofKeyValidator.AreSamePublicKey(readSpki, commandSpki))
        {
            failures.Add(
                $"Configuration keys '{BoundProofKeyValidator.StreamReadPrivateKeyConfigKey}' and '{commandKeyName}' must reference the same RSA keypair matching one gateway SPKI registration.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
