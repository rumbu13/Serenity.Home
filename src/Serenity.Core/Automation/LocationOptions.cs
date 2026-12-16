namespace Serenity.Automation;

/// <summary>Where the house is (<c>Serenity:Location</c>), for daily times and sunrise/sunset.</summary>
public sealed class LocationOptions
{
    /// <summary>The IANA time zone of the house, e.g. <c>Europe/Bucharest</c>. Empty: the machine's (an LXC is often UTC).</summary>
    public string TimeZone { get; set; } = string.Empty;

    /// <summary>Latitude in degrees, north positive; needed for sunrise and sunset.</summary>
    public double? Latitude { get; set; }

    /// <summary>Longitude in degrees, east positive; needed for sunrise and sunset.</summary>
    public double? Longitude { get; set; }
}
