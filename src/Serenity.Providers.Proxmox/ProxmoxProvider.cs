using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Serenity.Discovery;

namespace Serenity.Providers.Proxmox;

/// <summary>
/// Discovers Proxmox VE: clusters, nodes, virtual machines, containers, storage, pools and tags, from one or more servers.
/// </summary>
/// <remarks>
/// Ids are scoped by the cluster name, or by the node name for a standalone server (<c>pve:home/lxc/105</c>), so two
/// standalone servers never collide, a guest keeps its id when it migrates inside a cluster, and two servers of the same
/// cluster report everything once.
/// </remarks>
public sealed partial class ProxmoxProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<ProxmoxOptions> options,
    ILogger<ProxmoxProvider> logger) : IProvider
{
    /// <inheritdoc/>
    public string Name => "Proxmox";

    /// <inheritdoc/>
    public Serenity.Description.ProviderModel Describe(IReadOnlyList<ThingInfo> things, DateTimeOffset discoveredAt) =>
        ProxmoxDescriber.Describe(Name, things, discoveredAt);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ThingInfo>> DiscoverAsync(CancellationToken cancellationToken)
    {
        Dictionary<string, ThingInfo> things = new(StringComparer.Ordinal);

        foreach (ProxmoxServerOptions server in options.Value.Servers)
        {
            ProxmoxApi api = new(httpClientFactory, server);
            foreach (ThingInfo thing in await DiscoverServerAsync(api, cancellationToken).ConfigureAwait(false))
            {
                things.TryAdd(thing.Id, thing); // a cluster seen through several of its servers is reported once
            }
        }

        return [.. things.Values];
    }

    private async Task<List<ThingInfo>> DiscoverServerAsync(ProxmoxApi api, CancellationToken cancellationToken)
    {
        JsonElement status = await api.GetAsync("cluster/status", cancellationToken).ConfigureAwait(false);
        JsonElement resources = await api.GetAsync("cluster/resources", cancellationToken).ConfigureAwait(false);

        (string scope, string? cluster) = Scope(status, api.Server);

        List<ThingInfo> things = [];
        if (cluster is not null)
        {
            things.Add(new ThingInfo(ClusterId(scope), cluster, "cluster")
            {
                Properties = [new("Quorate", ProxmoxTypes.Flag), new("NodeCount", ProxmoxTypes.Count)],
            });
        }

        List<JsonElement> items = [.. resources.EnumerateArray()];
        foreach (JsonElement node in items.Where(r => Text(r, "type") == "node"))
        {
            things.Add(Node(scope, cluster, node));
        }

        foreach (JsonElement storage in items.Where(r => Text(r, "type") == "storage"))
        {
            things.Add(Storage(scope, storage));
        }

        HashSet<string> tags = new(StringComparer.Ordinal);
        HashSet<string> pools = new(StringComparer.Ordinal);

        foreach (JsonElement guest in items.Where(r => Text(r, "type") is "qemu" or "lxc" && Number(r, "template") != 1))
        {
            Dictionary<string, string> hints = await GuestHintsAsync(api, guest, cancellationToken).ConfigureAwait(false);
            ThingInfo thing = Guest(scope, guest, hints);
            things.Add(thing);

            tags.UnionWith(thing.Relations.Where(r => r.Name == "tag").Select(r => r.Target));
            pools.UnionWith(thing.Relations.Where(r => r.Name == "pool").Select(r => r.Target));
        }

        // Tags and pools as Things, so relations resolve; the generator turns tags into labels.
        things.AddRange(tags.Select(id => new ThingInfo(id, id[(id.LastIndexOf('/') + 1)..], "tag")));
        things.AddRange(pools.Select(id => new ThingInfo(id, id[(id.LastIndexOf('/') + 1)..], "pool")));

        return things;
    }

    private static ThingInfo Node(string scope, string? cluster, JsonElement node)
    {
        string name = Text(node, "node") ?? Text(node, "name") ?? "node";
        return new ThingInfo(NodeId(scope, name), name, "node")
        {
            Relations = cluster is null ? [] : [new RelationInfo("cluster", ClusterId(scope))],
            Properties =
            [
                new("Status", ProxmoxTypes.NodeStatus),
                new("Cpu", ProxmoxTypes.Percent),
                new("CpuCount", ProxmoxTypes.Count),
                new("Memory", ProxmoxTypes.Bytes),
                new("MemoryTotal", ProxmoxTypes.Bytes),
                new("Uptime", ProxmoxTypes.Duration),
            ],
            Commands = [new("Reboot"), new("Shutdown")],
        };
    }

    private static ThingInfo Storage(string scope, JsonElement storage)
    {
        string node = Text(storage, "node") ?? "node";
        string name = Text(storage, "storage") ?? "storage";
        return new ThingInfo(StorageId(scope, node, name), name, "storage")
        {
            Relations = [new RelationInfo("node", NodeId(scope, node))],
            Properties =
            [
                new("Status", ProxmoxTypes.Text),
                new("Used", ProxmoxTypes.Bytes),
                new("Total", ProxmoxTypes.Bytes),
                new("Content", ProxmoxTypes.Text),
            ],
            Hints = Hints(("type", Text(storage, "plugintype")), ("shared", Number(storage, "shared") == 1 ? "true" : null)),
        };
    }

    private static ThingInfo Guest(string scope, JsonElement guest, Dictionary<string, string> hints)
    {
        string type = Text(guest, "type")!;
        long vmid = Number(guest, "vmid") ?? 0;
        string node = Text(guest, "node") ?? "node";

        List<RelationInfo> relations = [new("node", NodeId(scope, node))];
        if (Text(guest, "pool") is { Length: > 0 } pool)
        {
            relations.Add(new("pool", $"pve:{scope}/pool/{pool}"));
        }

        foreach (string tag in (Text(guest, "tags") ?? string.Empty).Split([';', ',', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            relations.Add(new("tag", $"pve:{scope}/tag/{tag}"));
        }

        hints["vmid"] = vmid.ToString(System.Globalization.CultureInfo.InvariantCulture);
        hints["node"] = node;

        return new ThingInfo(GuestId(scope, type, vmid), Text(guest, "name") ?? $"{type} {vmid}", type)
        {
            Relations = relations,
            Properties =
            [
                new("Status", ProxmoxTypes.GuestStatus),
                new("Cpu", ProxmoxTypes.Percent),
                new("CpuCount", ProxmoxTypes.Count),
                new("Memory", ProxmoxTypes.Bytes),
                new("MemoryTotal", ProxmoxTypes.Bytes),
                new("Disk", ProxmoxTypes.Bytes),
                new("DiskTotal", ProxmoxTypes.Bytes),
                new("NetIn", ProxmoxTypes.Bytes),
                new("NetOut", ProxmoxTypes.Bytes),
                new("Uptime", ProxmoxTypes.Duration),
                new("Snapshots", ProxmoxTypes.Snapshots),
            ],
            Commands =
            [
                new("Start"),
                new("Stop"),
                new("Shutdown", new NamedValue("Timeout", new ValueInfo.Nullable(ProxmoxTypes.Duration))),
                new("Reboot"),
                new("Suspend"),
                new("Resume"),
                new("Snapshot", new NamedValue("Name", ProxmoxTypes.Text), new NamedValue("Description", new ValueInfo.Nullable(ProxmoxTypes.Text))),
                new("Rollback", new NamedValue("Name", ProxmoxTypes.Text)),
            ],
            Hints = hints,
        };
    }

    // MAC (first network interface) and hostname from the guest config, used later to match UniFi clients and HA trackers.
    private async Task<Dictionary<string, string>> GuestHintsAsync(ProxmoxApi api, JsonElement guest, CancellationToken cancellationToken)
    {
        Dictionary<string, string> hints = new(StringComparer.Ordinal);
        string path = $"nodes/{Text(guest, "node")}/{Text(guest, "type")}/{Number(guest, "vmid")}/config";

        try
        {
            JsonElement config = await api.GetAsync(path, cancellationToken).ConfigureAwait(false);
            if (config.ValueKind != JsonValueKind.Object)
            {
                return hints;
            }

            if (Text(config, "net0") is { } net0 && MacAddress().Match(net0) is { Success: true } mac)
            {
                hints["mac"] = mac.Value.ToLowerInvariant();
            }

            if ((Text(config, "hostname") ?? Text(config, "name")) is { Length: > 0 } hostname)
            {
                hints["hostname"] = hostname;
            }
        }
        catch (HttpRequestException ex)
        {
            LogConfigUnavailable(logger, ex, path); // e.g. node offline: the guest is still reported, without hints
        }

        return hints;
    }

    /// <summary>The id scope of a server: its cluster's name, else its own node name; and the cluster name, if any.</summary>
    internal static (string Scope, string? Cluster) Scope(JsonElement status, ProxmoxServerOptions server)
    {
        string? cluster = status.EnumerateArray().FirstOrDefault(e => Text(e, "type") == "cluster") is { ValueKind: JsonValueKind.Object } c ? Text(c, "name") : null;
        string scope = cluster
            ?? (status.EnumerateArray().FirstOrDefault(e => Text(e, "type") == "node" && Number(e, "local") == 1) is { ValueKind: JsonValueKind.Object } local ? Text(local, "name") : null)
            ?? server.BaseUri!.Host;
        return (scope, cluster);
    }

    internal static string ClusterId(string scope) => $"pve:{scope}";

    internal static string NodeId(string scope, string node) => $"pve:{scope}/node/{node}";

    internal static string GuestId(string scope, string type, long vmid) => $"pve:{scope}/{type}/{vmid}";

    internal static string StorageId(string scope, string node, string name) => $"pve:{scope}/storage/{node}/{name}";

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) ? value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString() : null;

    private static long? Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out long number) ? number : null;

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

    [GeneratedRegex("([0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2}")]
    private static partial Regex MacAddress();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not read Proxmox config {Path}; reported without MAC and hostname.")]
    private static partial void LogConfigUnavailable(ILogger logger, Exception exception, string path);
}
