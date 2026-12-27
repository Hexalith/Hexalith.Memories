// <copyright file="SyntacticSearchBackendStatus.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

/// <summary>Outcome classification returned by an <see cref="ISyntacticSearchAdapter"/> query.</summary>
public enum SyntacticSearchBackendStatus
{
    /// <summary>The backend executed the syntactic query normally.</summary>
    Ok = 0,

    /// <summary>The tenant's syntactic index does not exist.</summary>
    MissingIndex = 1,

    /// <summary>The backend rejected the sanitized query syntax.</summary>
    QuerySyntaxError = 2,
}
