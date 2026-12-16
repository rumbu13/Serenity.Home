using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models.Services;

/// <summary>Describes whether a service returns a response.</summary>
/// <param name="Optional">
/// <see langword="true"/> when the response is optional (ask with <c>return_response</c>);
/// <see langword="false"/> when the service always requires asking for it.
/// </param>
public sealed record HAServiceResponse(
    [property: JsonPropertyName("optional")] bool Optional = false);
