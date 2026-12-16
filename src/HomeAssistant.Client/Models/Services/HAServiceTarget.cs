using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models.Services;

/// <summary>The target of a service call. Home Assistant acts on everything any set member refers to.</summary>
/// <param name="EntityId">Entity ids.</param>
/// <param name="DeviceId">Device ids.</param>
/// <param name="AreaId">Area ids.</param>
/// <param name="FloorId">Floor ids.</param>
/// <param name="LabelId">Label ids.</param>
public sealed record HAServiceTarget(
    [property: JsonPropertyName("entity_id")] IReadOnlyList<string>? EntityId = null,
    [property: JsonPropertyName("device_id")] IReadOnlyList<string>? DeviceId = null,
    [property: JsonPropertyName("area_id")] IReadOnlyList<string>? AreaId = null,
    [property: JsonPropertyName("floor_id")] IReadOnlyList<string>? FloorId = null,
    [property: JsonPropertyName("label_id")] IReadOnlyList<string>? LabelId = null)
{
    /// <summary>A target of one or more entities.</summary>
    /// <param name="entityIds">The entity ids.</param>
    public static HAServiceTarget Entities(params IReadOnlyList<string> entityIds) => new(EntityId: entityIds);
}
