using System.Text.Json;
using Serenity.Discovery;

namespace Serenity.Providers.HomeAssistant;

/// <summary>
/// Maps an HA selector (<c>{"number": {"min": 0, "max": 100}}</c>) to a value type. Only selectors that change
/// the C# type or carry a range are handled explicitly; every other selector, including ones HA adds later,
/// becomes a string, or a list of strings when <c>multiple</c> is set.
/// </summary>
internal static class HASelectors
{
    public static ValueInfo ToValueInfo(JsonElement selector, string nameForEnumeration)
    {
        JsonProperty kind = selector.EnumerateObject().FirstOrDefault();
        JsonElement config = kind.Value;

        ValueInfo type = kind.Name switch
        {
            "number" => ValueInfo.Of<double>() with
            {
                Min = Double(config, "min"),
                Max = Double(config, "max"),
                Step = Double(config, "step"),
                Unit = String(config, "unit_of_measurement"),
            },
            "color_temp" => ValueInfo.Of<int>() with
            {
                Min = Double(config, "min"),
                Max = Double(config, "max"),
                Unit = String(config, "unit") == "mired" ? "mired" : "K",
            },
            "boolean" or "constant" => ValueInfo.Of<bool>(),
            "select" => Select(config, nameForEnumeration),
            "duration" => ValueInfo.Of<TimeSpan>(),
            "time" => ValueInfo.Of<TimeOnly>(),
            "date" => ValueInfo.Of<DateOnly>(),
            "datetime" => ValueInfo.Of<DateTimeOffset>(),
            "color_rgb" => new ValueInfo.List(ValueInfo.Of<int>()),
            "object" or "location" or "media" or "target" or "area_filter" => new ValueInfo.Map(ValueInfo.Of<string>(), ValueInfo.Of<string>()),
            _ => ValueInfo.Of<string>(),
        };

        return Bool(config, "multiple") ? new ValueInfo.List(type) : type;
    }

    private static ValueInfo Select(JsonElement config, string name)
    {
        // Options are either plain strings or {"value": ..., "label": ...}.
        string[] options = config.ValueKind == JsonValueKind.Object && config.TryGetProperty("options", out JsonElement list)
            ? [.. list.EnumerateArray().Select(o => o.ValueKind == JsonValueKind.Object && o.TryGetProperty("value", out JsonElement v) ? v.ToString() : o.ToString())]
            : [];

        // Custom values allowed: the options are only suggestions.
        return Bool(config, "custom_value") || options.Length == 0
            ? ValueInfo.Of<string>()
            : new ValueInfo.Enumeration(HAStateTypes.Pascal(name), options);
    }

    private static double? Double(JsonElement config, string name) =>
        config.ValueKind == JsonValueKind.Object && config.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number
            ? v.GetDouble()
            : null;

    private static string? String(JsonElement config, string name) =>
        config.ValueKind == JsonValueKind.Object && config.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String
            ? v.GetString()
            : null;

    private static bool Bool(JsonElement config, string name) =>
        config.ValueKind == JsonValueKind.Object && config.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.True;
}
