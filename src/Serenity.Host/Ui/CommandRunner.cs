using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Serenity.Runtime;
using Serenity.Things;

namespace Serenity.Host.Ui;

/// <summary>Turns the text typed in the interface into command arguments and runs the command.</summary>
public static class CommandRunner
{
    public static async Task<string> RunAsync(Thing thing, CommandView command, IReadOnlyDictionary<string, string?> inputs, CancellationToken cancellationToken)
    {
        object?[] arguments = [.. command.Parameters.Select(p => Parse(p, inputs.GetValueOrDefault(p.Name!)))];
        CommandCall call = (CommandCall)command.Method.Invoke(thing, arguments)!;
        await call.ExecuteAsync(cancellationToken).ConfigureAwait(false);
        return $"{call} done";
    }

    /// <summary>What to show for a parameter: a choice list for enums and booleans, else a text box.</summary>
    public static IReadOnlyList<string>? Choices(ParameterInfo parameter)
    {
        Type type = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
        return type == typeof(bool) ? ["true", "false"]
            : type.IsEnum ? [.. Enum.GetValues(type).Cast<Enum>().Select(e => ValueConverter.ToNeutral(e)!.ToString()!)]
            : null;
    }

    public static string Hint(ParameterInfo parameter)
    {
        Type type = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
        return type == typeof(TimeSpan) ? "hh:mm:ss"
            : type == typeof(DateTimeOffset) || type == typeof(DateTime) ? "yyyy-MM-dd HH:mm"
            : type == typeof(string) ? "text"
            : type.IsPrimitive || type == typeof(decimal) ? "number"
            : "JSON";
    }

    private static object? Parse(ParameterInfo parameter, string? text)
    {
        Type type = parameter.ParameterType;
        Type inner = Nullable.GetUnderlyingType(type) ?? type;
        if (string.IsNullOrWhiteSpace(text))
        {
            return parameter.HasDefaultValue ? parameter.DefaultValue
                : inner == typeof(string) ? string.Empty
                : throw new ArgumentException($"{parameter.Name} is required.");
        }

        text = text.Trim();
        return inner == typeof(string) ? text
            : inner == typeof(TimeSpan) ? TimeSpan.Parse(text, CultureInfo.InvariantCulture)
            : inner == typeof(DateTimeOffset) ? DateTimeOffset.Parse(text, CultureInfo.CurrentCulture)
            : inner.IsEnum ? typeof(ValueConverter).GetMethod(nameof(ValueConverter.To))!.MakeGenericMethod(type).Invoke(null, [text])
            : inner.IsPrimitive || inner == typeof(decimal) ? Convert.ChangeType(text, inner, CultureInfo.InvariantCulture)
            : JsonSerializer.Deserialize(text, type, ValueConverter.JsonOptions);
    }
}
