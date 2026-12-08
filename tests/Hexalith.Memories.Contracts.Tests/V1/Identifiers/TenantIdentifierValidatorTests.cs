// <copyright file="TenantIdentifierValidatorTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1.Identifiers;

using Hexalith.Memories.Contracts.V1.Identifiers;

using Shouldly;

/// <summary>Golden accept/reject unit tests for <see cref="TenantIdentifierValidator"/> (AD-23 Identifier Grammar V1).</summary>
public sealed class TenantIdentifierValidatorTests
{
    private const string AllowedLeadingLetters = "abcdefghjkmnpqrstvwxyz";
    private const string AllowedBodyCharacters = "0123456789abcdefghjkmnpqrstvwxyz";
    private const string ValidBody19 = "0123456789abcdefghj";

    [Fact]
    public void MetadataConstants_MatchAd23IdentifierGrammarV1Specification()
    {
        TenantIdentifierValidator.RequiredLength.ShouldBe(20);
        TenantIdentifierValidator.Pattern.ShouldBe("[abcdefghjkmnpqrstvwxyz][0123456789abcdefghjkmnpqrstvwxyz]{19}");
        TenantIdentifierValidator.ReservedPlatformNames.ShouldBe(
        [
            "memories-platform",
            "memories-tenants",
            "memories-cases",
            "memories-memory-units",
        ]);
        TenantIdentifierValidator.ReservedPlatformPrefixes.ShouldBe(
        [
            "memories-",
            "system-",
            "operator-",
            "dapr-",
            "kube-",
        ]);
    }

    [Theory]
    [InlineData("a0000000000000000000")]
    [InlineData("z9999999999999999999")]
    [InlineData("abcdefghjkmnpqrstvwx")]
    [InlineData("yz0123456789abcdefgh")]
    [InlineData("m5h2n8p4q7r9s3t6v0wx")]
    public void ValidIdentifier_IsAcceptedAndReturnedUnchanged(string tenantId)
    {
        TenantIdentifierValidator.IsValid(tenantId).ShouldBeTrue();

        bool isValid = TenantIdentifierValidator.TryValidate(
            tenantId,
            out TenantIdentifierValidationFailure failure,
            out string? errorMessage);

        isValid.ShouldBeTrue();
        failure.ShouldBe(TenantIdentifierValidationFailure.None);
        errorMessage.ShouldBeNull();

        string validated = TenantIdentifierValidator.Validate(tenantId);
        ReferenceEquals(validated, tenantId).ShouldBeTrue();
    }

    [Fact]
    public void LeadingPosition_AcceptsEveryAllowedCrockfordLetterAndRejectsAllOtherAsciiCharacters()
    {
        AllowedLeadingLetters.Length.ShouldBe(22);

        for (int code = 0; code <= 127; code++)
        {
            char candidate = (char)code;
            string tenantId = candidate + ValidBody19;
            bool shouldBeValid = AllowedLeadingLetters.Contains(candidate, StringComparison.Ordinal);

            bool isValid = TenantIdentifierValidator.TryValidate(
                tenantId,
                out TenantIdentifierValidationFailure failure,
                out string? errorMessage);

            if (shouldBeValid)
            {
                isValid.ShouldBeTrue($"Leading character '{candidate}' (0x{code:X2}) should be accepted.");
                failure.ShouldBe(TenantIdentifierValidationFailure.None);
                errorMessage.ShouldBeNull();
                TenantIdentifierValidator.IsValid(tenantId).ShouldBeTrue();
            }
            else
            {
                isValid.ShouldBeFalse($"Leading character 0x{code:X2} should be rejected.");
                failure.ShouldBe(TenantIdentifierValidationFailure.InvalidLeadingCharacter);
                errorMessage.ShouldNotBeNullOrWhiteSpace();
                TenantIdentifierValidator.IsValid(tenantId).ShouldBeFalse();
            }
        }
    }

