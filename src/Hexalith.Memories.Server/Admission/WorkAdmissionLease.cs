// <copyright file="WorkAdmissionLease.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

/// <summary>Releases only the request's own work admission reservation.</summary>
internal sealed class WorkAdmissionLease(Func<Task> release) : IAsyncDisposable
{
    private readonly Lazy<Task> _release = new(release);

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => new(_release.Value);
}
