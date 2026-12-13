// <copyright file="QuickstartProvisioningHandler.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Cli;

using System.Net.Http.Headers;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;

/// <summary>Uses the fixture operator only for tenant creation, keeping the CLI bearer for tenant operations.</summary>
internal sealed class QuickstartProvisioningHandler(Uri endpoint) : DelegatingHandler
{
    private readonly Uri _provisioningUri = new(endpoint, MemoriesRoutes.Tenants);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method == HttpMethod.Post && request.RequestUri == _provisioningUri)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer", AspireIngestionPipelineFixture.MintProvisioningOperatorBearer());
        }

        return base.SendAsync(request, cancellationToken);
    }
}
