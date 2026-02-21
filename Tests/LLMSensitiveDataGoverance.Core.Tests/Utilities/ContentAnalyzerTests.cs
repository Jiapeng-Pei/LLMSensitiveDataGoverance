using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Utilities;
using Xunit;

namespace LLMSensitiveDataGoverance.Core.Tests.Utilities
{
    public class ContentAnalyzerTests
    {
        private readonly ContentAnalyzer _analyzer;

        public ContentAnalyzerTests()
        {
            _analyzer = new ContentAnalyzer();
        }

        // Null / empty content

        [Fact]
        public async Task AnalyzeAsync_EmptyContent_ReturnsResultWithHighConfidenceAndNoPatterns()
        {
            var result = await _analyzer.AnalyzeAsync(string.Empty);

            Assert.NotNull(result);
            Assert.Equal(0.9, result.ConfidenceScore);
            Assert.Empty(result.DetectedPatterns);
        }

        [Fact]
        public async Task AnalyzeAsync_NullContent_ReturnsResultWithHighConfidenceAndNoPatterns()
        {
            var result = await _analyzer.AnalyzeAsync(null!);

            Assert.NotNull(result);
            Assert.Equal(0.9, result.ConfidenceScore);
            Assert.Empty(result.DetectedPatterns);
        }

        // SSN detection

        [Fact]
        public async Task AnalyzeAsync_ContentWithSSN_DetectsSSNPatternWithCriticalRisk()
        {
            var result = await _analyzer.AnalyzeAsync("The employee SSN is 123-45-6789 in the system.");

            var ssnPattern = result.DetectedPatterns.FirstOrDefault(p => p.PatternType == "SSN");
            Assert.NotNull(ssnPattern);
            Assert.Equal("Critical", ssnPattern.RiskLevel);
        }

        [Fact]
        public async Task AnalyzeAsync_ContentWithSSN_ConfidenceIs095()
        {
            var result = await _analyzer.AnalyzeAsync("SSN: 987-65-4321");

            Assert.Equal(0.95, result.ConfidenceScore);
        }

        // Credit card detection

        [Fact]
        public async Task AnalyzeAsync_ContentWithCreditCard_DetectsCreditCardPatternWithCriticalRisk()
        {
            var result = await _analyzer.AnalyzeAsync("Card number: 1234-5678-9012-3456");

            var ccPattern = result.DetectedPatterns.FirstOrDefault(p => p.PatternType == "CreditCard");
            Assert.NotNull(ccPattern);
            Assert.Equal("Critical", ccPattern.RiskLevel);
        }

        [Fact]
        public async Task AnalyzeAsync_ContentWithCreditCard_ReturnsHighConfidence()
        {
            var result = await _analyzer.AnalyzeAsync("CC: 1234-5678-9012-3456");

            Assert.Equal(0.95, result.ConfidenceScore);
        }

        // Email detection

        [Fact]
        public async Task AnalyzeAsync_ContentWithEmail_DetectsEmailPatternWithLowRisk()
        {
            var result = await _analyzer.AnalyzeAsync("Contact us at test@example.com for information.");

            var emailPattern = result.DetectedPatterns.FirstOrDefault(p => p.PatternType == "Email");
            Assert.NotNull(emailPattern);
            Assert.Equal("Low", emailPattern.RiskLevel);
        }

        // Phone detection

        [Fact]
        public async Task AnalyzeAsync_ContentWithPhone_DetectsPhonePatternWithMediumRisk()
        {
            var result = await _analyzer.AnalyzeAsync("Call us at 555-123-4567.");

            var phonePattern = result.DetectedPatterns.FirstOrDefault(p => p.PatternType == "Phone");
            Assert.NotNull(phonePattern);
            Assert.Equal("Medium", phonePattern.RiskLevel);
        }

        // Financial keyword detection

        [Fact]
        public async Task AnalyzeAsync_ContentWithSalaryKeyword_DetectsFinancialPatternWithHighRisk()
        {
            var result = await _analyzer.AnalyzeAsync("The employee salary has been updated.");

            var financialPattern = result.DetectedPatterns.FirstOrDefault(p => p.PatternType == "Financial");
            Assert.NotNull(financialPattern);
            Assert.Equal("High", financialPattern.RiskLevel);
        }

        [Theory]
        [InlineData("wage")]
        [InlineData("income")]
        [InlineData("revenue")]
        [InlineData("profit")]
        [InlineData("budget")]
        public async Task AnalyzeAsync_ContentWithFinancialKeyword_DetectsFinancialPattern(string keyword)
        {
            var result = await _analyzer.AnalyzeAsync($"The {keyword} information is included here.");

            var financialPattern = result.DetectedPatterns.FirstOrDefault(p => p.PatternType == "Financial");
            Assert.NotNull(financialPattern);
            Assert.Equal("High", financialPattern.RiskLevel);
        }

        // Confidential keyword detection

