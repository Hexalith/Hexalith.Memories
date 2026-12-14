namespace Hexalith.Memories.DomainService;

using Hexalith.EventStore.Client.Attributes;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Results;
using Hexalith.Memories.EventStore.Domain.States;

/// <summary>SDK discovery and replay adapter for the existing pure tenant decisions and folds.</summary>
[EventStoreDomain(MemoriesDomain.Tenants)]
public sealed class MemoriesTenantAggregateAdapter : ScopedMemoriesAggregate<MemoriesTenantAggregateState>
{
    /// <inheritdoc />
    protected override string OwnedDomain => MemoriesDomain.Tenants;

    /// <summary>Admits provisioning only after the EventStore gateway authenticates the initiating operator.</summary>
    public static DomainResult Handle(RegisterTenantCommand command, MemoriesTenantAggregateState? state, CommandEnvelope envelope)
    {
        MemoriesCommandScope.Validate(command, command.TenantId, envelope, state is null || state.TenantId == envelope.TenantId);
        RequireAuthenticatedActor(envelope, command.InitiatingPrincipal);
        return ToSdkResult(MemoriesTenantAggregate.Handle(command, state), explicitRefusal: true);
    }

    /// <summary>Requires the gateway-verified operator and matching tenant stream for grant changes.</summary>
    public static DomainResult Handle(AmendTenantGrantCommand command, MemoriesTenantAggregateState? state, CommandEnvelope envelope)
    {
        MemoriesCommandScope.Validate(command, command.TenantId, envelope, state is null || state.TenantId == envelope.TenantId);
        RequireAuthenticatedActor(envelope, command.InitiatingPrincipal);
        return new TenantGrantDomainResult(MemoriesTenantAggregate.Handle(command, state));
    }

    /// <summary>Delegates tenant lifecycle changes.</summary>
    public static DomainResult Handle(UpdateTenantLifecycleStatusCommand command, MemoriesTenantAggregateState? state, CommandEnvelope envelope)
    {
        MemoriesCommandScope.Validate(command, command.TenantId, envelope, state is null || state.TenantId == envelope.TenantId);
        if (command.InitiatingPrincipal is not null)
        {
            RequireAuthenticatedActor(envelope, command.InitiatingPrincipal);
        }
        else if (command.ExpectedDeletionSourceStatus is not null)
        {
            RequireAuthenticatedActor(envelope, command.DeletionWorkflowInstanceId);
        }

        bool boundLifecycle = command.ProvisioningAttemptId is not null
            || command.InitiatingPrincipal is not null
            || command.ExpectedDeletionSourceStatus is not null;
        return ToSdkResult(MemoriesTenantAggregate.Handle(command, state), explicitRefusal: boundLifecycle);
    }

    private static void RequireAuthenticatedActor(CommandEnvelope envelope, string? principal)
    {
        if (string.IsNullOrWhiteSpace(principal)
            || envelope.UserId != principal
            || envelope.Extensions is not { } extensions
            || !extensions.TryGetValue(EventStoreGatewayVerifiedOrigin.ExtensionKey, out string? origin)
            || string.IsNullOrWhiteSpace(origin)
            || !extensions.TryGetValue(EventStoreGatewayVerifiedOrigin.ActorExtensionKey, out string? verifiedActor)
            || verifiedActor != principal)
        {
            throw new InvalidOperationException("The tenant command does not match the authenticated operator.");
        }
    }

    private static DomainResult ToSdkResult(MemoriesDomainResult result, bool explicitRefusal)
        => result.ProvisioningReceipt is not null || (explicitRefusal && result.IsNoOp)
            ? new TenantProvisioningDomainResult(result.Events, result.ProvisioningReceipt)
            : new DomainResult(result.Events);
}
