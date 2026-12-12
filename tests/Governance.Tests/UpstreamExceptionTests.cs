using System;
using System.Collections.Generic;
using LLMSensitiveDataGoverance.Core.Exceptions;
using LLMSensitiveDataGoverance.Core.Models;
using Xunit;

namespace LLMSensitiveDataGoverance.Core.Tests.Compatibility
{
    public class SensitivityLabelExceptionTests
    {
        [Fact]
        public void DefaultConstructor_SetsNoMessage_AndNoLabelId()
        {
            var ex = new SensitivityLabelException();

            Assert.Null(ex.LabelId);
        }

        [Fact]
        public void Constructor_WithMessage_SetsMessage()
        {
            var ex = new SensitivityLabelException("test message");

            Assert.Equal("test message", ex.Message);
            Assert.Null(ex.LabelId);
        }

        [Fact]
        public void Constructor_WithLabelIdAndMessage_SetsLabelIdAndMessage()
        {
            var ex = new SensitivityLabelException("label-123", "some error");

            Assert.Equal("label-123", ex.LabelId);
            Assert.Equal("some error", ex.Message);
        }

        [Fact]
        public void Constructor_WithMessageAndInnerException_SetsInnerException()
        {
            var inner = new InvalidOperationException("inner");
            var ex = new SensitivityLabelException("outer message", inner);

            Assert.Equal("outer message", ex.Message);
            Assert.Same(inner, ex.InnerException);
            Assert.Null(ex.LabelId);
        }

        [Fact]
        public void Constructor_WithLabelIdMessageAndInnerException_SetsAllProperties()
        {
            var inner = new InvalidOperationException("inner");
            var ex = new SensitivityLabelException("lbl-99", "error msg", inner);

            Assert.Equal("lbl-99", ex.LabelId);
            Assert.Equal("error msg", ex.Message);
            Assert.Same(inner, ex.InnerException);
        }

        [Fact]
        public void ToString_WithLabelId_IncludesLabelIdPrefix()
        {
            var ex = new SensitivityLabelException("label-abc", "some error");

            var result = ex.ToString();

            Assert.StartsWith("Label ID: label-abc", result);
        }

        [Fact]
        public void ToString_WithoutLabelId_DoesNotIncludeLabelIdPrefix()
        {
            var ex = new SensitivityLabelException("some error");

            var result = ex.ToString();

            Assert.DoesNotContain("Label ID:", result);
        }

        [Fact]
        public void IsException_DerivesFromException()
        {
            var ex = new SensitivityLabelException("test");
            Assert.IsAssignableFrom<Exception>(ex);
        }
    }

    public class EncryptionExceptionTests
    {
        [Fact]
        public void DefaultConstructor_SetsDefaultMessage()
        {
            var ex = new EncryptionException();

            Assert.Equal("Encryption operation failed", ex.Message);
            Assert.Null(ex.Operation);
            Assert.Null(ex.Algorithm);
        }

        [Fact]
        public void Constructor_WithMessage_SetsMessage()
        {
            var ex = new EncryptionException("custom error");

            Assert.Equal("custom error", ex.Message);
            Assert.Null(ex.Operation);
            Assert.Null(ex.Algorithm);
        }

        [Fact]
        public void Constructor_WithOperationAndMessage_SetsOperationProperty()
        {
            var ex = new EncryptionException("Encrypt", "failed to encrypt");

            Assert.Equal("Encrypt", ex.Operation);
            Assert.Null(ex.Algorithm);
            Assert.Equal("failed to encrypt", ex.Message);
        }

        [Fact]
        public void Constructor_WithLabelIdOperationAndMessage_SetsOperationAndLabelId()
        {
            var ex = new EncryptionException("label-1", "Encrypt", "something went wrong");

            Assert.Equal("label-1", ex.LabelId);
            Assert.Equal("Encrypt", ex.Operation);
            Assert.Null(ex.Algorithm);
            Assert.Contains("Encrypt", ex.Message);
            Assert.Contains("something went wrong", ex.Message);
        }

        [Fact]
        public void Constructor_WithLabelIdOperationAlgorithmAndMessage_SetsBothOperationAndAlgorithm()
        {
            var ex = new EncryptionException("label-1", "Decrypt", "AES-256", "bad ciphertext");

            Assert.Equal("label-1", ex.LabelId);
            Assert.Equal("Decrypt", ex.Operation);
            Assert.Equal("AES-256", ex.Algorithm);
            Assert.Contains("Decrypt", ex.Message);
            Assert.Contains("AES-256", ex.Message);
            Assert.Contains("bad ciphertext", ex.Message);
        }

        [Fact]
        public void Constructor_WithLabelIdOperationMessageAndInnerException_SetsInnerExceptionAndOperation()
        {
            var inner = new InvalidOperationException("inner cause");
            var ex = new EncryptionException("label-x", "KeyGen", "key failure", inner);

            Assert.Equal("label-x", ex.LabelId);
            Assert.Equal("KeyGen", ex.Operation);
            Assert.Same(inner, ex.InnerException);
            Assert.Contains("KeyGen", ex.Message);
            Assert.Contains("key failure", ex.Message);
        }

