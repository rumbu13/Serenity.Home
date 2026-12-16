using System.Text.Json.Serialization;
using HomeAssistant.Client.Serialization;

namespace HomeAssistant.Client.Models.Services;

/// <summary>
/// A number selector step: a value, or <see cref="Any"/> for no stepping. Read from <c>1</c>, <c>"1"</c> or <c>"any"</c>;
/// any other string reads as <see cref="Any"/>.
/// </summary>
[JsonConverter(typeof(HAStepConverter))]
public readonly record struct HAStep
{
    private HAStep(double? value) => Value = value;

    /// <summary>No stepping: any value in range is allowed.</summary>
    public static HAStep Any => default;

    /// <summary>The step size; <see langword="null"/> means any value is allowed.</summary>
    public double? Value { get; }

    /// <summary>Whether any value is allowed (<c>"any"</c>).</summary>
    public bool IsAny => Value is null;

    /// <summary>Whether the step is a whole number of at least 1, so values are whole numbers when the bounds are too.</summary>
    public bool IsWholeNumber => Value is { } v && v >= 1 && Math.Abs(v - Math.Round(v)) < 1e-9;

    /// <summary>A step of <paramref name="value"/>.</summary>
    /// <param name="value">The step size; must be positive.</param>
    public static HAStep Of(double value)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
        return new(value);
    }
}
