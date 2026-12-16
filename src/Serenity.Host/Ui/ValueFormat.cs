using System.Collections;
using System.Globalization;
using System.Text.Json;
using Serenity.Runtime;

namespace Serenity.Host.Ui;

/// <summary>Values for display.</summary>
public static class ValueFormat
{
    public static string Format(object? value) => value switch
    {
        null => "—",
        bool b => b ? "on" : "off",
        double d => Math.Round(d, 2).ToString(CultureInfo.InvariantCulture),
        float f => Math.Round(f, 2).ToString(CultureInfo.InvariantCulture),
        decimal m => m.ToString(CultureInfo.InvariantCulture),
        DateTimeOffset t => When(t),
        DateTime t => When(new DateTimeOffset(t)),
        TimeSpan span => Duration(span),
        Enum e => ValueConverter.ToNeutral(e)?.ToString() ?? e.ToString(),
        string s => s.Length == 0 ? "(empty)" : s,
        IDictionary map => Json(map),
        IEnumerable list => List(list),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ when value.GetType().IsClass => Record(value),
        _ => value.ToString() ?? string.Empty,
    };

    public static string When(DateTimeOffset? time)
    {
        if (time is not { } t)
        {
            return "—";
        }

        DateTimeOffset local = t.ToLocalTime();
        TimeSpan ago = DateTimeOffset.Now - local;
        return ago < TimeSpan.FromMinutes(1) && ago >= TimeSpan.Zero ? $"{(int)ago.TotalSeconds}s ago"
            : local.Date == DateTimeOffset.Now.Date ? local.ToString("HH:mm:ss", CultureInfo.InvariantCulture)
            : local.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    }

    public static string Duration(TimeSpan span) =>
        span.TotalDays >= 1 ? $"{(int)span.TotalDays}d {span.Hours}h"
        : span.TotalHours >= 1 ? $"{(int)span.TotalHours}h {span.Minutes}m"
        : span.TotalMinutes >= 1 ? $"{(int)span.TotalMinutes}m {span.Seconds}s"
        : span.TotalSeconds >= 1 ? $"{span.TotalSeconds:0.#}s"
        : $"{span.TotalMilliseconds:0}ms";

    /// <summary>A list of records as rows and columns (for a table), or null when the value is something else.</summary>
    public static (IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows)? Table(object? value)
    {
        if (value is not IEnumerable list || value is string || value is IDictionary)
        {
            return null;
        }

        List<object> items = [.. list.Cast<object?>().OfType<object>()];
        Type? type = items.FirstOrDefault()?.GetType();
        if (type is null || !type.IsClass || type == typeof(string))
        {
            return null;
        }

        System.Reflection.PropertyInfo[] members = [.. type.GetProperties().Where(p => p.GetIndexParameters().Length == 0 && p.Name != "Id")];
        return ([.. members.Select(m => m.Name)], [.. items.Select(i => (IReadOnlyList<string>)[.. members.Select(m => Format(m.GetValue(i)))])]);
    }

    public static string TypeName(Type type) =>
        Nullable.GetUnderlyingType(type) is { } inner ? TypeName(inner) + "?"
        : type.IsGenericType ? $"{type.Name[..type.Name.IndexOf('`', StringComparison.Ordinal)]}<{string.Join(", ", type.GetGenericArguments().Select(TypeName))}>"
        : type.Name;

    // A record as its non-empty members: "Dune · Movie · year 2021 · runTime 2h 36m".
    private static string Record(object value) =>
        string.Join(" · ", value.GetType().GetProperties()
            .Where(p => p.GetIndexParameters().Length == 0)
            .Select(p => (p.Name, Value: p.GetValue(value)))
            .Where(m => m.Value is not null && m.Value is not "" && m.Name != "Id")
            .Select(m => m.Name is "Name" or "Type" or "Title" ? Format(m.Value) : $"{Camel(m.Name)} {Format(m.Value)}"));

    private static string List(IEnumerable list)
    {
        List<string> items = [.. list.Cast<object?>().Take(6).Select(Format)];
        int count = list.Cast<object?>().Count();
        return count == 0 ? "(none)" : string.Join(" | ", items) + (count > items.Count ? $" | … {count} in all" : string.Empty);
    }

    private static string Camel(string name) => char.ToLowerInvariant(name[0]) + name[1..];

    private static string Json(object value)
    {
        string json = JsonSerializer.Serialize(value, ValueConverter.JsonOptions);
        return json.Length > 400 ? json[..400] + "…" : json;
    }
}
