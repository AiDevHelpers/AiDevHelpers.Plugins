using AiDevHelpers.Plugins.Manifest;
using AiDevHelpers.Plugins.Settings;

namespace AiDevHelpers.Plugins;

// The attributes AiDevHelpers.Plugins.Sdk reads: they are the source of the plugin's code members and of plugin.xml.
// The generator reads their values from the source, so the classes hold nothing a host needs at run time.
#pragma warning disable CS1591 // The type comments say what each records.
#pragma warning disable CA1019 // Accessors are not needed: the generator reads the arguments from the syntax.
#pragma warning disable CA1813 // Sealed below.
#pragma warning disable CS9113 // Unread: the generator reads them.

/// <summary>Marks the plugin class, which must be <c>partial</c>. It gets Info, GetTools, GetPages and GetPolicyItems.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class McpPluginAttribute(string id, string name, string description) : Attribute
{
    public string DisplayNameKey { get; set; } = "Plugin_Name";

    public PluginType Type { get; set; } = PluginType.Other;

    public bool IsIdeBased { get; set; }

    public IdeFallback FallbackBehavior { get; set; }

    public string[] SupportedIdes { get; set; } = [];
}

/// <summary>The mode a tool starts in; without it a safe tool is allowed and a dangerous one asks.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ToolDefaultModeAttribute(ToolMode mode) : Attribute;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class PluginCapabilityAttribute(PluginCapability capability) : Attribute;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class PluginDataAttribute(string name, DataEntryKind kind, DataRebuild rebuild) : Attribute;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class ProvidesContractAttribute(string id, string version, string assembly) : Attribute;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class RequiresContractAttribute(string id, string range) : Attribute
{
    public bool Optional { get; set; }

    /// <summary>The most dangerous member the plugin may call; None puts no limit in the manifest.</summary>
    public DangerLevel MaxLevel { get; set; }
}

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class PluginSettingAttribute(string key, SettingKind kind, string title, string description) : Attribute
{
    public string? Default { get; set; }

    public SettingScopeMode Scope { get; set; } = SettingScopeMode.GlobalOnly;

    public double Min { get; set; } = double.NaN;

    public double Max { get; set; } = double.NaN;

    public string? Group { get; set; }

    public int Order { get; set; }

    public bool Advanced { get; set; }

    public bool Reloadable { get; set; } = true;

    public SettingSurfaces Surfaces { get; set; }

    public SettingSecurity Security { get; set; } = SettingSecurity.None;
}

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class SettingChoiceAttribute(string setting, string value, string title) : Attribute;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class SettingVisibleWhenAttribute(string setting, string otherSetting, string value) : Attribute;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class SettingButtonAttribute(string setting, string id, SettingActionKind kind, string title, string description) : Attribute
{
    public DangerLevel Danger { get; set; }
}

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class SettingsPageAttribute(string id, string title) : Attribute
{
    public int Order { get; set; }
}

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class SettingsSectionAttribute(string page, string id, string title, params string[] settings) : Attribute
{
    public int Order { get; set; }
}

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class PolicyItemAttribute(string id, string title, string description, ToolMode defaultMode, DangerLevel danger) : Attribute
{
    public SettingSecurity Security { get; set; } = SettingSecurity.GlobalOnly;

    public string[] Tools { get; set; } = [];

    public string[] Contracts { get; set; } = [];
}
