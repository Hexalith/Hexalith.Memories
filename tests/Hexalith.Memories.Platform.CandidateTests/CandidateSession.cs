namespace Hexalith.Memories.Platform.CandidateTests;

using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

/// <summary>Reads the runner-validated descriptor and its separate owner-only invocation credential.</summary>
internal sealed class CandidateSession : IDisposable
{
    private CandidateSession(string tenant, string isolation, Uri endpoint, string transport, string? bearer)
    {
        Tenant = tenant;
        CaseName = "candidate-" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(isolation)))[..16];
        Http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false })
        {
            BaseAddress = endpoint,
            Timeout = TimeSpan.FromSeconds(10),
            MaxResponseContentBufferSize = 1_048_576,
        };
        Http.DefaultRequestHeaders.Add("dapr-api-token", transport);
        if (bearer is not null)
        {
            Http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }
    }

    internal string Tenant { get; }

    internal string CaseName { get; }

    internal HttpClient Http { get; }

    public void Dispose() => Http.Dispose();

    internal static void Require(bool matches)
    {
        if (!matches)
        {
            throw new InvalidDataException("Candidate binding or response refused.");
        }
    }

    internal static CandidateSession Open(bool authenticated)
    {
        try
        {
            string descriptor = Variable("HEXALITH_TEST_ENVIRONMENT_PATH");
            string credentials = Variable("HEXALITH_TEST_ENDPOINT_CREDENTIALS_PATH");
            Require(Path.IsPathFullyQualified(descriptor) && descriptor == Path.GetFullPath(descriptor)
                && credentials == Path.Combine(Path.GetDirectoryName(descriptor)!, "native-endpoint-credentials.json"));
            JsonElement root = Read(descriptor, false);
            Require(Text(root, "schema") == "hexalith.test-environment.v1"
                && Text(root, "policyId") == "hexalith.platform.candidate-and-attachment-policy.v1");
            JsonElement bindings = root.GetProperty("bindings");
            JsonElement run = bindings.GetProperty("run");
            string id = Text(run, "runId");
            string environment = Text(run, "environmentId");
            Require(Text(run, "role") == "owner" && Text(run, "ownerRunId") == id && id == Variable("HEXALITH_G4_RUN_ID")
                && Text(run, "attemptId") != id && run.GetProperty("attemptSequence").GetInt32() > 0);
            JsonElement env = bindings.GetProperty("environment");
            JsonElement composition = env.GetProperty("composition");
            JsonElement catalog = env.GetProperty("catalog");
            JsonElement isolation = Populated(env, "isolation");
            string tenant = Text(isolation, "syntheticTenantId");
            string data = Text(isolation, "dataIsolationId");
            string hash = Text(composition, "contentIdentity");
            Require(Text(env, "mode") == "package" && Text(composition, "id") == "memories"
                && hash.Length == 71 && hash.StartsWith("sha256:", StringComparison.Ordinal) && hash[7..].All(char.IsAsciiHexDigitLower)
                && Text(catalog, "commit") == "4abb324547789db4f304f0a56fda67b3f90f1866"
                && Text(catalog, "instanceId") == environment + "-catalog" && Text(isolation, "catalogScopeId") == environment + "-catalog"
                && Text(isolation, "resourceScopeId") == environment && data == Variable("HEXALITH_G4_RESOURCE_NAMESPACE")
                && tenant == Variable("HEXALITH_G4_TENANT") && id.Length == 32 && id.All(char.IsAsciiHexDigitLower) && tenant == "a" + id[..19]);
            JsonElement ready = Populated(env, "readiness");
            var resources = env.GetProperty("resources").EnumerateArray().ToDictionary(r => Text(r, "resourceId"), StringComparer.Ordinal);
            var states = ready.GetProperty("resources").EnumerateArray().ToDictionary(r => Text(r, "resourceId"), r => Text(r, "status"), StringComparer.Ordinal);
            Require(Text(ready, "status") == "ready" && states.Count == resources.Count && resources.Keys.All(k => states.GetValueOrDefault(k) == "ready"));
            var tasks = Populated(env, "startupTasks").GetProperty("tasks").EnumerateArray().ToDictionary(t => Text(t, "taskId"), StringComparer.Ordinal);
            Require(tasks["tenants/create-synthetic-tenant"].GetProperty("required").GetBoolean()
                && tasks.Values.All(t => !t.GetProperty("required").GetBoolean() || Text(t, "status") == "passed"));
            JsonElement resource = resources["memories"];
            JsonElement endpoint = resource.GetProperty("endpoints").EnumerateArray().Single(e => Text(e, "name") == "dapr-invocation");
            string address = Text(endpoint, "uri");
            var uri = new Uri(address, UriKind.Absolute);
            Require(Text(resource, "moduleId") == "memories" && Text(endpoint, "protocol") == "http" && uri.Scheme == "http"
                && uri.IsLoopback && uri.Port > 0 && uri.UserInfo.Length == 0 && address == uri.AbsoluteUri
                && uri.Query.Length == 0 && uri.Fragment.Length == 0 && uri.AbsolutePath == "/v1.0/invoke/memories/method/api/v1/");
            JsonElement channel = Read(credentials, true);
            Exact(channel, "schema", "runId", "syntheticTenantId", "dataIsolationId", "endpoints");
            Require(Text(channel, "schema") == "hexalith.test-endpoint-credentials.v1" && Text(channel, "runId") == id
                && Text(channel, "syntheticTenantId") == tenant && Text(channel, "dataIsolationId") == data);
            JsonElement entry = channel.GetProperty("endpoints").EnumerateArray().Single();
            Exact(entry, "resourceId", "moduleId", "endpointName", "uri", "headerName", "value");
            string transport = Text(entry, "value");
            Require(Text(entry, "resourceId") == "memories" && Text(entry, "moduleId") == "memories"
                && Text(entry, "endpointName") == "dapr-invocation" && Text(entry, "uri") == address
                && Text(entry, "headerName") == "dapr-api-token" && transport.Length <= 8192
                && transport.All(c => char.IsAsciiLetterOrDigit(c) || "-._~+/=".Contains(c)));
            string bearer = Variable("HEXALITH_G4_ACCESS_TOKEN");
            ValidateScope(bearer, tenant, Text(run, "attemptId"));
            return new CandidateSession(tenant, data, uri, transport, authenticated ? bearer : null);
        }
        catch (Exception)
        {
            throw new InvalidDataException("Invalid private candidate handoff.");
        }
    }

    // The owner service validates the signature. Refuse to send a broader or foreign bearer.
    private static void ValidateScope(string bearer, string tenant, string attempt)
    {
        string[] parts = bearer.Split('.');
        Require(parts.Length == 3 && parts.All(part => part.Length > 0) && bearer.Length <= 8192);
        string payload = parts[1].Replace('-', '+').Replace('_', '/');
        using var token = JsonDocument.Parse(Convert.FromBase64String(payload.PadRight(((payload.Length + 3) / 4) * 4, '=')));
        JsonElement claims = token.RootElement;
        CheckKeys(claims);
        Exact(claims, "iss", "aud", "sub", "iat", "nbf", "exp", "jti", "tenants", "eventstore:tenant");
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        Require(Text(claims, "iss") == "hexalith-g4-runner" && Text(claims, "aud") == "memories-api"
            && Text(claims, "sub") == "g4-native-tests" && Text(claims, "jti") == attempt
            && Text(claims, "tenants") == tenant && claims.GetProperty("eventstore:tenant").EnumerateArray().Single().GetString() == tenant
            && claims.GetProperty("nbf").GetInt64() <= now && claims.GetProperty("iat").GetInt64() <= now
            && claims.GetProperty("exp").GetInt64() > now);
    }

    private static JsonElement Read(string path, bool secret)
    {
        var file = new FileInfo(path);
        Require(file.LinkTarget is null && file.Length > 0 && file.Length <= (secret ? 65536 : 1048576));
        for (DirectoryInfo? directory = file.Directory; directory is not null; directory = directory.Parent)
        {
            Require(directory.LinkTarget is null);
        }

        using FileStream stream = file.OpenRead();
        Require(stream.CanSeek && stream.Length == file.Length);
        if (secret)
        {
            Require(!OperatingSystem.IsWindows() && File.GetUnixFileMode(stream.SafeFileHandle)
                is UnixFileMode.UserRead or (UnixFileMode.UserRead | UnixFileMode.UserWrite));
        }

        byte[] bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        Require(stream.ReadByte() == -1);
        using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = secret ? 8 : 64 });
        CheckKeys(document.RootElement);
        return document.RootElement.Clone();
    }

    private static void CheckKeys(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            HashSet<string> keys = new(StringComparer.Ordinal);
            foreach (JsonProperty property in element.EnumerateObject())
            {
                Require(keys.Add(property.Name));
                CheckKeys(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                CheckKeys(item);
            }
        }
    }

    private static void Exact(JsonElement element, params string[] keys) =>
        Require(element.EnumerateObject().Count() == keys.Length && keys.All(k => element.TryGetProperty(k, out _)));

    private static JsonElement Populated(JsonElement parent, string name)
    {
        JsonElement element = parent.GetProperty(name);
        Require(Text(element, "state") == "populated");
        return element;
    }

    private static string Text(JsonElement element, string key) =>
        element.GetProperty(key).GetString() is { Length: > 0 } text && text.Trim() == text ? text : throw new InvalidDataException();

    private static string Variable(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } text ? text : throw new InvalidDataException();
}
