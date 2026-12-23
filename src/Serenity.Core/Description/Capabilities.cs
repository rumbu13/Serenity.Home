using System.Collections.Frozen;

namespace Serenity.Description;

/// <summary>
/// A fixed contract of properties, commands and events, with exact names and types. A Thing that declares a capability
/// has all of its members. Defined only in <see cref="Capabilities"/>.
/// </summary>
public sealed record CapabilityDefinition(string Name, string Description)
{
    /// <summary>The property shown as the Thing's value, if the capability has one.</summary>
    public string? MainProperty { get; init; }

    /// <summary>The static argument the declaration takes (<c>quantity</c> or <c>purpose</c>), with its allowed values.</summary>
    public CapabilityArgument? Argument { get; init; }

    public IReadOnlyList<PropertyDescription> Properties { get; init; } = [];

    public IReadOnlyList<CommandDescription> Commands { get; init; } = [];

    public IReadOnlyList<EventDescription> Events { get; init; } = [];

    /// <summary>Options a write of this capability's properties may pass (a light's transition).</summary>
    public IReadOnlyList<ParameterDescription> WriteOptions { get; init; } = [];

    /// <summary>All member names (properties, commands, events).</summary>
    public IEnumerable<string> MemberNames => Properties.Select(p => p.Name).Concat(Commands.Select(c => c.Name)).Concat(Events.Select(e => e.Name));
}

/// <param name="Name"><c>quantity</c> or <c>purpose</c>.</param>
/// <param name="Values">The allowed values.</param>
public sealed record CapabilityArgument(string Name, IReadOnlyList<string> Values);

/// <summary>The capability catalog and the types it defines. One meaning, one name, for every source.</summary>
public static class Capabilities
{
    public const string Task = "Task";

    private static readonly TypeRef.Primitive s_doublePercent = new(PrimitiveKind.Double) { Unit = "%", Min = 0, Max = 100 };

    private static readonly TypeRef.Primitive s_celsius = new(PrimitiveKind.Double) { Unit = "°C" };

    private static readonly ParameterDescription s_transition = new("transition", new TypeRef.NullableOf(TypeRef.Duration))
    {
        Description = "How long the change takes",
    };

    /// <summary>Enumerations and records shared by all providers.</summary>
    public static IReadOnlyList<NamedType> Types { get; } =
    [
        new EnumType("PlayState", ["Off", "Idle", "Playing", "Paused"]),
        new RecordType(
            "MediaItem",
            [
                new Member("Id", new TypeRef.NullableOf(TypeRef.String)),
                new Member("Title", TypeRef.String),
                new Member("Type", new TypeRef.NullableOf(TypeRef.String)),
                new Member("Artist", new TypeRef.NullableOf(TypeRef.String)),
                new Member("SeriesTitle", new TypeRef.NullableOf(TypeRef.String)),
                new Member("Season", new TypeRef.NullableOf(TypeRef.Int)),
                new Member("Episode", new TypeRef.NullableOf(TypeRef.Int)),
                new Member("Year", new TypeRef.NullableOf(TypeRef.Int)),
                new Member("Duration", new TypeRef.NullableOf(TypeRef.Duration)),
            ]),
        new EnumType("ThermostatMode", ["Off", "Heat", "Cool", "HeatCool", "Auto", "Dry", "FanOnly"]),
        new EnumType("HvacAction", ["Off", "Idle", "Heating", "Cooling", "Drying", "Fan", "Preheating", "Defrosting"]),
        new EnumType("TaskStatus", ["Running", "Succeeded", "Failed", "Cancelled"]),
        new EnumType("Press", ["Single", "Double", "Long"]),
        new RecordType("Rgb", [new Member("Red", TypeRef.Int), new Member("Green", TypeRef.Int), new Member("Blue", TypeRef.Int)]),
    ];

