using LLMSensitiveDataGoverance.AgentIntegration;
using LLMSensitiveDataGoverance.AgentIntegration.Extensions;
using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Services;
using Microsoft.Extensions.DependencyInjection;

var catalog = LabelCatalog.Load(Path.Combine(AppContext.BaseDirectory, "config", "labels.json"));
var services = new ServiceCollection();
services.AddSensitivityLabelServices(catalog).AddAgentIntegration();
using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
var generator = provider.GetRequiredService<GovernedGenerationService>();
var result = await generator.GenerateAsync(DemoScenarios.All[0].Request);
Console.WriteLine($"{result.Decision}: {result.LabelId}; {result.Content}");
return result.Decision == PolicyAction.Allow ? 0 : 1;
