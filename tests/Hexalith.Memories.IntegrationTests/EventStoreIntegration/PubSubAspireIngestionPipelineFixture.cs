// <copyright file="PubSubAspireIngestionPipelineFixture.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.EventStoreIntegration;

using Hexalith.Memories.IntegrationTests.Fixtures;

/// <summary>Shares one pub/sub-enrolled Aspire topology across <see cref="EventIngestionPipelineIntegrationTests"/>.</summary>
public sealed class PubSubAspireIngestionPipelineFixture : IAsyncLifetime
{
    /// <summary>Gets the shared Aspire ingestion pipeline fixture configured for pub/sub tests.</summary>
    internal AspireIngestionPipelineFixture Pipeline { get; } =
        new(EmbeddingProviderTestMode.GoogleFake, embeddingProviderSecret: null, enrollPubSub: true);

    /// <inheritdoc/>
    public ValueTask InitializeAsync() => Pipeline.InitializeAsync(TestContext.Current.CancellationToken);

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => Pipeline.DisposeAsync();
}
