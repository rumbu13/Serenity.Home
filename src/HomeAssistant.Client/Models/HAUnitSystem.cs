using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models;

/// <summary>The units Home Assistant is configured to use.</summary>
/// <param name="Length">Length unit, e.g. <c>km</c>.</param>
/// <param name="AccumulatedPrecipitation">Accumulated precipitation unit, e.g. <c>mm</c>.</param>
/// <param name="Area">Area unit, e.g. <c>m²</c>.</param>
/// <param name="Mass">Mass unit, e.g. <c>g</c>.</param>
/// <param name="Pressure">Pressure unit, e.g. <c>Pa</c>.</param>
/// <param name="Temperature">Temperature unit, e.g. <c>°C</c>.</param>
/// <param name="Volume">Volume unit, e.g. <c>L</c>.</param>
/// <param name="WindSpeed">Wind speed unit, e.g. <c>m/s</c>.</param>
public sealed record HAUnitSystem(
    [property: JsonPropertyName("length")] string Length,
    [property: JsonPropertyName("accumulated_precipitation")] string AccumulatedPrecipitation,
    [property: JsonPropertyName("area")] string Area,
    [property: JsonPropertyName("mass")] string Mass,
    [property: JsonPropertyName("pressure")] string Pressure,
    [property: JsonPropertyName("temperature")] string Temperature,
    [property: JsonPropertyName("volume")] string Volume,
    [property: JsonPropertyName("wind_speed")] string WindSpeed);
