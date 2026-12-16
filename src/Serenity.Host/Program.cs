using System.Reflection;
using Serenity.Automation;
using Serenity.Automations;
using Serenity.Host.Components;
using Serenity.Host.Ui;
using Serenity.Model;
using Serenity.Mqtt;
using Serenity.Providers.Bnr;
using Serenity.Providers.Emby;
using Serenity.Providers.HomeAssistant;
using Serenity.Providers.Proxmox;
using Serenity.Providers.Unifi;
using Serenity.Runtime;

// appsettings.json next to the binary, wherever the Host is started from (systemd, a shell elsewhere).
WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory });
builder.WebHost.UseUrls(builder.Configuration["Serenity:Ui:Urls"] ?? "http://0.0.0.0:5080");

LogBuffer logBuffer = new();
builder.Logging.AddProvider(logBuffer);
builder.Services.AddSingleton(logBuffer);
builder.Services.AddSingleton<ModelBrowser>();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

// Secrets live in user-secrets on the laptop (any environment) and in the env file on the LXC.
builder.Configuration.AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true);

builder.Services
    .AddSerenityRuntime<SerenityModel>()
    .AddAutomations<AutomationsMarker>()
    .Configure<LocationOptions>(builder.Configuration.GetSection("Serenity:Location"))
    .AddSerenityMqtt(o => builder.Configuration.GetSection("Serenity:Mqtt").Bind(o));

// A connector runs only when its provider is configured.
IConfigurationSection homeAssistant = builder.Configuration.GetSection("Serenity:Providers:HomeAssistant");
if (!string.IsNullOrWhiteSpace(homeAssistant["AccessToken"]))
{
    builder.Services.AddHomeAssistantConnector(o => homeAssistant.Bind(o));
}

IConfigurationSection proxmox = builder.Configuration.GetSection("Serenity:Providers:Proxmox");
if (proxmox.GetSection("Servers").GetChildren().Any())
{
    builder.Services.AddProxmoxConnector(o => proxmox.Bind(o));
}

IConfigurationSection unifi = builder.Configuration.GetSection("Serenity:Providers:Unifi");
if (!string.IsNullOrWhiteSpace(unifi["ApiKey"]))
{
    builder.Services.AddUnifiConnector(o => unifi.Bind(o));
}

IConfigurationSection emby = builder.Configuration.GetSection("Serenity:Providers:Emby");
if (!string.IsNullOrWhiteSpace(emby["ApiKey"]))
{
    builder.Services.AddEmbyConnector(o => emby.Bind(o));
}

IConfigurationSection bnr = builder.Configuration.GetSection("Serenity:Providers:Bnr");
if (bnr.GetValue<bool>("Enabled"))
{
    builder.Services.AddBnrConnector(o => bnr.Bind(o));
}

WebApplication app = builder.Build();
UiAuthentication.Map(app, builder.Configuration["Serenity:Ui:Password"]);
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
await app.RunAsync();
