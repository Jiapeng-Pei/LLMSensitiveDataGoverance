using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using LLMSensitiveDataGoverance.Core.Exceptions;
using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Services;
using Xunit;

namespace LLMSensitiveDataGoverance.Core.Tests.Services
{
    /// <summary>
    /// Tests actual AES encryption/decryption round-trips now that the key is a valid 32-byte value.
    /// Key in EncryptionService: "DefaultKey12345678901234567890AB" (32 bytes for AES-256).
    /// </summary>
    public class EncryptionRoundTripTests
    {
        private readonly EncryptionService _service;

        public EncryptionRoundTripTests()
        {
            _service = new EncryptionService();
        }

        private static SensitivityLabel CreateEncryptionLabel(
            string id = "enc-test",
            string name = "Test Encrypted",
            LabelPriority priority = LabelPriority.Confidential,
            bool requireEncryption = true) =>
            new SensitivityLabel
            {
                Id = id,
                Name = name,
                Priority = priority,
                Protection = new ProtectionSettings { RequireEncryption = requireEncryption },
                CreatedAt = DateTime.UtcNow.AddDays(-1),
                UpdatedAt = DateTime.UtcNow,
                IsActive = true,
                CustomProperties = new Dictionary<string, string>()
            };

        // --- EncryptAsync with valid key ---

        [Fact]
        public async Task EncryptAsync_WithEncryptionRequired_ReturnsEncryptedFormat()
        {
            var label = CreateEncryptionLabel();
            const string content = "sensitive content";

            var encrypted = await _service.EncryptAsync(content, label);

            Assert.NotNull(encrypted);
            Assert.StartsWith("ENCRYPTED:enc-test:", encrypted);
            Assert.NotEqual(content, encrypted);
        }

        [Fact]
        public async Task EncryptAsync_WithEncryptionRequired_EncryptedPayloadIsBase64()
        {
            var label = CreateEncryptionLabel();
            const string content = "Hello, World!";

            var encrypted = await _service.EncryptAsync(content, label);

            // Format is "ENCRYPTED:{labelId}:{base64}"
            var parts = encrypted.Split(':', 3);
            Assert.Equal(3, parts.Length);
            Assert.Equal("ENCRYPTED", parts[0]);
            Assert.Equal("enc-test", parts[1]);

            // parts[2] should be valid Base64
            var decoded = Convert.FromBase64String(parts[2]);
            Assert.NotEmpty(decoded);
        }

        // --- DecryptAsync round-trip ---

        [Fact]
        public async Task DecryptAsync_ValidEncryptedContent_ReturnsOriginal()
        {
            var label = CreateEncryptionLabel();
            const string original = "This is the original content";

            var encrypted = await _service.EncryptAsync(original, label);
            var decrypted = await _service.DecryptAsync(encrypted, label);

            Assert.Equal(original, decrypted);
        }

        [Fact]
        public async Task EncryptDecryptRoundTrip_SimpleString_RestoresOriginal()
        {
            var label = CreateEncryptionLabel(id: "round-trip-1");
            const string content = "simple test content";

            var encrypted = await _service.EncryptAsync(content, label);
            var decrypted = await _service.DecryptAsync(encrypted, label);

            Assert.Equal(content, decrypted);
        }

        [Fact]
        public async Task EncryptDecryptRoundTrip_LongString_RestoresOriginal()
        {
            var label = CreateEncryptionLabel(id: "round-trip-long");
            var content = new string('A', 1000) + " " + new string('Z', 500);

            var encrypted = await _service.EncryptAsync(content, label);
            var decrypted = await _service.DecryptAsync(encrypted, label);

            Assert.Equal(content, decrypted);
        }

        [Fact]
        public async Task EncryptDecryptRoundTrip_SpecialCharacters_RestoresOriginal()
        {
            var label = CreateEncryptionLabel(id: "round-trip-special");
            const string content = "Special chars: !@#$%^&*()_+[]{}|;':\",./<>?`~";

            var encrypted = await _service.EncryptAsync(content, label);
            var decrypted = await _service.DecryptAsync(encrypted, label);

            Assert.Equal(content, decrypted);
        }

