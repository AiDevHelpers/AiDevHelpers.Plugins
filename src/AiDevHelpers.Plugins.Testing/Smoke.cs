using ModelContextProtocol.Protocol;

namespace AiDevHelpers.Plugins.Testing;

/// <summary>
/// Marks a public static method taking an <see cref="ISmokeContext"/> and returning a <see cref="Task"/> as a smoke test that
/// <c>plugins dev</c> runs against the built plugin. Put these in their own project, which does not reference the plugin.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class PluginSmokeTestAttribute : Attribute
{
    /// <summary>The dangerous tools this test may call. Any other dangerous tool is denied and never runs.</summary>
    public string[] Allow { get; set; } = [];

    /// <summary>How long the test may run.</summary>
    public int TimeoutSeconds { get; set; } = 30;
}

/// <summary>Calls the plugin's tools by name, as a client would. Each test gets a freshly loaded plugin and an empty data folder.</summary>
public interface ISmokeContext
{
    /// <summary>Calls a tool; the test fails if the tool reports an error or the call is denied.</summary>
    Task<CallToolResult> CallToolAsync(string name, IReadOnlyDictionary<string, object?>? arguments = null);

    /// <summary>Calls a tool that must report an error; the test fails if it succeeds or the call is denied.</summary>
    Task<CallToolResult> ExpectErrorAsync(string name, IReadOnlyDictionary<string, object?>? arguments = null);
}
