# Error codes

Codes are never reused or renumbered.

## plugin.xml (PLG1xx)

| Code | Meaning |
|---|---|
| PLG100 | Not well-formed XML |
| PLG101 | Does not match the schema |
| PLG102 | Newer schema version than the host reads |
| PLG103 | A value cannot be read |
| PLG110 | Supported IDEs do not fit IsIdeBased |
| PLG111 | A supported IDE has no assembly |
| PLG113 | A data entry is declared twice |
| PLG114 | Contracts need SchemaVersion 2 |
| PLG115 | A contract is declared twice |
| PLG116 | A plugin requires a contract it provides |
| PLG117 | A provided contract's assembly is not listed |
| PLG118 | Settings, capabilities or tool details need SchemaVersion 3 |
| PLG119 | A setting breaks a rule; the message names the key and the rule |
| PLG120 | A page, action or policy item breaks a rule; the message says which |

## Setting values (PLG3xx)

| Code | Meaning |
|---|---|
| PLG300 | A stored value its setting cannot hold; the plugin gets the default |

## Running plugins

| Code | Meaning |
|---|---|
| PLG301 | A repo file sets a key that only the global level may set; it is ignored |
| PLG310 | A hosted service could not start, or stopped with an error; the plugin's tools stay |

## Skipped plugins (PLG2xx)

| Code | Reason |
|---|---|
| PLG200 | MissingManifest |
| PLG201 | InvalidManifest |
| PLG202 | NameMismatch |
| PLG203 | DuplicateId |
| PLG204 | ShadowsBuiltIn |
| PLG205 | SafeMode |
| PLG206 | MissingFile |
| PLG207 | HashMismatch |
| PLG208 | UnlistedAssembly |
| PLG209 | MissingReadme |
| PLG210 | ApiVersionMismatch |
| PLG211 | UnreadableFile |
| PLG212 | IdeNotSupported |
| PLG213 | BadEntryPoint |
| PLG214 | IdMismatch |
| PLG215 | SetupFailed |
| PLG216 | ToolMismatch |
| PLG217 | ToolNameTaken |
| PLG218 | NotTrusted |
| PLG219 | DeniedByPolicy |
| PLG220 | MissingContract |
| PLG221 | ContractCycle |
| PLG222 | ContractTaken |
| PLG223 | ContractMismatch |
| PLG224 | ContributionMismatch |

PLG224: no ISettingsContributor, or its pages, policy items or action handler differ from plugin.xml.
