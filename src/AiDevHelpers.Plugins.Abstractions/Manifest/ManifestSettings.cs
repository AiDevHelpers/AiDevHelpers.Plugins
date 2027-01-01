using System.Xml;
using System.Xml.Linq;
using AiDevHelpers.Plugins.Settings;

namespace AiDevHelpers.Plugins.Manifest;

/// <summary>Something a plugin does that the person should know about. Numbers are fixed and only ever added.</summary>
public enum PluginCapability
{
    /// <summary>A capability this build does not know.</summary>
    Unknown = 0,

    /// <summary>Starts processes.</summary>
    Process = 1,

    /// <summary>Uses the network.</summary>
    Network = 2,

    /// <summary>Reads or writes files outside its data folder.</summary>
    FilesOutsideData = 3,
}

/// <summary>A tool as plugin.xml declares it (immutable). Null means the manifest says nothing.</summary>
public sealed class ManifestTool
{
    /// <summary>Creates the entry.</summary>
    /// <param name="name">The tool name.</param>
    /// <param name="category">The policy category.</param>
    /// <param name="danger">The danger level; null for none or unsaid.</param>
    /// <param name="defaultMode">The mode before the person chooses one.</param>
    /// <param name="timeLimitSeconds">How long a call may run; the default is two minutes.</param>
    public ManifestTool(string name, string? category, DangerLevel? danger, ToolMode? defaultMode, int timeLimitSeconds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        Category = category;
        Danger = danger;
        DefaultMode = defaultMode;
        TimeLimitSeconds = timeLimitSeconds;
    }

    /// <summary>Creates the entry with the default time limit.</summary>
    /// <param name="name">The tool name.</param>
    /// <param name="category">The policy category.</param>
    /// <param name="danger">The danger level; null for none or unsaid.</param>
    /// <param name="defaultMode">The mode before the person chooses one.</param>
    public ManifestTool(string name, string? category, DangerLevel? danger, ToolMode? defaultMode)
        : this(name, category, danger, defaultMode, HostLimits.DefaultToolTimeSeconds)
    {
    }

    /// <summary>How long one call to this tool may run, in seconds (1 to <see cref="HostLimits.MaxToolTimeSeconds"/>).</summary>
    public int TimeLimitSeconds { get; }

    /// <summary>The tool name.</summary>
    public string Name { get; }

    /// <summary>The policy category.</summary>
    public string? Category { get; }

    /// <summary>The danger level.</summary>
    public DangerLevel? Danger { get; }

    /// <summary>The mode before the person chooses one.</summary>
    public ToolMode? DefaultMode { get; }
}

