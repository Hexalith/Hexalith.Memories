// <copyright file="OllamaOidcAspireFixture.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Ingestion;

using Hexalith.Memories.IntegrationTests.Fixtures;

/// <summary>Shares one non-durable Ollama OIDC fake server and Aspire topology across non-restart failure tests.</summary>
public sealed class OllamaOidcAspireFixture : IAsyncDisposable
{
    private readonly string _clientSecret = $"example-{Guid.NewGuid():N}";
    private AspireIngestionPipelineFixture? _pipeline;
    private OllamaOidcFakeServer? _fakeServer;

    /// <summary>Returns the lazily started shared non-durable topology with reset fake-server state.</summary>
    /// <returns>The running pipeline fixture and paired Ollama OIDC fake server.</returns>
    internal async ValueTask<(AspireIngestionPipelineFixture Pipeline, OllamaOidcFakeServer FakeServer)> GetSharedAsync()
    {
        if (_pipeline is not null && _fakeServer is not null)
        {
            _fakeServer.ResetEmbedState();
            return (_pipeline, _fakeServer);
        }

        OllamaOidcFakeServer fake = await OllamaOidcFakeServer.StartAsync(_clientSecret).ConfigureAwait(false);
        try
        {
            AspireIngestionPipelineFixture pipeline = new(
                EmbeddingProviderTestMode.OllamaOidcFake,
                new EmbeddingProviderSecret(OllamaOidcFakeServer.SecretName, _clientSecret),
                trustedAdmission: false);
            await pipeline.InitializeAsync().ConfigureAwait(false);
            _fakeServer = fake;
            _pipeline = pipeline;
            return (pipeline, fake);
        }
        catch
        {
            await fake.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Disposes the shared non-durable topology if running so a durable restart test never overlaps environment scopes.</summary>
    /// <returns>A task representing the asynchronous teardown.</returns>
    internal async ValueTask EnsureDisposedAsync()
    {
        AspireIngestionPipelineFixture? pipeline = _pipeline;
        OllamaOidcFakeServer? fake = _fakeServer;
        _pipeline = null;
        _fakeServer = null;

        fake?.ResetEmbedState();
        try
        {
            if (pipeline is not null)
            {
                await pipeline.DisposeAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            if (fake is not null)
            {
                await fake.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => EnsureDisposedAsync();
}
