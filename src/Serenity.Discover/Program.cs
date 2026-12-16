using HomeAssistant.Client.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serenity.Discover;
using Serenity.Discover.Generation;
using Serenity.Discovery;
using Serenity.Providers.HomeAssistant;

// Runs every provider's discovery and regenerates src/Serenity.Model/Generated.
// Usage: dotnet run --project src/Serenity.Discover [-- --output <folder>] [--report <file.html>]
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

ServiceCollection services = new();
services.AddLogging(logging => logging.AddSimpleConsole(o => o.SingleLine = true).SetMinimumLevel(LogLevel.Warning));
services.AddHomeAssistantClient(o => configuration.GetSection("Serenity:Providers:HomeAssistant").Bind(o));
services.AddSingleton<IProvider, HomeAssistantProvider>();

await using ServiceProvider provider = services.BuildServiceProvider();

List<ProviderThings> discovered = [];
foreach (IProvider source in provider.GetServices<IProvider>())
{
    Console.WriteLine($"Discovering {source.Name}...");
    IReadOnlyList<ThingInfo> things = await source.DiscoverAsync(cts.Token);
    Console.WriteLine($"  {things.Count} Things");
    discovered.Add(new ProviderThings(source.Name, things));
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
