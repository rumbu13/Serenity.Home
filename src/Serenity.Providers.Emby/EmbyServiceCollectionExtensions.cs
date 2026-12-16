using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Serenity.Discovery;

namespace Serenity.Providers.Emby;

/// <summary>Registers the Emby provider.</summary>
public static class EmbyServiceCollectionExtensions
{
    /// <summary>Registers <see cref="EmbyProvider"/> as an <see cref="IProvider"/>, with its HTTP clients.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Configures the server, e.g. by binding <c>Serenity:Providers:Emby</c>.</param>
    public static IServiceCollection AddEmbyProvider(this IServiceCollection services, Action<EmbyOptions> configure)
    {
        services.AddOptions<EmbyOptions>().Configure(configure);
        services.AddHttpClient(EmbyHttp.Validating);

        // A self-signed certificate on Emby; opt in to skipping validation with IgnoreCertificateErrors.
        services.AddHttpClient(EmbyHttp.Insecure).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
#pragma warning disable CA5359 // Explicit opt-in for a LAN host with a self-signed certificate.
            ServerCertificateCustomValidationCallback = static (_, _, _, _) => true,
#pragma warning restore CA5359
        });

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IProvider, EmbyProvider>();
        return services;
    }
}
