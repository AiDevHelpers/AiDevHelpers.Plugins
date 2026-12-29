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
