using System.Reflection;
using AiDevHelpers.Plugins.Testing;
using ModelContextProtocol.Protocol;
using PluginName.Core;

namespace PluginName.Tests;

public sealed class PluginNameTests
{
    private static string Manifest => typeof(PluginNameTests).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "Manifest").Value!;

    private static string Text(CallToolResult result) => string.Concat(result.Content.OfType<TextContentBlock>().Select(c => c.Text));

    private static Dictionary<string, object?> Name(string name) => new() { ["name"] = name };

    [Fact]
    public async Task SomeoneGreetedIsListed()
    {
        await using var host = await PluginTestHost.StartAsync(new PluginNamePlugin(), Manifest);

        await host.CallToolAsync("plugin_lower_greet", Name("Sam"));

        Assert.Contains("Sam", Text(await host.CallToolAsync("plugin_lower_list")));
    }

    [Fact]
    public async Task ADeletedDataFolderIsMadeAgain()
    {
        await using var host = await PluginTestHost.StartAsync(new PluginNamePlugin(), Manifest);
        await host.CallToolAsync("plugin_lower_greet", Name("Sam"));

        Directory.Delete(host.DataDirectory, recursive: true);

        Assert.False((await host.CallToolAsync("plugin_lower_greet", Name("Alex"))).IsError ?? false);
        Assert.Contains("Alex", Text(await host.CallToolAsync("plugin_lower_list")));
    }
}
