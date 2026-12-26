using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AiDevHelpers.Plugins;

/// <summary>
/// What a plugin sees of the host. It is a narrow registrar, never the host's service collection or MCP builder, so a plugin cannot replace
/// a host service or touch the call filter chain.
/// </summary>
public interface IPluginContext
{
    /// <summary>The plugin's id.</summary>
    string PluginId { get; }

    /// <summary>The plugin's own data folder.</summary>
    string DataDirectory { get; }

    /// <summary>The plugin's own configuration section.</summary>
    IConfiguration Configuration { get; }

    /// <summary>A logger factory whose output carries the plugin id.</summary>
    ILoggerFactory LoggerFactory { get; }

    /// <summary>Registers a class whose methods are MCP tools.</summary>
    void AddToolType(Type toolType);

    /// <summary>
    /// Offers an implementation of a contract interface to the plugins that require it. The interface comes from a contract assembly this
    /// plugin's manifest provides.
    /// </summary>
    void ProvideContract<TContract, TImplementation>()
        where TContract : class
        where TImplementation : class, TContract;

    /// <summary>Registers a singleton in the plugin's own service provider.</summary>
    void AddSingleton<TService, TImplementation>()
        where TService : class
        where TImplementation : class, TService;

    /// <summary>Registers a singleton built by a factory in the plugin's own service provider.</summary>
    void AddSingleton<TService>(Func<IServiceProvider, TService> factory)
        where TService : class;
}
