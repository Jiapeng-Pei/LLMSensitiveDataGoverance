using LLMSensitiveDataGoverance.Core.Models;
using Xunit;

namespace LLMSensitiveDataGoverance.Core.Tests.Compatibility;

public sealed class ValidationResultTests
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
            new() { Message = "Error one" },
            new() { Message = "Error two" },
            new() { Message = "Error three" }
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
        Assert.Equal("Valid (1 warnings)", result.ToString());
    }

    [Fact]
    public void ToString_WhenValid_ZeroWarnings_ReturnsValidWithZero()
    {
        Assert.Equal("Valid (0 warnings)", ValidationResult.Success().ToString());
    }

    [Fact]
    public void ToString_WhenInvalid_ReturnsInvalidWithMessage()
    {
        Assert.Equal("Invalid: the label name is empty",
            ValidationResult.Failure("the label name is empty").ToString());
    }
}

public sealed class ValidationErrorTests
{
    [Fact]
    public void ToString_WithoutField_ReturnsMessageOnly() =>
        Assert.Equal("Name is required", new ValidationError { Message = "Name is required" }.ToString());

    [Fact]
    public void ToString_WithField_ReturnsFieldColonMessage() =>
        Assert.Equal("Name: Name is required",
            new ValidationError { Message = "Name is required", Field = "Name" }.ToString());

    [Fact]
    public void ToString_WithNullField_ReturnsMessageOnly() =>
        Assert.Equal("Some error", new ValidationError { Message = "Some error", Field = null }.ToString());
}

public sealed class ValidationWarningTests
{
    [Fact]
    public void ToString_WithoutField_ReturnsMessageOnly() =>
        Assert.Equal("Consider adding a description",
            new ValidationWarning { Message = "Consider adding a description" }.ToString());

    [Fact]
    public void ToString_WithField_ReturnsFieldColonMessage() =>
        Assert.Equal("Description: Description is short",
            new ValidationWarning { Message = "Description is short", Field = "Description" }.ToString());

    [Fact]
    public void ToString_WithNullField_ReturnsMessageOnly() =>
        Assert.Equal("Info only", new ValidationWarning { Message = "Info only", Field = null }.ToString());
}
