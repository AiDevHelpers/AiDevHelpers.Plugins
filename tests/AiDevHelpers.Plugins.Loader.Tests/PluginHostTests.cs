using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Server;
using Xunit;

namespace AiDevHelpers.Plugins.Loader.Tests;

public sealed class PluginHostTests : IDisposable
{
    private readonly string temp = Path.Combine(AppContext.BaseDirectory, "host-" + Guid.NewGuid().ToString("N"));

    private string Plugins => Path.Combine(temp, "plugins");

    public void Dispose()
    {
        if (Directory.Exists(temp))
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private void AddFixture()
    {
        var folder = Path.Combine(Plugins, "Fixture");
        Directory.CreateDirectory(folder);
        string Copy(string name)
        {
            var target = Path.Combine(folder, name);
            File.Copy(Path.Combine(AppContext.BaseDirectory, "fixtures", name), target, overwrite: true);
            return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(target)));
        }

        var common = Copy("Fixture.Common.dll");
        var core = Copy("Fixture.Core.dll");
        File.WriteAllText(Path.Combine(folder, "README.md"), "# Fixture");
        File.WriteAllText(Path.Combine(folder, "plugin.xml"), $"""
            <Plugin xmlns="urn:aidevhelpers:plugin:1" SchemaVersion="1" Id="acme.fixture" Name="Fixture" DisplayNameKey="Plugin_Name"
                    Version="1.0.0" ApiVersion="1" Type="Other" IsIdeBased="false">
              <SupportedIdes />
              <Assemblies><Common File="Fixture.Common.dll" Sha256="{common}" /><Core File="Fixture.Core.dll" Sha256="{core}" /></Assemblies>
              <Tools><Tool Name="fixture_echo" /></Tools>
              <DataEntries />
            </Plugin>
            """);
    }

    private void Require(string attributes)
    {
        var manifest = Path.Combine(Plugins, "Fixture", "plugin.xml");
        File.WriteAllText(manifest, File.ReadAllText(manifest)
            .Replace("SchemaVersion=\"1\"", "SchemaVersion=\"2\"", StringComparison.Ordinal)
            .Replace("<DataEntries />", $"<DataEntries /><Requires><Contract Id=\"acme.notes\" Range=\"1.0\" {attributes}/></Requires>", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("Optional=\"true\"", true)]
    public void ARequiredContractNobodyProvidesSkipsThePlugin(string attributes, bool loads)
    {
        AddFixture();
        Require(attributes);

        using var report = Load();

        Assert.Equal(loads, report.Loaded.Count == 1);
        Assert.Equal(loads ? [] : [SkipReason.MissingContract], report.Skipped.Select(s => s.Reason));
    }

    private sealed class Trust(Func<DiscoveredPlugin, bool> trusted) : IPluginTrustStore
    {
        public bool IsTrusted(DiscoveredPlugin plugin) => trusted(plugin);
    }

    private sealed class Policy(ToolMode? mode) : IPluginPolicy
    {
        public ToolMode? ModeFor(string pluginId) => mode;
    }

    private PluginLoadReport Load(IPluginTrustStore? trust = null, IPluginPolicy? policy = null, bool safeMode = false, Func<string, bool>? taken = null)
        => PluginHost.LoadAll(
            [new PluginRoot(Plugins, PluginSource.BuiltIn)],
            safeMode,
            trust ?? new Trust(_ => true),
            policy ?? new Policy(ToolMode.Allow),
            new PluginLoadOptions(Path.Combine(temp, "data"), _ => new ConfigurationBuilder().Build(), NullLoggerFactory.Instance)
            {
                IsToolNameTaken = taken ?? (_ => false),
            });

    [Fact]
    public void LoadsATrustedAllowedPlugin()
    {
        AddFixture();

        using var report = Load();

        Assert.Equal("acme.fixture", Assert.Single(report.Loaded).Info.Id);
        Assert.Empty(report.Skipped);
    }

    [Fact]
    public void AnUntrustedPluginIsNotLoaded()
    {
        AddFixture();

        using var report = Load(trust: new Trust(_ => false));

        Assert.Empty(report.Loaded);
        Assert.Equal(SkipReason.NotTrusted, Assert.Single(report.Skipped).Reason);
    }

    [Fact]
    public void TheTrustStoreSeesTheHashOfTheManifestThatWasRead()
    {
        AddFixture();
        var expected = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(Plugins, "Fixture", "plugin.xml"))));
        string? seen = null;

        using var report = Load(trust: new Trust(p =>
        {
            seen = p.ManifestSha256;
            return true;
        }));

        Assert.Equal(expected, seen);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(ToolMode.Deny)]
    public void NoPolicyEntryOrDenyMeansNotLoaded(ToolMode? mode)
    {
        AddFixture();

        using var report = Load(policy: new Policy(mode));

        Assert.Empty(report.Loaded);
        Assert.Equal(SkipReason.DeniedByPolicy, Assert.Single(report.Skipped).Reason);
    }

    [Fact]
    public void SafeModeLoadsNothing()
    {
        AddFixture();

        using var report = Load(safeMode: true);

        Assert.Empty(report.Loaded);
        Assert.Equal(SkipReason.SafeMode, Assert.Single(report.Skipped).Reason);
    }

    [Fact]
    public void ABuiltInToolNameStaysWithTheHost()
    {
        AddFixture();

        using var report = Load(taken: name => name == "fixture_echo");

        Assert.Empty(report.Loaded);
        Assert.Equal(SkipReason.ToolNameTaken, Assert.Single(report.Skipped).Reason);
    }

    [Fact]
    public void AddPluginsRegistersEveryLoadedTool()
    {
        AddFixture();
        using var report = Load();

        var services = new ServiceCollection().AddPlugins(report).BuildServiceProvider();

        Assert.Equal("fixture_echo", Assert.Single(services.GetServices<McpServerTool>()).ProtocolTool.Name);
    }
}
