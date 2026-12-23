using System.Text.Json;
using HomeAssistant.Client.Models;
using Serenity.Discovery;

namespace Serenity.Providers.HomeAssistant;

/// <summary>Turns a Home Assistant snapshot into <see cref="ThingInfo"/>s.</summary>
internal static class HADiscovery
{
    public static IReadOnlyList<ThingInfo> Build(HASnapshot ha)
    {
        var states = ha.States.ToDictionary(s => s.EntityId, StringComparer.Ordinal);
        var commands = new HAServiceCommands(ha.Services);

        List<ThingInfo> things =
        [
            Instance(commands),
            .. ha.Floors.Select(Floor),
            .. ha.Areas.Select(Area),
            .. ha.Labels.Select(Label),
            .. ha.Devices.Where(d => d.DisabledBy is null).Select(Device),
        ];

        foreach (HAEntity entity in ha.Entities)
        {
            // Disabled entities have no state; anything else without a state is not usable either.
            if (entity.DisabledBy is null && states.TryGetValue(entity.EntityId, out HAEntityState? state))
            {
                things.Add(Entity(entity, state, commands));
            }
        }

        return things;
    }

    private static ThingInfo Instance(HAServiceCommands commands) =>
        new(HAIds.Instance, "Home Assistant", "homeassistant")
        {
            Commands = commands.ForInstance(),
        };

    private static ThingInfo Floor(HAFloor floor) =>
        new(HAIds.Floor(floor.FloorId), floor.Name, "floor")
        {
            Hints = Hints(("level", floor.Level?.ToString(System.Globalization.CultureInfo.InvariantCulture))),
        };

    private static ThingInfo Area(HAArea area) =>
        new(HAIds.Area(area.AreaId), area.Name, "area")
        {
            Relations =
            [
                .. Relation("floor", area.FloorId, HAIds.Floor),
                .. Labels(area.Labels),
            ],
        };

    private static ThingInfo Label(HALabel label) =>
        new(HAIds.Label(label.LabelId), label.Name, "label");

    private static ThingInfo Device(HADevice device) =>
        new(HAIds.Device(device.Id), device.NameByUser ?? device.Name ?? device.Id, "device")
        {
            Relations =
            [
                .. Relation("area", device.AreaId, HAIds.Area),
                .. Labels(device.Labels),
            ],
            Hints = Hints(
                ("manufacturer", device.Manufacturer),
                ("model", device.Model),
                ("sw_version", device.SwVersion),
                ("mac", device.MacAddress)),
        };

    private static ThingInfo Entity(HAEntity entity, HAEntityState state, HAServiceCommands commands)
    {
        string domain = HAIds.DomainOf(entity.EntityId);
        string? deviceClass = entity.DeviceClass ?? entity.OriginalDeviceClass ?? Attribute(state, "device_class");

        (string kind, ValueInfo stateType) = HAStateTypes.For(domain, deviceClass, state);

        return new ThingInfo(HAIds.Entity(entity.EntityId), EntityName(entity, state), kind)
        {
            Relations =
            [
                .. Relation("device", entity.DeviceId, HAIds.Device),
                .. Relation("area", entity.AreaId, HAIds.Area),
                .. Labels(entity.Labels),
            ],
            Properties =
            [
                new PropertyInfo("State", stateType),
                .. HAAttributeTypes.For(domain, state),
            ],
            Commands = commands.ForEntity(domain, state, entity.Platform),
            Events = domain == "event" ? [new EventInfo("Fired", ValueInfo.Of<string>())] : [],
            Hints = Hints(
                ("device_class", deviceClass),
                ("state_class", Attribute(state, "state_class")),
                ("entity_category", entity.EntityCategory),
                ("hidden", entity.HiddenBy is null ? null : "true"),
                ("platform", entity.Platform),
                ("domain", domain),
                ("unit", Attribute(state, "unit_of_measurement")),
                ("color_modes", ColorModes(state)),
                ("features", Features(state))),
        };
    }

    // friendly_name is what HA shows (device name + entity name); the generator strips the device prefix.
    private static string EntityName(HAEntity entity, HAEntityState state) =>
        Attribute(state, "friendly_name") ?? entity.Name ?? entity.OriginalName ?? HAIds.ObjectIdOf(entity.EntityId);

    private static string? ColorModes(HAEntityState state) =>
        state.Attributes is not null && state.Attributes.TryGetValue("supported_color_modes", out JsonElement value) && value.ValueKind == JsonValueKind.Array
            ? string.Join(",", value.EnumerateArray().Select(m => m.GetString()))
            : null;

    private static string? Features(HAEntityState state) =>
        state.Attributes is not null && state.Attributes.TryGetValue("supported_features", out JsonElement value) && value.TryGetInt64(out long bits)
            ? bits.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : null;

    private static string? Attribute(HAEntityState state, string name) =>
        state.Attributes is not null && state.Attributes.TryGetValue(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static IEnumerable<RelationInfo> Relation(string name, string? targetId, Func<string, string> toThingId) =>
        targetId is null ? [] : [new RelationInfo(name, toThingId(targetId))];

    private static IEnumerable<RelationInfo> Labels(IReadOnlyList<string>? labelIds) =>
        labelIds?.Select(id => new RelationInfo("label", HAIds.Label(id))) ?? [];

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
