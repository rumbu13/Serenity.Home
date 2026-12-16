using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models.Services;

/// <summary>A service as described by <c>get_services</c>.</summary>
/// <param name="Name">The display name.</param>
/// <param name="Description">The description.</param>
/// <param name="Fields">The fields by key. Entries with <see cref="HAField.IsSection"/> group further fields.</param>
/// <param name="Target">What the service can act on; <see langword="null"/> when it takes no target.</param>
/// <param name="Response">Whether the service returns a response; <see langword="null"/> when it never does.</param>
public sealed record HAService(
    [property: JsonPropertyName("name")] string? Name = null,
    [property: JsonPropertyName("description")] string? Description = null,
    [property: JsonPropertyName("fields")] IReadOnlyDictionary<string, HAField>? Fields = null,
    [property: JsonPropertyName("target")] HATarget? Target = null,
    [property: JsonPropertyName("response")] HAServiceResponse? Response = null);
