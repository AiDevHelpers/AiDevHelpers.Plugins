using System.Diagnostics;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using AiDevHelpers.Plugins.Manifest;
using AiDevHelpers.Plugins.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace AiDevHelpers.Plugins.Loader;

/// <summary>What the host gives the loader.</summary>
public sealed class PluginLoadOptions
{
    /// <summary>Creates the options.</summary>
    /// <param name="dataRoot">The folder that holds each plugin's data folder.</param>
    /// <param name="loggerFactory">The logger factory.</param>
    public PluginLoadOptions(string dataRoot, ILoggerFactory loggerFactory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);
        ArgumentNullException.ThrowIfNull(loggerFactory);
        DataRoot = dataRoot;
        LoggerFactory = loggerFactory;
    }

    /// <summary>The folder that holds each plugin's data folder.</summary>
    public string DataRoot { get; }

    /// <summary>The stored setting values; without one every setting has its default.</summary>
    public IPluginValueSource? Values { get; init; }

    /// <summary>The repo of the call now running, or null outside a call.</summary>
    public Func<string?> CurrentRepository { get; init; } = () => null;

    /// <summary>Resolves secret keys; without one they read as unset.</summary>
    public ISecretResolver? Secrets { get; init; }

    /// <summary>A secret that takes longer reads as unset.</summary>
    public TimeSpan SecretTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>The time one hosted service start or stop, or disposing a plugin's services, may take.</summary>
    public TimeSpan ServiceTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>The logger factory.</summary>
    public ILoggerFactory LoggerFactory { get; }

    /// <summary>The IDE the host runs for, or null for none.</summary>
    public string? ActiveIde { get; init; }

    /// <summary>False loads and checks a plugin without running its hosted services, as a validator does.</summary>
    public bool StartServices { get; init; } = true;

    /// <summary>Contract id to the plugin that provides it, as remembered by the host.</summary>
    public IReadOnlyDictionary<string, string> ContractBindings { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Host contract id to the version the host offers. Built-in plugins only; empty offers none.</summary>
    public IReadOnlyDictionary<string, Version> HostContracts { get; init; } = new Dictionary<string, Version>(StringComparer.Ordinal);

    /// <summary>True for a tool name a built-in or an earlier plugin already holds.</summary>
    public Func<string, bool> IsToolNameTaken { get => isToolNameTaken; init => isToolNameTaken = value; }

    private Func<string, bool> isToolNameTaken = _ => false;

    /// <summary>
    /// Asked before every contract call; false refuses it. It may block while the host asks the person. For a dangerous method the
    /// ticket has already been approved, so the host then only says whether the two plugins may still talk.
    /// </summary>
    public Func<OperationApprovalRequest, bool> AllowContractCall { get; init; } = _ => true;

    /// <summary>The host's answer to a request for a ticket. Without one nothing is approved.</summary>
    public Func<OperationApprovalRequest, CancellationToken, ValueTask<bool>> ApproveOperation { get; init; } = (_, _) => ValueTask.FromResult(false);

    /// <summary>The clock tickets expire by.</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    /// <summary>A Setup that takes longer is marked slow (it still loads).</summary>
    public TimeSpan SetupBudget { get; init; } = TimeSpan.FromSeconds(1);

    internal PluginLoadOptions WithTakenNames(Func<string, bool> taken)
    {
        var copy = (PluginLoadOptions)MemberwiseClone();
        copy.isToolNameTaken = taken;
        return copy;
    }
}

/// <summary>A plugin that loaded. Disposing it releases its services and unloads its assemblies.</summary>
public sealed class LoadedPlugin : IDisposable
{
    private readonly ServiceProvider services;
    private readonly AssemblyLoadContext? context;

    private readonly PluginServices lifetime;
    private readonly PluginSettings settings;

    internal LoadedPlugin(PluginInfo info, ServiceProvider services, PluginServices lifetime, PluginSettings settings, AssemblyLoadContext? context, IReadOnlyList<Type> toolTypes, IReadOnlyList<ToolDescriptor> tools, bool isSlow, string dataDirectory)
    {
        DataDirectory = dataDirectory;
        Info = info;
        this.services = services;
        this.lifetime = lifetime;
        this.settings = settings;
        this.context = context;
        ToolTypes = toolTypes;
        Tools = tools;
        IsSlow = isSlow;
    }

    /// <summary>Who it is.</summary>
    public PluginInfo Info { get; }

    /// <summary>The plugin's own service provider.</summary>
    public IServiceProvider Services => services;

    internal string DataDirectory { get; }

