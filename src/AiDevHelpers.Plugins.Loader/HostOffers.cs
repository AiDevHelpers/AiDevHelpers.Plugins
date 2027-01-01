using AiDevHelpers.Plugins.Manifest;

namespace AiDevHelpers.Plugins.Loader;

/// <summary>
/// The host contracts this running host offers to built-in plugins, with the version of each. The server and the list command both read
/// this one value, so they cannot disagree. Empty until the units that implement a host contract add its offer.
/// </summary>
public static class HostOffers
{
    /// <summary>The offers. Every host contract id here is in <see cref="HostContracts"/>'s registry.</summary>
    public static IReadOnlyDictionary<string, Version> Current { get; } = new Dictionary<string, Version>(StringComparer.Ordinal);
}