        [Fact]
        public void ToString_WithOperation_IncludesOperationPrefix()
        {
            var ex = new EncryptionException("label-1", "Encrypt", "error");

            var result = ex.ToString();

            Assert.Contains("Operation: Encrypt", result);
        }

        [Fact]
        public void ToString_WithOperationAndAlgorithm_IncludesBothPrefixes()
        {
            var ex = new EncryptionException("label-1", "Decrypt", "AES-256", "error");

            var result = ex.ToString();

            Assert.Contains("Operation: Decrypt", result);
            Assert.Contains("Algorithm: AES-256", result);
        }

        [Fact]
        public void ToString_WithNoOperationOrAlgorithm_DoesNotIncludePrefixes()
        {
            var ex = new EncryptionException("plain error");

            var result = ex.ToString();

            Assert.DoesNotContain("Operation:", result);
            Assert.DoesNotContain("Algorithm:", result);
        }

        [Fact]
        public void IsEncryptionException_DerivesFromSensitivityLabelException()
        {
            var ex = new EncryptionException();
            Assert.IsAssignableFrom<SensitivityLabelException>(ex);
        }
    }

    public class InvalidLabelExceptionTests
    {
        [Fact]
        public void DefaultConstructor_SetsDefaultMessage()
        {
            var ex = new InvalidLabelException();

            Assert.Equal("Invalid sensitivity label", ex.Message);
            Assert.Null(ex.ValidationResult);
        }

        [Fact]
        public void Constructor_WithMessage_SetsMessage()
        {
            var ex = new InvalidLabelException("bad label");

            Assert.Equal("bad label", ex.Message);
            Assert.Null(ex.ValidationResult);
        }

        [Fact]
        public void Constructor_WithLabelIdAndMessage_SetsLabelIdAndMessage()
        {
            var ex = new InvalidLabelException("lbl-55", "invalid format");

            Assert.Equal("lbl-55", ex.LabelId);
            Assert.Equal("invalid format", ex.Message);
            Assert.Null(ex.ValidationResult);
        }

        [Fact]
        public void Constructor_WithLabelIdAndValidationResult_SetsValidationResultProperty()
        {
            var vr = ValidationResult.Failure("name is required");
            var ex = new InvalidLabelException("lbl-10", vr);

            Assert.Equal("lbl-10", ex.LabelId);
            Assert.Same(vr, ex.ValidationResult);
            Assert.Contains("name is required", ex.Message);
        }

        [Fact]
        public void Constructor_WithLabelIdValidationResultAndInnerException_SetsAll()
        {
            var vr = ValidationResult.Failure("priority out of range");
            var inner = new ArgumentException("inner");
            var ex = new InvalidLabelException("lbl-20", vr, inner);

            Assert.Equal("lbl-20", ex.LabelId);
            Assert.Same(vr, ex.ValidationResult);
            Assert.Same(inner, ex.InnerException);
            Assert.Contains("priority out of range", ex.Message);
        }

        [Fact]
        public void ToString_WithValidationResultHavingErrors_IncludesValidationErrors()
        {
            var vr = new ValidationResult();
            vr.AddError("Name is required", "Name");
            vr.AddError("Priority is invalid", "Priority");
            var ex = new InvalidLabelException("lbl-30", vr);

            var result = ex.ToString();

            Assert.Contains("Validation Errors:", result);
            Assert.Contains("Name: Name is required", result);
            Assert.Contains("Priority: Priority is invalid", result);
        }

        [Fact]
        public void ToString_WithNoErrors_DoesNotIncludeValidationErrorsSection()
        {
            var ex = new InvalidLabelException("just an error");

            var result = ex.ToString();

            Assert.DoesNotContain("Validation Errors:", result);
        }

        [Fact]
        public void IsInvalidLabelException_DerivesFromSensitivityLabelException()
        {
            var ex = new InvalidLabelException();
            Assert.IsAssignableFrom<SensitivityLabelException>(ex);
        }
    }

    public class LabelNotFoundExceptionTests
    {
        [Fact]
        public void DefaultConstructor_SetsDefaultMessage()
        {
            var ex = new LabelNotFoundException();

            Assert.Equal("Sensitivity label not found", ex.Message);
            Assert.Null(ex.SearchIdentifier);
            Assert.Null(ex.SearchType);
        }

        [Fact]
        public void Constructor_WithIdentifier_SetsSearchIdentifierAndMessage()
        {
            var ex = new LabelNotFoundException("my-label-id");

            Assert.Equal("my-label-id", ex.SearchIdentifier);
            Assert.Null(ex.SearchType);
            Assert.Contains("my-label-id", ex.Message);
        }

        [Fact]
        public void Constructor_WithIdentifierAndSearchType_SetsBothProperties()
        {
            var ex = new LabelNotFoundException("SomeLabel", "Name");

            Assert.Equal("SomeLabel", ex.SearchIdentifier);
            Assert.Equal("Name", ex.SearchType);
            Assert.Contains("SomeLabel", ex.Message);
            Assert.Contains("Name", ex.Message);
        }

