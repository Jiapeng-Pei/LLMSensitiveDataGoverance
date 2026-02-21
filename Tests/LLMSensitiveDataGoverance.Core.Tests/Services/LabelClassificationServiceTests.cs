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
    public class LabelClassificationServiceTests
    {
        private readonly Mock<ILabelRepository> _mockRepository;
        private readonly Mock<IContentAnalyzer> _mockAnalyzer;
        private readonly LabelClassificationService _service;

        public LabelClassificationServiceTests()
        {
            _mockRepository = new Mock<ILabelRepository>();
            _mockAnalyzer = new Mock<IContentAnalyzer>();
            _service = new LabelClassificationService(_mockRepository.Object, _mockAnalyzer.Object);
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

        private static ContentAnalysisResult CreateAnalysisResult(
            List<DetectedPattern>? patterns = null,
            double confidenceScore = 0.9) =>
            new ContentAnalysisResult
            {
                DetectedPatterns = patterns ?? new List<DetectedPattern>(),
                ConfidenceScore = confidenceScore,
                AnalysisMetadata = new Dictionary<string, object>()
            };

        // ClassifyContentAsync - empty/null content

        [Fact]
        public async Task ClassifyContentAsync_EmptyString_ReturnsPublicDefaultWithHighConfidence()
        {
            var result = await _service.ClassifyContentAsync(string.Empty);

            Assert.Equal("public-default", result.SuggestedLabelId);
            Assert.Equal(0.9, result.Confidence);
        }

        [Fact]
        public async Task ClassifyContentAsync_NullString_ReturnsPublicDefaultWithHighConfidence()
        {
            var result = await _service.ClassifyContentAsync(null!);

            Assert.Equal("public-default", result.SuggestedLabelId);
            Assert.Equal(0.9, result.Confidence);
        }

        // ClassifyContentAsync - pattern-based classification

        [Fact]
        public async Task ClassifyContentAsync_WithCriticalPattern_CallsGetByPriorityRestrictedAndReturnsThatLabelId()
        {
            var restrictedLabel = CreateValidLabel(id: "restricted", name: "Restricted", priority: LabelPriority.Restricted);
            var criticalPattern = new DetectedPattern
            {
                PatternType = "SSN",
                RiskLevel = "Critical",
                Description = "Social Security Number detected",
                Confidence = 0.95
            };
            var analysisResult = CreateAnalysisResult(
                patterns: new List<DetectedPattern> { criticalPattern },
                confidenceScore: 0.95);

            _mockAnalyzer
                .Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>()))
                .ReturnsAsync(analysisResult);
            _mockRepository
                .Setup(r => r.GetByPriorityAsync(LabelPriority.Restricted))
                .ReturnsAsync(new List<SensitivityLabel> { restrictedLabel });

            var result = await _service.ClassifyContentAsync("My SSN is 123-45-6789");

            Assert.Equal("restricted", result.SuggestedLabelId);
            _mockRepository.Verify(r => r.GetByPriorityAsync(LabelPriority.Restricted), Times.Once);
        }

        [Fact]
        public async Task ClassifyContentAsync_WithHighPattern_CallsGetByPriorityHighlyConfidential()
        {
            var highlyConfLabel = CreateValidLabel(
                id: "highly-confidential",
                name: "Highly Confidential",
                priority: LabelPriority.HighlyConfidential);
            var highPattern = new DetectedPattern
            {
                PatternType = "Financial",
                RiskLevel = "High",
                Description = "Financial information detected",
                Confidence = 0.85
            };
            var analysisResult = CreateAnalysisResult(
                patterns: new List<DetectedPattern> { highPattern },
                confidenceScore: 0.85);

            _mockAnalyzer
                .Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>()))
                .ReturnsAsync(analysisResult);
            _mockRepository
                .Setup(r => r.GetByPriorityAsync(LabelPriority.HighlyConfidential))
                .ReturnsAsync(new List<SensitivityLabel> { highlyConfLabel });

            var result = await _service.ClassifyContentAsync("Our salary budget is confidential");

            Assert.Equal("highly-confidential", result.SuggestedLabelId);
            _mockRepository.Verify(r => r.GetByPriorityAsync(LabelPriority.HighlyConfidential), Times.Once);
        }

        [Fact]
        public async Task ClassifyContentAsync_WithMediumPattern_CallsGetByPriorityConfidential()
        {
            var confLabel = CreateValidLabel(
                id: "confidential",
                name: "Confidential",
                priority: LabelPriority.Confidential);
            var mediumPattern = new DetectedPattern
            {
                PatternType = "PersonalData",
                RiskLevel = "Medium",
                Description = "Personal data detected",
                Confidence = 0.75
            };
            var analysisResult = CreateAnalysisResult(
                patterns: new List<DetectedPattern> { mediumPattern },
                confidenceScore: 0.75);

            _mockAnalyzer
                .Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>()))
                .ReturnsAsync(analysisResult);
            _mockRepository
                .Setup(r => r.GetByPriorityAsync(LabelPriority.Confidential))
                .ReturnsAsync(new List<SensitivityLabel> { confLabel });

            var result = await _service.ClassifyContentAsync("Employee name and address included");

            Assert.Equal("confidential", result.SuggestedLabelId);
        }

        [Fact]
        public async Task ClassifyContentAsync_WithLowPattern_CallsGetByPriorityInternal()
        {
            var internalLabel = CreateValidLabel(
                id: "internal",
                name: "Internal",
                priority: LabelPriority.Internal);
            var lowPattern = new DetectedPattern
            {
                PatternType = "Internal",
                RiskLevel = "Low",
                Description = "Internal information detected",
                Confidence = 0.65
            };
            var analysisResult = CreateAnalysisResult(
                patterns: new List<DetectedPattern> { lowPattern },
                confidenceScore: 0.65);

            _mockAnalyzer
                .Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>()))
                .ReturnsAsync(analysisResult);
            _mockRepository
                .Setup(r => r.GetByPriorityAsync(LabelPriority.Internal))
                .ReturnsAsync(new List<SensitivityLabel> { internalLabel });

            var result = await _service.ClassifyContentAsync("Internal company update");

            Assert.Equal("internal", result.SuggestedLabelId);
        }

        [Fact]
        public async Task ClassifyContentAsync_WithNoPatterns_CallsGetByPriorityPublic()
        {
            var publicLabel = CreateValidLabel(
                id: "public",
                name: "Public",
                priority: LabelPriority.Public);
            var analysisResult = CreateAnalysisResult(
                patterns: new List<DetectedPattern>(),
                confidenceScore: 0.90);

            _mockAnalyzer
                .Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>()))
                .ReturnsAsync(analysisResult);
            _mockRepository
                .Setup(r => r.GetByPriorityAsync(LabelPriority.Public))
                .ReturnsAsync(new List<SensitivityLabel> { publicLabel });

            var result = await _service.ClassifyContentAsync("Hello World");

            Assert.Equal("public", result.SuggestedLabelId);
        }

        // ClassifyContentAsync - fallback behavior

        [Fact]
        public async Task ClassifyContentAsync_LabelNotFoundInRepoFallsBackToGetByNameInternal()
        {
            var internalLabel = CreateValidLabel(id: "internal", name: "Internal");
            var highPattern = new DetectedPattern
            {
                PatternType = "Financial",
                RiskLevel = "High",
                Confidence = 0.85
            };
            var analysisResult = CreateAnalysisResult(
                patterns: new List<DetectedPattern> { highPattern },
                confidenceScore: 0.85);

            _mockAnalyzer
                .Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>()))
                .ReturnsAsync(analysisResult);
            _mockRepository
                .Setup(r => r.GetByPriorityAsync(LabelPriority.HighlyConfidential))
                .ReturnsAsync(new List<SensitivityLabel>());  // empty - no labels found
            _mockRepository
                .Setup(r => r.GetByNameAsync("Internal"))
                .ReturnsAsync(internalLabel);

            var result = await _service.ClassifyContentAsync("salary data");

            Assert.Equal("internal", result.SuggestedLabelId);
            _mockRepository.Verify(r => r.GetByNameAsync("Internal"), Times.Once);
        }

        [Fact]
        public async Task ClassifyContentAsync_LabelNotFoundAndNoInternalFallback_ReturnsInternalDefault()
        {
            var highPattern = new DetectedPattern
            {
                PatternType = "Financial",
                RiskLevel = "High",
                Confidence = 0.85
            };
            var analysisResult = CreateAnalysisResult(
                patterns: new List<DetectedPattern> { highPattern },
                confidenceScore: 0.85);

            _mockAnalyzer
                .Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>()))
                .ReturnsAsync(analysisResult);
            _mockRepository
                .Setup(r => r.GetByPriorityAsync(LabelPriority.HighlyConfidential))
                .ReturnsAsync(new List<SensitivityLabel>());
            _mockRepository
                .Setup(r => r.GetByNameAsync("Internal"))
                .ReturnsAsync((SensitivityLabel?)null);

            var result = await _service.ClassifyContentAsync("salary data");

            Assert.Equal("internal-default", result.SuggestedLabelId);
        }

        // ClassifyContentAsync - exception handling

        [Fact]
        public async Task ClassifyContentAsync_WhenExceptionThrown_ReturnsDefaultResultWithErrorMessage()
        {
            _mockAnalyzer
                .Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>()))
                .ThrowsAsync(new InvalidOperationException("Analyzer failure"));

            var result = await _service.ClassifyContentAsync("some content");

            Assert.NotNull(result.ErrorMessage);
            Assert.NotEmpty(result.ErrorMessage);
            Assert.Equal(0.5, result.Confidence);
        }

        // ClassifyContentAsync - DetectedPatterns passed through

        [Fact]
        public async Task ClassifyContentAsync_ReturnsDetectedPatternsFromAnalysis()
        {
            var label = CreateValidLabel(id: "restricted", priority: LabelPriority.Restricted);
            var patterns = new List<DetectedPattern>
            {
                new DetectedPattern { PatternType = "SSN", RiskLevel = "Critical", Confidence = 0.95 },
                new DetectedPattern { PatternType = "CreditCard", RiskLevel = "Critical", Confidence = 0.90 }
            };
            var analysisResult = CreateAnalysisResult(patterns: patterns, confidenceScore: 0.95);

            _mockAnalyzer
                .Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>()))
                .ReturnsAsync(analysisResult);
            _mockRepository
                .Setup(r => r.GetByPriorityAsync(LabelPriority.Restricted))
                .ReturnsAsync(new List<SensitivityLabel> { label });

            var result = await _service.ClassifyContentAsync("SSN: 123-45-6789, CC: 1234-5678-9012-3456");

            Assert.Equal(2, result.DetectedPatterns.Count);
        }

        // ClassifyContentAsync - metadata forwarding

        [Fact]
        public async Task ClassifyContentAsync_PassesMetadataToAnalyzer()
        {
            var label = CreateValidLabel(id: "public", priority: LabelPriority.Public);
            var metadata = new Dictionary<string, object> { { "source", "test" } };
            var analysisResult = CreateAnalysisResult(confidenceScore: 0.90);

            _mockAnalyzer
                .Setup(a => a.AnalyzeAsync(It.IsAny<string>(), metadata))
                .ReturnsAsync(analysisResult);
            _mockRepository
                .Setup(r => r.GetByPriorityAsync(LabelPriority.Public))
                .ReturnsAsync(new List<SensitivityLabel> { label });

            await _service.ClassifyContentAsync("hello world", metadata);

            _mockAnalyzer.Verify(a => a.AnalyzeAsync(It.IsAny<string>(), metadata), Times.Once);
        }

        // DeterminePriority logic via ClassifyContentAsync

        [Fact]
        public async Task ClassifyContentAsync_CriticalTakesPrecedenceOverHigh()
        {
            var restrictedLabel = CreateValidLabel(id: "restricted", priority: LabelPriority.Restricted);
            var patterns = new List<DetectedPattern>
            {
                new DetectedPattern { PatternType = "Financial", RiskLevel = "High" },
                new DetectedPattern { PatternType = "SSN", RiskLevel = "Critical" }
            };
            var analysisResult = CreateAnalysisResult(patterns: patterns, confidenceScore: 0.95);

            _mockAnalyzer
                .Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>()))
                .ReturnsAsync(analysisResult);
            _mockRepository
                .Setup(r => r.GetByPriorityAsync(LabelPriority.Restricted))
                .ReturnsAsync(new List<SensitivityLabel> { restrictedLabel });

            var result = await _service.ClassifyContentAsync("sensitive content");

            // Critical pattern should push to Restricted
            _mockRepository.Verify(r => r.GetByPriorityAsync(LabelPriority.Restricted), Times.Once);
        }
    }
}
