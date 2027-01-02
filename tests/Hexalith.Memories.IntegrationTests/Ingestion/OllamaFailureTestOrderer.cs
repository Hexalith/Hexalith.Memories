// <copyright file="OllamaFailureTestOrderer.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Ingestion;

using Xunit.Sdk;
using Xunit.v3;

/// <summary>Orders shared non-durable Ollama provider failure tests ahead of the isolated durable worker-restart test.</summary>
public sealed class OllamaFailureTestOrderer : ITestCaseOrderer
{
    /// <inheritdoc/>
    public IReadOnlyCollection<TTestCase> OrderTestCases<TTestCase>(IReadOnlyCollection<TTestCase> testCases)
        where TTestCase : notnull, ITestCase
    {
        ArgumentNullException.ThrowIfNull(testCases);
        return
        [
            .. testCases.OrderBy(
                static testCase => testCase.TestCaseDisplayName.Contains(
                    nameof(EmbeddingProviderFailureIntegrationTests.ProviderHttpDateSurvivesWorkerRestartWithoutAnEarlyProviderCall),
                    StringComparison.Ordinal)
                    ? 1
                    : 0)
            .ThenBy(static testCase => testCase.TestCaseDisplayName, StringComparer.Ordinal),
        ];
    }
}