        [Fact]
        public void Constructor_WithIdentifierAndInnerException_SetsSearchIdentifierAndInner()
        {
            var inner = new InvalidOperationException("cause");
            var ex = new LabelNotFoundException("label-xyz", inner);

            Assert.Equal("label-xyz", ex.SearchIdentifier);
            Assert.Same(inner, ex.InnerException);
            Assert.Null(ex.SearchType);
        }

        [Fact]
        public void ToString_WithSearchIdentifier_IncludesSearchIdentifierPrefix()
        {
            var ex = new LabelNotFoundException("label-42");

            var result = ex.ToString();

            Assert.Contains("Search Identifier: label-42", result);
        }

        [Fact]
        public void ToString_WithSearchIdentifierAndSearchType_IncludesBothPrefixes()
        {
            var ex = new LabelNotFoundException("SomeLabel", "Name");

            var result = ex.ToString();

            Assert.Contains("Search Identifier: SomeLabel", result);
            Assert.Contains("Search Type: Name", result);
        }

        [Fact]
        public void ToString_WithNoSearchIdentifier_DoesNotIncludePrefix()
        {
            var ex = new LabelNotFoundException();

            var result = ex.ToString();

            Assert.DoesNotContain("Search Identifier:", result);
            Assert.DoesNotContain("Search Type:", result);
        }

        [Fact]
        public void IsLabelNotFoundException_DerivesFromSensitivityLabelException()
        {
            var ex = new LabelNotFoundException();
            Assert.IsAssignableFrom<SensitivityLabelException>(ex);
        }
    }

    public class UnauthorizedLabelAccessExceptionTests
    {
        [Fact]
        public void DefaultConstructor_SetsDefaultMessage()
        {
            var ex = new UnauthorizedLabelAccessException();

            Assert.Equal("Unauthorized access to sensitivity label", ex.Message);
            Assert.Null(ex.UserId);
            Assert.Null(ex.Operation);
        }

        [Fact]
        public void Constructor_WithMessage_SetsMessage()
        {
            var ex = new UnauthorizedLabelAccessException("access denied");

            Assert.Equal("access denied", ex.Message);
            Assert.Null(ex.UserId);
            Assert.Null(ex.Operation);
        }

        [Fact]
        public void Constructor_WithUserIdAndLabelId_SetsUserIdAndLabelId()
        {
            var ex = new UnauthorizedLabelAccessException("user-1", "label-1");

            Assert.Equal("user-1", ex.UserId);
            Assert.Equal("label-1", ex.LabelId);
            Assert.Null(ex.Operation);
            Assert.Contains("user-1", ex.Message);
            Assert.Contains("label-1", ex.Message);
        }

        [Fact]
        public void Constructor_WithUserIdLabelIdAndOperation_SetsAllThreeProperties()
        {
            var ex = new UnauthorizedLabelAccessException("user-2", "label-2", "Read");

            Assert.Equal("user-2", ex.UserId);
            Assert.Equal("label-2", ex.LabelId);
            Assert.Equal("Read", ex.Operation);
            Assert.Contains("user-2", ex.Message);
            Assert.Contains("label-2", ex.Message);
            Assert.Contains("Read", ex.Message);
        }

        [Fact]
        public void Constructor_WithUserIdLabelIdOperationAndInnerException_SetsAllProperties()
        {
            var inner = new InvalidOperationException("inner cause");
            var ex = new UnauthorizedLabelAccessException("user-3", "label-3", "Write", inner);

            Assert.Equal("user-3", ex.UserId);
            Assert.Equal("label-3", ex.LabelId);
            Assert.Equal("Write", ex.Operation);
            Assert.Same(inner, ex.InnerException);
        }

        [Fact]
        public void ToString_WithUserId_IncludesUserIdPrefix()
        {
            var ex = new UnauthorizedLabelAccessException("user-5", "label-5");

            var result = ex.ToString();

            Assert.Contains("User ID: user-5", result);
        }

        [Fact]
        public void ToString_WithUserIdAndOperation_IncludesBothPrefixes()
        {
            var ex = new UnauthorizedLabelAccessException("user-6", "label-6", "Delete");

            var result = ex.ToString();

            Assert.Contains("User ID: user-6", result);
            Assert.Contains("Operation: Delete", result);
        }

        [Fact]
        public void ToString_WithNoUserIdOrOperation_DoesNotIncludePrefixes()
        {
            var ex = new UnauthorizedLabelAccessException("plain message");

            var result = ex.ToString();

            Assert.DoesNotContain("User ID:", result);
            Assert.DoesNotContain("Operation:", result);
        }

        [Fact]
        public void IsUnauthorizedLabelAccessException_DerivesFromSensitivityLabelException()
        {
            var ex = new UnauthorizedLabelAccessException();
            Assert.IsAssignableFrom<SensitivityLabelException>(ex);
        }
    }
}
