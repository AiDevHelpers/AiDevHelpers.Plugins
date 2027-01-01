using System.IO.Pipelines;
using System.Xml.Linq;
using AiDevHelpers.Plugins.Loader;
using AiDevHelpers.Plugins.Manifest;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace AiDevHelpers.Plugins.Testing;

/// <summary>
/// Runs a plugin's Setup in memory under the loader's own rules and lets a test call its tools over a real MCP client and server. It skips
/// discovery, assembly hashes, trust and policy, so also check the packaged zip with plugins validate.
/// </summary>
public sealed class PluginTestHost : IAsyncDisposable
{
    private readonly LoadedPlugin plugin;
    private readonly McpServer server;
    private readonly McpClient client;
    private readonly Task serving;
    private readonly CancellationTokenSource stop;
    private readonly CapturingLoggerFactory logs;
    private readonly string dataRoot;

    private PluginTestHost(LoadedPlugin plugin, McpServer server, McpClient client, Task serving, CancellationTokenSource stop, CapturingLoggerFactory logs, string dataRoot)
    {
        this.plugin = plugin;
        this.server = server;
        this.client = client;
        this.serving = serving;
        this.stop = stop;
        this.logs = logs;
        this.dataRoot = dataRoot;
    }

    /// <summary>Who the plugin is.</summary>
    public PluginInfo Info => plugin.Info;

    /// <summary>Its tool descriptors.</summary>
    public IReadOnlyList<ToolDescriptor> Tools => plugin.Tools;

    /// <summary>The plugin's own service provider.</summary>
    public IServiceProvider Services => plugin.Services;

    /// <summary>The plugin's data folder; deleted on dispose.</summary>
    public string DataDirectory => plugin.DataDirectory;

    /// <summary>What the plugin logged.</summary>
    public IReadOnlyList<PluginLogEntry> Logs => logs.Entries;

    /// <summary>Starts the plugin against its plugin.xml. Blank assembly hashes in the file are accepted.</summary>
    /// <param name="plugin">The plugin under test.</param>
    /// <param name="manifestPath">The plugin.xml the build generates under obj.</param>
    /// <param name="settings">The setting values, secrets and current repo the plugin sees; null for defaults only.</param>
    /// <param name="cancellationToken">Cancels the start.</param>
    /// <exception cref="PluginSetupException">A host would skip the plugin.</exception>
    /// <summary>Starts a plugin that needs no contract. It is started as a built-in, and the host offers no host contracts.</summary>
    public static Task<PluginTestHost> StartAsync(IMcpPlugin plugin, string manifestPath, FakeSettings? settings = null, CancellationToken cancellationToken = default)
        => StartWithContractsAsync(plugin, manifestPath, new FakeContracts(), settings, cancellationToken);

    /// <summary>
    /// Starts a plugin as a host would place it: the origin decides whether it may require a host contract, and the offers decide whether the
    /// host provides it. The same check as the loader's and the list command's, so a refusal has the same reason.
    /// </summary>
    /// <param name="plugin">The plugin under test.</param>
    /// <param name="manifestPath">The plugin.xml the build generates under obj.</param>
    /// <param name="settings">The setting values, secrets and current repo the plugin sees; null for defaults only.</param>
    /// <param name="source">Where the plugin would be found: only a built-in may require a host contract.</param>
    /// <param name="hostOffers">The host contracts offered, with their versions.</param>
    /// <param name="cancellationToken">Cancels the start.</param>
    /// <exception cref="PluginSetupException">A host would skip the plugin.</exception>
    public static Task<PluginTestHost> StartInHostAsync(IMcpPlugin plugin, string manifestPath, FakeSettings? settings, PluginSource source, IReadOnlyDictionary<string, Version> hostOffers, CancellationToken cancellationToken = default)
        => StartCoreAsync(plugin, manifestPath, new FakeContracts(), settings, source, hostOffers, cancellationToken);

