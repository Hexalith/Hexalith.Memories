namespace Hexalith.Memories.Server.Tests.Hosting;

using System.Net;
using System.Net.Http.Json;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.ServiceDefaults.Authentication;

internal sealed class MemoriesGatewayCapturingHandler : HttpMessageHandler
{
    internal string? Address { get; private set; }
    internal string? AppId { get; private set; }
    internal string? SidecarToken { get; private set; }
    internal string? Authorization { get; private set; }
    internal string? Assertion { get; private set; }

    internal string? Body { get; private set; }
    internal string? CommandProof { get; private set; }
    internal int CallCount { get; private set; }
    internal Func<HttpRequestMessage, HttpResponseMessage?>? CustomResponse { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        CallCount++;
        Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        CommandProof = request.Headers.TryGetValues("X-Hexalith-Bound-Workload-Command-Proof", out IEnumerable<string>? proofs) ? proofs.Single() : null;
        Address = request.RequestUri!.ToString();
        AppId = request.Headers.TryGetValues("dapr-app-id", out IEnumerable<string>? appIds) ? appIds.Single() : null;
        SidecarToken = request.Headers.TryGetValues("dapr-api-token", out IEnumerable<string>? tokens) ? tokens.Single() : null;
        Assertion = request.Headers.TryGetValues(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName, out IEnumerable<string>? assertions) ? assertions.Single() : null;
        Authorization = request.Headers.Authorization?.ToString();

        if (CustomResponse?.Invoke(request) is { } custom)
        {
            return custom;
        }

        if (request.Method == HttpMethod.Get)
        {
            string messageId = request.RequestUri!.Segments[^1].Trim('/');
            string? tenantId = request.RequestUri.AbsolutePath.Contains("/workload/", StringComparison.Ordinal)
                && request.RequestUri.Segments.Length >= 2
                ? request.RequestUri.Segments[^2].Trim('/')
                : null;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new CommandStatusQueryResponse(
                    "correlation",
                    nameof(CommandStatus.Completed),
                    (int)CommandStatus.Completed,
                    MessageId: messageId)
                {
                    TenantId = tenantId,
                    Domain = Hexalith.Memories.EventStore.Domain.MemoriesDomain.MemoryUnits,
                }),
            };
        }

        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(Body!);
        System.Text.Json.JsonElement command = document.RootElement.TryGetProperty("command", out System.Text.Json.JsonElement bound) ? bound : document.RootElement;
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new SubmitCommandResponse("correlation", MessageId: command.GetProperty("messageId").GetString())) };
    }
}
