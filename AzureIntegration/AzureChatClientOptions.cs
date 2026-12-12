namespace LLMSensitiveDataGoverance.AzureIntegration;

public sealed class AzureChatClientOptions
{
    public required string Endpoint { get; init; }
    public required string Deployment { get; init; }
    public string? ApiKey { get; init; }
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(30);
    public int MaxRetries { get; init; } = 2;

    public static AzureChatClientOptions FromEnvironment(Func<string, string?>? readEnvironment = null)
    {
        readEnvironment ??= Environment.GetEnvironmentVariable;
        var key = readEnvironment("AZURE_OPENAI_API_KEY");
        var options = new AzureChatClientOptions
        {
            Endpoint = readEnvironment("AZURE_OPENAI_ENDPOINT") ?? "",
            Deployment = readEnvironment("AZURE_OPENAI_DEPLOYMENT") ?? "",
            ApiKey = string.IsNullOrWhiteSpace(key) ? null : key
        };
        options.Validate();
        return options;
    }

    internal Uri Validate()
    {
        if (!Uri.TryCreate(Endpoint, UriKind.Absolute, out var endpoint) ||
            endpoint.Scheme != Uri.UriSchemeHttps ||
            string.IsNullOrEmpty(endpoint.Host) ||
            !string.IsNullOrEmpty(endpoint.UserInfo) ||
            !string.IsNullOrEmpty(endpoint.Query) ||
            !string.IsNullOrEmpty(endpoint.Fragment) ||
            endpoint.AbsolutePath != "/")
            throw new ArgumentException("AZURE_OPENAI_ENDPOINT must be an absolute HTTPS service root without credentials, query, or fragment.");

        if (string.IsNullOrWhiteSpace(Deployment) || Deployment.Length > 128 ||
            Deployment.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_' or '.')))
            throw new ArgumentException("AZURE_OPENAI_DEPLOYMENT must be a deployment name containing only letters, digits, hyphens, underscores, or periods.");

        if (ApiKey is not null && (string.IsNullOrWhiteSpace(ApiKey) || ApiKey.Any(char.IsControl)))
            throw new ArgumentException("AZURE_OPENAI_API_KEY is invalid.");

        if (RequestTimeout <= TimeSpan.Zero || RequestTimeout > TimeSpan.FromMinutes(5))
            throw new ArgumentException("RequestTimeout must be positive and no greater than five minutes.");
        if (MaxRetries is < 0 or > 3)
            throw new ArgumentException("MaxRetries must be between zero and three.");
        return endpoint;
    }
}
