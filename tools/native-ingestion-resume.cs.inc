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
            pending.Headers.RetryAfter?.Delta.ShouldBe(TimeSpan.FromSeconds(5));
            pending.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            string unit = pending.Headers.GetValues("X-Memories-Memory-Unit-Id").Single();
            string operation = pending.Headers.GetValues("X-Memories-Operation-Id").Single();
            string resume = url ? MemoriesRoutes.ResumeIngestUrlPath(unit, operation) : MemoriesRoutes.ResumeIngestPath(unit, operation);

            using HttpResponseMessage blocked = await fixture.MemoriesClient.PostAsJsonAsync(resume, request, ct);
            blocked.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            blocked.Headers.GetValues("X-Memories-Memory-Unit-Id").Single().ShouldBe(unit);
            blocked.Headers.GetValues("X-Memories-Operation-Id").Single().ShouldBe(operation);
            (await blocked.Content.ReadAsStringAsync(ct)).ShouldContain("INGESTION_SCHEDULING_PENDING_RECOVERY");
            (await AspireIngestionPipelineFixture.SnapshotWorkflowIdsAsync(workflows, ct)).ShouldBe(before);
            if (File.Exists(fault + ".dispatch"))
                (await File.ReadAllLinesAsync(fault + ".dispatch", ct)).ShouldNotContain(unit);
            string[] receipts = await File.ReadAllLinesAsync(fault + ".proof", ct);
            string prefix = $"{unit}|blocked|1|1:{operation}:";
            string[] blockedReceipts = receipts.Where(line => line.StartsWith(unit + "|blocked|", StringComparison.Ordinal)).ToArray();
            blockedReceipts.Length.ShouldBeGreaterThanOrEqualTo(2);
            blockedReceipts.ShouldAllBe(line => line.StartsWith(prefix, StringComparison.Ordinal));

            File.Delete(fault);
            await File.WriteAllTextAsync(fault + ".lose", "lose dispatch acknowledgement", ct);
            using HttpResponseMessage ambiguous = await fixture.MemoriesClient.PostAsJsonAsync(resume, request, ct);
            ambiguous.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable, await ambiguous.Content.ReadAsStringAsync(ct));
            File.Exists(fault + ".lose").ShouldBeFalse();
            await fixture.RestartMemoriesWorkerAsync(ct);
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
            (await File.ReadAllLinesAsync(fault + ".dispatch", ct)).Count(id => id == unit).ShouldBe(1);
            string[] after = await File.ReadAllLinesAsync(fault + ".proof", ct);
            string[] recovered = after.Where(line => line.StartsWith(unit + "|restored|", StringComparison.Ordinal)).ToArray();
            recovered.Length.ShouldBeGreaterThanOrEqualTo(2);
            recovered.ShouldAllBe(line => line.StartsWith($"{unit}|restored|1|1:{operation}:", StringComparison.Ordinal));
            TestContext.Current.TestOutputHelper?.WriteLine(
                $"{(url ? "url" : "file")}: unit={unit}; operation={operation}; original acceptance=1; workflow starts during outage=0; workflow starts after recovery=1");
        }
    }

