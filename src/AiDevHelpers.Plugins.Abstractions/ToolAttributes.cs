namespace AiDevHelpers.Plugins;

/// <summary>
/// Marks an MCP tool that only reads or changes nothing outside the chat. Every tool carries exactly one of <see cref="SafeToolAttribute"/>
/// or <see cref="DangerousToolAttribute"/>; a test fails for a tool with neither.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class SafeToolAttribute : Attribute
{
}

/// <summary>
/// How much harm a dangerous tool can do. Low: changes files; asks only for paths outside the person's folders.
/// High: runs commands or changes configuration; always asks. Critical: runs arbitrary code, elevates, kills processes or stops
/// test hosts; always asks. The numbers are part of the contract and never change.
/// </summary>
public enum DangerLevel
{
    /// <summary>Changes nothing outside the chat.</summary>
    None = 0,
    /// <summary>Changes files; asks only outside the person's folders.</summary>
    Low = 1,
    /// <summary>Runs commands or changes configuration; always asks.</summary>
    High = 2,
    /// <summary>Runs arbitrary code, elevates or kills processes; always asks.</summary>
    Critical = 3,
}

/// <summary>
/// Marks an MCP tool that changes something outside the chat. Over HTTP the call needs the person's confirmation on the tray before it
/// runs. The default level is High.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class DangerousToolAttribute(DangerLevel level = DangerLevel.High) : Attribute
{
    /// <summary>How much harm the tool can do.</summary>
    public DangerLevel Level { get; } = level;
}

/// <summary>
/// The policy category of an MCP tool. On a tool class it sets the default for every tool in it; on a tool method it overrides the class.
/// Every registered tool must resolve to a category, and the server's per-category mode (allow, request, deny) applies to it.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public sealed class ToolCategoryAttribute(string name) : Attribute
{
    /// <summary>The category name.</summary>
    public string Name { get; } = name;
}
