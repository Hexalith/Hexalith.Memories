// <copyright file="WireContractReadValidationFixture.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

using System.Text.Json.Serialization;

/// <summary>Exercises a nominally optional constructor parameter that becomes required when a prior score is absent.</summary>
internal sealed class WireContractReadValidationFixture
{
    /// <summary>Creates a fixture with either a score or explanatory note.</summary>
    /// <param name="score">The historical and optional score.</param>
    /// <param name="note">The newly added note.</param>
    public WireContractReadValidationFixture(double? score = null, string? note = null)
    {
        if (score is null && note is null)
        {
            throw new ArgumentException("A note is required without a score.", nameof(note));
        }

        Score = score;
        Note = note;
    }

    /// <summary>The formerly optional score.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Score { get; init; }

    /// <summary>The nominally optional new field.</summary>
    public string? Note { get; init; }
}
