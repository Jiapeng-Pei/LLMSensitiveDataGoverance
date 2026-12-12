using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Services;
using Xunit;

namespace Governance.Tests;

public sealed class ContentDetectorTests
{
    [Theory]
    [InlineData("Contact (alice.smith+demo@example.com), please.", "Email", "alice.smith+demo@example.com")]
    [InlineData("Call 212-555-0182.", "Phone", "212-555-0182")]
    [InlineData("\u8054\u7cfb\u7535\u8bdd\uff1a13800138000\u3002", "Phone", "13800138000")]
    [InlineData("Card: 4111 1111 1111 1111.", "PaymentCard", "4111 1111 1111 1111")]
    [InlineData("Card: 5555-5555-5555-4444.", "PaymentCard", "5555-5555-5555-4444")]
    [InlineData("SSN (123-45-6789).", "SSN", "123-45-6789")]
    public void Detect_returns_exact_sensitive_span_without_surrounding_punctuation(string text, string type, string expected)
    {
        var finding = Assert.Single(new ContentDetector(Fixtures.Catalog()).Detect(text), finding => finding.Type == type);

        Assert.Equal(expected, text.Substring(finding.Start, finding.Length));
        Assert.Equal(type is "Email" or "Phone", finding.CanRedact);
        Assert.Equal(finding.CanRedact ? "confidential" : "restricted", finding.SuggestedLabelId);
    }

    [Theory]
    [InlineData("4111 1111 1111 1112")]
    [InlineData("0000000000000000")]
    [InlineData("1111111111111111")]
    [InlineData("000-45-6789")]
    [InlineData("666-45-6789")]
    [InlineData("900-45-6789")]
    [InlineData("123-00-6789")]
    [InlineData("123-45-0000")]
    [InlineData("1123-45-6789")]
    [InlineData("123-45-67890")]
    [InlineData("1212-555-0182")]
    [InlineData("138001380001")]
    public void Invalid_checksums_and_numeric_boundaries_do_not_create_findings(string text)
    {
        Assert.Empty(new ContentDetector(Fixtures.Catalog()).Detect(text));
    }

    [Fact]
    public void Redaction_merges_unsorted_overlapping_and_adjacent_spans_without_leaking_suffixes()
    {
        Finding[] findings =
        [
            new("Phone", 5, 5, "confidential", true),
            new("Email", 2, 5, "confidential", true),
            new("Phone", 10, 2, "confidential", true),
            new("Email", 3, 1, "confidential", true)
        ];

        Assert.Equal("ab[REDACTED]mn", ContentDetector.Redact("abcdefghijklmn", findings));
        Assert.Equal("unchanged", ContentDetector.Redact("unchanged", []));
    }

    [Fact]
    public void Content_length_limit_accepts_boundary_and_rejects_larger_input()
    {
        var detector = new ContentDetector(Fixtures.Catalog());

        Assert.Empty(detector.Detect(new string(' ', ContentDetector.MaxContentLength)));
        Assert.Throws<GovernanceException>(() => detector.Detect(new string(' ', ContentDetector.MaxContentLength + 1)));
    }
}
