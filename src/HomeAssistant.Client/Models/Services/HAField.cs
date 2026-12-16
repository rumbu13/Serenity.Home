using System.Text.Json;
using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models.Services;

/// <summary>A service field, or a section that groups fields (see <see cref="IsSection"/>).</summary>
/// <param name="Name">The display name.</param>
/// <param name="Description">The description.</param>
/// <param name="Required">Whether the field must be given.</param>
/// <param name="Advanced">Whether the UI shows the field only in advanced mode.</param>
/// <param name="Example">An example value.</param>
/// <param name="Default">The default value.</param>
/// <param name="Selector">The value type, as a selector; <see langword="null"/> for sections.</param>
/// <param name="Filter">When the field applies; <see langword="null"/> when it always does.</param>
/// <param name="Collapsed">For sections: whether the UI shows the section collapsed.</param>
/// <param name="Fields">For sections: the grouped fields; <see langword="null"/> for plain fields.</param>
public sealed record HAField(
    [property: JsonPropertyName("name")] string? Name = null,
    [property: JsonPropertyName("description")] string? Description = null,
    [property: JsonPropertyName("required")] bool Required = false,
    [property: JsonPropertyName("advanced")] bool Advanced = false,
    [property: JsonPropertyName("example")] JsonElement? Example = null,
    [property: JsonPropertyName("default")] JsonElement? Default = null,
    [property: JsonPropertyName("selector")] HASelector? Selector = null,
    [property: JsonPropertyName("filter")] HAFieldFilter? Filter = null,
    [property: JsonPropertyName("collapsed")] bool Collapsed = false,
    [property: JsonPropertyName("fields")] IReadOnlyDictionary<string, HAField>? Fields = null)
{
    /// <summary>Whether this entry is a section (e.g. <c>advanced_fields</c>) that groups other fields rather than a field.</summary>
    [JsonIgnore]
    public bool IsSection => Fields is not null;
}
