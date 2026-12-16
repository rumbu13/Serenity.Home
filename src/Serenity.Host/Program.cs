using System.Reflection;
using Serenity.Automation;
using Serenity.Automations;
using Serenity.Model;
using Serenity.Providers.HomeAssistant;
using Serenity.Runtime;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

// Secrets live in user-secrets on the laptop (any environment) and in the env file on the LXC.
builder.Configuration.AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true);

builder.Services
    .AddSerenityRuntime<SerenityModel>()
    .AddAutomations<AutomationsMarker>()
    .Configure<LocationOptions>(builder.Configuration.GetSection("Serenity:Location"));

// A connector runs only when its provider is configured.
IConfigurationSection homeAssistant = builder.Configuration.GetSection("Serenity:Providers:HomeAssistant");
if (!string.IsNullOrWhiteSpace(homeAssistant["AccessToken"]))
{
    builder.Services.AddHomeAssistantConnector(o => homeAssistant.Bind(o));
}

using IHost host = builder.Build();
await host.RunAsync();
