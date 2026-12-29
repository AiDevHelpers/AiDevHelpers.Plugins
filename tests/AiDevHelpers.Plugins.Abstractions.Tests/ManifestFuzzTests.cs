using System.Text;
using AiDevHelpers.Plugins.Manifest;
using Xunit;

namespace AiDevHelpers.Plugins.Abstractions.Tests;

/// <summary>Damaged manifests must be refused, never thrown. The seed is fixed so a failure repeats.</summary>
public class ManifestFuzzTests
{
    private const string Valid = """
        <Plugin xmlns="urn:aidevhelpers:plugin:1" SchemaVersion="1" Id="acme.files" Name="Files" DisplayNameKey="Plugin_Name"
                Version="1.0.0" ApiVersion="1" Type="Other" IsIdeBased="false">
          <SupportedIdes />
          <Assemblies>
            <Common File="A.Common.dll" Sha256="0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef" />
            <Core File="A.Core.dll" Sha256="0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef" />
          </Assemblies>
          <Tools><Tool Name="files_read" /></Tools>
          <DataEntries />
        </Plugin>
        """;

    private static readonly string[] Pieces = ["<", ">", "\"", "&", "/", "..", "\0", "9999999999999", "-1", "<!DOCTYPE x>", " Id=\"a\""];

    [Fact]
    public void RandomDamageNeverThrows()
    {
        var random = new Random(20261226);
        for (var round = 0; round < 3000; round++)
        {
            var text = new StringBuilder(Valid);
            for (var change = random.Next(1, 4); change > 0; change--)
            {
                var at = random.Next(text.Length);
                if (random.Next(2) == 0)
                {
                    text.Remove(at, Math.Min(random.Next(1, 20), text.Length - at));
                }
                else
                {
                    text.Insert(at, Pieces[random.Next(Pieces.Length)]);
                }
            }

            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text.ToString()));
            var thrown = Record.Exception(() => PluginManifestReader.Read(stream));

            Assert.True(thrown is null, $"round {round}: {thrown}\n{text}");
        }
    }
}
