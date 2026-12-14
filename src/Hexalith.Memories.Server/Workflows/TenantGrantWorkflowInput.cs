// <copyright file="TenantGrantWorkflowInput.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Workflows;

using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;

using Microsoft.AspNetCore.DataProtection;

/// <summary>Server-derived authority and immutable amendment for one workflow attempt.</summary>
/// <param name="Command">The decision bound to the workflow instance.</param>
/// <param name="Identity">The authenticated issuer and subject.</param>
/// <param name="Operation">The single lifecycle privilege verified at admission.</param>
/// <param name="AttemptId">A server-issued attempt identifier, distinct from the amendment ID.</param>
internal sealed record TenantGrantWorkflowInput(
    AmendTenantGrantCommand Command,
    OperatorPrincipalIdentity Identity,
    OperatorLifecycleOperation Operation,
    string AttemptId)
{
    private const string Purpose = "Hexalith.Memories.TenantGrantAmendment.Admission.v1";

    /// <summary>Gets the server-issued proof of authenticated PATCH admission.</summary>
    public string? AdmissionProof { get; init; }

    /// <summary>Seals the immutable workflow binding after operator admission.</summary>
    internal TenantGrantWorkflowInput Protect(IDataProtectionProvider provider)
        => this with { AdmissionProof = provider.CreateProtector(Purpose).Protect(InstanceId()) };

    /// <summary>Verifies the protected binding against the runtime-owned workflow identity.</summary>
    internal bool IsAdmitted(IDataProtectionProvider provider, string instanceId)
    {
        if (string.IsNullOrEmpty(AdmissionProof) || !IsBoundTo(instanceId))
        {
            return false;
        }

        try
        {
            return provider.CreateProtector(Purpose).Unprotect(AdmissionProof) == instanceId;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    /// <summary>Binds the runtime-owned instance ID to every input, including the observed membership.</summary>
    internal string InstanceId()
        => "grant-" + Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this with { AdmissionProof = null })));

    /// <summary>Refuses substituted workflow input before touching any tenant state.</summary>
    internal bool IsBoundTo(string instanceId)
        => Operation == OperatorLifecycleOperation.GrantAmendment
            && Command?.IsValid() == true && Identity is not null
            && !string.IsNullOrWhiteSpace(AttemptId)
            && Command.InitiatingIdentityFingerprint == ProvisioningInitiationEvidence.FingerprintIdentity(Identity)
            && InstanceId() == instanceId;

    /// <summary>Revalidates the operator and both lists against a single fresh snapshot.</summary>
    internal async Task<bool> IsAuthorizedAsync(IOperatorIdentityArtifactReader reader, CancellationToken ct)
    {
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> result =
            await reader.GetCurrentAsync(ct).ConfigureAwait(false);
        return result.Value is { } artifact && artifact.Revision >= Command.OperatorArtifactRevision
            && artifact.TryGetHumanOperator(Identity, out HumanOperatorResolution? resolution)
            && resolution is not null && resolution.CanonicalPrincipal == Command.InitiatingPrincipal
            && resolution.AllowsLifecycleOperation(OperatorLifecycleOperation.GrantAmendment)
            && Command.Change.Add.All(artifact.WorkloadsByAppId.ContainsKey)
            && Command.Change.Remove.All(artifact.WorkloadsByAppId.ContainsKey);
    }
}
