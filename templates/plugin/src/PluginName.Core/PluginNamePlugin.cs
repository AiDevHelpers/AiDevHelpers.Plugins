using AiDevHelpers.Plugins;
using AiDevHelpers.Plugins.Manifest;
using PluginName.Common;

namespace PluginName.Core;

/// <summary>The entry point. Info, the tool list and plugin.xml come from the attributes.</summary>
//#if (hasIde)
[McpPlugin("PLUGIN_ID_PREFIX.plugin_lower", "PluginName", "Greets and remembers who was greeted.", IsIdeBased = true, SupportedIdes = ["PLUGIN_IDE"], FallbackBehavior = IdeFallback.Standalone)]
//#else
[McpPlugin("PLUGIN_ID_PREFIX.plugin_lower", "PluginName", "Greets and remembers who was greeted.")]
//#endif
[PluginData("greetings", DataEntryKind.State, DataRebuild.CreateEmpty)]
public sealed partial class PluginNamePlugin
{
    public void Setup(IPluginContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var folder = context.DataDirectory;
        context.AddSingleton(_ => new GreetingStore(folder));
        context.AddToolType(typeof(GreetingTools));
    }
}
