using System.Globalization;
using Serenity.Discovery;
using Serenity.Runtime;

namespace Serenity.Providers.HomeAssistant;

/// <summary>Converts HA state strings to the type discovery decided (<see cref="HAStateTypes"/>).</summary>
internal static class HAStateValues
{
    public static ThingValue Convert(string state, ValueInfo type)
    {
        if (state is "unknown" or "" || (state == "none" && type is ValueInfo.Nullable))
        {
            return ThingValue.Unknown;
        }

        ValueInfo inner = type is ValueInfo.Nullable nullable ? nullable.Inner : type;
        object? value = inner switch
        {
            ValueInfo.Primitive p when p.Type == typeof(bool) => state == "on",
            ValueInfo.Primitive p when p.Type == typeof(double) => double.TryParse(state, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : null,
            ValueInfo.Primitive p when p.Type == typeof(long) => long.TryParse(state, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l) ? l : null,
            ValueInfo.Primitive p when p.Type == typeof(int) => int.TryParse(state, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) ? i : null,
            ValueInfo.Primitive p when p.Type == typeof(DateTimeOffset) =>
                DateTimeOffset.TryParse(state, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset t) ? t : null,
            ValueInfo.Primitive p when p.Type == typeof(DateOnly) => DateOnly.TryParse(state, CultureInfo.InvariantCulture, out DateOnly date) ? date : null,
            _ => state, // strings and enumerations (by source value)
        };

        // A state that doesn't parse as its type is as good as no value.
        return value is null ? ThingValue.Unknown : ThingValue.Of(value);
    }

    /// <summary>A command argument in the form HA expects in <c>service_data</c>.</summary>
    public static object? ToServiceData(object? value) => value switch
    {
        TimeSpan span => span.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture),
        DateTimeOffset time => time.ToString("O", CultureInfo.InvariantCulture),
        DateTime time => time.ToString("O", CultureInfo.InvariantCulture),
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        TimeOnly time => time.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
        _ => value,
    };
}
