namespace PluginName.Common;

/// <summary>Keeps the greetings in the plugin's data folder, which may be deleted at any time.</summary>
public sealed class GreetingStore(string folder)
{
    private readonly string file = Path.Combine(folder, "greetings.txt");

    public IReadOnlyList<string> All() => File.Exists(file) ? File.ReadAllLines(file) : [];

    public void Add(string name)
    {
        Directory.CreateDirectory(folder);
        File.AppendAllLines(file, [name]);
    }
}
