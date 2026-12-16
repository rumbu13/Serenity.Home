using System.Globalization;
using System.Text.Json;
using HomeAssistant.Client.Models;
using Serenity.Discovery;

namespace Serenity.Providers.HomeAssistant;

/// <summary>
/// Decides the type of an entity's <c>State</c> (always a string in HA) and refines its kind,
/// so that one kind always has one shape.
/// </summary>
internal static class HAStateTypes
{
    // Domains whose state is "on"/"off".
    private static readonly HashSet<string> s_onOff =
    [
        "light", "switch", "fan", "binary_sensor", "input_boolean", "automation", "siren", "remote", "humidifier", "update",
    ];

    // Domains with a fixed set of states.
    private static readonly Dictionary<string, string[]> s_fixed = new(StringComparer.Ordinal)
    {
        ["cover"] = ["open", "closed", "opening", "closing", "stopped"],
        ["lock"] = ["locked", "unlocked", "locking", "unlocking", "jammed", "open", "opening"],
        ["media_player"] = ["off", "on", "idle", "playing", "paused", "standby", "buffering"],
        ["sun"] = ["above_horizon", "below_horizon"],
        ["timer"] = ["idle", "active", "paused"],
        ["vacuum"] = ["cleaning", "docked", "idle", "paused", "returning", "error"],
        ["alarm_control_panel"] = ["disarmed", "armed_home", "armed_away", "armed_night", "armed_vacation", "armed_custom_bypass", "pending", "arming", "disarming", "triggered"],
        ["weather"] = ["clear-night", "cloudy", "exceptional", "fog", "hail", "lightning", "lightning-rainy", "partlycloudy", "pouring", "rainy", "snowy", "snowy-rainy", "sunny", "windy", "windy-variant"],
    };

    // Domains whose state is the timestamp of the last press / event / activation.
    private static readonly HashSet<string> s_lastTriggered = ["button", "input_button", "scene", "event"];

    public static (string Kind, ValueInfo Type) For(string domain, string? deviceClass, HAEntityState state)
    {
        if (s_onOff.Contains(domain))
        {
            return (domain, ValueInfo.Of<bool>());
        }

        if (s_fixed.TryGetValue(domain, out string[]? values))
        {
            return (domain, new ValueInfo.Enumeration(Pascal(domain) + "State", values));
        }

        if (s_lastTriggered.Contains(domain))
        {
            return (domain, new ValueInfo.Nullable(ValueInfo.Of<DateTimeOffset>()));
        }

        return domain switch
        {
            "climate" => (domain, ValueInfo.Of<string>()), // hvac mode; the allowed modes differ per device
            "sensor" => Sensor(deviceClass, state),
            "number" or "input_number" => (domain, Number(state)),
            "select" or "input_select" => ($"{domain}.{HAIds.ObjectIdOf(state.EntityId)}", Options(state)),
            "counter" => (domain, ValueInfo.Of<long>()),
            "zone" => (domain, ValueInfo.Of<int>()), // number of persons in the zone
            _ => (domain, Infer(state.State)),
        };
    }

    private static (string Kind, ValueInfo Type) Sensor(string? deviceClass, HAEntityState state)
    {
        switch (deviceClass)
        {
            case "timestamp":
                return ("sensor.timestamp", ValueInfo.Of<DateTimeOffset>());
            case "date":
                return ("sensor.date", ValueInfo.Of<DateOnly>());
            case "enum":
                // Each enum sensor has its own options, so each is its own kind.
                return ($"sensor.enum.{HAIds.ObjectIdOf(state.EntityId)}", Options(state));
        }

        bool numeric = deviceClass is not null || Has(state, "unit_of_measurement") || Has(state, "state_class");
        return numeric
            ? (deviceClass is null ? "sensor.numeric" : $"sensor.{deviceClass}", Number(state))
            : ("sensor", ValueInfo.Of<string>());
    }

    private static ValueInfo Number(HAEntityState state) =>
        ValueInfo.Of<double>() with
        {
            Unit = String(state, "unit_of_measurement"),
            Min = Double(state, "min"),
            Max = Double(state, "max"),
            Step = Double(state, "step"),
        };

    private static ValueInfo.Enumeration Options(HAEntityState state)
    {
        string[] options = state.Attributes is not null
            && state.Attributes.TryGetValue("options", out JsonElement value)
            && value.ValueKind == JsonValueKind.Array
                ? [.. value.EnumerateArray().Select(o => o.ToString())]
                : [];

        return new ValueInfo.Enumeration(Pascal(state.EntityId) + "Option", options);
    }

    /// <summary>Fallback for domains without a rule: guess from the current value.</summary>
    private static ValueInfo.Primitive Infer(string state) =>
        state is "on" or "off" ? ValueInfo.Of<bool>()
        : double.TryParse(state, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? ValueInfo.Of<double>()
        : DateTimeOffset.TryParse(state, CultureInfo.InvariantCulture, out _) ? ValueInfo.Of<DateTimeOffset>()
        : ValueInfo.Of<string>();

    private static bool Has(HAEntityState state, string name) =>
        state.Attributes?.ContainsKey(name) == true;

    private static string? String(HAEntityState state, string name) =>
        state.Attributes is not null && state.Attributes.TryGetValue(name, out JsonElement v) && v.ValueKind == JsonValueKind.String
            ? v.GetString()
            : null;

    private static double? Double(HAEntityState state, string name) =>
        state.Attributes is not null && state.Attributes.TryGetValue(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number
            ? v.GetDouble()
            : null;

    internal static string Pascal(string name) =>
        string.Concat(name.Split(['_', '.', '-', ' '], StringSplitOptions.RemoveEmptyEntries)
            .Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
}
