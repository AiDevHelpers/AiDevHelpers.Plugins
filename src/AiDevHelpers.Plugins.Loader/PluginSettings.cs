using System.Globalization;
using System.Text.Json;
using AiDevHelpers.Plugins.Settings;
using Microsoft.Extensions.Logging;

namespace AiDevHelpers.Plugins.Loader;

/// <summary>Where the host keeps plugin setting values. Secrets are never asked of it.</summary>
public interface IPluginValueSource
{
    /// <summary>The stored text (JSON for a list or object) at one level, or null. A null repository asks for the global level.</summary>
    string? Find(string pluginId, string key, string? repository);

    /// <summary>Calls back after a value of the plugin changed, until the result is disposed.</summary>
    IDisposable OnChanged(string pluginId, Action changed);
}

/// <summary>Resolves a plugin's secret keys. A host without a secrets provider has none.</summary>
public interface ISecretResolver
{
    /// <summary>The secret, or null when unset.</summary>
    ValueTask<string?> ResolveAsync(string pluginId, string key, CancellationToken cancellationToken);
}

[System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1848:Use the LoggerMessage delegates", Justification = "Only rare failures are logged.")]
internal sealed class PluginSettings : IPluginSettings, IDisposable
{
    private readonly string pluginId;
    private readonly Dictionary<string, SettingDescriptor> declared;
    private readonly IPluginValueSource? values;
    private readonly Func<string?> repository;
    private readonly ISecretResolver? secrets;
    private readonly TimeSpan secretTimeout;
    private readonly ILogger logger;
    private IDisposable? subscription;

    public PluginSettings(string pluginId, IEnumerable<SettingDescriptor> declared, IPluginValueSource? values, Func<string?> repository, ISecretResolver? secrets, TimeSpan secretTimeout, ILogger logger)
    {
        this.pluginId = pluginId;
        this.declared = declared.ToDictionary(s => s.Key, StringComparer.Ordinal);
        this.values = values;
        this.repository = repository;
        this.secrets = secrets;
        this.secretTimeout = secretTimeout;
        this.logger = logger;
    }

    // Only a plugin that is kept is listened for, so a failed load leaves nothing that holds its context.
    public void Watch() => subscription ??= values?.OnChanged(pluginId, RaiseChanged);

    public event EventHandler? Changed;

    public T? Get<T>(string key)
    {
        var setting = Declared(key);
        if (setting.IsSecret)
        {
            throw new InvalidOperationException($"{key} is a secret; use GetSecretAsync.");
        }

        var text = Effective(setting);
        return text is not null && TryConvert<T>(text, out var value) ? value
            : setting.Default is not null && TryConvert<T>(setting.Default, out var fallback) ? fallback
            : default;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A secrets provider must never fail a plugin call.")]
    public async ValueTask<string?> GetSecretAsync(string key, CancellationToken cancellationToken = default)
    {
        if (!Declared(key).IsSecret)
        {
            throw new InvalidOperationException($"{key} is not a secret; use Get.");
        }

        if (secrets is null)
        {
            return null;
        }

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(secretTimeout);
        try
        {
            // The provider may ignore the token or block before its first await.
            return await Task.Run(() => secrets.ResolveAsync(pluginId, key, limit.Token).AsTask(), limit.Token)
                .WaitAsync(limit.Token).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            logger.LogWarning("The secret {Key} could not be read: {Failure}", key, exception.GetType().Name);
            return null;
        }
    }

    public void Dispose()
    {
        subscription?.Dispose();
        Changed = null;
    }

    private SettingDescriptor Declared(string key)
        => declared.TryGetValue(key, out var setting) ? setting : throw new ArgumentException($"plugin.xml declares no setting {key}.", nameof(key));

    private string? Effective(SettingDescriptor setting)
    {
        var global = setting.Scope == SettingScopeMode.RepoOnly ? null : Valid(setting, values?.Find(pluginId, setting.Key, null));
        if (setting.Scope is SettingScopeMode.GlobalOnly or SettingScopeMode.Unknown
            || setting.Security is SettingSecurity.GlobalOnly or SettingSecurity.Unknown
            || repository() is not { } repo
            || Valid(setting, values?.Find(pluginId, setting.Key, repo)) is not { } local)
        {
            return global;
        }

        return setting.Security != SettingSecurity.TightenOnly || Strictness(setting, local) > Strictness(setting, global ?? setting.Default) ? local : global;
    }

    private static int Strictness(SettingDescriptor setting, string? value)
    {
        if (setting.Kind == SettingKind.Toggle)
        {
            return bool.TryParse(value, out var on) && on ? 1 : 0;
        }

        for (var index = 0; index < setting.Choices.Count; index++)
        {
            if (string.Equals(setting.Choices[index].Value, value, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private static string? Valid(SettingDescriptor setting, string? text)
    {
        if (text is null)
        {
            return null;
        }

        var valid = setting.Kind switch
        {
            SettingKind.Toggle => bool.TryParse(text, out _),
            SettingKind.Number => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                && !(number < setting.Min) && !(number > setting.Max),
            SettingKind.Dropdown => setting.Choices.Any(c => string.Equals(c.Value, text, StringComparison.Ordinal)),
            _ => true,
        };
        return valid ? text : null;
    }

    private static bool TryConvert<T>(string text, out T? value)
    {
        var type = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        try
        {
            value = type == typeof(string) ? (T)(object)text
                : type.IsEnum ? (T)Enum.Parse(type, text, ignoreCase: true)
                : type.IsPrimitive || type == typeof(decimal) ? (T)Convert.ChangeType(text, type, CultureInfo.InvariantCulture)
                : JsonSerializer.Deserialize<T>(text);
            return value is not null;
        }
        catch (Exception exception) when (exception is FormatException or OverflowException or ArgumentException or JsonException or NotSupportedException or InvalidCastException)
        {
            value = default;
            return false;
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A plugin's handler must not break the host's change notification.")]
    private void RaiseChanged()
    {
        foreach (var handler in Changed?.GetInvocationList().Cast<EventHandler>() ?? [])
        {
            try
            {
                handler(this, EventArgs.Empty);
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "A settings change handler failed.");
            }
        }
    }
}
