// <copyright file="EmbeddingProviderDefaults.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Ingestion;

using System.Collections.Immutable;
using System.Text.RegularExpressions;

using Hexalith.Memories.Contracts.V1;

/// <summary>Default embedding provider configurations and validation.</summary>
public static partial class EmbeddingProviderDefaults
{
    /// <summary>The Google embedding provider name.</summary>
    public const string GoogleProviderName = "google";

    /// <summary>The Ollama embedding provider name.</summary>
    public const string OllamaProviderName = "ollama";

    /// <summary>The default Google embedding model used in the MVP.</summary>
    public const string GoogleModelName = "gemini-embedding-001";

    /// <summary>The default Ollama embedding model (qwen3-embedding:4b — note the colon between model and tag is required by the Ollama identifier convention).</summary>
    public const string OllamaModelName = "qwen3-embedding:4b";

    /// <summary>The API-key authentication mode.</summary>
    public const string ApiKeyAuthMode = "api-key";

    /// <summary>The OIDC client credentials authentication mode.</summary>
    public const string OidcClientCredentialsAuthMode = "oidc-client-credentials";

    // Shared guardrail for registry expansion: future models must stay below a bounded vector
    // width until a story deliberately raises the storage and memory policy.
    private const int MaxSupportedDimensions = 16_384;

    // spec-infrastructure-dependency-abstraction (F1/F2, Decision D30): the Ollama default endpoint,
    // OIDC token endpoint, client id, and scope are config-sourced rather than embedded as literals in
    // this registry/validation type. Seeded once at composition-root startup via Configure(...);
    // defaults to the built-in options which preserve the pre-change produced values for the no-config
    // static path (unit tests and pre-startup callers that never invoke Configure). Reference assignment
    // is atomic and the writer runs single-threaded at startup before any concurrent reader.
    private static EmbeddingProviderDefaultsOptions _options = new();

    private static readonly ImmutableArray<ProviderRegistryEntry> Registry =
    [
        new(
            GoogleProviderName,
            MaxRateLimitPerMinute: 3000,
            Models:
            [
                new(GoogleModelName, [768, 1536, 3072]),
#if MEMORIES_CANDIDATE
                // The Development candidate always uses the deterministic local embedding client.
                new("candidate-deterministic", [3]),
#endif
            ],
            CreateDefaultConfig: () => new TenantEmbeddingConfig
            {
                Provider = GoogleProviderName,
#if MEMORIES_CANDIDATE
                Model = "candidate-deterministic",
                Dimensions = 3,
#else
                Model = GoogleModelName,
                Dimensions = 768,
#endif
                RateLimitPerMinute = 1500,
                ApiSecretKeyName = "google-embedding-api-key",
                ReindexRequired = false,
            }),
        new(
            OllamaProviderName,
            MaxRateLimitPerMinute: 60_000,
            Models:
            [
                new(OllamaModelName, [2560]),
            ],
            CreateDefaultConfig: () => CreateOllamaDefault(_options)),
    ];

    /// <summary>Seeds the config-sourced embedding provider default endpoints. Call once at
    /// composition-root startup with the bound <see cref="EmbeddingProviderDefaultsOptions.SectionName"/>
    /// options so the built-in Ollama default is environment-configurable
    /// (spec-infrastructure-dependency-abstraction — F1, Decision D30).</summary>
    /// <param name="options">The bound embedding provider default options.</param>
    public static void Configure(EmbeddingProviderDefaultsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ValidateOptions(options);
        _options = options;
    }

    /// <summary>The currently configured embedding-provider defaults (seeded by <see cref="Configure"/>).</summary>
    internal static EmbeddingProviderDefaultsOptions CurrentOptions => _options;