// The schema has already limited every name and number read here.
internal static class ManifestSettings
{
    public static List<SettingDescriptor> Read(XElement? settings, XNamespace ns, List<ManifestError> errors)
    {
        var result = new List<SettingDescriptor>();
        foreach (var element in settings?.Elements(ns + "Setting") ?? [])
        {
            var key = (string)element.Attribute("Key")!;
            try
            {
                result.Add(ReadOne(element, ns));
            }
            catch (ArgumentException)
            {
                errors.Add(Bad(key, "needs a title and a description, for itself and for every choice and action"));
            }
        }

        foreach (var duplicate in result.GroupBy(s => s.Key, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            errors.Add(Bad(duplicate.Key, "is declared twice"));
        }

        // The host keeps its own per-plugin log level under this key.
        foreach (var reserved in result.Where(s => string.Equals(s.Key, "logLevel", StringComparison.OrdinalIgnoreCase)))
        {
            errors.Add(Bad(reserved.Key, "is reserved for the host"));
        }

        foreach (var setting in result)
        {
            Check(setting, result, errors);
        }

        return result;
    }

    private static SettingDescriptor ReadOne(XElement element, XNamespace ns)
    {
        var visible = element.Element(ns + "VisibleWhen");
        var descriptor = new SettingDescriptor(
            (string)element.Attribute("Key")!,
            Enum.Parse<SettingKind>((string)element.Attribute("Kind")!),
            (string)element.Attribute("Title")!,
            (string)element.Attribute("Description")!)
        {
            Default = (string?)element.Attribute("Default"),
            Scope = Enum.Parse<SettingScopeMode>((string?)element.Attribute("Scope") ?? nameof(SettingScopeMode.GlobalOnly)),
            Choices = [.. element.Elements(ns + "Choice").Select(c => new SettingChoice((string)c.Attribute("Value")!, (string)c.Attribute("Title")!))],
            Min = Number(element.Attribute("Min")),
            Max = Number(element.Attribute("Max")),
            Group = (string?)element.Attribute("Group"),
            Order = (int?)element.Attribute("Order") ?? 0,
            Advanced = (bool?)element.Attribute("Advanced") ?? false,
            Reloadable = (bool?)element.Attribute("Reloadable") ?? true,
            VisibleWhen = visible is null ? null : new SettingCondition((string)visible.Attribute("Key")!, (string)visible.Attribute("Value")!),
            Actions =
            [
                .. element.Elements(ns + "Action").Select(a => new SettingAction(
                    (string)a.Attribute("Id")!,
                    Enum.Parse<SettingActionKind>((string)a.Attribute("Kind")!),
                    (string)a.Attribute("Title")!,
                    (string)a.Attribute("Description")!)
                {
                    Danger = Enum.Parse<DangerLevel>((string?)a.Attribute("Danger") ?? nameof(DangerLevel.None)),
                }),
            ],
            Security = Enum.Parse<SettingSecurity>((string?)element.Attribute("Security") ?? nameof(SettingSecurity.None)),
        };

        var surfaces = (string?)element.Attribute("Surfaces");
        return surfaces is null
            ? descriptor
            : descriptor.WithSurfaces(surfaces.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .Aggregate(SettingSurfaces.None, (all, name) => all | Enum.Parse<SettingSurfaces>(name)));
    }

    private static double? Number(XAttribute? attribute) => attribute is null ? null : XmlConvert.ToDouble(attribute.Value);

    private static void Check(SettingDescriptor setting, List<SettingDescriptor> all, List<ManifestError> errors)
    {
        if (setting.Kind is SettingKind.Dropdown or SettingKind.MultiSelect && setting.Choices.Count == 0)
        {
            errors.Add(Bad(setting.Key, "needs at least one choice"));
        }

        if (setting.Kind == SettingKind.Button && !setting.Actions.Any(a => a.Kind == SettingActionKind.Invoke))
        {
            errors.Add(Bad(setting.Key, "is a button without an Invoke action"));
        }

        if (setting.VisibleWhen is { } condition && !all.Any(s => string.Equals(s.Key, condition.Key, StringComparison.Ordinal)))
        {
            errors.Add(Bad(setting.Key, $"is shown by {condition.Key}, which is not declared"));
        }

        // "Tighter" needs an order: a toggle tightens to true, a dropdown toward its last choice.
        if (setting.Security == SettingSecurity.TightenOnly && setting.Kind is not (SettingKind.Toggle or SettingKind.Dropdown))
        {
            errors.Add(Bad(setting.Key, "can be TightenOnly only as a toggle or a dropdown"));
        }

        // Without one, any first choice would count as tighter than nothing.
        if (setting.Security == SettingSecurity.TightenOnly && setting.Kind == SettingKind.Dropdown && setting.Default is null)
        {
            errors.Add(Bad(setting.Key, "needs a default to be TightenOnly"));
        }

        if (setting.Default is not { } text)
        {
            return;
        }

        // A secret default would put the secret in plugin.xml; the validator refuses every secret value.
        var valid = SettingValidator.IsValid(setting, text);
        if (!valid)
        {
            errors.Add(Bad(setting.Key, "has a default it cannot hold"));
        }
    }

    private static ManifestError Bad(string key, string problem) => new("PLG119", $"The setting {key} {problem}.");
}
