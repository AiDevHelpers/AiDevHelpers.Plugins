using System.Text;
using AiDevHelpers.Plugins.Manifest;
using Xunit;

namespace AiDevHelpers.Plugins.Abstractions.Tests;

public sealed class ManifestSchema4Tests
{
    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    /// <summary>Builds a plugin.xml. Extra root attributes and tool attributes are optional.</summary>
    internal static ManifestResult Read(int schema = 4, string rootAttributes = "", string toolAttributes = "", string requires = "")
    {
        var tools = toolAttributes.Length == 0 ? "" : $"<Tool Name=\"do_it\" {toolAttributes} />";
        var requiresElement = requires.Length == 0 ? "" : $"<Requires>{requires}</Requires>";
        var xml = $"""
            <Plugin xmlns="urn:aidevhelpers:plugin:1" SchemaVersion="{schema}" Id="acme.files" Name="Files" DisplayNameKey="Plugin_Name"
                    Version="1.0.0" ApiVersion="1" Type="Other" IsIdeBased="false" {rootAttributes}>
              <SupportedIdes />
              <Assemblies>
                <Common File="A.Common.dll" Sha256="{Hash}" />
                <Core File="A.Core.dll" Sha256="{Hash}" />
              </Assemblies>
              <Tools>{tools}</Tools>
              <DataEntries />
              {requiresElement}
            </Plugin>
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        return PluginManifestReader.Read(stream);
    }

    private static string[] Codes(ManifestResult result) => result.Errors.Select(e => e.Code).ToArray();

    private const string HostRequire = """<Contract Id="aidevhelpers.elevation" Range="1.0" />""";

    [Fact]
    public void SchemaFourMinimalManifestLoadsWithDefaults()
    {
        var result = Read();

        Assert.True(result.IsValid, string.Join("; ", result.Errors.Select(e => e.Code + " " + e.Message)));
        var manifest = Assert.IsType<PluginManifest>(result.Manifest);
        Assert.Null(manifest.Replaces);
        Assert.Null(manifest.ModelCapability);
    }

    [Fact]
    public void SchemaFiveIsRefused()
    {
        Assert.Equal(["PLG102"], Codes(Read(schema: 5)));
    }

    // Each schema 4 field is refused under schema 3 with its own code, and the same field is accepted under schema 4.
    [Fact]
    public void TimeLimitIsRefusedUnderSchemaThreeAndAcceptedUnderFour()
    {
        Assert.Equal(["PLG123"], Codes(Read(schema: 3, toolAttributes: "TimeLimitSeconds=\"300\"")));
        var result = Read(schema: 4, toolAttributes: "TimeLimitSeconds=\"300\"");
        Assert.True(result.IsValid);
        Assert.Equal(300, Assert.IsType<PluginManifest>(result.Manifest).ToolDetails[0].TimeLimitSeconds);
    }

    [Fact]
    public void ReplacesIsRefusedUnderSchemaThreeAndAcceptedUnderFour()
    {
        Assert.Equal(["PLG123"], Codes(Read(schema: 3, rootAttributes: "Replaces=\"acme.containers\"")));
        var result = Read(schema: 4, rootAttributes: "Replaces=\"acme.containers\"");
        Assert.True(result.IsValid);
        Assert.Equal("acme.containers", Assert.IsType<PluginManifest>(result.Manifest).Replaces);
    }

    [Fact]
    public void ModelCapabilityIsRefusedUnderSchemaThreeAndAcceptedUnderFour()
    {
        Assert.Equal(["PLG123"], Codes(Read(schema: 3, rootAttributes: "ModelCapability=\"Completion\"")));
        var result = Read(schema: 4, rootAttributes: "ModelCapability=\"Completion\"");
        Assert.True(result.IsValid);
        Assert.Equal(ModelCapability.Completion, Assert.IsType<PluginManifest>(result.Manifest).ModelCapability);
    }

    [Fact]
    public void RequiringAHostContractIsRefusedUnderSchemaThreeAndAcceptedUnderFour()
    {
        Assert.Equal(["PLG123"], Codes(Read(schema: 3, requires: HostRequire)));
        Assert.True(Read(schema: 4, requires: HostRequire).IsValid);
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("120", 120)]
    [InlineData("1800", 1800)]
    public void TimeLimitWithinRangeIsKept(string value, int expected)
    {
        var result = Read(toolAttributes: $"TimeLimitSeconds=\"{value}\"");
        Assert.True(result.IsValid);
        Assert.Equal(expected, Assert.IsType<PluginManifest>(result.Manifest).ToolDetails[0].TimeLimitSeconds);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("1801")]
    [InlineData("99999999999999999999")]
    [InlineData("1.5")]
    [InlineData("abc")]
    [InlineData("")]
    public void TimeLimitOutsideRangeOrNotAnIntegerIsRefused(string value)
    {
        Assert.Equal(["PLG121"], Codes(Read(toolAttributes: $"TimeLimitSeconds=\"{value}\"")));
    }

    [Fact]
    public void ToolWithoutTimeLimitGetsTheTwoMinuteDefault()
    {
        var manifest = Assert.IsType<PluginManifest>(Read(toolAttributes: "Category=\"acme.files\"").Manifest);
        Assert.Equal(120, manifest.ToolDetails[0].TimeLimitSeconds);
    }

    [Theory]
    [InlineData("Completion")]
    [InlineData("None")]
    public void KnownModelCapabilityIsKept(string value)
    {
        var result = Read(rootAttributes: $"ModelCapability=\"{value}\"");
        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("Bogus")]
    [InlineData("completion")]
    [InlineData("")]
    public void UnknownModelCapabilityIsRefused(string value)
    {
        Assert.Equal(["PLG124"], Codes(Read(rootAttributes: $"ModelCapability=\"{value}\"")));
    }

    [Theory]
    [InlineData("aidevhelpers.elevation")]
    [InlineData("aidevhelpers.model")]
    public void PlugInProvidingAReservedHostContractIsRefused(string id)
    {
        var provided = ProvidesXml($"""<Contract Id="{id}" Version="1.0" Assembly="A.Common.dll" />""");
        Assert.Equal(["PLG122"], Codes(provided));
    }

    [Fact]
    public void UppercaseContractIdIsRefusedBySchemaBeforeTheReservedCheck()
    {
        // Ids are lowercase in the schema, so a case variant never reaches the reserved check.
        Assert.Equal(["PLG101"], Codes(ProvidesXml("""<Contract Id="AIDEVHELPERS.Elevation" Version="1.0" Assembly="A.Common.dll" />""")));
    }

    [Fact]
    public void PlugInProvidingANonReservedContractIsAccepted()
    {
        Assert.True(ProvidesXml("""<Contract Id="acme.files" Version="1.0" Assembly="A.Common.dll" />""").IsValid);
    }

    [Theory]
    [InlineData("aidevhelpers.notes")]
    [InlineData("aidevhelpers.future-contract")]
    public void AnOrdinaryContractInTheAidevhelpersNamespaceIsAccepted(string id)
    {
        // Only registered host ids are reserved; the namespace alone is not.
        Assert.True(ProvidesXml($"""<Contract Id="{id}" Version="1.0" Assembly="A.Common.dll" />""").IsValid);
    }

    [Fact]
    public void BuiltInOriginIsNotDecidedByTheManifest()
    {
        // Origin comes from the loader's built-in root (unit 1, loader tests). A manifest cannot claim it.
        Assert.Equal(["PLG101"], Codes(Read(rootAttributes: "BuiltIn=\"true\"")));
    }

    [Fact]
    public void UnknownAttributeIsRefusedByTheSchema()
    {
        // A misspelled property must fail, not be ignored.
        Assert.Equal(["PLG101"], Codes(Read(toolAttributes: "TimeLimitSecond=\"300\"")));
    }

    /// <summary>Reads a plugin that provides one contract, using a schema 4 root.</summary>
    private static ManifestResult ProvidesXml(string contract)
    {
        var xml = $"""
            <Plugin xmlns="urn:aidevhelpers:plugin:1" SchemaVersion="4" Id="acme.files" Name="Files" DisplayNameKey="Plugin_Name"
                    Version="1.0.0" ApiVersion="1" Type="Other" IsIdeBased="false">
              <SupportedIdes />
              <Assemblies>
                <Common File="A.Common.dll" Sha256="{Hash}" />
                <Core File="A.Core.dll" Sha256="{Hash}" />
                <Contract File="A.Common.dll" Sha256="{Hash}" />
              </Assemblies>
              <Tools />
              <DataEntries />
              <Provides>{contract}</Provides>
            </Plugin>
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        return PluginManifestReader.Read(stream);
    }
}

public sealed class HostContractRegistryTests
{
    [Theory]
    [InlineData("aidevhelpers.elevation", true)]
    [InlineData("AIDEVHELPERS.Elevation", true)]
    [InlineData(" aidevhelpers.model ", true)]
    [InlineData("aidevhelpers.elevation/1", false)]
    [InlineData("aidevhelpers.notes", false)]
    [InlineData("aidevhelpers", false)]
    [InlineData("acme.files", false)]
    public void OnlyRegisteredHostIdsAreReserved(string id, bool reserved) =>
        Assert.Equal(reserved, HostContracts.IsReserved(id));
}
