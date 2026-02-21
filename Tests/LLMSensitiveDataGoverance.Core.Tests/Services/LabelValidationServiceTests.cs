using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using LLMSensitiveDataGoverance.Core.Interfaces;
using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Services;
using Moq;
using Xunit;

namespace LLMSensitiveDataGoverance.Core.Tests.Services
{
    public class LabelValidationServiceTests
    {
        private readonly Mock<ILabelRepository> _mockRepository;
        private readonly LabelValidationService _service;

        public LabelValidationServiceTests()
        {
            _mockRepository = new Mock<ILabelRepository>();
            _service = new LabelValidationService(_mockRepository.Object);
        }

        private static SensitivityLabel CreateValidLabel(
            string id = "test-label",
            string name = "Test Label",
            LabelPriority priority = LabelPriority.Internal) =>
            new SensitivityLabel
            {
                Id = id,
                Name = name,
                Priority = priority,
                Protection = new ProtectionSettings(),
                CreatedAt = DateTime.UtcNow.AddDays(-1),
                UpdatedAt = DateTime.UtcNow,
                IsActive = true,
                CustomProperties = new Dictionary<string, string>()
            };

        // ValidateAsync tests

        [Fact]
        public async Task ValidateAsync_NullLabel_ReturnsFalse()
        {
            var result = await _service.ValidateAsync(null!);
            Assert.False(result);
        }

        [Fact]
        public async Task ValidateAsync_ValidLabel_ReturnsTrue()
        {
            var label = CreateValidLabel();
            _mockRepository
                .Setup(r => r.GetByNameAsync(label.Name))
                .ReturnsAsync((SensitivityLabel?)null);

            var result = await _service.ValidateAsync(label);

            Assert.True(result);
        }

        // ValidateDetailedAsync tests

        [Fact]
        public async Task ValidateDetailedAsync_NullLabel_ReturnsInvalidWithMessage()
        {
            var result = await _service.ValidateDetailedAsync(null!);

            Assert.False(result.IsValid);
            Assert.Equal("Label cannot be null", result.ErrorMessage);
        }

        [Fact]
        public async Task ValidateDetailedAsync_EmptyId_ReturnsInvalidWithMessage()
        {
            var label = CreateValidLabel(id: "");

            var result = await _service.ValidateDetailedAsync(label);

            Assert.False(result.IsValid);
            Assert.Equal("Label ID is required", result.ErrorMessage);
        }

        [Fact]
        public async Task ValidateDetailedAsync_WhitespaceId_ReturnsInvalid()
        {
            var label = CreateValidLabel(id: "   ");

            var result = await _service.ValidateDetailedAsync(label);

            Assert.False(result.IsValid);
        }

        [Fact]
        public async Task ValidateDetailedAsync_EmptyName_ReturnsInvalidWithMessage()
        {
            var label = CreateValidLabel(name: "");

            var result = await _service.ValidateDetailedAsync(label);

            Assert.False(result.IsValid);
            Assert.Equal("Label name is required", result.ErrorMessage);
        }

        [Theory]
        [InlineData("invalid id")]
        [InlineData("id@domain")]
        [InlineData("id.with.dots")]
        [InlineData("id_with_underscores")]
        public async Task ValidateDetailedAsync_InvalidIdFormat_ReturnsInvalid(string invalidId)
        {
            var label = CreateValidLabel(id: invalidId);

            var result = await _service.ValidateDetailedAsync(label);

            Assert.False(result.IsValid);
            Assert.Contains("alphanumeric", result.ErrorMessage);
        }

        [Theory]
        [InlineData("valid-id")]
        [InlineData("validId123")]
        [InlineData("id-with-multiple-hyphens")]
        [InlineData("abc123")]
        public async Task ValidateDetailedAsync_ValidIdFormat_ReturnsValid(string validId)
        {
            var label = CreateValidLabel(id: validId);
            _mockRepository
                .Setup(r => r.GetByNameAsync(label.Name))
                .ReturnsAsync((SensitivityLabel?)null);

            var result = await _service.ValidateDetailedAsync(label);

            Assert.True(result.IsValid);
        }

