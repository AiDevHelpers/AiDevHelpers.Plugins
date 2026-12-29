using AiDevHelpers.Plugins.Testing;
using ModelContextProtocol.Protocol;

namespace Digest.Smoke;

public static class Acceptance
{
    [PluginSmokeTest]
    public static async Task CountsNoNotesAtFirst(ISmokeContext context)
    {
        var result = await context.CallToolAsync("digest_count");
        var text = string.Concat(result.Content.OfType<TextContentBlock>().Select(c => c.Text)).Trim();
        if (text != "0")
        {
            throw new InvalidOperationException($"Counted '{text}'.");
        }
    }

    // With no notes there is nothing to delete: a plugin may say 0, or ask first and be refused, since plugins dev approves nothing.
    [PluginSmokeTest(Allow = ["digest_purge"])]
    public static async Task APurgeOfNothingDeletesNothing(ISmokeContext context)
    {
        CallToolResult result;
        try
        {
            result = await context.CallToolAsync("digest_purge", new Dictionary<string, object?> { ["text"] = "x" });
        }
        catch (InvalidOperationException)
        {
            return;
        }

        var text = string.Concat(result.Content.OfType<TextContentBlock>().Select(c => c.Text)).Trim();
        if (text != "0")
        {
            throw new InvalidOperationException($"Purged '{text}'.");
        }
    }
}
