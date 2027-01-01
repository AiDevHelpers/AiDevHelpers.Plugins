using System.Security.Cryptography;
using AiDevHelpers.Plugins.Manifest;

namespace AiDevHelpers.Plugins.Loader;

/// <summary>Where a plugin folder was found. A lower number wins when two folders declare one id.</summary>
public enum PluginSource
{
    /// <summary>Shipped by the installer.</summary>
    BuiltIn = 0,

    /// <summary>Added by the person.</summary>
    User = 1,

    /// <summary>A development folder.</summary>
    Dev = 2,
}

/// <summary>Why a plugin folder is not used.</summary>
public enum SkipReason
{
    /// <summary>The folder has no plugin.xml.</summary>
    MissingManifest = 0,

    /// <summary>plugin.xml is broken or breaks the schema or layout rules.</summary>
    InvalidManifest = 1,

    /// <summary>The folder name differs from the manifest name.</summary>
    NameMismatch = 2,

    /// <summary>Another folder declares the same id.</summary>
    DuplicateId = 3,

    /// <summary>A user or dev plugin declares a built-in plugin's id.</summary>
    ShadowsBuiltIn = 4,

    /// <summary>Safe mode disables every plugin.</summary>
    SafeMode = 5,

    /// <summary>A listed assembly is not in the folder.</summary>
    MissingFile = 6,

    /// <summary>An assembly does not match its hash.</summary>
    HashMismatch = 7,

    /// <summary>The folder holds an assembly the manifest does not list.</summary>
    UnlistedAssembly = 8,

    /// <summary>The plugin has no README.md.</summary>
    MissingReadme = 9,

    /// <summary>The plugin was built for another plugin API version.</summary>
    ApiVersionMismatch = 10,

    /// <summary>A file cannot be read.</summary>
    UnreadableFile = 11,

    /// <summary>The plugin does not support the active IDE and has no fallback.</summary>
    IdeNotSupported = 12,

    /// <summary>Core does not have exactly one plugin class.</summary>
    BadEntryPoint = 13,

    /// <summary>The code and the manifest name different plugins.</summary>
    IdMismatch = 14,

    /// <summary>Loading or Setup threw.</summary>
    SetupFailed = 15,

    /// <summary>Registered, described and listed tools differ.</summary>
    ToolMismatch = 16,

    /// <summary>A tool name is already taken.</summary>
    ToolNameTaken = 17,

    /// <summary>The person does not trust this plugin at this version.</summary>
    NotTrusted = 18,

    /// <summary>Policy denies the plugin or has no entry for it.</summary>
    DeniedByPolicy = 19,

    /// <summary>A required contract has no provider.</summary>
    MissingContract = 20,

    /// <summary>The plugin is part of a circle of contracts.</summary>
    ContractCycle = 21,

    /// <summary>The contract belongs to another plugin.</summary>
    ContractTaken = 22,

    /// <summary>What plugin.xml says about a contract and what the code or assembly does differ.</summary>
    ContractMismatch = 23,

    /// <summary>No ISettingsContributor, or its pages, policy items or action handler differ from plugin.xml.</summary>
    ContributionMismatch = 24,

    /// <summary>A user or dev plugin requires a host contract, which only built-in plugins may use.</summary>
    HostContractNotForUserPlugins = 25,

    /// <summary>A built-in plugin requires a host contract the host does not offer at a version it accepts.</summary>
    HostContractNotImplemented = 26,
}

/// <summary>A folder whose sub-folders are plugins.</summary>
public sealed class PluginRoot
{
    /// <summary>Creates the root.</summary>
    public PluginRoot(string path, PluginSource source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Path = path;
        Source = source;
    }

    /// <summary>The folder.</summary>
    public string Path { get; }

    /// <summary>Its source.</summary>
    public PluginSource Source { get; }
}

/// <summary>A usable plugin folder.</summary>
public sealed class DiscoveredPlugin
{
    internal DiscoveredPlugin(string folder, PluginSource source, PluginManifest manifest, string manifestSha256)
    {
        ManifestSha256 = manifestSha256;
        Folder = folder;
        Source = source;
        Manifest = manifest;
    }

    /// <summary>The plugin folder.</summary>
    public string Folder { get; }

    /// <summary>Its source.</summary>
    public PluginSource Source { get; }

    /// <summary>The SHA-256 of the plugin.xml bytes the manifest was read from.</summary>
    public string ManifestSha256 { get; }

    /// <summary>Its manifest.</summary>
    public PluginManifest Manifest { get; }
}

/// <summary>A folder that is not used, and why.</summary>
public sealed class SkippedPlugin
{
    internal SkippedPlugin(string folder, PluginSource source, SkipReason reason, string message)
    {
        Folder = folder;
        Source = source;
        Reason = reason;
        Message = message;
    }

    /// <summary>The plugin folder.</summary>
    public string Folder { get; }

    /// <summary>Its source.</summary>
    public PluginSource Source { get; }

    /// <summary>Why it is skipped.</summary>
    public SkipReason Reason { get; }

    /// <summary>The fixed PLG2xx code of the reason.</summary>
    public string Code => $"PLG{200 + (int)Reason}";

    /// <summary>Detail for the status page and the log.</summary>
    public string Message { get; }
}

