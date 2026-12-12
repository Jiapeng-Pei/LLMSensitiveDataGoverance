using System.Security.Cryptography;
using LLMSensitiveDataGoverance.Core.Services;
using Xunit;

namespace Governance.Tests;

public sealed class EncryptionServiceTests
{
    public static IEnumerable<object[]> UpstreamRoundtripInputs()
    {
        yield return ["simple test content"];
        yield return [new string('A', 1000) + " " + new string('Z', 500)];
        yield return ["Special chars: !@#$%^&*()_+[]{}|;':\",./<>?`~"];
        yield return ["{\"key\": \"value\", \"number\": 42, \"nested\": {\"a\": true}}"];
        yield return ["Unicode: \u00e9\u00e0\u00fc\u4e2d\u6587\u65e5\u672c\u8a9e\ud83d\ude0a"];
    }

    [Theory]
    [MemberData(nameof(UpstreamRoundtripInputs))]
    public void Upstream_roundtrip_content_coverage_is_preserved_with_authenticated_encryption(string content)
    {
        using var encryption = new EncryptionService(RandomNumberGenerator.GetBytes(32));

        Assert.Equal(content, encryption.Decrypt(encryption.Encrypt(content, "confidential"), "confidential"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(16)]
    [InlineData(31)]
    [InlineData(33)]
    public void Encryption_requires_host_supplied_256_bit_key(int size)
    {
        Assert.Throws<ArgumentException>(() => new EncryptionService(new byte[size]));
    }

    [Fact]
    public void Roundtrip_uses_independent_random_nonces_and_copies_host_key()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        using var encryption = new EncryptionService(key);
        const string content = "Synthetic secret \u79d8\u5bc6 and alice@example.com.";
        var first = encryption.Encrypt(content, "confidential");
        var second = encryption.Encrypt(content, "confidential");
        Array.Clear(key);

        Assert.NotEqual(first.Split('.')[1], second.Split('.')[1]);
        Assert.Equal(content, encryption.Decrypt(first, "confidential"));
        Assert.Equal(content, encryption.Decrypt(second, "confidential"));
        Assert.DoesNotContain("alice@example.com", first, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Tampering_with_nonce_tag_or_ciphertext_is_rejected(int part)
    {
        using var encryption = new EncryptionService(RandomNumberGenerator.GetBytes(32));
        var parts = encryption.Encrypt("Synthetic secret.", "confidential").Split('.');
        var bytes = Convert.FromBase64String(parts[part]);
        bytes[0] ^= 1;
        parts[part] = Convert.ToBase64String(bytes);

        Assert.ThrowsAny<CryptographicException>(() => encryption.Decrypt(string.Join('.', parts), "confidential"));
    }

    [Fact]
    public void Envelope_is_bound_to_label_and_host_key_and_does_not_support_old_formats()
    {
        using var encryption = new EncryptionService(RandomNumberGenerator.GetBytes(32));
        using var otherHost = new EncryptionService(RandomNumberGenerator.GetBytes(32));
        var envelope = encryption.Encrypt("Synthetic secret.", "confidential");

        Assert.ThrowsAny<CryptographicException>(() => encryption.Decrypt(envelope, "public"));
        Assert.ThrowsAny<CryptographicException>(() => otherHost.Decrypt(envelope, "confidential"));
        Assert.Throws<CryptographicException>(() => encryption.Decrypt("v1.invalid", "confidential"));
    }
}
