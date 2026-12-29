namespace AiDevHelpers.Plugins;

/// <summary>
/// A plugin's declared settings. During a tool call a repo value wins over the global one; outside a call only global values and defaults
/// are seen.
/// </summary>
public interface IPluginSettings
{
    /// <summary>Raised after a stored value changed.</summary>
    event EventHandler? Changed;

    /// <summary>The value of a declared key, or its default; default(T) when there is neither.</summary>
    /// <exception cref="ArgumentException">The key is not declared in plugin.xml.</exception>
    /// <exception cref="InvalidOperationException">The key is a secret.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "Get is the clearest name; the hosts are C#.")]
    T? Get<T>(string key);

    /// <summary>The value of a declared secret key; null when unset or when no secrets provider is present.</summary>
    /// <exception cref="ArgumentException">The key is not declared in plugin.xml.</exception>
    /// <exception cref="InvalidOperationException">The key is not a secret.</exception>
    ValueTask<string?> GetSecretAsync(string key, CancellationToken cancellationToken = default);
}
