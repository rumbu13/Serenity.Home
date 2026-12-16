using System.Text.Json;
using HomeAssistant.Client.Models;
using Serenity.Discovery;

namespace Serenity.Providers.HomeAssistant;

/// <summary>
/// Turns value attributes into properties. Metadata attributes are skipped (they are used elsewhere:
/// name, unit, range, options, hints, supported features). Attributes can disappear (a light that is off
/// has no brightness), so every attribute property is nullable.
/// </summary>
internal static class HAAttributeTypes
{
    // Attributes that describe the entity rather than hold a value.
    private static readonly HashSet<string> s_metadata =
    [
        "friendly_name", "icon", "entity_picture", "attribution", "assumed_state", "restored", "editable", "id",
        "device_class", "state_class", "unit_of_measurement", "supported_features", "supported_color_modes",
        "options", "min", "max", "step", "mode",
        "hvac_modes", "fan_modes", "preset_modes", "swing_modes", "effect_list", "source_list", "sound_mode_list", "event_types",
        "min_color_temp_kelvin", "max_color_temp_kelvin", "min_mireds", "max_mireds", "min_temp", "max_temp",
        "target_temp_step", "min_humidity", "max_humidity",
    ];

    // Known value attributes per domain, including ones that only appear sometimes.
    private static readonly Dictionary<string, (string Name, ValueInfo Type)[]> s_known = new(StringComparer.Ordinal)
    {
        ["light"] =
        [
            ("brightness", ValueInfo.Of<int>() with { Min = 0, Max = 255 }),
            ("color_temp_kelvin", ValueInfo.Of<int>() with { Unit = "K" }),
            ("color_mode", ValueInfo.Of<string>()),
            ("effect", ValueInfo.Of<string>()),
            ("hs_color", new ValueInfo.List(ValueInfo.Of<double>())),
            ("rgb_color", new ValueInfo.List(ValueInfo.Of<int>())),
        ],
        ["media_player"] =
        [
            ("volume_level", ValueInfo.Of<double>() with { Min = 0, Max = 1 }),
            ("is_volume_muted", ValueInfo.Of<bool>()),
            ("media_content_type", ValueInfo.Of<string>()),
            ("media_title", ValueInfo.Of<string>()),
            ("media_artist", ValueInfo.Of<string>()),
            ("media_series_title", ValueInfo.Of<string>()),
            ("media_duration", ValueInfo.Of<double>() with { Unit = "s" }),
            ("media_position", ValueInfo.Of<double>() with { Unit = "s" }),
            ("source", ValueInfo.Of<string>()),
            ("app_name", ValueInfo.Of<string>()),
        ],
        ["climate"] =
        [
            ("current_temperature", ValueInfo.Of<double>()),
            ("temperature", ValueInfo.Of<double>()),
            ("target_temp_high", ValueInfo.Of<double>()),
            ("target_temp_low", ValueInfo.Of<double>()),
            ("current_humidity", ValueInfo.Of<double>() with { Unit = "%" }),
            ("hvac_action", ValueInfo.Of<string>()),
            ("preset_mode", ValueInfo.Of<string>()),
            ("fan_mode", ValueInfo.Of<string>()),
        ],
        ["cover"] =
        [
            ("current_position", ValueInfo.Of<int>() with { Unit = "%", Min = 0, Max = 100 }),
            ("current_tilt_position", ValueInfo.Of<int>() with { Unit = "%", Min = 0, Max = 100 }),
        ],
        ["fan"] =
        [
            ("percentage", ValueInfo.Of<int>() with { Unit = "%", Min = 0, Max = 100 }),
            ("preset_mode", ValueInfo.Of<string>()),
            ("oscillating", ValueInfo.Of<bool>()),
            ("direction", ValueInfo.Of<string>()),
        ],
        ["person"] =
        [
            ("latitude", ValueInfo.Of<double>()),
            ("longitude", ValueInfo.Of<double>()),
            ("gps_accuracy", ValueInfo.Of<double>() with { Unit = "m" }),
            ("source", ValueInfo.Of<string>()),
        ],
        ["sun"] =
        [
            ("next_rising", ValueInfo.Of<DateTimeOffset>()),
            ("next_setting", ValueInfo.Of<DateTimeOffset>()),
            ("elevation", ValueInfo.Of<double>() with { Unit = "°" }),
            ("azimuth", ValueInfo.Of<double>() with { Unit = "°" }),
        ],
    };

    public static IEnumerable<PropertyInfo> For(string domain, HAEntityState state)
    {
        Dictionary<string, ValueInfo> types = new(StringComparer.Ordinal);

        if (s_known.TryGetValue(domain, out (string Name, ValueInfo Type)[]? known))
        {
            foreach ((string name, ValueInfo type) in known)
            {
                types[name] = type;
            }
        }

        foreach ((string name, JsonElement value) in state.Attributes ?? new Dictionary<string, JsonElement>())
        {
            if (!s_metadata.Contains(name) && !types.ContainsKey(name) && Infer(value) is { } inferred)
            {
                types[name] = inferred;
            }
        }

        return types
            .OrderBy(t => t.Key, StringComparer.Ordinal)
            .Select(t => new PropertyInfo(PropertyName(domain, t.Key), new ValueInfo.Nullable(t.Value))
            {
                Hints = new Dictionary<string, string> { ["attribute"] = t.Key },
            });
    }

    // Attributes whose HA name hides what they mean: on a climate entity "temperature" is the setpoint, not the
    // measured value (that's "current_temperature"), and it would clash with the device's temperature sensor.
    private static readonly Dictionary<(string Domain, string Attribute), string> s_renamed = new()
    {
        [("climate", "temperature")] = "TargetTemperature",
        [("climate", "humidity")] = "TargetHumidity",
        [("humidifier", "humidity")] = "TargetHumidity",
        [("water_heater", "temperature")] = "TargetTemperature",
    };

    private static string PropertyName(string domain, string attribute) =>
        s_renamed.TryGetValue((domain, attribute), out string? name) ? name : HAStateTypes.Pascal(attribute);

    /// <summary>Type from a JSON value, for attributes not in the known map. Null when nothing can be inferred.</summary>
    private static ValueInfo? Infer(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.True or JsonValueKind.False => ValueInfo.Of<bool>(),
        JsonValueKind.Number => ValueInfo.Of<double>(), // always double: 5 on one entity and 5.5 on another must not conflict
        JsonValueKind.String => value.TryGetDateTimeOffset(out _) ? ValueInfo.Of<DateTimeOffset>() : ValueInfo.Of<string>(),
        JsonValueKind.Array => new ValueInfo.List(value.EnumerateArray().Select(Infer).FirstOrDefault(t => t is not null) ?? ValueInfo.Of<string>()),

        // Free-form objects differ per entity; a typed record would need a known shape.
        JsonValueKind.Object => new ValueInfo.Map(ValueInfo.Of<string>(), ValueInfo.Of<string>()),
        _ => null, // null: unknown now; it will be picked up when it has a value
    };
}
