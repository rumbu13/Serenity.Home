using HomeAssistant.Client.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serenity.Discovery;
using Serenity.Runtime;

namespace Serenity.Providers.HomeAssistant;

/// <summary>Registers the Home Assistant provider.</summary>
public static class HomeAssistantServiceCollectionExtensions
{
    /// <summary>Registers <see cref="HomeAssistantProvider"/> as an <see cref="IProvider"/>, with the Home Assistant client.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Configures the connection, e.g. by binding <c>Serenity:Providers:HomeAssistant</c>.</param>
    public static IServiceCollection AddHomeAssistantProvider(this IServiceCollection services, Action<HAOptions> configure)
    {
        services.AddHomeAssistantClient(configure);
        services.AddSingleton<IProvider, HomeAssistantProvider>();
        return services;
    }

    /// <summary>Registers <see cref="HomeAssistantConnector"/> as an <see cref="IConnector"/>, with the Home Assistant client.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Configures the connection, e.g. by binding <c>Serenity:Providers:HomeAssistant</c>.</param>
    public static IServiceCollection AddHomeAssistantConnector(this IServiceCollection services, Action<HAOptions> configure)
    {
        services.AddHomeAssistantClient(configure);
        services.AddSingleton<IConnector, HomeAssistantConnector>();
        return services;
    }
}
