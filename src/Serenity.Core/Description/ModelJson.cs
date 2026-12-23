using System.Collections;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Serenity.Description;

/// <summary>Reads and writes <c>model/&lt;provider&gt;.json</c>.</summary>
public static class ModelJson
{
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    public static string Serialize(ProviderModel model) => JsonSerializer.Serialize(model, Options);

    public static ProviderModel Deserialize(string json) =>
        JsonSerializer.Deserialize<ProviderModel>(json, Options) ?? throw new JsonException("The model file is empty.");

    public static async Task WriteAsync(string path, ProviderModel model, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        await File.WriteAllTextAsync(path, Serialize(model) + "\n", cancellationToken).ConfigureAwait(false);
    }

    public static async Task<ProviderModel> ReadAsync(string path, CancellationToken cancellationToken) =>
        Deserialize(await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false));

    private static JsonSerializerOptions CreateOptions()
    {
        JsonSerializerOptions options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keep "°C" readable in a file meant for diffs
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { SkipEmptyCollections } },
        };

        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        options.Converters.Add(new TypeRefConverter());
        options.Converters.Add(new NamedTypeConverter());
        options.MakeReadOnly();
        return options;
    }

    // Empty lists are left out, so a floor is one line and diffs stay small.
    private static void SkipEmptyCollections(JsonTypeInfo typeInfo)
    {
        foreach (JsonPropertyInfo property in typeInfo.Properties)
        {
            if (property.PropertyType != typeof(string) && typeof(IEnumerable).IsAssignableFrom(property.PropertyType))
            {
                property.ShouldSerialize = (_, value) => value is not ICollection { Count: 0 };
            }
        }
    }

    private sealed class TypeRefConverter : JsonConverter<TypeRef>
    {
        public override TypeRef Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            Parse(JsonElement.ParseValue(ref reader));

        public override void Write(Utf8JsonWriter writer, TypeRef value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            switch (value)
            {
                case TypeRef.Primitive primitive:
                    writer.WriteString("primitive", JsonNamingPolicy.CamelCase.ConvertName(primitive.Kind.ToString()));
                    if (primitive.Unit is not null)
                    {
                        writer.WriteString("unit", primitive.Unit);
                    }

                    WriteNumber(writer, "min", primitive.Min);
                    WriteNumber(writer, "max", primitive.Max);
                    WriteNumber(writer, "step", primitive.Step);
                    break;
                case TypeRef.Ref reference:
                    writer.WriteString("ref", reference.Name);
                    break;
                case TypeRef.ListOf list:
                    writer.WritePropertyName("list");
                    Write(writer, list.Item, options);
                    break;
                case TypeRef.MapOf map:
                    writer.WritePropertyName("map");
                    writer.WriteStartObject();
                    writer.WritePropertyName("key");
                    Write(writer, map.Key, options);
                    writer.WritePropertyName("value");
                    Write(writer, map.Value, options);
                    writer.WriteEndObject();
                    break;
                case TypeRef.NullableOf nullable:
                    writer.WritePropertyName("nullable");
                    Write(writer, nullable.Inner, options);
                    break;
            }

            writer.WriteEndObject();
        }

        private static void WriteNumber(Utf8JsonWriter writer, string name, double? value)
        {
            if (value is { } number)
            {
                writer.WriteNumber(name, number);
            }
        }

        private static TypeRef Parse(JsonElement element)
        {
            if (element.TryGetProperty("primitive", out JsonElement primitive))
            {
                return new TypeRef.Primitive(Enum.Parse<PrimitiveKind>(primitive.GetString()!, ignoreCase: true))
                {
                    Unit = element.TryGetProperty("unit", out JsonElement unit) ? unit.GetString() : null,
                    Min = Number(element, "min"),
                    Max = Number(element, "max"),
                    Step = Number(element, "step"),
                };
            }

            if (element.TryGetProperty("ref", out JsonElement reference))
            {
                return new TypeRef.Ref(reference.GetString()!);
            }

            if (element.TryGetProperty("list", out JsonElement list))
            {
                return new TypeRef.ListOf(Parse(list));
            }

            if (element.TryGetProperty("map", out JsonElement map))
            {
                return new TypeRef.MapOf(Parse(map.GetProperty("key")), Parse(map.GetProperty("value")));
            }

            if (element.TryGetProperty("nullable", out JsonElement nullable))
            {
                return new TypeRef.NullableOf(Parse(nullable));
            }

            throw new JsonException($"Not a type: {element.GetRawText()}");
        }

        private static double? Number(JsonElement element, string name) =>
            element.TryGetProperty(name, out JsonElement value) ? value.GetDouble() : null;
    }

    private sealed class NamedTypeConverter : JsonConverter<NamedType>
    {
        public override NamedType Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            JsonElement element = JsonElement.ParseValue(ref reader);
            if (element.TryGetProperty("enum", out JsonElement name))
            {
                return new EnumType(name.GetString()!, [.. element.GetProperty("values").EnumerateArray().Select(v => v.GetString()!)]);
            }

            if (element.TryGetProperty("record", out name))
            {
                return new RecordType(
                    name.GetString()!,
                    [.. element.GetProperty("members").EnumerateArray().Select(m => m.Deserialize<Member>(options)!)]);
            }

            throw new JsonException($"Not a named type: {element.GetRawText()}");
        }

        public override void Write(Utf8JsonWriter writer, NamedType value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            switch (value)
            {
                case EnumType enumeration:
                    writer.WriteString("enum", enumeration.Name);
                    writer.WriteStartArray("values");
                    foreach (string item in enumeration.Values)
                    {
                        writer.WriteStringValue(item);
                    }

                    writer.WriteEndArray();
                    break;
                case RecordType record:
                    writer.WriteString("record", record.Name);
                    writer.WritePropertyName("members");
                    JsonSerializer.Serialize(writer, record.Members, options);
                    break;
            }

            writer.WriteEndObject();
        }
    }
}