    private static void ValidateOptions(EmbeddingProviderDefaultsOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(options.Google.ApiBaseUrl);
        if (!Uri.TryCreate(options.Google.ApiBaseUrl, UriKind.Absolute, out Uri? googleUri)
            || (googleUri.Scheme != Uri.UriSchemeHttp && googleUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException(
                "EmbeddingProviders:Google:ApiBaseUrl must be an absolute http(s) URI.",
                nameof(options));
        }

        if (!string.IsNullOrWhiteSpace(options.Ollama.BaseUrl)
            && (!Uri.TryCreate(options.Ollama.BaseUrl, UriKind.Absolute, out Uri? ollamaUri)
                || (ollamaUri.Scheme != Uri.UriSchemeHttp && ollamaUri.Scheme != Uri.UriSchemeHttps)))
        {
            throw new ArgumentException(
                "EmbeddingProviders:Ollama:BaseUrl must be an absolute http(s) URI when set.",
                nameof(options));
        }

        if (!string.IsNullOrWhiteSpace(options.Ollama.OidcTokenEndpoint)
            && (!Uri.TryCreate(options.Ollama.OidcTokenEndpoint, UriKind.Absolute, out Uri? oidcUri)
                || (oidcUri.Scheme != Uri.UriSchemeHttp && oidcUri.Scheme != Uri.UriSchemeHttps)))
        {
            throw new ArgumentException(
                "EmbeddingProviders:Ollama:OidcTokenEndpoint must be an absolute http(s) URI when set.",
                nameof(options));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(options.Ollama.OidcClientId);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.Ollama.OidcScope);
    }

    /// <summary>Builds the Ollama default configuration from the supplied options. Pure and
    /// options-parameterized so config-sourcing can be verified without mutating the static seam.</summary>
    /// <param name="options">The embedding provider default options supplying the Ollama endpoints.</param>
    /// <returns>The Ollama default <see cref="TenantEmbeddingConfig"/>.</returns>
    internal static TenantEmbeddingConfig CreateOllamaDefault(EmbeddingProviderDefaultsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new TenantEmbeddingConfig
        {
            Provider = OllamaProviderName,
            Model = OllamaModelName,
            Dimensions = 2560,
            // Start with a conservative budget for a single self-hosted node.
            // Operators can tune it up to the registry ceiling for their deployment.
            RateLimitPerMinute = 6000,
            ApiSecretKeyName = "memories-embedding-client-secret",
            BaseUrl = options.Ollama.BaseUrl,
            AuthMode = OidcClientCredentialsAuthMode,
            OidcTokenEndpoint = options.Ollama.OidcTokenEndpoint,
            OidcClientId = options.Ollama.OidcClientId,
            OidcScope = options.Ollama.OidcScope,
            ReindexRequired = false,
        };
    }

    /// <summary>Returns the default Google embedding configuration using gemini-embedding-001.</summary>
    /// <returns>A <see cref="TenantEmbeddingConfig"/> with Google defaults.</returns>
    public static TenantEmbeddingConfig Google()
        => FindRequiredProvider(GoogleProviderName).CreateDefaultConfig();

    /// <summary>Returns the default Ollama embedding configuration using qwen3-embedding:4b (2560 dimensions, self-hosted).</summary>
    /// <returns>A <see cref="TenantEmbeddingConfig"/> with Ollama defaults.</returns>
    public static TenantEmbeddingConfig Ollama()
        => FindRequiredProvider(OllamaProviderName).CreateDefaultConfig();

    /// <summary>Creates the default configuration for a registered provider.</summary>
    /// <param name="provider">The configured provider name (case-insensitive).</param>
    /// <returns>The provider's default configuration.</returns>
    /// <exception cref="ArgumentException">Thrown when the provider name is invalid or unsupported.</exception>
    internal static TenantEmbeddingConfig CreateDefaultForProvider(string provider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider, nameof(TenantEmbeddingConfig.Provider));
        return ResolveConfiguredProvider(provider).CreateDefaultConfig();
    }

