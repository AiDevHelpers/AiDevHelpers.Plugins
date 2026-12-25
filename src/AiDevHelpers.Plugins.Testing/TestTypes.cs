using System.Collections.Concurrent;
using AiDevHelpers.Plugins.Loader;
using Microsoft.Extensions.Logging;

namespace AiDevHelpers.Plugins.Testing;

/// <summary>Why a host would skip the plugin.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1032:Implement standard exception constructors", Justification = "It is meaningless without a reason.")]
public sealed class PluginSetupException : Exception
{
    internal PluginSetupException(SkipReason reason, string message, Exception? inner = null)
        : base($"{reason}: {message}", inner) => Reason = reason;

    /// <summary>The loader's reason.</summary>
    public SkipReason Reason { get; }
}

/// <summary>One thing a plugin logged.</summary>
public sealed class PluginLogEntry
{
    internal PluginLogEntry(LogLevel level, string category, string message, Exception? exception)
    {
        Level = level;
        Category = category;
        Message = message;
        Exception = exception;
    }

    /// <summary>The level.</summary>
    public LogLevel Level { get; }

    /// <summary>The logger's category.</summary>
    public string Category { get; }

    /// <summary>The formatted message.</summary>
    public string Message { get; }

    /// <summary>The exception, if any.</summary>
    public Exception? Exception { get; }
}

internal sealed class CapturingLoggerFactory : ILoggerFactory
{
    private readonly ConcurrentQueue<PluginLogEntry> entries = new();

    public IReadOnlyList<PluginLogEntry> Entries => [.. entries];

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, entries);

    public void AddProvider(ILoggerProvider provider)
    {
        // Entries are only captured.
    }

    public void Dispose()
    {
        // Nothing to release.
    }

    private sealed class Logger(string category, ConcurrentQueue<PluginLogEntry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => entries.Enqueue(new PluginLogEntry(logLevel, category, formatter(state, exception), exception));
    }
}
