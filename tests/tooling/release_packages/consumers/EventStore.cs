using Hexalith.Memories.EventStore;

if (new TenantEventRoute("candidate-tenant", "case", "aggregate").CaseId != "case")
{
    throw new InvalidOperationException("The event route did not retain the case.");
}
