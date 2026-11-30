// <copyright file="MemoriesClient.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Client.Rest;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Contracts.V1.DerivedStores;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>
/// Typed REST client for the Hexalith.Memories Server. Concrete class (no interface) per Architecture D9 —
/// mocking happens at the <see cref="HttpClient"/> / <see cref="IHttpClientFactory"/> boundary.
/// </summary>
public class MemoriesClient
{
    // Story 26.1: must stay below the MCP kubelet probe timeoutSeconds (4s) so a slow/unreachable
    // upstream resolves to an Unhealthy /ready document before the probe exec is killed; 3s also
    // matches the Server-side backend health-check timeout convention.
    private static readonly TimeSpan HealthProbeTimeout = TimeSpan.FromSeconds(3);
    private const int TenantListPageLimit = 100;

    private readonly HttpClient _httpClient;
    private readonly ILogger<MemoriesClient> _logger;

    /// <summary>Initializes a new instance of the <see cref="MemoriesClient"/> class.</summary>
    /// <param name="httpClient">The HTTP client (supplied by <see cref="IHttpClientFactory"/>).</param>
    /// <param name="options">The client options.</param>
    /// <param name="logger">The logger.</param>
    public MemoriesClient(HttpClient httpClient, IOptions<MemoriesClientOptions> options, ILogger<MemoriesClient> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _httpClient = httpClient;
        _logger = logger;

        MemoriesClientOptions value = options.Value;
        if (_httpClient.BaseAddress is null && value.Endpoint is not null)
        {
            _httpClient.BaseAddress = value.Endpoint;
        }
    }

    /// <summary>Gets the base address the client is configured against.</summary>
    public Uri? BaseAddress => _httpClient.BaseAddress;

    /// <summary>Lists all tenants on the server.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The list of tenants.</returns>
    public virtual async Task<IReadOnlyList<TenantSummary>> ListTenantsAsync(CancellationToken ct)
    {
        List<TenantSummary> tenants = [];
        int offset = 0;

        while (true)
        {
            string path = $"{MemoriesRoutes.TenantsPath()}?offset={offset.ToString(CultureInfo.InvariantCulture)}&limit={TenantListPageLimit.ToString(CultureInfo.InvariantCulture)}";
            using HttpResponseMessage response = await _httpClient.GetAsync(path, ct).ConfigureAwait(false);
            await ThrowIfNotSuccessAsync(response, ct).ConfigureAwait(false);

            IReadOnlyList<TenantSummary> page = await ReadTenantSummaryPageAsync(response, ct).ConfigureAwait(false);
            tenants.AddRange(page);

            if (!HasMoreTenantPages(response.Headers))
            {
                return tenants;
            }

            int pageOffset = GetIntHeader(response.Headers, "X-Hexalith-Offset", offset);
            int pageLimit = GetIntHeader(response.Headers, "X-Hexalith-Limit", page.Count);
            int nextOffset = pageOffset + pageLimit;
            if (pageLimit <= 0 || nextOffset <= offset)
            {
                throw new MemoriesRemoteException(
                    response.StatusCode,
                    new ErrorResponse(
                        Code: "INVALID_RESPONSE",
                        Message: "Server tenant-list pagination headers did not advance the cursor.",
                        Suggestion: "Check that the server version matches the client's Contracts.V1 version."));
            }

            offset = nextOffset;
        }
    }

