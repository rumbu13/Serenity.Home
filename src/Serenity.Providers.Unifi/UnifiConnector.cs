using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Serenity.Discovery;
using Serenity.Runtime;

namespace Serenity.Providers.Unifi;

/// <summary>
/// Keeps UniFi Things current by polling the console: devices with their latest statistics, the site's connected
/// clients, and (classic API) the known clients that are Things. Commands: device restart, PoE port power cycle,
/// client block/unblock/reconnect.
/// </summary>
public sealed class UnifiConnector : PollingConnector
{
    private static readonly HashSet<string> s_deviceStates =
        ["ONLINE", "OFFLINE", "PENDING_ADOPTION", "UPDATING", "GETTING_READY", "ADOPTING", "DELETING", "CONNECTION_INTERRUPTED", "ISOLATED"];

    private static readonly HashSet<string> s_clientTypes = ["WIRED", "WIRELESS", "VPN", "TELEPORT"];

    private readonly UnifiOptions _options;
    private readonly UnifiApi _api;

    /// <summary>Creates the connector.</summary>
    /// <param name="provider">Discovery, run once at start.</param>
    /// <param name="httpClientFactory">HTTP clients.</param>
    /// <param name="options">The console.</param>
    /// <param name="logger">Logging.</param>
    public UnifiConnector(UnifiProvider provider, IHttpClientFactory httpClientFactory, IOptions<UnifiOptions> options, ILogger<UnifiConnector> logger)
        : base(provider, logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
        _api = new UnifiApi(httpClientFactory, _options);
    }

    /// <inheritdoc/>
    protected override string IdPrefix => "unifi:";

    /// <inheritdoc/>
    protected override TimeSpan Interval => _options.PollInterval;

