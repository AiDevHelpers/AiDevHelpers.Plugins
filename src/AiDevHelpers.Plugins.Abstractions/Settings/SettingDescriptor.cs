using System.Text.Json.Serialization;

namespace AiDevHelpers.Plugins.Settings;

/// <summary>One value a Dropdown or MultiSelect offers.</summary>
public sealed class SettingChoice
{
    /// <summary>Creates the choice.</summary>
    /// <param name="value">The stored value.</param>
    /// <param name="title">The shown text.</param>
    [JsonConstructor]
    public SettingChoice(string value, string title)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        Value = value;
        Title = title;
    }

    /// <summary>The stored value.</summary>
    public string Value { get; }

    /// <summary>The shown text.</summary>
    public string Title { get; }
}

/// <summary>Shows a setting only while another key holds a value.</summary>
public sealed class SettingCondition
{
    /// <summary>Creates the condition.</summary>
    /// <param name="key">The other key.</param>
    /// <param name="value">The value it must hold.</param>
    [JsonConstructor]
    public SettingCondition(string key, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(value);
        Key = key;
        Value = value;
    }

    /// <summary>The other key.</summary>
    public string Key { get; }

    /// <summary>The value it must hold.</summary>
    public string Value { get; }
}

/// <summary>A button or link on a setting.</summary>
public sealed class SettingAction
{
    /// <summary>Creates the action.</summary>
    /// <param name="id">The id the handler receives, or the page to open.</param>
    /// <param name="kind">What it does.</param>
    /// <param name="title">The accessible name.</param>
    /// <param name="description">The accessible description.</param>
    [JsonConstructor]
    public SettingAction(string id, SettingActionKind kind, string title, string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        Id = id;
        Kind = kind;
        Title = title;
        Description = description;
    }

    /// <summary>The id the handler receives, or the page to open.</summary>
    public string Id { get; }

    /// <summary>What it does.</summary>
    public SettingActionKind Kind { get; }

    /// <summary>The accessible name.</summary>
    public string Title { get; }

    /// <summary>The accessible description.</summary>
    public string Description { get; }

    /// <summary>How dangerous running it is. A High or Critical action asks the person first; an unknown level reads as Critical.</summary>
    [JsonConverter(typeof(StrictestDangerConverter))]
    public DangerLevel Danger { get; init; }
}

/// <summary>One setting of a plugin: pure data a host can show and check without loading the plugin.</summary>
public sealed class SettingDescriptor
{
    /// <summary>Creates the descriptor.</summary>
    /// <param name="key">The key in the plugin's section.</param>
    /// <param name="kind">What it holds.</param>
    /// <param name="title">The accessible name.</param>
    /// <param name="description">The accessible description.</param>
    [JsonConstructor]
    public SettingDescriptor(string key, SettingKind kind, string title, string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        Key = key;
        Kind = kind;
        Title = title;
        Description = description;
    }

    /// <summary>The key in the plugin's section.</summary>
    public string Key { get; }

    /// <summary>What it holds.</summary>
    public SettingKind Kind { get; }

    /// <summary>The accessible name.</summary>
    public string Title { get; }

    /// <summary>The accessible description.</summary>
    public string Description { get; }

    /// <summary>True when the value is a secret.</summary>
    [JsonIgnore]
    public bool IsSecret => Kind == SettingKind.Secret;

    /// <summary>The default as invariant text (JSON text for a list or object); null for none.</summary>
    public string? Default { get; init; }

    /// <summary>Where it may be set. A repo file counts only when the plugin opts in.</summary>
    public SettingScopeMode Scope { get; init; } = SettingScopeMode.GlobalOnly;

    /// <summary>The allowed values.</summary>
    public IReadOnlyList<SettingChoice> Choices { get; init; } = [];

    /// <summary>The smallest number allowed.</summary>
    public double? Min { get; init; }

    /// <summary>The largest number allowed.</summary>
    public double? Max { get; init; }

    /// <summary>The group it is shown in.</summary>
    public string? Group { get; init; }

    /// <summary>Its place in the group.</summary>
    public int Order { get; init; }

    /// <summary>True when shown only with the advanced settings.</summary>
    public bool Advanced { get; init; }

    /// <summary>When it is shown; null for always.</summary>
    public SettingCondition? VisibleWhen { get; init; }

    /// <summary>True when a change applies without a restart.</summary>
    public bool Reloadable { get; init; } = true;

    /// <summary>The interfaces that show it.</summary>
    public SettingSurfaces Surfaces { get; init; } = SettingSurfaces.Tray | SettingSurfaces.VisualStudio | SettingSurfaces.VsCode | SettingSurfaces.Cli;

    /// <summary>The buttons and links on it.</summary>
    public IReadOnlyList<SettingAction> Actions { get; init; } = [];

    /// <summary>Whether a repo may change it.</summary>
    public SettingSecurity Security { get; init; } = SettingSecurity.None;

    internal SettingDescriptor WithSurfaces(SettingSurfaces surfaces) => new(Key, Kind, Title, Description)
    {
        Default = Default,
        Scope = Scope,
        Choices = Choices,
        Min = Min,
        Max = Max,
        Group = Group,
        Order = Order,
        Advanced = Advanced,
        VisibleWhen = VisibleWhen,
        Reloadable = Reloadable,
        Surfaces = surfaces,
        Actions = Actions,
        Security = Security,
    };
}
