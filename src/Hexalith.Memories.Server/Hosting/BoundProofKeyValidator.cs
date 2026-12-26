// <copyright file="BoundProofKeyValidator.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Hosting;

using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;

/// <summary>Validates RSA PKCS#8 bound-proof private keys and compares exported SPKI identities without disclosing secret material.</summary>
internal static class BoundProofKeyValidator
{
    /// <summary>The configuration key holding the bound stream-read PKCS#8 private key.</summary>
    internal const string StreamReadPrivateKeyConfigKey = "Authentication:BoundStreamRead:PrivateKey";

    /// <summary>The environment variable holding the bound stream-read PKCS#8 private key.</summary>
    internal const string StreamReadPrivateKeyEnvVar = "Authentication__BoundStreamRead__PrivateKey";

    /// <summary>The configuration key holding the bound command PKCS#8 private key.</summary>
    internal const string CommandPrivateKeyConfigKey = "EventStore:CommandGateway:BoundCommand:PrivateKeyPkcs8Base64";

    /// <summary>The legacy configuration key holding the bound command PKCS#8 private key.</summary>
    internal const string LegacyCommandPrivateKeyConfigKey = "EventStoreIntegration:CommandGateway:BoundCommand:PrivateKeyPkcs8Base64";

    /// <summary>The maximum permitted length of a base64-encoded PKCS#8 private key.</summary>
    internal const int MaximumEncodedKeyLength = 16384;

    /// <summary>The minimum permitted RSA key size in bits.</summary>
    internal const int MinimumRsaKeySizeBits = 2048;

    /// <summary>Validates a base64-encoded PKCS#8 RSA private key and returns its SPKI public key bytes.</summary>
    /// <param name="rawKey">The configured base64-encoded PKCS#8 private key.</param>
    /// <param name="configKeyName">The configuration key name reported on failure.</param>
    /// <returns>The DER-encoded SubjectPublicKeyInfo (SPKI) bytes matching the validated private key.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the key is malformed, contains trailing bytes, or is smaller than 2048 bits.</exception>
    internal static byte[] ValidatePrivateKey(string rawKey, string configKeyName)
        => TryValidatePrivateKey(rawKey, configKeyName, out byte[]? spki, out string? error)
            ? spki
            : throw new InvalidOperationException(error);

    /// <summary>Validates a base64-encoded PKCS#8 RSA private key without throwing on invalid key material.</summary>
    /// <param name="rawKey">The configured base64-encoded PKCS#8 private key.</param>
    /// <param name="configKeyName">The configuration key name reported on failure.</param>
    /// <param name="spki">When this method returns <see langword="true"/>, receives the DER-encoded SPKI bytes.</param>
    /// <param name="error">When this method returns <see langword="false"/>, receives a secret-safe error naming only the configuration key.</param>
    /// <returns><see langword="true"/> when the key is valid; otherwise, <see langword="false"/>.</returns>
    internal static bool TryValidatePrivateKey(
        string rawKey,
        string configKeyName,
        [NotNullWhen(true)] out byte[]? spki,
        [NotNullWhen(false)] out string? error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(configKeyName);
        spki = null;

        if (string.IsNullOrWhiteSpace(rawKey))
        {
            error = $"Configuration key '{configKeyName}' must contain a base64-encoded PKCS#8 RSA private key.";
            return false;
        }

        if (rawKey.Length > MaximumEncodedKeyLength)
        {
            error = $"Configuration key '{configKeyName}' exceeds the maximum allowed PKCS#8 private key length ({MaximumEncodedKeyLength} characters).";
            return false;
        }

        byte[] keyBytes;
        try
        {
            keyBytes = Convert.FromBase64String(rawKey);
        }
        catch (FormatException)
        {
            error = $"Configuration key '{configKeyName}' must contain valid base64-encoded PKCS#8 RSA private key material.";
            return false;
        }

        try
        {
            if (keyBytes.Length == 0)
            {
                error = $"Configuration key '{configKeyName}' must contain a valid PKCS#8 RSA private key.";
                return false;
            }

            using RSA rsa = RSA.Create();
            rsa.ImportPkcs8PrivateKey(keyBytes, out int bytesRead);
            if (bytesRead != keyBytes.Length)
            {
                error = $"Configuration key '{configKeyName}' contains trailing bytes after the PKCS#8 RSA private key structure.";
                return false;
            }

            if (rsa.KeySize < MinimumRsaKeySizeBits)
            {
                error = $"Configuration key '{configKeyName}' must use an RSA private key of at least {MinimumRsaKeySizeBits} bits.";
                return false;
            }

            spki = rsa.ExportSubjectPublicKeyInfo();
            error = null;
            return true;
        }
        catch (CryptographicException)
        {
            error = $"Configuration key '{configKeyName}' must contain a valid PKCS#8 RSA private key.";
            return false;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keyBytes);
        }
    }

    /// <summary>Compares two DER-encoded SPKI public keys in fixed time.</summary>
    /// <param name="leftSpki">The first SPKI byte span.</param>
    /// <param name="rightSpki">The second SPKI byte span.</param>
    /// <returns><see langword="true"/> when both keys represent the same public key; otherwise, <see langword="false"/>.</returns>
    internal static bool AreSamePublicKey(ReadOnlySpan<byte> leftSpki, ReadOnlySpan<byte> rightSpki)
        => CryptographicOperations.FixedTimeEquals(leftSpki, rightSpki);
}
