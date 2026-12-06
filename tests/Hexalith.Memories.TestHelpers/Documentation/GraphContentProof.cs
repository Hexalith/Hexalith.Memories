// <copyright file="GraphContentProof.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.TestHelpers.Documentation;

using System.Text.RegularExpressions;

/// <summary>Identifies the retained graph-content proof in the integration suite.</summary>
public static class GraphContentProof
{
    private const string ProofClassName = "Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests";
    private const string ProofMethodName = "VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes";

    /// <summary>Gets the complete test selector for the graph-content proof.</summary>
    public static string TestName => $"{ProofClassName}.{ProofMethodName}";

    /// <summary>Gets the short proof citation used in the operator runbooks and verifier responses.</summary>
    public static string Citation => $"{ProofClassName[(ProofClassName.LastIndexOf('.') + 1)..]}.{ProofMethodName}";

    /// <summary>Gets a regex pattern that matches the complete citation as an identifier.</summary>
    public static string CitationPattern => $@"(?<![\w.]){Regex.Escape(Citation)}(?![\w.])";
}
