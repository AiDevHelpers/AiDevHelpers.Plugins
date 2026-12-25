using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AiDevHelpers.Plugins.Loader.Tests;

public sealed class PluginActivatorTests : IDisposable
{
    private readonly string temp = Path.Combine(AppContext.BaseDirectory, "activate-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(temp))
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private VerifiedPlugin Make(string id = "acme.fixture", string tools = "<Tool Name=\"fixture_echo\" />", bool ideBased = false, string fallback = "Standalone", bool extraLibrary = false)
    {
        var folder = Path.Combine(temp, "plugins", "Fixture");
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
        var library = extraLibrary
            ? $"<Library File=\"Microsoft.Extensions.FixtureExtra.dll\" Sha256=\"{Copy("Microsoft.Extensions.FixtureExtra.dll")}\" />"
            : string.Empty;
        var ides = ideBased ? "<Ide>VsCode</Ide>" : string.Empty;
        var ideAssembly = ideBased ? $"<IdeAssembly Ide=\"VsCode\" File=\"Fixture.Common.dll\" Sha256=\"{common}\" />" : string.Empty;
        File.WriteAllText(Path.Combine(folder, "plugin.xml"), $"""
            <Plugin xmlns="urn:aidevhelpers:plugin:1" SchemaVersion="1" Id="{id}" Name="Fixture" DisplayNameKey="Plugin_Name"
                    Version="1.0.0" ApiVersion="1" Type="Other" IsIdeBased="{(ideBased ? "true" : "false")}" FallbackBehavior="{fallback}">
              <SupportedIdes>{ides}</SupportedIdes>
              <Assemblies>
                <Common File="Fixture.Common.dll" Sha256="{common}" />
                <Core File="Fixture.Core.dll" Sha256="{core}" />
                {ideAssembly}
                {library}
              </Assemblies>
              <Tools>{tools}</Tools>
              <DataEntries><Entry Name="cache" Kind="Cache" Rebuild="CreateEmpty" /></DataEntries>
            </Plugin>
            """);
        var discovered = Assert.Single(PluginDiscovery.Discover([new PluginRoot(Path.Combine(temp, "plugins"), PluginSource.BuiltIn)], safeMode: false).Plugins);
        return PluginVerifier.Verify(discovered).Plugin!;
    }

    private PluginLoadOptions Options(string behavior = "", Func<string, bool>? taken = null, TimeSpan? budget = null)
        => new(
            Path.Combine(temp, "data"),
            _ => new ConfigurationBuilder().AddInMemoryCollection([new("behavior", behavior)]).Build(),
            NullLoggerFactory.Instance)
        {
            IsToolNameTaken = taken ?? (_ => false),
            SetupBudget = budget ?? TimeSpan.FromSeconds(1),
        };

    private static SkipReason Refused(LoadResult result)
    {
        Assert.Null(result.Plugin);
        return result.Skipped!.Reason;
    }

    [Fact]
    public void LoadsAPluginIntoItsOwnContextFromTheVerifiedBytes()
    {
        var result = PluginActivator.Load(Make(), Options());

        Assert.Null(result.Skipped);
        using var plugin = result.Plugin!;
        Assert.Equal("acme.fixture", plugin.Info.Id);
        Assert.Equal(["fixture_echo"], plugin.Tools.Select(t => t.Name));
        Assert.Equal("Fixture.Core.FixtureTools", Assert.Single(plugin.ToolTypes).FullName);
        Assert.NotEqual(System.Runtime.Loader.AssemblyLoadContext.Default, System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(plugin.ToolTypes[0].Assembly));
        Assert.Empty(plugin.ToolTypes[0].Assembly.Location);
        Assert.False(plugin.IsSlow);
    }

    [Fact]
    public void ThePluginsServicesLiveInItsOwnProvider()
    {
        using var plugin = PluginActivator.Load(Make(), Options()).Plugin!;

        var contract = plugin.ToolTypes[0].Assembly.GetReferencedAssemblies().Single(a => a.Name == "Fixture.Common");
        var echo = System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(plugin.ToolTypes[0].Assembly)!.LoadFromAssemblyName(contract).GetType("Fixture.Common.IEcho")!;
        Assert.NotNull(plugin.Services.GetService(echo));
    }

    [Fact]
    public void CreatesTheDeclaredDataFolders()
    {
        using var plugin = PluginActivator.Load(Make(), Options()).Plugin!;

        Assert.True(Directory.Exists(Path.Combine(temp, "data", "Fixture", "cache")));
    }

    [Fact]
    public void AThrowingSetupIsSkippedNotThrown()
        => Assert.Equal(SkipReason.SetupFailed, Refused(PluginActivator.Load(Make(), Options("throw"))));

    [Fact]
    public void ASlowSetupStillLoadsButIsMarked()
    {
        using var plugin = PluginActivator.Load(Make(), Options("slow", budget: TimeSpan.FromMilliseconds(50))).Plugin!;

        Assert.True(plugin.IsSlow);
    }

    [Fact]
    public void ARegisteredToolTheManifestDoesNotListIsAMismatch()
        => Assert.Equal(SkipReason.ToolMismatch, Refused(PluginActivator.Load(Make(), Options("extra"))));

    [Fact]
    public void AListedToolThatIsNotRegisteredIsAMismatch()
        => Assert.Equal(SkipReason.ToolMismatch, Refused(PluginActivator.Load(Make(tools: "<Tool Name=\"fixture_echo\" /><Tool Name=\"fixture_gone\" />"), Options())));

    [Fact]
    public void ADescriptorOutsideThePluginsCategoryIsRefused()
        => Assert.Equal(SkipReason.ToolMismatch, Refused(PluginActivator.Load(Make(), Options("category"))));

    [Fact]
    public void ATakenToolNameIsRefused()
        => Assert.Equal(SkipReason.ToolNameTaken, Refused(PluginActivator.Load(Make(), Options(taken: name => name == "fixture_echo"))));

    [Fact]
    public void TheCodeMustBeThePluginTheManifestNames()
        => Assert.Equal(SkipReason.IdMismatch, Refused(PluginActivator.Load(Make(id: "acme.other"), Options())));

    [Fact]
    public void AnIdePluginFallsBackToStandaloneInAnotherIde()
    {
        using var plugin = PluginActivator.Load(Make(ideBased: true), Options()).Plugin!;
        Assert.Equal("acme.fixture", plugin.Info.Id);
    }

    [Fact]
    public void AnIdePluginWithNoFallbackIsSkippedInAnotherIde()
        => Assert.Equal(SkipReason.IdeNotSupported, Refused(PluginActivator.Load(Make(ideBased: true, fallback: "NotSupported"), Options())));

    [Fact]
    public void APluginsOwnMicrosoftExtensionsLibraryLoadsWhenTheHostLacksIt()
    {
        var result = PluginActivator.Load(Make(extraLibrary: true), Options("extlib"));

        Assert.Null(result.Skipped?.Message);
        result.Plugin!.Dispose();
    }

    [Fact]
    public void ADisposedPluginIsUnloaded()
    {
        var reference = LoadAndDispose();
        for (var i = 0; i < 20 && reference.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(reference.IsAlive);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference LoadAndDispose()
    {
        using var plugin = PluginActivator.Load(Make(), Options()).Plugin!;
        return new WeakReference(System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(plugin.ToolTypes[0].Assembly));
    }
}
