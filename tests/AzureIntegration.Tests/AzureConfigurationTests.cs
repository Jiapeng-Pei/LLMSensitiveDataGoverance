using LLMSensitiveDataGoverance.AzureIntegration;
using Xunit;

namespace AzureIntegration.Tests;

public sealed class AzureConfigurationTests
{
    [Theory]
    [InlineData(null, "deployment")]
    [InlineData("", "deployment")]
    [InlineData("http://offline.invalid", "deployment")]
    [InlineData("not-an-endpoint", "deployment")]
    [InlineData("https://user:secret@offline.invalid", "deployment")]
    [InlineData("https://offline.invalid?secret=value", "deployment")]
    [InlineData("https://offline.invalid#secret", "deployment")]
    [InlineData("https://offline.invalid/openai", "deployment")]
    [InlineData("https://offline.invalid", null)]
    [InlineData("https://offline.invalid", "")]
    [InlineData("https://offline.invalid", " ")]
    [InlineData("https://offline.invalid", "../deployment")]
    [InlineData("https://offline.invalid", "deployment?secret=value")]
    public void MissingOrInvalidEnvironmentFailsBeforeCredentialDiscovery(string? endpoint, string? deployment)
    {
        var values = new Dictionary<string, string?>
        {
            ["AZURE_OPENAI_ENDPOINT"] = endpoint,
            ["AZURE_OPENAI_DEPLOYMENT"] = deployment
        };

        var exception = Assert.Throws<ArgumentException>(() =>
            AzureChatClientOptions.FromEnvironment(name => values.GetValueOrDefault(name)));

        Assert.DoesNotContain("offline.invalid", exception.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("secret@", exception.ToString(), StringComparison.Ordinal);
        Assert.Null(exception.InnerException);
    }

    [Fact]
    public void EnvironmentIsReadThroughAnExplicitReaderWithoutProcessMutation()
    {
        var names = new List<string>();
        var options = AzureChatClientOptions.FromEnvironment(name =>
        {
            names.Add(name);
            return name switch
            {
                "AZURE_OPENAI_ENDPOINT" => "https://offline.invalid/",
                "AZURE_OPENAI_DEPLOYMENT" => "offline-deployment",
                _ => null
            };
        });

        Assert.Null(options.ApiKey);
        Assert.Equal("offline-deployment", options.Deployment);
        Assert.Equal(3, names.Count);
        Assert.Contains("AZURE_OPENAI_ENDPOINT", names);
        Assert.Contains("AZURE_OPENAI_DEPLOYMENT", names);
        Assert.Contains("AZURE_OPENAI_API_KEY", names);
    }

    [Theory]
    [InlineData(-1, 30)]
    [InlineData(4, 30)]
    [InlineData(0, 0)]
    [InlineData(0, -1)]
    [InlineData(0, 301)]
    public void InvalidRetryAndTimeoutBoundsAreRejected(int maxRetries, int timeoutSeconds)
    {
        var options = new AzureChatClientOptions
        {
            Endpoint = "https://offline.invalid",
            Deployment = "offline-deployment",
            ApiKey = "offline-test-key",
            MaxRetries = maxRetries,
            RequestTimeout = TimeSpan.FromSeconds(timeoutSeconds)
        };

        Assert.Throws<ArgumentException>(() => AzureChatClientFactory.Create(options));
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("invalid\r\nkey")]
    public void InvalidExplicitKeysAreRejectedWithoutEchoingTheKey(string key)
    {
        var options = new AzureChatClientOptions
        {
            Endpoint = "https://offline.invalid",
            Deployment = "offline-deployment",
            ApiKey = key
        };

        var exception = Assert.Throws<ArgumentException>(() => AzureChatClientFactory.Create(options));

        Assert.Equal("AZURE_OPENAI_API_KEY is invalid.", exception.Message);
        Assert.Null(exception.InnerException);
    }
}
