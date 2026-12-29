using AiDevHelpers.Plugins;
using AiDevHelpers.Plugins.Manifest;
using AiDevHelpers.Plugins.Settings;
using ModelContextProtocol.Server;

namespace Fixture.Authored;

/// <summary>A plugin written the authoring kit's way, using every attribute. It has no hand-written plugin.xml.</summary>
[McpPlugin("acme.authored", "Authored", "A \"quoted\" <description>.", IsIdeBased = true, SupportedIdes = ["vs2026"])]
[PluginCapability(PluginCapability.Process)]
[PluginData("notes", DataEntryKind.State, DataRebuild.CreateEmpty)]
[ProvidesContract("fixture.notes", "1.1", "Fixture.Contracts.dll")]
[RequiresContract("acme.other", "1.0", Optional = true, MaxLevel = DangerLevel.Low)]
[PluginSetting("mode", SettingKind.Dropdown, "Mode", "How & when.", Default = "fast", Scope = SettingScopeMode.GlobalAndRepo,
    Group = "g", Order = 2, Surfaces = SettingSurfaces.Tray | SettingSurfaces.Cli, Security = SettingSecurity.GlobalOnly)]
[SettingChoice("mode", "fast", "Fast")]
[SettingChoice("mode", "slow", "Slow")]
[PluginSetting("count", SettingKind.Number, "Count", "How many.", Min = 1, Max = 5.5, Advanced = true, Reloadable = false)]
[SettingVisibleWhen("count", "mode", "slow")]
[PluginSetting("run", SettingKind.Button, "Run", "Runs it.")]
[SettingButton("run", "go", SettingActionKind.Invoke, "Go", "Goes.", Danger = DangerLevel.High)]
[SettingsPage("main", "Main", Order = 1)]
[SettingsSection("main", "general", "General", "mode", "count", "run")]
[PolicyItem("writes", "Writes", "Lets it write.", ToolMode.Request, DangerLevel.High, Tools = ["authored_delete"], Contracts = ["fixture.notes"])]
public sealed partial class AuthoredPlugin : ISettingActionHandler
{
    public void Setup(IPluginContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.AddToolType(typeof(AuthoredTools));
        context.ProvideContract<Fixture.Contracts.INotes, Notes>();
    }

    public Task<ActionResult> InvokeAsync(string actionId, CancellationToken cancellationToken) => Task.FromResult(new ActionResult(true, actionId));
}

public sealed class Notes : Fixture.Contracts.INotes
{
    public string Read(string id) => id;

    public bool Delete(string id, ApprovalTicket ticket) => true;

    public int DeleteMany(IList<string> ids, ApprovalTicket ticket) => 0;
}

[McpServerToolType]
public static class AuthoredTools
{
    [McpServerTool]
    [SafeTool]
    [System.ComponentModel.Description("Echoes the text.")]
    public static Task<string> EchoAsync([System.ComponentModel.Description("The text.")] string text) => Task.FromResult(text);

    [McpServerTool]
    [SafeTool]
    [ToolDefaultMode(ToolMode.Request)]
    [System.ComponentModel.Description("Lists nothing.")]
    public static string ListHTTPItems2Go() => string.Empty;

    [McpServerTool(Name = "authored_delete")]
    [DangerousTool(DangerLevel.Critical)]
    [System.ComponentModel.Description("Deletes nothing.")]
    public static string Delete() => string.Empty;
}
