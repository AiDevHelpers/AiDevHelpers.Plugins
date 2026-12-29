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