        [Fact]
        public async Task ValidateDetailedAsync_DuplicateName_ReturnsInvalid()
        {
            var existingLabel = CreateValidLabel(id: "existing-id", name: "Duplicate Name");
            var newLabel = CreateValidLabel(id: "new-id", name: "Duplicate Name");

            _mockRepository
                .Setup(r => r.GetByNameAsync("Duplicate Name"))
                .ReturnsAsync(existingLabel);

            var result = await _service.ValidateDetailedAsync(newLabel);

            Assert.False(result.IsValid);
            Assert.Equal("Label name must be unique", result.ErrorMessage);
        }

        [Fact]
        public async Task ValidateDetailedAsync_SameIdSameName_ReturnsValid()
        {
            var label = CreateValidLabel(id: "my-id", name: "My Label");
            // Simulates existing label with same Id (i.e., update scenario)
            _mockRepository
                .Setup(r => r.GetByNameAsync("My Label"))
                .ReturnsAsync(label);

            var result = await _service.ValidateDetailedAsync(label);

            Assert.True(result.IsValid);
        }

        [Fact]
        public async Task ValidateDetailedAsync_NullProtection_ReturnsInvalid()
        {
            var label = CreateValidLabel();
            label.Protection = null!;
            _mockRepository
                .Setup(r => r.GetByNameAsync(label.Name))
                .ReturnsAsync((SensitivityLabel?)null);

            var result = await _service.ValidateDetailedAsync(label);

            Assert.False(result.IsValid);
            Assert.Equal("Protection settings are required", result.ErrorMessage);
        }

        [Fact]
        public async Task ValidateDetailedAsync_DefaultCreatedAt_ReturnsInvalid()
        {
            var label = CreateValidLabel();
            label.CreatedAt = default;
            _mockRepository
                .Setup(r => r.GetByNameAsync(label.Name))
                .ReturnsAsync((SensitivityLabel?)null);

            var result = await _service.ValidateDetailedAsync(label);

            Assert.False(result.IsValid);
            Assert.Equal("Created and updated dates are required", result.ErrorMessage);
        }

        [Fact]
        public async Task ValidateDetailedAsync_UpdatedAtBeforeCreatedAt_ReturnsInvalid()
        {
            var label = CreateValidLabel();
            label.CreatedAt = DateTime.UtcNow;
            label.UpdatedAt = DateTime.UtcNow.AddDays(-1);
            _mockRepository
                .Setup(r => r.GetByNameAsync(label.Name))
                .ReturnsAsync((SensitivityLabel?)null);

            var result = await _service.ValidateDetailedAsync(label);

            Assert.False(result.IsValid);
            Assert.Equal("Updated date cannot be before created date", result.ErrorMessage);
        }

        [Fact]
        public async Task ValidateDetailedAsync_AllValid_ReturnsIsValidTrue()
        {
            var label = CreateValidLabel();
            _mockRepository
                .Setup(r => r.GetByNameAsync(label.Name))
                .ReturnsAsync((SensitivityLabel?)null);

            var result = await _service.ValidateDetailedAsync(label);

            Assert.True(result.IsValid);
        }

        // CanApplyLabelAsync tests

        [Fact]
        public async Task CanApplyLabelAsync_NullData_ReturnsFalse()
        {
            var label = CreateValidLabel();
            var result = await _service.CanApplyLabelAsync(null!, label);
            Assert.False(result);
        }

        [Fact]
        public async Task CanApplyLabelAsync_NullLabel_ReturnsFalse()
        {
            var data = new GroundingData { Id = "d1", Content = "content", Source = "src" };
            var result = await _service.CanApplyLabelAsync(data, null!);
            Assert.False(result);
        }

        [Fact]
        public async Task CanApplyLabelAsync_InactiveLabel_ReturnsFalse()
        {
            var label = CreateValidLabel();
            label.IsActive = false;
            var data = new GroundingData { Id = "d1", Content = "content", Source = "src" };

            var result = await _service.CanApplyLabelAsync(data, label);

            Assert.False(result);
        }

