using System.Reflection;

namespace AiDevHelpers.Plugins.ContractProxy;

/// <summary>The base of every contract proxy. All it does is hand each call to the loader.</summary>
public class ContractForwarder : DispatchProxy
{
    /// <summary>Set by the loader right after the proxy is made.</summary>
    public Func<MethodInfo, object?[]?, object?>? Handler { get; set; }

    /// <inheritdoc />
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);
        return Handler is null ? throw new InvalidOperationException() : Handler(targetMethod, args);
    }
}
