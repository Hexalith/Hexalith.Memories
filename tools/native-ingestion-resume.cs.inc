    [Fact]
    public async Task AcceptedFileAndUrlResumeAgainstNativeEventStore()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(8));
        CancellationToken ct = timeout.Token;
        string fault = Environment.GetEnvironmentVariable("MEMORIES_RESUME_NATIVE_PROBE").ShouldNotBeNull();
        await using var fixture = new AspireIngestionPipelineFixture(
            EmbeddingProviderTestMode.GoogleFake, embeddingProviderSecret: null, trustedAdmission: true);
        fixture.EnableNativeResume();
        await fixture.InitializeAsync(ct);
        string tenant = fixture.TrustedTenant;
        await ProvisionAsync(fixture, tenant, [fixture.TrustedCallerAppId], ct);
        Case target = await CreateCaseAsync(fixture, tenant, "Explicit resume", ct);
        _ = await ReadProjectedCaseAsync(fixture.RedisConnection.GetDatabase(), $"{tenant}:case:{target.Id}", ct);

        await using DaprWorkflowClient workflows = fixture.CreateWorkflowClient();
        WebApplicationBuilder web = WebApplication.CreateSlimBuilder();
        await using WebApplication content = web.Build();
        content.Urls.Add("http://127.0.0.1:0");
        content.MapGet("/story34", () => Results.Text("Native EventStore URL resume fixture document.", "text/plain"));
        await content.StartAsync(ct);

        string issuer = AspireIngestionPipelineFixture.ServerDevIssuer;
        string subject = $"integration-test-{tenant}";
        string actor = "v1-sub-" + Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes($"{issuer.Length}:{issuer}|{subject.Length}:{subject}")));
        bool interrupt = Environment.GetEnvironmentVariable("MEMORIES_RESUME_VARIANT") == "interrupt";
        var starts = new List<string>();
        foreach (bool url in new[] { false, true })
        {
            JsonElement request = url
                ? JsonSerializer.SerializeToElement(new UrlIngestionRequest
                {
                    TenantId = tenant, CaseId = target.Id, Url = content.Urls.Single() + "/story34", IngestedBy = "source-owner",
                }, MemoriesJsonContext.Options)
                : JsonSerializer.SerializeToElement(new IngestionInput
                {
                    TenantId = tenant, CaseId = target.Id, SourceUri = "file:///story34.txt", SourceType = SourceType.File,
                    ContentType = "text/plain", IngestedBy = "source-owner", ContentBytes = "Native EventStore file resume fixture document."u8.ToArray(),
                }, MemoriesJsonContext.Options);
            string submission = url ? MemoriesRoutes.IngestUrl : MemoriesRoutes.Ingest;
            string[] before = await AspireIngestionPipelineFixture.SnapshotWorkflowIdsAsync(workflows, ct);
            await File.WriteAllTextAsync(fault, "block memory-unit readback", ct);
            using HttpResponseMessage pending = await fixture.MemoriesClient.PostAsJsonAsync(submission, request, ct);
            (await pending.Content.ReadAsStringAsync(ct)).ShouldContain("INGESTION_SCHEDULING_PENDING_RECOVERY");
            pending.Headers.RetryAfter.ShouldNotBeNull().Delta.ShouldBe(TimeSpan.FromSeconds(5));
            pending.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            string unit = pending.Headers.GetValues("X-Memories-Memory-Unit-Id").Single();
            string operation = pending.Headers.GetValues("X-Memories-Operation-Id").Single();
            string resume = url ? MemoriesRoutes.ResumeIngestUrlPath(unit, operation) : MemoriesRoutes.ResumeIngestPath(unit, operation);

            using HttpResponseMessage blocked = await fixture.MemoriesClient.PostAsJsonAsync(resume, request, ct);
            async Task AssertPendingAsync(HttpResponseMessage response)
            {
                response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable, await response.Content.ReadAsStringAsync(ct));
                response.Headers.RetryAfter.ShouldNotBeNull().Delta.ShouldBe(TimeSpan.FromSeconds(5));
                response.Headers.GetValues("X-Memories-Memory-Unit-Id").Single().ShouldBe(unit);
                response.Headers.GetValues("X-Memories-Operation-Id").Single().ShouldBe(operation);
                var error = (await response.Content.ReadFromJsonAsync<ErrorResponse>(ct)).ShouldNotBeNull();
                error.Code.ShouldBe("INGESTION_SCHEDULING_PENDING_RECOVERY");
                error.Suggestion.ShouldContain("resume");
            }

            await AssertPendingAsync(pending);
            await AssertPendingAsync(blocked);
            (await AspireIngestionPipelineFixture.SnapshotWorkflowIdsAsync(workflows, ct)).ShouldBe(before);
            string[] attempts = File.Exists(fault + ".dispatch") ? await File.ReadAllLinesAsync(fault + ".dispatch", ct) : [];
            attempts.ShouldBe(starts.ToArray());
            string[] receipts = await File.ReadAllLinesAsync(fault + ".proof", ct);
            string expected = $"{unit}|blocked|1|1:{operation}:{actor}";
            string[] blockedReceipts = receipts.Where(line => line.StartsWith(unit + "|blocked|", StringComparison.Ordinal)).ToArray();
            blockedReceipts.Length.ShouldBeGreaterThanOrEqualTo(2);
            blockedReceipts.ShouldAllBe(line => line == expected);

            File.Delete(fault);
            await File.WriteAllTextAsync(fault + ".lose", "lose dispatch acknowledgement", ct);
            if (interrupt) { await File.WriteAllTextAsync(fault + ".beforeConfirmation", "fail first quota confirmation", ct); }
            using HttpResponseMessage ambiguous = await fixture.MemoriesClient.PostAsJsonAsync(resume, request, ct);
            await AssertPendingAsync(ambiguous);
            File.Exists(fault + ".lose").ShouldBeFalse();
            File.Exists(fault + ".beforeConfirmation").ShouldBeFalse();
            await fixture.RestartMemoriesWorkerAsync(ct);
            if (interrupt)
            {
                using HttpResponseMessage recovery = await RetryAsync();
                recovery.StatusCode.ShouldBe(HttpStatusCode.Accepted, await recovery.Content.ReadAsStringAsync(ct));
                TestContext.Current.TestOutputHelper?.WriteLine("Quota confirmation interrupted. Resume accepted after restart.");
            }
            WorkflowState completed = await workflows.WaitForWorkflowCompletionAsync(unit, getInputsAndOutputs: true, ct);
            completed.RuntimeStatus.ShouldBe(WorkflowRuntimeStatus.Completed, completed.FailureDetails?.ErrorMessage);
            completed.ReadInputAs<IngestionInput>().ShouldNotBeNull().Revision.ShouldBe(new ProjectionRevision(1, 1, 1));
            RedisValue[] tuple = await fixture.RedisConnection.GetDatabase().HashGetAsync(
                IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit),
                ["tenantId", "caseId", "id", "projectionSourceVersion", "schemaGeneration", "embeddingConfigurationEpoch"]);
            tuple.Select(value => value.ToString()).ShouldBe([tenant, target.Id, unit, "1", "1", "1"]);
            using HttpResponseMessage repeated = await RetryAsync();
            async Task<HttpResponseMessage> RetryAsync()
            {
                for (int attempt = 0; attempt < 36; attempt++)
                {
                    using HttpResponseMessage response = await fixture.MemoriesClient.PostAsJsonAsync(resume, request, ct);
                    if (response.StatusCode == HttpStatusCode.Accepted) { break; }
                    response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable, await response.Content.ReadAsStringAsync(ct));
                    await Task.Delay(TimeSpan.FromSeconds(1), ct);
                }
                return await fixture.MemoriesClient.PostAsJsonAsync(resume, request, ct);
            }
            repeated.StatusCode.ShouldBe(HttpStatusCode.Accepted, await repeated.Content.ReadAsStringAsync(ct));
            JsonElement ack = await repeated.Content.ReadFromJsonAsync<JsonElement>(ct);
            ack.GetProperty("memoryUnitId").GetString().ShouldBe(unit);
            ack.GetProperty("operationId").GetString().ShouldBe(operation);
            (await AspireIngestionPipelineFixture.SnapshotWorkflowIdsAsync(workflows, ct)).Except(before).ShouldBe([unit]);
            (await workflows.GetInstanceHistoryAsync(unit, ct))
                .Count(item => item.EventType == WorkflowHistoryEventType.ExecutionStarted).ShouldBe(1);
            starts.Add($"{unit}|{tenant}|{target.Id}|1|1|1");
            (await File.ReadAllLinesAsync(fault + ".dispatch", ct)).ShouldBe(starts.ToArray());
            string[] after = await File.ReadAllLinesAsync(fault + ".proof", ct);
            string[] recovered = after.Where(line => line.StartsWith(unit + "|restored|", StringComparison.Ordinal)).ToArray();
            recovered.Length.ShouldBeGreaterThanOrEqualTo(2);
            recovered.ShouldAllBe(line => line == $"{unit}|restored|1|1:{operation}:{actor}");
            TestContext.Current.TestOutputHelper?.WriteLine(
                $"{(url ? "url" : "file")}: unit={unit}; operation={operation}; original acceptance=1; workflow starts during outage=0; workflow starts after recovery=1");
        }
    }
