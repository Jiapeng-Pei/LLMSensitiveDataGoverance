using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using LLMSensitiveDataGoverance.Core.Exceptions;
using LLMSensitiveDataGoverance.Core.Interfaces;
using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Services;
using LLMSensitiveDataGoverance.Core.Utilities;
using Moq;
using Xunit;

namespace LLMSensitiveDataGoverance.Core.Tests.Services
{
    public class SensitivityLabelServiceTests
    {
        private readonly Mock<ILabelRepository> _mockRepository;
        private readonly Mock<IEncryptionService> _mockEncryption;
        private readonly Mock<ILabelValidator> _mockValidator;
        private readonly Mock<ILabelClassificationService> _mockClassification;
        private readonly Mock<ILabelFormatter> _mockFormatter;
        private readonly LabelPriorityComparer _priorityComparer;
        private readonly SensitivityLabelService _service;

        public SensitivityLabelServiceTests()
        {
            _mockRepository = new Mock<ILabelRepository>();
            _mockEncryption = new Mock<IEncryptionService>();
            _mockValidator = new Mock<ILabelValidator>();
            _mockClassification = new Mock<ILabelClassificationService>();
            _mockFormatter = new Mock<ILabelFormatter>();
            _priorityComparer = new LabelPriorityComparer();

            // Default: validator returns true
            _mockValidator
                .Setup(v => v.ValidateAsync(It.IsAny<SensitivityLabel>()))
                .ReturnsAsync(true);

            // Default: formatter appends " [FORMATTED]"
            _mockFormatter
                .Setup(f => f.FormatWithLabelAsync(It.IsAny<string>(), It.IsAny<SensitivityLabel>()))
                .ReturnsAsync((string content, SensitivityLabel _) => content + " [FORMATTED]");

            // Default: encryption not required
            _mockEncryption
                .Setup(e => e.ShouldEncryptAsync(It.IsAny<SensitivityLabel>()))
                .ReturnsAsync(false);

            // Default: GetByNameAsync("Internal") returns a valid internal label
            _mockRepository
                .Setup(r => r.GetByNameAsync("Internal"))
                .ReturnsAsync(CreateValidLabel(id: "internal", name: "Internal", priority: LabelPriority.Internal));

            // Default: classification returns "internal"
            _mockClassification
                .Setup(c => c.ClassifyContentAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>()))
                .ReturnsAsync(new ClassificationResult
                {
                    SuggestedLabelId = "internal",
                    Confidence = 0.8
                });

            _service = new SensitivityLabelService(
                _mockRepository.Object,
                _mockEncryption.Object,
                _mockValidator.Object,
                _mockClassification.Object,
                _mockFormatter.Object,
                _priorityComparer);
        }

        private static SensitivityLabel CreateValidLabel(
            string id = "test-label",
            string name = "Test Label",
            LabelPriority priority = LabelPriority.Internal,
            bool requireEncryption = false,
            bool preventExtraction = false,
            bool preventCopyPaste = false,
            bool preventGrounding = false) =>
            new SensitivityLabel
            {
                Id = id,
                Name = name,
                Priority = priority,
                Protection = new ProtectionSettings
                {
                    RequireEncryption = requireEncryption,
                    PreventExtraction = preventExtraction,
                    PreventCopyPaste = preventCopyPaste,
                    PreventGrounding = preventGrounding
                },
                CreatedAt = DateTime.UtcNow.AddDays(-1),
                UpdatedAt = DateTime.UtcNow,
                IsActive = true,
                CustomProperties = new Dictionary<string, string>()
            };

        // ClassifyAsync tests

