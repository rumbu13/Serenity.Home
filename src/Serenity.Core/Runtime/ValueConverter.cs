using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Serenity.Runtime;

/// <summary>
/// Converts between neutral values (as providers report them, see <see cref="ThingValue"/>) and generated C# types:
/// enumerations by their <see cref="EnumMemberAttribute"/> source value, records through JSON.
/// </summary>
public static class ValueConverter
{
    private static readonly ConcurrentDictionary<Type, Dictionary<string, object>> s_enumsBySource = new();
    private static readonly ConcurrentDictionary<Type, Dictionary<object, string>> s_sourcesByEnum = new();

    /// <summary>JSON options for records and lists: case-insensitive members, enumerations by source value.</summary>
    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new EnumMemberConverterFactory() },
    };

    /// <summary>Converts a neutral value to <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">The generated property, parameter or payload type.</typeparam>
    /// <param name="value">The neutral value.</param>
    /// <exception cref="FormatException">The value can't be converted.</exception>
    public static T? To<T>(object? value)
    {
        if (value is null)
        {
            return default;
        }

        if (value is T typed)
        {
            return typed;
        }

        Type target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        try
        {
            object? result = value switch
            {
                string s when target.IsEnum => EnumFromSource(target, s),
                JsonElement json => json.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : json.Deserialize<T>(JsonOptions),
                IConvertible when target.IsPrimitive || target == typeof(decimal) => Convert.ChangeType(value, target, CultureInfo.InvariantCulture),
                _ => JsonSerializer.SerializeToElement(value, JsonOptions).Deserialize<T>(JsonOptions),
            };

            return (T?)result;
        }
        catch (Exception ex) when (ex is JsonException or InvalidCastException or OverflowException or NotSupportedException)
        {
            throw new FormatException($"Can't convert {value} ({value.GetType().Name}) to {typeof(T).Name}.", ex);
        }
    }

    /// <summary>Converts a generated C# value (a command argument) to neutral form.</summary>
    /// <param name="value">The value.</param>
    public static object? ToNeutral(object? value) => value switch
    {
        null => null,
        Enum e => SourceOf(e),
        string or bool or char or Guid or DateTime or DateTimeOffset or DateOnly or TimeOnly or TimeSpan or Uri => value,
        _ when value.GetType().IsPrimitive || value is decimal => value,
        _ => JsonSerializer.SerializeToElement(value, value.GetType(), JsonOptions),
    };

    private static object EnumFromSource(Type enumType, string source) =>
        s_enumsBySource.GetOrAdd(enumType, static t => t.GetFields(BindingFlags.Public | BindingFlags.Static)
                .ToDictionary(f => f.GetCustomAttribute<EnumMemberAttribute>()?.Value ?? f.Name, f => f.GetValue(null)!, StringComparer.OrdinalIgnoreCase))
            .TryGetValue(source, out object? value)
            ? value
            : throw new FormatException($"'{source}' is not a value of {enumType.Name}.");

    private static string SourceOf(Enum value) =>
        s_sourcesByEnum.GetOrAdd(value.GetType(), static t => t.GetFields(BindingFlags.Public | BindingFlags.Static)
                .ToDictionary(f => f.GetValue(null)!, f => f.GetCustomAttribute<EnumMemberAttribute>()?.Value ?? f.Name))
            .TryGetValue(value, out string? source)
            ? source
            : value.ToString();

    private sealed class EnumMemberConverterFactory : JsonConverterFactory
    {
        public override bool CanConvert(Type typeToConvert) => typeToConvert.IsEnum;

        public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
            (JsonConverter)Activator.CreateInstance(typeof(EnumMemberConverter<>).MakeGenericType(typeToConvert))!;
    }

    private sealed class EnumMemberConverter<TEnum> : JsonConverter<TEnum>
        where TEnum : struct, Enum
    {
        public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            (TEnum)EnumFromSource(typeof(TEnum), reader.GetString() ?? string.Empty);

        public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options) =>
            writer.WriteStringValue(SourceOf(value));
    }
}
