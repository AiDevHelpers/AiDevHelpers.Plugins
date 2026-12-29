using AiDevHelpers.Plugins.Testing;
using ModelContextProtocol.Protocol;

namespace Dice.Smoke;

public static class Acceptance
{
    [PluginSmokeTest]
    public static async Task RollsInRange(ISmokeContext context)
    {
        for (var i = 0; i < 30; i++)
        {
            var result = await context.CallToolAsync("dice_roll", new Dictionary<string, object?> { ["sides"] = 4 });
            var value = int.Parse(string.Concat(result.Content.OfType<TextContentBlock>().Select(c => c.Text)), System.Globalization.CultureInfo.InvariantCulture);
            if (value is < 1 or > 4)
            {
                throw new InvalidOperationException($"Rolled {value} on 4 sides.");
            }
        }
    }

    [PluginSmokeTest]
    public static async Task OneSideIsAnError(ISmokeContext context) =>
        await context.ExpectErrorAsync("dice_roll", new Dictionary<string, object?> { ["sides"] = 1 });
}