    internal IReadOnlyList<SharedContract> Contracts { get; init; } = [];

    /// <summary>The settings pages, as plugin.xml declares them and the code confirms.</summary>
    public IReadOnlyList<PageDescriptor> Pages { get; internal init; } = [];

    /// <summary>The policy rows the plugin adds.</summary>
    public IReadOnlyList<PolicyItemDescriptor> PolicyItems { get; internal init; } = [];

    /// <summary>Runs the plugin's Invoke actions; null when it declares none and handles none. The host decides who may.</summary>
    public ISettingActionHandler? ActionHandler { get; internal init; }

    /// <summary>The classes that hold its tools.</summary>
    public IReadOnlyList<Type> ToolTypes { get; }

    /// <summary>Its tool descriptors, matching the registered tools.</summary>
    public IReadOnlyList<ToolDescriptor> Tools { get; }

    /// <summary>True when Setup ran over the budget.</summary>
    public bool IsSlow { get; }

    /// <summary>The hosted services that could not start or later failed. The plugin's tools stay.</summary>
    public IReadOnlyList<ServiceFailure> ServiceFailures => lifetime.Failures;

    /// <summary>Raised when another service fails; read <see cref="ServiceFailures"/> after subscribing for earlier ones.</summary>
    public event EventHandler? ServiceFailed
    {
        add => lifetime.Failed += value;
        remove => lifetime.Failed -= value;
    }

    internal void StartServices()
    {
        settings.Watch();
        lifetime.Start();
    }

    /// <summary>One MCP tool per registered method; instances are built from the plugin's own provider.</summary>
    public IReadOnlyList<McpServerTool> CreateTools()
    {
        var created = new List<McpServerTool>();
        foreach (var type in ToolTypes)
        {
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance)
                .Where(m => m.GetCustomAttribute<McpServerToolAttribute>() is not null))
            {
                var options = new McpServerToolCreateOptions { Services = services, SerializerOptions = new JsonSerializerOptions(McpJsonUtilities.DefaultOptions) };
                created.Add(method.IsStatic
                    ? McpServerTool.Create(method, (object?)null, options)
                    : McpServerTool.Create(method, _ => ActivatorUtilities.CreateInstance(services, type), options));
            }
        }

        return created;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var contract in Contracts)
        {
            contract.Unload();
        }

        lifetime.Dispose();
        settings.Dispose();
        context?.Unload();
    }
}

/// <summary>The outcome of loading one plugin.</summary>
public sealed class LoadResult
{
    internal LoadResult(LoadedPlugin? plugin, SkippedPlugin? skipped)
    {
        Plugin = plugin;
        Skipped = skipped;
    }

    /// <summary>The plugin; null when skipped.</summary>
    public LoadedPlugin? Plugin { get; }

    /// <summary>Why it was skipped; null when loaded.</summary>
    public SkippedPlugin? Skipped { get; }
}

/// <summary>
/// Loads a verified plugin into its own collectible context from the verified bytes, runs its Setup against its own service collection and
/// checks that the tools it registers are exactly the ones it declares. Any failure skips the plugin; nothing throws to the host.
/// </summary>
public static class PluginActivator
{
    /// <summary>Loads one plugin.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A plugin's code can throw anything and must never take the host down.")]
    public static LoadResult Load(VerifiedPlugin plugin, PluginLoadOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return Load(plugin, options, new ContractHost(options));
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A plugin's code can throw anything and must never take the host down.")]
    internal static LoadResult Load(VerifiedPlugin plugin, PluginLoadOptions options, ContractHost contracts)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        ArgumentNullException.ThrowIfNull(options);
        var manifest = plugin.Discovered.Manifest;
        var ideFile = SelectIdeAssembly(manifest, options.ActiveIde);
        if (manifest.IsIdeBased && ideFile is null && manifest.FallbackBehavior == IdeFallback.NotSupported)
        {
            return Skip(plugin, SkipReason.IdeNotSupported, "The plugin does not support the active IDE and has no fallback.");
        }

        var provided = new List<SharedContract>();
        var shared = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);
        var context = new PluginLoadContext(manifest.Id, plugin.Assemblies, shared);

