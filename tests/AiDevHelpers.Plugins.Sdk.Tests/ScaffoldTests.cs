using AiDevHelpers.Plugins.Cli;
using Xunit;

namespace AiDevHelpers.Plugins.Sdk.Tests;

public sealed class ScaffoldTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "new plugin " + Guid.NewGuid().ToString("N"));

    public ScaffoldTests() => Directory.CreateDirectory(folder);

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private ScaffoldRequest Request(string name = "Notes") =>
        new(name, "acme", "A. Author") { PluginsVersion = "1.1.0", Output = Path.Combine(folder, "out") };

    [Theory]
    [InlineData("notes")]
    [InlineData("No.tes")]
    [InlineData("AiDevHelpers")]
    [InlineData("../Notes")]
    public void ABadNameIsRefused(string name) => Assert.NotNull(Scaffolder.Check(Request(name)));

    [Fact]
    public void ABadPrefixAuthorVersionSourceOrIdeIsRefused()
    {
        Assert.Null(Scaffolder.Check(Request()));
        Assert.NotNull(Scaffolder.Check(Request() with { IdPrefix = "Acme!" }));
        Assert.NotNull(Scaffolder.Check(Request() with { Author = "<x>" }));
        Assert.NotNull(Scaffolder.Check(Request() with { PluginsVersion = "latest" }));
        Assert.NotNull(Scaffolder.Check(Request() with { Source = "zip" }));
        Assert.NotNull(Scaffolder.Check(Request() with { Ide = "VS 2026" }));
    }

    [Fact]
    public async Task AFolderWithFilesIsLeftAlone()
    {
        var target = Directory.CreateDirectory(Path.Combine(folder, "out")).FullName;
        await File.WriteAllTextAsync(Path.Combine(target, "mine.txt"), "x");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Scaffolder.CreateAsync(Request(), CancellationToken.None));

        Assert.Equal(["mine.txt"], Directory.GetFileSystemEntries(target).Select(Path.GetFileName));
    }

    [Fact]
    public async Task APluginIsWrittenWithItsNamesAndNoTemplateLeftovers()
    {
        await Scaffolder.CreateAsync(Request(), CancellationToken.None);

        var target = Path.Combine(folder, "out");
        Assert.False(Directory.Exists(Path.Combine(target, "src", "Notes.Ide")));
        Assert.True(File.Exists(Path.Combine(target, "docs", "errors.md")));
        Assert.True(File.Exists(Path.Combine(target, "scripts", "get-plugin-packages.ps1")));
        var text = string.Concat(Directory.GetFiles(target, "*", SearchOption.AllDirectories)
            .Where(f => !f.EndsWith("errors.md", StringComparison.Ordinal) && !f.EndsWith(".ps1", StringComparison.Ordinal))
            .Select(File.ReadAllText));
        foreach (var leftover in new[] { "PluginName", "plugin_lower", "PLUGIN_", "PLUGINS_VERSION", "#if", "<!--#" })
        {
            Assert.DoesNotContain(leftover, text, StringComparison.Ordinal);
        }

        Assert.Contains("acme.notes", text, StringComparison.Ordinal);
        Assert.Contains("plugins-version: 1.1.0", text, StringComparison.Ordinal);
        Assert.Single(Directory.GetDirectories(folder));
    }
}