using System.Text.RegularExpressions;

namespace AiDevHelpers.Plugins;

/// <summary>Who a plugin is (immutable). The id is publisher-prefixed, lower case, for example <c>acme.files</c>; it is also the plugin's policy category.</summary>
public sealed partial class PluginInfo
{
    /// <summary>Creates the info; throws for an invalid id, a blank name or an API version below 1.</summary>
    public PluginInfo(string id, string name, Version version, string description, int apiVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(description);
        ArgumentOutOfRangeException.ThrowIfLessThan(apiVersion, 1);
        if (!IdPattern().IsMatch(id))
        {
            throw new ArgumentException("A plugin id is publisher.name in lower case letters, digits and dashes.", nameof(id));
        }

        Id = id;
        Name = name;
        Version = version;
        Description = description;
        ApiVersion = apiVersion;
    }

    /// <summary>The publisher-prefixed id.</summary>
    public string Id { get; }

    /// <summary>The display name.</summary>
    public string Name { get; }

    /// <summary>The plugin's own version.</summary>
    public Version Version { get; }

    /// <summary>A one-line description.</summary>
    public string Description { get; }

    /// <summary>The <see cref="PluginApiVersion.Current"/> the plugin was built against.</summary>
    public int ApiVersion { get; }

    [GeneratedRegex("^[a-z][a-z0-9-]*(\\.[a-z][a-z0-9-]*)+$", RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();
}
