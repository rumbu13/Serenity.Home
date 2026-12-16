using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Serenity.Discovery;
using Serenity.Runtime;

namespace Serenity.Providers.Unifi;

/// <summary>Registers the Unifi provider.</summary>
public static class UnifiServiceCollectionExtensions
{
    /// <summary>Registers <see cref="UnifiProvider"/> as an <see cref="IProvider"/>, with its HTTP clients.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Configures the console, e.g. by binding <c>Serenity:Providers:Unifi</c>.</param>
    public static IServiceCollection AddUnifiProvider(this IServiceCollection services, Action<UnifiOptions> configure)
    {
        AddShared(services, configure);
        services.AddSingleton<IProvider, UnifiProvider>();
        return services;
    }

    /// <summary>Registers <see cref="UnifiConnector"/> as an <see cref="IConnector"/>, with its HTTP clients.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Configures the console, e.g. by binding <c>Serenity:Providers:Unifi</c>.</param>
    public static IServiceCollection AddUnifiConnector(this IServiceCollection services, Action<UnifiOptions> configure)
    {
        AddShared(services, configure);
        services.TryAddSingleton<UnifiProvider>();
        services.AddSingleton<IConnector, UnifiConnector>();
        return services;
    }

    private static void AddShared(IServiceCollection services, Action<UnifiOptions> configure)
    {
        services.AddOptions<UnifiOptions>().Configure(configure);
        services.AddHttpClient(UnifiHttp.Validating);

        // UniFi consoles ship a self-signed certificate; opt in to skipping validation with IgnoreCertificateErrors.
        services.AddHttpClient(UnifiHttp.Insecure).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
#pragma warning disable CA5359 // Explicit opt-in for a LAN host with a self-signed certificate.
            ServerCertificateCustomValidationCallback = static (_, _, _, _) => true,
#pragma warning restore CA5359
        });

    }
}
