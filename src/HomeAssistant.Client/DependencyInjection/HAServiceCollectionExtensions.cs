using System.Net.Http.Headers;
using HomeAssistant.Client;
using HomeAssistant.Client.Configuration;
using HomeAssistant.Client.Transport;
using Microsoft.Extensions.Options;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers the Home Assistant clients.</summary>
public static class HAServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IHAClient"/>, <see cref="IHARestClient"/> and <see cref="IHASupervisorClient"/> as singletons,
    /// plus the named HTTP clients they use.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configureHomeAssistant">Configures <see cref="HAOptions"/>, e.g. by binding the <c>HomeAssistant</c> section.</param>
    /// <param name="configureSupervisor">Configures <see cref="HASupervisorOptions"/>; only needed inside an add-on.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddHomeAssistantClient(
        this IServiceCollection services,
        Action<HAOptions>? configureHomeAssistant = null,
        Action<HASupervisorOptions>? configureSupervisor = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        OptionsBuilder<HAOptions> haOptions = services.AddOptions<HAOptions>();
        if (configureHomeAssistant is not null)
        {
            haOptions.Configure(configureHomeAssistant);
        }

        OptionsBuilder<HASupervisorOptions> supervisorOptions = services.AddOptions<HASupervisorOptions>();
        if (configureSupervisor is not null)
        {
            supervisorOptions.Configure(configureSupervisor);
        }

        services.AddHttpClient(HAHttp.RestClientName, (provider, http) =>
        {
            HAOptions options = provider.GetRequiredService<IOptions<HAOptions>>().Value;
            http.BaseAddress = options.BaseUri;
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.AccessToken);
        });

        services.AddHttpClient(HAHttp.SupervisorClientName, (provider, http) =>
        {
            HASupervisorOptions options = provider.GetRequiredService<IOptions<HASupervisorOptions>>().Value;
            http.BaseAddress = options.BaseUri;

            string? token = string.IsNullOrWhiteSpace(options.SupervisorToken)
                ? Environment.GetEnvironmentVariable("SUPERVISOR_TOKEN")
                : options.SupervisorToken;

            if (!string.IsNullOrWhiteSpace(token))
            {
                http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
        });

        services.AddSingleton<IHARestClient, HARestClient>();
        services.AddSingleton<IHASupervisorClient, HASupervisorClient>();
        services.AddSingleton<IHAClient, HAWebSocketClient>();

        return services;
    }
}
