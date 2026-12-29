# AiDevHelpers.Plugins

A plugin system for .NET MCP servers. A host loads plugins from a folder, each in its own load context, and a plugin adds MCP tools and services by running its `Setup`.

Status: 1.0 alpha. The abstractions, approvals and loader work; nothing is released yet.

## Contents

- `Abstractions`: `IMcpPlugin`, plugin context, tool category and danger attributes, approval tickets, the `plugin.xml` reader.
- `Approvals`: the approval gate.
- `Loader`: discovery without loading, per-file hashes, trust and policy hooks, one load context per plugin.
- `Testing`: an in-memory host for plugin unit tests.
- Later: plugin-to-plugin contracts, gallery client, publisher signing, sample plugins.

## Using the packages

Releases are GitHub release assets, not nuget.org packages. Download one into a local folder feed:

```powershell
pwsh scripts/get-plugin-packages.ps1 -Version 1.0.1-alpha -Destination C:\feeds\plugins
```

Then map the prefix to that folder only, so no other source can supply these names:

```xml
<configuration>
  <packageSources>
    <clear />
    <add key="plugins" value="C:\feeds\plugins" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="plugins">
      <package pattern="AiDevHelpers.Plugins.*" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
```

## Packaging a plugin

A plugin ships as `<Name>-<version>.zip`: `plugin.xml`, `README.md`, `CHANGELOG.md`, its assemblies and resource satellites.

```powershell
pwsh scripts/pack-plugin.ps1 -PluginFolder <folder with plugin.xml> -BuildOutput <bin folder> -Version 1.0.0 -OutputDir artifacts
```

```powershell
dotnet run --project src/AiDevHelpers.Plugins.Cli -- validate artifacts/<Name>-1.0.0.zip
```

`plugins validate <folder|zip|csproj> [--provider <plugin>] [--json]` (package `AiDevHelpers.Plugins.Cli`) checks a plugin as a host would, which runs its `Setup`: use it on your own plugins only. The codes are in [docs/errors.md](docs/errors.md).

## Creating a plugin

```powershell
plugins new Notes --id-prefix acme --author "Your name" [--source nupkg|submodule] [--ide vs2026]
```

The same files are the `dotnet new aidevplugin` template (package `AiDevHelpers.Plugins.Templates`).

## Testing a plugin

Reference `AiDevHelpers.Plugins.Testing` from test projects only; never ship it in the zip.

```csharp
await using var host = await PluginTestHost.StartAsync(new MyPlugin(), "plugin.xml");
var result = await host.CallToolAsync("my_tool", new Dictionary<string, object?> { ["text"] = "hi" });
```

It applies the loader's Setup rules but skips discovery, hashes, trust and policy, so also run `plugins validate` on the zip.

## Rules

- No reference to McpBridge or any AiDevHelpers host code. Host-specific parts (tray, policy file, installer) stay in the host.
- Public API changes are tracked with a PublicAPI baseline.
- Branch work from `wip`.
