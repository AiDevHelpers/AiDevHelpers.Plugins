using System.Security.Cryptography;
using Xunit;

namespace AiDevHelpers.Plugins.Loader.Tests;

public sealed class PluginVerifierTests : IDisposable
{
    private readonly string temp = Path.Combine(AppContext.BaseDirectory, "verify-" + Guid.NewGuid().ToString("N"));

    private string Folder => Path.Combine(temp, "Files");

    public void Dispose()
    {
        if (Directory.Exists(temp))
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private DiscoveredPlugin Make(int apiVersion = 1, bool readme = true, bool library = false)
    {
        Directory.CreateDirectory(Folder);
        byte[] common = [1, 2, 3];
        byte[] core = [4, 5, 6];
        byte[] lib = [7, 8];
        File.WriteAllBytes(Path.Combine(Folder, "A.Common.dll"), common);
        File.WriteAllBytes(Path.Combine(Folder, "A.Core.dll"), core);
        var libraryXml = string.Empty;
        if (library)
        {
            File.WriteAllBytes(Path.Combine(Folder, "Dep.dll"), lib);
            libraryXml = $"<Library File=\"Dep.dll\" Sha256=\"{Hash(lib)}\" />";
        }

        if (readme)
        {
            File.WriteAllText(Path.Combine(Folder, "README.md"), "# Files");
        }

        File.WriteAllText(Path.Combine(Folder, "plugin.xml"), $"""
            <Plugin xmlns="urn:aidevhelpers:plugin:1" SchemaVersion="1" Id="acme.files" Name="Files" DisplayNameKey="Plugin_Name"
                    Version="1.0.0" ApiVersion="{apiVersion}" Type="Other" IsIdeBased="false">
              <SupportedIdes />
              <Assemblies>
                <Common File="A.Common.dll" Sha256="{Hash(common)}" />
                <Core File="A.Core.dll" Sha256="{Hash(core)}" />
                {libraryXml}
              </Assemblies>
              <Tools />
              <DataEntries />
            </Plugin>
            """);
        return Assert.Single(PluginDiscovery.Discover([new PluginRoot(temp, PluginSource.BuiltIn)], safeMode: false).Plugins);
    }

    private static SkipReason Refused(DiscoveredPlugin plugin)
    {
        var result = PluginVerifier.Verify(plugin);
        Assert.Null(result.Plugin);
        return result.Skipped!.Reason;
    }

    [Fact]
    public void AnIntactPluginYieldsTheVerifiedBytes()
    {
        var result = PluginVerifier.Verify(Make(library: true));

        Assert.Null(result.Skipped);
        Assert.Equal([4, 5, 6], result.Plugin!.Assemblies["A.Core.dll"].ToArray());
        Assert.Equal(3, result.Plugin.Assemblies.Count);
    }

    [Fact]
    public void TheBytesStayAsVerifiedWhenTheFileChangesLater()
    {
        var verified = PluginVerifier.Verify(Make()).Plugin!;
        File.WriteAllBytes(Path.Combine(Folder, "A.Core.dll"), [9, 9, 9]);

        Assert.Equal([4, 5, 6], verified.Assemblies["A.Core.dll"].ToArray());
    }

    [Fact]
    public void ATamperedAssemblyIsRefused()
    {
        var plugin = Make();
        File.WriteAllBytes(Path.Combine(Folder, "A.Core.dll"), [9]);

        Assert.Equal(SkipReason.HashMismatch, Refused(plugin));
    }

    [Fact]
    public void AMissingAssemblyIsRefused()
    {
        var plugin = Make();
        File.Delete(Path.Combine(Folder, "A.Common.dll"));

        Assert.Equal(SkipReason.MissingFile, Refused(plugin));
    }

    [Theory]
    [InlineData("Evil.dll")]
    [InlineData("sub/Evil.dll")]
    public void AnUnlistedAssemblyIsRefused(string file)
    {
        var plugin = Make();
        var path = Path.Combine(Folder, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, [1]);

        Assert.Equal(SkipReason.UnlistedAssembly, Refused(plugin));
    }

    [Fact]
    public void SatelliteResourceAssembliesAreNotLoadedSoNotRefused()
    {
        var plugin = Make();
        Directory.CreateDirectory(Path.Combine(Folder, "de"));
        File.WriteAllBytes(Path.Combine(Folder, "de", "A.Core.resources.dll"), [1]);

        var result = PluginVerifier.Verify(plugin);

        Assert.DoesNotContain(result.Plugin!.Assemblies.Keys, k => k.Contains("resources", StringComparison.Ordinal));
    }

    [Fact]
    public void AReadmeIsRequired() => Assert.Equal(SkipReason.MissingReadme, Refused(Make(readme: false)));

    [Fact]
    public void AnotherApiVersionIsRefused() => Assert.Equal(SkipReason.ApiVersionMismatch, Refused(Make(apiVersion: 2)));
}
