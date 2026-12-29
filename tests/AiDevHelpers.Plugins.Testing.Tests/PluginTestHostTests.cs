using AiDevHelpers.Plugins.Loader;
using Fixture.Core;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using Xunit;

namespace AiDevHelpers.Plugins.Testing.Tests;

public sealed class PluginTestHostTests
{
    private static readonly string Manifest = Path.Combine(AppContext.BaseDirectory, "plugin.xml");

    private static Task<PluginTestHost> Start(string behavior = "", string? manifest = null)
        => PluginTestHost.StartAsync(new FixturePlugin(), manifest ?? Manifest, new FakeSettings().Set("behavior", behavior));

    private static string Text(CallToolResult result) => Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;

    private static string Changed(string from, string to)
    {
        var path = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N") + ".xml");
        File.WriteAllText(path, File.ReadAllText(Manifest).Replace(from, to, StringComparison.Ordinal));
        return path;
    }

    private static Dictionary<string, object?> Args => new() { ["text"] = "hello" };

    [Fact]
    public async Task ARegisteredToolCanBeCalled()
    {
        await using var host = await Start();

        Assert.Equal("acme.fixture", host.Info.Id);
        Assert.Equal(["fixture_echo"], host.Tools.Select(t => t.Name));
        Assert.Equal("hello", Text(await host.CallToolAsync("fixture_echo", Args)));
    }

    [Fact]
    public async Task AnInstanceToolGetsThePluginsServices()
    {
        await using var host = await Start("instance");

        Assert.Equal("hello", Text(await host.CallToolAsync("fixture_echo", Args)));
    }

    [Theory]
    [InlineData("extra", SkipReason.ToolMismatch)]
    [InlineData("category", SkipReason.ToolMismatch)]
    public async Task TheLoadersRulesApply(string behavior, SkipReason reason)
        => Assert.Equal(reason, (await Assert.ThrowsAsync<PluginSetupException>(() => Start(behavior))).Reason);

    [Fact]
    public async Task AListedToolThatIsNotRegisteredFails()
    {
        var manifest = Changed("<Tool Name=\"fixture_echo\" />", "<Tool Name=\"fixture_echo\" /><Tool Name=\"fixture_gone\" />");

        Assert.Equal(SkipReason.ToolMismatch, (await Assert.ThrowsAsync<PluginSetupException>(() => Start(manifest: manifest))).Reason);
    }

    [Fact]
    public async Task TheManifestMustNameThisPlugin()
        => Assert.Equal(SkipReason.IdMismatch, (await Assert.ThrowsAsync<PluginSetupException>(() => Start(manifest: Changed("acme.fixture", "acme.other")))).Reason);

    [Fact]
    public async Task TheApiVersionMustMatch()
        => Assert.Equal(SkipReason.ApiVersionMismatch, (await Assert.ThrowsAsync<PluginSetupException>(() => Start(manifest: Changed("ApiVersion=\"1\"", "ApiVersion=\"2\"")))).Reason);

    [Fact]
    public async Task AThrowingSetupKeepsTheCause()
    {
        var error = await Assert.ThrowsAsync<PluginSetupException>(() => Start("throw"));

        Assert.Equal(SkipReason.SetupFailed, error.Reason);
        Assert.Equal("boom", error.InnerException!.Message);
    }

    [Fact]
    public async Task LogsAreCaptured()
    {
        await using var host = await Start("log");

        var entry = Assert.Single(host.Logs, l => l.Message == "set up");
        Assert.Equal((LogLevel.Information, "acme.fixture"), (entry.Level, entry.Category));
        Assert.Equal("acme.fixture", entry.Scopes["PluginId"]);
    }

    [Fact]
    public async Task HostedServicesStartAndStopWithTheHost()
    {
        var host = await Start("hosted");

        Assert.True(File.Exists(Path.Combine(host.DataDirectory, "started")));
        await host.DisposeAsync();
    }

    [Fact]
    public async Task DisposingRemovesTheDataFolder()
    {
        var host = await Start();
        var folder = host.DataDirectory;
        Assert.True(Directory.Exists(folder));

        await host.DisposeAsync();

        Assert.False(Directory.Exists(folder));
    }
}
