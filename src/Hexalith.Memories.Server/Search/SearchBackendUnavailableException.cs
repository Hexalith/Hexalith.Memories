// <copyright file="SearchBackendUnavailableException.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

/// <summary>
/// Provider-neutral exception raised by a search adapter when its backing store is
/// unavailable (for example, warming up, busy, or out of memory).
/// </summary>
public sealed class SearchBackendUnavailableException : Exception
{
    /// <summary>The index lacks a required field or has an incompatible schema.</summary>
    internal const string IncompatibleSchema = "INDEX_SCHEMA_INCOMPATIBLE";

    /// <summary>The index is still rebuilding.</summary>
    internal const string RebuildInProgress = "INDEX_REBUILD_IN_PROGRESS";

    /// <summary>Initializes a new instance of the <see cref="SearchBackendUnavailableException"/> class.</summary>
    /// <param name="message">The diagnostic message.</param>
    /// <param name="reason">Optional normalized short reason code such as <c>LOADING</c>, <c>BUSY</c>, or <c>OOM</c>.</param>
    /// <param name="innerException">Optional underlying provider exception.</param>
    public SearchBackendUnavailableException(string message, string? reason = null, Exception? innerException = null)
        : base(message, innerException)
    {
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason;
    }

    /// <summary>Gets the optional normalized failure reason.</summary>
    public string? Reason { get; }
}
