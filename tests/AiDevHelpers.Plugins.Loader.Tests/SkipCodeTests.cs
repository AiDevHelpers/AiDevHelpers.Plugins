using Xunit;

namespace AiDevHelpers.Plugins.Loader.Tests;

public sealed class SkipCodeTests
{
    [Fact]
    public void EverySkipReasonHasItsOwnFixedCode()
    {
        var codes = Enum.GetValues<SkipReason>().Select(r => new SkippedPlugin("f", PluginSource.BuiltIn, r, "m").Code).ToList();

        Assert.Equal(codes.Count, codes.Distinct().Count());
        Assert.Equal("PLG200", codes[0]);
        Assert.Equal("PLG224", codes[^1]);
    }

    [Fact]
    public void EveryCodeIsDocumented()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "version.json")))
        {
            folder = folder.Parent;
        }

        var catalog = File.ReadAllText(Path.Combine(folder!.FullName, "docs", "errors.md"));

        Assert.All(Enum.GetValues<SkipReason>(), r => Assert.Contains($"| PLG{200 + (int)r} | {r} |", catalog, StringComparison.Ordinal));
    }
}
