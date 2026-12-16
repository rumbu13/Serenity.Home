using Serenity.Discovery;

namespace Serenity.Providers.Proxmox;

/// <summary>Value types used by the Proxmox provider.</summary>
internal static class ProxmoxTypes
{
    public static ValueInfo Percent { get; } = ValueInfo.Of<double>() with { Unit = "%", Min = 0, Max = 100 };

    public static ValueInfo Bytes { get; } = ValueInfo.Of<long>() with { Unit = "B" };

    public static ValueInfo Count { get; } = ValueInfo.Of<int>();

    public static ValueInfo Duration { get; } = ValueInfo.Of<TimeSpan>();

    public static ValueInfo Text { get; } = ValueInfo.Of<string>();

    public static ValueInfo Flag { get; } = ValueInfo.Of<bool>();

    public static ValueInfo NodeStatus { get; } = new ValueInfo.Enumeration("NodeStatus", ["online", "offline", "unknown"]);

    public static ValueInfo GuestStatus { get; } = new ValueInfo.Enumeration("GuestStatus", ["running", "stopped", "paused"]);

    public static ValueInfo Snapshots { get; } = new ValueInfo.List(new ValueInfo.Record(
        "Snapshot",
        [
            new NamedValue("Name", Text),
            new NamedValue("Description", new ValueInfo.Nullable(Text)),
            new NamedValue("Created", new ValueInfo.Nullable(ValueInfo.Of<DateTimeOffset>())),
        ]));
}
