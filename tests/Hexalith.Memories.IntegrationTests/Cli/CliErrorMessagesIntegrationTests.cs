// <copyright file="CliErrorMessagesIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Cli;

using System.CommandLine;
using System.Text.Json;

using Hexalith.Memories.AppHost;
using Hexalith.Memories.Cli;
using Hexalith.Memories.Cli.Commands;
using Hexalith.Memories.Cli.Errors;
using Hexalith.Memories.Cli.Execution;
using Hexalith.Memories.Client.Rest;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.ServiceDefaults.Security;

using Microsoft.Extensions.DependencyInjection;

using Shouldly;

/// <summary>
/// Story 7.3 Task 8 / AC #10 — end-to-end guard that the error-translation chain works against a live
/// Aspire stack. Invokes the real CLI command handler in-process against the live stack (no subprocess)
/// and asserts the rendered JSON envelope, suggestion text, and exit behavior. Does NOT spawn the
/// <c>memories</c> binary (anti-pattern #8 / Task 8.3).
/// </summary>
[Collection("AspireIngestionPipeline")]
[Trait("Category", "Integration")]
public sealed class CliErrorMessagesIntegrationTests
{
    private readonly AspireIngestionPipelineFixture _fixture;

    public CliErrorMessagesIntegrationTests(AspireIngestionPipelineFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task SearchInspect_NonexistentTenantValidFormat_EmitsCliJsonErrorEnvelope()
    {
        string tenantId = $"tenant-error-{Guid.NewGuid():N}";
        string memoryUnitId = $"memory-unit-{Guid.NewGuid():N}";
        string bearerToken = AspireIngestionPipelineFixture.MintServerBearer(tenantId);

        (int exitCode, string stdout, string stderr) = await InvokeSearchInspectAsync(
            tenantId,
            caseId: "anything",
            memoryUnitId,
            bearerToken,
            includeFixtureAppToken: true);

        stderr.ShouldBeEmpty();

        using JsonDocument doc = JsonDocument.Parse(stdout);
        doc.RootElement.GetProperty("command").GetString().ShouldBe(SearchInspectCommand.CommandName);
        JsonElement error = doc.RootElement.GetProperty("error");
        string code = error.GetProperty("code").GetString()!;

        // The /api/v1/tenants/{tenantId}/cases/{caseId}/memory-units/{memoryUnitId} endpoint intentionally
        // does NOT run TenantStatusGuard (failed units must remain inspectable for tenants in unusual
        // states), so the validation order for a nonexistent tenant resolves to MEMORY_UNIT_NOT_FOUND —
        // the first miss the endpoint can observe without a tenant-registry lookup.
        code.ShouldBe(
            "MEMORY_UNIT_NOT_FOUND",
            customMessage: $"Expected MEMORY_UNIT_NOT_FOUND but got {code}. Validation order in Program.cs:1543 may have changed — update the pinned code or add a TenantStatusGuard check to the endpoint.");

        ErrorTranslation translation = ErrorMessageCatalog.Resolve(code);
        exitCode.ShouldBe(
            translation.ExitCode,
            customMessage: "CLI exit behavior must match the catalog-resolved exit code.");

        string suggestion = error.GetProperty("suggestion").GetString()!;
        suggestion.ShouldNotBeNullOrWhiteSpace();
        bool referencesConcreteNextAction =
            suggestion.Contains("memories ", StringComparison.Ordinal)
            || suggestion.Contains("REST API", StringComparison.Ordinal);
        referencesConcreteNextAction.ShouldBeTrue(
            $"Suggestion must point at a concrete next action; got: '{suggestion}'");

        error.GetProperty("message").GetString()!.ShouldNotBeNullOrWhiteSpace();
        doc.RootElement.TryGetProperty("data", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task SearchInspect_InvalidBearer_EmitsHttp401ErrorEnvelope()
    {
        string tenantId = $"tenant-error-{Guid.NewGuid():N}";
        string memoryUnitId = $"memory-unit-{Guid.NewGuid():N}";
        const string InvalidBearer = "invalid-bearer-token";

        (int exitCode, string stdout, string stderr) = await InvokeSearchInspectAsync(
            tenantId,
            caseId: "anything",
            memoryUnitId,
            InvalidBearer,
            includeFixtureAppToken: true);

        stderr.ShouldBeEmpty();
        stdout.ShouldNotContain(InvalidBearer);
        if (_fixture.AppApiToken is { } appToken)
        {
            stdout.ShouldNotContain(appToken);
        }

        using JsonDocument doc = JsonDocument.Parse(stdout);
        doc.RootElement.GetProperty("command").GetString().ShouldBe(SearchInspectCommand.CommandName);
        JsonElement error = doc.RootElement.GetProperty("error");
        error.GetProperty("code").GetString().ShouldBe("HTTP_401");
        exitCode.ShouldBe(CliExitCodes.Plumbing);
        doc.RootElement.TryGetProperty("data", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task SearchInspect_ForeignTenantBearer_EmitsTenantForbiddenErrorEnvelope()
    {
        string targetTenantId = $"tenant-target-{Guid.NewGuid():N}";
        string foreignTenantId = $"tenant-foreign-{Guid.NewGuid():N}";
        string memoryUnitId = $"memory-unit-{Guid.NewGuid():N}";

        (int exitCode, string stdout, string stderr) = await InvokeSearchInspectAsync(
            targetTenantId,
            caseId: "anything",
            memoryUnitId,
            AspireIngestionPipelineFixture.MintServerBearer(foreignTenantId),
            includeFixtureAppToken: true);

        stderr.ShouldBeEmpty();

        using JsonDocument doc = JsonDocument.Parse(stdout);
        doc.RootElement.GetProperty("command").GetString().ShouldBe(SearchInspectCommand.CommandName);
        JsonElement error = doc.RootElement.GetProperty("error");
        error.GetProperty("code").GetString().ShouldBe("TENANT_FORBIDDEN");
        exitCode.ShouldBe(CliExitCodes.DomainError);
        doc.RootElement.TryGetProperty("data", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task SearchInspect_MissingAppToken_RespectsConfiguredTokenMode()
    {
        bool tokenModeRequested = string.Equals(
            Environment.GetEnvironmentVariable(DaprApiTokenConfiguration.ModeVariable),
            DaprApiTokenConfiguration.EnabledMode,
            StringComparison.OrdinalIgnoreCase);
        (_fixture.AppApiToken is not null).ShouldBe(tokenModeRequested);

        string tenantId = $"tenant-error-{Guid.NewGuid():N}";
        string memoryUnitId = $"memory-unit-{Guid.NewGuid():N}";

        (int exitCode, string stdout, string stderr) = await InvokeSearchInspectAsync(
            tenantId,
            caseId: "anything",
            memoryUnitId,
            AspireIngestionPipelineFixture.MintServerBearer(tenantId),
            includeFixtureAppToken: false);

        stderr.ShouldBeEmpty();

        using JsonDocument doc = JsonDocument.Parse(stdout);
        doc.RootElement.GetProperty("command").GetString().ShouldBe(SearchInspectCommand.CommandName);
        JsonElement error = doc.RootElement.GetProperty("error");
        if (_fixture.AppApiToken is not null)
        {
            error.GetProperty("code").GetString().ShouldBe("HTTP_401");
            exitCode.ShouldBe(CliExitCodes.Plumbing);
        }
        else
        {
            error.GetProperty("code").GetString().ShouldBe("MEMORY_UNIT_NOT_FOUND");
            exitCode.ShouldBe(CliExitCodes.DomainError);
        }

        doc.RootElement.TryGetProperty("data", out _).ShouldBeFalse();
    }

    private async Task<(int ExitCode, string Stdout, string Stderr)> InvokeSearchInspectAsync(
        string tenantId,
        string caseId,
        string memoryUnitId,
        string bearerToken,
        bool includeFixtureAppToken)
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        IServiceCollection services = CliServices.BuildCollection();
        services.AddSingleton(new CliConsole { Out = stdout, Error = stderr });

        // The CLI calls the fixture's application port directly, without a forwarding sidecar.
        if (includeFixtureAppToken && _fixture.AppApiToken is { } appToken)
        {
            services.AddHttpClient(nameof(MemoriesClient))
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
                .ConfigureHttpClient(http => http.DefaultRequestHeaders.Add(
                    DaprApplicationTokenMiddleware.DaprApiTokenHeader,
                    appToken));
        }

        using ServiceProvider provider = services.BuildServiceProvider();

        CliGlobalOptions options = provider.GetRequiredService<CliGlobalOptions>();
        RootCommand root = RootCommandFactory.Build(provider, options);
        string endpoint = _fixture.MemoriesClient.BaseAddress!.ToString();

        System.CommandLine.ParseResult parse = root.Parse(
            new[]
            {
                "--format", "json",
                "--endpoint", endpoint,
                "--token", bearerToken,
                "search", "inspect",
                "--tenant", tenantId,
                "--case", caseId,
                "--id", memoryUnitId,
            });

        RootCommandFactory.ApplyGlobalOptions(provider, parse, options);
        int exitCode = await parse.InvokeAsync();
        return (exitCode, stdout.ToString(), stderr.ToString());
    }
}
