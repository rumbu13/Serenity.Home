using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Serenity.Discovery;
using Serenity.Runtime;

namespace Serenity.Providers.Bnr;

/// <summary>Registers the BNR exchange rate provider.</summary>
public static class BnrServiceCollectionExtensions
{
    /// <summary>Registers <see cref="BnrProvider"/> as an <see cref="IProvider"/>, with its HTTP client.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Configures the feed, e.g. by binding <c>Serenity:Providers:Bnr</c>.</param>
    public static IServiceCollection AddBnrProvider(this IServiceCollection services, Action<BnrOptions> configure)
    {
        services.AddOptions<BnrOptions>().Configure(configure);
        services.AddHttpClient(BnrProvider.HttpClientName);
        services.AddSingleton<IProvider, BnrProvider>();
        return services;
    }

    /// <summary>Registers <see cref="BnrConnector"/> as an <see cref="IConnector"/>, with its HTTP client.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Configures the feed, e.g. by binding <c>Serenity:Providers:Bnr</c>.</param>
    public static IServiceCollection AddBnrConnector(this IServiceCollection services, Action<BnrOptions> configure)
    {
        services.AddOptions<BnrOptions>().Configure(configure);
        services.AddHttpClient(BnrProvider.HttpClientName);
        services.TryAddSingleton<BnrProvider>();
        services.AddSingleton<IConnector, BnrConnector>();
        return services;
    }
}
