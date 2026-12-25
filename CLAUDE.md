# AiDevHelpers.Plugins

## Branches

All new work branches from `wip`. Finished work is merged into local `wip`. Push the unit's own branch; push `wip` only when the user says so. Do not merge into `main` without approval. License: MIT (`LICENSE`).

## Rules

- Nothing here may reference McpBridge or other host code; hosts consume this repo, never the reverse.
- Abstractions target net10.0 and depend only on Microsoft.Extensions.{DependencyInjection,Configuration,Logging}.Abstractions (and ModelContextProtocol once a type needs it).
- Public API changes go through the PublicAPI baseline files.
- Tests first for every unit; one linter and one formatter.
