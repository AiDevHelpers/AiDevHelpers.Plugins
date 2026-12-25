using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;

namespace AiDevHelpers.Plugins.Loader;

/// <summary>The host's trust records: whether the person trusts this exact plugin. The manifest hash covers every listed assembly.</summary>
public interface IPluginTrustStore
{
    /// <summary>True when the plugin, at this manifest hash, is trusted.</summary>
    bool IsTrusted(DiscoveredPlugin plugin);
}

/// <summary>The host's policy for a plugin id. No entry means deny.</summary>
public interface IPluginPolicy
{
    /// <summary>The mode for the plugin, or null when there is no entry.</summary>
    ToolMode? ModeFor(string pluginId);
}

/// <summary>What loading every plugin produced. Disposing it releases every loaded plugin.</summary>
public sealed class PluginLoadReport : IDisposable
{
    internal PluginLoadReport(IReadOnlyList<LoadedPlugin> loaded, IReadOnlyList<SkippedPlugin> skipped)
    {
        Loaded = loaded;
        Skipped = skipped;
    }

    /// <summary>The plugins that loaded.</summary>
    public IReadOnlyList<LoadedPlugin> Loaded { get; }

    /// <summary>The folders that did not, and why.</summary>
    public IReadOnlyList<SkippedPlugin> Skipped { get; }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var plugin in Loaded)
        {
            plugin.Dispose();
        }
    }
}

/// <summary>Discovers, checks and loads every plugin. Nothing a plugin does stops the others or the host.</summary>
public static class PluginHost
{
    /// <summary>Loads all plugins under the roots. A plugin runs no code unless it is trusted and allowed by policy.</summary>
    public static PluginLoadReport LoadAll(IEnumerable<PluginRoot> roots, bool safeMode, IPluginTrustStore trust, IPluginPolicy policy, PluginLoadOptions options)
    {
        ArgumentNullException.ThrowIfNull(trust);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(options);
        var discovery = PluginDiscovery.Discover(roots, safeMode);
        var loaded = new List<LoadedPlugin>();
        var skipped = new List<SkippedPlugin>(discovery.Skipped);
        var names = new HashSet<string>(StringComparer.Ordinal);
        var withNames = options.WithTakenNames(name => names.Contains(name) || options.IsToolNameTaken(name));

        foreach (var plugin in discovery.Plugins)
        {
            var refusal = Gate(plugin, trust, policy);
            if (refusal is not null)
            {
                skipped.Add(refusal);
                continue;
            }

            var verified = PluginVerifier.Verify(plugin);
            var result = verified.Plugin is null ? new LoadResult(null, verified.Skipped) : PluginActivator.Load(verified.Plugin, withNames);
            if (result.Plugin is null)
            {
                skipped.Add(result.Skipped!);
                continue;
            }

            names.UnionWith(result.Plugin.Tools.Select(t => t.Name));
            loaded.Add(result.Plugin);
        }

        return new PluginLoadReport(loaded, skipped);
    }

    private static SkippedPlugin? Gate(DiscoveredPlugin plugin, IPluginTrustStore trust, IPluginPolicy policy)
    {
        var id = plugin.Manifest.Id;
        if (policy.ModeFor(id) is null or ToolMode.Deny)
        {
            return new SkippedPlugin(plugin.Folder, plugin.Source, SkipReason.DeniedByPolicy, $"Policy does not allow {id}.");
        }

        return trust.IsTrusted(plugin)
            ? null
            : new SkippedPlugin(plugin.Folder, plugin.Source, SkipReason.NotTrusted, $"{id} is not trusted at this version.");
    }
}

/// <summary>Registers loaded plugins' tools with an MCP server's service collection.</summary>
public static class PluginServiceCollectionExtensions
{
    /// <summary>Adds one <see cref="McpServerTool"/> per tool of every loaded plugin, built from the plugin's own provider.</summary>
    public static IServiceCollection AddPlugins(this IServiceCollection services, PluginLoadReport report)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(report);
        foreach (var tool in report.Loaded.SelectMany(plugin => plugin.CreateTools()))
        {
            services.AddSingleton(tool);
        }

        return services;
    }
}
