using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Serenity.Runtime;
using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>Registers MQTT entities.</summary>
public static class MqttServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="MqttEntities"/> for automations and, when <see cref="MqttOptions.Host"/> is set, the MQTT
    /// connector. Without a host, automations still start; creating an entity says MQTT is not configured.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Configures the broker, e.g. by binding <c>Serenity:Mqtt</c>.</param>
    public static IServiceCollection AddSerenityMqtt(this IServiceCollection services, Action<MqttOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        MqttOptions probe = new();
        configure(probe);

        services.AddOptions<MqttOptions>().Configure(configure);
        if (string.IsNullOrWhiteSpace(probe.Host))
        {
            services.TryAddSingleton(sp => new MqttEntities(sp.GetRequiredService<ThingRegistry>()));
            return services;
        }

        services.TryAddSingleton<MqttConnector>();
        services.AddSingleton<IConnector>(sp => sp.GetRequiredService<MqttConnector>());
        services.TryAddSingleton(sp => new MqttEntities(sp.GetRequiredService<ThingRegistry>(), sp.GetRequiredService<MqttConnector>()));
        return services;
    }
}