        [Fact]
        public async Task AnalyzeAsync_ContentWithConfidentialKeyword_DetectsConfidentialPatternWithHighRisk()
        {
            var result = await _analyzer.AnalyzeAsync("This document is confidential.");

            var confPattern = result.DetectedPatterns.FirstOrDefault(p => p.PatternType == "Confidential");
            Assert.NotNull(confPattern);
            Assert.Equal("High", confPattern.RiskLevel);
        }

        [Theory]
        [InlineData("secret")]
        [InlineData("private")]
        [InlineData("proprietary")]
        [InlineData("classified")]
        public async Task AnalyzeAsync_ContentWithConfidentialKeywords_DetectsConfidentialPattern(string keyword)
        {
            var result = await _analyzer.AnalyzeAsync($"This is {keyword} information.");

            var confPattern = result.DetectedPatterns.FirstOrDefault(p => p.PatternType == "Confidential");
            Assert.NotNull(confPattern);
            Assert.Equal("High", confPattern.RiskLevel);
        }

        // Internal keyword detection

        [Fact]
        public async Task AnalyzeAsync_ContentWithInternalKeyword_DetectsInternalPatternWithLowRisk()
        {
            var result = await _analyzer.AnalyzeAsync("This is an internal memo.");

            var internalPattern = result.DetectedPatterns.FirstOrDefault(p => p.PatternType == "Internal");
            Assert.NotNull(internalPattern);
            Assert.Equal("Low", internalPattern.RiskLevel);
        }

        // Clean content

        [Fact]
        public async Task AnalyzeAsync_CleanContent_ReturnsNoPatternsAndHighConfidence()
        {
            var result = await _analyzer.AnalyzeAsync("Hello, welcome to our website!");

            Assert.NotNull(result);
            Assert.Empty(result.DetectedPatterns);
            Assert.Equal(0.90, result.ConfidenceScore);
        }

        // Confidence scoring

        [Fact]
        public async Task AnalyzeAsync_CriticalContent_Returns095Confidence()
        {
            var result = await _analyzer.AnalyzeAsync("SSN: 123-45-6789");

            Assert.Equal(0.95, result.ConfidenceScore);
        }

        [Fact]
        public async Task AnalyzeAsync_HighRiskContent_Returns085Confidence()
        {
            var result = await _analyzer.AnalyzeAsync("The financial salary data is here.");

            Assert.Equal(0.85, result.ConfidenceScore);
        }

        [Fact]
        public async Task AnalyzeAsync_MediumRiskOnlyContent_Returns075Confidence()
        {
            // Phone matches Medium, not High or Critical
            var result = await _analyzer.AnalyzeAsync("Call 555-123-4567");

            Assert.Equal(0.75, result.ConfidenceScore);
        }

        // Metadata

        [Fact]
        public async Task AnalyzeAsync_WithMetadata_IncludesMetadataInResult()
        {
            var metadata = new Dictionary<string, object> { { "source", "unit-test" } };

            var result = await _analyzer.AnalyzeAsync("Some content", metadata);

            Assert.NotNull(result.AnalysisMetadata);
            Assert.True(result.AnalysisMetadata.ContainsKey("Input_source"));
            Assert.Equal("unit-test", result.AnalysisMetadata["Input_source"]);
        }

        [Fact]
        public async Task AnalyzeAsync_WithoutMetadata_AnalysisMetadataContainsContentLength()
        {
            const string content = "Hello World";

            var result = await _analyzer.AnalyzeAsync(content);

            Assert.True(result.AnalysisMetadata.ContainsKey("ContentLength"));
            Assert.Equal(content.Length, (int)result.AnalysisMetadata["ContentLength"]);
        }

        // Multiple patterns

        [Fact]
        public async Task AnalyzeAsync_ContentWithMultiplePatternTypes_DetectsAllPatterns()
        {
            var result = await _analyzer.AnalyzeAsync(
                "Email: test@example.com, SSN: 123-45-6789, salary data is confidential");

            var patternTypes = result.DetectedPatterns.Select(p => p.PatternType).ToHashSet();
            Assert.Contains("Email", patternTypes);
            Assert.Contains("SSN", patternTypes);
        }

        // Pattern properties

        [Fact]
        public async Task AnalyzeAsync_DetectedPattern_HasValidStartIndexAndLength()
        {
            const string content = "The SSN 123-45-6789 is here.";

            var result = await _analyzer.AnalyzeAsync(content);

            var ssnPattern = result.DetectedPatterns.FirstOrDefault(p => p.PatternType == "SSN");
            Assert.NotNull(ssnPattern);
            Assert.True(ssnPattern.StartIndex >= 0);
            Assert.True(ssnPattern.Length > 0);
        }

        [Fact]
        public async Task AnalyzeAsync_DetectedPattern_HasDescription()
        {
            var result = await _analyzer.AnalyzeAsync("Contact: test@example.com");

            var emailPattern = result.DetectedPatterns.FirstOrDefault(p => p.PatternType == "Email");
            Assert.NotNull(emailPattern);
            Assert.NotEmpty(emailPattern.Description);
        }
    }
}
