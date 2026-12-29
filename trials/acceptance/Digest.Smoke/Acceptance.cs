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

    // plugins dev approves no contract call, so a purge that asks first reports an error.
    [PluginSmokeTest(Allow = ["digest_purge"])]
    public static async Task APurgeWithoutApprovalIsRefused(ISmokeContext context) =>
        await context.ExpectErrorAsync("digest_purge", new Dictionary<string, object?> { ["text"] = "x" });
}