    private static async Task<IReadOnlyList<TenantSummary>> ReadTenantSummaryPageAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            IReadOnlyList<TenantSummary>? tenants = await response.Content
                .ReadFromJsonAsync<IReadOnlyList<TenantSummary>>(MemoriesJsonContext.Options, ct)
                .ConfigureAwait(false);
            return tenants ?? [];
        }
        catch (System.Text.Json.JsonException jsonException)
        {
            throw new MemoriesRemoteException(
                response.StatusCode,
                new ErrorResponse(
                    Code: "INVALID_RESPONSE",
                    Message: "Server returned a 2xx response with a body that could not be parsed as TenantSummary[].",
                    Suggestion: "Check that the server version matches the client's Contracts.V1 version."),
                jsonException);
        }
    }

    private static bool HasMoreTenantPages(HttpResponseHeaders headers)
        => headers.TryGetValues("X-Hexalith-Has-More", out IEnumerable<string>? values)
        && bool.TryParse(values.FirstOrDefault(), out bool hasMore)
        && hasMore;

    private static int GetIntHeader(HttpResponseHeaders headers, string name, int fallback)
        => headers.TryGetValues(name, out IEnumerable<string>? values)
        && int.TryParse(values.FirstOrDefault(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value
            : fallback;

    /// <summary>Lists the cases for a given tenant.</summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The list of cases.</returns>
    public virtual async Task<IReadOnlyList<Case>> ListCasesAsync(string tenantId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);

        return await GetCasesAsync(MemoriesRoutes.CasesPath(tenantId), ct).ConfigureAwait(false);
    }

    /// <summary>Lists cases with the exact, case-sensitive name within a given tenant.</summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="name">The exact case name to match.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The list of matching cases.</returns>
    /// <remarks>On earlier servers that ignore the name parameter, the client filters the default page.</remarks>
    public virtual async Task<IReadOnlyList<Case>> ListCasesByNameAsync(string tenantId, string name, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        // Query-form encoding preserves a trailing name space through URI normalization.
        string path = $"{MemoriesRoutes.CasesPath(tenantId)}?name={WebUtility.UrlEncode(name)}";
        IReadOnlyList<Case> cases = await GetCasesAsync(path, ct).ConfigureAwait(false);

        // Older servers ignore the filter and return the default page.
        return cases.Where(item => string.Equals(item.Name, name, StringComparison.Ordinal)).ToList();
    }

    private async Task<IReadOnlyList<Case>> GetCasesAsync(string path, CancellationToken ct)
    {
        using HttpResponseMessage response = await _httpClient.GetAsync(path, ct).ConfigureAwait(false);
        await ThrowIfNotSuccessAsync(response, ct).ConfigureAwait(false);

        IReadOnlyList<Case>? cases = await response.Content
            .ReadFromJsonAsync<IReadOnlyList<Case>>(MemoriesJsonContext.Options, ct)
            .ConfigureAwait(false);
        return cases ?? [];
    }

    /// <summary>Runs a hybrid (multi-axis) search. Story 7.2 addition.</summary>
    /// <param name="request">The hybrid search request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The fused hybrid search result.</returns>
    public virtual async Task<HybridSearchResult> HybridSearchAsync(HybridSearchRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.TenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Query);

        string path = BuildSearchPath(
            axis: "hybrid",
            tenantId: request.TenantId,
            query: request.Query,
            caseId: request.CaseId,
            sourceType: null,
            metadataQuery: null,
            subject: null,
            maxResults: request.MaxResults,
            offset: request.Offset,
            explain: request.Explain,
            tokenBudget: request.TokenBudget,
            attributeFilters: null);

        return await SendAsync<HybridSearchResult>(path, ct).ConfigureAwait(false);
    }

    /// <summary>Runs a single-axis search (syntactic, semantic, or graph). Story 7.2 addition.</summary>
    /// <param name="request">The single-axis search request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The single-axis search result.</returns>
    public virtual async Task<SearchResult> SearchAsync(SearchRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.TenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Axis);

        string path = BuildSearchPath(
            axis: request.Axis,
            tenantId: request.TenantId,
            query: request.Query,
            caseId: request.CaseId,
            sourceType: request.SourceType,
            metadataQuery: request.MetadataQuery,
            subject: request.Subject,
            maxResults: request.MaxResults,
            offset: request.Offset,
            explain: request.Explain,
            tokenBudget: request.TokenBudget,
            attributeFilters: request.AttributeFilters);

        return await SendAsync<SearchResult>(path, ct).ConfigureAwait(false);
    }

    /// <summary>Fetches a single memory unit for <c>search inspect</c>. Story 7.2 addition.</summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="memoryUnitId">The memory unit identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The memory unit with its metadata.</returns>
    public virtual async Task<MemoryUnit> GetMemoryUnitAsync(
        string tenantId,
        string caseId,
        string memoryUnitId,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);

        return await SendAsync<MemoryUnit>(MemoriesRoutes.CaseMemoryUnitPath(tenantId, caseId, memoryUnitId), ct).ConfigureAwait(false);
    }

    /// <summary>Reads one bounded page of the exact tenant/source inventory across all historical cases.</summary>
    /// <param name="tenantId">The authorized tenant.</param>
    /// <param name="sourceUri">The exact canonical URI.</param>
    /// <param name="cursor">An optional protected continuation.</param>
    /// <param name="pageSize">The page bound, from one to 100.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>A durable inventory page; a miss never proves complete legacy coverage.</returns>
    public virtual Task<SourceInventoryPage> GetSourceInventoryAsync(string tenantId, string sourceUri,
        string? cursor = null, int pageSize = 100, CancellationToken ct = default)
        => ExecuteWithinHttpTimeoutAsync(effectiveCt => GetSourceInventoryCoreAsync(tenantId, sourceUri, cursor, pageSize, effectiveCt), ct);

    private async Task<SourceInventoryPage> GetSourceInventoryCoreAsync(string tenantId, string sourceUri, string? cursor, int pageSize, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceUri);
        if (pageSize is < 1 or > 100 || cursor?.Length > 8192)
        { throw new ArgumentOutOfRangeException(nameof(pageSize), "Inventory page or continuation exceeds its bound."); }
        string path = $"{MemoriesRoutes.SourceInventoryPath(tenantId)}?sourceUri={Uri.EscapeDataString(sourceUri)}&pageSize={pageSize}";
        if (cursor is not null) { path += "&cursor=" + Uri.EscapeDataString(cursor); }
        using HttpResponseMessage response = await _httpClient.GetAsync(path, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        const int maximumBytes = 1024 * 1024;
        if (response.Content.Headers.ContentLength > maximumBytes)
        { throw CreateInvalidResponseException(response.StatusCode, "Source inventory response exceeds its byte bound."); }
        using Stream stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using MemoryStream bounded = new();
        byte[] buffer = new byte[8192];
        int bytes;
        while ((bytes = await stream.ReadAsync(buffer, ct).ConfigureAwait(false)) != 0)
        {
            if (bounded.Length + bytes > maximumBytes)
            { throw CreateInvalidResponseException(response.StatusCode, "Source inventory response exceeds its byte bound."); }
            await bounded.WriteAsync(buffer.AsMemory(0, bytes), ct).ConfigureAwait(false);
        }
        ct.ThrowIfCancellationRequested();
        // Error bodies use the same bounded bytes before the shared remote-error parser.
        HttpContent original = response.Content;
        response.Content = new ByteArrayContent(bounded.ToArray());
        original.Dispose();
        await ThrowIfNotSuccessAsync(response, ct).ConfigureAwait(false);
        SourceInventoryPage page = await ReadRequiredAsync<SourceInventoryPage>(response, ct).ConfigureAwait(false);
        if (page.Entries is null || page.Entries.Count > pageSize || page.NextCursor?.Length > 8192
            || page.TenantId != tenantId || page.SourceUri != sourceUri || string.IsNullOrWhiteSpace(page.Version) || page.Version.Length > 200
            || page.Entries.Any(entry => entry is null || string.IsNullOrWhiteSpace(entry.CaseId) || entry.CaseId.Length > 512
                || entry.WorkflowInstanceId?.Length > 512 || entry.MemoryUnitId?.Length > 512 || entry.CandidateMemoryUnitId?.Length > 512))
        { throw CreateInvalidResponseException(response.StatusCode, "Source inventory scope, entries or continuation exceeds its bound."); }
        return page;
    }

    /// <summary>Fences all new producers for an exact source before cleanup enumeration.</summary>
    /// <param name="tenantId">The authorized tenant.</param>
    /// <param name="sourceUri">The exact canonical URI.</param>
    /// <param name="permanent">Whether re-admission is permanently prohibited.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The completion task.</returns>
    public virtual async Task FenceSourceAsync(string tenantId, string sourceUri, bool permanent, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceUri);
        string path = $"{MemoriesRoutes.SourceInventoryFencePath(tenantId)}?sourceUri={Uri.EscapeDataString(sourceUri)}&permanent={permanent.ToString().ToLowerInvariant()}";
        using HttpResponseMessage response = await _httpClient.PostAsync(path, null, ct).ConfigureAwait(false);
        await ThrowIfNotSuccessAsync(response, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Story 18.5 — resolves the canonical <c>MemoryUnitId</c> for a known source URI by exact key via
    /// <c>GET /api/v1/tenants/{tenantId}/cases/{caseId}/memory-units/by-source-uri</c>. This is a deterministic
    /// keyed lookup, NOT a search — the Parties caller uses it so graph mode no longer degrades when the
    /// canonical match falls outside a free-text search's top hits.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="sourceUri">The exact source URI to resolve.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The canonical memory-unit id, or <see langword="null"/> when the server returns a structured 404.</returns>
    /// <exception cref="MemoriesRemoteException">Thrown for any non-2xx status other than <c>404</c> (e.g. a 503 backend error — never silently a miss).</exception>
    public virtual async Task<string?> LookupMemoryUnitIdBySourceUriAsync(
        string tenantId,
        string caseId,
        string sourceUri,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceUri);

        string path = $"{MemoriesRoutes.CaseMemoryUnitBySourceUriPath(tenantId, caseId)}?sourceUri={Uri.EscapeDataString(sourceUri)}";
        using HttpResponseMessage response = await _httpClient.GetAsync(path, ct).ConfigureAwait(false);

        // A structured 404 is the deterministic "no committed unit for this URI" signal — surface it as null
        // rather than an exception so callers can branch cheaply. Any other non-2xx (e.g. 503 backend error)
        // is a real failure and must NOT be flattened into a miss.
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        await ThrowIfNotSuccessAsync(response, ct).ConfigureAwait(false);

        MemoryUnitIdLookupResponse result = await ReadRequiredAsync<MemoryUnitIdLookupResponse>(response, ct).ConfigureAwait(false);
        return result.MemoryUnitId ?? throw CreateInvalidResponseException(
            response.StatusCode,
            "Server returned a 2xx MemoryUnitIdLookupResponse with a null MemoryUnitId.");
    }

    /// <summary>
    /// Schedules a tenant-provisioning workflow via <c>POST /api/v1/tenants</c>. Fire-and-forget semantics — the
    /// server returns <c>202 Accepted</c> with the workflow instance id before the tenant is fully active.
    /// Callers observe completion via <see cref="GetTenantAsync(string, CancellationToken)"/> — polling for
    /// <see cref="TenantStatus.Active"/> — or by calling the server's
    /// <c>GET /api/v1/tenants/{tenantId}/provision-status/{instanceId}</c> endpoint directly.
    /// </summary>
    /// <param name="tenantId">The desired tenant identifier.</param>
    /// <param name="displayName">The tenant display name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The provisioning workflow instance id.</returns>
    /// <remarks>
    /// EXPERIMENTAL (HXL001 — Story 7.4): Added to unblock the <c>memories quickstart</c> wizard. Signature
    /// may change when the <c>memories tenant create</c> CLI subcommand is wired in Phase 1.5. Suppress with
    /// <c>#pragma warning disable HXL001</c> at opt-in call sites.
    /// </remarks>
    [System.Diagnostics.CodeAnalysis.Experimental("HXL001")]
    public virtual async Task<string> CreateTenantAsync(string tenantId, string displayName, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        var input = new TenantProvisioningInput(tenantId, displayName);
        using HttpResponseMessage response = await _httpClient
            .PostAsJsonAsync(MemoriesRoutes.TenantsPath(), input, MemoriesJsonContext.Options, ct)
            .ConfigureAwait(false);

        await ThrowIfNotSuccessAsync(response, ct).ConfigureAwait(false);

        return await ReadInstanceIdAsync(response, "workflowInstanceId", ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Fetches a tenant by id. Returns <see langword="null"/> when the server responds with
    /// <c>TENANT_NOT_FOUND</c>; throws for any other failure.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The tenant info, or <see langword="null"/> when the tenant does not exist.</returns>
    public virtual async Task<TenantInfo?> GetTenantAsync(string tenantId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);

        return await SendOptionalAsync<TenantInfo>(MemoriesRoutes.TenantPath(tenantId), ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a case within a tenant via <c>POST /api/v1/tenants/{tenantId}/cases</c>.
    /// </summary>
    /// <param name="tenantId">The tenant id.</param>
    /// <param name="name">The case display name.</param>
    /// <param name="description">Optional case description.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The created case.</returns>
    /// <remarks>
    /// EXPERIMENTAL (HXL001 — Story 7.4): Added to unblock the <c>memories quickstart</c> wizard. Signature
    /// may change when the <c>memories case create</c> CLI subcommand is wired in Phase 1.5.
    /// </remarks>
    [System.Diagnostics.CodeAnalysis.Experimental("HXL001")]
    public virtual async Task<Case> CreateCaseAsync(string tenantId, string name, string? description, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var input = new CreateCaseInput(tenantId, name, description);

        using HttpResponseMessage response = await _httpClient
            .PostAsJsonAsync(MemoriesRoutes.CasesPath(tenantId), input, MemoriesJsonContext.Options, ct)
            .ConfigureAwait(false);

        await ThrowIfNotSuccessAsync(response, ct).ConfigureAwait(false);

        return await ReadRequiredAsync<Case>(response, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Submits a file ingestion via <c>POST /api/v1/ingest</c>. Returns the workflow instance id; the ingestion
    /// runs asynchronously on the server.
    /// </summary>
    /// <param name="tenantId">The tenant id.</param>
    /// <param name="caseId">The case id.</param>
    /// <param name="sourceUri">The logical source URI recorded with the memory unit (callers supply their own scheme — e.g. <c>quickstart://</c>, <c>file://</c>, or a content-addressed URI).</param>
    /// <param name="content">The raw content bytes to ingest.</param>
    /// <param name="contentType">The MIME content-type of <paramref name="content"/>.</param>
    /// <param name="ingestedBy">Identifier of the submitter (user or system).</param>
    /// <param name="metadata">Optional metadata fields (each entry carries its own <see cref="MetadataOrigin"/> and confidence) to attach to the memory unit.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The workflow instance id.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The content exceeds <see cref="IngestionInput.MaxContentBytes"/> bytes.</exception>
    /// <remarks>
    /// Stable since Story 18.4 — graduated out of <c>HXL001</c>; callers no longer need
    /// <c>#pragma warning disable HXL001</c>. To supply an explicit idempotency token (so two
    /// near-simultaneous ingests of the same source resolve to one memory unit) use the
    /// <see cref="IngestAsync(string, string, string, byte[], string, string, IReadOnlyDictionary{string, MetadataField}, string, CancellationToken)"/>
    /// overload.
    /// </remarks>
    public virtual Task<string> IngestAsync(
        string tenantId,
        string caseId,
        string sourceUri,
        byte[] content,
        string contentType,
        string ingestedBy,
        IReadOnlyDictionary<string, MetadataField>? metadata,
        CancellationToken ct)
        => IngestCoreAsync(tenantId, caseId, sourceUri, content, contentType, ingestedBy, metadata, idempotencyToken: null, ct);

    /// <summary>
    /// Submits a file ingestion via <c>POST /api/v1/ingest</c> with an explicit idempotency token. Returns the
    /// workflow instance id; the ingestion runs asynchronously on the server. Story 18.4 additive overload.
    /// </summary>
    /// <param name="tenantId">The tenant id.</param>
    /// <param name="caseId">The case id.</param>
    /// <param name="sourceUri">The logical source URI recorded with the memory unit (callers supply their own scheme — e.g. <c>quickstart://</c>, <c>file://</c>, or a content-addressed URI).</param>
    /// <param name="content">The raw content bytes to ingest.</param>
    /// <param name="contentType">The MIME content-type of <paramref name="content"/>.</param>
    /// <param name="ingestedBy">Identifier of the submitter (user or system).</param>
    /// <param name="metadata">Optional metadata fields (each entry carries its own <see cref="MetadataOrigin"/> and confidence) to attach to the memory unit.</param>
    /// <param name="idempotencyToken">
    /// Optional explicit idempotency token. When non-blank it takes precedence over <paramref name="sourceUri"/>
    /// as the dedup identity, so concurrent ingests carrying the same token resolve to a single memory unit and
    /// the loser observes the winner's <c>MemoryUnitId</c>. When <see langword="null"/>/blank, dedup falls back
    /// to the <paramref name="sourceUri"/> natural key.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The workflow instance id.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The content exceeds <see cref="IngestionInput.MaxContentBytes"/> bytes.</exception>
    public virtual Task<string> IngestAsync(
        string tenantId,
        string caseId,
        string sourceUri,
        byte[] content,
        string contentType,
        string ingestedBy,
        IReadOnlyDictionary<string, MetadataField>? metadata,
        string? idempotencyToken,
        CancellationToken ct)
        => IngestCoreAsync(tenantId, caseId, sourceUri, content, contentType, ingestedBy, metadata, idempotencyToken, ct);

    /// <summary>Gets the safe tenant-scoped status of an ingestion workflow.</summary>
    /// <param name="instanceId">The workflow instance identifier returned by <see cref="IngestAsync(string, string, string, byte[], string, string, IReadOnlyDictionary{string, MetadataField}, CancellationToken)"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The workflow status, including the canonical memory-unit identity only after terminal success.</returns>
    public virtual async Task<IngestionWorkflowStatus> GetIngestionWorkflowStatusAsync(
        string instanceId,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);

        using HttpResponseMessage response = await _httpClient
            .GetAsync(MemoriesRoutes.IngestStatusPath(instanceId), ct)
            .ConfigureAwait(false);

        await ThrowIfNotSuccessAsync(response, ct).ConfigureAwait(false);
        return await ReadRequiredAsync<IngestionWorkflowStatus>(response, ct).ConfigureAwait(false);
    }

    /// <summary>Refreshes canonical file content with a stable revision token and an exact predecessor condition.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="caseId">The captured case.</param>
    /// <param name="sourceUri">The unchanged canonical source URI.</param>
    /// <param name="content">The changed content.</param>
    /// <param name="contentType">The content type.</param>
    /// <param name="ingestedBy">The producer.</param>
    /// <param name="metadata">The optional source metadata.</param>
    /// <param name="idempotencyToken">The stable revision retry identity.</param>
    /// <param name="expectedMemoryUnitId">The canonical predecessor, or null for a new source.</param>
    /// <param name="sourceRevisionNumber">The authoritative monotonic nonnegative source revision.</param>
    /// <param name="ct">Cancellation.</param>
    /// <param name="reopenSourceVersion">An exact terminal transient-cleanup snapshot, when reopening.</param>
    /// <returns>The admitted workflow handle.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The content exceeds <see cref="IngestionInput.MaxContentBytes"/> bytes.</exception>
    public virtual Task<string> RefreshAsync(string tenantId, string caseId, string sourceUri, byte[] content,
        string contentType, string ingestedBy, IReadOnlyDictionary<string, MetadataField>? metadata, string idempotencyToken,
        string? expectedMemoryUnitId, long sourceRevisionNumber, CancellationToken ct, string? reopenSourceVersion = null)
        => IngestCoreAsync(tenantId, caseId, sourceUri, content, contentType, ingestedBy, metadata, idempotencyToken, ct,
            refresh: true, expectedMemoryUnitId, reopenSourceVersion, sourceRevisionNumber);

    private async Task<string> IngestCoreAsync(
        string tenantId,
        string caseId,
        string sourceUri,
        byte[] content,
        string contentType,
        string ingestedBy,
        IReadOnlyDictionary<string, MetadataField>? metadata,
        string? idempotencyToken,
        CancellationToken ct,
        bool refresh = false,
        string? expectedMemoryUnitId = null,
        string? reopenSourceVersion = null,
        long sourceRevisionNumber = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceUri);
        ArgumentNullException.ThrowIfNull(content);
        if (content.Length > IngestionInput.MaxContentBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(content), $"Content must not exceed {IngestionInput.MaxContentBytes} bytes (1 MiB).");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentException.ThrowIfNullOrWhiteSpace(ingestedBy);

        var metadataMap = new Dictionary<string, MetadataField>(StringComparer.Ordinal);
        if (metadata is not null)
        {
            foreach (KeyValuePair<string, MetadataField> pair in metadata)
            {
                metadataMap[pair.Key] = pair.Value;
            }
        }

        var input = new IngestionInput
        {
            TenantId = tenantId,
            CaseId = caseId,
            SourceUri = sourceUri,
            ContentBytes = content,
            ContentType = contentType,
            SourceType = SourceType.File,
            IngestedBy = ingestedBy,
            Metadata = metadataMap,
            IdempotencyToken = string.IsNullOrWhiteSpace(idempotencyToken) ? null : idempotencyToken,
            RefreshExistingSource = refresh,
            ExpectedMemoryUnitId = expectedMemoryUnitId,
            ReopenSourceVersion = reopenSourceVersion,
            SourceRevisionNumber = sourceRevisionNumber,
        };

        using HttpResponseMessage response = await _httpClient
            .PostAsJsonAsync(MemoriesRoutes.IngestPath(), input, MemoriesJsonContext.Options, ct)
            .ConfigureAwait(false);

        await ThrowIfNotSuccessAsync(response, ct).ConfigureAwait(false);

        if (refresh && (!response.Headers.TryGetValues(SourceRefreshProtocol.AcknowledgementHeader, out IEnumerable<string>? acknowledgements)
            || !acknowledgements.SequenceEqual([SourceRefreshProtocol.Version], StringComparer.Ordinal)))
        {
            throw CreateInvalidResponseException(response.StatusCode, "The producer did not acknowledge revision-aware source refresh; admission remains unresolved.");
        }

        return await ReadInstanceIdAsync(response, "instanceId", ct).ConfigureAwait(false);
    }

    private static async Task<string> ReadInstanceIdAsync(HttpResponseMessage response, string propertyName, CancellationToken ct)
    {
        string payload = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(payload))
        {
            throw CreateInvalidResponseException(response.StatusCode, "Server returned a 2xx response with an empty body.");
        }

        try
        {
            using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(payload);
            if (document.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object)
            {
                throw CreateInvalidResponseException(response.StatusCode, "Server returned a 2xx response with a body that was not a JSON object.");
            }

            if (document.RootElement.TryGetProperty(propertyName, out System.Text.Json.JsonElement id)
                && id.ValueKind == System.Text.Json.JsonValueKind.String
                && !string.IsNullOrWhiteSpace(id.GetString()))
            {
                return id.GetString()!;
            }

            throw CreateInvalidResponseException(
                response.StatusCode,
                $"Server returned a 2xx response missing required property '{propertyName}'.");
        }
        catch (System.Text.Json.JsonException jsonException)
        {
            throw CreateInvalidResponseException(
                response.StatusCode,
                "Server returned a 2xx response with a body that could not be parsed as a workflow response.",
                jsonException);
        }
    }

    private static MemoriesRemoteException CreateInvalidResponseException(
        HttpStatusCode statusCode,
        string message,
        Exception? innerException = null)
        => new(
            statusCode,
            new ErrorResponse(
                Code: "INVALID_RESPONSE",
                Message: message,
                Suggestion: "Check that the server version matches the client's Contracts.V1 version."),
            innerException);

    /// <summary>
    /// Story 25.3 — the single generic send/decode path behind the standard "GET → deserialize
    /// <typeparamref name="T"/> or throw" client methods. Issues a GET to <paramref name="requestPath"/>,
    /// maps any non-2xx to a <see cref="MemoriesRemoteException"/> via <see cref="ErrorResponseDecoder"/>, and
    /// decodes a required non-null <typeparamref name="T"/> from the 2xx body (empty/unparseable bodies become
    /// a structured <c>INVALID_RESPONSE</c>).
    /// </summary>
    /// <typeparam name="T">The response contract type to decode.</typeparam>
    /// <param name="requestPath">The request path built from <see cref="MemoriesRoutes"/>, with its query and optional endpoint prefix.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The decoded, non-null response.</returns>
    private async Task<T> SendAsync<T>(string requestPath, CancellationToken ct)
    {
        return await ExecuteWithinHttpTimeoutAsync(
            async effectiveCt =>
            {
                using HttpResponseMessage response = await _httpClient
                    .GetAsync(requestPath, HttpCompletionOption.ResponseHeadersRead, effectiveCt)
                    .ConfigureAwait(false);
                await ThrowIfNotSuccessAsync(response, effectiveCt).ConfigureAwait(false);
                return await ReadRequiredAsync<T>(response, effectiveCt).ConfigureAwait(false);
            },
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Issues a GET and decodes an optional response while preserving the structured error surface for
    /// content-read failures. A 404 remains the explicit not-found signal.
    /// </summary>
    /// <typeparam name="T">The optional response contract type.</typeparam>
    /// <param name="relativePath">The relative request path.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The decoded response, or <see langword="null"/> for 404 or an empty 2xx body.</returns>
    private async Task<T?> SendOptionalAsync<T>(string relativePath, CancellationToken ct)
        where T : class
    {
        return await ExecuteWithinHttpTimeoutAsync(
            async effectiveCt =>
            {
                using HttpResponseMessage response = await _httpClient
                    .GetAsync(relativePath, HttpCompletionOption.ResponseHeadersRead, effectiveCt)
                    .ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return null;
                }

                await ThrowIfNotSuccessAsync(response, effectiveCt).ConfigureAwait(false);
                return await ReadOptionalAsync<T>(response, effectiveCt).ConfigureAwait(false);
            },
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Keeps the configured <see cref="HttpClient.Timeout"/> effective through response-body reads when
    /// <see cref="HttpCompletionOption.ResponseHeadersRead"/> is used.
    /// </summary>
    /// <typeparam name="T">The operation result type.</typeparam>
    /// <param name="operation">The request and response-body operation.</param>
    /// <param name="ct">Caller cancellation token.</param>
    /// <returns>The completed operation result.</returns>
    private async Task<T> ExecuteWithinHttpTimeoutAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken ct)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (_httpClient.Timeout != Timeout.InfiniteTimeSpan)
        {
            timeoutCts.CancelAfter(_httpClient.Timeout);
        }

        try
        {
            return await operation(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception)
            when (!ct.IsCancellationRequested && timeoutCts.IsCancellationRequested)
        {
            const string timeoutMessage = "The request timed out before the response body was read.";
            throw new TaskCanceledException(
                timeoutMessage,
                new TimeoutException(timeoutMessage, exception),
                timeoutCts.Token);
        }
    }

    /// <summary>Throws a <see cref="MemoriesRemoteException"/> carrying the decoded <see cref="ErrorResponse"/> when <paramref name="response"/> is not a success status.</summary>
    /// <param name="response">The HTTP response to inspect.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the status has been validated.</returns>
    private static async Task ThrowIfNotSuccessAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw await ToRemoteExceptionAsync(response, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Decodes the error body of a non-2xx <paramref name="response"/> into a <see cref="MemoriesRemoteException"/>.</summary>
    /// <param name="response">The non-success HTTP response.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The exception to throw (never null).</returns>
    private static async Task<MemoriesRemoteException> ToRemoteExceptionAsync(HttpResponseMessage response, CancellationToken ct)
    {
        ErrorResponse error = await ErrorResponseDecoder.DecodeAsync(response, ct).ConfigureAwait(false);
        return new MemoriesRemoteException(response.StatusCode, error);
    }

    /// <summary>
    /// Deserializes a required non-null <typeparamref name="T"/> from a 2xx body. A null (empty) body or a
    /// parse failure is mapped to a structured <c>INVALID_RESPONSE</c> whose message names
    /// <c>typeof(<typeparamref name="T"/>).Name</c>. Cancellation is rethrown, not masked.
    /// </summary>
    /// <typeparam name="T">The response contract type to decode.</typeparam>
    /// <param name="response">The success HTTP response.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The decoded, non-null value.</returns>
    private static async Task<T> ReadRequiredAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            T? value = await response.Content
                .ReadFromJsonAsync<T>(MemoriesJsonContext.Options, ct)
                .ConfigureAwait(false);
            if (value is null)
            {
                throw CreateInvalidResponseException(
                    response.StatusCode,
                    $"Server returned a 2xx response with an empty body where a {typeof(T).Name} was expected.");
            }

            if (ContainsNonFiniteSearchValue(value))
            {
                throw CreateInvalidResponseException(
                    response.StatusCode,
                    "Server returned a non-finite score, weight, or confidence value.");
            }

            return value;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException
            or System.IO.IOException
            or HttpRequestException
            or NotSupportedException)
        {
            throw CreateInvalidResponseException(
                response.StatusCode,
                $"Server returned a 2xx response with a body that could not be parsed as {typeof(T).Name}.",
                ex);
        }
    }

    /// <summary>
    /// Deserializes an optional <typeparamref name="T"/> from a 2xx body, returning <see langword="null"/> when
    /// the body itself is null/empty. A parse failure is mapped to a structured <c>INVALID_RESPONSE</c>.
    /// Cancellation is rethrown, not masked.
    /// </summary>
    /// <typeparam name="T">The response contract type to decode.</typeparam>
    /// <param name="response">The success HTTP response.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The decoded value, or <see langword="null"/> when the body is empty.</returns>
    private static async Task<T?> ReadOptionalAsync<T>(HttpResponseMessage response, CancellationToken ct)
        where T : class
    {
        try
        {
            return await response.Content
                .ReadFromJsonAsync<T>(MemoriesJsonContext.Options, ct)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException
            or System.IO.IOException
            or HttpRequestException
            or NotSupportedException)
        {
            throw CreateInvalidResponseException(
                response.StatusCode,
                $"Server returned a 2xx response with a body that could not be parsed as {typeof(T).Name}.",
                ex);
        }
    }

    /// <summary>
    /// Probes the <c>/api/v1/health</c> DAPR service-invocation endpoint with a short 5-second timeout. Returns <see langword="true"/> iff the
    /// server answered with a 2xx status code.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> if the server is reachable and healthy.</returns>
    public virtual async Task<bool> ProbeHealthAsync(CancellationToken ct)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(HealthProbeTimeout);

        try
        {
            using HttpResponseMessage response = await _httpClient
                .GetAsync(MemoriesRoutes.HealthPath(), linked.Token)
                .ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            _logger.LogDebug("Health probe timed out after {Seconds}s.", HealthProbeTimeout.TotalSeconds);
            return false;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogDebug(ex, "Health probe failed.");
            return false;
        }
    }

    /// <summary>
    /// Server defaults for parameters the CLI omits when unchanged. Keeping this private stops the
    /// values from drifting into callers that might pin them as wire literals.
    /// </summary>
    private const int DefaultServerMaxResults = 10;

    private static bool ContainsNonFiniteSearchValue<T>(T value) => value switch
    {
        SearchResult search => search.Results?.Any(static result => result is not null && !double.IsFinite(result.Score)) == true
            || ContainsNonFiniteWeights(search.Explanation?.WeightsUsed)
            || ContainsNonFinitePacketScores(search.EvidencePacket),
        HybridSearchResult hybrid => hybrid.Results?.Any(static result => result is not null
            && (!double.IsFinite(result.CompositeScore) || !double.IsFinite(result.SyntacticScore ?? 0)
                || !double.IsFinite(result.SemanticScore ?? 0) || !double.IsFinite(result.GraphScore ?? 0)
                || !double.IsFinite(result.NlScore ?? 0))) == true
            || ContainsNonFiniteWeights(hybrid.Explanation?.WeightsUsed)
            || ContainsNonFinitePacketScores(hybrid.EvidencePacket),
        MemoryUnit unit => unit.Metadata?.Values.Any(static field => field is not null && !float.IsFinite(field.Confidence)) == true,
        _ => false,
    };

    private static bool ContainsNonFiniteWeights(FusionWeights? weights)
        => weights is not null
            && (!double.IsFinite(weights.SyntacticWeight) || !double.IsFinite(weights.SemanticWeight)
                || !double.IsFinite(weights.GraphWeight) || !double.IsFinite(weights.NlWeight));

    private static bool ContainsNonFinitePacketScores(EvidencePacket? packet)
        => packet?.Sources?.Any(static source => !double.IsFinite(source?.Score ?? 0)) == true
            || packet?.Evidence?.AxisEvidence?.Any(static axis => !double.IsFinite(axis?.Score ?? 0)) == true;

    private string BuildSearchPath(
        string axis,
        string tenantId,
        string? query,
        string? caseId,
        string? sourceType,
        string? metadataQuery,
        string? subject,
        int maxResults,
        int offset,
        bool explain,
        int? tokenBudget,
        IReadOnlyDictionary<string, string>? attributeFilters)
    {
        var builder = new StringBuilder(MemoriesRoutes.SearchPath());
        builder.Append("?tenantId=");
        builder.Append(Uri.EscapeDataString(tenantId));

        if (!string.IsNullOrEmpty(query))
        {
            builder.Append("&query=").Append(Uri.EscapeDataString(query));
        }

        if (!string.IsNullOrEmpty(caseId))
        {
            builder.Append("&caseId=").Append(Uri.EscapeDataString(caseId));
        }

        if (!string.IsNullOrEmpty(sourceType))
        {
            builder.Append("&sourceType=").Append(Uri.EscapeDataString(sourceType));
        }

        if (!string.IsNullOrEmpty(metadataQuery))
        {
            builder.Append("&metadataQuery=").Append(Uri.EscapeDataString(metadataQuery));
        }

        if (!string.IsNullOrEmpty(subject))
        {
            builder.Append("&subject=").Append(Uri.EscapeDataString(subject));
        }

        builder.Append("&axis=").Append(Uri.EscapeDataString(axis));

        if (maxResults != DefaultServerMaxResults)
        {
            builder.Append("&maxResults=").Append(maxResults.ToString(CultureInfo.InvariantCulture));
        }

        if (offset > 0)
        {
            builder.Append("&offset=").Append(offset.ToString(CultureInfo.InvariantCulture));
        }

        if (explain)
        {
            builder.Append("&explain=true");
        }

        if (tokenBudget is not null)
        {
            builder.Append("&tokenBudget=").Append(tokenBudget.Value.ToString(CultureInfo.InvariantCulture));
        }

        if (attributeFilters is { Count: > 0 })
        {
            foreach ((string key, string value) in attributeFilters.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value))
                {
                    continue;
                }

                builder
                    .Append("&attribute.")
                    .Append(Uri.EscapeDataString(key.Trim()))
                    .Append('=')
                    .Append(Uri.EscapeDataString(value.Trim()));
            }
        }

        string path = builder.ToString();
        if (_httpClient.BaseAddress is not { } endpoint || endpoint.AbsolutePath.EndsWith('/'))
        {
            return path;
        }

        var directory = new UriBuilder(endpoint) { Path = endpoint.AbsolutePath + "/" };
        return new Uri(directory.Uri, path).AbsoluteUri;
    }

    /// <summary>
    /// Story 7.5 — fetches the per-tenant telemetry summary from
    /// <c>GET /api/v1/tenants/{tenantId}/telemetry/summary</c>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The telemetry summary.</returns>
    /// <remarks>
    /// EXPERIMENTAL (HXL001 — Story 7.5): signature may change in Phase 1.5 when the telemetry surface
    /// stabilizes (percentile fields, additional metric axes). Suppress with
    /// <c>#pragma warning disable HXL001</c> at opt-in call sites.
    /// </remarks>
    [System.Diagnostics.CodeAnalysis.Experimental("HXL001")]
    public virtual async Task<TelemetrySummary> GetTelemetrySummaryAsync(string tenantId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);

        return await SendAsync<TelemetrySummary>(MemoriesRoutes.TenantTelemetrySummaryPath(tenantId), ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Story 9.3 — enumerate registered event handlers via <c>GET /api/v1/handlers</c>. Experimental
    /// HXL002 surface. Suppress with <c>#pragma warning disable HXL002</c> at opt-in call sites.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The current handler-registry snapshot.</returns>
    [System.Diagnostics.CodeAnalysis.Experimental("HXL002")]
    public virtual async Task<HandlerRegistrationSnapshot> ListHandlersAsync(CancellationToken ct)
    {
        return await SendAsync<HandlerRegistrationSnapshot>(MemoriesRoutes.HandlersPath(), ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Story 9.3 — detect handler mismatches for a tenant via
    /// <c>GET /api/v1/tenants/{tenantId}/handlers/mismatches</c>. Experimental HXL002 surface.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The mismatch report.</returns>
    [System.Diagnostics.CodeAnalysis.Experimental("HXL002")]
    public virtual async Task<HandlerMismatchReport> GetHandlerMismatchesAsync(string tenantId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);

        return await SendAsync<HandlerMismatchReport>(MemoriesRoutes.TenantHandlerMismatchesPath(tenantId), ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Story 10.1 — fetches a graph traversal from the starting memory unit via
    /// <c>GET /api/v1/tenants/{tenantId}/traverse</c>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="startNodeId">The memory unit id to start traversal from.</param>
    /// <param name="depth">Maximum traversal depth; the server clamps this to <c>[0, 10]</c>.</param>
    /// <param name="caseId">Optional case identifier scoping the traversal.</param>
    /// <param name="edgeTypes">Optional edge type filter; <see langword="null"/> uses the server defaults.</param>
    /// <param name="tokenBudget">Optional maximum output tokens; null means no server-side budget truncation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The traversal result with ordered nodes, edges, and gap markers.</returns>
    /// <remarks>
    /// Stable since Story 10.2. Story 25.3 (A21) corrected the parameter order so <paramref name="ct"/> trails
    /// <paramref name="tokenBudget"/>, matching every sibling client method and the server endpoint — a breaking
    /// change to the positional signature (named-argument callers are unaffected).
    /// </remarks>
    public virtual async Task<TraversalResult> TraverseAsync(
        string tenantId,
        string startNodeId,
        int depth = 2,
        string? caseId = null,
        IReadOnlyList<EdgeType>? edgeTypes = null,
        int? tokenBudget = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(startNodeId);

        var builder = new StringBuilder(MemoriesRoutes.TraversePath(tenantId));
        builder.Append("?startNodeId=");
        builder.Append(Uri.EscapeDataString(startNodeId));
        builder.Append("&depth=");
        builder.Append(depth.ToString(CultureInfo.InvariantCulture));

        if (!string.IsNullOrWhiteSpace(caseId))
        {
            builder.Append("&caseId=");
            builder.Append(Uri.EscapeDataString(caseId));
        }

        if (edgeTypes is { Count: > 0 })
        {
            builder.Append("&edgeTypes=");
            string joined = string.Join(
                ',',
                edgeTypes.Select(static et => CamelCase(et.ToString())));
            builder.Append(Uri.EscapeDataString(joined));
        }

        if (tokenBudget is not null)
        {
            builder.Append("&tokenBudget=");
            builder.Append(tokenBudget.Value.ToString(CultureInfo.InvariantCulture));
        }

        return await SendAsync<TraversalResult>(builder.ToString(), ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Story 10.1 — fetches case summary for the MCP <c>get_case_info</c> tool via
    /// <c>GET /api/v1/tenants/{tenantId}/cases/{caseId}</c>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The case summary.</returns>
    /// <remarks>Stable since Story 10.2.</remarks>
    public virtual async Task<Case> GetCaseAsync(string tenantId, string caseId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);

        return await SendAsync<Case>(MemoriesRoutes.CasePath(tenantId, caseId), ct).ConfigureAwait(false);
    }

    private static string CamelCase(string value)
        => value.Length == 0
            ? value
            : string.Create(value.Length, value, static (span, source) =>
            {
                source.AsSpan().CopyTo(span);
                span[0] = char.ToLowerInvariant(span[0]);
            });

    /// <summary>
    /// Story 8.2 — schedules a consistency verification workflow for the tenant. Fire-and-forget;
    /// poll status via <see cref="GetConsistencyVerificationStatusAsync"/>.
    /// </summary>
    /// <param name="tenantId">The tenant to audit.</param>
    /// <param name="request">Optional batch-size override; omit to use server default (500).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The workflow-status URI returned by the server's <c>Location</c> header.</returns>
    public virtual async Task<Uri> StartConsistencyVerificationAsync(
        string tenantId,
        ConsistencyVerificationRequest? request,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);

        string path = MemoriesRoutes.ConsistencyVerifyPath(tenantId);
        ConsistencyVerificationRequest body = request ?? new ConsistencyVerificationRequest(tenantId);

        using HttpResponseMessage response = await _httpClient
            .PostAsJsonAsync(path, body, MemoriesJsonContext.Options, ct)
            .ConfigureAwait(false);

        await ThrowIfNotSuccessAsync(response, ct).ConfigureAwait(false);

        return await ReadWorkflowStatusUriAsync(
            response,
            propertyName: "workflowInstanceId",
            relativePath: path,
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Story 8.2 — fetches the current state of a consistency-verification workflow.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="instanceId">The workflow instance id returned by <see cref="StartConsistencyVerificationAsync"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The workflow state, or <see langword="null"/> if the instance no longer exists.</returns>
    public virtual async Task<ConsistencyVerificationStatus?> GetConsistencyVerificationStatusAsync(
        string tenantId,
        string instanceId,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);

        return await SendOptionalAsync<ConsistencyVerificationStatus>(
            MemoriesRoutes.ConsistencyVerifyStatusPath(tenantId, instanceId),
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Story 8.2 — synchronous per-unit consistency probe. Returns the full inspection result
    /// when the unit is present in at least one backend.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="memoryUnitId">The opaque memory unit identifier, passed exactly as returned by Memories.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The inspection result.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="tenantId"/> or <paramref name="memoryUnitId"/> is blank.</exception>
    /// <exception cref="MemoriesRemoteException">
    /// Thrown with a 404 <c>MEMORY_UNIT_NOT_FOUND</c> envelope when the unit is absent
    /// from all three backends, or for another non-success server response.
    /// </exception>
    public virtual async Task<ConsistencyInspectionResult> InspectConsistencyAsync(
        string tenantId,
        string memoryUnitId,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);

        return await SendAsync<ConsistencyInspectionResult>(MemoriesRoutes.ConsistencyInspectPath(tenantId, memoryUnitId), ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Story 8.2 — schedules a consistency repair workflow. Fire-and-forget;
    /// poll status via <see cref="GetConsistencyRepairStatusAsync"/>.
    /// </summary>
    /// <param name="tenantId">The tenant to repair.</param>
    /// <param name="request">Optional repair request (batch size, include-unrepairable).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The workflow-status URI returned by the server's <c>Location</c> header.</returns>
    public virtual async Task<Uri> StartConsistencyRepairAsync(
        string tenantId,
        ConsistencyRepairRequest? request,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);

        string path = MemoriesRoutes.ConsistencyRepairPath(tenantId);
        ConsistencyRepairRequest body = request ?? new ConsistencyRepairRequest(tenantId);

        using HttpResponseMessage response = await _httpClient
            .PostAsJsonAsync(path, body, MemoriesJsonContext.Options, ct)
            .ConfigureAwait(false);

        await ThrowIfNotSuccessAsync(response, ct).ConfigureAwait(false);

        return await ReadWorkflowStatusUriAsync(
            response,
            propertyName: "workflowInstanceId",
            relativePath: path,
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Story 8.2 — fetches the current state of a consistency-repair workflow.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="instanceId">The workflow instance id returned by <see cref="StartConsistencyRepairAsync"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The workflow state, or <see langword="null"/> if the instance no longer exists.</returns>
    public virtual async Task<ConsistencyRepairStatus?> GetConsistencyRepairStatusAsync(
        string tenantId,
        string instanceId,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);

        return await SendOptionalAsync<ConsistencyRepairStatus>(
            MemoriesRoutes.ConsistencyRepairStatusPath(tenantId, instanceId),
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Story 8.3: streams a case export as raw JSON. The returned <see cref="Stream"/> wraps the
    /// response body — the caller MUST dispose it so the underlying <see cref="HttpResponseMessage"/>
    /// and network buffers are released. The request uses
    /// <see cref="HttpCompletionOption.ResponseHeadersRead"/> so the stream is available before the
    /// full body is downloaded.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="caseId">The case identifier to export.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A read-only stream of export JSON bytes.</returns>
    public virtual async Task<Stream> ExportCaseAsync(string tenantId, string caseId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);

        string path = MemoriesRoutes.CaseExportPath(tenantId, caseId);
        HttpRequestMessage request = new(HttpMethod.Get, path);
        HttpResponseMessage response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            try
            {
                throw await ToRemoteExceptionAsync(response, ct).ConfigureAwait(false);
            }
            finally
            {
                response.Dispose();
            }
        }

        return await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Story 8.3: streams a tenant export as raw JSON. See <see cref="ExportCaseAsync"/> for
    /// stream-ownership semantics.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A read-only stream of export JSON bytes.</returns>
    public virtual async Task<Stream> ExportTenantAsync(string tenantId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);

        string path = MemoriesRoutes.TenantExportPath(tenantId);
        HttpRequestMessage request = new(HttpMethod.Get, path);
        HttpResponseMessage response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            try
            {
                throw await ToRemoteExceptionAsync(response, ct).ConfigureAwait(false);
            }
            finally
            {
                response.Dispose();
            }
        }

        return await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Story 26.2: restores a tenant export by POSTing the export JSON envelope to the tenant import route.
    /// The server validates the manifest (schema version, scope, same-tenant targeting) and schedules a durable
    /// restore workflow, returning <c>202 Accepted</c>.
    /// </summary>
    /// <param name="tenantId">The target tenant identifier (same-tenant-id restore, Story 26.2 decision D2).</param>
    /// <param name="exportJson">The export JSON envelope (for example, the stream returned by <see cref="ExportTenantAsync"/>).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The accepted restore descriptor (workflow instance id + status location).</returns>
    public virtual async Task<RestoreAcceptedResponse> ImportTenantAsync(string tenantId, Stream exportJson, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(exportJson);

        string path = MemoriesRoutes.TenantImportPath(tenantId);
        using BorrowedStreamContent content = new(exportJson);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        using HttpRequestMessage request = new(HttpMethod.Post, path) { Content = content };
        request.Options.Set(MemoriesClientRequestTimeoutHandler.UseImportTimeout, true);
        using HttpResponseMessage response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);

        await ThrowIfNotSuccessAsync(response, ct).ConfigureAwait(false);
        return await ReadRestoreAcceptedResponseAsync(
            response,
            tenantId,
            null,
            ExportScope.Tenant,
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Story 26.2: restores a case export by POSTing the export JSON envelope to the case import route.
    /// The server validates the manifest and schedules a durable restore workflow, returning <c>202 Accepted</c>.
    /// </summary>
    /// <param name="tenantId">The target tenant identifier.</param>
    /// <param name="caseId">The target case identifier (same-case-id restore).</param>
    /// <param name="exportJson">The export JSON envelope (for example, the stream returned by <see cref="ExportCaseAsync"/>).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The accepted restore descriptor (workflow instance id + status location).</returns>
    public virtual async Task<RestoreAcceptedResponse> ImportCaseAsync(string tenantId, string caseId, Stream exportJson, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        ArgumentNullException.ThrowIfNull(exportJson);

        string path = MemoriesRoutes.CaseImportPath(tenantId, caseId);
        using BorrowedStreamContent content = new(exportJson);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        using HttpRequestMessage request = new(HttpMethod.Post, path) { Content = content };
        request.Options.Set(MemoriesClientRequestTimeoutHandler.UseImportTimeout, true);
        using HttpResponseMessage response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);

        await ThrowIfNotSuccessAsync(response, ct).ConfigureAwait(false);
        return await ReadRestoreAcceptedResponseAsync(
            response,
            tenantId,
            caseId,
            ExportScope.Case,
            ct).ConfigureAwait(false);
    }

    /// <summary>Gets the current state of a scheduled tenant or case restore workflow.</summary>
    /// <param name="tenantId">The target tenant identifier.</param>
    /// <param name="instanceId">The restore workflow instance identifier returned by an import method.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The restore status, or <see langword="null"/> when the workflow does not exist for the tenant.</returns>
    public virtual async Task<RestoreStatusResponse?> GetRestoreStatusAsync(
        string tenantId,
        string instanceId,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);

        return await SendOptionalAsync<RestoreStatusResponse>(
            MemoriesRoutes.RestoreStatusPath(tenantId, instanceId),
            ct).ConfigureAwait(false);
    }

    /// <summary>Writes or replaces one metadata-only tenant diagnostic entry.</summary>
    public virtual async Task PutDiagnosticEntryAsync(
        string tenantId,
        DiagnosticStoreClass storeClass,
        string resourceId,
        DiagnosticStoreEntry entry,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceId);
        ArgumentNullException.ThrowIfNull(entry);
        if (!string.Equals(resourceId, entry.ResourceId, StringComparison.Ordinal))
        {
            throw new ArgumentException("The route resource identifier must match the entry resource identifier.", nameof(entry));
        }

        string path = MemoriesRoutes.DerivedStoreDiagnosticPath(tenantId, storeClass.ToString(), resourceId);
        using HttpResponseMessage response = await _httpClient
            .PutAsJsonAsync(path, entry, MemoriesJsonContext.Options, ct)
            .ConfigureAwait(false);
        await ThrowIfNotSuccessAsync(response, ct).ConfigureAwait(false);
    }

    /// <summary>Gets one tenant-local metadata-only diagnostic entry.</summary>
    public virtual Task<DiagnosticStoreEntry?> GetDiagnosticEntryAsync(
        string tenantId,
        DiagnosticStoreClass storeClass,
        string resourceId,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceId);
        return SendOptionalAsync<DiagnosticStoreEntry>(
            MemoriesRoutes.DerivedStoreDiagnosticPath(tenantId, storeClass.ToString(), resourceId),
            ct);
    }

    /// <summary>Lists entries in one tenant-local metadata-only diagnostic category.</summary>
    public virtual Task<IReadOnlyList<DiagnosticStoreEntry>> ListDiagnosticEntriesAsync(
        string tenantId,
        DiagnosticStoreClass storeClass,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        return SendAsync<IReadOnlyList<DiagnosticStoreEntry>>(
            MemoriesRoutes.DerivedStoreDiagnosticsPath(tenantId, storeClass.ToString()),
            ct);
    }

    /// <summary>Structurally deletes one tenant-local diagnostic entry.</summary>
    public virtual async Task<bool> DeleteDiagnosticEntryAsync(
        string tenantId,
        DiagnosticStoreClass storeClass,
        string resourceId,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceId);
        using HttpResponseMessage response = await _httpClient
            .DeleteAsync(MemoriesRoutes.DerivedStoreDiagnosticPath(tenantId, storeClass.ToString(), resourceId), ct)
            .ConfigureAwait(false);
        await ThrowIfNotSuccessAsync(response, ct).ConfigureAwait(false);
        DiagnosticStoreDeleteResult result = await ReadRequiredAsync<DiagnosticStoreDeleteResult>(response, ct).ConfigureAwait(false);
        return result.Deleted;
    }

    /// <summary>Atomically finalizes a complete message-plus-attachment ingestion binding.</summary>
    public virtual async Task<DerivedStoreBinding> FinalizeDerivedStoreBindingAsync(
        string tenantId,
        FinalizeDerivedStoreBindingRequest request,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(request);
        using HttpResponseMessage response = await _httpClient
            .PostAsJsonAsync(MemoriesRoutes.DerivedStoreBindingsPath(tenantId), request, MemoriesJsonContext.Options, ct)
            .ConfigureAwait(false);
        await ThrowIfNotSuccessAsync(response, ct).ConfigureAwait(false);
        return await ReadRequiredAsync<DerivedStoreBinding>(response, ct).ConfigureAwait(false);
    }

    /// <summary>Starts or rejoins the deterministic durable correction for an intake version.</summary>
    public virtual async Task<DerivedStoreCorrectionStatus> StartOrRejoinDerivedStoreCorrectionAsync(
        string tenantId,
        StartDerivedStoreCorrectionRequest request,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(request);
        using HttpResponseMessage response = await _httpClient
            .PostAsJsonAsync(MemoriesRoutes.DerivedStoreCorrectionsPath(tenantId), request, MemoriesJsonContext.Options, ct)
            .ConfigureAwait(false);
        await ThrowIfNotSuccessAsync(response, ct).ConfigureAwait(false);
        return await ReadRequiredAsync<DerivedStoreCorrectionStatus>(response, ct).ConfigureAwait(false);
    }

    /// <summary>Gets queryable durable correction status.</summary>
    public virtual Task<DerivedStoreCorrectionStatus> GetDerivedStoreCorrectionStatusAsync(
        string tenantId,
        string operationId,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        return SendAsync<DerivedStoreCorrectionStatus>(
            MemoriesRoutes.DerivedStoreCorrectionPath(tenantId, operationId),
            ct);
    }

    private static async Task<RestoreAcceptedResponse> ReadRestoreAcceptedResponseAsync(
        HttpResponseMessage response,
        string expectedTenantId,
        string? expectedCaseId,
        ExportScope expectedScope,
        CancellationToken ct)
    {
        RestoreAcceptedResponse accepted = await ReadRequiredAsync<RestoreAcceptedResponse>(response, ct).ConfigureAwait(false);
        bool invalid = string.IsNullOrWhiteSpace(accepted.InstanceId)
            || string.IsNullOrWhiteSpace(accepted.TenantId)
            || !string.Equals(accepted.TenantId, expectedTenantId, StringComparison.Ordinal)
            || !string.Equals(accepted.CaseId, expectedCaseId, StringComparison.Ordinal)
            || accepted.Scope != expectedScope
            || string.IsNullOrWhiteSpace(accepted.StatusLocation)
            || !Uri.TryCreate(accepted.StatusLocation, UriKind.RelativeOrAbsolute, out _);
        if (invalid)
        {
            throw CreateInvalidResponseException(
                response.StatusCode,
                "Server returned a 2xx restore response with missing, invalid, or mismatched descriptor fields.");
        }

        return accepted;
    }

    private async Task<Uri> ReadWorkflowStatusUriAsync(
        HttpResponseMessage response,
        string propertyName,
        string relativePath,
        CancellationToken ct)
    {
        if (response.Headers.Location is { } location)
        {
            return location.IsAbsoluteUri || _httpClient.BaseAddress is null
                ? location
                : new Uri(_httpClient.BaseAddress, location);
        }

        string instanceId = await ReadInstanceIdAsync(response, propertyName, ct).ConfigureAwait(false);
        string normalizedPath = relativePath.TrimEnd('/');
        string statusPath = $"{normalizedPath}/{Uri.EscapeDataString(instanceId)}";

        return _httpClient.BaseAddress is { } baseAddress
            ? new Uri(baseAddress, statusPath)
            : new Uri(statusPath, UriKind.Relative);
    }
}
