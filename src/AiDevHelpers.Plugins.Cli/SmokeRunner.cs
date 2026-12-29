using System.IO.Pipelines;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using AiDevHelpers.Plugins.Loader;
using AiDevHelpers.Plugins.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace AiDevHelpers.Plugins.Cli;

/// <summary>
/// The child process of <c>plugins dev</c>: runs the smoke tests, each against a fresh load of the staged plugin, and writes what
/// it found to a file. The gate on dangerous tools is a safety net for a test, not a sandbox.
/// </summary>
public static class SmokeRunner
{
    public static async Task RunAsync(string root, string pluginFolder, string smokeAssembly, string resultFile)
    {
        var report = new Report();
        var assembly = new SmokeLoadContext(smokeAssembly).LoadFromAssemblyPath(smokeAssembly);
        var tests = assembly.GetExportedTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance))
            .Select(m => (Method: m, Test: m.GetCustomAttribute<PluginSmokeTestAttribute>()))
            .Where(t => t.Test is not null)
            .ToList();
        if (tests.Count == 0)
        {
            report.Add("PLG530", "The smoke project has no [PluginSmokeTest] method.");
        }

        foreach (var (method, test) in tests)
        {
            var name = method.DeclaringType!.Name + "." + method.Name;
            if (!method.IsStatic || method.ReturnType != typeof(Task) || method.GetParameters() is not [{ } parameter] || parameter.ParameterType != typeof(ISmokeContext))
            {
                report.Add("PLG533", $"{name} is not a public static Task method taking ISmokeContext.");
                continue;
            }

            await RunOneAsync(root, pluginFolder, name, method, test!, report).ConfigureAwait(false);
        }

        await File.WriteAllTextAsync(resultFile, JsonSerializer.Serialize(new Outcome([.. report.Results], [.. report.Tests]), Report.Json)).ConfigureAwait(false);
    }

    private static async Task RunOneAsync(string root, string pluginFolder, string name, MethodInfo method, PluginSmokeTestAttribute test, Report report)
    {
        var data = Path.Combine(root, "..", "smoke-data", Guid.NewGuid().ToString("N"));
        var options = new PluginLoadOptions(data, NullLoggerFactory.Instance);
        using var loaded = PluginHost.LoadAll([new PluginRoot(root, PluginSource.BuiltIn)], safeMode: false, new Everything(), new Everything(), options);
        var folderName = Path.GetFileName(pluginFolder);
        var manifest = PluginDiscovery.Discover([new PluginRoot(root, PluginSource.BuiltIn)], safeMode: false)
            .Plugins.FirstOrDefault(p => Path.GetFileName(p.Folder) == folderName)?.Manifest;
        var plugin = loaded.Loaded.FirstOrDefault(p => p.Info.Id == manifest?.Id);
        if (plugin is null)
        {
            var why = loaded.Skipped.FirstOrDefault(s => Path.GetFileName(s.Folder) == folderName);
            report.Add("PLG531", $"{name}: the plugin did not load. {why?.Message}");
            return;
        }

        CheckServices(plugin, name, report);
        var toServer = new Pipe();
        var toClient = new Pipe();
        var serverOptions = new McpServerOptions { ToolCollection = [] };
        var denied = new List<string>();
        var levels = plugin.Tools.ToDictionary(t => t.Name, t => t.Level, StringComparer.Ordinal);
        foreach (var tool in plugin.CreateTools())
        {
            var toolName = tool.ProtocolTool.Name;
            var safe = levels.TryGetValue(toolName, out var level) && level == DangerLevel.None;
            serverOptions.ToolCollection.Add(safe || test.Allow.Contains(toolName, StringComparer.Ordinal) ? tool : new Denied(tool, denied));
        }

        await using var server = McpServer.Create(new StreamServerTransport(toServer.Reader.AsStream(), toClient.Writer.AsStream()), serverOptions);
        using var stop = new CancellationTokenSource();
        var serving = server.RunAsync(stop.Token);
        var passed = false;
        try
        {
            await using var client = await McpClient.CreateAsync(new StreamClientTransport(toServer.Writer.AsStream(), toClient.Reader.AsStream())).ConfigureAwait(false);
            var context = new Context(client, denied);
            // Off this thread, so a test that blocks cannot outlast its limit.
            await Task.Run(() => (Task)method.Invoke(null, [context])!).WaitAsync(TimeSpan.FromSeconds(test.TimeoutSeconds)).ConfigureAwait(false);
            if (denied.Count > 0)
            {
                report.Add("PLG532", $"{name} called {denied[0]}, which is dangerous and not in Allow; it did not run.");
            }
            else
            {
                passed = true;
            }
        }
#pragma warning disable CA1031 // A test can throw anything; each failure is a finding.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            var cause = exception is TargetInvocationException { InnerException: { } inner } ? inner : exception;
            var code = denied.Count > 0 ? "PLG532" : "PLG531";
            report.Add(code, cause is TimeoutException ? $"{name} did not finish within {test.TimeoutSeconds} seconds." : $"{name}: {cause.Message}");
        }

        CheckServices(plugin, name, report);
        await stop.CancelAsync().ConfigureAwait(false);
        await serving.ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
        loaded.Dispose();
        CheckServices(plugin, name, report);
        report.Tests.Add(new TestOutcome(name, passed));
    }

    private static void CheckServices(LoadedPlugin plugin, string test, Report report)
    {
        foreach (var failure in plugin.ServiceFailures)
        {
            report.Add(failure.Code, $"{test}: the hosted service {failure.Service} failed.", "error");
        }
    }

    public sealed record Outcome(List<Finding> Results, List<TestOutcome> Tests);

    private sealed class Denied(McpServerTool tool, List<string> denied) : DelegatingMcpServerTool(tool)
    {
        public override ValueTask<CallToolResult> InvokeAsync(RequestContext<CallToolRequestParams> request, CancellationToken cancellationToken = default)
        {
            denied.Add(ProtocolTool.Name);
            return ValueTask.FromResult(new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = "Denied by the smoke test gate." }] });
        }
    }

    private sealed class Context(McpClient client, List<string> denied) : ISmokeContext
    {
        public async Task<CallToolResult> CallToolAsync(string name, IReadOnlyDictionary<string, object?>? arguments = null)
        {
            var (result, text) = await CallAsync(name, arguments).ConfigureAwait(false);
            return result.IsError == true ? throw new InvalidOperationException($"{name} failed: {text}") : result;
        }

        public async Task<CallToolResult> ExpectErrorAsync(string name, IReadOnlyDictionary<string, object?>? arguments = null)
        {
            var (result, text) = await CallAsync(name, arguments).ConfigureAwait(false);
            return result.IsError == true && !denied.Contains(name)
                ? result
                : throw new InvalidOperationException($"{name} was expected to report an error: {text}");
        }

        private async Task<(CallToolResult Result, string Text)> CallAsync(string name, IReadOnlyDictionary<string, object?>? arguments)
        {
            var result = await client.CallToolAsync(name, arguments).ConfigureAwait(false);
            return (result, string.Concat(result.Content.OfType<TextContentBlock>().Select(c => c.Text)));
        }
    }

    // What this tool already has (the testing types, the MCP SDK) is shared with the tests; the rest comes from their folder.
    private sealed class SmokeLoadContext(string main) : AssemblyLoadContext
    {
        private readonly AssemblyDependencyResolver resolver = new(main);

        protected override Assembly? Load(AssemblyName assemblyName)
        {
            try
            {
                return Default.LoadFromAssemblyName(assemblyName);
            }
            catch (IOException)
            {
                var path = resolver.ResolveAssemblyToPath(assemblyName);
                return path is null ? null : LoadFromAssemblyPath(path);
            }
        }
    }

    private sealed class Everything : IPluginTrustStore, IPluginPolicy
    {
        public bool IsTrusted(DiscoveredPlugin plugin) => true;

        public ToolMode? ModeFor(string pluginId) => ToolMode.Request;
    }
}
