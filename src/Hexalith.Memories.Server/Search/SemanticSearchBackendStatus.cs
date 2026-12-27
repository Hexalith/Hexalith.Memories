// <copyright file="SemanticSearchBackendStatus.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

/// <summary>Outcome classification returned by an <see cref="ISemanticSearchAdapter"/> query.</summary>
public enum SemanticSearchBackendStatus
{
    /// <summary>The backend executed the KNN vector query normally.</summary>
    Ok = 0,

    /// <summary>The tenant's semantic vector index does not exist.</summary>
    MissingIndex = 1,

    /// <summary>The backend rejected the sanitized query syntax.</summary>
    QuerySyntaxError = 2,

    /// <summary>The backend rejected the query vector because its dimensions do not match the index.</summary>
    VectorDimensionMismatch = 3,
}
