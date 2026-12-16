using System.Text.Json.Serialization;
using HomeAssistant.Client.Serialization;

namespace HomeAssistant.Client.Models.Services;

/// <summary>A selector option.</summary>
/// <param name="Value">The value passed to the service.</param>
/// <param name="Label">The display label; equals <paramref name="Value"/> when the option was a plain string.</param>
[JsonConverter(typeof(HASelectOptionConverter))]
public sealed record HASelectOption(string Value, string Label);
