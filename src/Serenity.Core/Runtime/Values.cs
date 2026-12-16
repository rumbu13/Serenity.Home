using System.Text.Json;

namespace Serenity.Runtime;

/// <summary>Small helpers for connectors building neutral values.</summary>
public static class Values
{
    /// <summary>A property value: available, or <see langword="null"/> as available-but-empty.</summary>
    /// <param name="name">The property name.</param>
    /// <param name="value">The neutral value.</param>
    public static KeyValuePair<string, ThingValue> Of(string name, object? value) => KeyValuePair.Create(name, ThingValue.Of(value));

    /// <summary>A property value that may be missing in the source: <see cref="ThingValue.Unknown"/> when <paramref name="value"/> is null.</summary>
    /// <param name="name">The property name.</param>
    /// <param name="value">The neutral value.</param>
    public static KeyValuePair<string, ThingValue> OrUnknown(string name, object? value) =>
        KeyValuePair.Create(name, value is null ? ThingValue.Unknown : ThingValue.Of(value));

    /// <summary>A record or list as a JSON value (the neutral form), from any object with the record's member names.</summary>
    /// <param name="value">The value, e.g. an anonymous object or a list of them.</param>
    public static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value, ValueConverter.JsonOptions);

    /// <summary>A string property of a JSON object, or <see langword="null"/>.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property name.</param>
    public static string? Text(this JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value)
            ? value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Null or JsonValueKind.Undefined => null,
                _ => value.ToString(),
            }
            : null;

    /// <summary>A numeric property of a JSON object, or <see langword="null"/>.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property name.</param>
    public static double? Number(this JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value)
            ? value.ValueKind switch
            {
                JsonValueKind.Number => value.GetDouble(),
                JsonValueKind.String when double.TryParse(value.GetString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d) => d,
                JsonValueKind.True => 1,
                JsonValueKind.False => 0,
                _ => null,
            }
            : null;

    /// <summary>A boolean property of a JSON object (true, or 1), or <see langword="null"/>.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property name.</param>
    public static bool? Flag(this JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value)
            ? value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Number => value.GetDouble() != 0,
                _ => null,
            }
            : null;
}
