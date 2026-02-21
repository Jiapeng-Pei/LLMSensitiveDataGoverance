using System;
using System.Collections.Generic;
using LLMSensitiveDataGoverance.Core.Models;
using Xunit;

namespace LLMSensitiveDataGoverance.Core.Tests.Models
{
    public class ValidationResultTests
    {
        [Fact]
        public void Success_ReturnsIsValidTrue_WithNoErrors()
        {
            var result = ValidationResult.Success();

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
            Assert.Empty(result.Warnings);
        }

        [Fact]
        public void Failure_WithString_ReturnsIsValidFalse_WithErrorMessage()
        {
            var result = ValidationResult.Failure("something went wrong");

            Assert.False(result.IsValid);
            Assert.Equal("something went wrong", result.ErrorMessage);
            Assert.Single(result.Errors);
            Assert.Equal("something went wrong", result.Errors[0].Message);
        }

        [Fact]
        public void Failure_WithMultipleErrors_JoinsErrorMessages()
        {
            var errors = new List<ValidationError>
            {
                new ValidationError { Message = "Error one" },
                new ValidationError { Message = "Error two" },
                new ValidationError { Message = "Error three" }
            };

            var result = ValidationResult.Failure(errors);

            Assert.False(result.IsValid);
            Assert.Equal(3, result.Errors.Count);
            Assert.Contains("Error one", result.ErrorMessage);
            Assert.Contains("Error two", result.ErrorMessage);
            Assert.Contains("Error three", result.ErrorMessage);
        }

        [Fact]
        public void AddError_WithMessageOnly_SetsIsValidFalse_AndSetsErrorMessage()
        {
            var result = ValidationResult.Success();

            result.AddError("field is required");

            Assert.False(result.IsValid);
            Assert.Equal("field is required", result.ErrorMessage);
            Assert.Single(result.Errors);
            Assert.Equal("field is required", result.Errors[0].Message);
            Assert.Null(result.Errors[0].Field);
        }

        [Fact]
        public void AddError_WithMessageAndField_SetsFieldOnError()
        {
            var result = ValidationResult.Success();

            result.AddError("value is out of range", "Priority");

            Assert.False(result.IsValid);
            Assert.Single(result.Errors);
            Assert.Equal("value is out of range", result.Errors[0].Message);
            Assert.Equal("Priority", result.Errors[0].Field);
        }

        [Fact]
        public void AddError_MultipleErrors_FirstErrorMessageIsPreservedInErrorMessage()
        {
            var result = ValidationResult.Success();
            result.AddError("first error");
            result.AddError("second error");

            // ErrorMessage is set to the first error message and not overwritten
            Assert.Equal("first error", result.ErrorMessage);
            Assert.Equal(2, result.Errors.Count);
        }

        [Fact]
        public void AddWarning_WithMessageOnly_AddsToWarnings_DoesNotAffectIsValid()
        {
            var result = ValidationResult.Success();

            result.AddWarning("this is a warning");

            Assert.True(result.IsValid);
            Assert.Single(result.Warnings);
            Assert.Equal("this is a warning", result.Warnings[0].Message);
            Assert.Null(result.Warnings[0].Field);
        }

        [Fact]
        public void AddWarning_WithMessageAndField_SetsFieldOnWarning()
        {
            var result = ValidationResult.Success();

            result.AddWarning("consider updating this", "Description");

            Assert.Single(result.Warnings);
            Assert.Equal("consider updating this", result.Warnings[0].Message);
            Assert.Equal("Description", result.Warnings[0].Field);
        }

        [Fact]
        public void ToString_WhenValid_ReturnsValidWithWarningCount()
        {
            var result = ValidationResult.Success();
            result.AddWarning("minor issue");

            var str = result.ToString();

            Assert.Equal("Valid (1 warnings)", str);
        }

        [Fact]
        public void ToString_WhenValid_ZeroWarnings_ReturnsValidWithZero()
        {
            var result = ValidationResult.Success();

            var str = result.ToString();

            Assert.Equal("Valid (0 warnings)", str);
        }

        [Fact]
        public void ToString_WhenInvalid_ReturnsInvalidWithMessage()
        {
            var result = ValidationResult.Failure("the label name is empty");

            var str = result.ToString();

            Assert.Equal("Invalid: the label name is empty", str);
        }
    }

