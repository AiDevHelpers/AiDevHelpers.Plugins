# API map

Everything is in the namespace `AiDevHelpers.Plugins`.

## On the plugin class

| Attribute | Declares |
|---|---|
| `[McpPlugin]` | Id, name, description; IDE support |
| `[PluginData]` | A data folder entry and how it is rebuilt |
| `[PluginCapability]` | Process, Network or FilesOutsideData use |
| `[ProvidesContract]` | A contract other plugins may call |
| `[RequiresContract]` | A contract this plugin calls |
| `[PluginSetting]` | A setting; `[SettingChoice]`, `[SettingVisibleWhen]` and `[SettingButton]` refine it |
| `[SettingsPage]`, `[SettingsSection]` | Where settings appear |
| `[PolicyItem]` | A permission the user can set |

## On tools

| Attribute | Declares |
|---|---|
| `[SafeTool]` | Only reads |
| `[DangerousTool]` | Changes something; give its danger level |
| `[DangerousOperation]` | On a contract method another plugin calls: it takes an `ApprovalTicket` |
| `[ToolCategory]` | Generated; do not write it |
| `[ToolDefaultMode]` | The mode it starts in |

## In Setup (`IPluginContext`)

| Member | Use |
|---|---|
| `AddSingleton`, `AddHostedService` | The plugin's own services |
| `AddToolType` | Register each tool class |
| `ProvideContract` | Offer a contract |
| `DataDirectory` | The only place to keep files |
| `LoggerFactory` | Logging |

Settings are read through `IPluginSettings`; approvals through `IContractApprovals`.

## Commands

| Command | Does |
|---|---|
| `plugins new <Name> --id-prefix <p> --author <a>` | Creates a plugin |
| `plugins validate <folder, zip or csproj>` | Checks it as the host would |
| `plugins dev <Core.csproj>` | Builds, validates and runs the smoke tests |
| `plugins dev <Core.csproj> --host` | Shows how to load it in the installed host |

## Smoke tests

`[PluginSmokeTest(Allow = [...], TimeoutSeconds = 30)] public static Task Name(ISmokeContext context)` in `tests/<Name>.Smoke`. `CallToolAsync` fails the test on a tool error; `ExpectErrorAsync` expects one. A dangerous tool not in `Allow` is denied. The gate is a safety net for tests, not a sandbox: Setup and hosted services run ungated.

## Settings

Declare each on the plugin class; read it through `IPluginSettings`, which tool classes take in their constructor (as they can `ILogger<T>`).

```csharp
using AiDevHelpers.Plugins.Settings;

[McpPlugin("acme.weather", "Weather", "Reports the weather.")]
[PluginSetting("units", SettingKind.Text, "Units", "metric or imperial.", Default = "metric")]
[PluginSetting("retries", SettingKind.Number, "Retries", "Attempts per call.", Default = "3", Min = 0, Max = 10)]
[PluginSetting("apiKey", SettingKind.Secret, "API key", "The key of the weather service.")]
public sealed partial class WeatherPlugin { /* Setup */ }

[McpServerToolType]
public sealed class WeatherTools(IPluginSettings settings)
{
    [McpServerTool(Name = "weather_now")]
    [Description("The weather now.")]
    [SafeTool]
    public async Task<string> NowAsync(CancellationToken cancellationToken)
    {
        var units = settings.Get<string>("units");
        var key = await settings.GetSecretAsync("apiKey", cancellationToken);
        return key is null ? throw new McpException("Set the API key first.") : $"sunny ({units})";
    }
}
```

- `SettingKind`: Toggle, Text, Number, Dropdown, MultiSelect, List, Path, Secret, Label, Link, Object, Button.
- `Default` is always a string. `Scope`: `SettingScopeMode.GlobalOnly` (default), `RepoOnly` or `GlobalAndRepo`.
- A secret is read only with `GetSecretAsync`, never `Get<T>`, and has no default.
- In tests: `PluginTestHost.StartAsync(plugin, manifest, new FakeSettings().Set("units", "imperial").SetSecret("apiKey", "test"))`.

## Using another plugin's contract

The provider ships a contract package (an interface) and its plugin zip. The consumer compiles against the package and never ships it:

```xml
<PackageReference Include="Acme.Notes.Contracts" />
<PluginRequiredContract Include="Notes.Contracts.dll" />
```

```csharp
[McpPlugin("acme.report", "Report", "Reports on notes.")]
[RequiresContract("acme.notes", "1.0", MaxLevel = DangerLevel.High)]   // the provider's contract id and version
public sealed partial class ReportPlugin { /* Setup registers the tools; the contract is injected */ }

[McpServerToolType]
public sealed class ReportTools(INotesContract notes, IContractApprovals approvals)
{
    [McpServerTool(Name = "report_clear")]
    [Description("Deletes every note.")]
    [DangerousTool(DangerLevel.High)]
    public async Task<string> ClearAsync(CancellationToken cancellationToken)
    {
        var all = notes.List();
        // A contract method marked [DangerousOperation] takes a ticket the person approves.
        var ticket = await approvals.RequestAsync(typeof(INotesContract), nameof(INotesContract.Delete), "Clear the notes", [all], cancellationToken);
        return $"Deleted {notes.Delete(all, ticket)}.";
    }
}
```

- The provider's package version goes in `Directory.Packages.props`. Put the package in `feed/`, and map its name to the `release` source in `nuget.config` unless it starts with `AiDevHelpers.Plugins.`.
- A contract package should ship its XML documentation file, so consumers can read the signatures.
- `plugins validate` and `plugins dev` need the provider: `--provider <its zip>`.
- In tests: `PluginTestHost.StartWithContractsAsync(plugin, manifest, new FakeContracts().Provide<INotesContract>(fake), null, default)`; `FakeContracts.Requests` lists what was asked and `Approve = false` refuses.
