using System.Text.RegularExpressions;
using AiDevHelpers.Plugins.Cli;
using AiDevHelpers.Plugins.Loader;
using Xunit;

namespace AiDevHelpers.Plugins.Sdk.Tests;

public sealed class CatalogTests
{
    [Fact]
    public void EveryCodeInTheSourceHasACauseAndAFix()
    {
        var source = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(source.FullName, "AiDevHelpers.Plugins.slnx")))
        {
            source = source.Parent!;
        }

        var used = Directory.GetFiles(Path.Combine(source.FullName, "src"), "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".targets", StringComparison.Ordinal))
                && !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"PLG\d{3}").Select(m => m.Value))
            .Concat(Enum.GetValues<SkipReason>().Select(r => "PLG" + (200 + (int)r)))
            .Distinct();

        Assert.DoesNotContain(used, code => !ErrorCatalog.Codes.ContainsKey(code));
        Assert.Equal("warning", ErrorCatalog.Codes["PLG500"].Severity);
    }
}