using System.Text.Json;
using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Services;

namespace LLMSensitiveDataGoverance.CLI;

public sealed record EvaluationSample
{
    public required string Id { get; init; }
    public required string Content { get; init; }
    public required string[] ExpectedTypes { get; init; }
}

public sealed record EvaluationReport(
    string Scope, int Samples, int TruePositives, int FalsePositives, int FalseNegatives,
    double Precision, double Recall);

public static class Evaluation
{
    public static EvaluationReport Run(string path, IContentDetector detector)
    {
        if (new FileInfo(path).Length > 1_000_000)
            throw new GovernanceException("Evaluation dataset exceeds the supported size.");
        var samples = JsonSerializer.Deserialize<EvaluationSample[]>(File.ReadAllText(path), LabelCatalog.JsonOptions)
            ?? throw new GovernanceException("Evaluation dataset is empty.");
        if (samples.Length == 0 || samples.Any(s => s is null || string.IsNullOrWhiteSpace(s.Id) ||
            s.Content is null || s.ExpectedTypes is null || s.ExpectedTypes.Any(string.IsNullOrWhiteSpace)) ||
            samples.Select(s => s.Id).Distinct().Count() != samples.Length)
            throw new GovernanceException("Evaluation dataset contains invalid samples.");

        var truePositives = 0;
        var falsePositives = 0;
        var falseNegatives = 0;
        foreach (var sample in samples)
        {
            var actual = detector.Detect(sample.Content).Select(f => f.Type).ToHashSet(StringComparer.Ordinal);
            var expected = sample.ExpectedTypes.ToHashSet(StringComparer.Ordinal);
            truePositives += actual.Intersect(expected).Count();
            falsePositives += actual.Except(expected).Count();
            falseNegatives += expected.Except(actual).Count();
        }
        return new("Fixed synthetic rule-detection fixtures only; not production accuracy or model quality.",
            samples.Length, truePositives, falsePositives, falseNegatives,
            truePositives + falsePositives == 0 ? 0 : (double)truePositives / (truePositives + falsePositives),
            truePositives + falseNegatives == 0 ? 0 : (double)truePositives / (truePositives + falseNegatives));
    }
}
