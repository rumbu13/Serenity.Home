namespace Serenity.Providers.HomeAssistant;

/// <summary>Thing ids for Home Assistant objects. Entities keep their HA entity id.</summary>
internal static class HAIds
{
    public const string Instance = "ha:instance";

    public static string Floor(string floorId) => $"ha:floor.{floorId}";

    public static string Area(string areaId) => $"ha:area.{areaId}";

    public static string Label(string labelId) => $"ha:label.{labelId}";

    public static string Device(string deviceId) => $"ha:device.{deviceId}";

    public static string Entity(string entityId) => $"ha:{entityId}";

    /// <summary>The domain part of an entity id: <c>light</c> for <c>light.kitchen</c>.</summary>
    public static string DomainOf(string entityId) => entityId[..entityId.IndexOf('.', StringComparison.Ordinal)];

    /// <summary>The object part of an entity id: <c>kitchen</c> for <c>light.kitchen</c>.</summary>
    public static string ObjectIdOf(string entityId) => entityId[(entityId.IndexOf('.', StringComparison.Ordinal) + 1)..];
}
