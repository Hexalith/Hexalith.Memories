// <copyright file="GoogleAdmissionDeadlineIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Ingestion;

using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;

using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Actors;

using Shouldly;

/// <summary>Verifies the Google transport's admission deadline through a real workflow worker restart.</summary>
[Collection("OllamaAspireIngestionPipeline")]
[Trait("Category", "Integration")]
public sealed class GoogleAdmissionDeadlineIntegrationTests
{
    [Fact]
    public async Task GoogleProviderRetryAfterSurvivesWorkerRestart()
    {
        const string probe = "Google work admission cooldown canary.";
        CancellationToken token = TestContext.Current.CancellationToken;
        ConcurrentQueue<DateTimeOffset> probeAttempts = new();
        long deadlineTicks = 0;
        int googleCallCount = 0;
        var vector = new float[768];
        vector[0] = 1;
        string success = JsonSerializer.Serialize(new { embeddings = new[] { new { values = vector } } });
        await using ScriptedHttpServer google = await ScriptedHttpServer.StartAsync(async (request, requestToken) =>
        {
            using JsonDocument body = await JsonDocument.ParseAsync(request.Body, cancellationToken: requestToken);
            Interlocked.Increment(ref googleCallCount);
            if (body.RootElement.GetRawText().Contains(probe, StringComparison.Ordinal))
            {
                DateTimeOffset call = DateTimeOffset.UtcNow;
                probeAttempts.Enqueue(call);
                if (probeAttempts.Count == 1)
                {
                    DateTimeOffset deadline = DateTimeOffset.FromUnixTimeSeconds(call.ToUnixTimeSeconds() + 40);
                    Volatile.Write(ref deadlineTicks, deadline.UtcTicks);
                    return ScriptedHttpResponse.Create(HttpStatusCode.TooManyRequests, "{}", "application/json",
                        new Dictionary<string, string>(StringComparer.Ordinal)
                        {
                            ["Retry-After"] = deadline.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                        });
                }
            }

            return ScriptedHttpResponse.Create(HttpStatusCode.OK, success, "application/json");
        }, enableLogging: false);
        await using AspireIngestionPipelineFixture fixture = new(
            EmbeddingProviderTestMode.GoogleHttpFake,
            new EmbeddingProviderSecret("google-embedding-api-key", "fixture-google-value"),
            googleHttpEndpoint: google.BaseAddress);
        await fixture.InitializeAsync();

        IngestionIntegrationTestDriver driver = new(fixture);
        string suffix = Guid.NewGuid().ToString("N")[..10];
        string tenant = $"tenant-google-wait-{suffix}";
        string control = $"tenant-google-control-{suffix}";
        string caseId = await driver.CreateTenantAndCaseAsync(tenant, 768);
        string controlCase = await driver.CreateTenantAndCaseAsync(control, 768);
        string id = await driver.PostInlineIngestionAsync(tenant, caseId, $"file:///google-{suffix}.txt", probe, token);

        IEmbeddingRateLimiterActor actor = fixture.CreateEmbeddingRateLimiterActorProxy(tenant);
        using var cooldownRead = CancellationTokenSource.CreateLinkedTokenSource(token);
        cooldownRead.CancelAfter(TimeSpan.FromSeconds(15));
        DateTimeOffset? persisted;
        while ((persisted = (await actor.GetStateAsync().WaitAsync(cooldownRead.Token)).ProviderNotBeforeUtc) is null)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100), cooldownRead.Token);
        }

        DateTimeOffset notBefore = new(Volatile.Read(ref deadlineTicks), TimeSpan.Zero);
        persisted.ShouldBe(notBefore);
        (await actor.ReportProviderRateLimitedAsync(DateTimeOffset.UtcNow.AddSeconds(2))).ShouldBe(notBefore);
        await using var pressure = new TenantAdmissionPressure(fixture.CreateWorkQuotaActorProxy(tenant));
        await pressure.SaturateWhileRunningAsync(id, token);
        string other = await driver.PostInlineIngestionAsync(control, controlCase, $"file:///google-control-{suffix}.txt", "Control tenant proceeds.", token);
        await fixture.RestartMemoriesWorkerAsync(token);
        DateTimeOffset workerReady = DateTimeOffset.UtcNow;
        workerReady.ShouldBeLessThan(notBefore, "the worker must finish restarting inside the provider wait");
        _ = await driver.WaitForWorkflowRuntimeStatusAsync(control, other, "Completed", cancellationToken: token);
        _ = await driver.WaitForWorkflowRuntimeStatusAsync(tenant, id, "Completed", cancellationToken: token);
        DateTimeOffset[] attempts = probeAttempts.ToArray();
        TestContext.Current.TestOutputHelper?.WriteLine($"provider=google notBefore={notBefore:O} workerReady={workerReady:O} observedRetries={string.Join(",", attempts.Select(static time => time.ToString("O")))} outcome=completed");
        googleCallCount.ShouldBeGreaterThanOrEqualTo(3);
        attempts.Length.ShouldBe(2);
        attempts[1].ShouldBeInRange(notBefore, notBefore.AddSeconds(5));
    }
}
