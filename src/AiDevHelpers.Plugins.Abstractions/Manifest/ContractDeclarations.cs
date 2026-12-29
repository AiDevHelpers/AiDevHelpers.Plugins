namespace AiDevHelpers.Plugins.Manifest;

/// <summary>A contract a plugin implements: its id, its version and the assembly that holds the interface.</summary>
public sealed class ProvidedContract
{
    /// <summary>Creates the declaration.</summary>
    public ProvidedContract(string id, Version version, string assembly)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(version);
        ArgumentException.ThrowIfNullOrWhiteSpace(assembly);
        Id = id;
        Version = version;
        Assembly = assembly;
    }

    /// <summary>The contract id.</summary>
    public string Id { get; }

    /// <summary>The implemented version.</summary>
    public Version Version { get; }

    /// <summary>The listed contract assembly's file name.</summary>
    public string Assembly { get; }
}

/// <summary>A contract a plugin calls.</summary>
public sealed class RequiredContract
{
    /// <summary>Creates the declaration.</summary>
    public RequiredContract(string id, Version range, bool optional, DangerLevel? maxLevel)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(range);
        Id = id;
        Range = range;
        Optional = optional;
        MaxLevel = maxLevel;
    }

    /// <summary>The contract id.</summary>
    public string Id { get; }

    /// <summary>The lowest version that will do; a later major version will not.</summary>
    public Version Range { get; }

    /// <summary>True when the plugin also works without it.</summary>
    public bool Optional { get; }

    /// <summary>The highest danger level the plugin may cause through it; null when it causes none.</summary>
    public DangerLevel? MaxLevel { get; }

    /// <summary>True when a provided version satisfies this requirement.</summary>
    public bool Accepts(Version version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return version.Major == Range.Major && version >= Range;
    }
}
