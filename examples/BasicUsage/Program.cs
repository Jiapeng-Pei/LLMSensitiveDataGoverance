using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Services;

var catalog = LabelCatalog.Load(Path.Combine(AppContext.BaseDirectory, "config", "labels.json"));
var policy = new GovernancePolicy(catalog, new ContentDetector(catalog));
var result = policy.Evaluate("Contact demo.person@example.com.", "public", true,
    "demo", new AccessContext(["employees"], "demo"), "mock");
Console.WriteLine($"{result.Action}: {result.Label?.Id}; {result.SafeContent}");
return result.Action == PolicyAction.Redact ? 0 : 1;