    /// <summary>Gets the configuration fields that require a full reindex when changed.</summary>
    /// <param name="currentConfig">The currently stored configuration.</param>
    /// <param name="proposedConfig">The proposed replacement configuration.</param>
    /// <returns>The list of breaking field names.</returns>
    public static string[] GetBreakingChangeFields(
        TenantEmbeddingConfig currentConfig,
        TenantEmbeddingConfig proposedConfig)
    {
        ArgumentNullException.ThrowIfNull(currentConfig);
        ArgumentNullException.ThrowIfNull(proposedConfig);

        List<string> affectedFields = [];

        if (!string.Equals(currentConfig.Provider, proposedConfig.Provider, StringComparison.OrdinalIgnoreCase))
        {
            affectedFields.Add("provider");
        }

        if (!string.Equals(currentConfig.Model, proposedConfig.Model, StringComparison.OrdinalIgnoreCase))
        {
            affectedFields.Add("model");
        }

        if (currentConfig.Dimensions != proposedConfig.Dimensions)
        {
            affectedFields.Add("dimensions");
        }

        if (string.Equals(currentConfig.Provider, OllamaProviderName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(proposedConfig.Provider, OllamaProviderName, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(
                NormalizeBaseUrl(currentConfig.BaseUrl),
                NormalizeBaseUrl(proposedConfig.BaseUrl),
                StringComparison.OrdinalIgnoreCase))
        {
            affectedFields.Add("baseUrl");
        }

        return [.. affectedFields];
    }

    /// <summary>Validates a tenant embedding configuration.</summary>
    /// <param name="config">The configuration to validate.</param>
    /// <remarks>
    /// Validation order is part of the contract — callers and telemetry that pattern-match on which
    /// <see cref="ArgumentException"/> fires first MUST rely on this order:
    /// (1) <see cref="ArgumentNullException"/> on null config,
    /// (2) provider non-blank, (3) model non-blank, (4) provider registry membership,
    /// (5) model name regex shape, (6) dimensions &gt; 0, (7) dimensions &lt;= shared max,
    /// (8) model registry membership for the resolved provider,
    /// (9) allowed dimensions for the resolved model, (10) rate-limit &gt; 0, (11) rate-limit ceiling
    /// for the resolved provider, (12) auth-mode in supported set, (13) URL shape on BaseUrl /
    /// OidcTokenEndpoint, (14) auth-mode/provider compatibility, (15) Ollama BaseUrl requirement,
    /// (16) OIDC client-credentials requirements, (17) ApiSecretKeyName regex shape. The order
    /// is pinned by <c>EmbeddingProviderDefaultsTests.Validate_OrderingContract_*</c>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when config is null.</exception>
    /// <exception cref="ArgumentException">Thrown when any field is invalid.</exception>
    public static void Validate(TenantEmbeddingConfig config)
        => _ = ValidateAndGetRegisteredModelName(config);

    /// <summary>Validates the configuration and returns the registry's exact spelling for the provider request.</summary>
    /// <param name="config">The original tenant embedding configuration.</param>
    /// <returns>The registered model name. The supplied configuration is unchanged.</returns>
    internal static string ValidateAndGetRegisteredModelName(TenantEmbeddingConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentException.ThrowIfNullOrWhiteSpace(config.Provider, nameof(config.Provider));
        ArgumentException.ThrowIfNullOrWhiteSpace(config.Model, nameof(config.Model));

        ProviderRegistryEntry provider = ResolveConfiguredProvider(config.Provider);

        if (!ModelNamePattern().IsMatch(config.Model))
        {
            throw new ArgumentException(
                "Model must start with a letter or number and contain only letters, numbers, dots, colons, underscores, and hyphens.",
                nameof(config.Model));
        }

        if (config.Dimensions <= 0)
        {
            throw new ArgumentException("Dimensions must be greater than 0.", nameof(config.Dimensions));
        }

        if (config.Dimensions > MaxSupportedDimensions)
        {
            throw new ArgumentException(
                $"Dimensions must be {MaxSupportedDimensions} or less.",
                nameof(config.Dimensions));
        }

        ModelRegistryEntry? model = provider.FindModel(config.Model);
        if (model is null)
        {
            throw new ArgumentException(
                $"Model '{config.Model}' is not supported for provider '{config.Provider}'. Supported models for provider '{provider.ProviderName}': {FormatQuoted(provider.GetSupportedModelNames())}.",
                nameof(config.Model));
        }

        if (!model.AllowedDimensions.Contains(config.Dimensions))
        {
            throw new ArgumentException(
                $"Model '{model.ModelName}' for provider '{provider.ProviderName}' only supports dimensions {FormatNumbers(model.AllowedDimensions)}.",
                nameof(config.Dimensions));
        }

        if (config.RateLimitPerMinute <= 0)
        {
            throw new ArgumentException("RateLimitPerMinute must be greater than 0.", nameof(config.RateLimitPerMinute));
        }

        if (config.RateLimitPerMinute > provider.MaxRateLimitPerMinute)
        {
            throw new ArgumentException(
                $"RateLimitPerMinute must be {provider.MaxRateLimitPerMinute} or less for provider '{provider.ProviderName}'.",
                nameof(config.RateLimitPerMinute));
        }

        if (!IsSupportedAuthMode(config.AuthMode))
        {
            throw new ArgumentException(
                $"AuthMode {DescribeAuthMode(config.AuthMode)} is not supported. Supported auth modes: '{ApiKeyAuthMode}', '{OidcClientCredentialsAuthMode}'.",
                nameof(config.AuthMode));
        }

        bool isOllama = provider.ProviderName == OllamaProviderName;
        bool isOidcClientCredentials = string.Equals(config.AuthMode, OidcClientCredentialsAuthMode, StringComparison.OrdinalIgnoreCase);

        // AC9: any non-empty BaseUrl / OidcTokenEndpoint must parse as an absolute HTTP(S) URL,
        // independent of provider or auth mode. Mode-specific required-presence checks follow.
        // Story 15.4: OidcTokenEndpoint also runs the HTTPS-or-loopback transport policy; BaseUrl
        // transport behavior is intentionally unchanged here.
        ValidateOptionalHttpUrl(config.BaseUrl, nameof(config.BaseUrl), enforceTokenEndpointTransport: false);
        ValidateOptionalHttpUrl(config.OidcTokenEndpoint, nameof(config.OidcTokenEndpoint), enforceTokenEndpointTransport: true);

        // AC4: OIDC client-credentials auth is only meaningful for the Ollama provider. Reject the
        // mode itself on non-Ollama providers so the configuration cannot enable token acquisition
        // behavior on a provider that does not support it.
        if (isOidcClientCredentials && !isOllama)
        {
            throw new ArgumentException(
                $"AuthMode '{OidcClientCredentialsAuthMode}' is only supported for the '{OllamaProviderName}' provider.",
                nameof(config.AuthMode));
        }

        if (isOllama && string.IsNullOrWhiteSpace(config.BaseUrl))
        {
            throw new ArgumentException(
                $"{nameof(config.BaseUrl)} is required for this embedding provider configuration.",
                nameof(config.BaseUrl));
        }

        if (isOidcClientCredentials)
        {
            if (string.IsNullOrWhiteSpace(config.OidcTokenEndpoint))
            {
                throw new ArgumentException(
                    $"{nameof(config.OidcTokenEndpoint)} is required for this embedding provider configuration.",
                    nameof(config.OidcTokenEndpoint));
            }

            if (string.IsNullOrWhiteSpace(config.OidcClientId))
            {
                throw new ArgumentException(
                    "OidcClientId is required for OIDC client credentials authentication.",
                    nameof(config.OidcClientId));
            }
        }

        if (!ApiSecretKeyNamePattern().IsMatch(config.ApiSecretKeyName))
        {
            throw new ArgumentException(
                "ApiSecretKeyName must match ^[a-z0-9-]+$ (lowercase alphanumeric and hyphens only).",
                nameof(config.ApiSecretKeyName));
        }

        return model.ModelName;
    }

    private static ProviderRegistryEntry ResolveConfiguredProvider(string provider)
    {
        ProviderRegistryEntry? entry = FindProvider(provider);
        if (entry is not null)
        {
            return entry;
        }

        string trimmed = provider.Trim();
        if (trimmed.Length != provider.Length && FindProvider(trimmed) is not null)
        {
            throw new ArgumentException(
                "Provider must not contain leading or trailing whitespace.",
                nameof(TenantEmbeddingConfig.Provider));
        }

        throw new ArgumentException(
            $"Provider '{provider}' is not supported. Supported providers: {FormatQuoted(GetSupportedProviderNames())}.",
            nameof(TenantEmbeddingConfig.Provider));
    }

    private static ProviderRegistryEntry FindRequiredProvider(string provider)
        => FindProvider(provider)
        ?? throw new InvalidOperationException($"Embedding provider registry does not contain required provider '{provider}'.");

    private static ProviderRegistryEntry? FindProvider(string provider)
        => Registry.FirstOrDefault(entry => string.Equals(entry.ProviderName, provider, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<string> GetSupportedProviderNames()
        => Registry.Select(static entry => entry.ProviderName);

    private static string FormatQuoted(IEnumerable<string> values)
        => string.Join(", ", values.Select(static value => $"'{value}'"));

    private static string FormatNumbers(IEnumerable<int> values)
        => string.Join(", ", values);

    private static bool IsSupportedAuthMode(string? authMode) =>
        string.Equals(authMode, ApiKeyAuthMode, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(authMode, OidcClientCredentialsAuthMode, StringComparison.OrdinalIgnoreCase);

    private static void ValidateOptionalHttpUrl(string? value, string propertyName, bool enforceTokenEndpointTransport)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException($"{propertyName} must be an absolute HTTP or HTTPS URL.", propertyName);
        }

        // AC3 (Story 14.3): reject credential-bearing URL shapes for both BaseUrl and
        // OidcTokenEndpoint. Error text deliberately does not echo the offending URL component
        // so embedded user-info, query secrets, or fragment values cannot leak through logs.
        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            throw new ArgumentException(
                $"{propertyName} must not contain embedded credentials (user-info component).",
                propertyName);
        }

        // RFC 6749 §3.2 permits token endpoints with query components in the abstract; this
        // repository rejects them uniformly so credential-bearing query strings (e.g.,
        // `?client_secret=...`) cannot slip past validation. Provider base URLs likewise reject
        // query strings.
        if (!string.IsNullOrEmpty(uri.Query))
        {
            throw new ArgumentException(
                $"{propertyName} must not contain a query string.",
                propertyName);
        }

        if (!string.IsNullOrEmpty(uri.Fragment))
        {
            throw new ArgumentException(
                $"{propertyName} must not contain a fragment.",
                propertyName);
        }

        if (enforceTokenEndpointTransport)
        {
            OidcTokenProvider.ValidateTokenEndpointTransport(uri, propertyName);
        }
    }

    private static string DescribeAuthMode(string? authMode) => authMode switch
    {
        null => "<null>",
        "" => "<empty>",
        _ when string.IsNullOrWhiteSpace(authMode) => "<whitespace>",
        _ => $"'{authMode}'",
    };

    private static string NormalizeBaseUrl(string? baseUrl)
        => (baseUrl ?? string.Empty).Trim().TrimEnd('/');

    [GeneratedRegex("^[a-z0-9-]+$")]
    private static partial Regex ApiSecretKeyNamePattern();

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9.:_-]*$")]
    private static partial Regex ModelNamePattern();

    private sealed record ProviderRegistryEntry(
        string ProviderName,
        int MaxRateLimitPerMinute,
        ImmutableArray<ModelRegistryEntry> Models,
        Func<TenantEmbeddingConfig> CreateDefaultConfig)
    {
        public ModelRegistryEntry? FindModel(string model)
            => Models.FirstOrDefault(entry => string.Equals(entry.ModelName, model, StringComparison.OrdinalIgnoreCase));

        public IEnumerable<string> GetSupportedModelNames()
            => Models.Select(static entry => entry.ModelName);
    }

    private sealed record ModelRegistryEntry(
        string ModelName,
        ImmutableArray<int> AllowedDimensions);
}
