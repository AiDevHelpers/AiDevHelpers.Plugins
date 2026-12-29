# PluginName

An MCP server plugin by PLUGIN_AUTHOR.

```powershell
pwsh scripts/get-plugin-packages.ps1 -Version PLUGINS_VERSION -Destination feed   # package source only; skip if feed/ is filled
dotnet tool install AiDevHelpers.Plugins.Cli --tool-path .plugins --version PLUGINS_VERSION   # from feed/, mapped in nuget.config
dotnet test
```

The build stages the plugin and writes `artifacts/PluginName-1.0.0.zip`. Check it with `plugins validate artifacts/PluginName-1.0.0.zip`.

See `CLAUDE.md` for the rules a plugin follows, `docs/api-map.md` for the API and `docs/errors.md` for every error code.
