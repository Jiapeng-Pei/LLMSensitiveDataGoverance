using System.Text;
using System.Text.RegularExpressions;
using LLMSensitiveDataGoverance.Core.Models;

namespace LLMSensitiveDataGoverance.Core.Services;

public interface IContentDetector
{
    IReadOnlyList<Finding> Detect(string content);
}

public sealed class ContentDetector(LabelCatalog catalog) : IContentDetector
{
    public const int MaxContentLength = 32_000;
    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(200);
    private static readonly Regex Email = Pattern(@"(?<![\w.+-])[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}(?![\w-])");
    private static readonly Regex Ssn = Pattern(@"(?<!\d)(?!000|666|9\d\d)\d{3}-(?!00)\d{2}-(?!0000)\d{4}(?!\d)");
    private static readonly Regex Card = Pattern(@"(?<!\d)(?:\d[ -]?){12,18}\d(?!\d)");
    private static readonly Regex Phone = Pattern(@"(?<!\d)(?:\d{3}-\d{3}-\d{4}|1[3-9]\d{9})(?!\d)");

    public IReadOnlyList<Finding> Detect(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.Length > MaxContentLength)
            throw new GovernanceException("Content exceeds the supported length.");
        try
        {
            var findings = new List<Finding>();
            Add(Email, "Email", catalog.PersonalDataLabelId, true);
            Add(Phone, "Phone", catalog.PersonalDataLabelId, true);
            Add(Ssn, "SSN", catalog.RestrictedDataLabelId, false);
            foreach (Match match in Card.Matches(content))
            {
                if (PassesLuhn(match.Value))
                    findings.Add(new("PaymentCard", match.Index, match.Length, catalog.RestrictedDataLabelId, false));
            }
            return findings;

            void Add(Regex regex, string type, string labelId, bool canRedact)
            {
                foreach (Match match in regex.Matches(content))
                    findings.Add(new(type, match.Index, match.Length, labelId, canRedact));
            }
        }
        catch (RegexMatchTimeoutException)
        {
            throw new GovernanceException("Content detection timed out.");
        }
    }

    public static string Redact(string content, IReadOnlyList<Finding> findings)
    {
        var spans = findings.OrderBy(f => f.Start).ToArray();
        var builder = new StringBuilder();
        var end = 0;
        for (var index = 0; index < spans.Length; index++)
        {
            var start = spans[index].Start;
            var nextEnd = checked(start + spans[index].Length);
            while (index + 1 < spans.Length && spans[index + 1].Start <= nextEnd)
            {
                index++;
                nextEnd = Math.Max(nextEnd, checked(spans[index].Start + spans[index].Length));
            }
            builder.Append(content, end, start - end);
            builder.Append("[REDACTED]");
            end = nextEnd;
        }
        builder.Append(content, end, content.Length - end);
        return builder.ToString();
    }

    private static Regex Pattern(string expression) =>
        new(expression, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Timeout);

    private static bool PassesLuhn(string value)
    {
        var digits = value.Where(char.IsAsciiDigit).Select(c => c - '0').ToArray();
        if (digits.Length is < 13 or > 19 || digits.All(d => d == digits[0]))
            return false;
        var sum = 0;
        for (var index = digits.Length - 1; index >= 0; index--)
        {
            var digit = digits[index] * ((digits.Length - 1 - index) % 2 == 0 ? 1 : 2);
            sum += digit > 9 ? digit - 9 : digit;
        }
        return sum % 10 == 0;
    }
}