    /// <summary>Starts a plugin whose contracts and approvals are the given fakes, as a built-in with no host contracts offered.</summary>
    public static Task<PluginTestHost> StartWithContractsAsync(IMcpPlugin plugin, string manifestPath, FakeContracts contracts, FakeSettings? settings, CancellationToken cancellationToken)
        => StartCoreAsync(plugin, manifestPath, contracts, settings, PluginSource.BuiltIn, new Dictionary<string, Version>(StringComparer.Ordinal), cancellationToken);

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Every failure becomes a PluginSetupException that keeps the cause.")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The server and client own their transports; the host disposes both.")]
    private static async Task<PluginTestHost> StartCoreAsync(IMcpPlugin plugin, string manifestPath, FakeContracts contracts, FakeSettings? settings, PluginSource source, IReadOnlyDictionary<string, Version> hostOffers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestPath);
        ArgumentNullException.ThrowIfNull(contracts);
        var manifest = ReadManifest(manifestPath);
        if (manifest.ApiVersion != PluginApiVersion.Current)
        {
            throw new PluginSetupException(SkipReason.ApiVersionMismatch, $"plugin.xml has ApiVersion {manifest.ApiVersion}; this package is {PluginApiVersion.Current}.");
        }

        // The loader's own origin and offer check, so a host contract refused there is refused here for the same reason.
        if (ContractResolver.HostRefusal(new ContractCandidate(manifest, source), hostOffers) is { } hostRefusal)
        {
            throw new PluginSetupException(hostRefusal.Reason, hostRefusal.Message);
        }

        var dataRoot = Path.Combine(AppContext.BaseDirectory, "plugin-data", Guid.NewGuid().ToString("N"));
        var logs = new CapturingLoggerFactory();
        var fake = settings ?? new FakeSettings();
        var loadOptions = new PluginLoadOptions(dataRoot, logs) { Values = fake, Secrets = fake, CurrentRepository = () => fake.Repository };
        LoadedPlugin loaded;
        try
        {
            var started = PluginActivator.Start(plugin, manifest, loadOptions, context: null, extra: contracts.Register);
            loaded = started.Plugin ?? throw new PluginSetupException(started.Reason, started.Message);
            loaded.StartServices();
        }
        catch (Exception exception)
        {
            Delete(dataRoot);
            if (exception is PluginSetupException)
            {
                throw;
            }

            throw new PluginSetupException(SkipReason.SetupFailed, exception.Message, exception);
        }

        var toServer = new Pipe();
        var toClient = new Pipe();
        var options = new McpServerOptions { ToolCollection = [] };
        foreach (var tool in loaded.CreateTools())
        {
            options.ToolCollection.Add(tool);
        }

        var server = McpServer.Create(new StreamServerTransport(toServer.Reader.AsStream(), toClient.Writer.AsStream()), options);
        var stop = new CancellationTokenSource();
        var serving = server.RunAsync(stop.Token);
        var client = await McpClient.CreateAsync(
            new StreamClientTransport(toServer.Writer.AsStream(), toClient.Reader.AsStream()),
            cancellationToken: cancellationToken).ConfigureAwait(false);
        return new PluginTestHost(loaded, server, client, serving, stop, logs, dataRoot);
    }

    /// <summary>Calls a tool as an MCP client would.</summary>
    public ValueTask<CallToolResult> CallToolAsync(string name, IReadOnlyDictionary<string, object?>? arguments = null, CancellationToken cancellationToken = default)
        => client.CallToolAsync(name, arguments, cancellationToken: cancellationToken);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await client.DisposeAsync().ConfigureAwait(false);
        await stop.CancelAsync().ConfigureAwait(false);
        try
        {
            await serving.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // The server loop ends by cancellation.
        }

        await server.DisposeAsync().ConfigureAwait(false);
        stop.Dispose();
        plugin.Dispose();
        Delete(dataRoot);
    }

    private static PluginManifest ReadManifest(string path)
    {
        // A source plugin.xml has no hashes yet (the pack script writes them), and the schema requires them.
        var document = XDocument.Load(path);
        foreach (var hash in document.Descendants().Attributes("Sha256").Where(a => a.Value.Length == 0))
        {
            hash.Value = new string('0', 64);
        }

        using var stream = new MemoryStream();
        document.Save(stream);
        stream.Position = 0;
        var result = PluginManifestReader.Read(stream);
        return result.Manifest ?? throw new PluginSetupException(SkipReason.InvalidManifest, string.Join("; ", result.Errors.Select(e => $"{e.Code} {e.Message}")));
    }

    private static void Delete(string folder)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
