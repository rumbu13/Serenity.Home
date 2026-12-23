using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serenity.Description;
using Serenity.Discover;
using Serenity.Discover.Generation;
using Serenity.Discovery;
using Serenity.Providers.Bnr;
using Serenity.Providers.Emby;
using Serenity.Providers.HomeAssistant;
using Serenity.Providers.Proxmox;
using Serenity.Providers.Unifi;

// Runs every provider's discovery, writes the public model to model/<provider>.json and regenerates
// src/Serenity.Model/Generated.
// Usage: dotnet run --project src/Serenity.Discover [-- --output <folder>] [--model <folder>] [--report <file.html>]
// Configuration: src/Serenity.Host/appsettings.json, then the Host's user-secrets, then environment variables.
using CancellationTokenSource cts = new();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

string repositoryRoot = RepositoryRoot.Find();

IConfiguration configuration = new ConfigurationBuilder()
    .AddJsonFile(Path.Combine(repositoryRoot, "src", "Serenity.Host", "appsettings.json"), optional: true)
    .AddUserSecrets("serenity-host")
    .AddEnvironmentVariables()
    .AddCommandLine(args)
    .Build();

string output = configuration["output"] ?? Path.Combine(repositoryRoot, "src", "Serenity.Model", "Generated");
string modelFolder = configuration["model"] ?? Path.Combine(repositoryRoot, "model");

ServiceCollection services = new();
services.AddLogging(logging => logging.AddSimpleConsole(o => o.SingleLine = true).SetMinimumLevel(LogLevel.Warning));
// A provider runs only when its section is configured.
IConfigurationSection homeAssistant = configuration.GetSection("Serenity:Providers:HomeAssistant");
if (!string.IsNullOrWhiteSpace(homeAssistant["AccessToken"]))
{
    services.AddHomeAssistantProvider(o => homeAssistant.Bind(o));
}

IConfigurationSection proxmox = configuration.GetSection("Serenity:Providers:Proxmox");
if (proxmox.GetSection("Servers").GetChildren().Any())
{
    services.AddProxmoxProvider(o => proxmox.Bind(o));
}

IConfigurationSection bnr = configuration.GetSection("Serenity:Providers:Bnr");
if (bnr.GetValue<bool>("Enabled"))
{
    services.AddBnrProvider(o => bnr.Bind(o));
}

IConfigurationSection emby = configuration.GetSection("Serenity:Providers:Emby");
if (!string.IsNullOrWhiteSpace(emby["ApiKey"]))
{
    services.AddEmbyProvider(o => emby.Bind(o));
}

IConfigurationSection unifi = configuration.GetSection("Serenity:Providers:Unifi");
if (!string.IsNullOrWhiteSpace(unifi["ApiKey"]))
{
    services.AddUnifiProvider(o => unifi.Bind(o));
}

await using ServiceProvider provider = services.BuildServiceProvider();

if (!provider.GetServices<IProvider>().Any())
{
    Console.Error.WriteLine("No provider is configured. Set Serenity:Providers:<Name> in src/Serenity.Host user-secrets (see README).");
    return 1;
}

List<ProviderThings> discovered = [];
List<ProviderModel> models = [];
DateTimeOffset now = DateTimeOffset.Now;
foreach (IProvider source in provider.GetServices<IProvider>())
{
    Console.WriteLine($"Discovering {source.Name}...");
    IReadOnlyList<ThingInfo> things = await source.DiscoverAsync(cts.Token);
    Console.WriteLine($"  {things.Count} Things");
    discovered.Add(new ProviderThings(source.Name, things));
    models.Add(source.Describe(things, now));
}

// The public model: one JSON file per provider, written even with problems so they can be inspected.
foreach (ProviderModel model in models)
{
    string file = Path.Combine(modelFolder, model.Provider.ToLowerInvariant() + ".json");
    await ModelJson.WriteAsync(file, model, cts.Token);
    Console.WriteLine($"Wrote {Path.GetRelativePath(repositoryRoot, file)} ({model.Things.Count} Things, {model.Things.Sum(t => t.Capabilities.Count)} capabilities)");
}

IReadOnlyList<ModelProblem> problems = ModelValidator.Validate(models);
foreach (ModelProblem problem in problems.OrderByDescending(p => p.Severity))
{
    (problem.Severity == Severity.Error ? Console.Error : Console.Out).WriteLine($"model {problem}");
}

GenerationResult result = ModelGenerator.Generate(discovered, DateTimeOffset.Now);

// The report is written on every run, also (especially) when there are errors.
string report = configuration["report"] ?? Path.Combine(repositoryRoot, "artifacts", "discover", "report.html");
Directory.CreateDirectory(Path.GetDirectoryName(report)!);
await File.WriteAllTextAsync(report, result.Report, cts.Token);

foreach (Diagnostic warning in result.Warnings)
{
    Console.WriteLine($"warning: {warning.Message}");
}

foreach (Diagnostic error in result.Errors)
{
    Console.Error.WriteLine($"error: {error.Message}");
}

if (problems.Any(p => p.Severity == Severity.Error))
{
    Console.Error.WriteLine($"{problems.Count(p => p.Severity == Severity.Error)} model error(s) in the JSON files above.");
}

if (result.HasErrors)
{
    Console.Error.WriteLine($"{result.Errors.Count()} error(s); nothing was written. Report: {new Uri(report)}");
    return 1;
}

GeneratedFiles.Replace(output, result.Files);

foreach (string line in result.Summary)
{
    Console.WriteLine(line);
}

Console.WriteLine($"Wrote {result.Files.Count} files to {output}. Review the diff and commit.");
Console.WriteLine($"Report: {new Uri(report)}");
return 0;
