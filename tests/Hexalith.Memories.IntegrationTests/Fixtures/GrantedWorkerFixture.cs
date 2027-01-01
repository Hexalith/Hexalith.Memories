// <copyright file="GrantedWorkerFixture.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Fixtures;

/// <summary>Runs a Dapr worker with mTLS, native EventStore and explicit per-tenant grants.</summary>
public sealed class GrantedWorkerFixture : IAsyncLifetime
{
    /// <summary>Gets the topology shared by the worker tests.</summary>
    internal AspireIngestionPipelineFixture Pipeline { get; } = new(
        EmbeddingProviderTestMode.GoogleFake, embeddingProviderSecret: null, trustedAdmission: true)
    {
        GrantLocalWorker = true,
    };

    /// <inheritdoc/>
    public ValueTask InitializeAsync()
    {
        Pipeline.EnableNativeResume();
        return Pipeline.InitializeAsync();
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => Pipeline.DisposeAsync();
}
