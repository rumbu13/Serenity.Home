using System.Text.Json.Serialization;
using HomeAssistant.Client.Serialization;

namespace HomeAssistant.Client.Models;

/// <summary>An entry of the area registry.</summary>
/// <param name="AreaId">The area id.</param>
/// <param name="Name">The area name.</param>
/// <param name="FloorId">The floor the area is on, if any.</param>
/// <param name="Icon">The icon, if set.</param>
/// <param name="Picture">The picture URL, if set.</param>
/// <param name="Aliases">Voice assistant aliases.</param>
/// <param name="Labels">Label ids.</param>
/// <param name="HumidityEntityId">The entity used as the area's humidity, if set.</param>
/// <param name="TemperatureEntityId">The entity used as the area's temperature, if set.</param>
/// <param name="CreatedAt">When the entry was created.</param>
/// <param name="ModifiedAt">When the entry was last modified.</param>
public sealed record HAArea(
    [property: JsonPropertyName("area_id")] string AreaId,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("floor_id")] string? FloorId = null,
    [property: JsonPropertyName("icon")] string? Icon = null,
    [property: JsonPropertyName("picture")] string? Picture = null,
    [property: JsonPropertyName("aliases")] IReadOnlyList<string>? Aliases = null,
    [property: JsonPropertyName("labels")] IReadOnlyList<string>? Labels = null,
    [property: JsonPropertyName("humidity_entity_id")] string? HumidityEntityId = null,
    [property: JsonPropertyName("temperature_entity_id")] string? TemperatureEntityId = null,
    [property: JsonPropertyName("created_at"), JsonConverter(typeof(HAUnixTimestampConverter))] DateTimeOffset? CreatedAt = null,
    [property: JsonPropertyName("modified_at"), JsonConverter(typeof(HAUnixTimestampConverter))] DateTimeOffset? ModifiedAt = null);
