using System.Text.Json.Serialization;
using HomeAssistant.Client.Serialization;

namespace HomeAssistant.Client.Models;

/// <summary>An entry of the label registry.</summary>
/// <param name="LabelId">The label id.</param>
/// <param name="Name">The label name.</param>
/// <param name="Description">The description, if set.</param>
/// <param name="Color">The color, if set.</param>
/// <param name="Icon">The icon, if set.</param>
/// <param name="CreatedAt">When the entry was created.</param>
/// <param name="ModifiedAt">When the entry was last modified.</param>
public sealed record HALabel(
    [property: JsonPropertyName("label_id")] string LabelId,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string? Description = null,
    [property: JsonPropertyName("color")] string? Color = null,
    [property: JsonPropertyName("icon")] string? Icon = null,
    [property: JsonPropertyName("created_at"), JsonConverter(typeof(HAUnixTimestampConverter))] DateTimeOffset? CreatedAt = null,
    [property: JsonPropertyName("modified_at"), JsonConverter(typeof(HAUnixTimestampConverter))] DateTimeOffset? ModifiedAt = null);
