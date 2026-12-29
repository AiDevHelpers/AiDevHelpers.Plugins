using System.Text.RegularExpressions;
using AiDevHelpers.Plugins.Cli;
using AiDevHelpers.Plugins.Loader;
using Xunit;

namespace AiDevHelpers.Plugins.Sdk.Tests;

public sealed class CatalogTests
{
    [Fact]
    public void EveryDiagnosticHasItsSeverityAndAnchorInTheCatalog()
    {
        var descriptors = new PluginAnalyzer().SupportedDiagnostics;

        Assert.All(descriptors, d =>
        {
            Assert.Equal(d.DefaultSeverity.ToString(), ErrorCatalog.Codes[d.Id].Severity, ignoreCase: true);
            Assert.EndsWith("#" + d.Id, d.HelpLinkUri, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public void TheApiMapNamesEveryAttribute()
    {
        var map = File.ReadAllText(Path.Combine(Root(), "docs", "api-map.md"));
        var attributes = typeof(AiDevHelpers.Plugins.McpPluginAttribute).Assembly.GetExportedTypes()
            .Where(t => t.IsSubclassOf(typeof(Attribute)))
            .Select(t => "[" + t.Name[..^"Attribute".Length] + "]");

        Assert.DoesNotContain(attributes, a => !map.Contains(a, StringComparison.Ordinal));
    }

    private static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "AiDevHelpers.Plugins.slnx")))
        {
            folder = folder.Parent!;
        }

        return folder.FullName;
    }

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
        // PLG301 is raised by the host, which is not in this repository.
        Assert.DoesNotContain(ErrorCatalog.Codes.Keys, code => code != "PLG301" && !used.Contains(code));
        Assert.Equal("warning", ErrorCatalog.Codes["PLG500"].Severity);
    }
}