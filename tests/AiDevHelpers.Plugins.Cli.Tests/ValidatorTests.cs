using AiDevHelpers.Plugins.Manifest;
using Xunit;

namespace AiDevHelpers.Plugins.Cli.Tests;

public sealed class ValidatorTests
{
    private static PluginManifest Requiring(params string[] contracts)
    {
        var requires = string.Concat(contracts.Select(id => $"""<Contract Id="{id}" Range="1.0" />"""));
        var xml = $"""
            <?xml version="1.0" encoding="utf-8"?>
            <Plugin xmlns="urn:aidevhelpers:plugin:1" SchemaVersion="4" Id="acme.notes" Name="Notes" DisplayNameKey="Plugin_Name"
                    Version="1.0.0" ApiVersion="1" Type="Other" IsIdeBased="false">
              <SupportedIdes />
              <Assemblies><Common File="Notes.Common.dll" Sha256="{new string('0', 64)}" /><Core File="Notes.dll" Sha256="{new string('0', 64)}" /></Assemblies>
              <Tools />
              <DataEntries />
              <Requires>{requires}</Requires>
            </Plugin>
            """;
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml));
        var result = PluginManifestReader.Read(stream);
        return result.Manifest ?? throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Code + " " + e.Message)));
    }

    [Fact]
    public void AHostContractIsNeverAMissingProvider()
        => Assert.Empty(Validator.MissingProviders(Requiring("aidevhelpers.elevation"), new HashSet<string>(StringComparer.Ordinal)));

    [Fact]
    public void AProviderContractStillNeedsAProvider()
        => Assert.Equal(["acme.notes.base"], Validator.MissingProviders(Requiring("acme.notes.base"), new HashSet<string>(StringComparer.Ordinal)));

    [Fact]
    public void AProvidedContractIsNotMissing()
        => Assert.Empty(Validator.MissingProviders(Requiring("acme.notes.base"), new HashSet<string>(["acme.notes.base"], StringComparer.Ordinal)));
}
