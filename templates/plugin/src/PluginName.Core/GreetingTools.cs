using System.ComponentModel;
using AiDevHelpers.Plugins;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using PluginName.Common;

namespace PluginName.Core;

/// <summary>The plugin's tools. Every tool says whether it is safe or dangerous.</summary>
[McpServerToolType]
public sealed class GreetingTools(GreetingStore store)
{
    [McpServerTool(Name = "plugin_lower_list")]
    [Description("Lists who was greeted, oldest first.")]
    [SafeTool]
    public string List() => string.Join('\n', store.All());

    [McpServerTool(Name = "plugin_lower_greet")]
    [Description("Greets someone and remembers the name.")]
    [DangerousTool(DangerLevel.Low)]
    public string Greet([Description("Who to greet.")] string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new McpException(Strings.Get("EmptyName"));
        }

        store.Add(name);
        return string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.Get("Greeting"), name);
    }
}