    private static readonly CapabilityDefinition[] s_definitions =
    [
        Define("OnOff", "Can be switched on and off", main: "On")
            with { Properties = [Property("On", TypeRef.Bool, writable: true)] },
        Define("Level", "A level, such as a light's brightness or a fan's speed", main: "Level")
            with { Properties = [Property("Level", TypeRef.Percent, writable: true)], WriteOptions = [s_transition] },
        Define("ColorTemperature", "White light from warm to cold", main: "ColorTemperature")
            with { Properties = [Property("ColorTemperature", new TypeRef.Primitive(PrimitiveKind.Int) { Unit = "K" }, writable: true)], WriteOptions = [s_transition] },
        Define("Color", "A colored light", main: "Color")
            with { Properties = [Property("Color", TypeRef.Of("Rgb"), writable: true)], WriteOptions = [s_transition] },
        Define("Measurement", "A measured value; the quantity decides the unit", main: "Value")
            with
            {
                Argument = new CapabilityArgument("quantity", [.. Quantities.All.Select(q => q.Name)]),
                Properties = [Property("Value", TypeRef.Double)],
            },
        Define("Battery", "Runs on a battery", main: "BatteryLevel")
            with { Properties = [Property("BatteryLevel", TypeRef.Percent)] },
        Define("Contact", "Something that opens and closes", main: "Open")
            with
            {
                Argument = new CapabilityArgument("purpose", ["door", "window", "garage", "gate", "other"]),
                Properties = [Property("Open", TypeRef.Bool)],
            },
        Define("Detection", "Detects something", main: "Detected")
            with
            {
                Argument = new CapabilityArgument("purpose", ["motion", "occupancy", "smoke", "leak", "gas", "vibration", "sound", "tamper", "other"]),
                Properties = [Property("Detected", TypeRef.Bool)],
            },
        Define("Presence", "A person or a tracked device: home or away", main: "Home")
            with { Properties = [Property("Home", TypeRef.Bool), Property("Zone", new TypeRef.NullableOf(TypeRef.String), description: "The zone it is in, when not home")] },
        Define("Thermostat", "Keeps a temperature", main: "CurrentTemperature")
            with
            {
                Properties =
                [
                    Property("CurrentTemperature", s_celsius),
                    Property("TargetTemperature", s_celsius, writable: true),
                    Property("HvacMode", TypeRef.Of("ThermostatMode"), writable: true),
                    Property("HvacAction", new TypeRef.NullableOf(TypeRef.Of("HvacAction")), description: "What it is doing now"),
                ],
            },
        Define("Cover", "Opens to a position", main: "Position")
            with
            {
                Argument = new CapabilityArgument("purpose", ["blind", "shutter", "curtain", "awning", "garage", "gate", "door", "window", "other"]),
                Properties = [Property("Position", TypeRef.Percent, writable: true, description: "0 = closed, 100 = open"), Property("Moving", TypeRef.Bool)],
                Commands = [new CommandDescription("Stop") { Description = "Stops moving" }],
            },
        Define("Lock", "Locks and unlocks", main: "Locked")
            with { Properties = [Property("Locked", TypeRef.Bool, writable: true), Property("Jammed", TypeRef.Bool)] },
        Define("MediaPlayer", "Plays media", main: "PlayState")
            with
            {
                Properties =
                [
                    Property("PlayState", TypeRef.Of("PlayState"), writable: true),
                    Property("NowPlaying", new TypeRef.NullableOf(TypeRef.Of("MediaItem"))),
                    Property("MediaPosition", new TypeRef.NullableOf(TypeRef.Duration)),
                ],
                Events =
                [
                    new EventDescription("PlaybackStarted") { Payload = TypeRef.Of("MediaItem") },
                    new EventDescription("PlaybackStopped") { Payload = TypeRef.Of("MediaItem") },
                ],
            },
        Define("Volume", "Has a volume", main: "Volume")
            with { Properties = [Property("Volume", TypeRef.Percent, writable: true), Property("Muted", TypeRef.Bool, writable: true)] },
        Define("Connectivity", "Is connected or not", main: "Connected")
            with { Properties = [Property("Connected", TypeRef.Bool), Property("LastSeen", new TypeRef.NullableOf(TypeRef.DateTime))] },
        Define("Lifecycle", "Runs and stops: containers, virtual machines, services", main: "Running")
            with
            {
                Properties = [Property("Running", TypeRef.Bool, writable: true, description: "Set true to start, false to stop gracefully")],
                Commands = [new CommandDescription("Restart"), new CommandDescription("ForceStop") { Description = "Stops at once, without shutting down" }],
            },
        Define("Resources", "Uses CPU, memory and disk", main: "Cpu")
            with
            {
                Properties =
                [
                    Property("Cpu", s_doublePercent),
                    Property("Memory", s_doublePercent),
                    Property("Disk", s_doublePercent),
                    Property("Uptime", TypeRef.Duration),
                ],
            },
        Define("Button", "A physical button", main: null)
            with { Events = [new EventDescription("Pressed") { Payload = new TypeRef.NullableOf(TypeRef.Of("Press")) }] },
        Define("Update", "Software that can be updated", main: "UpdateAvailable")
            with
            {
                Properties =
                [
                    Property("UpdateAvailable", TypeRef.Bool),
                    Property("InstalledVersion", new TypeRef.NullableOf(TypeRef.String)),
                    Property("LatestVersion", new TypeRef.NullableOf(TypeRef.String)),
                ],
                Commands = [new CommandDescription("Install") { Returns = TypeRef.Of(Task) }],
            },
        Define("Notifier", "Sends notifications", main: null)
            with
            {
                Commands =
                [
                    new CommandDescription("Send")
                    {
                        Parameters = [new ParameterDescription("message", TypeRef.String), new ParameterDescription("title", new TypeRef.NullableOf(TypeRef.String))],
                    },
                ],
            },
        Define("Progress", "Long-running work", main: "Status")
            with
            {
                Properties =
                [
                    Property("Status", TypeRef.Of("TaskStatus")),
                    Property("Percent", new TypeRef.NullableOf(TypeRef.Percent), description: "Null when the source can't tell"),
                    Property("Activity", TypeRef.String),
                    Property("Started", TypeRef.DateTime),
                    Property("Remaining", new TypeRef.NullableOf(TypeRef.Duration)),
                ],
                Events = [new EventDescription("Finished") { Payload = TypeRef.Of("TaskStatus") }],
            },
    ];

