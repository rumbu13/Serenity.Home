using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Serenity.Runtime;

namespace Serenity.Providers.Proxmox;

/// <summary>
/// Keeps Proxmox Things current by polling <c>cluster/status</c> and <c>cluster/resources</c> on every server (snapshots
/// every tenth poll). A guest on an offline node, or in an unknown state, is unavailable. Commands go to the server
/// that last reported the Thing.
/// </summary>
public sealed class ProxmoxConnector : PollingConnector
{
    private const int SnapshotEvery = 10;

    private readonly ProxmoxOptions _options;
    private readonly List<ProxmoxApi> _servers;
    private readonly Dictionary<string, Location> _locations = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();
    private int _polls;

    /// <summary>Creates the connector.</summary>
    /// <param name="provider">Discovery, run once at start.</param>
    /// <param name="httpClientFactory">HTTP clients.</param>
    /// <param name="options">The servers.</param>
    /// <param name="logger">Logging.</param>
    public ProxmoxConnector(ProxmoxProvider provider, IHttpClientFactory httpClientFactory, IOptions<ProxmoxOptions> options, ILogger<ProxmoxConnector> logger)
        : base(provider, logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
        _servers = [.. _options.Servers.Select(s => new ProxmoxApi(httpClientFactory, s))];
    }

    /// <inheritdoc/>
    protected override string IdPrefix => "pve:";

    /// <inheritdoc/>
    protected override TimeSpan Interval => _options.PollInterval;

    /// <inheritdoc/>
    protected override async Task PollAsync(IThingSink sink, CancellationToken cancellationToken)
    {
        bool snapshots = _polls++ % SnapshotEvery == 0;
        int answered = 0;
        Exception? last = null;

        foreach (ProxmoxApi api in _servers)
        {
            try
            {
                await PollServerAsync(api, sink, snapshots, cancellationToken).ConfigureAwait(false);
                answered++;
            }
            catch (HttpRequestException ex)
            {
                last = ex; // another server of the same cluster may answer for it
            }
        }

        if (answered == 0 && last is not null)
        {
            throw last;
        }
    }

    /// <inheritdoc/>
    public override Task ExecuteAsync(string thingId, string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken)
    {
        Location location;
        lock (_lock)
        {
            if (!_locations.TryGetValue(thingId, out location))
            {
                throw new InvalidOperationException($"{thingId} has not been seen on any Proxmox server yet.");
            }
        }

        if (location.Type == "node")
        {
            return command is "Reboot" or "Shutdown"
                ? location.Api.PostAsync($"nodes/{location.Node}/status", new Dictionary<string, string> { ["command"] = command.ToLowerInvariant() }, cancellationToken)
                : throw Unknown(thingId, command);
        }

        string guest = $"nodes/{location.Node}/{location.Type}/{location.VmId}";
        return command switch
        {
            "Start" or "Stop" or "Reboot" or "Suspend" or "Resume" => location.Api.PostAsync($"{guest}/status/{command.ToLowerInvariant()}", null, cancellationToken),
            "Shutdown" => location.Api.PostAsync(
                $"{guest}/status/shutdown",
                Argument(arguments, 0) is TimeSpan timeout ? new Dictionary<string, string> { ["timeout"] = ((int)timeout.TotalSeconds).ToString(CultureInfo.InvariantCulture) } : null,
                cancellationToken),
            "Snapshot" => location.Api.PostAsync(
                $"{guest}/snapshot",
                new Dictionary<string, string>
                {
                    ["snapname"] = Argument(arguments, 0) as string ?? throw new ArgumentException("A snapshot needs a name."),
                    ["description"] = Argument(arguments, 1) as string ?? string.Empty,
                },
                cancellationToken),
            "Rollback" => location.Api.PostAsync($"{guest}/snapshot/{Uri.EscapeDataString(Argument(arguments, 0) as string ?? string.Empty)}/rollback", null, cancellationToken),
            _ => throw Unknown(thingId, command),
        };
    }

