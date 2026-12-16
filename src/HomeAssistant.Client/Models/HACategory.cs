using System.Text.Json.Serialization;
using HomeAssistant.Client.Serialization;

namespace HomeAssistant.Client.Models;

/// <summary>An entry of the category registry. Categories group automations, scripts or scenes.</summary>
/// <param name="CategoryId">The category id.</param>
/// <param name="Name">The category name.</param>
/// <param name="Scope">What the category applies to: <c>automation</c>, <c>script</c> or <c>scene</c>.</param>
/// <param name="Icon">The icon, if set.</param>
/// <param name="CreatedAt">When the entry was created.</param>
/// <param name="ModifiedAt">When the entry was last modified.</param>
public sealed record HACategory(
    [property: JsonPropertyName("category_id")] string CategoryId,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("scope")] string Scope,
    [property: JsonPropertyName("icon")] string? Icon = null,
    [property: JsonPropertyName("created_at"), JsonConverter(typeof(HAUnixTimestampConverter))] DateTimeOffset? CreatedAt = null,
    [property: JsonPropertyName("modified_at"), JsonConverter(typeof(HAUnixTimestampConverter))] DateTimeOffset? ModifiedAt = null);
