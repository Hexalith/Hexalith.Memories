#if MEMORIES_CANDIDATE
namespace Hexalith.Memories.Server.Hosting;

using System.Security.Cryptography;
using System.Text;

using Hexalith.Memories.Server.Authentication.Durable;
using Hexalith.Memories.Server.Cases;
using Hexalith.Memories.Server.Tenants;

/// <summary>Creates one synthetic case through the normal owner command and projection workflow.</summary>
internal sealed class CandidateCaseFixture(IServiceScopeFactory scopes, IConfiguration configuration) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (configuration["Candidate:Tenant"] is not { Length: 20 } tenant || !Hexalith.Memories.Contracts.V1.Identifiers.TenantIdentifierValidator.IsValid(tenant)
            || configuration["Candidate:Isolation"] is not { Length: > 0 } isolation)
        {
            throw new InvalidOperationException("Missing candidate scope.");
        }

        string name = "candidate-" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(isolation)))[..16];
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        limit.CancelAfter(TimeSpan.FromMinutes(10));
        while (true)
        {
            await Task.Delay(TimeSpan.FromSeconds(2), limit.Token).ConfigureAwait(false);
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            TenantStatusGuard guard = scope.ServiceProvider.GetRequiredService<TenantStatusGuard>();
            if (await guard.ValidateTenantActiveAsync(tenant, limit.Token).ConfigureAwait(false) is null)
            {
                var capture = scope.ServiceProvider.GetRequiredService<WorkflowAuthorityCapture>();
                await capture.RequireLocalWorkerAsync(tenant, limit.Token).ConfigureAwait(false);
                CaseService cases = scope.ServiceProvider.GetRequiredService<CaseService>();
                _ = await cases.CreateCaseAsync(new CreateCaseInput(tenant, name, null), limit.Token).ConfigureAwait(false);
                return;
            }
        }
    }
}
#endif
