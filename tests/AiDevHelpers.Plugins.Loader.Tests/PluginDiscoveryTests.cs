using Xunit;

namespace AiDevHelpers.Plugins.Loader.Tests;

public sealed class PluginDiscoveryTests : IDisposable
{
    private readonly string temp = Path.Combine(AppContext.BaseDirectory, "discovery-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(temp))
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private PluginRoot Root(PluginSource source) => new(Path.Combine(temp, source.ToString()), source);

    private void Add(PluginSource source, string folder, string id, string? name = null, string? xml = null)
    {
        var path = Path.Combine(temp, source.ToString(), folder);
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "plugin.xml"), xml ?? Manifest(id, name ?? folder));
    }

    private static string Manifest(string id, string name)
    {
        const string hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        return $"""
            <Plugin xmlns="urn:aidevhelpers:plugin:1" SchemaVersion="1" Id="{id}" Name="{name}" DisplayNameKey="Plugin_Name"
                    Version="1.0.0" ApiVersion="1" Type="Other" IsIdeBased="false">
              <SupportedIdes />
              <Assemblies><Common File="A.Common.dll" Sha256="{hash}" /><Core File="A.Core.dll" Sha256="{hash}" /></Assemblies>
              <Tools />
              <DataEntries />
            </Plugin>
            """;
    }

    [Fact]
    public void ReadsManifestsWithoutLoadingAnyAssembly()
    {
        Add(PluginSource.BuiltIn, "Files", "acme.files");
        var before = AppDomain.CurrentDomain.GetAssemblies().Length;

        var result = PluginDiscovery.Discover([Root(PluginSource.BuiltIn)], safeMode: false);

        var plugin = Assert.Single(result.Plugins);
        Assert.Equal(("acme.files", PluginSource.BuiltIn), (plugin.Manifest.Id, plugin.Source));
        Assert.Empty(result.Skipped);
        Assert.False(File.Exists(Path.Combine(plugin.Folder, "A.Core.dll")));
        Assert.DoesNotContain(AppDomain.CurrentDomain.GetAssemblies(), a => a.GetName().Name is "A.Core" or "A.Common");
        Assert.True(before > 0);
    }

    [Fact]
    public void AMissingRootIsEmptyNotAnError()
    {
        var result = PluginDiscovery.Discover([Root(PluginSource.User)], safeMode: false);
        Assert.Empty(result.Plugins);
        Assert.Empty(result.Skipped);
    }

    [Fact]
    public void ABadOrMissingManifestIsSkippedAndRecorded()
    {
        Add(PluginSource.User, "Broken", "x.y", xml: "<Plugin");
        Directory.CreateDirectory(Path.Combine(temp, "User", "Empty"));
        Add(PluginSource.User, "Good", "acme.good");

        var result = PluginDiscovery.Discover([Root(PluginSource.User)], safeMode: false);

        Assert.Equal("acme.good", Assert.Single(result.Plugins).Manifest.Id);
        Assert.Contains(result.Skipped, s => s.Folder.EndsWith("Broken", StringComparison.Ordinal) && s.Reason == SkipReason.InvalidManifest && s.Message.Contains("PLG100", StringComparison.Ordinal));
        Assert.Contains(result.Skipped, s => s.Folder.EndsWith("Empty", StringComparison.Ordinal) && s.Reason == SkipReason.MissingManifest);
    }

    [Fact]
    public void TheFolderNameMustMatchTheManifestName()
    {
        Add(PluginSource.User, "Files", "acme.files", name: "Other");

        var result = PluginDiscovery.Discover([Root(PluginSource.User)], safeMode: false);

        Assert.Empty(result.Plugins);
        Assert.Equal(SkipReason.NameMismatch, Assert.Single(result.Skipped).Reason);
    }

    [Fact]
    public void TwoPluginsWithOneIdInOneSourceAreBothSkipped()
    {
        Add(PluginSource.User, "One", "acme.same");
        Add(PluginSource.User, "Two", "acme.same");

        var result = PluginDiscovery.Discover([Root(PluginSource.User)], safeMode: false);

        Assert.Empty(result.Plugins);
        Assert.Equal(2, result.Skipped.Count(s => s.Reason == SkipReason.DuplicateId));
    }

    [Fact]
    public void AVersionThatOverflowsSkipsOnlyThatPlugin()
    {
        Add(PluginSource.User, "Huge", "acme.huge", xml: Manifest("acme.huge", "Huge").Replace("Version=\"1.0.0\"", "Version=\"99999999999.1\"", StringComparison.Ordinal));
        Add(PluginSource.User, "Good", "acme.good");

        var result = PluginDiscovery.Discover([Root(PluginSource.User)], safeMode: false);

        Assert.Equal("acme.good", Assert.Single(result.Plugins).Manifest.Id);
        Assert.Equal(SkipReason.InvalidManifest, Assert.Single(result.Skipped).Reason);
    }

    [Fact]
    public void AUserPluginCannotTakeABuiltInName()
    {
        // The data folder is keyed by name, so a second plugin with that name would read the first one's data.
        Add(PluginSource.BuiltIn, "Files", "acme.files");
        Add(PluginSource.User, "Files", "other.files");

        var result = PluginDiscovery.Discover([Root(PluginSource.User), Root(PluginSource.BuiltIn)], safeMode: false);

        Assert.Equal("acme.files", Assert.Single(result.Plugins).Manifest.Id);
        Assert.Equal(SkipReason.ShadowsBuiltIn, Assert.Single(result.Skipped).Reason);
    }

    [Fact]
    public void AUserPluginCannotShadowABuiltInId()
    {
        Add(PluginSource.User, "Fake", "acme.files");
        Add(PluginSource.BuiltIn, "Files", "acme.files");

        var result = PluginDiscovery.Discover([Root(PluginSource.User), Root(PluginSource.BuiltIn)], safeMode: false);

        Assert.Equal(PluginSource.BuiltIn, Assert.Single(result.Plugins).Source);
        var skipped = Assert.Single(result.Skipped);
        Assert.Equal((PluginSource.User, SkipReason.ShadowsBuiltIn), (skipped.Source, skipped.Reason));
    }

    [Fact]
    public void AUserPluginWinsOverADevFolderWithTheSameId()
    {
        Add(PluginSource.Dev, "Files", "acme.files");
        Add(PluginSource.User, "Files", "acme.files");

        var result = PluginDiscovery.Discover([Root(PluginSource.Dev), Root(PluginSource.User)], safeMode: false);

        Assert.Equal(PluginSource.User, Assert.Single(result.Plugins).Source);
        Assert.Equal(SkipReason.DuplicateId, Assert.Single(result.Skipped).Reason);
    }

    [Fact]
    public void SafeModeDisablesEveryPlugin()
    {
        Add(PluginSource.BuiltIn, "Files", "acme.files");

        var result = PluginDiscovery.Discover([Root(PluginSource.BuiltIn)], safeMode: true);

        Assert.Empty(result.Plugins);
        Assert.Equal(SkipReason.SafeMode, Assert.Single(result.Skipped).Reason);
    }
}
