using AiDevHelpers.Plugins.Testing;

namespace PluginName.Smoke;

public static class SmokeTests
{
    [PluginSmokeTest(Allow = ["plugin_lower_greet"])]
    public static async Task GreetsAndLists(ISmokeContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        await context.CallToolAsync("plugin_lower_greet", new Dictionary<string, object?> { ["name"] = "Sam" });
        await context.CallToolAsync("plugin_lower_list");
    }
}
