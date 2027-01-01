using AiDevHelpers.Plugins.Loader;
using AiDevHelpers.Plugins.Manifest;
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

    /// <summary>The fixture manifest, as schema 4, with the given Requires.</summary>
    private static string WithRequires(string requires)
    {
        var path = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N") + ".xml");
        File.WriteAllText(path, File.ReadAllText(Manifest)
            .Replace("SchemaVersion=\"3\"", "SchemaVersion=\"4\"", StringComparison.Ordinal)
            .Replace("Sha256=\"\"", "Sha256=\"" + new string('0', 64) + "\"", StringComparison.Ordinal)
            .Replace("<Settings>", $"<Requires>{requires}</Requires><Settings>", StringComparison.Ordinal));
        return path;
    }

    private static async Task<string> TestHostOutcome(PluginSource source, string manifest, IReadOnlyDictionary<string, Version> offers)
    {
        try
        {
            await using var host = await PluginTestHost.StartInHostAsync(new FixturePlugin(), manifest, new FakeSettings(), source, offers);
            return "Started";
        }
        catch (PluginSetupException exception)
        {
            return exception.Reason.ToString();
        }
    }

    [Theory]
    [InlineData(PluginSource.BuiltIn, "<Contract Id=\"aidevhelpers.elevation\" Range=\"1.0\" />", true, "Started")]
    [InlineData(PluginSource.BuiltIn, "<Contract Id=\"aidevhelpers.elevation\" Range=\"1.0\" />", false, "HostContractNotImplemented")]
    [InlineData(PluginSource.BuiltIn, "<Contract Id=\"aidevhelpers.elevation\" Range=\"2.0\" />", true, "HostContractNotImplemented")]
    [InlineData(PluginSource.BuiltIn, "<Contract Id=\"aidevhelpers.model\" Range=\"1.0\" Optional=\"true\" />", false, "Started")]
    [InlineData(PluginSource.User, "<Contract Id=\"aidevhelpers.elevation\" Range=\"1.0\" />", true, "HostContractNotForUserPlugins")]
    public async Task TheTestHostRefusesWhatTheLoaderRefuses(PluginSource source, string requires, bool offered, string expected)
    {
        var offers = new Dictionary<string, Version>(StringComparer.Ordinal);
        if (offered)
        {
            offers[HostContracts.Elevation] = new Version(1, 0);
        }

        var manifest = WithRequires(requires);
        using var stream = File.OpenRead(manifest);
        var read = PluginManifestReader.Read(stream);

        // The loader's rule, over the same manifest, gives the same answer as the test host.
        var loader = ContractResolver.Resolve([new ContractCandidate(read.Manifest!, source)], new Dictionary<string, string>(), offers)
            .Refused.SingleOrDefault()?.Reason.ToString() ?? "Started";
        Assert.Equal(expected, loader);
        Assert.Equal(expected, await TestHostOutcome(source, manifest, offers));
    }
}