        [Fact]
        public async Task ClassifyAsync_NullData_ThrowsArgumentNullException()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(
                () => _service.ClassifyAsync(null!));
        }

        [Fact]
        public async Task ClassifyAsync_DataWithPreExistingLabel_ValidatesAndCreatesResponse()
        {
            var existingLabel = CreateValidLabel(id: "existing", name: "Existing");
            var data = new GroundingData
            {
                Id = "d1",
                Content = "content",
                Source = "src",
                Label = existingLabel
            };

            _mockValidator
                .Setup(v => v.ValidateAsync(existingLabel))
                .ReturnsAsync(true);

            var result = await _service.ClassifyAsync(data);

            Assert.NotNull(result);
            Assert.NotNull(result.Label);
            Assert.Equal("content", result.Content);
            _mockValidator.Verify(v => v.ValidateAsync(existingLabel), Times.Once);
        }

        [Fact]
        public async Task ClassifyAsync_DataWithInvalidPreExistingLabel_ThrowsInvalidLabelException()
        {
            var invalidLabel = CreateValidLabel(id: "invalid-label", name: "Invalid");
            var data = new GroundingData
            {
                Id = "d1",
                Content = "content",
                Source = "src",
                Label = invalidLabel
            };

            _mockValidator
                .Setup(v => v.ValidateAsync(invalidLabel))
                .ReturnsAsync(false);

            await Assert.ThrowsAsync<InvalidLabelException>(
                () => _service.ClassifyAsync(data));
        }

        [Fact]
        public async Task ClassifyAsync_DataWithoutLabel_ClassifiesAndCreatesResponse()
        {
            var classifiedLabel = CreateValidLabel(id: "internal", name: "Internal");
            var data = new GroundingData
            {
                Id = "d1",
                Content = "some content",
                Source = "src"
            };

            _mockClassification
                .Setup(c => c.ClassifyContentAsync(data.Content, data.Metadata))
                .ReturnsAsync(new ClassificationResult { SuggestedLabelId = "internal", Confidence = 0.8 });
            _mockRepository
                .Setup(r => r.GetByIdAsync("internal"))
                .ReturnsAsync(classifiedLabel);

            var result = await _service.ClassifyAsync(data);

            Assert.NotNull(result);
            Assert.NotNull(result.Label);
        }

        [Fact]
        public async Task ClassifyAsync_LabelNotFoundAfterClassification_UsesDefaultInternalLabel()
        {
            var defaultLabel = CreateValidLabel(id: "internal", name: "Internal");
            var data = new GroundingData
            {
                Id = "d1",
                Content = "some content",
                Source = "src"
            };

            _mockClassification
                .Setup(c => c.ClassifyContentAsync(data.Content, data.Metadata))
                .ReturnsAsync(new ClassificationResult { SuggestedLabelId = "nonexistent-id", Confidence = 0.8 });
            _mockRepository
                .Setup(r => r.GetByIdAsync("nonexistent-id"))
                .ReturnsAsync((SensitivityLabel?)null);
            _mockRepository
                .Setup(r => r.GetByNameAsync("Internal"))
                .ReturnsAsync(defaultLabel);

            var result = await _service.ClassifyAsync(data);

            Assert.NotNull(result);
            Assert.Equal("internal", result.Label.Id);
        }

        // ProcessLLMResponseAsync tests

        [Fact]
        public async Task ProcessLLMResponseAsync_NullResponse_ThrowsArgumentException()
        {
            var label = CreateValidLabel();
            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.ProcessLLMResponseAsync(null!, label));
        }

        [Fact]
        public async Task ProcessLLMResponseAsync_EmptyResponse_ThrowsArgumentException()
        {
            var label = CreateValidLabel();
            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.ProcessLLMResponseAsync(string.Empty, label));
        }

        [Fact]
        public async Task ProcessLLMResponseAsync_NullLabel_ThrowsArgumentNullException()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(
                () => _service.ProcessLLMResponseAsync("response text", null!));
        }

        [Fact]
        public async Task ProcessLLMResponseAsync_InvalidLabel_ThrowsInvalidLabelException()
        {
            var invalidLabel = CreateValidLabel(id: "bad-label", name: "Bad Label");
            _mockValidator
                .Setup(v => v.ValidateAsync(invalidLabel))
                .ReturnsAsync(false);

            await Assert.ThrowsAsync<InvalidLabelException>(
                () => _service.ProcessLLMResponseAsync("response text", invalidLabel));
        }

        [Fact]
        public async Task ProcessLLMResponseAsync_ValidParameters_ReturnsResponseWithLabelAndContent()
        {
            var label = CreateValidLabel(id: "valid-label", name: "Valid Label");
            const string response = "This is the LLM response.";

            _mockValidator
                .Setup(v => v.ValidateAsync(label))
                .ReturnsAsync(true);

            var result = await _service.ProcessLLMResponseAsync(response, label);

            Assert.NotNull(result);
            Assert.Equal(label, result.Label);
            Assert.Equal(response, result.Content);
        }

        [Fact]
        public async Task ProcessLLMResponseAsync_ValidParameters_FormattedResponseContainsContent()
        {
            var label = CreateValidLabel(id: "valid-label", name: "Valid Label");
            const string response = "LLM output text";

            var result = await _service.ProcessLLMResponseAsync(response, label);

            Assert.Contains(response, result.FormattedResponse);
        }

        // GetHighestPriorityLabelAsync tests

        [Fact]
        public async Task GetHighestPriorityLabelAsync_NullLabels_ReturnsDefaultLabel()
        {
            var result = await _service.GetHighestPriorityLabelAsync(null!);

            Assert.NotNull(result);
        }

        [Fact]
        public async Task GetHighestPriorityLabelAsync_EmptyLabels_ReturnsDefaultLabel()
        {
            var result = await _service.GetHighestPriorityLabelAsync(new List<SensitivityLabel>());

            Assert.NotNull(result);
        }

        [Fact]
        public async Task GetHighestPriorityLabelAsync_WithValidLabels_ReturnsHighestPriority()
        {
            var publicLabel = CreateValidLabel(id: "public", name: "Public", priority: LabelPriority.Public);
            var internalLabel = CreateValidLabel(id: "internal", name: "Internal", priority: LabelPriority.Internal);
            var restrictedLabel = CreateValidLabel(id: "restricted", name: "Restricted", priority: LabelPriority.Restricted);
            var labels = new List<SensitivityLabel> { publicLabel, restrictedLabel, internalLabel };

            var result = await _service.GetHighestPriorityLabelAsync(labels);

            Assert.Equal("restricted", result.Id);
        }

        [Fact]
        public async Task GetHighestPriorityLabelAsync_AllInvalidLabels_ReturnsDefaultLabel()
        {
            var invalidLabel = CreateValidLabel(id: "invalid", name: "Invalid");

            _mockValidator
                .Setup(v => v.ValidateAsync(It.IsAny<SensitivityLabel>()))
                .ReturnsAsync(false);

            var result = await _service.GetHighestPriorityLabelAsync(new List<SensitivityLabel> { invalidLabel });

            Assert.NotNull(result);
        }

        // ValidateLabelAsync tests

        [Fact]
        public async Task ValidateLabelAsync_NullLabel_ReturnsFalse()
        {
            var result = await _service.ValidateLabelAsync(null!);
            Assert.False(result);
        }

        [Fact]
        public async Task ValidateLabelAsync_ValidLabel_ReturnsTrue()
        {
            var label = CreateValidLabel();
            _mockValidator
                .Setup(v => v.ValidateAsync(label))
                .ReturnsAsync(true);

            var result = await _service.ValidateLabelAsync(label);

            Assert.True(result);
        }

        [Fact]
        public async Task ValidateLabelAsync_InvalidLabel_ReturnsFalse()
        {
            var label = CreateValidLabel();
            _mockValidator
                .Setup(v => v.ValidateAsync(label))
                .ReturnsAsync(false);

            var result = await _service.ValidateLabelAsync(label);

            Assert.False(result);
        }

        // FormatResponseWithLabelAsync tests

        [Fact]
        public async Task FormatResponseWithLabelAsync_EmptyContent_ReturnsEmpty()
        {
            var label = CreateValidLabel();
            var result = await _service.FormatResponseWithLabelAsync(string.Empty, label);
            Assert.Equal(string.Empty, result);
        }

        [Fact]
        public async Task FormatResponseWithLabelAsync_NullContent_ReturnsNull()
        {
            var label = CreateValidLabel();
            var result = await _service.FormatResponseWithLabelAsync(null!, label);
            Assert.Null(result);
        }

        [Fact]
        public async Task FormatResponseWithLabelAsync_NullLabel_ReturnsOriginalContent()
        {
            const string content = "some content";
            var result = await _service.FormatResponseWithLabelAsync(content, null!);
            Assert.Equal(content, result);
        }

        [Fact]
        public async Task FormatResponseWithLabelAsync_InvalidLabel_ReturnsOriginalContent()
        {
            var label = CreateValidLabel(id: "bad", name: "Bad");
            const string content = "original content";

            _mockValidator
                .Setup(v => v.ValidateAsync(label))
                .ReturnsAsync(false);

            var result = await _service.FormatResponseWithLabelAsync(content, label);

            Assert.Equal(content, result);
        }

        [Fact]
        public async Task FormatResponseWithLabelAsync_ValidLabel_CallsFormatterAndReturnsResult()
        {
            var label = CreateValidLabel();
            const string content = "test content";

            _mockFormatter
                .Setup(f => f.FormatWithLabelAsync(content, label))
                .ReturnsAsync("test content [FORMATTED]");

            var result = await _service.FormatResponseWithLabelAsync(content, label);

            Assert.Equal("test content [FORMATTED]", result);
            _mockFormatter.Verify(f => f.FormatWithLabelAsync(content, label), Times.Once);
        }

        // CanUseForGroundingAsync tests

        [Fact]
        public async Task CanUseForGroundingAsync_NullData_ReturnsFalse()
        {
            var result = await _service.CanUseForGroundingAsync(null!);
            Assert.False(result);
        }

        [Fact]
        public async Task CanUseForGroundingAsync_DataWithNoLabel_ReturnsTrue()
        {
            var data = new GroundingData
            {
                Id = "d1",
                Content = "content",
                Source = "src"
            };

            var result = await _service.CanUseForGroundingAsync(data);

            Assert.True(result);
        }

        [Fact]
        public async Task CanUseForGroundingAsync_DataLabelWithPreventGroundingTrue_ReturnsFalse()
        {
            var label = CreateValidLabel(preventGrounding: true);
            var data = new GroundingData
            {
                Id = "d1",
                Content = "content",
                Source = "src",
                Label = label
            };

            _mockValidator
                .Setup(v => v.ValidateAsync(label))
                .ReturnsAsync(true);

            var result = await _service.CanUseForGroundingAsync(data);

            Assert.False(result);
        }

        [Fact]
        public async Task CanUseForGroundingAsync_DataLabelWithPreventGroundingFalse_ReturnsTrue()
        {
            var label = CreateValidLabel(preventGrounding: false);
            var data = new GroundingData
            {
                Id = "d1",
                Content = "content",
                Source = "src",
                Label = label
            };

            _mockValidator
                .Setup(v => v.ValidateAsync(label))
                .ReturnsAsync(true);

            var result = await _service.CanUseForGroundingAsync(data);

            Assert.True(result);
        }

        [Fact]
        public async Task CanUseForGroundingAsync_DataLabelInvalid_ReturnsFalse()
        {
            var label = CreateValidLabel(id: "bad", name: "Bad");
            var data = new GroundingData
            {
                Id = "d1",
                Content = "content",
                Source = "src",
                Label = label
            };

            _mockValidator
                .Setup(v => v.ValidateAsync(label))
                .ReturnsAsync(false);

            var result = await _service.CanUseForGroundingAsync(data);

            Assert.False(result);
        }

        // MergeLabelsAsync tests

        [Fact]
        public async Task MergeLabelsAsync_NullLabels_ReturnsDefaultLabel()
        {
            var result = await _service.MergeLabelsAsync(null!);
            Assert.NotNull(result);
        }

        [Fact]
        public async Task MergeLabelsAsync_EmptyLabels_ReturnsDefaultLabel()
        {
            var result = await _service.MergeLabelsAsync(new List<SensitivityLabel>());
            Assert.NotNull(result);
        }

        [Fact]
        public async Task MergeLabelsAsync_SingleLabel_ReturnsMergedLabelWithSamePriority()
        {
            var label = CreateValidLabel(id: "l1", name: "L1", priority: LabelPriority.Confidential);

            var result = await _service.MergeLabelsAsync(new List<SensitivityLabel> { label });

            Assert.Equal(LabelPriority.Confidential, result.Priority);
        }

        [Fact]
        public async Task MergeLabelsAsync_LabelsWithDifferentProtections_MostRestrictiveWins()
        {
            var label1 = CreateValidLabel(id: "l1", name: "L1", priority: LabelPriority.Internal, requireEncryption: false);
            var label2 = CreateValidLabel(id: "l2", name: "L2", priority: LabelPriority.Confidential, requireEncryption: true);

            var result = await _service.MergeLabelsAsync(new List<SensitivityLabel> { label1, label2 });

            Assert.True(result.Protection.RequireEncryption);
        }

        [Fact]
        public async Task MergeLabelsAsync_LabelsWithPreventGrounding_MergedHasPreventGroundingTrue()
        {
            var label1 = CreateValidLabel(id: "l1", name: "L1", priority: LabelPriority.Internal, preventGrounding: false);
            var label2 = CreateValidLabel(id: "l2", name: "L2", priority: LabelPriority.Restricted, preventGrounding: true);

            var result = await _service.MergeLabelsAsync(new List<SensitivityLabel> { label1, label2 });

            Assert.True(result.Protection.PreventGrounding);
        }

        [Fact]
        public async Task MergeLabelsAsync_MultipleLabels_ReturnsMergedId()
        {
            var label1 = CreateValidLabel(id: "l1", name: "L1", priority: LabelPriority.Internal);
            var label2 = CreateValidLabel(id: "l2", name: "L2", priority: LabelPriority.Confidential);

            var result = await _service.MergeLabelsAsync(new List<SensitivityLabel> { label1, label2 });

            Assert.StartsWith("merged-", result.Id);
        }

        [Fact]
        public async Task MergeLabelsAsync_MultipleLabels_ReturnsHighestPriorityInMergedName()
        {
            var label1 = CreateValidLabel(id: "l1", name: "L1", priority: LabelPriority.Internal);
            var label2 = CreateValidLabel(id: "l2", name: "L2", priority: LabelPriority.Restricted);

            var result = await _service.MergeLabelsAsync(new List<SensitivityLabel> { label1, label2 });

            Assert.Equal(LabelPriority.Restricted, result.Priority);
        }

        // Edge case: ClassifyAsync with encryption

        [Fact]
        public async Task ClassifyAsync_LabelRequiresEncryptionAndShouldEncrypt_FormattedResponseIsEncrypted()
        {
            var encryptedLabel = CreateValidLabel(
                id: "encrypted-label",
                name: "Encrypted",
                priority: LabelPriority.Confidential,
                requireEncryption: true);

            var data = new GroundingData
            {
                Id = "d1",
                Content = "secret content",
                Source = "src",
                Label = encryptedLabel
            };

            _mockValidator
                .Setup(v => v.ValidateAsync(encryptedLabel))
                .ReturnsAsync(true);
            _mockEncryption
                .Setup(e => e.ShouldEncryptAsync(encryptedLabel))
                .ReturnsAsync(true);
            _mockEncryption
                .Setup(e => e.EncryptAsync(It.IsAny<string>(), encryptedLabel))
                .ReturnsAsync("ENCRYPTED:encrypted-label:base64abc");
            _mockFormatter
                .Setup(f => f.FormatWithLabelAsync(data.Content, encryptedLabel))
                .ReturnsAsync("secret content [FORMATTED]");

            var result = await _service.ClassifyAsync(data);

            Assert.Equal("ENCRYPTED:encrypted-label:base64abc", result.FormattedResponse);
        }
    }
}