    public class ValidationErrorTests
    {
        [Fact]
        public void ToString_WithoutField_ReturnsMessageOnly()
        {
            var error = new ValidationError { Message = "Name is required" };

            Assert.Equal("Name is required", error.ToString());
        }

        [Fact]
        public void ToString_WithField_ReturnsFieldColonMessage()
        {
            var error = new ValidationError { Message = "Name is required", Field = "Name" };

            Assert.Equal("Name: Name is required", error.ToString());
        }

        [Fact]
        public void ToString_WithNullField_ReturnsMessageOnly()
        {
            var error = new ValidationError { Message = "Some error", Field = null };

            Assert.Equal("Some error", error.ToString());
        }
    }

    public class ValidationWarningTests
    {
        [Fact]
        public void ToString_WithoutField_ReturnsMessageOnly()
        {
            var warning = new ValidationWarning { Message = "Consider adding a description" };

            Assert.Equal("Consider adding a description", warning.ToString());
        }

        [Fact]
        public void ToString_WithField_ReturnsFieldColonMessage()
        {
            var warning = new ValidationWarning { Message = "Description is short", Field = "Description" };

            Assert.Equal("Description: Description is short", warning.ToString());
        }

        [Fact]
        public void ToString_WithNullField_ReturnsMessageOnly()
        {
            var warning = new ValidationWarning { Message = "Info only", Field = null };

            Assert.Equal("Info only", warning.ToString());
        }
    }

    public class ProtectionSettingsTests
    {
        [Fact]
        public void DefaultValues_AreAllFalseAndDefaults()
        {
            var settings = new ProtectionSettings();

            Assert.False(settings.RequireEncryption);
            Assert.False(settings.PreventExtraction);
            Assert.False(settings.PreventCopyPaste);
            Assert.False(settings.PreventGrounding);
            Assert.False(settings.RequireWatermark);
            Assert.False(settings.RequireAuditLog);
            Assert.Equal("AES-256", settings.EncryptionAlgorithm);
            Assert.Equal(-1, settings.MaxAccessAttempts);
            Assert.Empty(settings.AllowedUsers);
            Assert.Empty(settings.AllowedGroups);
            Assert.Empty(settings.CustomRules);
        }

        [Fact]
        public void IsRestrictive_WhenRequireEncryptionTrue_ReturnsTrue()
        {
            var settings = new ProtectionSettings { RequireEncryption = true };
            Assert.True(settings.IsRestrictive);
        }

        [Fact]
        public void IsRestrictive_WhenPreventExtractionTrue_ReturnsTrue()
        {
            var settings = new ProtectionSettings { PreventExtraction = true };
            Assert.True(settings.IsRestrictive);
        }

        [Fact]
        public void IsRestrictive_WhenPreventCopyPasteTrue_ReturnsTrue()
        {
            var settings = new ProtectionSettings { PreventCopyPaste = true };
            Assert.True(settings.IsRestrictive);
        }

        [Fact]
        public void IsRestrictive_WhenPreventGroundingTrue_ReturnsTrue()
        {
            var settings = new ProtectionSettings { PreventGrounding = true };
            Assert.True(settings.IsRestrictive);
        }

        [Fact]
        public void IsRestrictive_WhenAllFalse_ReturnsFalse()
        {
            var settings = new ProtectionSettings
            {
                RequireEncryption = false,
                PreventExtraction = false,
                PreventCopyPaste = false,
                PreventGrounding = false
            };

            Assert.False(settings.IsRestrictive);
        }

        [Fact]
        public void ToString_WithNoRestrictions_ReturnsNoRestrictions()
        {
            var settings = new ProtectionSettings();

            Assert.Equal("No Restrictions", settings.ToString());
        }

        [Fact]
        public void ToString_WithEncryptionOnly_ReturnsEncryption()
        {
            var settings = new ProtectionSettings { RequireEncryption = true };

            Assert.Equal("Encryption", settings.ToString());
        }

        [Fact]
        public void ToString_WithAllRestrictions_ReturnsCommaSeparatedList()
        {
            var settings = new ProtectionSettings
            {
                RequireEncryption = true,
                PreventExtraction = true,
                PreventCopyPaste = true,
                PreventGrounding = true
            };

            var str = settings.ToString();

            Assert.Contains("Encryption", str);
            Assert.Contains("No Extraction", str);
            Assert.Contains("No Copy/Paste", str);
            Assert.Contains("No Grounding", str);
        }

