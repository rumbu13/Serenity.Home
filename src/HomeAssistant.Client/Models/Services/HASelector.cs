using System.Text.Json.Serialization;
using HomeAssistant.Client.Serialization;

namespace HomeAssistant.Client.Models.Services;

/// <summary>
/// A service field selector, e.g. <c>{"number": {"min": 0, "max": 100}}</c>. Home Assistant has dozens of selector
/// types, but their configurations share a small set of keys, so every selector is read into the same
/// <see cref="HASelectorConfig"/>; keys without a typed property are kept in <see cref="HASelectorConfig.Other"/>.
/// </summary>
/// <param name="Type">The selector type: <c>number</c>, <c>select</c>, <c>entity</c>, <c>text</c>, ...</param>
/// <param name="Config">The configuration; <see cref="HASelectorConfig.Empty"/> when the selector has none (<c>{"boolean": null}</c>).</param>
[JsonConverter(typeof(HASelectorConverter))]
public sealed record HASelector(string Type, HASelectorConfig Config);
