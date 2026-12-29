using System.Collections.Concurrent;
using AiDevHelpers.Plugins.Loader;

namespace AiDevHelpers.Plugins.Testing;

/// <summary>Setting values, secrets and the current repo for a plugin under test.</summary>
public sealed class FakeSettings : IPluginValueSource, ISecretResolver
{
    private readonly ConcurrentDictionary<(string Key, string? Repository), string> values = new();
    private readonly ConcurrentDictionary<string, string> secrets = new(StringComparer.Ordinal);
    private Action? changed;

    /// <summary>The repo the plugin's calls run in; null for none.</summary>
    public string? Repository { get; set; }

    /// <summary>Stores a value, globally or for one repo, and tells the plugin.</summary>
    public FakeSettings Set(string key, string value, string? repository = null)
    {
        values[(key, repository)] = value;
        changed?.Invoke();
        return this;
    }

    /// <summary>Stores a secret.</summary>
    public FakeSettings SetSecret(string key, string value)
    {
        secrets[key] = value;
        return this;
    }

    /// <inheritdoc />
    public string? Find(string pluginId, string key, string? repository) => values.GetValueOrDefault((key, repository));

    /// <inheritdoc />
    public IDisposable OnChanged(string pluginId, Action changed)
    {
        this.changed += changed;
        return new Subscription(() => this.changed -= changed);
    }

    /// <inheritdoc />
    public ValueTask<string?> ResolveAsync(string pluginId, string key, CancellationToken cancellationToken)
        => ValueTask.FromResult(secrets.GetValueOrDefault(key));

    private sealed class Subscription(Action stop) : IDisposable
    {
        public void Dispose() => stop();
    }
}
