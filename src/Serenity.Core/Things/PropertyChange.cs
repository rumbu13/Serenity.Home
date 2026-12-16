namespace Serenity.Things;

/// <summary>A change of a property's value or status.</summary>
/// <typeparam name="T">The value type.</typeparam>
/// <param name="OldValue">The previous value.</param>
/// <param name="OldStatus">The previous status.</param>
/// <param name="NewValue">The new value.</param>
/// <param name="NewStatus">The new status.</param>
/// <param name="Timestamp">When it changed.</param>
public readonly record struct PropertyChange<T>(T? OldValue, ValueStatus OldStatus, T? NewValue, ValueStatus NewStatus, DateTimeOffset Timestamp);
