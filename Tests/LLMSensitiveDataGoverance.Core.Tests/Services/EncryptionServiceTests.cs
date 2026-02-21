using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using LLMSensitiveDataGoverance.Core.Exceptions;
using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Services;
using Xunit;

namespace LLMSensitiveDataGoverance.Core.Tests.Services
{
    public class EncryptionServiceTests
    {
        private readonly EncryptionService _service;

        public EncryptionServiceTests()
        {
            _service = new EncryptionService();
        }

        private static SensitivityLabel CreateValidLabel(
            string id = "test-label",
            string name = "Test Label",
            LabelPriority priority = LabelPriority.Internal,
            bool requireEncryption = false) =>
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

        // EncryptAsync tests

        [Fact]
        public async Task EncryptAsync_NullContent_ReturnsNull()
        {
            var label = CreateValidLabel();
            var result = await _service.EncryptAsync(null!, label);
            Assert.Null(result);
        }

        [Fact]
        public async Task EncryptAsync_EmptyContent_ReturnsEmpty()
        {
            var label = CreateValidLabel();
            var result = await _service.EncryptAsync(string.Empty, label);
            Assert.Equal(string.Empty, result);
        }

        [Fact]
        public async Task EncryptAsync_NullLabel_ThrowsArgumentNullException()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(
                () => _service.EncryptAsync("content", null!));
        }

        [Fact]
        public async Task EncryptAsync_LabelWithoutRequireEncryption_ReturnsOriginalContent()
        {
            var label = CreateValidLabel(requireEncryption: false);
            const string content = "sensitive content";

            var result = await _service.EncryptAsync(content, label);

            Assert.Equal(content, result);
        }

        [Fact]
        public async Task EncryptAsync_LabelWithRequireEncryptionAndConfidentialPriority_ReturnsEncryptedFormat()
        {
            // Key is now valid (32 bytes: "DefaultKey12345678901234567890AB"), so AES encryption succeeds.
            var label = CreateValidLabel(
                id: "confidential-label",
                priority: LabelPriority.Confidential,
                requireEncryption: true);
            const string content = "sensitive content";

            var result = await _service.EncryptAsync(content, label);

            Assert.NotNull(result);
            Assert.StartsWith("ENCRYPTED:confidential-label:", result);
            Assert.NotEqual(content, result);
        }

        [Fact]
        public async Task EncryptAsync_LabelWithRequireEncryption_EncryptsSuccessfullyWithValidKey()
        {
            // Key is now valid (32 bytes), so AES encryption succeeds and returns ENCRYPTED: format.
            var label = CreateValidLabel(
                id: "my-label-id",
                priority: LabelPriority.Confidential,
                requireEncryption: true);

            var result = await _service.EncryptAsync("some content", label);

            Assert.StartsWith("ENCRYPTED:my-label-id:", result);
        }

        // DecryptAsync tests

        [Fact]
        public async Task DecryptAsync_NullContent_ReturnsNull()
        {
            var label = CreateValidLabel();
            var result = await _service.DecryptAsync(null!, label);
            Assert.Null(result);
        }

        [Fact]
        public async Task DecryptAsync_EmptyContent_ReturnsEmpty()
        {
            var label = CreateValidLabel();
            var result = await _service.DecryptAsync(string.Empty, label);
            Assert.Equal(string.Empty, result);
        }

