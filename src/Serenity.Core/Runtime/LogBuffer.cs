using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Serenity.Runtime;

/// <summary>A log entry kept for the interface.</summary>
/// <param name="Time">When.</param>
/// <param name="Level">The level.</param>
/// <param name="Category">The logger category, shortened (<c>HomeAssistantConnector</c>).</param>
/// <param name="Message">The message.</param>
/// <param name="Exception">The exception, if any.</param>
public sealed record LogItem(DateTimeOffset Time, LogLevel Level, string Category, string Message, string? Exception);

/// <summary>
/// Keeps the last log entries in memory (information and above) for the interface's live log. Register with
/// <c>builder.Logging.AddProvider(buffer)</c>.
/// </summary>
public sealed class LogBuffer : ILoggerProvider
{
    private const int Capacity = 1000;
    private readonly ConcurrentQueue<LogItem> _items = new();

    /// <summary>Raised for every new entry.</summary>
    public event Action<LogItem>? Added;

    /// <summary>The kept entries, oldest first.</summary>
    public IReadOnlyList<LogItem> Items => [.. _items];

    /// <inheritdoc/>
    public ILogger CreateLogger(string categoryName) =>
        new BufferLogger(this, categoryName[(categoryName.LastIndexOf('.') + 1)..], Noisy(categoryName));

    /// <inheritdoc/>
    public void Dispose()
    {
    }

    private void Add(LogItem item)
    {
        _items.Enqueue(item);
        while (_items.Count > Capacity && _items.TryDequeue(out _))
        {
        }

        Added?.Invoke(item);
    }

    // Framework request lines (ASP.NET, HTTP clients) would drown everything else; their warnings still show.
    private static bool Noisy(string category) =>
        category.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal)
        || category.StartsWith("System.Net.Http", StringComparison.Ordinal)
        || category.StartsWith("Microsoft.Extensions.Http", StringComparison.Ordinal);

    private sealed class BufferLogger(LogBuffer buffer, string category, bool noisy) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= (noisy ? LogLevel.Warning : LogLevel.Information);

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                ArgumentNullException.ThrowIfNull(formatter);
                buffer.Add(new LogItem(DateTimeOffset.Now, logLevel, category, formatter(state, exception), exception?.Message));
            }
        }
    }
}
