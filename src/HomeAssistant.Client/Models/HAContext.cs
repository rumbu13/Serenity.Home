using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models;

/// <summary>The context of a state change, event or service call; links an effect to its cause.</summary>
/// <param name="Id">The context id.</param>
/// <param name="ParentId">The id of the context that caused this one (e.g. the automation run), if any.</param>
/// <param name="UserId">The user who caused it, if any.</param>
public sealed record HAContext(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("parent_id")] string? ParentId = null,
    [property: JsonPropertyName("user_id")] string? UserId = null);
