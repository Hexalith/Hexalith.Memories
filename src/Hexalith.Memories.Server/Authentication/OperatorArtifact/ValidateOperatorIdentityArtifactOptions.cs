// <copyright file="ValidateOperatorIdentityArtifactOptions.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

using Microsoft.Extensions.Options;

/// <summary>Validates <see cref="OperatorIdentityArtifactOptions"/> at startup.</summary>
public sealed class ValidateOperatorIdentityArtifactOptions : IValidateOptions<OperatorIdentityArtifactOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, OperatorIdentityArtifactOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!IsValidSecretIdentifier(options.SecretStoreName))
        {
            return ValidateOptionsResult.Fail(
                $"{OperatorIdentityArtifactOptions.SectionName}:{nameof(options.SecretStoreName)} must be a non-empty secret store name without leading/trailing whitespace, control characters, or wildcards.");
        }

        if (!IsValidSecretIdentifier(options.ArtifactSecretKey))
        {
            return ValidateOptionsResult.Fail(
                $"{OperatorIdentityArtifactOptions.SectionName}:{nameof(options.ArtifactSecretKey)} must be a non-empty secret key name without leading/trailing whitespace, control characters, or wildcards.");
        }

        if (!IsValidSecretIdentifier(options.WriterIdentitySecretKey))
        {
            return ValidateOptionsResult.Fail(
                $"{OperatorIdentityArtifactOptions.SectionName}:{nameof(options.WriterIdentitySecretKey)} must be a non-empty secret key name without leading/trailing whitespace, control characters, or wildcards.");
        }

        if (string.Equals(options.ArtifactSecretKey, options.WriterIdentitySecretKey, StringComparison.Ordinal))
        {
            return ValidateOptionsResult.Fail(
                $"{OperatorIdentityArtifactOptions.SectionName}:{nameof(options.ArtifactSecretKey)} and {nameof(options.WriterIdentitySecretKey)} must name distinct secret keys.");
        }

        return ValidateOptionsResult.Success;
    }

    private static bool IsValidSecretIdentifier(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        if (value.Length != value.Trim().Length)
        {
            return false;
        }

        foreach (char c in value)
        {
            if (char.IsControl(c) || c == '*')
            {
                return false;
            }
        }

        return true;
    }
}
