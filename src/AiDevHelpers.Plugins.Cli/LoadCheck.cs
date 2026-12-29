using System.Globalization;
using System.Text.Json;
using AiDevHelpers.Plugins.Loader;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;

namespace AiDevHelpers.Plugins.Cli;

/// <summary>
/// The child process: loads the plugin as the host does, without starting its hosted services, and writes what it found to a
/// file. Its console output is the plugin's to spoil.
/// </summary>
public static class LoadCheck
{
    private const int MaxDescription = 1024;
    private const int WarnTokens = 4000;
    private const int FailTokens = 8000;

    // What the host adds to every tool's schema for the reason it asks for.
    private const int ReasonCharacters = 240;

    public static void Run(string root, string pluginFolder, string resultFile, string? ide)
    {
        var report = new Report();
        var options = new PluginLoadOptions(Path.Combine(root, "..", "data"), NullLoggerFactory.Instance)
        {
            ActiveIde = ide,
            StartServices = false,
        };
        using var loaded = PluginHost.LoadAll([new PluginRoot(root, PluginSource.BuiltIn)], safeMode: false, new Everything(), new Everything(), options);
        var target = Path.GetFileName(pluginFolder);
        foreach (var skip in loaded.Skipped.Where(s => Path.GetFileName(s.Folder) == target))
        {
            report.Add("PLG" + (200 + (int)skip.Reason).ToString(CultureInfo.InvariantCulture), skip.Message);
        }

        var manifest = PluginDiscovery.Discover([new PluginRoot(root, PluginSource.BuiltIn)], safeMode: false)
            .Plugins.FirstOrDefault(p => Path.GetFileName(p.Folder) == target)?.Manifest;
        var plugin = loaded.Loaded.FirstOrDefault(p => p.Info.Id == manifest?.Id);
        if (plugin is not null)
        {
            if (plugin.IsSlow)
            {
                report.Add("PLG522", "Setup took more than a second.");
            }

            CheckTools([.. plugin.CreateTools().Select(t => t.ProtocolTool)], report);
        }

        File.WriteAllText(resultFile, JsonSerializer.Serialize(report.Results, Report.Json));
    }

    public static void CheckTools(IReadOnlyList<Tool> tools, Report report)
    {
        var characters = 0;
        foreach (var tool in tools)
        {
            if (string.IsNullOrWhiteSpace(tool.Description))
            {
                report.Add("PLG501", $"The tool {tool.Name} has no description.");
            }
            else if (tool.Description.Length > MaxDescription)
            {
                report.Add("PLG520", $"The description of {tool.Name} is {tool.Description.Length} characters; the limit is {MaxDescription}.");
            }

            characters += tool.Name.Length + (tool.Description?.Length ?? 0) + tool.InputSchema.GetRawText().Length + ReasonCharacters;
        }

        var tokens = characters / 4;
        if (tokens > WarnTokens)
        {
            report.Add("PLG521", $"The tool list is about {tokens} tokens; keep it under {WarnTokens}.", tokens > FailTokens ? "error" : "warning");
        }
    }

    private sealed class Everything : IPluginTrustStore, IPluginPolicy
    {
        public bool IsTrusted(DiscoveredPlugin plugin) => true;

        public ToolMode? ModeFor(string pluginId) => ToolMode.Request;
    }
}
