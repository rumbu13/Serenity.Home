namespace Serenity.Runtime;

/// <summary>Tells a person something went wrong (a command failed after its retries). ntfy comes later.</summary>
public interface INotifier
{
    /// <summary>Sends a notification.</summary>
    /// <param name="title">A short title.</param>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Cancels sending.</param>
    Task NotifyAsync(string title, string message, CancellationToken cancellationToken);
}
