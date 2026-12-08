// <copyright file="ValidateOperatorIdentityArtifactOptions.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

using Microsoft.Extensions.Options;

/// <summary>Validates <see cref="OperatorIdentityArtifactOptions"/> at startup and service construction.</summary>
public sealed class ValidateOperatorIdentityArtifactOptions : IValidateOptions<OperatorIdentityArtifactOptions>
{
    /// <summary>Maximum permitted character length for secret store and secret key identifiers.</summary>
    public const int MaxSecretIdentifierLength = 256;

    private static readonly ValidateOperatorIdentityArtifactOptions SharedInstance = new();

    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, OperatorIdentityArtifactOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!IsValidSecretIdentifier(options.SecretStoreName))
        {
            return ValidateOptionsResult.Fail(
                $"{OperatorIdentityArtifactOptions.SectionName}:{nameof(options.SecretStoreName)} must be a bounded, non-empty secret store name without whitespace, path separators, traversal sequences, invisible/control characters, or wildcards.");
        }

        if (!IsValidSecretIdentifier(options.ArtifactSecretKey))
        {
            return ValidateOptionsResult.Fail(
                $"{OperatorIdentityArtifactOptions.SectionName}:{nameof(options.ArtifactSecretKey)} must be a bounded, non-empty secret key name without whitespace, path separators, traversal sequences, invisible/control characters, or wildcards.");
        }

        if (!IsValidSecretIdentifier(options.WriterIdentitySecretKey))
        {
            return ValidateOptionsResult.Fail(
                $"{OperatorIdentityArtifactOptions.SectionName}:{nameof(options.WriterIdentitySecretKey)} must be a bounded, non-empty secret key name without whitespace, path separators, traversal sequences, invisible/control characters, or wildcards.");
        }

        if (string.Equals(options.ArtifactSecretKey, options.WriterIdentitySecretKey, StringComparison.OrdinalIgnoreCase))
        {
            return ValidateOptionsResult.Fail(
                $"{OperatorIdentityArtifactOptions.SectionName}:{nameof(options.ArtifactSecretKey)} and {nameof(options.WriterIdentitySecretKey)} must name distinct secret keys (case-insensitive).");
        }

        return ValidateOptionsResult.Success;
    }

    /// <summary>Validates <paramref name="options"/> and throws <see cref="OptionsValidationException"/> on failure.</summary>
    /// <param name="options">The options instance to validate.</param>
    internal static void ValidateOrThrow(OperatorIdentityArtifactOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ValidateOptionsResult result = SharedInstance.Validate(Options.DefaultName, options);
        if (result.Failed)
        {
            throw new OptionsValidationException(
                Options.DefaultName,
                typeof(OperatorIdentityArtifactOptions),
                result.Failures ?? [result.FailureMessage ?? "Operator identity artifact options validation failed."]);
        }
    }

    private static bool IsValidSecretIdentifier(string? value)
    {
        if (!OperatorIdentityArtifactValidator.IsValidStrictIdentifier(value, MaxSecretIdentifierLength))
        {
            return false;
        }

        string nonNull = value!;
        if (nonNull.Contains('*', StringComparison.Ordinal)
            || nonNull.Contains('/', StringComparison.Ordinal)
            || nonNull.Contains('\\', StringComparison.Ordinal)
            || nonNull.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        return true;
    }
}
