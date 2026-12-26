using System.Text;
using AiDevHelpers.Plugins.Manifest;
using Xunit;

namespace AiDevHelpers.Plugins.Abstractions.Tests;

public class ManifestContractTests
{
    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private static ManifestResult Read(string extraAssembly = "", string tail = "", int schema = 2)
    {
        var xml = $"""
            <Plugin xmlns="urn:aidevhelpers:plugin:1" SchemaVersion="{schema}" Id="acme.files" Name="Files" DisplayNameKey="Plugin_Name"
                    Version="1.0.0" ApiVersion="1" Type="Other" IsIdeBased="false">
              <SupportedIdes />
              <Assemblies>
                <Common File="A.Common.dll" Sha256="{Hash}" />
                <Core File="A.Core.dll" Sha256="{Hash}" />
                {extraAssembly}
              </Assemblies>
              <Tools />
              <DataEntries />
              {tail}
            </Plugin>
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        return PluginManifestReader.Read(stream);
    }

    private static readonly string Contract = $"""<Contract File="A.Contracts.dll" Sha256="{Hash}" />""";

    private const string Provides = """<Provides><Contract Id="acme.notes" Version="1.2" Assembly="A.Contracts.dll" /></Provides>""";

    [Fact]
    public void ProvidesAndRequiresAreRead()
    {
        var result = Read(Contract, Provides + """<Requires><Contract Id="acme.search" Range="1.1" Optional="true" MaxLevel="High" /></Requires>""");

        var manifest = Assert.IsType<PluginManifest>(result.Manifest);
        var provided = Assert.Single(manifest.Provides);
        Assert.Equal(("acme.notes", new Version(1, 2), "A.Contracts.dll"), (provided.Id, provided.Version, provided.Assembly));
        var required = Assert.Single(manifest.Requires);
        Assert.Equal(("acme.search", new Version(1, 1), true, (DangerLevel?)DangerLevel.High), (required.Id, required.Range, required.Optional, required.MaxLevel));
        Assert.Equal("A.Contracts.dll", Assert.Single(manifest.ContractAssemblies).File);
    }

    [Fact]
    public void AnOlderManifestHasNoContracts()
    {
        var manifest = Assert.IsType<PluginManifest>(Read(schema: 1).Manifest);

        Assert.Empty(manifest.Provides);
        Assert.Empty(manifest.Requires);
    }

    [Theory]
    [InlineData("""<Requires><Contract Id="acme.notes" Range="1.0" /><Contract Id="acme.notes" Range="1.1" /></Requires>""", "PLG115")]
    [InlineData("""<Provides><Contract Id="acme.notes" Version="1.0" Assembly="A.Contracts.dll" /></Provides><Requires><Contract Id="acme.notes" Range="1.0" /></Requires>""", "PLG116")]
    [InlineData("""<Provides><Contract Id="acme.notes" Version="1.0" Assembly="Other.dll" /></Provides>""", "PLG117")]
    [InlineData("""<Requires><Contract Id="acme.notes" Range="1" /></Requires>""", "PLG101")]
    [InlineData("""<Requires><Contract Id="acme.notes" Range="1.0" MaxLevel="None" /></Requires>""", "PLG101")]
    public void ABadDeclarationIsRefused(string tail, string code)
    {
        var result = Read(Contract, tail);

        Assert.Null(result.Manifest);
        Assert.Contains(result.Errors, error => error.Code == code);
    }

    [Fact]
    public void ContractsNeedSchemaVersion2() =>
        Assert.Contains(Read(Contract, Provides, schema: 1).Errors, error => error.Code == "PLG114");

    [Fact]
    public void ANewerSchemaVersionIsNamedBeforeTheSchemaIsChecked() =>
        Assert.Contains(Read(tail: "<SomethingNew />", schema: 3).Errors, error => error.Code == "PLG102");
}
