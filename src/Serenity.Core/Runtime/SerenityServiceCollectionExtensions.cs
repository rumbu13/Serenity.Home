using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Serenity.Automation;
using Serenity.Things;

namespace Serenity.Runtime;

/// <summary>Registers the Serenity runtime.</summary>
public static class SerenityServiceCollectionExtensions
{
    /// <summary>
    /// Registers the runtime, the state store, the registry and the generated model <typeparamref name="TModel"/>.
    /// Connectors are added by each provider (<c>AddHomeAssistantConnector</c>...), automations with <see cref="AddAutomations"/>.
    /// </summary>
    /// <typeparam name="TModel">The generated <c>SerenityModel</c>.</typeparam>
    /// <param name="services">The service collection.</param>
    public static IServiceCollection AddSerenityRuntime<TModel>(this IServiceCollection services)
        where TModel : class
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<StateStore>();
        services.TryAddSingleton(sp => new ThingRegistry(sp.GetRequiredService<StateStore>()));
        services.TryAddSingleton<TModel>();
        services.TryAddSingleton(sp => new ModelHandle(sp.GetRequiredService<TModel>()));
        services.TryAddSingleton<INotifier, LogNotifier>();
        services.TryAddSingleton<AutomationMonitor>();
        services.TryAddSingleton<SerenityRuntime>();
        services.AddHostedService(sp => sp.GetRequiredService<SerenityRuntime>());
        services.AddOptions<LocationOptions>();
        services.TryAddSingleton<Schedule>();
        return services;
    }

    /// <summary>Registers every non-abstract <see cref="IAutomation"/> in the assembly of <typeparamref name="TMarker"/>.</summary>
    /// <typeparam name="TMarker">Any type in the automations assembly.</typeparam>
    /// <param name="services">The service collection.</param>
    public static IServiceCollection AddAutomations<TMarker>(this IServiceCollection services)
    {
        foreach (Type type in typeof(TMarker).Assembly.GetTypes().Where(t => t is { IsAbstract: false, IsInterface: false } && typeof(IAutomation).IsAssignableFrom(t)))
        {
            services.AddSingleton(typeof(IAutomation), type);
        }

        return services;
    }
}