        // The runtime holds the context until it is gone, so a map that names its assemblies would keep it alive for good.
        context.Unloading += _ => shared.Clear();
        ServiceProvider? provider = null;
        LoadResult? result = null;
        try
        {
            var problem = contracts.Load(plugin, context, context.LoadFile, provided);
            if (problem is not null)
            {
                result = Skip(plugin, SkipReason.ContractMismatch, problem);
                return result;
            }

            foreach (var contract in provided.Concat(manifest.Requires.Select(q => contracts.Find(q.Id)).OfType<SharedContract>()))
            {
                shared[contract.Name] = contract.Assembly;
            }

            result = Activate(plugin, options, context, ideFile, contracts, provided, out provider);
        }
        catch (Exception exception)
        {
            result = Skip(plugin, SkipReason.SetupFailed, exception.Message);
        }
        finally
        {
            if (result?.Plugin is null)
            {
                provider?.Dispose();
                provided.ForEach(c => c.Unload());
                context.Unload();
            }
        }

        return result;
    }

    private static LoadResult Activate(VerifiedPlugin plugin, PluginLoadOptions options, PluginLoadContext context, string? ideFile, ContractHost contracts, List<SharedContract> provided, out ServiceProvider? provider)
    {
        provider = null;
        var manifest = plugin.Discovered.Manifest;
        var core = context.LoadFile(manifest.Core.File);
        if (ideFile is not null)
        {
            context.LoadFile(ideFile);
        }

        var entryPoints = core.GetExportedTypes().Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IMcpPlugin).IsAssignableFrom(t)).ToList();
        if (entryPoints.Count != 1)
        {
            return Skip(plugin, SkipReason.BadEntryPoint, $"Core must have exactly one plugin class; it has {entryPoints.Count}.");
        }

        var started = Start((IMcpPlugin)Activator.CreateInstance(entryPoints[0])!, manifest, options, context, contracts, provided);
        provider = null;
        if (started.Plugin is null)
        {
            return Skip(plugin, started.Reason, started.Message);
        }

        if (options.StartServices)

        {

            started.Plugin.StartServices();

        }
        return new LoadResult(started.Plugin, null);
    }

    /// <summary>
    /// The rules every plugin passes once it has an instance: identity, Setup, the tool match and taken names. The test host runs the same
    /// method. Setup's exceptions reach the caller.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The loaded plugin owns them; before it exists they hold nothing to release.")]
    internal static (LoadedPlugin? Plugin, SkipReason Reason, string Message) Start(IMcpPlugin instance, PluginManifest manifest, PluginLoadOptions options, AssemblyLoadContext? context, ContractHost? contracts = null, List<SharedContract>? provided = null, Action<Action<Type, Func<object>>>? extra = null)
    {
        if (!string.Equals(instance.Info.Id, manifest.Id, StringComparison.Ordinal))
        {
            return (null, SkipReason.IdMismatch, $"The code says it is {instance.Info.Id}; plugin.xml says {manifest.Id}.");
        }

        if (instance is not IToolProvider toolProvider)
        {
            return (null, SkipReason.ToolMismatch, "The plugin does not implement IToolProvider.");
        }


        var dataDirectory = CreateDataFolder(options.DataRoot, manifest);
        var logging = new PluginLoggerFactory(options.LoggerFactory, manifest.Id, manifest.Version);
        var logger = logging.CreateLogger(manifest.Id);
        var settings = new PluginSettings(manifest.Id, manifest.Settings, options.Values, options.CurrentRepository, options.Secrets, options.SecretTimeout, logger);
        var registrar = new PluginContext(manifest.Id, dataDirectory, settings, logging);
        var watch = Stopwatch.StartNew();
        instance.Setup(registrar);
        var isSlow = watch.Elapsed > options.SetupBudget;
        var tools = toolProvider.GetTools();

        var problem = CheckTools(manifest, registrar.ToolTypes, tools);
        if (problem is not null)
        {
            return (null, SkipReason.ToolMismatch, problem);
        }

        var taken = tools.FirstOrDefault(t => options.IsToolNameTaken(t.Name));
        if (taken is not null)
        {
            return (null, SkipReason.ToolNameTaken, $"The tool name {taken.Name} is already taken.");
        }

        var contribution = CheckContributions(instance, manifest);
        if (contribution is not null)
        {
            return (null, SkipReason.ContributionMismatch, contribution);
        }

        // The test host starts a provider with no other plugins, so there is nothing to check its offers against.
        var mismatch = contracts is null && manifest.Provides.Count > 0 ? null : CheckContracts(registrar.Provided, provided ?? []);
        if (mismatch is not null)
        {
            return (null, SkipReason.ContractMismatch, mismatch);
        }

        if (contracts is not null && manifest.Requires.Count > 0)
        {
            var consumer = contracts.ConsumerOf(manifest.Id, manifest.Requires);
            registrar.AddContract(typeof(IContractApprovals), () => consumer);
            foreach (var contract in manifest.Requires.Select(q => contracts.Find(q.Id)).OfType<SharedContract>())
            {
                foreach (var type in contract.Offers.Keys)
                {
                    registrar.AddContract(type, () => consumer.Proxy(type, contract));
                }
            }
        }

        extra?.Invoke(registrar.AddContract);
        var services = registrar.Build();
        foreach (var contract in provided ?? [])
        {
            foreach (var (type, implementation) in registrar.Provided.Where(p => p.Key.Assembly == contract.Assembly))
            {
                contract.Offers[type] = () => services.GetRequiredService(implementation);
            }
        }


        contracts?.Publish(provided ?? []);
        var lifetime = new PluginServices(services, registrar.HostedTypes, options.ServiceTimeout, logger);
        var loaded = new LoadedPlugin(instance.Info, services, lifetime, settings, context, registrar.ToolTypes, tools, isSlow, dataDirectory)
        {
            Contracts = provided ?? [],
            Pages = manifest.Pages,
            PolicyItems = manifest.PolicyItems,
            ActionHandler = instance as ISettingActionHandler,
        };
        return (loaded, default, string.Empty);
    }

    // The host shows what plugin.xml says without loading the plugin, so the code has to say the same.
    private static string? CheckContributions(IMcpPlugin instance, PluginManifest manifest)
    {
        if (instance is not ISettingsContributor contributor)
        {
            return "The plugin does not implement ISettingsContributor; it may return no pages.";
        }

        var pages = contributor.GetPages();
        if (pages is null || Canonical(pages, p => p.Id) != Canonical(manifest.Pages, p => p.Id))
        {
            return "The pages the code returns differ from the ones plugin.xml declares.";
        }

        var items = instance is IPolicyContributor policy ? policy.GetPolicyItems() : [];
        if (items is null || Canonical(items, i => i.Id) != Canonical(manifest.PolicyItems, i => i.Id))
        {
            return "The policy items the code returns differ from the ones plugin.xml declares.";
        }

        var invokes = manifest.Settings.SelectMany(s => s.Actions).Any(a => a.Kind == SettingActionKind.Invoke);
        return invokes && instance is not ISettingActionHandler ? "plugin.xml declares an Invoke action but the plugin does not implement ISettingActionHandler." : null;
    }

    private static string Canonical<T>(IEnumerable<T> items, Func<T, string> id) => JsonSerializer.Serialize(items.OrderBy(id, StringComparer.Ordinal).ToList());

    private static string? CheckContracts(IReadOnlyDictionary<Type, Type> offered, List<SharedContract> declared)
    {
        var stray = offered.Keys.FirstOrDefault(type => declared.All(c => c.Assembly != type.Assembly) || !type.IsInterface);
        if (stray is not null)
        {
            return $"{stray.Name} is not an interface of a contract plugin.xml provides.";
        }

        var missing = declared.FirstOrDefault(c => offered.Keys.All(type => type.Assembly != c.Assembly));
        return missing is null ? null : $"plugin.xml provides {missing.Id} but the code offers no interface of it.";
    }

    private static string? SelectIdeAssembly(PluginManifest manifest, string? activeIde)
        => manifest.IsIdeBased && activeIde is not null && manifest.IdeAssemblies.TryGetValue(activeIde, out var entry) ? entry.File : null;

    private static string CreateDataFolder(string dataRoot, PluginManifest manifest)
    {
        var folder = Path.Combine(dataRoot, manifest.Name);
        Directory.CreateDirectory(folder);
        foreach (var entry in manifest.DataEntries.Where(e => e.Kind != DataEntryKind.Key))
        {
            Directory.CreateDirectory(Path.Combine(folder, entry.Name));
        }

        return folder;
    }

    private static string? CheckTools(PluginManifest manifest, IReadOnlyList<Type> toolTypes, IReadOnlyList<ToolDescriptor> tools)
    {
        var registered = toolTypes
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance))
            .Where(method => method.GetCustomAttribute<McpServerToolAttribute>() is not null)
            .Select(ToolName)
            .Order(StringComparer.Ordinal)
            .ToList();
        var declared = tools.Select(t => t.Name).Order(StringComparer.Ordinal).ToList();
        var listed = manifest.Tools.Order(StringComparer.Ordinal).ToList();
        if (!registered.SequenceEqual(declared, StringComparer.Ordinal) || !registered.SequenceEqual(listed, StringComparer.Ordinal))
        {
            return $"Registered [{string.Join(", ", registered)}], described [{string.Join(", ", declared)}] and listed [{string.Join(", ", listed)}] differ.";
        }

        var wrong = tools.FirstOrDefault(t => !string.Equals(t.Category, manifest.Id, StringComparison.Ordinal));
        return wrong is null ? null : $"The tool {wrong.Name} must have the category {manifest.Id}.";
    }

    // The SDK caches reflection metadata per serializer options; a throwaway copy keeps that cache from pinning the plugin's assemblies.
    private static string ToolName(MethodInfo method)
    {
        var options = new McpServerToolCreateOptions { SerializerOptions = new JsonSerializerOptions(McpJsonUtilities.DefaultOptions) };
        var tool = method.IsStatic ? McpServerTool.Create(method, (object?)null, options) : McpServerTool.Create(method, _ => null!, options);
        return tool.ProtocolTool.Name;
    }

    private static LoadResult Skip(VerifiedPlugin plugin, SkipReason reason, string message)
        => new(null, new SkippedPlugin(plugin.Discovered.Folder, plugin.Discovered.Source, reason, message));

    private sealed class PluginContext(string pluginId, string dataDirectory, IPluginSettings settings, ILoggerFactory loggerFactory) : IPluginContext
    {
        private readonly ServiceCollection collection = new();
        private readonly List<Type> toolTypes = [];

        public string PluginId => pluginId;

        public string DataDirectory => dataDirectory;

        public IPluginSettings Settings => settings;

        public List<Type> HostedTypes { get; } = [];

        public void AddHostedService<TService>()
            where TService : class, IHostedService
        {
            collection.AddSingleton<TService>();
            HostedTypes.Add(typeof(TService));
        }

        public ILoggerFactory LoggerFactory => loggerFactory;

        public IReadOnlyList<Type> ToolTypes => toolTypes;

        public Dictionary<Type, Type> Provided { get; } = [];

        public void ProvideContract<TContract, TImplementation>()
            where TContract : class
            where TImplementation : class, TContract
        {
            Provided[typeof(TContract)] = typeof(TImplementation);
            collection.AddSingleton<TImplementation>();
        }

        public void AddContract(Type type, Func<object> proxy) => collection.AddSingleton(type, _ => proxy());

        public void AddToolType(Type toolType)
        {
            ArgumentNullException.ThrowIfNull(toolType);
            toolTypes.Add(toolType);
        }

        public void AddSingleton<TService, TImplementation>()
            where TService : class
            where TImplementation : class, TService
            => collection.AddSingleton<TService, TImplementation>();

        public void AddSingleton<TService>(Func<IServiceProvider, TService> factory)
            where TService : class
            => collection.AddSingleton(factory);

        /// <summary>The plugin's own provider. The only host services in it are the logger factory and its settings.</summary>
        public ServiceProvider Build()
        {
            collection.AddSingleton(loggerFactory);
            collection.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
            collection.AddSingleton(settings);
            return collection.BuildServiceProvider();
        }
    }

    private sealed class PluginLoadContext(string name, IReadOnlyDictionary<string, ReadOnlyMemory<byte>> assemblies, IReadOnlyDictionary<string, Assembly> shared)
        : AssemblyLoadContext(name, isCollectible: true)
    {
        public Assembly LoadFile(string file)
        {
            using var stream = new MemoryStream(assemblies[file].ToArray(), writable: false);
            return LoadFromStream(stream);
        }

        protected override Assembly? Load(AssemblyName assemblyName)
        {
            // Host contracts must be the host's own copies, or types would not match across the boundary.
            var simple = assemblyName.Name ?? string.Empty;
            var file = simple + ".dll";
            if (shared.TryGetValue(simple, out var contract))
            {
                // Both sides of a contract must see the same types, whatever copy this plugin ships.
                return contract;
            }

            if (simple == "AiDevHelpers.Plugins.Abstractions" || !assemblies.ContainsKey(file) || (IsSharedFamily(simple) && HostHas(assemblyName)))
            {
                return null;
            }

            return LoadFile(file);
        }

        private static bool IsSharedFamily(string simple)
            => simple.StartsWith("ModelContextProtocol", StringComparison.Ordinal) || simple.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal);

        // A plugin may ship its own Microsoft.Extensions.* package; its copy is used only when the host has none.
        private static bool HostHas(AssemblyName assemblyName)
        {
            try
            {
                Default.LoadFromAssemblyName(assemblyName);
                return true;
            }
            catch (FileNotFoundException)
            {
                return false;
            }
        }
    }
}
