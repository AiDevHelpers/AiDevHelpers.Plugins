namespace AiDevHelpers.Plugins;

/// <summary>The entry point of a plugin. The host creates it, reads <see cref="Info"/> and calls <see cref="Setup"/> once.</summary>
public interface IMcpPlugin
{
    /// <summary>Who the plugin is.</summary>
    PluginInfo Info { get; }

    /// <summary>Registers the plugin's tools and services through the narrow <paramref name="context"/>.</summary>
    void Setup(IPluginContext context);
}
