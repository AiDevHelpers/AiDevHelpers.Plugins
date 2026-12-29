namespace AiDevHelpers.Plugins;

/// <summary>Thrown by a contract call when the provider is denied, blocked or unloaded. It is not the consumer crashing.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1032:Implement standard exception constructors", Justification = "It always says which contract.")]
public sealed class ContractUnavailableException : Exception
{
    /// <summary>Creates the exception.</summary>
    public ContractUnavailableException(string message)
        : base(message)
    {
    }
}
