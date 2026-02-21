using System.Collections.Generic;
using System.Threading.Tasks;
using LLMSensitiveDataGoverance.Core.Models;

namespace LLMSensitiveDataGoverance.Core.Interfaces
{
    /// <summary>
    /// Defines the contract for content classification service operations.
    /// </summary>
    public interface ILabelClassificationService
    {
        /// <summary>
        /// Classifies content and returns a classification result with the suggested label.
        /// </summary>
        /// <param name="content">The content to classify.</param>
        /// <param name="metadata">Optional metadata to assist with classification.</param>
        /// <returns>A task representing the classification result.</returns>
        Task<ClassificationResult> ClassifyContentAsync(string content, Dictionary<string, object>? metadata = null);
    }
}
