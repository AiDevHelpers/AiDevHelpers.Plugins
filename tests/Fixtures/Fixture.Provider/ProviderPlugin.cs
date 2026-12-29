using AiDevHelpers.Plugins;
using Fixture.Contracts;
using ModelContextProtocol.Server;

namespace Fixture.Provider;

public sealed class ProviderPlugin : IMcpPlugin, IToolProvider, AiDevHelpers.Plugins.Settings.ISettingsContributor
{
    public PluginInfo Info { get; } = new("acme.provider", "Provider", new Version(1, 0, 0), "Test provider.", PluginApiVersion.Current);

    public void Setup(IPluginContext context)
    {
        if (context.Settings.Get<string>("behavior") != "forget")
        {
            context.ProvideContract<INotes, Notes>();
        }

        context.AddToolType(typeof(ProviderTools));
    }

    public IReadOnlyList<AiDevHelpers.Plugins.Settings.PageDescriptor> GetPages() => [];

    public IReadOnlyList<ToolDescriptor> GetTools() => [new("provider_ping", Info.Id, DangerLevel.None, ToolMode.Allow)];
}

public sealed class Notes : INotes, IDisposable
{
    private bool disposed;

    public string Read(string id) => disposed ? "disposed" : $"note {id}";

    public bool Delete(string id, ApprovalTicket ticket) => true;

    public int DeleteMany(IList<string> ids, ApprovalTicket ticket) => ids.Count;

    public int Count() => 1;

    public void Dispose() => disposed = true;
}

public sealed class ProviderTools
{
    [McpServerTool(Name = "provider_ping")]
    public static string Ping() => "pong";
}
