using System.Text;
using AiDevHelpers.Plugins.Manifest;
using Xunit;

namespace AiDevHelpers.Plugins.Tests;

public class ManifestTests
{
    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private static string Xml(
        string schema = "1",
        string type = "FileEditor",
        string ideBased = "false",
        string ides = "",
        string ideAssemblies = "",
        string dataEntries = "<Entry Name=\"cache\" Kind=\"Cache\" Rebuild=\"CreateEmpty\" />",
        string extra = "")
        => $"""
            <Plugin xmlns="urn:aidevhelpers:plugin:1" SchemaVersion="{schema}" Id="acme.fileedit" Name="FileEdit" DisplayNameKey="Plugin_FileEdit_Name"
                    Version="1.2.3" ApiVersion="1" Type="{type}" IsIdeBased="{ideBased}" FallbackBehavior="Standalone" {extra}>
              <SupportedIdes>{ides}</SupportedIdes>
              <Assemblies>
                <Common File="FileEdit.Common.dll" Sha256="{Hash}" />
                <Core File="FileEdit.Core.dll" Sha256="{Hash}" />
                {ideAssemblies}
              </Assemblies>
              <Tools><Tool Name="file_edit" /><Tool Name="file_read" /></Tools>
              <DataEntries>{dataEntries}</DataEntries>
            </Plugin>
            """;

    private static ManifestResult Read(string xml) => PluginManifestReader.Read(new MemoryStream(Encoding.UTF8.GetBytes(xml)));

    [Fact]
    public void AValidManifestParsesEveryField()
    {
        var result = Read(Xml());

        Assert.True(result.IsValid, string.Join("; ", result.Errors.Select(e => e.Message)));
        var m = result.Manifest!;
        Assert.Equal("acme.fileedit", m.Id);
        Assert.Equal("FileEdit", m.Name);
        Assert.Equal("Plugin_FileEdit_Name", m.DisplayNameKey);
        Assert.Equal(new Version(1, 2, 3), m.Version);
        Assert.Equal(1, m.ApiVersion);
        Assert.Equal(PluginType.FileEditor, m.Type);
        Assert.False(m.IsIdeBased);
        Assert.Equal(IdeFallback.Standalone, m.FallbackBehavior);
        Assert.Equal("FileEdit.Core.dll", m.Core.File);
        Assert.Equal(Hash, m.Common.Sha256);
        Assert.Equal(["file_edit", "file_read"], m.Tools);
        var entry = Assert.Single(m.DataEntries);
        Assert.Equal(("cache", DataEntryKind.Cache, DataRebuild.CreateEmpty), (entry.Name, entry.Kind, entry.Rebuild));
    }

    [Fact]
    public void ABrokenFileIsReportedNotThrown()
    {
        var result = Read("<Plugin");
        Assert.False(result.IsValid);
        Assert.Equal("PLG100", result.Errors[0].Code);
    }

    [Fact]
    public void ASchemaViolationIsReported()
    {
        var result = Read(Xml().Replace("Version=\"1.2.3\"", "", StringComparison.Ordinal));
        Assert.False(result.IsValid);
        Assert.Equal("PLG101", result.Errors[0].Code);
    }

    [Fact]
    public void ABadHashIsASchemaViolation()
    {
        var result = Read(Xml().Replace(Hash, "xyz", StringComparison.Ordinal));
        Assert.Equal("PLG101", result.Errors[0].Code);
    }

    [Fact]
    public void ANewerSchemaVersionIsRefused()
    {
        var result = Read(Xml(schema: "3"));
        Assert.Contains(result.Errors, e => e.Code == "PLG102");
    }

    [Fact]
    public void AnUnknownTypeBecomesUnknown()
    {
        var result = Read(Xml(type: "SomethingNew"));
        Assert.True(result.IsValid);
        Assert.Equal(PluginType.Unknown, result.Manifest!.Type);
    }

    [Fact]
    public void ANonIdePluginListsNoIdes()
    {
        var result = Read(Xml(ides: "<Ide>VisualStudio</Ide>"));
        Assert.Contains(result.Errors, e => e.Code == "PLG110");
    }

    [Fact]
    public void AnIdePluginListsAtLeastOneIde()
    {
        var result = Read(Xml(ideBased: "true"));
        Assert.Contains(result.Errors, e => e.Code == "PLG110");
    }

    [Fact]
    public void AnIdePluginShipsOneAssemblyPerListedIde()
    {
        var missing = Read(Xml(ideBased: "true", ides: "<Ide>VisualStudio</Ide><Ide>VsCode</Ide>", ideAssemblies: $"<IdeAssembly Ide=\"VisualStudio\" File=\"FileEdit.VisualStudio.dll\" Sha256=\"{Hash}\" />"));
        Assert.Contains(missing.Errors, e => e.Code == "PLG111" && e.Message.Contains("VsCode", StringComparison.Ordinal));

        var complete = Read(Xml(
            ideBased: "true",
            ides: "<Ide>VisualStudio</Ide>",
            ideAssemblies: $"<IdeAssembly Ide=\"VisualStudio\" File=\"FileEdit.VisualStudio.dll\" Sha256=\"{Hash}\" />"));
        Assert.True(complete.IsValid, string.Join("; ", complete.Errors.Select(e => e.Message)));
        Assert.Equal("FileEdit.VisualStudio.dll", complete.Manifest!.IdeAssemblies["VisualStudio"].File);
    }

    [Fact]
    public void DuplicateDataEntryNamesAreRefused()
    {
        var entry = "<Entry Name=\"cache\" Kind=\"Cache\" Rebuild=\"CreateEmpty\" />";
        var result = Read(Xml(dataEntries: entry + entry));
        Assert.Contains(result.Errors, e => e.Code == "PLG113");
    }

    [Fact]
    public void ADataEntryNameCannotLeaveTheFolder()
    {
        var result = Read(Xml(dataEntries: "<Entry Name=\"..\\evil\" Kind=\"Cache\" Rebuild=\"CreateEmpty\" />"));
        Assert.Equal("PLG101", result.Errors[0].Code);
    }

    [Fact]
    public void ADisplayNameKeyIsAKeyNotText()
    {
        var result = Read(Xml().Replace("Plugin_FileEdit_Name", "A friendly name", StringComparison.Ordinal));
        Assert.Equal("PLG101", result.Errors[0].Code);
    }

    [Fact]
    public void AnExternalEntityIsNotResolved()
    {
        var xml = "<?xml version=\"1.0\"?><!DOCTYPE Plugin [<!ENTITY x SYSTEM \"file:///c:/windows/win.ini\">]>" + Xml();
        var result = Read(xml);
        Assert.False(result.IsValid);
        Assert.Equal("PLG100", result.Errors[0].Code);
    }

    [Fact]
    public void EnumNumbersAreFixed()
    {
        Assert.Equal(0, (int)PluginType.Unknown);
        Assert.Equal(1, (int)PluginType.Other);
        Assert.Equal(2, (int)PluginType.FileEditor);
        Assert.Equal(0, (int)IdeFallback.Standalone);
        Assert.Equal(1, (int)IdeFallback.NotSupported);
        Assert.Equal(0, (int)DataEntryKind.Temp);
        Assert.Equal(3, (int)DataEntryKind.Key);
        Assert.Equal(0, (int)DataRebuild.CreateEmpty);
        Assert.Equal(3, (int)DataRebuild.AskUser);
        Assert.Equal(2, PluginManifestReader.SupportedSchemaVersion);
    }
}
