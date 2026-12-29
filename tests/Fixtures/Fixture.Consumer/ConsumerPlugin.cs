using AiDevHelpers.Plugins;
using Fixture.Contracts;
using ModelContextProtocol.Server;

namespace Fixture.Consumer;

public sealed class ConsumerPlugin : IMcpPlugin, IToolProvider, AiDevHelpers.Plugins.Settings.ISettingsContributor
{
    public PluginInfo Info { get; } = new("acme.consumer", "Consumer", new Version(1, 0, 0), "Test consumer.", PluginApiVersion.Current);

    public void Setup(IPluginContext context) => context.AddToolType(typeof(ConsumerTools));

    public IReadOnlyList<AiDevHelpers.Plugins.Settings.PageDescriptor> GetPages() => [];

    public IReadOnlyList<ToolDescriptor> GetTools() => [new("consumer_read", Info.Id, DangerLevel.None, ToolMode.Allow)];
}

public sealed class ConsumerTools(INotes? notes = null)
{
    [McpServerTool(Name = "consumer_read")]
    public string Read(string id) => notes is null ? "no notes" : notes.Read(id);
}
