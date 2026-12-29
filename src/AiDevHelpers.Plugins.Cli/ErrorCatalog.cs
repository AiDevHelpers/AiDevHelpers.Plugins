using System.Text.RegularExpressions;

namespace AiDevHelpers.Plugins.Cli;

/// <summary>The codes, read from docs/errors.md: that file is the catalog.</summary>
public static class ErrorCatalog
{
    private static readonly Lazy<IReadOnlyDictionary<string, ErrorCode>> All = new(Read);

    public static IReadOnlyDictionary<string, ErrorCode> Codes => All.Value;

    private static Dictionary<string, ErrorCode> Read()
    {
        using var stream = typeof(ErrorCatalog).Assembly.GetManifestResourceStream("errors.md")!;
        using var reader = new StreamReader(stream);
        var text = reader.ReadToEnd().ReplaceLineEndings("\n");
        var sections = Regex.Matches(
            text,
            @"^## (?<code>PLG\d{3}): (?<title>.+)\n\nSeverity: (?<severity>error|warning|info)\nCause: (?<cause>.+)\nFix: (?<fix>.+)\nExample: (?<example>.+)$",
            RegexOptions.Multiline,
            TimeSpan.FromSeconds(5));
        // A code that is listed twice throws here, which a test turns into a failure.
        return sections.ToDictionary(
            m => m.Groups["code"].Value,
            m => new ErrorCode(m.Groups["severity"].Value, m.Groups["title"].Value, m.Groups["cause"].Value, m.Groups["fix"].Value, m.Groups["example"].Value),
            StringComparer.Ordinal);
    }
}

public sealed record ErrorCode(string Severity, string Title, string Cause, string Fix, string Example);