        [Fact]
        public void ToString_WithExtractionAndCopyPaste_ReturnsCommaSeparated()
        {
            var settings = new ProtectionSettings
            {
                PreventExtraction = true,
                PreventCopyPaste = true
            };

            Assert.Equal("No Extraction, No Copy/Paste", settings.ToString());
        }

        [Fact]
        public void ToString_WatermarkAndAuditLog_DoNotAppearInRestrictions()
        {
            // RequireWatermark and RequireAuditLog are not part of the restrictions string
            var settings = new ProtectionSettings
            {
                RequireWatermark = true,
                RequireAuditLog = true
            };

            Assert.Equal("No Restrictions", settings.ToString());
        }
    }

    public class SensitivityLabelTests
    {
        private static SensitivityLabel CreateLabel(
            string id = "lbl-1",
            string name = "Test Label",
            LabelPriority priority = LabelPriority.Internal) =>
            new SensitivityLabel
            {
                Id = id,
                Name = name,
                Priority = priority
            };

        [Fact]
        public void ToString_ReturnsNameAndPriority()
        {
            var label = CreateLabel(name: "My Label", priority: LabelPriority.Confidential);

            Assert.Equal("My Label (Confidential)", label.ToString());
        }

        [Fact]
        public void Equals_Null_ReturnsFalse()
        {
            var label = CreateLabel();

            Assert.False(label.Equals(null));
        }

        [Fact]
        public void Equals_SameId_ReturnsTrue()
        {
            var label1 = CreateLabel(id: "same-id", name: "Label One");
            var label2 = CreateLabel(id: "same-id", name: "Label Two");

            Assert.True(label1.Equals(label2));
        }

        [Fact]
        public void Equals_DifferentId_ReturnsFalse()
        {
            var label1 = CreateLabel(id: "id-1");
            var label2 = CreateLabel(id: "id-2");

            Assert.False(label1.Equals(label2));
        }

        [Fact]
        public void Equals_NonLabelObject_ReturnsFalse()
        {
            var label = CreateLabel();

            Assert.False(label.Equals("not a label"));
        }

        [Fact]
        public void GetHashCode_SameId_ReturnsSameHash()
        {
            var label1 = CreateLabel(id: "hash-id", name: "Label One");
            var label2 = CreateLabel(id: "hash-id", name: "Label Two");

            Assert.Equal(label1.GetHashCode(), label2.GetHashCode());
        }

        [Fact]
        public void GetHashCode_DifferentIds_ReturnsDifferentHash()
        {
            var label1 = CreateLabel(id: "hash-a");
            var label2 = CreateLabel(id: "hash-b");

            // Not strictly guaranteed by contract, but should differ for different ids
            Assert.NotEqual(label1.GetHashCode(), label2.GetHashCode());
        }

        [Fact]
        public void DefaultValues_AreCorrect()
        {
            var label = new SensitivityLabel();

            Assert.Equal(string.Empty, label.Id);
            Assert.Equal(string.Empty, label.Name);
            Assert.Equal(string.Empty, label.Description);
            Assert.Equal(LabelPriority.Public, label.Priority);
            Assert.NotNull(label.Protection);
            Assert.True(label.IsActive);
            Assert.Equal("#000000", label.Color);
            Assert.Equal("default", label.IconName);
        }
    }

    public class GroundingDataTests
    {
        [Fact]
        public void ToString_WithLabel_ReturnsIdDataTypeLabelName()
        {
            var label = new SensitivityLabel { Id = "lbl-1", Name = "Confidential Data" };
            var data = new GroundingData
            {
                Id = "data-123",
                DataType = "json",
                Label = label
            };

            Assert.Equal("GroundingData: data-123 (json) - Confidential Data", data.ToString());
        }

        [Fact]
        public void ToString_WithoutLabel_ReturnsNoLabel()
        {
            var data = new GroundingData
            {
                Id = "data-456",
                DataType = "text",
                Label = null
            };

            Assert.Equal("GroundingData: data-456 (text) - No Label", data.ToString());
        }

        [Fact]
        public void DefaultValues_AreCorrect()
        {
            var data = new GroundingData();

            Assert.Equal(string.Empty, data.Id);
            Assert.Equal(string.Empty, data.Content);
            Assert.Equal(string.Empty, data.Source);
            Assert.Equal("text", data.DataType);
            Assert.Null(data.Label);
            Assert.True(data.IsActive);
            Assert.Equal("1.0", data.Version);
        }
    }
}
