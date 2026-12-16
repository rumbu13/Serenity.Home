using Microsoft.Extensions.Logging;

namespace Serenity.Runtime;

/// <summary>The default <see cref="INotifier"/>: writes a warning to the log.</summary>
public sealed partial class LogNotifier(ILogger<LogNotifier> logger) : INotifier
{
    /// <inheritdoc/>
    public Task NotifyAsync(string title, string message, CancellationToken cancellationToken)
    {
        LogNotification(logger, title, message);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Title}: {Message}")]
    private static partial void LogNotification(ILogger logger, string title, string message);
}
