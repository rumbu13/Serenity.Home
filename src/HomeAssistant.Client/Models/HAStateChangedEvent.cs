using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models;

/// <summary>The data of a <c>state_changed</c> event.</summary>
/// <param name="EntityId">The entity whose state changed.</param>
/// <param name="OldState">The previous state; <see langword="null"/> when the entity was just added.</param>
/// <param name="NewState">The new state; <see langword="null"/> when the entity was removed.</param>
public sealed record HAStateChangedEvent(
    [property: JsonPropertyName("entity_id")] string EntityId,
    [property: JsonPropertyName("old_state")] HAEntityState? OldState = null,
    [property: JsonPropertyName("new_state")] HAEntityState? NewState = null);