    private async Task PollServerAsync(ProxmoxApi api, IThingSink sink, bool snapshots, CancellationToken cancellationToken)
    {
        JsonElement status = await api.GetAsync("cluster/status", cancellationToken).ConfigureAwait(false);
        JsonElement resources = await api.GetAsync("cluster/resources", cancellationToken).ConfigureAwait(false);
        (string scope, string? cluster) = ProxmoxProvider.Scope(status, api.Server);

        if (cluster is not null && status.EnumerateArray().FirstOrDefault(e => e.Text("type") == "cluster") is { ValueKind: JsonValueKind.Object } c)
        {
            sink.Report(ProxmoxProvider.ClusterId(scope), [Values.Of("Quorate", c.Flag("quorate") ?? false), Values.Of("NodeCount", (int)(c.Number("nodes") ?? 0))]);
        }

        List<JsonElement> items = [.. resources.EnumerateArray()];
        HashSet<string> offlineNodes = new(StringComparer.Ordinal);

        foreach (JsonElement node in items.Where(r => r.Text("type") == "node"))
        {
            string name = node.Text("node") ?? "node";
            string id = ProxmoxProvider.NodeId(scope, name);
            Remember(id, new Location(api, name, "node", 0));
            string state = node.Text("status") ?? "unknown";
            if (state != "online")
            {
                offlineNodes.Add(name);
                sink.Report(id, [Values.Of("Status", state is "offline" ? "offline" : "unknown"), .. Unavailable(id, except: "Status")]);
                continue;
            }

            sink.Report(id,
            [
                Values.Of("Status", "online"),
                Values.Of("Cpu", Math.Round((node.Number("cpu") ?? 0) * 100, 1)),
                Values.Of("CpuCount", (int)(node.Number("maxcpu") ?? 0)),
                Values.Of("Memory", (long)(node.Number("mem") ?? 0)),
                Values.Of("MemoryTotal", (long)(node.Number("maxmem") ?? 0)),
                Values.Of("Uptime", TimeSpan.FromSeconds(node.Number("uptime") ?? 0)),
            ]);
        }

        foreach (JsonElement storage in items.Where(r => r.Text("type") == "storage"))
        {
            string node = storage.Text("node") ?? "node";
            string id = ProxmoxProvider.StorageId(scope, node, storage.Text("storage") ?? "storage");
            if (offlineNodes.Contains(node))
            {
                ReportUnavailable(sink, id);
                continue;
            }

            sink.Report(id,
            [
                Values.Of("Status", storage.Text("status") ?? "unknown"),
                Values.Of("Used", (long)(storage.Number("disk") ?? 0)),
                Values.Of("Total", (long)(storage.Number("maxdisk") ?? 0)),
                Values.Of("Content", storage.Text("content") ?? string.Empty),
            ]);
        }

        foreach (JsonElement guest in items.Where(r => r.Text("type") is "qemu" or "lxc" && r.Number("template") != 1))
        {
            string type = guest.Text("type")!;
            long vmid = (long)(guest.Number("vmid") ?? 0);
            string node = guest.Text("node") ?? "node";
            string id = ProxmoxProvider.GuestId(scope, type, vmid);
            Remember(id, new Location(api, node, type, vmid));

            string state = guest.Text("status") ?? "unknown";
            if (offlineNodes.Contains(node) || state is not ("running" or "stopped" or "paused"))
            {
                ReportUnavailable(sink, id);
                continue;
            }

            List<KeyValuePair<string, ThingValue>> values =
            [
                Values.Of("Status", state),
                Values.Of("Cpu", Math.Round((guest.Number("cpu") ?? 0) * 100, 1)),
                Values.Of("CpuCount", (int)(guest.Number("maxcpu") ?? 0)),
                Values.Of("Memory", (long)(guest.Number("mem") ?? 0)),
                Values.Of("MemoryTotal", (long)(guest.Number("maxmem") ?? 0)),
                Values.Of("Disk", (long)(guest.Number("disk") ?? 0)),
                Values.Of("DiskTotal", (long)(guest.Number("maxdisk") ?? 0)),
                Values.Of("NetIn", (long)(guest.Number("netin") ?? 0)),
                Values.Of("NetOut", (long)(guest.Number("netout") ?? 0)),
                Values.Of("Uptime", TimeSpan.FromSeconds(guest.Number("uptime") ?? 0)),
            ];

            if (snapshots)
            {
                values.Add(Values.Of("Snapshots", await SnapshotsAsync(api, node, type, vmid, cancellationToken).ConfigureAwait(false)));
            }

            sink.Report(id, values);
        }
    }

    private static async Task<JsonElement> SnapshotsAsync(ProxmoxApi api, string node, string type, long vmid, CancellationToken cancellationToken)
    {
        JsonElement list = await api.GetAsync($"nodes/{node}/{type}/{vmid}/snapshot", cancellationToken).ConfigureAwait(false);
        return Values.Json(list.ValueKind != JsonValueKind.Array
            ? []
            : list.EnumerateArray()
                .Where(s => s.Text("name") is { } name && name != "current")
                .Select(s => new
                {
                    Name = s.Text("name")!,
                    Description = s.Text("description") is { Length: > 0 } d ? d.Trim() : null,
                    Created = s.Number("snaptime") is { } t ? DateTimeOffset.FromUnixTimeSeconds((long)t) : (DateTimeOffset?)null,
                })
                .OrderBy(s => s.Created)
                .ToList());
    }

    private IEnumerable<KeyValuePair<string, ThingValue>> Unavailable(string thingId, string except) =>
        Things.TryGetValue(thingId, out Discovery.ThingInfo? info)
            ? info.Properties.Where(p => p.Name != except).Select(p => KeyValuePair.Create(p.Name, ThingValue.Unavailable))
            : [];

    private void Remember(string thingId, Location location)
    {
        lock (_lock)
        {
            _locations[thingId] = location;
        }
    }

    private static InvalidOperationException Unknown(string thingId, string command) => new($"{thingId} has no command {command}.");

    private readonly record struct Location(ProxmoxApi Api, string Node, string Type, long VmId);
}
