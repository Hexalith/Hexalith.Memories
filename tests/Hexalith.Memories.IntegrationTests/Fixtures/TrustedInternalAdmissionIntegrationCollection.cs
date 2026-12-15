// <copyright file="TrustedInternalAdmissionIntegrationCollection.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Fixtures;

/// <summary>Runs the isolated trusted admission topology without parallel test collections.</summary>
[CollectionDefinition(nameof(TrustedInternalAdmissionIntegrationCollection), DisableParallelization = true)]
public sealed class TrustedInternalAdmissionIntegrationCollection;