    /// <summary>The catalog. It grows only when a real Thing needs a new capability.</summary>
    public static IReadOnlyList<CapabilityDefinition> All { get; } = [.. s_definitions.Select(Stamp)];

    private static readonly FrozenDictionary<string, CapabilityDefinition> s_byName = All.ToFrozenDictionary(c => c.Name, StringComparer.Ordinal);

    private static readonly FrozenDictionary<string, CapabilityDefinition> s_byMember = All
        .SelectMany(c => c.MemberNames.Select(m => (Member: m, Capability: c)))
        .ToFrozenDictionary(x => x.Member, x => x.Capability, StringComparer.Ordinal);

    public static CapabilityDefinition? Find(string name) => s_byName.GetValueOrDefault(name);

    /// <summary>The capability that defines a member name, if any. Member names are unique across the catalog.</summary>
    public static CapabilityDefinition? DefiningMember(string memberName) => s_byMember.GetValueOrDefault(memberName);

    public static NamedType? FindType(string name) => Types.FirstOrDefault(t => t.Name == name);

    /// <summary>The capability named <paramref name="name"/>; throws when it is not in the catalog.</summary>
    public static CapabilityDefinition Get(string name) =>
        Find(name) ?? throw new ArgumentException($"'{name}' is not in the capability catalog.", nameof(name));

    // Members carry the name of their capability.
    private static CapabilityDefinition Stamp(CapabilityDefinition definition) => definition with
    {
        Properties = [.. definition.Properties.Select(p => p with { Capability = definition.Name })],
        Commands = [.. definition.Commands.Select(c => c with { Capability = definition.Name })],
        Events = [.. definition.Events.Select(e => e with { Capability = definition.Name })],
    };

    private static CapabilityDefinition Define(string name, string description, string? main) =>
        new(name, description) { MainProperty = main };

    private static PropertyDescription Property(string name, TypeRef type, bool writable = false, string? description = null) =>
        new(name, type) { Writable = writable, Description = description };
}