    /// <inheritdoc/>
    protected override async Task PollAsync(IThingSink sink, CancellationToken cancellationToken)
    {
        foreach (ThingInfo site in Things.Values.Where(t => t.Kind == "site"))
        {
            string siteId = site.Id["unifi:site/".Length..];
            await PollDevicesAsync(sink, siteId, cancellationToken).ConfigureAwait(false);

            List<JsonElement> connected = await _api.GetAllAsync($"sites/{siteId}/clients", cancellationToken).ConfigureAwait(false);
            var clients = connected
                .Where(c => c.Text("type") is { } type && s_clientTypes.Contains(type))
                .Select(c => new
                {
                    Id = c.Text("id") ?? string.Empty,
                    Name = c.Text("name") ?? c.Text("macAddress") ?? string.Empty,
                    Type = c.Text("type")!,
                    MacAddress = c.Text("macAddress")?.ToLowerInvariant(),
                    IpAddress = c.Text("ipAddress"),
                    ConnectedAt = c.Text("connectedAt") is { } at && DateTimeOffset.TryParse(at, out DateTimeOffset t) ? t : (DateTimeOffset?)null,
                    UplinkDeviceId = c.Text("uplinkDeviceId"),
                })
                .ToList();
            sink.Report(site.Id, [Values.Of("Clients", Values.Json(clients)), Values.Of("ClientCount", clients.Count)]);

            if (site.Hints.TryGetValue("reference", out string? reference))
            {
                await PollKnownClientsAsync(sink, site.Id, reference, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc/>
    public override Task ExecuteAsync(string thingId, string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken)
    {
        if (!Things.TryGetValue(thingId, out ThingInfo? thing))
        {
            throw new InvalidOperationException($"{thingId} is not known to the UniFi console.");
        }

        string siteId = thing.Relations.FirstOrDefault(r => r.Name == "site")?.Target["unifi:site/".Length..]
            ?? throw new InvalidOperationException($"{thingId} has no site.");

        if (thing.Kind == "device")
        {
            string deviceId = thingId["unifi:device/".Length..];
            return command switch
            {
                "Restart" => _api.PostAsync($"sites/{siteId}/devices/{deviceId}/actions", new { action = "RESTART" }, classic: false, cancellationToken),
                "PowerCyclePort" => _api.PostAsync(
                    $"sites/{siteId}/devices/{deviceId}/interfaces/ports/{Argument(arguments, 0)}/actions",
                    new { action = "POWER_CYCLE" },
                    classic: false,
                    cancellationToken),
                _ => throw new InvalidOperationException($"{thingId} has no command {command}."),
            };
        }

        string reference = Things[$"unifi:site/{siteId}"].Hints.GetValueOrDefault("reference") ?? "default";
        string[] macs = thing.Hints.GetValueOrDefault("mac")?.Split(',') ?? [];
        string cmd = command switch
        {
            "Block" => "block-sta",
            "Unblock" => "unblock-sta",
            "Reconnect" => "kick-sta",
            _ => throw new InvalidOperationException($"{thingId} has no command {command}."),
        };

        // One Thing can be several MACs (Wi-Fi and Ethernet): act on all of them.
        return Task.WhenAll(macs.Select(mac => _api.PostAsync($"s/{reference}/cmd/stamgr", new { cmd, mac }, classic: true, cancellationToken)));
    }

    private async Task PollDevicesAsync(IThingSink sink, string siteId, CancellationToken cancellationToken)
    {
        foreach (JsonElement overview in await _api.GetAllAsync($"sites/{siteId}/devices", cancellationToken).ConfigureAwait(false))
        {
            string deviceId = overview.Text("id")!;
            string id = $"unifi:device/{deviceId}";
            if (!Things.ContainsKey(id))
            {
                continue;
            }

            JsonElement device = await _api.GetAsync($"sites/{siteId}/devices/{deviceId}", cancellationToken).ConfigureAwait(false);
            JsonElement stats = await _api.GetAsync($"sites/{siteId}/devices/{deviceId}/statistics/latest", cancellationToken).ConfigureAwait(false);
            JsonElement uplink = stats.ValueKind == JsonValueKind.Object && stats.TryGetProperty("uplink", out JsonElement u) ? u : default;
            string? state = device.Text("state");

            sink.Report(id,
            [
                state is not null && s_deviceStates.Contains(state) ? Values.Of("State", state) : KeyValuePair.Create("State", ThingValue.Unknown),
                Values.Of("Model", device.Text("model") ?? string.Empty),
                Values.Of("IpAddress", device.Text("ipAddress") ?? string.Empty),
                Values.Of("MacAddress", device.Text("macAddress")?.ToLowerInvariant() ?? string.Empty),
                Values.Of("FirmwareVersion", device.Text("firmwareVersion") ?? string.Empty),
                Values.Of("FirmwareUpdatable", device.Flag("firmwareUpdatable") ?? false),
                Values.OrUnknown("Uptime", stats.Number("uptimeSec") is { } up ? TimeSpan.FromSeconds(up) : null),
                Values.OrUnknown("Cpu", stats.Number("cpuUtilizationPct")),
                Values.OrUnknown("Memory", stats.Number("memoryUtilizationPct")),
                Values.OrUnknown("UplinkTxRate", uplink.Number("txRateBps") is { } tx ? (long)tx : null),
                Values.OrUnknown("UplinkRxRate", uplink.Number("rxRateBps") is { } rx ? (long)rx : null),
                Values.Of("Ports", Values.Json(Ports(device))),
            ]);
        }
    }

    private async Task PollKnownClientsAsync(IThingSink sink, string siteThingId, string reference, CancellationToken cancellationToken)
    {
        List<JsonElement> known = await _api.GetClassicAsync($"s/{reference}/rest/user", cancellationToken).ConfigureAwait(false);
        List<JsonElement> live = await _api.GetClassicAsync($"s/{reference}/stat/sta", cancellationToken).ConfigureAwait(false);
        Dictionary<string, JsonElement> knownByMac = Index(known);
        Dictionary<string, JsonElement> liveByMac = Index(live);

        foreach (ThingInfo client in Things.Values.Where(t => t.Kind == "client" && t.Relations.Any(r => r.Target == siteThingId)))
        {
            string[] macs = client.Hints.GetValueOrDefault("mac")?.Split(',') ?? [];
            string? connectedMac = macs.FirstOrDefault(liveByMac.ContainsKey);
            JsonElement now = connectedMac is null ? default : liveByMac[connectedMac];
            double? lastSeen = macs
                .SelectMany(m => new[] { liveByMac.GetValueOrDefault(m).Number("last_seen"), knownByMac.GetValueOrDefault(m).Number("last_seen") })
                .Max();

            sink.Report(client.Id,
            [
                Values.Of("Connected", connectedMac is not null),
                Values.Of("IpAddress", now.Text("ip")),
                Values.Of("MacAddress", connectedMac ?? macs.FirstOrDefault() ?? string.Empty),
                Values.Of("Wired", now.Flag("is_wired") ?? false),
                Values.Of("LastSeen", lastSeen is { } seen ? DateTimeOffset.FromUnixTimeSeconds((long)seen) : null),
                Values.Of("Blocked", macs.Any(m => knownByMac.GetValueOrDefault(m).Flag("blocked") == true)),
            ]);
        }
    }

    private static Dictionary<string, JsonElement> Index(List<JsonElement> clients)
    {
        Dictionary<string, JsonElement> byMac = new(StringComparer.OrdinalIgnoreCase);
        foreach (JsonElement client in clients)
        {
            if (client.Text("mac") is { } mac)
            {
                byMac[mac.ToLowerInvariant()] = client;
            }
        }

        return byMac;
    }

    private static List<object> Ports(JsonElement device) =>
        device.ValueKind == JsonValueKind.Object
        && device.TryGetProperty("interfaces", out JsonElement interfaces)
        && interfaces.ValueKind == JsonValueKind.Object
        && interfaces.TryGetProperty("ports", out JsonElement ports)
        && ports.ValueKind == JsonValueKind.Array
            ? [.. ports.EnumerateArray().Select(p =>
            {
                JsonElement poe = p.TryGetProperty("poe", out JsonElement x) ? x : default;
                return (object)new
                {
                    Index = (int)(p.Number("idx") ?? 0),
                    State = p.Text("state") ?? "UNKNOWN",
                    Connector = p.Text("connector"),
                    SpeedMbps = p.Number("speedMbps") is { } s ? (int)s : (int?)null,
                    MaxSpeedMbps = p.Number("maxSpeedMbps") is { } m ? (int)m : (int?)null,
                    PoeEnabled = poe.Flag("enabled"),
                    PoeState = poe.Text("state"),
                };
            })]
            : [];
}
