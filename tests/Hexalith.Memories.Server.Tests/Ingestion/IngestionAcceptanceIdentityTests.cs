// <copyright file="IngestionAcceptanceIdentityTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Ingestion;

using System.Security.Claims;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.NaturalLanguage;
using Hexalith.Memories.TestHelpers.Factories;

using Microsoft.Extensions.Options;

using Shouldly;

/// <summary>Direct unit tests for <see cref="IngestionAcceptanceIdentity"/>.</summary>
public sealed class IngestionAcceptanceIdentityTests
{
    private static readonly IngestionWorkflowConfigurationCapture ConfigCapture = new(
        Options.Create(new IngestionSettings()),
        Options.Create(new NaturalLanguageDescriptionOptions()));

    /// <summary>Proves UTF-8 byte-length-prefixed encoding prevents segment-boundary and multi-byte collisions.</summary>
    [Fact]
    public void EncodeLengthPrefixed_PreventsSegmentBoundaryAndMultiByteCollisions()
    {
        string a = IngestionAcceptanceIdentity.EncodeLengthPrefixed("ab", "c");
        string b = IngestionAcceptanceIdentity.EncodeLengthPrefixed("a", "bc");
        string c = IngestionAcceptanceIdentity.EncodeLengthPrefixed("a|b", "c");
        string d = IngestionAcceptanceIdentity.EncodeLengthPrefixed("a", "b|c");

        a.ShouldBe("2:ab|1:c");
        b.ShouldBe("1:a|2:bc");
        a.ShouldNotBe(b);
        c.ShouldNotBe(d);

        // Multi-byte UTF-8 uses UTF-8 byte length (2 bytes for 'é', 4 bytes for '😀'), never UTF-16 char length.
        IngestionAcceptanceIdentity.EncodeLengthPrefixed("caf\u00e9").ShouldBe("5:caf\u00e9");
        IngestionAcceptanceIdentity.EncodeLengthPrefixed("cafe\u0301").ShouldBe("6:cafe\u0301");
        IngestionAcceptanceIdentity.EncodeLengthPrefixed("\U0001F600").ShouldBe("4:\U0001F600");
    }

    /// <summary>Proves whitespace-only tokens normalize to fresh identities with null EventStore idempotency key.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Derive_BlankOrWhitespaceToken_IssuesFreshIdentitiesWithNullIdempotencyKey(string? token)
    {
        (string unit1, string op1, string? key1) = IngestionAcceptanceIdentity.Derive("tenant-a", "case-1", "ingest-file", token, ConfigCapture);
        (string unit2, string op2, string? key2) = IngestionAcceptanceIdentity.Derive("tenant-a", "case-1", "ingest-file", token, ConfigCapture);

        key1.ShouldBeNull();
        key2.ShouldBeNull();
        unit1.ShouldNotBe(unit2);
        op1.ShouldNotBe(op2);
    }

