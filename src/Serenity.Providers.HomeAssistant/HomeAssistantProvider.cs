using HomeAssistant.Client;
using HomeAssistant.Client.Models;
using HomeAssistant.Client.Models.Services;
using Serenity.Discovery;

namespace Serenity.Providers.HomeAssistant;

/// <summary>Discovers everything Home Assistant exposes and reports it in the common representation.</summary>
public sealed class HomeAssistantProvider(IHAClient client) : IProvider
{
    /// <inheritdoc/>
    public string Name => "HomeAssistant";

    public async Task<IReadOnlyList<ThingInfo>> DiscoverAsync(CancellationToken cancellationToken)
    {
        await client.ConnectAsync(cancellationToken).ConfigureAwait(false);

        var floors = client.GetFloorsAsync(cancellationToken).AsTask();
        var areas = client.GetAreasAsync(cancellationToken).AsTask();
        var labels = client.GetLabelsAsync(cancellationToken).AsTask();
        var devices = client.GetDevicesAsync(cancellationToken).AsTask();
        var entities = client.GetEntitiesAsync(cancellationToken).AsTask();
        var states = client.GetStatesAsync(cancellationToken).AsTask();
        var services = client.GetServicesAsync(cancellationToken).AsTask();

        await Task.WhenAll(floors, areas, labels, devices, entities, states, services).ConfigureAwait(false);

        var snapshot = new HASnapshot(
            await floors.ConfigureAwait(false),
            await areas.ConfigureAwait(false),
            await labels.ConfigureAwait(false),
            await devices.ConfigureAwait(false),
            await entities.ConfigureAwait(false),
            await states.ConfigureAwait(false),
            await services.ConfigureAwait(false));

        return HADiscovery.Build(snapshot);
    }

    /// <inheritdoc/>
    public Serenity.Description.ProviderModel Describe(IReadOnlyList<ThingInfo> things, DateTimeOffset discoveredAt) =>
        HADescriber.Describe(Name, things, discoveredAt);
}

/// <summary>Everything fetched from Home Assistant in one discovery run.</summary>
internal sealed record HASnapshot(
    IReadOnlyList<HAFloor> Floors,
    IReadOnlyList<HAArea> Areas,
    IReadOnlyList<HALabel> Labels,
    IReadOnlyList<HADevice> Devices,
    IReadOnlyList<HAEntity> Entities,
    IReadOnlyList<HAEntityState> States,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, HAService>> Services);
