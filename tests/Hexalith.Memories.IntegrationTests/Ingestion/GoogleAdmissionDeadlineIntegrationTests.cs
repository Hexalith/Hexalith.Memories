// <copyright file="GoogleAdmissionDeadlineIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Ingestion;

using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;

using Hexalith.Memories.Contracts.V1;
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
                    return ScriptedHttpResponse.Create(HttpStatusCode.TooManyRequests, "{}", "application/json",
                        new Dictionary<string, string>(StringComparer.Ordinal)
                        {
                            ["Retry-After"] = "40",
                        });
                }
            }

            return ScriptedHttpResponse.Create(HttpStatusCode.OK, success, "application/json");
        }, enableLogging: false);
        await using AspireIngestionPipelineFixture fixture = new(
            EmbeddingProviderTestMode.GoogleHttpFake,
            new EmbeddingProviderSecret("google-embedding-api-key", "fixture-google-value"),
            googleHttpEndpoint: google.BaseAddress, trustedAdmission: true);
        fixture.EnableNativeResume();
        await fixture.InitializeAsync();

        IngestionIntegrationTestDriver driver = new(fixture);
        string suffix = Guid.NewGuid().ToString("N")[..10];
        string tenant = AspireIngestionPipelineFixture.NewTenantId();
        string control = AspireIngestionPipelineFixture.NewTenantId();
        string sourceUri = $"file:///google-{suffix}.txt";
        string controlSourceUri = $"file:///google-control-{suffix}.txt";
        string caseId = await driver.CreateTenantAndCaseAsync(tenant, 768);
        string controlCase = await driver.CreateTenantAndCaseAsync(control, 768);
        string id = await driver.PostInlineIngestionAsync(tenant, caseId, sourceUri, probe, token);

        IEmbeddingRateLimiterActor actor = fixture.CreateEmbeddingRateLimiterActorProxy(tenant);
        using var cooldownRead = CancellationTokenSource.CreateLinkedTokenSource(token);
        cooldownRead.CancelAfter(TimeSpan.FromSeconds(15));
        DateTimeOffset? persisted;
        while ((persisted = (await actor.GetStateAsync().WaitAsync(cooldownRead.Token)).ProviderNotBeforeUtc) is null)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100), cooldownRead.Token);
        }

        DateTimeOffset notBefore = persisted.Value;
        DateTimeOffset firstCall = probeAttempts.TryPeek(out DateTimeOffset observedFirst) ? observedFirst : DateTimeOffset.UtcNow;
        notBefore.ShouldBeInRange(firstCall.AddSeconds(39), firstCall.AddSeconds(45));
        (await actor.ReportProviderRateLimitedAsync(DateTimeOffset.UtcNow.AddSeconds(2))).ShouldBe(notBefore);
        await using var pressure = new TenantAdmissionPressure(fixture.CreateWorkQuotaActorProxy(tenant));
        await pressure.SaturateWhileRunningAsync(id, token);
        string other = await driver.PostInlineIngestionAsync(control, controlCase, controlSourceUri, "Control tenant proceeds.", token);
        await fixture.RestartMemoriesWorkerAsync(token);
        DateTimeOffset workerReady = DateTimeOffset.UtcNow;
        workerReady.ShouldBeLessThan(notBefore, "the worker must finish restarting inside the provider wait");
        string controlWorkflowJson = await driver.WaitForWorkflowRuntimeStatusAsync(control, other, "Completed", cancellationToken: token);
        string primaryWorkflowJson = await driver.WaitForWorkflowRuntimeStatusAsync(tenant, id, "Completed", cancellationToken: token);
        string controlUnitId = IngestionIntegrationTestDriver.TryExtractMemoryUnitId(controlWorkflowJson) ?? other;
        string primaryUnitId = IngestionIntegrationTestDriver.TryExtractMemoryUnitId(primaryWorkflowJson) ?? id;
        MemoryUnit controlIndexed = await driver.WaitForMemoryUnitAsync(control, controlCase, controlUnitId, unit => unit.Status == MemoryUnitStatus.Indexed);
        MemoryUnit primaryIndexed = await driver.WaitForMemoryUnitAsync(tenant, caseId, primaryUnitId, unit => unit.Status == MemoryUnitStatus.Indexed);
        FailedUnitsPage primaryFailed = await driver.WaitForFailedUnitsPageAsync(tenant, caseId, page => page.TotalCount == 0);
        (DateTimeOffset durableTimerUtc, DateTimeOffset durableTimerResumedUtc) = await fixture.ReadProviderCooldownTimerAsync(notBefore.UtcTicks, token);
        durableTimerUtc.ShouldBe(notBefore);
        durableTimerResumedUtc.ShouldBeGreaterThanOrEqualTo(notBefore);
        DateTimeOffset[] attempts = probeAttempts.ToArray();
        googleCallCount.ShouldBeGreaterThanOrEqualTo(3);
        attempts.Length.ShouldBe(2);
        attempts[1].ShouldBeInRange(notBefore, notBefore.AddSeconds(5));
        await TenantAdmissionPressure.RecordProviderTimingReceiptAsync(
            provider: "google",
            retryAfterKind: "delta-seconds",
            durableTimerUtc: durableTimerUtc,
            durableTimerResumedUtc: durableTimerResumedUtc,
            notBeforeUtc: notBefore,
            workerReadyUtc: workerReady,
            initialCallUtc: attempts[0],
            observedRetryUtc: attempts[1],
            primaryWorkflowOutcome: "Completed",
            primaryUnitOutcome: primaryIndexed.Status.ToString(),
            primaryFailedUnits: primaryFailed.TotalCount,
            controlWorkflowOutcome: "Completed",
            controlUnitOutcome: controlIndexed.Status.ToString(),
            token: token);
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"provider=google retryAfterKind=delta-seconds durableTimer={durableTimerUtc:O} durableTimerResumed={durableTimerResumedUtc:O} notBefore={notBefore:O} workerReady={workerReady:O} observedRetries={string.Join(",", attempts.Select(static time => time.ToString("O")))} primaryOutcome=Completed/{primaryIndexed.Status} controlOutcome=Completed/{controlIndexed.Status}");
    }
}
