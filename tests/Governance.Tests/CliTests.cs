using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.Json;
using LLMSensitiveDataGoverance.AgentIntegration;
using LLMSensitiveDataGoverance.CLI;
using LLMSensitiveDataGoverance.Core.Models;
using Xunit;

namespace Governance.Tests;

public sealed class CliTests : IDisposable
{
    private readonly string directory;
    private readonly string config;
    private readonly string assembly;

    public CliTests()
    {
        var root = FindRepositoryRoot();
        directory = Path.Combine(root, "tests", "Governance.Tests", ".artifacts", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        config = Write("labels.json", Fixtures.Json(Fixtures.Configuration()));
        var configuration = typeof(CliTests).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration;
        assembly = Path.Combine(root, "CLI", "bin", configuration, "net10.0",
            Path.GetFileName(typeof(LLMSensitiveDataGoverance.CLI.Program).Assembly.Location));
        Assert.True(File.Exists(Path.ChangeExtension(assembly, ".runtimeconfig.json")),
            "The referenced CLI build must include its runtime configuration.");
        Assert.True(File.Exists(Path.ChangeExtension(assembly, ".deps.json")),
            "The referenced CLI build must include its dependency manifest.");
    }

    [Fact]
    public async Task Help_runs_as_a_real_process_and_describes_supported_commands()
    {
        var result = await Run("--help");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("classify", result.Output, StringComparison.Ordinal);
        Assert.Contains("generate", result.Output, StringComparison.Ordinal);
        Assert.Contains("validate", result.Output, StringComparison.Ordinal);
        Assert.Contains("demo", result.Output, StringComparison.Ordinal);
        Assert.Equal("", result.Error);
    }

    [Fact]
    public async Task Validate_and_list_labels_use_supplied_configuration()
    {
        var validated = await Configured("validate");
        var listed = await Configured("list-labels");

        Assert.Equal(0, validated.ExitCode);
        using var validation = JsonDocument.Parse(validated.Output);
        Assert.True(validation.RootElement.GetProperty("valid").GetBoolean());
        Assert.Equal("test-policy", validation.RootElement.GetProperty("policyVersion").GetString());
        Assert.Equal(4, validation.RootElement.GetProperty("labelCount").GetInt32());
        Assert.Equal(0, listed.ExitCode);
        using var labels = JsonDocument.Parse(listed.Output);
        Assert.Equal(["public", "internal", "confidential", "restricted"],
            labels.RootElement.EnumerateArray().Select(label => label.GetProperty("id").GetString()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Classify_accepts_one_input_and_returns_suggestions_without_raw_content_or_authorization(bool useFile)
    {
        const string raw = "Synthetic contact alice@example.com.";
        var result = useFile
            ? await Configured("classify", "--file", Write("content.txt", raw), "--source", "private-source-marker")
            : await Configured("classify", "--content", raw, "--source", "private-source-marker");

        Assert.Equal(0, result.ExitCode);
        using var json = JsonDocument.Parse(result.Output);
        Assert.Equal("SuggestionOnly", json.RootElement.GetProperty("status").GetString());
        Assert.Equal("confidential", json.RootElement.GetProperty("suggestedLabelId").GetString());
        Assert.False(json.RootElement.GetProperty("allowGrounding").GetBoolean());
        Assert.Contains("Email", json.RootElement.GetProperty("findingTypes").EnumerateArray().Select(item => item.GetString()));
        Assert.DoesNotContain("alice@example.com", result.Combined, StringComparison.Ordinal);
        Assert.DoesNotContain("private-source-marker", result.Combined, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Classify_plain_text_is_unclassified_not_automatically_public()
    {
        var result = await Configured("classify", "--content", "The launch is Monday.");

        Assert.Equal(0, result.ExitCode);
        using var json = JsonDocument.Parse(result.Output);
        Assert.Equal("Unclassified", json.RootElement.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("suggestedLabelId").ValueKind);
        Assert.False(json.RootElement.GetProperty("allowGrounding").GetBoolean());
    }

    [Theory]
    [InlineData("neither")]
    [InlineData("both")]
    [InlineData("empty")]
    [InlineData("oversize")]
    public async Task Classify_rejects_missing_ambiguous_empty_and_oversize_input_without_echoing_it(string input)
    {
        const string raw = "private.person@example.com";
        var arguments = input switch
        {
            "neither" => new[] { "classify" },
            "both" => ["classify", "--content", raw, "--file", Write("content.txt", raw)],
            "empty" => ["classify", "--content", " "],
            "oversize" => ["classify", "--file", Write("content.txt", raw + new string('x', 32_000))],
            _ => throw new InvalidOperationException("Unknown input case.")
        };

        var result = await Configured(arguments);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.DoesNotContain(raw, result.Combined, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Demo_process_runs_every_published_scenario_without_credentials()
    {
        var result = await Configured("demo");

        Assert.Equal(0, result.ExitCode);
        var documents = ParseDocuments(result.Output);
        Assert.Equal(DemoScenarios.All.Count, documents.Length);
        foreach (var scenario in DemoScenarios.All)
        {
            var row = Assert.Single(documents, item => item.GetProperty("scenario").GetString() == scenario.Name);
            Assert.Equal(scenario.ExpectedDecision.ToString(), row.GetProperty("decision").GetString());
            Assert.Equal(scenario.ExpectedLabel, row.GetProperty("labelId").GetString());
            Assert.Equal(scenario.ExpectedCalls, row.GetProperty("providerCalls").GetInt32());
            Assert.Equal("mock", row.GetProperty("provider").GetString());
        }
        Assert.DoesNotContain("demo.person@example.com", result.Combined, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Evaluate_process_reports_known_sample_type_counts_not_occurrence_counts()
    {
        EvaluationSample[] samples =
        [
            new()
            {
                Id = "matching", Content = "alice@example.com, bob@example.com, 212-555-0182.",
                ExpectedTypes = ["Email", "Phone"]
            },
            new() { Id = "unexpected", Content = "SSN 123-45-6789.", ExpectedTypes = [] },
            new() { Id = "missed", Content = "The launch is Monday.", ExpectedTypes = ["PaymentCard"] },
            new() { Id = "negative", Content = "Ordinary synthetic text.", ExpectedTypes = [] }
        ];

        var result = await Configured("evaluate", "--dataset", Write("evaluation.json", Fixtures.Json(samples)));

        Assert.Equal(0, result.ExitCode);
        using var report = JsonDocument.Parse(result.Output);
        Assert.Equal(4, report.RootElement.GetProperty("samples").GetInt32());
        Assert.Equal(2, report.RootElement.GetProperty("truePositives").GetInt32());
        Assert.Equal(1, report.RootElement.GetProperty("falsePositives").GetInt32());
        Assert.Equal(1, report.RootElement.GetProperty("falseNegatives").GetInt32());
        Assert.Equal(2d / 3d, report.RootElement.GetProperty("precision").GetDouble(), precision: 10);
        Assert.Equal(2d / 3d, report.RootElement.GetProperty("recall").GetDouble(), precision: 10);
        Assert.DoesNotContain("alice@example.com", result.Combined, StringComparison.Ordinal);
        Assert.DoesNotContain("123-45-6789", result.Combined, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Evaluate_rejects_empty_dataset_instead_of_reporting_misleading_metrics()
    {
        var result = await Configured("evaluate", "--dataset", Write("evaluation.json", "[]"));

        Assert.NotEqual(0, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("Request failed", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Syntax_errors_are_nonzero_and_never_echo_unrecognized_sensitive_arguments()
    {
        const string raw = "private.person@example.com";
        var result = await Configured("classify", "--content", "Ordinary text.", raw);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.DoesNotContain(raw, result.Combined, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("public", "The launch is Monday.", "Allow", 0, 1)]
    [InlineData("public", "Contact alice@example.com.", "Redact", 0, 1)]
    [InlineData("restricted", "Synthetic restricted document.", "Deny", 2, 0)]
    public async Task Generate_process_enforces_policy_and_machine_readable_exit_codes(
        string label, string content, string decision, int exitCode, int calls)
    {
        var request = Write("request.json", Fixtures.Json(Fixtures.Request(Fixtures.Source(content, label))));

        var result = await Configured("generate", "--request", request);

        Assert.Equal(exitCode, result.ExitCode);
        using var json = JsonDocument.Parse(result.Output);
        Assert.Equal(decision, json.RootElement.GetProperty("decision").GetString());
        Assert.Equal(calls, json.RootElement.GetProperty("providerCalls").GetInt32());
        Assert.Equal("mock", json.RootElement.GetProperty("provider").GetString());
        if (decision == "Deny")
            Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("content").ValueKind);
        if (decision == "Redact")
        {
            Assert.Contains("[REDACTED]", json.RootElement.GetProperty("content").GetString()!, StringComparison.Ordinal);
            Assert.DoesNotContain("alice@example.com", result.Combined, StringComparison.Ordinal);
        }
        Assert.Equal("", result.Error);
    }

    [Fact]
    public async Task Generate_defaults_to_mock_even_when_inherited_azure_settings_are_invalid()
    {
        const string raw = "private.person@example.com";
        const string secret = "synthetic-private-api-key";
        var request = Write("request.json", Fixtures.Json(Fixtures.Request(Fixtures.Source(raw))));
        var environment = new Dictionary<string, string?>
        {
            ["AZURE_OPENAI_ENDPOINT"] = "invalid-private-endpoint",
            ["AZURE_OPENAI_DEPLOYMENT"] = "invalid private deployment",
            ["AZURE_OPENAI_API_KEY"] = secret
        };

        var result = await RunWithEnvironment(environment, "--config", config, "generate", "--request", request);

        Assert.Equal(0, result.ExitCode);
        using var json = JsonDocument.Parse(result.Output);
        Assert.Equal("mock", json.RootElement.GetProperty("provider").GetString());
        Assert.Equal("Redact", json.RootElement.GetProperty("decision").GetString());
        Assert.Equal(1, json.RootElement.GetProperty("providerCalls").GetInt32());
        Assert.Contains("[REDACTED]", json.RootElement.GetProperty("content").GetString()!, StringComparison.Ordinal);
        Assert.DoesNotContain(raw, result.Combined, StringComparison.Ordinal);
        Assert.DoesNotContain(secret, result.Combined, StringComparison.Ordinal);
        Assert.Equal("", result.Error);
    }

    [Fact]
    public async Task Explicit_azure_without_configuration_fails_before_network_use_and_does_not_echo_input()
    {
        const string raw = "private.person@example.com";
        var request = Write("request.json", Fixtures.Json(Fixtures.Request(Fixtures.Source(raw))));
        var environment = new Dictionary<string, string?>
        {
            ["AZURE_OPENAI_ENDPOINT"] = null,
            ["AZURE_OPENAI_DEPLOYMENT"] = null,
            ["AZURE_OPENAI_API_KEY"] = null
        };

        var result = await RunWithEnvironment(environment, "--config", config, "generate", "--request", request,
            "--provider", "azure");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("Request failed", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain(raw, result.Combined, StringComparison.Ordinal);
        Assert.DoesNotContain(request, result.Combined, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unsupported_provider_fails_without_echoing_provider_or_sensitive_request()
    {
        const string raw = "private.person@example.com";
        const string provider = "private.provider@example.com";
        var request = Write("request.json", Fixtures.Json(Fixtures.Request(Fixtures.Source(raw))));

        var result = await Configured("generate", "--request", request, "--provider", provider);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("Request failed", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain(raw, result.Combined, StringComparison.Ordinal);
        Assert.DoesNotContain(provider, result.Combined, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("validate")]
    [InlineData("classify")]
    [InlineData("generate")]
    public async Task Invalid_configuration_never_echoes_source_or_configuration_content(string command)
    {
        const string raw = "private.person@example.com";
        const string secret = "private-configuration-marker";
        var invalidConfig = Write("invalid-labels.json", "{\"unknown\":\"" + secret + "\"}");
        var args = command switch
        {
            "validate" => new[] { command },
            "classify" => [command, "--content", raw],
            "generate" => [command, "--request", Write("request.json", Fixtures.Json(Fixtures.Request(Fixtures.Source(raw))))],
            _ => throw new InvalidOperationException("Unknown command.")
        };

        var result = await Run(["--config", invalidConfig, .. args]);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.DoesNotContain(raw, result.Combined, StringComparison.Ordinal);
        Assert.DoesNotContain(secret, result.Combined, StringComparison.Ordinal);
        Assert.Contains("Request failed", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Generate_requires_request_and_rejects_malformed_request_without_echoing_values()
    {
        var missing = await Configured("generate");
        var malformed = await Configured("generate", "--request", Write("request.json", "{\"prompt\":\"private.person@example.com\""));

        Assert.NotEqual(0, missing.ExitCode);
        Assert.NotEqual(0, malformed.ExitCode);
        Assert.Equal("", malformed.Output);
        Assert.DoesNotContain("private.person@example.com", malformed.Combined, StringComparison.Ordinal);
    }

    private Task<ProcessResult> Configured(params string[] args) => Run(["--config", config, .. args]);

    private Task<ProcessResult> Run(params string[] args) => RunWithEnvironment(null, args);

    private async Task<ProcessResult> RunWithEnvironment(IReadOnlyDictionary<string, string?>? environment, params string[] args)
    {
        var dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        if (string.IsNullOrEmpty(dotnet))
            dotnet = Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT")!, "dotnet.exe");
        var start = new ProcessStartInfo(dotnet)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = directory
        };
        foreach (var name in start.Environment.Keys.Where(name => name.StartsWith("AZURE_OPENAI_", StringComparison.OrdinalIgnoreCase)).ToArray())
            start.Environment.Remove(name);
        if (environment is not null)
        {
            foreach (var (name, value) in environment)
            {
                if (value is null)
                    start.Environment.Remove(name);
                else
                    start.Environment[name] = value;
            }
        }
        start.ArgumentList.Add(assembly);
        foreach (var argument in args)
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("CLI process did not start.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            throw new TimeoutException("CLI process exceeded the test timeout.");
        }
        return new(process.ExitCode, await output, await error);
    }

    private string Write(string name, string content)
    {
        var path = Path.Combine(directory, name);
        File.WriteAllText(path, content);
        return path;
    }

    private static string FindRepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null && !File.Exists(Path.Combine(current.FullName, "LLMSensitiveDataGoverance.slnx")))
            current = current.Parent;
        return current?.FullName ?? throw new InvalidOperationException("Repository root was not found.");
    }

    private static JsonElement[] ParseDocuments(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var offset = 0;
        var documents = new List<JsonElement>();
        while (offset < bytes.Length)
        {
            while (offset < bytes.Length && char.IsWhiteSpace((char)bytes[offset]))
                offset++;
            if (offset == bytes.Length)
                break;
            var reader = new Utf8JsonReader(bytes.AsSpan(offset));
            using var document = JsonDocument.ParseValue(ref reader);
            documents.Add(document.RootElement.Clone());
            offset += checked((int)reader.BytesConsumed);
        }
        return documents.ToArray();
    }

    public void Dispose()
    {
        Directory.Delete(directory, recursive: true);
    }

    private sealed record ProcessResult(int ExitCode, string Output, string Error)
    {
        public string Combined => Output + Error;
    }
}
