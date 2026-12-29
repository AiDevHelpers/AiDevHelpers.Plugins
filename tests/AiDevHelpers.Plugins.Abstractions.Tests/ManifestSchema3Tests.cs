using System.Text;
using AiDevHelpers.Plugins.Manifest;
using AiDevHelpers.Plugins.Settings;
using Xunit;

namespace AiDevHelpers.Plugins.Abstractions.Tests;

public sealed class ManifestSchema3Tests
{
    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    internal static ManifestResult Read(string tools = "", string tail = "", int schema = 3)
    {
        var xml = $"""
            <Plugin xmlns="urn:aidevhelpers:plugin:1" SchemaVersion="{schema}" Id="acme.files" Name="Files" DisplayNameKey="Plugin_Name"
                    Version="1.0.0" ApiVersion="1" Type="Other" IsIdeBased="false">
              <SupportedIdes />
              <Assemblies>
                <Common File="A.Common.dll" Sha256="{Hash}" />
                <Core File="A.Core.dll" Sha256="{Hash}" />
              </Assemblies>
              <Tools>{tools}</Tools>
              <DataEntries />
              {tail}
            </Plugin>
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        return PluginManifestReader.Read(stream);
    }

    private const string Setting = """<Settings><Setting Key="token" Kind="Secret" Title="Token" Description="A token." /></Settings>""";

    [Fact]
    public void SettingsToolDetailsAndCapabilitiesAreRead()
    {
        var result = Read(
            """<Tool Name="do_it" Category="acme.files" Danger="High" DefaultMode="Request" /><Tool Name="look" />""",
            """
            <Settings>
              <Setting Key="behavior" Kind="Dropdown" Title="Behavior" Description="How it behaves." Default="quiet" Scope="RepoOnly"
                       Group="main" Order="2" Advanced="true" Reloadable="false" Surfaces="Tray Cli" Security="TightenOnly">
                <Choice Value="quiet" Title="Quiet" />
                <Choice Value="loud" Title="Loud" />
                <VisibleWhen Key="token" Value="x" />
              </Setting>
              <Setting Key="token" Kind="Secret" Title="Token" Description="A token.">
                <Action Id="reset" Kind="Invoke" Title="Reset" Description="Clears it." />
              </Setting>
              <Setting Key="count" Kind="Number" Title="Count" Description="How many." Default="3" Min="1" Max="5" />
            </Settings>
            <Capabilities><Capability Name="Process" /><Capability Name="Network" /></Capabilities>
            """);

        var manifest = Assert.IsType<PluginManifest>(result.Manifest);
        Assert.Equal(["do_it", "look"], manifest.Tools);
        var tool = manifest.ToolDetails[0];
        Assert.Equal(("do_it", "acme.files", (DangerLevel?)DangerLevel.High, (ToolMode?)ToolMode.Request), (tool.Name, tool.Category, tool.Danger, tool.DefaultMode));
        Assert.Equal((null, null, null), (manifest.ToolDetails[1].Category, manifest.ToolDetails[1].Danger, manifest.ToolDetails[1].DefaultMode));

        Assert.Equal(["behavior", "token", "count"], manifest.Settings.Select(s => s.Key));
        var behavior = manifest.Settings[0];
        Assert.Equal(("quiet", SettingScopeMode.RepoOnly, "main", 2, true, false), (behavior.Default, behavior.Scope, behavior.Group, behavior.Order, behavior.Advanced, behavior.Reloadable));
        Assert.Equal(SettingSurfaces.Tray | SettingSurfaces.Cli, behavior.Surfaces);
        Assert.Equal(SettingSecurity.TightenOnly, behavior.Security);
        Assert.Equal("loud", behavior.Choices[1].Value);
        Assert.Equal("token", behavior.VisibleWhen!.Key);
        Assert.Equal("reset", Assert.Single(manifest.Settings[1].Actions).Id);
        Assert.Equal(SettingScopeMode.GlobalOnly, manifest.Settings[1].Scope);
        Assert.Equal((1d, 5d), (manifest.Settings[2].Min!.Value, manifest.Settings[2].Max!.Value));
        Assert.Equal([PluginCapability.Process, PluginCapability.Network], manifest.Capabilities);
    }

    [Fact]
    public void AVersion2ManifestStillLoads()
    {
        var manifest = Assert.IsType<PluginManifest>(Read("""<Tool Name="look" />""", schema: 2).Manifest);

        Assert.Empty(manifest.Settings);
        Assert.Empty(manifest.Capabilities);
    }

    [Theory]
    [InlineData("", Setting)]
    [InlineData("", """<Capabilities><Capability Name="Process" /></Capabilities>""")]
    [InlineData("""<Tool Name="look" Danger="Low" />""", "")]
    [InlineData("""<Tool Name="look" DefaultMode="Deny" />""", "")]
    public void Version3ContentDeclaredAs2IsRefused(string tools, string tail)
        => Assert.Contains(Read(tools, tail, schema: 2).Errors, error => error.Code == "PLG118");

    [Theory]
    [InlineData("""<Setting Key="a" Kind="Text" Title="A" Description="A." /><Setting Key="A" Kind="Text" Title="A" Description="A." />""")]
    [InlineData("""<Setting Key="a" Kind="Dropdown" Title="A" Description="A." />""")]
    [InlineData("""<Setting Key="a" Kind="Button" Title="A" Description="A." />""")]
    [InlineData("""<Setting Key="a" Kind="Secret" Title="A" Description="A." Default="hunter2" />""")]
    [InlineData("""<Setting Key="a" Kind="Toggle" Title="A" Description="A." Default="maybe" />""")]
    [InlineData("""<Setting Key="a" Kind="Number" Title="A" Description="A." Default="many" />""")]
    [InlineData("""<Setting Key="a" Kind="Number" Title="A" Description="A." Default="9" Max="5" />""")]
    [InlineData("""<Setting Key="a" Kind="Dropdown" Title="A" Description="A." Default="z"><Choice Value="y" Title="Y" /></Setting>""")]
    [InlineData("""<Setting Key="a" Kind="Text" Title="A" Description="A."><VisibleWhen Key="missing" Value="1" /></Setting>""")]
    [InlineData("""<Setting Key="a" Kind="Text" Title=" " Description="A." />""")]
    [InlineData("""<Setting Key="a" Kind="Text" Title="A" Description="A." Security="TightenOnly" />""")]
    [InlineData("""<Setting Key="LogLevel" Kind="Text" Title="A" Description="A." />""")]
    public void ABadSettingIsRefused(string setting)
    {
        var result = Read(tail: $"<Settings>{setting}</Settings>");

        Assert.Null(result.Manifest);
        Assert.Contains(result.Errors, error => error.Code == "PLG119");
    }

    [Theory]
    [InlineData("""<Capabilities><Capability Name="Everything" /></Capabilities>""")]
    [InlineData("""<Settings><Setting Key="a b" Kind="Text" Title="A" Description="A." /></Settings>""")]
    [InlineData("""<Settings><Setting Key="a" Kind="Holographic" Title="A" Description="A." /></Settings>""")]
    public void AValueOutsideTheSchemaIsRefused(string tail)
        => Assert.Contains(Read(tail: tail).Errors, error => error.Code == "PLG101");
}
