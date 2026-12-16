using HomeAssistant.Client.Models.Services;
using Serenity.Discovery;

namespace Serenity.Providers.HomeAssistant;

/// <summary>
/// Maps an HA selector to a value type. Instead of code per selector, a small table gives the base C# type
/// for the few selectors that are not strings, and three rules apply to whatever configuration keys a selector
/// has, so selectors HA adds later are typed correctly when they reuse those keys:
/// <list type="number">
/// <item><c>options</c> (without <c>custom_value</c>) → enumeration</item>
/// <item><c>min</c>/<c>max</c>/<c>step</c>/<c>unit</c> → range and unit; whole-number step and bounds → integer</item>
/// <item><c>multiple</c> → list</item>
/// </list>
/// </summary>
internal static class HASelectors
{
    private static readonly Dictionary<string, Type> s_baseTypes = new(StringComparer.Ordinal)
    {
        ["number"] = typeof(double),
        ["color_temp"] = typeof(int),
        ["boolean"] = typeof(bool),
        ["constant"] = typeof(bool),
        ["duration"] = typeof(TimeSpan),
        ["time"] = typeof(TimeOnly),
        ["date"] = typeof(DateOnly),
        ["datetime"] = typeof(DateTimeOffset),
    };

    // Selectors whose value is a structure; as a parameter they are passed through as key/value pairs.
    private static readonly HashSet<string> s_structured = ["object", "location", "media", "target", "area_filter"];

    public static ValueInfo ToValueInfo(HASelector selector, string nameForEnumeration)
    {
        HASelectorConfig config = selector.Config;

        ValueInfo type =
            config.Options is { Count: > 0 } options && !config.CustomValue
                ? new ValueInfo.Enumeration(HAStateTypes.Pascal(nameForEnumeration), [.. options.Select(o => o.Value)])
            : selector.Type == "color_rgb"
                ? new ValueInfo.List(ValueInfo.Of<int>())
            : s_structured.Contains(selector.Type)
                ? new ValueInfo.Map(ValueInfo.Of<string>(), ValueInfo.Of<string>())
            : Primitive(selector.Type, config);

        return config.Multiple ? new ValueInfo.List(type) : type;
    }

    private static ValueInfo.Primitive Primitive(string selectorType, HASelectorConfig config)
    {
        Type type = s_baseTypes.GetValueOrDefault(selectorType, typeof(string));

        if (type == typeof(double) && IsWholeNumberRange(config))
        {
            type = FitsInt32(config) ? typeof(int) : typeof(long);
        }

        ValueInfo.Primitive primitive = new(type);
        return primitive.IsNumeric
            ? primitive with
            {
                Min = config.Min,
                Max = config.Max,
                Step = config.Step?.Value,
                Unit = Unit(selectorType, config),
            }
            : primitive;
    }

    // Integer only when HA says so explicitly: a whole-number step and whole-number bounds.
    // No step, "any" or a fractional step keeps double, because services generally accept fractions then.
    private static bool IsWholeNumberRange(HASelectorConfig config) =>
        config.Step is { IsWholeNumber: true } && IsWhole(config.Min) && IsWhole(config.Max);

    private static bool IsWhole(double? value) => value is null || Math.Abs(value.Value - Math.Round(value.Value)) < 1e-9;

    private static bool FitsInt32(HASelectorConfig config) =>
        config.Min is { } min && config.Max is { } max && min >= int.MinValue && max <= int.MaxValue;

    private static string? Unit(string selectorType, HASelectorConfig config) =>
        selectorType == "color_temp"
            ? config.Unit == "mired" ? "mired" : "K"
            : config.UnitOfMeasurement ?? config.Unit;
}
