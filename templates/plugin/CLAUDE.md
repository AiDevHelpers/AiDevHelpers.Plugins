# PluginName

An MCP server plugin. Read `llms.txt`, then `docs/api-map.md`.

## Rules

- Replace the sample `GreetingTools` and `GreetingStore`, and their tests, with your own.
- One `[McpPlugin]` class, `partial`; never write `Info`, `GetTools`, `GetPages`, `GetPolicyItems` or `plugin.xml` by hand.
- Every tool has `[Description]` on itself and each caller-supplied parameter, and exactly one of `[SafeTool]` or `[DangerousTool]`.
- Tool names start with `plugin_lower_`.
- Log through `ILogger`. Never write to `Console.Out`: it carries the server's protocol.
- Keep files under `IPluginContext.DataDirectory`; recreate them when missing.
- Secrets are `Secret` settings, never literals or setting files.
- Declare `[PluginCapability]` before using processes or the network.
- A change is done when `dotnet test` passes and `plugins dev src/PluginName.Core/PluginName.Core.csproj` reports OK: it builds, validates and runs `tests/PluginName.Smoke`. Every code it prints is in `docs/errors.md`.
- The `plugins` command is in `.plugins/` (see README). A plugin that requires a contract needs `--provider <provider zip>`.
- Settings and contracts from other plugins: see `docs/api-map.md`.
- Each new tool gets a smoke test; a dangerous one must be named in that test's `Allow`.
