using System.Text.Json;
using Microsoft.Extensions.Options;
using Serenity.Discovery;

namespace Serenity.Providers.Unifi;

/// <summary>
/// Discovers a UniFi Network console (UDM Pro, Cloud Key, ...): sites and their adopted devices (gateway, switches,
/// access points). Clients are a list property on the site, since they come and go.
/// </summary>
public sealed class UnifiProvider(IHttpClientFactory httpClientFactory, IOptions<UnifiOptions> options) : IProvider
{
    /// <inheritdoc/>
    public string Name => "Unifi";

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ThingInfo>> DiscoverAsync(CancellationToken cancellationToken)
    {
        UnifiApi api = new(httpClientFactory, options.Value);
        List<ThingInfo> things = [];

        foreach (JsonElement site in await api.GetAllAsync("sites", cancellationToken).ConfigureAwait(false))
        {
            string siteId = Text(site, "id")!;
            things.Add(new ThingInfo(SiteId(siteId), Text(site, "name") ?? Text(site, "internalReference") ?? "Site", "site")
            {
                Properties = [new("Clients", UnifiTypes.Clients), new("ClientCount", ValueInfo.Of<int>())],
                Hints = Hints(("reference", Text(site, "internalReference"))),
            });

            foreach (JsonElement overview in await api.GetAllAsync($"sites/{siteId}/devices", cancellationToken).ConfigureAwait(false))
            {
                string deviceId = Text(overview, "id")!;
                JsonElement details = await api.GetAsync($"sites/{siteId}/devices/{deviceId}", cancellationToken).ConfigureAwait(false);
                things.Add(Device(siteId, details.ValueKind == JsonValueKind.Object ? details : overview));
            }
        }

        return things;
    }

    private static ThingInfo Device(string siteId, JsonElement device)
    {
        List<RelationInfo> relations = [new("site", SiteId(siteId))];
        if (device.TryGetProperty("uplink", out JsonElement uplink) && Text(uplink, "deviceId") is { } uplinkId)
        {
            relations.Add(new("uplink", DeviceId(uplinkId)));
        }

        bool hasPoe = device.TryGetProperty("interfaces", out JsonElement interfaces)
            && interfaces.ValueKind == JsonValueKind.Object
            && interfaces.TryGetProperty("ports", out JsonElement ports)
            && ports.EnumerateArray().Any(p => p.TryGetProperty("poe", out JsonElement poe) && poe.ValueKind == JsonValueKind.Object);

        return new ThingInfo(DeviceId(Text(device, "id")!), Text(device, "name") ?? Text(device, "model") ?? "Device", "device")
        {
            Relations = relations,
            Properties =
            [
                new("State", UnifiTypes.DeviceState),
                new("Model", UnifiTypes.Text),
                new("IpAddress", UnifiTypes.Text),
                new("MacAddress", UnifiTypes.Text),
                new("FirmwareVersion", UnifiTypes.Text),
                new("FirmwareUpdatable", ValueInfo.Of<bool>()),
                new("Uptime", ValueInfo.Of<TimeSpan>()),
                new("Cpu", UnifiTypes.Percent),
                new("Memory", UnifiTypes.Percent),
                new("UplinkTxRate", UnifiTypes.BitRate),
                new("UplinkRxRate", UnifiTypes.BitRate),
                new("Ports", UnifiTypes.Ports),
            ],
            Commands = hasPoe
                ? [new("Restart"), new("PowerCyclePort", new NamedValue("Port", ValueInfo.Of<int>()))]
                : [new("Restart")],
            Hints = Hints(
                ("mac", Text(device, "macAddress")?.ToLowerInvariant()),
                ("ip", Text(device, "ipAddress")),
                ("model", Text(device, "model")),
                ("firmware", Text(device, "firmwareVersion"))),
        };
    }

    private static string SiteId(string id) => $"unifi:site/{id}";

    private static string DeviceId(string id) => $"unifi:device/{id}";

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static Dictionary<string, string> Hints(params ReadOnlySpan<(string Key, string? Value)> pairs)
    {
        Dictionary<string, string> hints = new(StringComparer.Ordinal);
        foreach ((string key, string? value) in pairs)
        {
            if (!string.IsNullOrEmpty(value))
            {
                hints[key] = value;
            }
        }

        return hints;
    }
}
