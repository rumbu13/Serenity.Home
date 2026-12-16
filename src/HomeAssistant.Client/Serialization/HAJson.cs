using System.Text.Json;
using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Serialization;

/// <summary>JSON settings matching Home Assistant: snake_case names, nulls omitted, case-insensitive reading.</summary>
internal static class HAJson
{
    public static JsonSerializerOptions SerializerOptions { get; } = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
    };
}
