// <copyright file="RetryDispatchRefusedException.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.Durable;

/// <summary>Local authorization stopped the retry before any Dapr schedule call.</summary>
internal sealed class RetryDispatchRefusedException() : UnauthorizedAccessException("Retry dispatch refused.");
