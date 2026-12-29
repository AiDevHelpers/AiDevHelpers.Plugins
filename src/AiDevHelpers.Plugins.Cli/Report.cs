using System.Text.Json;
using System.Text.Json.Serialization;

namespace AiDevHelpers.Plugins.Cli;

public sealed record Finding(string Code, string Severity, string Message, string Help);

public sealed record TestOutcome(string Name, bool Passed);

/// <summary>
/// What validate found. <see cref="Ok"/> needs both no error and that the plugin could be checked at all.
/// </summary>
public sealed class Report
{
    private readonly List<Finding> results = [];

    public int Version => 1;

    public bool Ok => Verified && results.All(r => r.Severity != "error");

    public bool Verified { get; set; } = true;

    public IReadOnlyList<Finding> Results => results;

    /// <summary>The smoke tests that ran.</summary>
    public IList<TestOutcome> Tests { get; } = [];

    [JsonIgnore]
    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public void Add(string code, string message, string? severity = null)
    {
        var finding = new Finding(
            code,
            severity ?? (ErrorCatalog.Codes.TryGetValue(code, out var known) ? known.Severity : "error"),
            message,
            "https://github.com/AiDevHelpers/AiDevHelpers.Plugins/blob/main/docs/errors.md#" + code.ToLowerInvariant());
        if (!results.Contains(finding))
        {
            results.Add(finding);
        }
    }
}