/// <summary>What discovery found.</summary>
public sealed class DiscoveryResult
{
    internal DiscoveryResult(IReadOnlyList<DiscoveredPlugin> plugins, IReadOnlyList<SkippedPlugin> skipped)
    {
        Plugins = plugins;
        Skipped = skipped;
    }

    /// <summary>The usable plugins.</summary>
    public IReadOnlyList<DiscoveredPlugin> Plugins { get; }

    /// <summary>The skipped folders.</summary>
    public IReadOnlyList<SkippedPlugin> Skipped { get; }
}

/// <summary>Finds plugin folders and reads their manifests. It never loads an assembly.</summary>
public static class PluginDiscovery
{
    private const string ManifestFile = "plugin.xml";

    /// <summary>Scans the roots. A missing root is empty. Every unusable folder is recorded, never thrown.</summary>
    public static DiscoveryResult Discover(IEnumerable<PluginRoot> roots, bool safeMode)
    {
        ArgumentNullException.ThrowIfNull(roots);
        var candidates = new List<DiscoveredPlugin>();
        var skipped = new List<SkippedPlugin>();
        foreach (var root in roots.OrderBy(r => r.Source))
        {
            if (!Directory.Exists(root.Path))
            {
                continue;
            }

            foreach (var folder in Directory.EnumerateDirectories(root.Path).Order(StringComparer.OrdinalIgnoreCase))
            {
                if (safeMode)
                {
                    skipped.Add(new SkippedPlugin(folder, root.Source, SkipReason.SafeMode, "Safe mode disables all plugins."));
                    continue;
                }

                Read(folder, root.Source, candidates, skipped);
            }
        }

        return new DiscoveryResult(ResolveIds(candidates, skipped), skipped);
    }

    private static void Read(string folder, PluginSource source, List<DiscoveredPlugin> candidates, List<SkippedPlugin> skipped)
    {
        var path = Path.Combine(folder, ManifestFile);
        if (!File.Exists(path))
        {
            skipped.Add(new SkippedPlugin(folder, source, SkipReason.MissingManifest, "The folder has no plugin.xml."));
            return;
        }

        ManifestResult result;
        string hash;
        try
        {
            var bytes = File.ReadAllBytes(path);
            hash = Convert.ToHexString(SHA256.HashData(bytes));
            using var stream = new MemoryStream(bytes, writable: false);
            result = PluginManifestReader.Read(stream);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            skipped.Add(new SkippedPlugin(folder, source, SkipReason.InvalidManifest, $"plugin.xml cannot be read: {exception.Message}"));
            return;
        }

        if (!result.IsValid)
        {
            var errors = string.Join(" ", result.Errors.Select(e => $"{e.Code}: {e.Message}"));
            skipped.Add(new SkippedPlugin(folder, source, SkipReason.InvalidManifest, errors));
            return;
        }

        if (!string.Equals(Path.GetFileName(folder), result.Manifest!.Name, StringComparison.OrdinalIgnoreCase))
        {
            skipped.Add(new SkippedPlugin(folder, source, SkipReason.NameMismatch, $"The folder is not named {result.Manifest.Name}."));
            return;
        }

        candidates.Add(new DiscoveredPlugin(folder, source, result.Manifest, hash));
    }

    private static List<DiscoveredPlugin> ResolveIds(List<DiscoveredPlugin> candidates, List<SkippedPlugin> skipped)
    {
        var usable = new List<DiscoveredPlugin>();
        foreach (var group in candidates.GroupBy(c => c.Manifest.Id, StringComparer.Ordinal))
        {
            var best = group.Min(c => c.Source);
            var winners = group.Where(c => c.Source == best).ToList();
            if (winners.Count == 1)
            {
                usable.Add(winners[0]);
            }
            else
            {
                skipped.AddRange(winners.Select(c => new SkippedPlugin(c.Folder, c.Source, SkipReason.DuplicateId, $"Two folders declare {c.Manifest.Id}.")));
            }

            foreach (var other in group.Where(c => c.Source != best))
            {
                var reason = best == PluginSource.BuiltIn ? SkipReason.ShadowsBuiltIn : SkipReason.DuplicateId;
                skipped.Add(new SkippedPlugin(other.Folder, other.Source, reason, $"{other.Manifest.Id} is already provided."));
            }
        }

        return ResolveNames(usable, skipped);
    }

    // The data folder is keyed by name, so two plugins with one name would share data.
    private static List<DiscoveredPlugin> ResolveNames(List<DiscoveredPlugin> candidates, List<SkippedPlugin> skipped)
    {
        var usable = new List<DiscoveredPlugin>();
        foreach (var group in candidates.GroupBy(c => c.Manifest.Name, StringComparer.OrdinalIgnoreCase))
        {
            var best = group.Min(c => c.Source);
            var winners = group.Where(c => c.Source == best).ToList();
            if (winners.Count == 1)
            {
                usable.Add(winners[0]);
            }
            else
            {
                skipped.AddRange(winners.Select(c => new SkippedPlugin(c.Folder, c.Source, SkipReason.DuplicateId, $"Two folders are named {c.Manifest.Name}.")));
            }

            foreach (var other in group.Where(c => c.Source != best))
            {
                var reason = best == PluginSource.BuiltIn ? SkipReason.ShadowsBuiltIn : SkipReason.DuplicateId;
                skipped.Add(new SkippedPlugin(other.Folder, other.Source, reason, $"The name {other.Manifest.Name} is already used."));
            }
        }

        return usable;
    }
}
