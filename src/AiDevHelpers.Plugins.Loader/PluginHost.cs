using AiDevHelpers.Plugins.Manifest;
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

    /// <summary>Contract id to the providing plugin's id, for the host to remember.</summary>
    public IReadOnlyDictionary<string, string> ContractBindings { get; internal init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <inheritdoc />
    public void Dispose()
    {
        // Consumers go before the providers they call.
        foreach (var plugin in Loaded.Reverse())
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

        var allowed = new Dictionary<string, DiscoveredPlugin>(StringComparer.Ordinal);
        foreach (var plugin in discovery.Plugins)
        {
            var refusal = Gate(plugin, trust, policy);
            if (refusal is null)
            {
                allowed.Add(plugin.Manifest.Id, plugin);
            }
            else
            {
                skipped.Add(refusal);
            }
        }

        var contracts = ContractResolver.Resolve([.. allowed.Values.Select(p => new ContractCandidate(p.Manifest, p.Source))], options.ContractBindings, options.HostContracts);
        skipped.AddRange(contracts.Refused.Select(r => Skip(allowed[r.Candidate.Manifest.Id], r.Reason, r.Message)));
        var shared = new ContractHost(options);
        foreach (var candidate in contracts.Ordered)
        {
            var plugin = allowed[candidate.Manifest.Id];

            // A provider can still fail to load, which takes away what its consumers need.
            // A host contract has no plugin provider; the resolver already checked it against the host's offer.
            var failed = candidate.Manifest.Requires.FirstOrDefault(q => !q.Optional && !HostContracts.IsReserved(q.Id) && !loaded.Any(p => string.Equals(p.Info.Id, contracts.Bindings[q.Id], StringComparison.Ordinal)));
            if (failed is not null)
            {
                skipped.Add(Skip(plugin, SkipReason.MissingContract, $"The provider of {failed.Id} did not load."));
                continue;
            }

            var verified = PluginVerifier.Verify(plugin);
            var result = verified.Plugin is null ? new LoadResult(null, verified.Skipped) : PluginActivator.Load(verified.Plugin, withNames, shared);
            if (result.Plugin is null)
            {
                skipped.Add(result.Skipped!);
                continue;
            }

            names.UnionWith(result.Plugin.Tools.Select(t => t.Name));
            loaded.Add(result.Plugin);
        }

        return new PluginLoadReport(loaded, skipped) { ContractBindings = contracts.Bindings };
    }

    private static SkippedPlugin Skip(DiscoveredPlugin plugin, SkipReason reason, string message) =>
        new(plugin.Folder, plugin.Source, reason, message);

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
