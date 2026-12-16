using Serenity.Things;

namespace Serenity.Runtime;

/// <summary>A command still failed after its retries.</summary>
public sealed class CommandFailedException : Exception
{
    /// <summary>Creates the exception.</summary>
    public CommandFailedException()
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message.</param>
    public CommandFailedException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The last failure.</param>
    public CommandFailedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    internal CommandFailedException(CommandCall call, int attempts, Exception innerException)
        : base($"{call} failed after {attempts} attempts: {innerException.Message}", innerException)
    {
    }
}
