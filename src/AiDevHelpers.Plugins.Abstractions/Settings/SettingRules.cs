namespace AiDevHelpers.Plugins.Settings;

/// <summary>The level a value comes from. Numbers are fixed and only ever added.</summary>
public enum SettingSource
{
    /// <summary>Neither file sets it.</summary>
    Default = 0,

    /// <summary>The global file.</summary>
    Global = 1,

    /// <summary>The repo file.</summary>
    Repo = 2,
}

/// <summary>What a setting amounts to, and which stored values were passed over.</summary>
/// <param name="Value">The value in effect; null when nothing sets it and there is no default.</param>
/// <param name="Source">Where it comes from.</param>
/// <param name="GlobalIgnored">True when a global value is stored but does not count.</param>
/// <param name="RepoIgnored">True when a repo value is stored but does not count.</param>
public sealed record EffectiveSetting(string? Value, SettingSource Source, bool GlobalIgnored, bool RepoIgnored);

/// <summary>The one rule for which stored value counts, shared by what a plugin reads and what a host shows.</summary>
public static class SettingRules
{
    /// <summary>Whether a repo file may set it at all.</summary>
    public static bool AllowsRepo(SettingDescriptor setting)
    {
        ArgumentNullException.ThrowIfNull(setting);
        return setting.Scope is SettingScopeMode.RepoOnly or SettingScopeMode.GlobalAndRepo
            && setting.Security is SettingSecurity.None or SettingSecurity.TightenOnly
            && !setting.IsSecret;
    }

    /// <summary>Whether a repo value is at least as strict as what it overrides; true when the setting is not TightenOnly.</summary>
    public static bool MayOverride(SettingDescriptor setting, string repo, string? global)
    {
        ArgumentNullException.ThrowIfNull(setting);
        return setting.Security != SettingSecurity.TightenOnly || Strictness(setting, repo) >= Strictness(setting, global ?? setting.Default);
    }

    /// <summary>The value in effect for the stored texts; a level that stores nothing passes null.</summary>
    public static EffectiveSetting Resolve(SettingDescriptor setting, string? global, string? repo)
    {
        ArgumentNullException.ThrowIfNull(setting);
        var up = global is not null && setting.Scope != SettingScopeMode.RepoOnly && SettingValidator.IsValid(setting, global) ? global : null;
        var local = repo is not null && AllowsRepo(setting) && SettingValidator.IsValid(setting, repo) && MayOverride(setting, repo, up) ? repo : null;
        var globalIgnored = global is not null && up is null;
        var repoIgnored = repo is not null && local is null;
        return local is not null ? new(local, SettingSource.Repo, globalIgnored, repoIgnored)
            : up is not null ? new(up, SettingSource.Global, globalIgnored, repoIgnored)
            : new(setting.Default, SettingSource.Default, globalIgnored, repoIgnored);
    }

    // "Tighter" needs an order: a toggle tightens to true, a dropdown toward its last choice.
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
}
