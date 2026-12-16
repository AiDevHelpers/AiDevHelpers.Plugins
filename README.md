# AiDevHelpers.Plugins

A plugin system for .NET MCP servers. A host loads plugins from a folder, each in its own load context, and a plugin adds MCP tools and services by running its `Setup`.

Status: scaffold only. No code yet.

## Planned contents

- Plugin abstractions: `IMcpPlugin`, plugin context, tool category and danger attributes, approval gate and tickets.
- Loader: manifest, per-file hashes, trust record, contract ordering, discovery without loading.
- Gallery client and publisher signing tools.
- Sample plugins: a provider and a consumer.

## Rules

- No reference to McpBridge or any AiDevHelpers host code. Host-specific parts (tray, policy file, installer) stay in the host.
- Public API changes are tracked with a PublicAPI baseline.
- Branch work from `wip`.
