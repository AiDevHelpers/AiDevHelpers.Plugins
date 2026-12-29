# Design notes

## What a plugin gets
`IPluginContext` is a narrow registrar. A plugin never sees the host's service collection. Its own provider holds its logger factory, `ILogger<T>` and `IPluginSettings`.

## Logging
Plugins use `Microsoft.Extensions.Logging`. The category is always the plugin id; the id and version are added as scope. A plugin cannot add a provider or dispose the host's factory.

## Settings
- Declared in plugin.xml (schema version 3), so a host can show and check them without loading the plugin.
- A key is global only unless `Scope` opts into a repo. `logLevel` is reserved for the host.
- `IPluginSettings.Get<T>`: the repo value of the running call over the global value over the declared default. A value the setting cannot hold is ignored.
- `Security="GlobalOnly"` ignores repo values. `TightenOnly` lets a repo only turn a toggle on or move a dropdown to a later choice.
- `Secret` keys never come from the settings file. `GetSecretAsync` asks the host's `ISecretResolver` with a time limit; with none, or on failure, the value is unset.

## Hosted services
`AddHostedService<T>` services start after Setup and stop on unload, each step with a time limit. A failure is logged and the plugin's tools stay available.

## Tool details and capabilities
A schema 3 `Tool` may name its category, danger and default mode. `Capabilities` is a fixed list: Process, Network, FilesOutsideData. They describe a plugin; they do not confine it.

## Error codes
See [errors.md](errors.md).

## Settings pages and policy rows

- Every plugin implements `ISettingsContributor`; `IPolicyContributor` and `ISettingActionHandler` are needed only when `plugin.xml` declares policy items or Invoke actions.
- `plugin.xml` declares the same pages and items, so a host shows them without loading the plugin. The loader refuses code that says otherwise (PLG224).
- A section names settings by key. A policy item governs only the plugin's own tools and provided contracts, and an unknown mode or danger level reads as the strictest.
- Titles and descriptions are resource keys of the plugin; a host shows the text as written when there is no such key.

## Authoring with AiDevHelpers.Plugins.Sdk

A plugin references `AiDevHelpers.Plugins.Sdk` (private assets) in its Core project and marks one partial class with `[McpPlugin]`. The attributes are the source of truth: a source generator writes `Info`, the tool list, the pages and the policy items, and a build step stages `obj/.../plugin/<Name>/` with a generated `plugin.xml`, hashes, README, CHANGELOG and satellites. A hand-written `plugin.xml` in such a project is error PLG400.

- Set `PluginCommonAssembly`; list `PluginContractAssembly`, `PluginRequiredContract` and `PluginIdeAssembly` (with `Ide`) as needed. `PluginVersion` defaults to the numeric part of `Version`; `PluginPackageDir` also writes the zip.
- Every tool is marked `[SafeTool]` or `[DangerousTool]`; its category is the plugin id. `[ToolDefaultMode]` overrides Allow or Request.
- `Setup` stays hand-written: the loader checks that the registered tools match the generated list.
- Generator errors: PLG410 to PLG417 (see errors.md). Everything else is judged by the manifest reader when the folder is staged.

`plugins validate <folder|zip|csproj> [--provider ...] [--json]` (package AiDevHelpers.Plugins.Cli) checks a plugin as the host would: files first, then a load in a child process without hosted services. Exit 0 is OK, 1 is errors or not verified, 2 is usage. The analyzers PLG500 to PLG506 come with the SDK; they are hints, not enforcement.
