using Serenity.Discovery;

namespace Serenity.Providers.Unifi;

/// <summary>Value types used by the UniFi provider.</summary>
internal static class UnifiTypes
{
    public static ValueInfo Text { get; } = ValueInfo.Of<string>();

    public static ValueInfo Percent { get; } = ValueInfo.Of<double>() with { Unit = "%", Min = 0, Max = 100 };

    public static ValueInfo BitRate { get; } = ValueInfo.Of<long>() with { Unit = "bit/s" };

    public static ValueInfo DeviceState { get; } = new ValueInfo.Enumeration(
        "DeviceState",
        ["ONLINE", "OFFLINE", "PENDING_ADOPTION", "UPDATING", "GETTING_READY", "ADOPTING", "DELETING", "CONNECTION_INTERRUPTED", "ISOLATED"]);

    public static ValueInfo Ports { get; } = new ValueInfo.List(new ValueInfo.Record(
        "Port",
        [
            new NamedValue("Index", ValueInfo.Of<int>()),
            new NamedValue("State", Text),
            new NamedValue("Connector", new ValueInfo.Nullable(Text)),
            new NamedValue("SpeedMbps", new ValueInfo.Nullable(ValueInfo.Of<int>())),
            new NamedValue("MaxSpeedMbps", new ValueInfo.Nullable(ValueInfo.Of<int>())),
            new NamedValue("PoeEnabled", new ValueInfo.Nullable(ValueInfo.Of<bool>())),
            new NamedValue("PoeState", new ValueInfo.Nullable(Text)),
        ]));

    // Clients come and go, so they are a list on the site rather than Things.
    public static ValueInfo Clients { get; } = new ValueInfo.List(new ValueInfo.Record(
        "ConnectedClient",
        [
            new NamedValue("Id", Text),
            new NamedValue("Name", Text),
            new NamedValue("Type", new ValueInfo.Enumeration("ClientType", ["WIRED", "WIRELESS", "VPN", "TELEPORT"])),
            new NamedValue("MacAddress", new ValueInfo.Nullable(Text)),
            new NamedValue("IpAddress", new ValueInfo.Nullable(Text)),
            new NamedValue("ConnectedAt", new ValueInfo.Nullable(ValueInfo.Of<DateTimeOffset>())),
            new NamedValue("UplinkDeviceId", new ValueInfo.Nullable(Text)),
        ]));
}
