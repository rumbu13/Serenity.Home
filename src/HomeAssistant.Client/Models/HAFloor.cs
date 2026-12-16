using System.Text.Json.Serialization;
using HomeAssistant.Client.Serialization;

namespace HomeAssistant.Client.Models;

/// <summary>An entry of the floor registry.</summary>
/// <param name="FloorId">The floor id.</param>
/// <param name="Name">The floor name.</param>
/// <param name="Level">The level: 0 for the ground floor, negative below ground.</param>
/// <param name="Icon">The icon, if set.</param>
/// <param name="Aliases">Voice assistant aliases.</param>
/// <param name="CreatedAt">When the entry was created.</param>
/// <param name="ModifiedAt">When the entry was last modified.</param>
public sealed record HAFloor(
    [property: JsonPropertyName("floor_id")] string FloorId,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("level")] int? Level = null,
    [property: JsonPropertyName("icon")] string? Icon = null,
    [property: JsonPropertyName("aliases")] IReadOnlyList<string>? Aliases = null,
    [property: JsonPropertyName("created_at"), JsonConverter(typeof(HAUnixTimestampConverter))] DateTimeOffset? CreatedAt = null,
    [property: JsonPropertyName("modified_at"), JsonConverter(typeof(HAUnixTimestampConverter))] DateTimeOffset? ModifiedAt = null);
