HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

// M1: register Core, providers, generated model and automations here.

using IHost host = builder.Build();
await host.RunAsync();
