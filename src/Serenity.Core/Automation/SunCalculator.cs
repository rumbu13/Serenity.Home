namespace Serenity.Automation;

/// <summary>
/// Sunrise and sunset from coordinates (the Almanac for Computers algorithm, about a minute of accuracy), so they work
/// without any source.
/// </summary>
public static class SunCalculator
{
    private const double Zenith = 90.833; // the sun's upper edge on the horizon, with refraction

    /// <summary>When the sun rises on a local date; <see langword="null"/> when it doesn't (polar day or night).</summary>
    /// <param name="date">The local date.</param>
    /// <param name="latitude">Latitude in degrees, north positive.</param>
    /// <param name="longitude">Longitude in degrees, east positive.</param>
    /// <param name="zone">The local time zone.</param>
    public static DateTimeOffset? Sunrise(DateOnly date, double latitude, double longitude, TimeZoneInfo zone) =>
        Event(date, latitude, longitude, zone, rising: true);

    /// <summary>When the sun sets on a local date; <see langword="null"/> when it doesn't (polar day or night).</summary>
    /// <param name="date">The local date.</param>
    /// <param name="latitude">Latitude in degrees, north positive.</param>
    /// <param name="longitude">Longitude in degrees, east positive.</param>
    /// <param name="zone">The local time zone.</param>
    public static DateTimeOffset? Sunset(DateOnly date, double latitude, double longitude, TimeZoneInfo zone) =>
        Event(date, latitude, longitude, zone, rising: false);

    private static DateTimeOffset? Event(DateOnly date, double latitude, double longitude, TimeZoneInfo zone, bool rising)
    {
        ArgumentNullException.ThrowIfNull(zone);

        double lngHour = longitude / 15;
        double t = date.DayOfYear + (((rising ? 6 : 18) - lngHour) / 24);
        double m = (0.9856 * t) - 3.289;
        double l = Normalize(m + (1.916 * Sin(m)) + (0.020 * Sin(2 * m)) + 282.634, 360);

        double ra = Normalize(Degrees(Math.Atan(0.91764 * Tan(l))), 360);
        ra = (ra + ((Math.Floor(l / 90) * 90) - (Math.Floor(ra / 90) * 90))) / 15;

        double sinDec = 0.39782 * Sin(l);
        double cosDec = Math.Cos(Math.Asin(sinDec));
        double cosH = (Cos(Zenith) - (sinDec * Sin(latitude))) / (cosDec * Cos(latitude));
        if (cosH is > 1 or < -1)
        {
            return null;
        }

        double h = (rising ? 360 - Degrees(Math.Acos(cosH)) : Degrees(Math.Acos(cosH))) / 15;
        double localMeanTime = h + ra - (0.06571 * t) - 6.622;
        double utcHours = Normalize(localMeanTime - lngHour, 24);

        DateTimeOffset utc = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).AddHours(utcHours);
        DateTimeOffset local = TimeZoneInfo.ConvertTime(utc, zone);

        // The UTC hour can fall on the day before or after the local date; keep the event on the asked day.
        int shift = DateOnly.FromDateTime(local.DateTime).DayNumber - date.DayNumber;
        return shift == 0 ? local : TimeZoneInfo.ConvertTime(utc.AddDays(-shift), zone);
    }

    private static double Sin(double degrees) => Math.Sin(degrees * Math.PI / 180);

    private static double Cos(double degrees) => Math.Cos(degrees * Math.PI / 180);

    private static double Tan(double degrees) => Math.Tan(degrees * Math.PI / 180);

    private static double Degrees(double radians) => radians * 180 / Math.PI;

    private static double Normalize(double value, double range) => ((value % range) + range) % range;
}