        [Fact]
        public async Task EncryptDecryptRoundTrip_JsonLikeContent_RestoresOriginal()
        {
            var label = CreateEncryptionLabel(id: "round-trip-json");
            const string content = "{\"key\": \"value\", \"number\": 42, \"nested\": {\"a\": true}}";

            var encrypted = await _service.EncryptAsync(content, label);
            var decrypted = await _service.DecryptAsync(encrypted, label);

            Assert.Equal(content, decrypted);
        }

        [Fact]
        public async Task EncryptDecryptRoundTrip_UnicodeContent_RestoresOriginal()
        {
            var label = CreateEncryptionLabel(id: "round-trip-unicode");
            const string content = "Unicode: \u00e9\u00e0\u00fc\u4e2d\u6587\u65e5\u672c\u8a9e\ud83d\ude0a";

            var encrypted = await _service.EncryptAsync(content, label);
            var decrypted = await _service.DecryptAsync(encrypted, label);

            Assert.Equal(content, decrypted);
        }

        [Fact]
        public async Task EncryptDecryptRoundTrip_HighlyConfidentialPriority_RestoresOriginal()
        {
            var label = CreateEncryptionLabel(id: "round-trip-hc", priority: LabelPriority.HighlyConfidential);
            const string content = "Highly confidential data";

            var encrypted = await _service.EncryptAsync(content, label);
            var decrypted = await _service.DecryptAsync(encrypted, label);

            Assert.Equal(content, decrypted);
        }

        [Fact]
        public async Task EncryptDecryptRoundTrip_RestrictedPriority_RestoresOriginal()
        {
            var label = CreateEncryptionLabel(id: "round-trip-restricted", priority: LabelPriority.Restricted);
            const string content = "Top secret restricted content";

            var encrypted = await _service.EncryptAsync(content, label);
            var decrypted = await _service.DecryptAsync(encrypted, label);

            Assert.Equal(content, decrypted);
        }

        // --- DecryptAsync with wrong label ID ---

        [Fact]
        public async Task DecryptAsync_WrongLabelInFormat_ThrowsEncryptionException()
        {
            var encryptLabel = CreateEncryptionLabel(id: "label-encrypt");
            var decryptLabel = CreateEncryptionLabel(id: "label-decrypt-other");
            const string content = "content to encrypt";

            var encrypted = await _service.EncryptAsync(content, encryptLabel);

            // Try to decrypt with a different label — label id mismatch causes EncryptionException
            await Assert.ThrowsAsync<EncryptionException>(
                () => _service.DecryptAsync(encrypted, decryptLabel));
        }

        [Fact]
        public async Task DecryptAsync_ManuallyCorruptedPayload_ThrowsEncryptionException()
        {
            var label = CreateEncryptionLabel(id: "corrupt-test");
            // Provide a syntactically correct format but garbage base64 payload
            const string corrupted = "ENCRYPTED:corrupt-test:dGhpc2lzbm90dmFsaWRlbmNyeXB0ZWRkYXRh";

            await Assert.ThrowsAsync<EncryptionException>(
                () => _service.DecryptAsync(corrupted, label));
        }

        // --- ShouldEncryptAsync ---

        [Fact]
        public async Task ShouldEncryptAsync_EncryptionLabelWithConfidential_ReturnsTrue()
        {
            var label = CreateEncryptionLabel();

            var result = await _service.ShouldEncryptAsync(label);

            Assert.True(result);
        }

        // --- CanDecryptAsync after real encryption ---

        [Fact]
        public async Task CanDecryptAsync_AfterRealEncryption_ReturnsTrue()
        {
            var label = CreateEncryptionLabel(id: "can-decrypt-test");
            const string content = "data to protect";

            var encrypted = await _service.EncryptAsync(content, label);
            var canDecrypt = await _service.CanDecryptAsync(encrypted, label);

            Assert.True(canDecrypt);
        }

        [Fact]
        public async Task CanDecryptAsync_AfterRealEncryption_WrongLabel_ReturnsFalse()
        {
            var encryptLabel = CreateEncryptionLabel(id: "can-check-encrypt");
            var otherLabel = CreateEncryptionLabel(id: "can-check-other");
            const string content = "some content";

            var encrypted = await _service.EncryptAsync(content, encryptLabel);
            var canDecrypt = await _service.CanDecryptAsync(encrypted, otherLabel);

            Assert.False(canDecrypt);
        }
    }
}