    [Fact]
    public void BodyPositions_AcceptEveryAllowedCrockfordCharacterAndRejectAllOtherAsciiCharacters()
    {
        AllowedBodyCharacters.Length.ShouldBe(32);

        foreach (char allowed in AllowedBodyCharacters)
        {
            string allSameBody = "a" + new string(allowed, 19);
            TenantIdentifierValidator.IsValid(allSameBody).ShouldBeTrue($"Body character '{allowed}' should be accepted.");
            ReferenceEquals(TenantIdentifierValidator.Validate(allSameBody), allSameBody).ShouldBeTrue();
        }

        for (int code = 0; code <= 127; code++)
        {
            char candidate = (char)code;
            bool shouldBeValid = AllowedBodyCharacters.Contains(candidate, StringComparison.Ordinal);

            foreach (int position in new[] { 1, 10, 19 })
            {
                char[] chars = ("a" + ValidBody19).ToCharArray();
                chars[position] = candidate;
                string tenantId = new(chars);

                bool isValid = TenantIdentifierValidator.TryValidate(
                    tenantId,
                    out TenantIdentifierValidationFailure failure,
                    out string? errorMessage);

                if (shouldBeValid)
                {
                    isValid.ShouldBeTrue($"Body character '{candidate}' (0x{code:X2}) at position {position} should be accepted.");
                    failure.ShouldBe(TenantIdentifierValidationFailure.None);
                    errorMessage.ShouldBeNull();
                }
                else
                {
                    isValid.ShouldBeFalse($"Body character 0x{code:X2} at position {position} should be rejected.");
                    failure.ShouldBe(TenantIdentifierValidationFailure.InvalidCharacter);
                    errorMessage.ShouldNotBeNullOrWhiteSpace();
                }
            }
        }
    }

