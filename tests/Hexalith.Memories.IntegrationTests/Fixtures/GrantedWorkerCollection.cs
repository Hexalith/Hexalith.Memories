// <copyright file="GrantedWorkerCollection.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Fixtures;

/// <summary>Isolates worker-owned reservations from topologies without background grants.</summary>
[CollectionDefinition(nameof(GrantedWorkerCollection), DisableParallelization = true)]
public sealed class GrantedWorkerCollection : ICollectionFixture<GrantedWorkerFixture>;