    /// <summary>Proves ResolveActorId honors authenticated claim fallback order, skips blank claims, and hashes unsafe values.</summary>
    [Fact]
    public void ResolveActorId_ChecksAuthentication_SkipsBlankClaims_AndSanitizesUnsafeValues()
    {
        // Null or unauthenticated principal falls back safely.
        IngestionAcceptanceIdentity.ResolveActorId(null).ShouldBe("authenticated-principal");
        ClaimsPrincipal unauthenticated = new(new ClaimsIdentity([new Claim("sub", "spoofed")]));
        IngestionAcceptanceIdentity.ResolveActorId(unauthenticated).ShouldBe("authenticated-principal");

        // Skips empty/whitespace higher-priority claims and picks preferred_username before name/azp/client_id.
        ClaimsPrincipal fallback = new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "   "),
            new Claim("sub", string.Empty),
            new Claim("preferred_username", "alice@example.com"),
            new Claim("client_id", "client-1"),
        ], authenticationType: "Bearer"));
        IngestionAcceptanceIdentity.ResolveActorId(fallback).ShouldBe("alice@example.com");

        // Falls through to client_id when earlier claims are absent/blank.
        ClaimsPrincipal clientOnly = new(new ClaimsIdentity(
        [
            new Claim("azp", " "),
            new Claim("client_id", "svc-memories"),
        ], authenticationType: "Bearer"));
        IngestionAcceptanceIdentity.ResolveActorId(clientOnly).ShouldBe("svc-memories");

        // Exact 200-char principal is preserved (fits BoundWorkloadCommandProof.Scope <= 200).
        string exact200 = new('a', 200);
        ClaimsPrincipal principal200 = new(new ClaimsIdentity([new Claim("sub", exact200)], authenticationType: "Bearer"));
        IngestionAcceptanceIdentity.ResolveActorId(principal200).ShouldBe(exact200);

        // Dangerous characters, >200 chars (201 boundary), control chars, or script patterns hash deterministically to a safe token (81 chars <= 200).
        string[] unsafeSubjects =
        [
            "user<script>alert(1)</script>",
            "user&name",
            "javascript:alert(1)",
            "onclick=evil()",
            "user\ncontrol",
            new string('a', 201),
        ];
        foreach (string unsafeSub in unsafeSubjects)
        {
            ClaimsPrincipal principal = new(new ClaimsIdentity([new Claim("sub", unsafeSub)], authenticationType: "Bearer"));
            string resolved1 = IngestionAcceptanceIdentity.ResolveActorId(principal);
            string resolved2 = IngestionAcceptanceIdentity.ResolveActorId(principal);
            resolved1.ShouldBe(resolved2);
            resolved1.ShouldStartWith("principal-sha256-");
            resolved1.Length.ShouldBe("principal-sha256-".Length + 64);
            resolved1.Length.ShouldBeLessThanOrEqualTo(200);
        }
    }

    /// <summary>Proves ValidateIdempotencyToken enforces the exact 200-char and control-character boundaries.</summary>
    [Fact]
    public void ValidateIdempotencyToken_Enforces200CharAndControlCharacterBoundaries()
    {
        IngestionAcceptanceIdentity.ValidateIdempotencyToken(null).ShouldBeNull();
        IngestionAcceptanceIdentity.ValidateIdempotencyToken(new string('a', 200)).ShouldBeNull();
        IngestionAcceptanceIdentity.ValidateIdempotencyToken(new string('a', 201)).ShouldNotBeNull();
        IngestionAcceptanceIdentity.ValidateIdempotencyToken("tok\tbad").ShouldNotBeNull();
        IngestionAcceptanceIdentity.ValidateIdempotencyToken("tok\u0001bad").ShouldNotBeNull();
    }

    /// <summary>Proves ResolveOperationScope prioritizes RefreshExistingSource over SourceType.Url over File.</summary>
    [Fact]
    public void ResolveOperationScope_HonorsRefreshOverUrlOverFilePrecedence()
    {
        IngestionInput fileInput = IngestionInputFactory.Create();
        IngestionInput urlInput = fileInput with { SourceType = SourceType.Url };
        IngestionInput refreshUrlInput = urlInput with { RefreshExistingSource = true };
        IngestionInput refreshFileInput = fileInput with { RefreshExistingSource = true };

        IngestionAcceptanceIdentity.ResolveOperationScope(fileInput).ShouldBe(IngestionAcceptanceIdentity.OperationIngestFile);
        IngestionAcceptanceIdentity.ResolveOperationScope(urlInput).ShouldBe(IngestionAcceptanceIdentity.OperationIngestUrl);
        IngestionAcceptanceIdentity.ResolveOperationScope(refreshUrlInput).ShouldBe(IngestionAcceptanceIdentity.OperationIngestRefresh);
        IngestionAcceptanceIdentity.ResolveOperationScope(refreshFileInput).ShouldBe(IngestionAcceptanceIdentity.OperationIngestRefresh);
    }

    /// <summary>Proves ComputeMetadataSha256 returns null for empty metadata and deterministic ordinal hashes regardless of insertion order.</summary>
    [Fact]
    public void ComputeMetadataSha256_IsNullForEmptyAndOrderIndependentDeterministicForPopulatedMetadata()
    {
        IngestionAcceptanceIdentity.ComputeMetadataSha256(null).ShouldBeNull();
        IngestionAcceptanceIdentity.ComputeMetadataSha256(new Dictionary<string, MetadataField>(StringComparer.Ordinal)).ShouldBeNull();

        Dictionary<string, MetadataField> metaA = new(StringComparer.Ordinal)
        {
            ["b"] = new MetadataField("val-2", MetadataOrigin.Human, 0.9f),
            ["a"] = new MetadataField("val-1", MetadataOrigin.Ai, 1.0f),
        };
        Dictionary<string, MetadataField> metaB = new(StringComparer.Ordinal)
        {
            ["a"] = new MetadataField("val-1", MetadataOrigin.Ai, 1.0f),
            ["b"] = new MetadataField("val-2", MetadataOrigin.Human, 0.9f),
        };
        Dictionary<string, MetadataField> metaDifferent = new(StringComparer.Ordinal)
        {
            ["a"] = new MetadataField("val-1", MetadataOrigin.Ai, 0.5f),
            ["b"] = new MetadataField("val-2", MetadataOrigin.Human, 0.9f),
        };

        string? hashA = IngestionAcceptanceIdentity.ComputeMetadataSha256(metaA);
        string? hashB = IngestionAcceptanceIdentity.ComputeMetadataSha256(metaB);
        string? hashDifferent = IngestionAcceptanceIdentity.ComputeMetadataSha256(metaDifferent);

        hashA.ShouldNotBeNull();
        hashA.Length.ShouldBe(64);
        hashA.ShouldBe(hashB);
        hashA.ShouldNotBe(hashDifferent);
    }
}
