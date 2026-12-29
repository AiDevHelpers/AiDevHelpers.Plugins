using System.Reflection;
using AiDevHelpers.Plugins.Cli;
using Xunit;

namespace AiDevHelpers.Plugins.Sdk.Tests;

public sealed class ValidateTests : IDisposable
{
    private readonly string scratch = Path.Combine(Path.GetTempPath(), "validate-" + Guid.NewGuid().ToString("N"));

    private static string Stage => typeof(ValidateTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "AuthoredStage").Value!;

    public void Dispose()
    {
        if (Directory.Exists(scratch))
        {
            Directory.Delete(scratch, recursive: true);
        }
    }

    private static Task<Report> Validate(string input, int seconds = 30) =>
        Validator.ValidateAsync(input, [], TimeSpan.FromSeconds(seconds), CancellationToken.None);

    private string Copy(string name = "Authored")
    {
        var target = Path.Combine(scratch, name);
        Directory.CreateDirectory(target);
        foreach (var file in Directory.GetFiles(Stage))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        }

        return target;
    }

    [Fact]
    public async Task ASoundPluginFolderAndItsZipAreOk()
    {
        var report = await Validate(Stage);

        Assert.Equal(string.Empty, string.Join(";", report.Results.Select(r => r.Code + " " + r.Message)));
        Assert.True(report.Ok);
        Assert.True((await Validate(Path.GetFullPath(Path.Combine(Stage, "..", "..", "..", "package", "Authored-2.3.4.zip")))).Ok);
    }

    [Fact]
    public async Task ABrokenFileAWrongNameAndMissingDocumentsAreNamedByCode()
    {
        var altered = Copy();
        await File.AppendAllTextAsync(Path.Combine(altered, "Fixture.Common.dll"), "x");
        Assert.Contains((await Validate(altered)).Results, r => r.Code == "PLG207");

        Assert.Contains((await Validate(Copy("Other"))).Results, r => r.Code == "PLG202");

        Directory.Delete(altered, recursive: true);
        var undocumented = Copy();
        await File.WriteAllTextAsync(Path.Combine(undocumented, "CHANGELOG.md"), "## 12.3.45");
        var report = await Validate(undocumented);
        Assert.Contains(report.Results, r => r.Code == "PLG526");
        Assert.False(report.Ok);

        await File.WriteAllTextAsync(Path.Combine(undocumented, "plugin.xml"), "<Plugin");
        Assert.Contains((await Validate(undocumented)).Results, r => r.Code == "PLG100");
    }

    [Fact]
    public async Task ARequiredContractWithoutAProviderIsNotVerified()
    {
        var folder = Copy();
        var xml = Path.Combine(folder, "plugin.xml");
        var text = await File.ReadAllTextAsync(xml);
        // The fixture requires one contract optionally; make it required.
        await File.WriteAllTextAsync(xml, text.Replace("Optional=\"true\"", "Optional=\"false\"", StringComparison.Ordinal));

        var report = await Validate(folder);

        Assert.Equal("PLG525", string.Join(";", report.Results.Select(r => r.Code)));
        Assert.False(report.Verified);
        Assert.False(report.Ok);
    }

    [Theory]
    [InlineData("", 1, "PLG501", "error")]
    [InlineData("d", 1025, "PLG520", "error")]
    [InlineData("d", 1000, "PLG521", "warning", 20)]
    [InlineData("d", 1000, "PLG521", "error", 40)]
    public void ToolRulesNameTheirLimit(string text, int length, string code, string severity, int count = 1)
    {
        var description = string.Concat(Enumerable.Repeat(text, length));
        var schema = System.Text.Json.JsonSerializer.SerializeToElement(new { type = "object" });
        var tools = Enumerable.Range(0, count)
            .Select(i => new ModelContextProtocol.Protocol.Tool { Name = "t" + i, Description = description, InputSchema = schema }).ToList();
        var report = new Report();

        LoadCheck.CheckTools(tools, report);

        var finding = Assert.Single(report.Results);
        Assert.Equal(code, finding.Code);
        Assert.Equal(severity, finding.Severity);
    }

    [Fact]
    public async Task ALoadThatRunsTooLongIsStopped()
    {
        var report = await Validate(Stage, 0);

        Assert.Contains(report.Results, r => r.Code == "PLG523");
        Assert.False(report.Ok);
    }
}