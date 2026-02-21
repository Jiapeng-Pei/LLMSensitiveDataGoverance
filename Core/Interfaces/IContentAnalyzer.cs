using System.Collections.Generic;
using System.Threading.Tasks;
using LLMSensitiveDataGoverance.Core.Models;

namespace LLMSensitiveDataGoverance.Core.Interfaces
{
    /// <summary>
    /// Defines the contract for content analysis operations.
    /// </summary>
    public interface IContentAnalyzer
    {
        /// <summary>
        /// Analyzes content for sensitive patterns.
        /// </summary>
        /// <param name="content">The content to analyze.</param>
        /// <param name="metadata">Optional metadata to assist with analysis.</param>
        /// <returns>A task representing the analysis result.</returns>
        Task<ContentAnalysisResult> AnalyzeAsync(string content, Dictionary<string, object>? metadata = null);
    }
}
