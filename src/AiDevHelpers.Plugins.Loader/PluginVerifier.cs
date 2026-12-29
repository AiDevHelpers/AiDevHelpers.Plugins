using System.Security.Cryptography;
using AiDevHelpers.Plugins.Manifest;

namespace AiDevHelpers.Plugins.Loader;

/// <summary>A plugin whose assemblies matched the manifest, held as the very bytes that were hashed.</summary>
public sealed class VerifiedPlugin
{
    internal VerifiedPlugin(DiscoveredPlugin discovered, IReadOnlyDictionary<string, ReadOnlyMemory<byte>> assemblies)
    {
        Discovered = discovered;
        Assemblies = assemblies;
    }

    /// <summary>The discovered plugin.</summary>
    public DiscoveredPlugin Discovered { get; }

    /// <summary>The assembly bytes by file name. Load these; never read the file again.</summary>
    public IReadOnlyDictionary<string, ReadOnlyMemory<byte>> Assemblies { get; }
}

/// <summary>The outcome of verifying one plugin: verified, or skipped.</summary>
public sealed class VerificationResult
{
    internal VerificationResult(VerifiedPlugin? plugin, SkippedPlugin? skipped)
    {
        Plugin = plugin;
        Skipped = skipped;
    }

    /// <summary>The verified plugin; null when refused.</summary>
    public VerifiedPlugin? Plugin { get; }

    /// <summary>Why it was refused; null when verified.</summary>
    public SkippedPlugin? Skipped { get; }
}

/// <summary>
/// Checks a plugin folder before anything is loaded: the API version, the README, every listed assembly against its hash, and no assembly the
/// manifest does not list. Satellite resource assemblies are ignored because the loader never loads them.
/// </summary>
public static class PluginVerifier
{
    private const string Readme = "README.md";

    /// <summary>Verifies the plugin. Never throws for bad content.</summary>
    public static VerificationResult Verify(DiscoveredPlugin plugin)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        var manifest = plugin.Manifest;
        if (manifest.ApiVersion != PluginApiVersion.Current)
        {
            return Refuse(plugin, SkipReason.ApiVersionMismatch, $"Built for plugin API {manifest.ApiVersion}; this host has {PluginApiVersion.Current}.");
        }

        if (!File.Exists(Path.Combine(plugin.Folder, Readme)))
        {
            return Refuse(plugin, SkipReason.MissingReadme, "The plugin has no README.md.");
        }

        var listed = new[] { manifest.Common, manifest.Core }.Concat(manifest.IdeAssemblies.Values).Concat(manifest.Libraries).Concat(manifest.ContractAssemblies).ToList();
        try
        {
            var unlisted = Directory.EnumerateFiles(plugin.Folder, "*.dll", SearchOption.AllDirectories)
                .Where(path => !path.EndsWith(".resources.dll", StringComparison.OrdinalIgnoreCase))
                .Select(path => Path.GetRelativePath(plugin.Folder, path))
                .FirstOrDefault(relative => !listed.Any(entry => string.Equals(entry.File, relative, StringComparison.OrdinalIgnoreCase)));
            if (unlisted is not null)
            {
                return Refuse(plugin, SkipReason.UnlistedAssembly, $"{unlisted} is not listed in plugin.xml.");
            }

            var assemblies = new Dictionary<string, ReadOnlyMemory<byte>>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in listed)
            {
                var path = Path.Combine(plugin.Folder, entry.File);
                if (!File.Exists(path))
                {
                    return Refuse(plugin, SkipReason.MissingFile, $"{entry.File} is missing.");
                }

                var bytes = File.ReadAllBytes(path);
                if (!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), entry.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    return Refuse(plugin, SkipReason.HashMismatch, $"{entry.File} does not match its hash.");
                }

                assemblies[entry.File] = bytes;
            }

            return new VerificationResult(new VerifiedPlugin(plugin, assemblies), null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Refuse(plugin, SkipReason.UnreadableFile, exception.Message);
        }
    }

    private static VerificationResult Refuse(DiscoveredPlugin plugin, SkipReason reason, string message)
        => new(null, new SkippedPlugin(plugin.Folder, plugin.Source, reason, message));
}
