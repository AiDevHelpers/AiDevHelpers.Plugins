namespace AiDevHelpers.Plugins.Manifest;

/// <summary>Limits the host enforces on plugin declarations. One place, so the reader, loader and tests agree.</summary>
public static class HostLimits
{
    /// <summary>The time a tool call may run when the manifest does not say (seconds).</summary>
    public const int DefaultToolTimeSeconds = 120;

    /// <summary>The longest time a tool call may declare (seconds): 30 minutes.</summary>
    public const int MaxToolTimeSeconds = 1800;
}

/// <summary>Contract ids in the host's own namespace. A plugin can call these only when it is built in and the host offers them.</summary>
public static class HostContracts
{
    /// <summary>The namespace every host-provided contract id starts with (compared ignoring case).</summary>
    public const string Namespace = "aidevhelpers.";

    /// <summary>The elevation contract the host offers to built-in plugins.</summary>
    public const string Elevation = "aidevhelpers.elevation";

    /// <summary>The model access contract the host offers to built-in plugins.</summary>
    public const string Model = "aidevhelpers.model";

    /// <summary>True when the id is in the host's namespace, so no plugin may provide it.</summary>
    /// <param name="contractId">The contract id as written in plugin.xml.</param>
    public static bool IsReserved(string contractId)
    {
        ArgumentNullException.ThrowIfNull(contractId);
        return contractId.StartsWith(Namespace, StringComparison.OrdinalIgnoreCase);
    }
}
