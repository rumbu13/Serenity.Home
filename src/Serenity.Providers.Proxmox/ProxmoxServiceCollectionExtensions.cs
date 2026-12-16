using Microsoft.Extensions.DependencyInjection;
using Serenity.Discovery;

namespace Serenity.Providers.Proxmox;

/// <summary>Registers the Proxmox provider.</summary>
public static class ProxmoxServiceCollectionExtensions
{
    /// <summary>Registers <see cref="ProxmoxProvider"/> as an <see cref="IProvider"/>, with its HTTP clients.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Configures the servers, e.g. by binding <c>Serenity:Providers:Proxmox</c>.</param>
    public static IServiceCollection AddProxmoxProvider(this IServiceCollection services, Action<ProxmoxOptions> configure)
    {
        services.AddOptions<ProxmoxOptions>().Configure(configure);
        services.AddHttpClient(ProxmoxHttp.Validating);

        // Proxmox ships a self-signed certificate; servers opt in to skipping validation with IgnoreCertificateErrors.
        services.AddHttpClient(ProxmoxHttp.Insecure).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
#pragma warning disable CA5359 // Explicit, per-server opt-in for a LAN host with a self-signed certificate.
            ServerCertificateCustomValidationCallback = static (_, _, _, _) => true,
#pragma warning restore CA5359
        });

        services.AddSingleton<IProvider, ProxmoxProvider>();
        return services;
    }
}
