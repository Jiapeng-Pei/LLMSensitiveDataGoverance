using System.Collections.Generic;

namespace LLMSensitiveDataGoverance.Core.Models
{
    /// <summary>
    /// Result of content classification
    /// </summary>
    public class ClassificationResult
    {
        /// <summary>
        /// Gets or sets the suggested label ID for the classified content
        /// </summary>
        public string SuggestedLabelId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the confidence score of the classification
        /// </summary>
        public double Confidence { get; set; }

        /// <summary>
        /// Gets or sets the patterns detected in the content
        /// </summary>
        public List<DetectedPattern> DetectedPatterns { get; set; } = new List<DetectedPattern>();

        /// <summary>
        /// Gets or sets the recommended protection settings based on classification
        /// </summary>
        public ProtectionSettings? RecommendedProtections { get; set; }

        /// <summary>
        /// Gets or sets an error message if classification encountered an error
        /// </summary>
        public string? ErrorMessage { get; set; }
    }

    /// <summary>
    /// Result of content analysis for sensitive patterns
    /// </summary>
    public class ContentAnalysisResult
    {
        /// <summary>
        /// Gets or sets the overall confidence score of the analysis
        /// </summary>
        public double ConfidenceScore { get; set; }

        /// <summary>
        /// Gets or sets the list of patterns detected in the content
        /// </summary>
        public List<DetectedPattern> DetectedPatterns { get; set; } = new List<DetectedPattern>();

        /// <summary>
        /// Gets or sets additional metadata from the analysis
        /// </summary>
        public Dictionary<string, object> AnalysisMetadata { get; set; } = new Dictionary<string, object>();
    }

    /// <summary>
    /// Represents a sensitive pattern detected in content
    /// </summary>
    public class DetectedPattern
    {
        /// <summary>
        /// Gets or sets the type of the detected pattern (e.g., SSN, CreditCard, Email)
        /// </summary>
        public string PatternType { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the risk level of the detected pattern (Critical, High, Medium, Low)
        /// </summary>
        public string RiskLevel { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets a human-readable description of the detected pattern
        /// </summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the start index of the match in the original content
        /// </summary>
        public int StartIndex { get; set; }

        /// <summary>
        /// Gets or sets the length of the matched text
        /// </summary>
        public int Length { get; set; }

        /// <summary>
        /// Gets or sets the confidence score for this specific pattern detection
        /// </summary>
        public double Confidence { get; set; }
    }
}
