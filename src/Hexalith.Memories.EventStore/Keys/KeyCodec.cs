// <copyright file="KeyCodec.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Keys;

/// <summary>Immutable V1 component byte encodings and renderings.</summary>
internal enum KeyCodec
{
    /// <summary>Exact issued ASCII.</summary>
    IssuedAscii,

    /// <summary>Class name, NUL and exact ASCII, hashed with SHA-256 and reserved.</summary>
    ReservedSha256Ascii,

    /// <summary>Exact ASCII with hexadecimal byte count and reversible Crockford payload.</summary>
    ReversibleAscii,
}
