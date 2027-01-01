namespace AiDevHelpers.Plugins.Manifest;

/// <summary>An assembly file in the plugin folder with its SHA-256 (immutable).</summary>
public sealed class AssemblyEntry
{
    /// <summary>Creates the entry.</summary>
    /// <param name="file">The file name.</param>
    /// <param name="sha256">The hash as 64 hex characters.</param>
    public AssemblyEntry(string file, string sha256)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        ArgumentException.ThrowIfNullOrWhiteSpace(sha256);
        File = file;
        Sha256 = sha256;
    }

    /// <summary>The file name.</summary>
    public string File { get; }

    /// <summary>The hash as 64 hex characters.</summary>
    public string Sha256 { get; }
}

/// <summary>One entry the plugin keeps in its data folder (immutable).</summary>
public sealed class DataEntry
{
    /// <summary>Creates the entry.</summary>
    /// <param name="name">The entry name, one path segment.</param>
    /// <param name="kind">What it holds.</param>
    /// <param name="rebuild">How it is made again when missing.</param>
    public DataEntry(string name, DataEntryKind kind, DataRebuild rebuild)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        Kind = kind;
        Rebuild = rebuild;
    }

    /// <summary>The entry name.</summary>
    public string Name { get; }

    /// <summary>What it holds.</summary>
    public DataEntryKind Kind { get; }

    /// <summary>How it is made again when missing.</summary>
    public DataRebuild Rebuild { get; }
}

/// <summary>The typed content of a plugin.xml that passed the schema and the layout rules.</summary>
public sealed class PluginManifest
{
    internal PluginManifest(
        string id,
        string name,
        string displayNameKey,
        Version version,
        int apiVersion,
        PluginType type,
        bool isIdeBased,
        IdeFallback fallbackBehavior,
        IReadOnlyList<string> supportedIdes,
        AssemblyEntry common,
        AssemblyEntry core,
        IReadOnlyDictionary<string, AssemblyEntry> ideAssemblies,
        IReadOnlyList<AssemblyEntry> libraries,
        IReadOnlyList<string> tools,
        IReadOnlyList<DataEntry> dataEntries)
    {
        Id = id;
        Name = name;
        DisplayNameKey = displayNameKey;
        Version = version;
        ApiVersion = apiVersion;
        Type = type;
        IsIdeBased = isIdeBased;
        FallbackBehavior = fallbackBehavior;
        SupportedIdes = supportedIdes;
        Common = common;
        Core = core;
        IdeAssemblies = ideAssemblies;
        Libraries = libraries;
        Tools = tools;
        DataEntries = dataEntries;
    }

    /// <summary>The publisher-prefixed id (also the policy category).</summary>
    public string Id { get; }

    /// <summary>The contract assemblies the package ships.</summary>
    public IReadOnlyList<AssemblyEntry> ContractAssemblies { get; internal init; } = [];

    /// <summary>The contracts this plugin implements for others.</summary>
    public IReadOnlyList<ProvidedContract> Provides { get; internal init; } = [];

    /// <summary>Each tool with what plugin.xml says about it, in the order of <see cref="Tools"/>.</summary>
    public IReadOnlyList<ManifestTool> ToolDetails { get; internal init; } = [];

    /// <summary>The settings in the plugin's own section.</summary>
    public IReadOnlyList<Settings.SettingDescriptor> Settings { get; internal init; } = [];

    /// <summary>The settings pages the plugin declares.</summary>
    public IReadOnlyList<Settings.PageDescriptor> Pages { get; internal init; } = [];

    /// <summary>The policy rows the plugin declares.</summary>
    public IReadOnlyList<Settings.PolicyItemDescriptor> PolicyItems { get; internal init; } = [];

    /// <summary>What the plugin says it does outside its own process memory and data folder.</summary>
    public IReadOnlyList<PluginCapability> Capabilities { get; internal init; } = [];

    /// <summary>The contracts this plugin calls.</summary>
    public IReadOnlyList<RequiredContract> Requires { get; internal init; } = [];

    /// <summary>The core category this built-in plugin replaces (schema 4); null when it replaces none. Validated here, applied by the loader.</summary>
    public string? Replaces { get; internal init; }

    /// <summary>The model access the plugin needs (schema 4); null when unset.</summary>
    public ModelCapability? ModelCapability { get; internal init; }

    /// <summary>The folder name.</summary>
    public string Name { get; }

    /// <summary>The localization key of the friendly name.</summary>
    public string DisplayNameKey { get; }

    /// <summary>The plugin version.</summary>
    public Version Version { get; }

    /// <summary>The plugin API major it was built against.</summary>
    public int ApiVersion { get; }

    /// <summary>The manifest schema version the file was written to (schema 4 adds host contracts).</summary>
    public int SchemaVersion { get; internal init; }

    /// <summary>What the plugin is for.</summary>
    public PluginType Type { get; }

    /// <summary>True when it ships per-IDE assemblies.</summary>
    public bool IsIdeBased { get; }

    /// <summary>What it does when the active IDE is not listed.</summary>
    public IdeFallback FallbackBehavior { get; }

    /// <summary>The IDEs it supports; empty when it is not IDE based.</summary>
    public IReadOnlyList<string> SupportedIdes { get; }

    /// <summary>The Common assembly (contracts only).</summary>
    public AssemblyEntry Common { get; }

    /// <summary>The Core assembly (routing and the standalone implementation).</summary>
    public AssemblyEntry Core { get; }

    /// <summary>One assembly per supported IDE, by IDE name.</summary>
    public IReadOnlyDictionary<string, AssemblyEntry> IdeAssemblies { get; }

    /// <summary>Other assemblies the plugin ships, for example its NuGet dependencies.</summary>
    public IReadOnlyList<AssemblyEntry> Libraries { get; }

    /// <summary>The tool names it registers.</summary>
    public IReadOnlyList<string> Tools { get; }

    /// <summary>The data folder entries it declares.</summary>
    public IReadOnlyList<DataEntry> DataEntries { get; }
}

/// <summary>One problem found in a plugin.xml (immutable).</summary>
public sealed class ManifestError
{
    /// <summary>Creates the error.</summary>
    /// <param name="code">A PLG code.</param>
    /// <param name="message">What is wrong.</param>
    public ManifestError(string code, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Code = code;
        Message = message;
    }

    /// <summary>A PLG code.</summary>
    public string Code { get; }

    /// <summary>What is wrong.</summary>
    public string Message { get; }
}

/// <summary>The outcome of reading a plugin.xml: a manifest, or the errors.</summary>
public sealed class ManifestResult
{
    internal ManifestResult(PluginManifest? manifest, IReadOnlyList<ManifestError> errors)
    {
        Manifest = manifest;
        Errors = errors;
    }

    /// <summary>The manifest; null when there are errors.</summary>
    public PluginManifest? Manifest { get; }

    /// <summary>The errors; empty when valid.</summary>
    public IReadOnlyList<ManifestError> Errors { get; }

    /// <summary>True when the manifest is usable.</summary>
    public bool IsValid => Manifest is not null && Errors.Count == 0;
}