    [Fact]
    public void NullInput_ReturnsNullOrEmptyAndValidateThrowsArgumentNullException()
    {
        TenantIdentifierValidator.IsValid(null).ShouldBeFalse();

        bool isValid = TenantIdentifierValidator.TryValidate(
            null,
            out TenantIdentifierValidationFailure failure,
            out string? errorMessage);

        isValid.ShouldBeFalse();
        failure.ShouldBe(TenantIdentifierValidationFailure.NullOrEmpty);
        errorMessage.ShouldNotBeNullOrWhiteSpace();

        ArgumentNullException exception = Should.Throw<ArgumentNullException>(() => TenantIdentifierValidator.Validate(null!));
        exception.ParamName.ShouldBe("tenantId");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    [InlineData("\r\n")]
    [InlineData("                    ")]
    public void EmptyOrWhitespaceOnly_ReturnsNullOrEmptyAndValidateThrowsArgumentException(string tenantId)
    {
        TenantIdentifierValidator.IsValid(tenantId).ShouldBeFalse();

        bool isValid = TenantIdentifierValidator.TryValidate(
            tenantId,
            out TenantIdentifierValidationFailure failure,
            out string? errorMessage);

        isValid.ShouldBeFalse();
        failure.ShouldBe(TenantIdentifierValidationFailure.NullOrEmpty);
        errorMessage.ShouldNotBeNullOrWhiteSpace();

        ArgumentException exception = Should.Throw<ArgumentException>(() => TenantIdentifierValidator.Validate(tenantId));
        exception.ShouldNotBeOfType<ArgumentNullException>();
        exception.ParamName.ShouldBe("tenantId");
    }

    [Theory]
    [InlineData("memories-platform")]
    [InlineData("memories-tenants")]
    [InlineData("memories-cases")]
    [InlineData("memories-memory-units")]
    public void ReservedPlatformNames_AreRejectedWithReservedPlatformName(string tenantId)
    {
        AssertRejectedWithoutReflection(tenantId, TenantIdentifierValidationFailure.ReservedPlatformName);
    }

    [Theory]
    [InlineData("memories-foo")]
    [InlineData("system-1")]
    [InlineData("operator-admin")]
    [InlineData("dapr-sidecar")]
    [InlineData("kube-public")]
    [InlineData("memories-0123456789a")]
    [InlineData("system-0123456789abc")]
    [InlineData("operator-0123456789a")]
    [InlineData("dapr-0123456789abcde")]
    [InlineData("kube-0123456789abcde")]
    public void ReservedPlatformPrefixes_AreRejectedWithReservedPlatformPrefix(string tenantId)
    {
        AssertRejectedWithoutReflection(tenantId, TenantIdentifierValidationFailure.ReservedPlatformPrefix);
    }

    [Theory]
    [InlineData("A0123456789abcdefghj", TenantIdentifierValidationFailure.InvalidLeadingCharacter)]
    [InlineData("a0123456789Abcdefghj", TenantIdentifierValidationFailure.InvalidCharacter)]
    [InlineData("a0123456789abcdefghJ", TenantIdentifierValidationFailure.InvalidCharacter)]
    [InlineData("ABCDEFGHJKMNPQRSTVWX", TenantIdentifierValidationFailure.InvalidLeadingCharacter)]
    [InlineData("MEMORIES-PLATFORM", TenantIdentifierValidationFailure.InvalidLength)]
    [InlineData("Memories-Platform", TenantIdentifierValidationFailure.InvalidLength)]
    [InlineData("System-0123456789abc", TenantIdentifierValidationFailure.InvalidLeadingCharacter)]
    [InlineData("DAPR-0123456789abcde", TenantIdentifierValidationFailure.InvalidLeadingCharacter)]
    [InlineData("Kube-Public", TenantIdentifierValidationFailure.InvalidLength)]
    public void MixedCaseAndUppercaseInputs_AreRejectedWithoutCaseFolding(
        string tenantId,
        TenantIdentifierValidationFailure expectedFailure)
    {
        AssertRejectedWithoutReflection(tenantId, expectedFailure);
    }

    [Theory]
    [InlineData("acme-corp", TenantIdentifierValidationFailure.InvalidLength)]
    [InlineData("tenant-a", TenantIdentifierValidationFailure.InvalidLength)]
    [InlineData("tenant_0123456789abc", TenantIdentifierValidationFailure.InvalidCharacter)]
    [InlineData("a0123456789:bcdefghj", TenantIdentifierValidationFailure.InvalidCharacter)]
    [InlineData("a0123456789-bcdefghj", TenantIdentifierValidationFailure.InvalidCharacter)]
    [InlineData("a0123456789.bcdefghj", TenantIdentifierValidationFailure.InvalidCharacter)]
    [InlineData("a0123456789/bcdefghj", TenantIdentifierValidationFailure.InvalidCharacter)]
    public void DescriptiveNamesAndDelimiters_AreRejectedWithoutFolding(
        string tenantId,
        TenantIdentifierValidationFailure expectedFailure)
    {
        AssertRejectedWithoutReflection(tenantId, expectedFailure);
    }

    [Theory]
    [InlineData("a", TenantIdentifierValidationFailure.InvalidLength)]
    [InlineData("a0123456789abcdefgh", TenantIdentifierValidationFailure.InvalidLength)]
    [InlineData("a0123456789abcdefghjk", TenantIdentifierValidationFailure.InvalidLength)]
    [InlineData(" a0123456789abcdefghj", TenantIdentifierValidationFailure.InvalidLength)]
    [InlineData("a0123456789abcdefghj ", TenantIdentifierValidationFailure.InvalidLength)]
    [InlineData(" a0123456789abcdefghj ", TenantIdentifierValidationFailure.InvalidLength)]
    [InlineData("a0123456789abcdefghj\n", TenantIdentifierValidationFailure.InvalidLength)]
    [InlineData("a0123456789abcdefghj\r\n", TenantIdentifierValidationFailure.InvalidLength)]
    [InlineData("\na0123456789abcdefghj", TenantIdentifierValidationFailure.InvalidLength)]
    [InlineData(" a0123456789abcdefgh", TenantIdentifierValidationFailure.InvalidLeadingCharacter)]
    [InlineData("a0123456789abcdefgh\n", TenantIdentifierValidationFailure.InvalidCharacter)]
    public void WrongLengthAndWhitespaceOrNewlinePadding_AreRejectedWithoutTrimmingOrDollarBypass(
        string tenantId,
        TenantIdentifierValidationFailure expectedFailure)
    {
        AssertRejectedWithoutReflection(tenantId, expectedFailure);
    }

    [Theory]
    [InlineData("0abcdefghjkmnpqrstvw", TenantIdentifierValidationFailure.InvalidLeadingCharacter)]
    [InlineData("9abcdefghjkmnpqrstvw", TenantIdentifierValidationFailure.InvalidLeadingCharacter)]
    [InlineData("i0123456789abcdefghj", TenantIdentifierValidationFailure.InvalidLeadingCharacter)]
    [InlineData("l0123456789abcdefghj", TenantIdentifierValidationFailure.InvalidLeadingCharacter)]
    [InlineData("o0123456789abcdefghj", TenantIdentifierValidationFailure.InvalidLeadingCharacter)]
    [InlineData("u0123456789abcdefghj", TenantIdentifierValidationFailure.InvalidLeadingCharacter)]
    [InlineData("a0123456789abcdefghi", TenantIdentifierValidationFailure.InvalidCharacter)]
    [InlineData("a0123456789abcdefghl", TenantIdentifierValidationFailure.InvalidCharacter)]
    [InlineData("a0123456789abcdefgho", TenantIdentifierValidationFailure.InvalidCharacter)]
    [InlineData("a0123456789abcdefghu", TenantIdentifierValidationFailure.InvalidCharacter)]
    public void LeadingDigitsAndExcludedCrockfordLetters_AreRejected(
        string tenantId,
        TenantIdentifierValidationFailure expectedFailure)
    {
        AssertRejectedWithoutReflection(tenantId, expectedFailure);
    }

    [Theory]
    [InlineData("\u04300123456789abcdefghj", TenantIdentifierValidationFailure.InvalidLeadingCharacter)]
    [InlineData("a0123456789\u0430bcdefghj", TenantIdentifierValidationFailure.InvalidCharacter)]
    [InlineData("\uFF410123456789abcdefghj", TenantIdentifierValidationFailure.InvalidLeadingCharacter)]
    [InlineData("a0123456789\uFF41bcdefghj", TenantIdentifierValidationFailure.InvalidCharacter)]
    [InlineData("a\u0660123456789abcdefghj", TenantIdentifierValidationFailure.InvalidCharacter)]
    [InlineData("a0123456789abcdefghj\u200B", TenantIdentifierValidationFailure.InvalidLength)]
    [InlineData("a0123456789\u200Bbcdefghj", TenantIdentifierValidationFailure.InvalidCharacter)]
    [InlineData("a0123456789abcdefgh\u0301j", TenantIdentifierValidationFailure.InvalidLength)]
    [InlineData("a0123456789abcdef\u0301gh", TenantIdentifierValidationFailure.InvalidCharacter)]
    [InlineData("a0123456789\u00E9bcdefghj", TenantIdentifierValidationFailure.InvalidCharacter)]
    public void NonAsciiLookalikesAndCombiningMarks_AreRejectedWithoutUnicodeNormalization(
        string tenantId,
        TenantIdentifierValidationFailure expectedFailure)
    {
        AssertRejectedWithoutReflection(tenantId, expectedFailure);
    }

    [Theory]
    [InlineData("memories-secretmarker")]
    [InlineData("secretmarker-short")]
    [InlineData("0secretmarker1234567")]
    [InlineData("a0secretmarker_12345")]
    public void ErrorMessages_NeverReflectUntrustedCallerInput(string untrustedInput)
    {
        bool isValid = TenantIdentifierValidator.TryValidate(
            untrustedInput,
            out TenantIdentifierValidationFailure failure,
            out string? errorMessage);

        isValid.ShouldBeFalse();
        failure.ShouldNotBe(TenantIdentifierValidationFailure.None);
        errorMessage.ShouldNotBeNullOrWhiteSpace();
        errorMessage.ShouldNotContain("secretmarker", Case.Insensitive);
        errorMessage.ShouldNotContain(untrustedInput, Case.Insensitive);

        ArgumentException exception = Should.Throw<ArgumentException>(() => TenantIdentifierValidator.Validate(untrustedInput));
        exception.ParamName.ShouldBe("tenantId");
        exception.Message.ShouldNotContain("secretmarker", Case.Insensitive);
        exception.Message.ShouldNotContain(untrustedInput, Case.Insensitive);
    }

    private static void AssertRejectedWithoutReflection(
        string tenantId,
        TenantIdentifierValidationFailure expectedFailure)
    {
        TenantIdentifierValidator.IsValid(tenantId).ShouldBeFalse();

        bool isValid = TenantIdentifierValidator.TryValidate(
            tenantId,
            out TenantIdentifierValidationFailure failure,
            out string? errorMessage);

        isValid.ShouldBeFalse();
        failure.ShouldBe(expectedFailure);
        errorMessage.ShouldNotBeNullOrWhiteSpace();
        if (tenantId.Length >= 4)
        {
            errorMessage.ShouldNotContain(tenantId, Case.Sensitive);
        }

        ArgumentException exception = Should.Throw<ArgumentException>(() => TenantIdentifierValidator.Validate(tenantId));
        exception.ShouldNotBeOfType<ArgumentNullException>();
        exception.ParamName.ShouldBe("tenantId");
        if (tenantId.Length >= 4)
        {
            exception.Message.ShouldNotContain(tenantId, Case.Sensitive);
        }
    }

    [Fact]
    public void IdenticalFailureCategories_ProduceIdenticalStaticErrorMessagesAcrossDistinctInputs()
    {
        TenantIdentifierValidator.TryValidate("a", out _, out string? lengthErrorA).ShouldBeFalse();
        TenantIdentifierValidator.TryValidate("z99999999999999999999", out _, out string? lengthErrorB).ShouldBeFalse();
        lengthErrorA.ShouldBe(lengthErrorB);

        TenantIdentifierValidator.TryValidate("memories-platform", out _, out string? reservedNameErrorA).ShouldBeFalse();
        TenantIdentifierValidator.TryValidate("memories-tenants", out _, out string? reservedNameErrorB).ShouldBeFalse();
        reservedNameErrorA.ShouldBe(reservedNameErrorB);

        TenantIdentifierValidator.TryValidate("system-foo", out _, out string? reservedPrefixErrorA).ShouldBeFalse();
        TenantIdentifierValidator.TryValidate("kube-bar", out _, out string? reservedPrefixErrorB).ShouldBeFalse();
        reservedPrefixErrorA.ShouldBe(reservedPrefixErrorB);

        TenantIdentifierValidator.TryValidate("0abcdefghjkmnpqrstvw", out _, out string? leadingErrorA).ShouldBeFalse();
        TenantIdentifierValidator.TryValidate("A0123456789abcdefghj", out _, out string? leadingErrorB).ShouldBeFalse();
        leadingErrorA.ShouldBe(leadingErrorB);

        TenantIdentifierValidator.TryValidate("a0123456789abcdefghi", out _, out string? bodyErrorA).ShouldBeFalse();
        TenantIdentifierValidator.TryValidate("a0123456789-bcdefghj", out _, out string? bodyErrorB).ShouldBeFalse();
        bodyErrorA.ShouldBe(bodyErrorB);
    }
}
