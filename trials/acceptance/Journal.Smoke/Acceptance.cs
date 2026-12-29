using AiDevHelpers.Plugins.Testing;
using ModelContextProtocol.Protocol;

namespace Journal.Smoke;

public static class Acceptance
{
    [PluginSmokeTest(Allow = ["journal_add", "journal_clear"])]
    public static async Task KeepsTheNewestThreeWithThePrefix(ISmokeContext context)
    {
        foreach (var text in new[] { "a", "b", "c", "d" })
        {
            await context.CallToolAsync("journal_add", new Dictionary<string, object?> { ["text"] = text });
        }

        await ExpectAsync(context, "note: b|note: c|note: d");
        await context.CallToolAsync("journal_clear");
        await ExpectAsync(context, string.Empty);
    }

    private static async Task ExpectAsync(ISmokeContext context, string expected)
    {
        var result = await context.CallToolAsync("journal_list");
        var text = string.Concat(result.Content.OfType<TextContentBlock>().Select(c => c.Text));
        var lines = string.Join('|', text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        if (lines != expected)
        {
            throw new InvalidOperationException($"Listed '{lines}', expected '{expected}'.");
        }
    }
}
