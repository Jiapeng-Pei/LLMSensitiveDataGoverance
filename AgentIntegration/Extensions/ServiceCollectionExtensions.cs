using LLMSensitiveDataGoverance.Core.Services;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LLMSensitiveDataGoverance.AgentIntegration.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSensitivityLabelServices(this IServiceCollection services, LabelCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        services.AddSingleton(catalog);
        services.AddSingleton<IExternalLabelResolver>(catalog);
        services.AddSingleton<IContentDetector, ContentDetector>();
        services.AddSingleton<GovernancePolicy>();
        return services;
    }

    public static IServiceCollection AddAgentIntegration(this IServiceCollection services)
    {
        services.AddSingleton<IChatClient, DeterministicChatClient>();
        services.AddSingleton(provider => new GovernedGenerationService(
            provider.GetRequiredService<GovernancePolicy>(), provider.GetRequiredService<IChatClient>(), "mock"));
        return services;
    }
}