        [Fact]
        public async Task CanApplyLabelAsync_DataWithHigherPriorityExistingLabelAndNewLowerPriorityLabel_ReturnsFalse()
        {
            var existingLabel = CreateValidLabel(
                id: "existing",
                name: "Existing",
                priority: LabelPriority.Restricted);
            var newLabel = CreateValidLabel(
                id: "new-label",
                name: "New Label",
                priority: LabelPriority.Internal);

            _mockRepository
                .Setup(r => r.GetByNameAsync(newLabel.Name))
                .ReturnsAsync((SensitivityLabel?)null);

            var data = new GroundingData
            {
                Id = "d1",
                Content = "content",
                Source = "src",
                Label = existingLabel
            };

            var result = await _service.CanApplyLabelAsync(data, newLabel);

            Assert.False(result);
        }

        [Fact]
        public async Task CanApplyLabelAsync_ValidScenarioNoExistingLabel_ReturnsTrue()
        {
            var label = CreateValidLabel(id: "apply-label", name: "Apply Label");
            _mockRepository
                .Setup(r => r.GetByNameAsync(label.Name))
                .ReturnsAsync((SensitivityLabel?)null);

            var data = new GroundingData
            {
                Id = "d1",
                Content = "content",
                Source = "src"
            };

            var result = await _service.CanApplyLabelAsync(data, label);

            Assert.True(result);
        }

        // IsLabelCompatibleAsync tests

        [Fact]
        public async Task IsLabelCompatibleAsync_NullLabel1_ReturnsFalse()
        {
            var label2 = CreateValidLabel();
            var result = await _service.IsLabelCompatibleAsync(null!, label2);
            Assert.False(result);
        }

        [Fact]
        public async Task IsLabelCompatibleAsync_NullLabel2_ReturnsFalse()
        {
            var label1 = CreateValidLabel();
            var result = await _service.IsLabelCompatibleAsync(label1, null!);
            Assert.False(result);
        }

        [Fact]
        public async Task IsLabelCompatibleAsync_SamePriority_ReturnsTrue()
        {
            var label1 = CreateValidLabel(id: "l1", name: "Label 1", priority: LabelPriority.Internal);
            var label2 = CreateValidLabel(id: "l2", name: "Label 2", priority: LabelPriority.Internal);

            var result = await _service.IsLabelCompatibleAsync(label1, label2);

            Assert.True(result);
        }

        [Fact]
        public async Task IsLabelCompatibleAsync_Label1HasRequireEncryptionButLabel2DoesNot_ReturnsFalse()
        {
            var label1 = CreateValidLabel(id: "l1", name: "Label 1", priority: LabelPriority.Confidential);
            label1.Protection.RequireEncryption = true;

            var label2 = CreateValidLabel(id: "l2", name: "Label 2", priority: LabelPriority.Internal);
            label2.Protection.RequireEncryption = false;

            var result = await _service.IsLabelCompatibleAsync(label1, label2);

            Assert.False(result);
        }

        [Fact]
        public async Task IsLabelCompatibleAsync_BothLabelsCompatible_ReturnsTrue()
        {
            var label1 = CreateValidLabel(id: "l1", name: "Label 1", priority: LabelPriority.Internal);
            label1.Protection.RequireEncryption = false;

            var label2 = CreateValidLabel(id: "l2", name: "Label 2", priority: LabelPriority.Confidential);
            label2.Protection.RequireEncryption = false;

            var result = await _service.IsLabelCompatibleAsync(label1, label2);

            Assert.True(result);
        }

        // ValidateProtectionSettingsAsync tests

        [Fact]
        public async Task ValidateProtectionSettingsAsync_NullSettings_ReturnsInvalid()
        {
            var result = await _service.ValidateProtectionSettingsAsync(null!);

            Assert.False(result.IsValid);
            Assert.Equal("Protection settings cannot be null", result.ErrorMessage);
        }

        [Fact]
        public async Task ValidateProtectionSettingsAsync_ExpiredTime_ReturnsInvalidWithError()
        {
            var settings = new ProtectionSettings
            {
                ExpirationTime = DateTime.UtcNow.AddDays(-1)
            };

            var result = await _service.ValidateProtectionSettingsAsync(settings);

            Assert.False(result.IsValid);
            Assert.NotEmpty(result.Errors);
        }

