using System.Reflection;
using System.Security.Cryptography;
using AiDevHelpers.Plugins.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AiDevHelpers.Plugins.Sdk.Tests;

public sealed class SdkTests : IDisposable
{
    private readonly string scratch = Path.Combine(Path.GetTempPath(), "sdk-" + Guid.NewGuid().ToString("N"));

    private static string Stage => typeof(SdkTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "AuthoredStage").Value!;

    public void Dispose()
    {
        if (Directory.Exists(scratch))
        {
            Directory.Delete(scratch, recursive: true);
        }
    }

    [Fact]
    public void TheStagedPluginOfEveryAttributeIsDiscoveredVerifiedAndLoaded()
    {
        var found = PluginDiscovery.Discover([new PluginRoot(Path.GetDirectoryName(Stage)!, PluginSource.BuiltIn)], safeMode: false);
        Assert.Empty(found.Skipped.Select(s => s.Message));
        var verified = PluginVerifier.Verify(Assert.Single(found.Plugins));
        Assert.Null(verified.Skipped?.Message);

        // Loading compares the code's tools, pages and policy items with plugin.xml, and the SDK's tool names with both.
        var result = PluginActivator.Load(verified.Plugin!, new PluginLoadOptions(scratch, NullLoggerFactory.Instance));
        Assert.Null(result.Skipped?.Message);
        using var loaded = result.Plugin!;
        Assert.Equal(["authored_delete", "echo", "list_http_items2_go"], loaded.Tools.Select(t => t.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TheManifestCarriesEveryAttributeAndTheFilesHashes()
    {
        var manifest = PluginDiscovery.Discover([new PluginRoot(Path.GetDirectoryName(Stage)!, PluginSource.BuiltIn)], safeMode: false).Plugins.Single().Manifest;

        Assert.Equal(("acme.authored", "Authored", "2.3.4"), (manifest.Id, manifest.Name, manifest.Version.ToString()));
        Assert.Equal(["vs2026"], manifest.SupportedIdes);
        Assert.Equal("Fixture.Consumer.dll", manifest.IdeAssemblies["vs2026"].File);
        Assert.Equal("Fixture.Common.dll", manifest.Common.File);
        Assert.Equal("Fixture.Authored.dll", manifest.Core.File);
        Assert.Equal(["Fixture.Contracts.dll"], manifest.ContractAssemblies.Select(a => a.File));
        Assert.Equal(["Microsoft.Extensions.FixtureExtra.dll"], manifest.Libraries.Select(a => a.File));
        Assert.Equal("notes", Assert.Single(manifest.DataEntries).Name);
        Assert.Equal("fixture.notes", Assert.Single(manifest.Provides).Id);
        Assert.Equal("acme.other", Assert.Single(manifest.Requires).Id);
        Assert.Single(manifest.Capabilities);
        var mode = manifest.Settings.Single(s => s.Key == "mode");
        Assert.Equal(("fast", "How & when.", 2, 2), (mode.Default, mode.Description, mode.Order, mode.Choices.Count));
        Assert.Equal("Tray, Cli", mode.Surfaces.ToString());
        var count = manifest.Settings.Single(s => s.Key == "count");
        Assert.Equal((1d, 5.5, true, false, "mode"), (count.Min, count.Max, count.Advanced, count.Reloadable, count.VisibleWhen!.Key));
        Assert.Equal(DangerLevel.High, manifest.Settings.Single(s => s.Key == "run").Actions.Single().Danger);
        Assert.Equal(["mode", "count", "run"], manifest.Pages.Single().Sections.Single().Settings);
        Assert.Equal(["authored_delete"], manifest.PolicyItems.Single().Tools);
        foreach (var file in manifest.ContractAssemblies.Concat(manifest.Libraries).Append(manifest.Common).Append(manifest.Core))
        {
            Assert.Equal(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(Stage, file.File)))), file.Sha256, ignoreCase: true);
        }

        Assert.False(File.Exists(Path.Combine(Stage, "AiDevHelpers.Plugins.Abstractions.dll")));
        Assert.True(File.Exists(Path.Combine(Stage, "README.md")));
    }

    [Fact]
    public void ThePackageHoldsExactlyTheStagedFiles()
    {
        // ...\obj\<configuration>\net10.0\plugin\Authored -> ...\obj\<configuration>\package
        var zip = Path.GetFullPath(Path.Combine(Stage, "..", "..", "..", "package", "Authored-2.3.4.zip"));
        using var archive = System.IO.Compression.ZipFile.OpenRead(zip);

        Assert.Equal(
            Directory.GetFiles(Stage, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(Stage, f).Replace('\\', '/')).Order(StringComparer.Ordinal),
            archive.Entries.Select(e => e.FullName.Replace('\\', '/')).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("PLG310", "[McpPlugin(\"a.b\", \"B\", \"d\")] public class P { }")]
    [InlineData("PLG311", "[McpPlugin(\"a.b\", \"B\", \"d\")] public partial class P { public int Info => 0; }")]
    [InlineData("PLG312", "[McpPlugin(\"a.b\", \"B\", \"d\")] public partial class P { } [McpServerToolType] public class T { [McpServerTool] public void Unmarked() { } }")]
    [InlineData("PLG312", "[McpPlugin(\"a.b\", \"B\", \"d\")] public partial class P { } [McpServerToolType] public class T { [McpServerTool, SafeTool, DangerousTool] public void Both() { } }")]
    [InlineData("PLG313", "[McpPlugin(\"a.b\", \"B\", \"d\")] public partial class P { } [McpServerToolType, ToolCategory(\"other\")] public class T { [McpServerTool, SafeTool] public void Run() { } }")]
    [InlineData("PLG314", "[McpPlugin(\"a.b\", \"B\", \"d\")] public partial class P { } [McpPlugin(\"a.c\", \"C\", \"d\")] public partial class Q { }")]
    [InlineData("PLG315", "[McpPlugin(\"a.b\", \"B\", \"d\")] public partial class P { } [McpServerToolType] public class T { [McpServerTool, DangerousTool(DangerLevel.None)] public void Run() { } }")]
    [InlineData("PLG317", "[McpPlugin(\"a.b\", \"B\", \"d\"), SettingChoice(\"none\", \"v\", \"t\")] public partial class P { }")]
    [InlineData("PLG317", "[McpPlugin(\"a.b\", \"B\", \"d\"), SettingsSection(\"none\", \"s\", \"t\")] public partial class P { }")]
    public void AMistakeInTheAttributesFailsTheBuild(string code, string source)
    {
        var (diagnostics, _) = Run(source);
        Assert.Contains(diagnostics, d => d.Id == code && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void AProjectWithoutAPluginClassGetsNothing()
    {
        var (diagnostics, generated) = Run("public class P { }");
        Assert.Empty(diagnostics);
        Assert.Equal(0, generated);
    }

    private static (IReadOnlyList<Diagnostic> Diagnostics, int Generated) Run(string source)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Select(p => MetadataReference.CreateFromFile(p));
        var compilation = CSharpCompilation.Create(
            "P",
            [CSharpSyntaxTree.ParseText("using AiDevHelpers.Plugins; using ModelContextProtocol.Server; " + source)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var result = CSharpGeneratorDriver.Create(new PluginGenerator()).RunGenerators(compilation).GetRunResult();
        return (result.Diagnostics, result.GeneratedTrees.Length);
    }
}