using AiDevHelpers.Plugins.Manifest;

namespace AiDevHelpers.Plugins.Loader;

/// <summary>A plugin that may load, as far as trust and policy go.</summary>
public sealed class ContractCandidate
{
    /// <summary>Creates the candidate.</summary>
    public ContractCandidate(PluginManifest manifest, PluginSource source)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        Manifest = manifest;
        Source = source;
    }

    /// <summary>The manifest.</summary>
    public PluginManifest Manifest { get; }

    /// <summary>Where it was found.</summary>
    public PluginSource Source { get; }
}

/// <summary>A candidate that must not load, and why.</summary>
public sealed class ContractRefusal
{
    internal ContractRefusal(ContractCandidate candidate, SkipReason reason, string message)
    {
        Candidate = candidate;
        Reason = reason;
        Message = message;
    }

    /// <summary>The plugin.</summary>
    public ContractCandidate Candidate { get; }

    /// <summary>Why.</summary>
    public SkipReason Reason { get; }

    /// <summary>The reason in words.</summary>
    public string Message { get; }
}

/// <summary>What the contracts allow: who loads in which order, who does not, and who provides each contract.</summary>
public sealed class ContractResolution
{
    internal ContractResolution(IReadOnlyList<ContractCandidate> ordered, IReadOnlyList<ContractRefusal> refused, IReadOnlyDictionary<string, string> bindings)
    {
        Ordered = ordered;
        Refused = refused;
        Bindings = bindings;
    }

    /// <summary>The plugins to load, providers before their consumers.</summary>
    public IReadOnlyList<ContractCandidate> Ordered { get; }

    /// <summary>The plugins to skip.</summary>
    public IReadOnlyList<ContractRefusal> Refused { get; }

    /// <summary>Contract id to the providing plugin's id, the stored bindings included.</summary>
    public IReadOnlyDictionary<string, string> Bindings { get; }
}

/// <summary>Works out contracts from manifests alone, so a list command and the loader agree. Loads no code.</summary>
public static class ContractResolver
{
    /// <summary>Resolves the candidates against the stored bindings: a bound contract is never taken over by another plugin.</summary>
    public static ContractResolution Resolve(IReadOnlyList<ContractCandidate> candidates, IReadOnlyDictionary<string, string> bindings, IReadOnlyDictionary<string, Version>? hostContracts = null)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(bindings);
        var host = hostContracts ?? new Dictionary<string, Version>(StringComparer.Ordinal);
        var refused = new List<ContractRefusal>();
        var bound = new Dictionary<string, string>(bindings, StringComparer.Ordinal);
        var alive = new List<ContractCandidate>();

        // Built-in first, then by id: who is first decides an unbound contract.
        foreach (var candidate in candidates.OrderBy(c => c.Source).ThenBy(c => c.Manifest.Id, StringComparer.Ordinal))
        {
            var id = candidate.Manifest.Id;

            var hostRefusal = HostRefusal(candidate, host);
            if (hostRefusal is not null)
            {
                refused.Add(hostRefusal);
                continue;
            }

            var taken = candidate.Manifest.Provides.FirstOrDefault(p => bound.TryGetValue(p.Id, out var owner) && !string.Equals(owner, id, StringComparison.Ordinal));
            if (taken is not null)
            {
                refused.Add(new ContractRefusal(candidate, SkipReason.ContractTaken, $"The contract {taken.Id} belongs to {bound[taken.Id]}."));
                continue;
            }

            foreach (var provided in candidate.Manifest.Provides)
            {
                bound[provided.Id] = id;
            }

            alive.Add(candidate);
        }

        foreach (var member in alive.Where(start => Reaches(start, start, alive, bound, [])).ToList())
        {
            refused.Add(new ContractRefusal(member, SkipReason.ContractCycle, $"{member.Manifest.Id} is part of a circle of contracts."));
        }

        alive.RemoveAll(c => refused.Any(r => r.Candidate == c));

        // Skipping one provider can leave another plugin without its contract, so repeat until nothing changes.
        while (true)
        {
            var lacking = alive
                .Select(c => (Candidate: c, Contract: c.Manifest.Requires.FirstOrDefault(q => !q.Optional && !HostContracts.IsReserved(q.Id) && Provider(q, alive, bound) is null)))
                .FirstOrDefault(x => x.Contract is not null);
            if (lacking.Contract is null)
            {
                break;
            }

            refused.Add(new ContractRefusal(lacking.Candidate, SkipReason.MissingContract, $"The contract {lacking.Contract.Id} {lacking.Contract.Range} is not available."));
            alive.Remove(lacking.Candidate);
        }

        var ordered = new List<ContractCandidate>();
        foreach (var candidate in alive)
        {
            Place(candidate, alive, bound, ordered);
        }

        return new ContractResolution(ordered, refused, bound);
    }

    /// <summary>
    /// The refusal for a host contract the candidate cannot use, or null. The one origin and offer check the loader, the test host and the
    /// list command share: origin first, then each required offer at an accepted version.
    /// </summary>
    /// <param name="candidate">The plugin to check.</param>
    /// <param name="offers">The host contracts offered, with their versions.</param>
    public static ContractRefusal? HostRefusal(ContractCandidate candidate, IReadOnlyDictionary<string, Version> offers)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(offers);

        // Origin first: only a built-in plugin may use a host contract, required or optional.
        var hostNeeds = candidate.Manifest.Requires.Where(q => HostContracts.IsReserved(q.Id)).ToList();
        if (hostNeeds.Count > 0 && candidate.Source != PluginSource.BuiltIn)
        {
            return new ContractRefusal(candidate, SkipReason.HostContractNotForUserPlugins, $"{hostNeeds[0].Id} is a host contract; only built-in plugins may use it.");
        }

        // A required host contract must be offered at a version the plugin accepts; an optional one may be missing.
        var unmet = hostNeeds.FirstOrDefault(q => !q.Optional && !(offers.TryGetValue(q.Id, out var offered) && q.Accepts(offered)));
        return unmet is null ? null : new ContractRefusal(candidate, SkipReason.HostContractNotImplemented, $"The host does not offer {unmet.Id} {unmet.Range}.");
    }

    private static ContractCandidate? Provider(RequiredContract required, List<ContractCandidate> alive, Dictionary<string, string> bound) =>
        bound.TryGetValue(required.Id, out var owner)
            ? alive.FirstOrDefault(c => string.Equals(c.Manifest.Id, owner, StringComparison.Ordinal)
                && c.Manifest.Provides.Any(p => string.Equals(p.Id, required.Id, StringComparison.Ordinal) && required.Accepts(p.Version)))
            : null;

    private static IEnumerable<ContractCandidate> Providers(ContractCandidate consumer, List<ContractCandidate> alive, Dictionary<string, string> bound) =>
        consumer.Manifest.Requires.Select(q => Provider(q, alive, bound)).OfType<ContractCandidate>();

    private static bool Reaches(ContractCandidate from, ContractCandidate target, List<ContractCandidate> alive, Dictionary<string, string> bound, HashSet<ContractCandidate> seen) =>
        Providers(from, alive, bound).Any(next => next == target || (seen.Add(next) && Reaches(next, target, alive, bound, seen)));

    private static void Place(ContractCandidate candidate, List<ContractCandidate> alive, Dictionary<string, string> bound, List<ContractCandidate> ordered)
    {
        if (ordered.Contains(candidate))
        {
            return;
        }

        foreach (var provider in Providers(candidate, alive, bound))
        {
            Place(provider, alive, bound, ordered);
        }

        ordered.Add(candidate);
    }
}
