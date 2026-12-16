namespace HomeAssistant.Client;

/// <summary>Home Assistant answered a WebSocket command with an error.</summary>
public sealed class HACommandException : Exception
{
    /// <summary>Creates an exception for a failed command.</summary>
    /// <param name="commandType">The command that failed.</param>
    /// <param name="code">The error code from Home Assistant, e.g. <c>not_found</c> or <c>invalid_format</c>.</param>
    /// <param name="message">The error message from Home Assistant.</param>
    public HACommandException(string commandType, string code, string message)
        : base($"Home Assistant command '{commandType}' failed ({code}): {message}")
    {
        CommandType = commandType;
        Code = code;
    }

    /// <summary>Creates an exception without details.</summary>
    public HACommandException()
        : this(string.Empty, string.Empty, string.Empty)
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    /// <param name="message">The message.</param>
    public HACommandException(string message)
        : base(message)
    {
        CommandType = string.Empty;
        Code = string.Empty;
    }

    /// <summary>Creates an exception with a message and an inner exception.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public HACommandException(string message, Exception innerException)
        : base(message, innerException)
    {
        CommandType = string.Empty;
        Code = string.Empty;
    }

    /// <summary>The command that failed.</summary>
    public string CommandType { get; }

    /// <summary>The error code from Home Assistant, e.g. <c>not_found</c>, <c>invalid_format</c>, <c>home_assistant_error</c>.</summary>
    public string Code { get; }
}
