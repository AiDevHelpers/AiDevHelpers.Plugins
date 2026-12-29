using Microsoft.Extensions.Logging;

namespace AiDevHelpers.Plugins.Loader;

// What a plugin logs goes to the host's logger under the plugin id, whatever category it asked for. The plugin cannot add a provider or
// close the host's factory.
internal sealed class PluginLoggerFactory(ILoggerFactory host, string pluginId, Version version) : ILoggerFactory
{
    private readonly KeyValuePair<string, object>[] scope = [new("PluginId", pluginId), new("PluginVersion", version.ToString())];

    public ILogger CreateLogger(string categoryName) => new Logger(host.CreateLogger(pluginId), scope);

    public void AddProvider(ILoggerProvider provider)
    {
        // Only the host decides where logs go.
    }

    public void Dispose()
    {
        // The host owns its factory.
    }

    private sealed class Logger(ILogger inner, KeyValuePair<string, object>[] scope) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => inner.BeginScope(state);

        public bool IsEnabled(LogLevel logLevel) => inner.IsEnabled(logLevel);

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            using (inner.BeginScope(scope))
            {
                inner.Log(logLevel, eventId, state, exception, formatter);
            }
        }
    }
}
