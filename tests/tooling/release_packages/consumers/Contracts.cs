using Hexalith.Memories.Contracts.V1;

if (new ConsistencyVerificationRequest("candidate-tenant").TenantId != "candidate-tenant")
{
    throw new InvalidOperationException("The consistency request did not retain the tenant.");
}
