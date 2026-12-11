using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace CoreSuite.IntegrationTests;

/// <summary>One captured log entry: the formatted message plus every structured value, for the privacy and security-entry tests.</summary>
public sealed record CapturedLog(string Category, LogLevel Level, EventId EventId, string Message, IReadOnlyDictionary<string, string?> Values, string? Exception)
{
    /// <summary>Everything an entry says, in one string: message, structured values and the exception text.</summary>
    public string AllText => string.Join('\n', new[] { Message, Exception }.Concat(Values.Select(pair => $"{pair.Key}={pair.Value}")).Where(text => text is not null));
}

/// <summary>
/// Records the host's log entries while a test has it switched on (<see cref="Start"/>); off otherwise, so the long suite does
/// not pile up entries. The shared collection runs serially, so one switch per factory is enough.
/// </summary>
public sealed class LogCapture : ILoggerProvider
{
    private readonly ConcurrentQueue<CapturedLog> _entries = new();

    private volatile bool _on;

    /// <summary>Category of the one entry written when the host starts; it is recorded even while the capture is off.</summary>
    public const string StartupCategory = "CoreSuite.Api.Observability.StartupSummary";

    private readonly ConcurrentQueue<CapturedLog> _startup = new();

    public IReadOnlyCollection<CapturedLog> Entries => _entries;

    /// <summary>The startup summary entries of the host (AC-18.5); the host starts before any test can switch the capture on.</summary>
    public IReadOnlyCollection<CapturedLog> Startup => _startup;

    /// <summary>Clears the buffer and starts recording; dispose the result to stop.</summary>
    public IDisposable Start()
    {
        _entries.Clear();
        _on = true;
        return new Stop(this);
    }

    public ILogger CreateLogger(string categoryName) => new Capturing(this, categoryName);

    public void Dispose()
    {
        // Nothing to release: the entries are plain memory.
    }

    private sealed class Stop(LogCapture owner) : IDisposable
    {
        public void Dispose() => owner._on = false;
    }

    private sealed class Capturing(LogCapture owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => (owner._on || category == StartupCategory) && logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            var values = new Dictionary<string, string?>();
            if (state is IEnumerable<KeyValuePair<string, object?>> pairs)
            {
                foreach (var (key, value) in pairs)
                {
                    values[key] = value?.ToString();
                }
            }

            var entry = new CapturedLog(category, logLevel, eventId, formatter(state, exception), values, exception?.ToString());
            (category == StartupCategory ? owner._startup : owner._entries).Enqueue(entry);
        }
    }
}
