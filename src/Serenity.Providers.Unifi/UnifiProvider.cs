using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Serenity.Discovery;

namespace Serenity.Providers.Unifi;

/// <summary>
/// Discovers a UniFi Network console (UDM Pro, Cloud Key, ...): sites and their adopted devices (gateway, switches,
/// access points), and the clients you named or gave a fixed IP. Every connected client is also in the site's
/// <c>Clients</c> list, since most of them come and go.
/// </summary>
public sealed partial class UnifiProvider(IHttpClientFactory httpClientFactory, IOptions<UnifiOptions> options, ILogger<UnifiProvider> logger) : IProvider
{
    /// <inheritdoc/>
    public string Name => "Unifi";

    /// <inheritdoc/>
    public Serenity.Description.ProviderModel Describe(IReadOnlyList<ThingInfo> things, DateTimeOffset discoveredAt) =>
        UnifiDescriber.Describe(Name, things, discoveredAt);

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

            Dictionary<string, string> deviceByMac = new(StringComparer.OrdinalIgnoreCase);
            foreach (JsonElement overview in await api.GetAllAsync($"sites/{siteId}/devices", cancellationToken).ConfigureAwait(false))
            {
                string deviceId = Text(overview, "id")!;
                JsonElement details = await api.GetAsync($"sites/{siteId}/devices/{deviceId}", cancellationToken).ConfigureAwait(false);
                JsonElement device = details.ValueKind == JsonValueKind.Object ? details : overview;
                things.Add(Device(siteId, device));
                if (Text(device, "macAddress") is { } mac)
                {
                    deviceByMac[mac] = DeviceId(deviceId);
                }
            }

            if (Text(site, "internalReference") is { } reference)
            {
                things.AddRange(await KnownClientsAsync(api, siteId, reference, deviceByMac, cancellationToken).ConfigureAwait(false));
            }
        }

        return things;
    }

    // Known clients come from the classic API: the integration API lists only connected clients and doesn't say
    // which ones you configured. A client is a Thing when you named it or gave it a fixed IP, so offline devices
    // keep their Thing and guests or phones with random MACs don't churn the model.
    private async Task<IEnumerable<ThingInfo>> KnownClientsAsync(
        UnifiApi api, string siteId, string reference, Dictionary<string, string> deviceByMac, CancellationToken cancellationToken)
    {
        List<JsonElement> known, connected;
        try
        {
            known = await api.GetClassicAsync($"s/{reference}/rest/user", cancellationToken).ConfigureAwait(false);
            connected = await api.GetClassicAsync($"s/{reference}/stat/sta", cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            LogClassicApiFailed(logger, ex.Message);
            return [];
        }

        Dictionary<string, JsonElement> connectedByMac = new(StringComparer.OrdinalIgnoreCase);
        foreach (JsonElement client in connected)
        {
            if (Text(client, "mac") is { } mac)
            {
                connectedByMac[mac] = client;
            }
        }

        // Entries with the same name are one device seen with several MACs (Wi-Fi and Ethernet, two NICs, a phone's
        // private MAC), so they become one Thing. The name is the alias, else the hostname, compared by letters and
        // digits only, without diacritics ("Răzvan Laptop", "razvan-laptop"), as they would give the same C# name anyway.
        List<ThingInfo> clients = [];
        IEnumerable<IGrouping<string, JsonElement>> groups = known
            .Where(c => Text(c, "mac") is not null
                && (!string.IsNullOrWhiteSpace(Text(c, "name")) || (c.TryGetProperty("use_fixedip", out JsonElement f) && f.ValueKind == JsonValueKind.True)))
            .GroupBy(c => SameDeviceKey(c, connectedByMac), StringComparer.Ordinal);

        foreach (IGrouping<string, JsonElement> group in groups)
        {
            List<JsonElement> entries = [.. group.OrderBy(c => Text(c, "mac"), StringComparer.OrdinalIgnoreCase)];
            List<string> macs = [.. entries.Select(c => Text(c, "mac")!.ToLowerInvariant())];
            JsonElement live = macs.Select(m => connectedByMac.TryGetValue(m, out JsonElement l) ? l : default).FirstOrDefault(l => l.ValueKind == JsonValueKind.Object);
            clients.Add(Client(siteId, macs, entries, live, deviceByMac));
        }

        return clients;
    }

    // The same name the Thing gets: alias, else the known hostname, else the hostname of the live connection.
    private static string SameDeviceKey(JsonElement client, Dictionary<string, JsonElement> connectedByMac)
    {
        connectedByMac.TryGetValue(Text(client, "mac")!, out JsonElement live);
        string name = new[] { Text(client, "name"), Text(client, "hostname"), Text(live, "hostname") }
            .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? "";
        string key = string.Concat(Diacritics.Strip(name).Where(char.IsLetterOrDigit)).ToUpperInvariant();
        return key.Length > 0 ? "name:" + key : "mac:" + Text(client, "mac")!.ToLowerInvariant();
    }

    private static ThingInfo Client(string siteId, List<string> macs, List<JsonElement> entries, JsonElement live, Dictionary<string, string> deviceByMac)
    {
        List<RelationInfo> relations = [new("site", SiteId(siteId))];
        string? uplinkMac = Text(live, "sw_mac") ?? Text(live, "ap_mac") ?? entries.Select(e => Text(e, "last_uplink_mac")).FirstOrDefault(m => m is not null);
        if (uplinkMac is not null && deviceByMac.TryGetValue(uplinkMac, out string? uplink))
        {
            relations.Add(new("uplink", uplink));
        }

        string? First(string name) => entries.Select(e => Text(e, name)).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
        string? hostname = First("hostname") ?? Text(live, "hostname");

        // The lowest MAC is the Id, so the Thing keeps its Id while that entry exists.
        return new ThingInfo($"unifi:client/{macs[0]}", First("name") ?? hostname ?? macs[0], "client")
        {
            Relations = relations,
            Properties =
            [
                new("Connected", ValueInfo.Of<bool>()),
                new("IpAddress", new ValueInfo.Nullable(UnifiTypes.Text)),
                new("MacAddress", UnifiTypes.Text),
                new("Wired", ValueInfo.Of<bool>()),
                new("LastSeen", new ValueInfo.Nullable(ValueInfo.Of<DateTimeOffset>())),
                new("Blocked", ValueInfo.Of<bool>()),
            ],
            Commands = [new("Block"), new("Unblock"), new("Reconnect")],
            Hints = Hints(
                ("mac", string.Join(",", macs)),
                ("ip", First("fixed_ip") ?? Text(live, "ip")),
                ("hostname", hostname),
                ("manufacturer", First("oui")),
                ("note", First("note"))),
        };
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "UniFi known clients skipped: the classic API failed ({Error}). Devices and the Clients list still work.")]
    private static partial void LogClassicApiFailed(ILogger logger, string error);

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
