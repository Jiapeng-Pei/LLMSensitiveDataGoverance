using System.Threading.Tasks;
using LLMSensitiveDataGoverance.Core.Models;

namespace LLMSensitiveDataGoverance.Core.Interfaces
{
    /// <summary>
    /// Defines the contract for label formatting operations.
    /// </summary>
    public interface ILabelFormatter
    {
        /// <summary>
        /// Formats content with sensitivity label information including header and footer.
        /// </summary>
        /// <param name="content">The content to format.</param>
        /// <param name="label">The sensitivity label to apply.</param>
        /// <returns>A task representing the formatted content.</returns>
        Task<string> FormatWithLabelAsync(string content, SensitivityLabel label);

        /// <summary>
        /// Creates a compact inline label tag for the given sensitivity label.
        /// </summary>
        /// <param name="label">The sensitivity label.</param>
        /// <returns>A label tag string.</returns>
        string CreateLabelTag(SensitivityLabel label);

        /// <summary>
        /// Strips label formatting from previously formatted content.
        /// </summary>
        /// <param name="formattedContent">The formatted content to strip.</param>
        /// <returns>A task representing the clean content without label formatting.</returns>
        Task<string> StripLabelFormattingAsync(string formattedContent);
    }
}
