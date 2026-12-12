using System.CommandLine;
using System.Text.Json;
using LLMSensitiveDataGoverance.AgentIntegration;
using LLMSensitiveDataGoverance.AzureIntegration;
using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Services;

namespace LLMSensitiveDataGoverance.CLI;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var config = new Option<string>("--config") { DefaultValueFactory = _ => Path.Combine(AppContext.BaseDirectory, "config", "labels.json") };
        var root = new RootCommand("Offline-first LLM data governance reference implementation.");
        root.Options.Add(config);

        var list = new Command("list-labels", "List configured local labels (not a universal Microsoft taxonomy).");
        list.SetAction(parse => Run(() =>
        {
            Write(LabelCatalog.Load(parse.GetValue(config)!).Labels.OrderBy(l => l.Priority));
            return 0;
        }));
        root.Subcommands.Add(list);

        var validate = new Command("validate", "Validate the configured label schema and external mappings.");
        validate.SetAction(parse => Run(() =>
        {
            var catalog = LabelCatalog.Load(parse.GetValue(config)!);
            Write(new { valid = true, policyVersion = catalog.Version, labelCount = catalog.Labels.Count });
            return 0;
        }));
        root.Subcommands.Add(validate);

        var classify = new Command("classify", "Suggest a label from patterns; this command never authorizes model use.");
        var content = new Option<string?>("--content");
        var file = new Option<string?>("--file");
        var source = new Option<string?>("--source") { Description = "Optional display context; never logged or treated as identity." };
        classify.Options.Add(content);
        classify.Options.Add(file);
        classify.Options.Add(source);
        classify.SetAction(parse => Run(() =>
        {
            var text = ReadInput(parse.GetValue(content), parse.GetValue(file));
            var catalog = LabelCatalog.Load(parse.GetValue(config)!);
            var findings = new ContentDetector(catalog).Detect(text);
            var suggested = findings.Select(f => catalog.Find(f.SuggestedLabelId)!).OrderByDescending(l => l.Priority).FirstOrDefault();
            Write(new
            {
                status = suggested is null ? "Unclassified" : "SuggestionOnly",
                suggestedLabelId = suggested?.Id,
                findingTypes = findings.Select(f => f.Type).Distinct().Order().ToArray(),
                allowGrounding = false
            });
            return 0;
        }));
        root.Subcommands.Add(classify);

        var evaluate = new Command("evaluate", "Measure rule detection on a small, fixed synthetic dataset; not model quality.");
        var dataset = new Option<string>("--dataset")
        {
            DefaultValueFactory = _ => Path.Combine(AppContext.BaseDirectory, "config", "evaluation.json")
        };
        evaluate.Options.Add(dataset);
        evaluate.SetAction(parse => Run(() =>
        {
            var catalog = LabelCatalog.Load(parse.GetValue(config)!);
            Write(Evaluation.Run(parse.GetValue(dataset)!, new ContentDetector(catalog)));
            return 0;
        }));
        root.Subcommands.Add(evaluate);

        var demo = new Command("demo", "Run deterministic synthetic scenarios without a network or credentials.");
        demo.SetAction(async (parse, token) => await RunAsync(async () =>
        {
            var catalog = LabelCatalog.Load(parse.GetValue(config)!);
            using var client = new DeterministicChatClient();
            var service = new GovernedGenerationService(new(catalog, new ContentDetector(catalog)), client, "mock");
            foreach (var scenario in DemoScenarios.All)
            {
                var result = await service.GenerateAsync(scenario.Request, token);
                Write(new { scenario = scenario.Name, result.Decision, result.Reason, result.LabelId, result.Provider, result.ProviderCalls, result.Content });
                if (result.Decision != scenario.ExpectedDecision || result.LabelId != scenario.ExpectedLabel ||
                    result.ProviderCalls != scenario.ExpectedCalls)
                    throw new GovernanceException("Demo scenario did not meet its expected outcome.");
            }
            return 0;
        }));
        root.Subcommands.Add(demo);

        var generate = new Command("generate", "Generate using a host-authored request file. CLI identities are demo-only, not authentication.");
        var requestFile = new Option<string>("--request") { Required = true };
        var providerOption = new Option<string>("--provider") { DefaultValueFactory = _ => "mock" };
        generate.Options.Add(requestFile);
        generate.Options.Add(providerOption);
        generate.SetAction(async (parse, token) => await RunAsync(async () =>
        {
            var provider = parse.GetValue(providerOption)!;
            if (provider is not ("mock" or "azure"))
                throw new GovernanceException("Unsupported model provider.");
            var request = JsonSerializer.Deserialize<GenerationRequest>(ReadBoundedFile(parse.GetValue(requestFile)!),
                LabelCatalog.JsonOptions) ?? throw new GovernanceException("Request is empty.");
            var catalog = LabelCatalog.Load(parse.GetValue(config)!);
            using var client = provider == "azure"
                ? AzureChatClientFactory.CreateFromEnvironment() : new DeterministicChatClient();
            var result = await new GovernedGenerationService(new(catalog, new ContentDetector(catalog)), client, provider)
                .GenerateAsync(request, token);
            Write(result);
            return result.Decision == PolicyAction.Deny ? 2 : 0;
        }));
        root.Subcommands.Add(generate);
        var parsed = root.Parse(args);
        if (parsed.Errors.Count > 0)
        {
            Console.Error.WriteLine("Invalid command or arguments. Use --help for supported syntax.");
            return 1;
        }
        return await parsed.InvokeAsync();
    }

    private static string ReadInput(string? content, string? file)
    {
        if ((content is null) == (file is null))
            throw new GovernanceException("Specify exactly one of --content or --file.");
        var result = content ?? ReadBoundedFile(file!);
        if (string.IsNullOrWhiteSpace(result) || result.Length > ContentDetector.MaxContentLength)
            throw new GovernanceException("Content must be nonempty and within the supported length.");
        return result;
    }

    private static string ReadBoundedFile(string path)
    {
        if (new FileInfo(path).Length > 1_000_000)
            throw new GovernanceException("Input file exceeds the supported size.");
        return File.ReadAllText(path);
    }

    private static void Write<T>(T value) => Console.WriteLine(JsonSerializer.Serialize(value, LabelCatalog.JsonOptions));

    private static int Run(Func<int> action) => RunAsync(() => Task.FromResult(action())).GetAwaiter().GetResult();

    private static async Task<int> RunAsync(Func<Task<int>> action)
    {
        try { return await action(); }
        catch (Exception exception) when (exception is GovernanceException or ModelProviderException or JsonException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            // Exception messages may contain raw file or request values.
            Console.Error.WriteLine("Request failed: invalid input, configuration, or inaccessible file.");
            return 1;
        }
    }
}