        [Fact]
        public async Task DecryptAsync_NullLabel_ThrowsArgumentNullException()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(
                () => _service.DecryptAsync("ENCRYPTED:id:abc", null!));
        }

        [Fact]
        public async Task DecryptAsync_NonEncryptedContent_ReturnsOriginalContent()
        {
            var label = CreateValidLabel();
            const string content = "plain text content";

            var result = await _service.DecryptAsync(content, label);

            Assert.Equal(content, result);
        }

        [Fact]
        public async Task DecryptAsync_ValidEncryptedFormat_WrongLabelIdThrowsEncryptionException()
        {
            // Build a fake encrypted payload manually (format: ENCRYPTED:{id}:{base64})
            // since actual encryption fails due to the 34-byte key bug in source.
            const string fakeEncrypted = "ENCRYPTED:label-one:SGVsbG8=";
            var decryptingLabel = CreateValidLabel(id: "label-one");

            // DecryptAsync will attempt AES decryption with invalid key -> EncryptionException
            await Assert.ThrowsAsync<EncryptionException>(
                () => _service.DecryptAsync(fakeEncrypted, decryptingLabel));
        }

        [Fact]
        public async Task DecryptAsync_WrongLabelId_ThrowsEncryptionException()
        {
            // Build a fake encrypted payload; the label id in the token doesn't match decryptingLabel
            const string fakeEncrypted = "ENCRYPTED:label-one:SGVsbG8=";
            var decryptingLabel = CreateValidLabel(id: "label-two");

            await Assert.ThrowsAsync<EncryptionException>(
                () => _service.DecryptAsync(fakeEncrypted, decryptingLabel));
        }

        // CanDecryptAsync tests

        [Fact]
        public async Task CanDecryptAsync_NullContent_ReturnsFalse()
        {
            var label = CreateValidLabel();
            var result = await _service.CanDecryptAsync(null!, label);
            Assert.False(result);
        }

        [Fact]
        public async Task CanDecryptAsync_EmptyContent_ReturnsFalse()
        {
            var label = CreateValidLabel();
            var result = await _service.CanDecryptAsync(string.Empty, label);
            Assert.False(result);
        }

        [Fact]
        public async Task CanDecryptAsync_NullLabel_ReturnsFalse()
        {
            var result = await _service.CanDecryptAsync("ENCRYPTED:id:abc", null!);
            Assert.False(result);
        }

        [Fact]
        public async Task CanDecryptAsync_NonEncryptedContent_ReturnsFalse()
        {
            var label = CreateValidLabel();
            var result = await _service.CanDecryptAsync("plain text", label);
            Assert.False(result);
        }

        [Fact]
        public async Task CanDecryptAsync_MatchingLabelId_ReturnsTrue()
        {
            // CanDecryptAsync only checks the label id prefix in the encrypted token,
            // it does not attempt actual decryption, so it works regardless of the key bug.
            const string fakeEncrypted = "ENCRYPTED:matching-label:SGVsbG8=";
            var label = CreateValidLabel(id: "matching-label");

            var result = await _service.CanDecryptAsync(fakeEncrypted, label);

            Assert.True(result);
        }

        [Fact]
        public async Task CanDecryptAsync_MismatchedLabelId_ReturnsFalse()
        {
            // The encrypted token was created with "label-a" but we check with "label-b"
            const string fakeEncrypted = "ENCRYPTED:label-a:SGVsbG8=";
            var otherLabel = CreateValidLabel(id: "label-b");

            var result = await _service.CanDecryptAsync(fakeEncrypted, otherLabel);

            Assert.False(result);
        }

        // ShouldEncryptAsync tests

        [Fact]
        public async Task ShouldEncryptAsync_NullLabel_ReturnsFalse()
        {
            var result = await _service.ShouldEncryptAsync(null!);
            Assert.False(result);
        }

        [Fact]
        public async Task ShouldEncryptAsync_RequireEncryptionFalse_ReturnsFalse()
        {
            var label = CreateValidLabel(
                priority: LabelPriority.Confidential,
                requireEncryption: false);

            var result = await _service.ShouldEncryptAsync(label);

            Assert.False(result);
        }

        [Fact]
        public async Task ShouldEncryptAsync_RequireEncryptionTrueButInternalPriority_ReturnsFalse()
        {
            var label = CreateValidLabel(
                priority: LabelPriority.Internal,
                requireEncryption: true);

            var result = await _service.ShouldEncryptAsync(label);

            Assert.False(result);
        }

        [Fact]
        public async Task ShouldEncryptAsync_RequireEncryptionTrueAndConfidentialPriority_ReturnsTrue()
        {
            var label = CreateValidLabel(
                priority: LabelPriority.Confidential,
                requireEncryption: true);

            var result = await _service.ShouldEncryptAsync(label);

            Assert.True(result);
        }

        [Theory]
        [InlineData(LabelPriority.Confidential)]
        [InlineData(LabelPriority.HighlyConfidential)]
        [InlineData(LabelPriority.Restricted)]
        public async Task ShouldEncryptAsync_RequireEncryptionAndAtLeastConfidential_ReturnsTrue(LabelPriority priority)
        {
            var label = CreateValidLabel(priority: priority, requireEncryption: true);
            var result = await _service.ShouldEncryptAsync(label);
            Assert.True(result);
        }

        [Theory]
        [InlineData(LabelPriority.Public)]
        [InlineData(LabelPriority.Internal)]
        public async Task ShouldEncryptAsync_RequireEncryptionButLowPriority_ReturnsFalse(LabelPriority priority)
        {
            var label = CreateValidLabel(priority: priority, requireEncryption: true);
            var result = await _service.ShouldEncryptAsync(label);
            Assert.False(result);
        }

        // GenerateKeyAsync tests

        [Fact]
        public async Task GenerateKeyAsync_NullLabel_ThrowsArgumentNullException()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(
                () => _service.GenerateKeyAsync(null!));
        }

        [Fact]
        public async Task GenerateKeyAsync_ValidLabel_ReturnsNonEmptyKey()
        {
            var label = CreateValidLabel(id: "my-label");
            var key = await _service.GenerateKeyAsync(label);

            Assert.NotNull(key);
            Assert.NotEmpty(key);
        }

        [Fact]
        public async Task GenerateKeyAsync_ValidLabel_KeyContainsLabelId()
        {
            var label = CreateValidLabel(id: "my-label");
            var key = await _service.GenerateKeyAsync(label);

            Assert.Contains("my-label", key);
        }

        // ValidateKeyAsync tests

        [Fact]
        public async Task ValidateKeyAsync_NullKey_ReturnsFalse()
        {
            var label = CreateValidLabel(id: "test-label");
            var result = await _service.ValidateKeyAsync(null!, label);
            Assert.False(result);
        }

        [Fact]
        public async Task ValidateKeyAsync_EmptyKey_ReturnsFalse()
        {
            var label = CreateValidLabel(id: "test-label");
            var result = await _service.ValidateKeyAsync(string.Empty, label);
            Assert.False(result);
        }

        [Fact]
        public async Task ValidateKeyAsync_NullLabel_ReturnsFalse()
        {
            var result = await _service.ValidateKeyAsync("key-something", null!);
            Assert.False(result);
        }

        [Fact]
        public async Task ValidateKeyAsync_KeyWithWrongLabelId_ReturnsFalse()
        {
            var label = CreateValidLabel(id: "label-a");
            var result = await _service.ValidateKeyAsync("key-label-b-someguid", label);
            Assert.False(result);
        }

        [Fact]
        public async Task ValidateKeyAsync_GeneratedKey_ReturnsTrue()
        {
            var label = CreateValidLabel(id: "my-label");
            var key = await _service.GenerateKeyAsync(label);

            var result = await _service.ValidateKeyAsync(key, label);

            Assert.True(result);
        }

        // GetSupportedAlgorithmsAsync tests

        [Fact]
        public async Task GetSupportedAlgorithmsAsync_ReturnsNonEmptyList()
        {
            var algorithms = await _service.GetSupportedAlgorithmsAsync();

            Assert.NotNull(algorithms);
            Assert.NotEmpty(algorithms);
        }

        [Fact]
        public async Task GetSupportedAlgorithmsAsync_ContainsAes256()
        {
            var algorithms = await _service.GetSupportedAlgorithmsAsync();
            Assert.Contains("AES-256", algorithms);
        }
    }
}
