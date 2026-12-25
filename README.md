# AiDevHelpers.Plugins

A plugin system for .NET MCP servers. A host loads plugins from a folder, each in its own load context, and a plugin adds MCP tools and services by running its `Setup`.

Status: 1.0 alpha. The abstractions, approvals and loader work; nothing is released yet.

## Planned contents

- Plugin abstractions: `IMcpPlugin`, plugin context, tool category and danger attributes, approval gate and tickets.
- Loader: manifest, per-file hashes, trust record, contract ordering, discovery without loading.
- Gallery client and publisher signing tools.
- Sample plugins: a provider and a consumer.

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
dotnet run --project tools/PluginCheck -- artifacts/<Name>-1.0.0.zip
```

`PluginCheck` loads the zip as a host would, which runs the plugin's `Setup`: use it on your own plugins only.

## Rules

- No reference to McpBridge or any AiDevHelpers host code. Host-specific parts (tray, policy file, installer) stay in the host.
- Public API changes are tracked with a PublicAPI baseline.
- Branch work from `wip`.
