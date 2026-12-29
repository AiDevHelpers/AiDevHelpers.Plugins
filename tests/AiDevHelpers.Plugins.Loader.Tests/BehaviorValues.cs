namespace AiDevHelpers.Plugins.Loader.Tests;

// The fixtures pick what they do from their "behavior" setting.
internal sealed class BehaviorValues(string behavior) : IPluginValueSource
{
    public const string Settings = """<Settings><Setting Key="behavior" Kind="Text" Title="Behavior" Description="What the fixture does." /></Settings>""";

    public string? Find(string pluginId, string key, string? repository) => repository is null && key == "behavior" ? behavior : null;

    public IDisposable OnChanged(string pluginId, Action changed) => new Nothing();

    private sealed class Nothing : IDisposable
    {
        public void Dispose()
        {
        }
    }
}
