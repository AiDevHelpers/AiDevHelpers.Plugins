using System.Text.RegularExpressions;

namespace AiDevHelpers.Plugins;

/// <summary>The default approval a tool starts from; policy and repo rules override it (a repo can only tighten).</summary>
public enum ToolMode
{
    /// <summary>Runs without asking.</summary>
    Allow = 0,

    /// <summary>Asks the person on the tray.</summary>
    Request = 1,

    /// <summary>Refused.</summary>
    Deny = 2,
}

/// <summary>One tool a plugin registers (immutable). Level and default mode are always explicit: nothing defaults to None or allow.</summary>
public sealed partial class ToolDescriptor
{
    /// <summary>Creates the descriptor; throws for a bad name, a blank category or an undefined level or mode.</summary>
    public ToolDescriptor(string name, string category, DangerLevel level, ToolMode defaultMode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        if (!NamePattern().IsMatch(name))
        {
            throw new ArgumentException("A tool name is snake_case, exactly as the MCP SDK registers it.", nameof(name));
        }

        if (!Enum.IsDefined(level))
        {
            throw new ArgumentOutOfRangeException(nameof(level));
        }

        if (!Enum.IsDefined(defaultMode))
        {
            throw new ArgumentOutOfRangeException(nameof(defaultMode));
        }

        Name = name;
        Category = category;
        Level = level;
        DefaultMode = defaultMode;
    }

    /// <summary>The tool name exactly as the MCP SDK registers it.</summary>
    public string Name { get; }

    /// <summary>The policy category (a plugin's tools use its plugin id).</summary>
    public string Category { get; }

    /// <summary>How much harm the tool can do.</summary>
    public DangerLevel Level { get; }

    /// <summary>The approval the tool starts from.</summary>
    public ToolMode DefaultMode { get; }

    [GeneratedRegex("^[a-z][a-z0-9_]*$", RegexOptions.CultureInvariant)]
    private static partial Regex NamePattern();
}