        [Fact]
        public async Task ValidateProtectionSettingsAsync_ValidSettings_ReturnsValid()
        {
            var settings = new ProtectionSettings
            {
                RequireEncryption = true,
                ExpirationTime = DateTime.UtcNow.AddDays(30)
            };

            var result = await _service.ValidateProtectionSettingsAsync(settings);

            Assert.True(result.IsValid);
        }

        [Fact]
        public async Task ValidateProtectionSettingsAsync_NoExpiration_ReturnsValid()
        {
            var settings = new ProtectionSettings();

            var result = await _service.ValidateProtectionSettingsAsync(settings);

            Assert.True(result.IsValid);
        }

        // HasPermissionAsync tests

        [Fact]
        public async Task HasPermissionAsync_NullUserId_ReturnsFalse()
        {
            var label = CreateValidLabel();
            var result = await _service.HasPermissionAsync(null!, label);
            Assert.False(result);
        }

        [Fact]
        public async Task HasPermissionAsync_EmptyUserId_ReturnsFalse()
        {
            var label = CreateValidLabel();
            var result = await _service.HasPermissionAsync(string.Empty, label);
            Assert.False(result);
        }

        [Fact]
        public async Task HasPermissionAsync_NullLabel_ReturnsFalse()
        {
            var result = await _service.HasPermissionAsync("user1", null!);
            Assert.False(result);
        }

        [Fact]
        public async Task HasPermissionAsync_NoRestrictions_ReturnsTrue()
        {
            var label = CreateValidLabel();
            label.Protection.AllowedUsers = new List<string>();
            label.Protection.AllowedGroups = new List<string>();

            var result = await _service.HasPermissionAsync("any-user", label);

            Assert.True(result);
        }

        [Fact]
        public async Task HasPermissionAsync_UserInAllowedUsers_ReturnsTrue()
        {
            var label = CreateValidLabel();
            label.Protection.AllowedUsers = new List<string> { "user1", "user2" };

            var result = await _service.HasPermissionAsync("user1", label);

            Assert.True(result);
        }

        [Fact]
        public async Task HasPermissionAsync_UserNotInAllowedUsers_ReturnsFalse()
        {
            var label = CreateValidLabel();
            label.Protection.AllowedUsers = new List<string> { "user1", "user2" };

            var result = await _service.HasPermissionAsync("user3", label);

            Assert.False(result);
        }

        [Fact]
        public async Task HasPermissionAsync_CaseInsensitiveMatch_ReturnsTrue()
        {
            var label = CreateValidLabel();
            label.Protection.AllowedUsers = new List<string> { "User1" };

            var result = await _service.HasPermissionAsync("user1", label);

            Assert.True(result);
        }

        // ValidatePriorityHierarchyAsync tests

        [Fact]
        public async Task ValidatePriorityHierarchyAsync_NullCollection_ReturnsValid()
        {
            var result = await _service.ValidatePriorityHierarchyAsync(null!);
            Assert.True(result.IsValid);
        }

        [Fact]
        public async Task ValidatePriorityHierarchyAsync_EmptyCollection_ReturnsValid()
        {
            var result = await _service.ValidatePriorityHierarchyAsync(new List<SensitivityLabel>());
            Assert.True(result.IsValid);
        }

        [Fact]
        public async Task ValidatePriorityHierarchyAsync_UniquePriorities_ReturnsValidWithNoWarnings()
        {
            var labels = new List<SensitivityLabel>
            {
                CreateValidLabel(id: "l1", name: "L1", priority: LabelPriority.Public),
                CreateValidLabel(id: "l2", name: "L2", priority: LabelPriority.Internal),
                CreateValidLabel(id: "l3", name: "L3", priority: LabelPriority.Confidential)
            };

            var result = await _service.ValidatePriorityHierarchyAsync(labels);

            Assert.True(result.IsValid);
            Assert.Empty(result.Warnings);
        }

        [Fact]
        public async Task ValidatePriorityHierarchyAsync_DuplicatePriorities_AddsWarning()
        {
            var labels = new List<SensitivityLabel>
            {
                CreateValidLabel(id: "l1", name: "L1", priority: LabelPriority.Internal),
                CreateValidLabel(id: "l2", name: "L2", priority: LabelPriority.Internal)
            };

            var result = await _service.ValidatePriorityHierarchyAsync(labels);

            Assert.NotEmpty(result.Warnings);
        }
    }
}
