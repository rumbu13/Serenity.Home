using System.Collections.Frozen;

namespace Serenity.Description;

/// <summary>
/// A measured quantity and the one unit Serenity uses for it. Providers convert from the source's unit
/// (<see cref="TryConvert"/>), so every temperature in Serenity is °C and every power is W.
/// </summary>
/// <param name="Name">camelCase name used in the JSON: <c>temperature</c>.</param>
/// <param name="Unit">The unit, or null for unit-less quantities (air quality index).</param>
public sealed record Quantity(string Name, string? Unit)
{
    /// <summary>Other units the source may use: value in <see cref="Unit"/> = value × Factor + Offset.</summary>
    public IReadOnlyDictionary<string, (double Factor, double Offset)> Alternatives { get; init; } =
        FrozenDictionary<string, (double, double)>.Empty;
}

/// <summary>The fixed list of quantities and units.</summary>
public static class Quantities
{
    public const string Money = "money";

    private static readonly Quantity[] s_all =
    [
        new("temperature", "°C") { Alternatives = Units(("°F", 5.0 / 9, -32 * 5.0 / 9), ("K", 1, -273.15)) },
        new("humidity", "%"),
        new("percentage", "%"),
        new("power", "W") { Alternatives = Units(("kW", 1e3, 0), ("MW", 1e6, 0)) },
        new("apparentPower", "VA") { Alternatives = Units(("kVA", 1e3, 0)) },
        new("reactivePower", "var") { Alternatives = Units(("kvar", 1e3, 0)) },
        new("energy", "kWh") { Alternatives = Units(("Wh", 1e-3, 0), ("MWh", 1e3, 0), ("kJ", 1 / 3600.0, 0), ("MJ", 1 / 3.6, 0)) },
        new("voltage", "V") { Alternatives = Units(("mV", 1e-3, 0), ("kV", 1e3, 0)) },
        new("current", "A") { Alternatives = Units(("mA", 1e-3, 0)) },
        new("frequency", "Hz") { Alternatives = Units(("kHz", 1e3, 0), ("MHz", 1e6, 0), ("GHz", 1e9, 0)) },
        new("illuminance", "lx"),
        new("irradiance", "W/m²"),
        new("pressure", "hPa") { Alternatives = Units(("Pa", 0.01, 0), ("kPa", 10, 0), ("mbar", 1, 0), ("bar", 1000, 0), ("psi", 68.9476, 0), ("inHg", 33.8639, 0), ("mmHg", 1.33322, 0)) },
        new("speed", "km/h") { Alternatives = Units(("m/s", 3.6, 0), ("mph", 1.609344, 0), ("kn", 1.852, 0), ("ft/s", 1.09728, 0)) },
        new("distance", "m") { Alternatives = Units(("km", 1e3, 0), ("cm", 0.01, 0), ("mm", 1e-3, 0), ("mi", 1609.344, 0), ("yd", 0.9144, 0), ("ft", 0.3048, 0), ("in", 0.0254, 0)) },
        new("volume", "L") { Alternatives = Units(("mL", 1e-3, 0), ("m³", 1e3, 0), ("gal", 3.78541, 0), ("ft³", 28.3168, 0), ("CCF", 2831.68, 0)) },
        new("weight", "kg") { Alternatives = Units(("g", 1e-3, 0), ("mg", 1e-6, 0), ("lb", 0.453592, 0), ("oz", 0.0283495, 0)) },
        new("precipitation", "mm") { Alternatives = Units(("cm", 10, 0), ("in", 25.4, 0)) },
        new("precipitationIntensity", "mm/h") { Alternatives = Units(("in/h", 25.4, 0), ("mm/d", 1 / 24.0, 0), ("in/d", 25.4 / 24, 0)) },
        new("duration", "s") { Alternatives = Units(("ms", 1e-3, 0), ("min", 60, 0), ("h", 3600, 0), ("d", 86400, 0)) },
        new("data", "B") { Alternatives = Units(("kB", 1e3, 0), ("MB", 1e6, 0), ("GB", 1e9, 0), ("TB", 1e12, 0), ("KiB", 1024, 0), ("MiB", 1048576, 0), ("GiB", 1073741824, 0), ("TiB", 1099511627776, 0)) },
        new("dataRate", "bit/s") { Alternatives = Units(("kbit/s", 1e3, 0), ("Mbit/s", 1e6, 0), ("Gbit/s", 1e9, 0), ("B/s", 8, 0), ("kB/s", 8e3, 0), ("MB/s", 8e6, 0), ("GB/s", 8e9, 0)) },
        new("signalStrength", "dBm") { Alternatives = Units(("dB", 1, 0)) },
        new("soundPressure", "dB") { Alternatives = Units(("dBA", 1, 0)) },
        new("concentration", "µg/m³") { Alternatives = Units(("mg/m³", 1e3, 0)) },
        new("partsPerMillion", "ppm") { Alternatives = Units(("ppb", 1e-3, 0)) },
        new("angle", "°"),
        new("colorTemperature", "K"),
        new("airQualityIndex", null),
        new(Money, null), // the unit is the ISO currency code (RON, EUR)
    ];

    private static readonly FrozenDictionary<string, Quantity> s_byName = s_all.ToFrozenDictionary(q => q.Name, StringComparer.Ordinal);

    private static readonly FrozenSet<string> s_units = s_all.Where(q => q.Unit is not null).Select(q => q.Unit!).ToFrozenSet(StringComparer.Ordinal);

    public static IReadOnlyList<Quantity> All => s_all;

    public static Quantity? Find(string name) => s_byName.GetValueOrDefault(name);

    /// <summary>Whether <paramref name="unit"/> is on the fixed list (a quantity's unit or a currency code).</summary>
    public static bool IsKnownUnit(string unit) => s_units.Contains(unit) || IsCurrency(unit);

    /// <summary>A three-letter ISO currency code.</summary>
    public static bool IsCurrency(string unit) => unit.Length == 3 && unit.All(char.IsAsciiLetterUpper);

    /// <summary>
    /// Converts <paramref name="value"/> from the source's <paramref name="sourceUnit"/> to the quantity's unit.
    /// False when the source unit is not one Serenity knows for this quantity.
    /// </summary>
    public static bool TryConvert(Quantity quantity, string? sourceUnit, double value, out double converted)
    {
        converted = value;
        if (string.Equals(sourceUnit ?? string.Empty, quantity.Unit ?? string.Empty, StringComparison.Ordinal))
        {
            return true;
        }

        if (sourceUnit is not null && quantity.Alternatives.TryGetValue(sourceUnit, out (double Factor, double Offset) unit))
        {
            converted = value * unit.Factor + unit.Offset;
            return true;
        }

        return false;
    }

    /// <summary>Whether a value in <paramref name="sourceUnit"/> can be converted to the quantity's unit.</summary>
    public static bool CanConvert(Quantity quantity, string? sourceUnit) => TryConvert(quantity, sourceUnit, 0, out _);

    private static FrozenDictionary<string, (double Factor, double Offset)> Units(params (string Unit, double Factor, double Offset)[] units) =>
        units.ToFrozenDictionary(u => u.Unit, u => (u.Factor, u.Offset), StringComparer.Ordinal);
}
