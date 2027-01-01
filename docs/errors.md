# Error codes

Codes are never reused or renumbered once released. `plugins validate` reads this file.

<a id="plg100"></a>

## PLG100: Not well-formed XML

Severity: error
Cause: plugin.xml cannot be parsed.
Fix: Rebuild to generate it again, or fix the XML.
Example: A closing tag is missing.

<a id="plg101"></a>

## PLG101: Does not match the schema

Severity: error
Cause: An element or value is not allowed by plugin.xsd.
Fix: Fix the attribute or XML the message names.
Example: `Level="Huge"` on a tool.

<a id="plg102"></a>

## PLG102: Newer schema version

Severity: error
Cause: plugin.xml is newer than this host reads.
Fix: Update the host, or build with an older SDK.
Example: `SchemaVersion="9"`.

<a id="plg103"></a>

## PLG103: Unreadable value

Severity: error
Cause: A value cannot be read.
Fix: Correct the value the message names.
Example: `Version="one"`.

<a id="plg110"></a>

## PLG110: IDE list does not fit IsIdeBased

Severity: error
Cause: IsIdeBased and SupportedIdes disagree.
Fix: List IDEs only for an IDE based plugin.
Example: `SupportedIdes` with `IsIdeBased = false`.

<a id="plg111"></a>

## PLG111: IDE without assembly

Severity: error
Cause: A supported IDE has no assembly.
Fix: Add a PluginIdeAssembly item for the IDE.
Example: `SupportedIdes = ["vs2026"]` with no PluginIdeAssembly for vs2026.

<a id="plg113"></a>

## PLG113: Data entry twice

Severity: error
Cause: A data entry is declared twice.
Fix: Remove one [PluginData].
Example: Two `[PluginData("notes", ...)]`.

<a id="plg114"></a>

## PLG114: Contracts need a newer schema

Severity: error
Cause: Contracts need SchemaVersion 2.
Fix: Raise SchemaVersion.
Example: `<Provides>` in a SchemaVersion 1 file.

<a id="plg115"></a>

## PLG115: Contract twice

Severity: error
Cause: A contract is declared twice.
Fix: Remove one declaration.
Example: Two `[ProvidesContract("acme.notes", ...)]`.

<a id="plg116"></a>

## PLG116: Requires its own contract

Severity: error
Cause: A plugin requires a contract it provides.
Fix: Remove the [RequiresContract].
Example: Provides and requires `acme.notes`.

<a id="plg117"></a>

## PLG117: Contract assembly not listed

Severity: error
Cause: A provided contract's assembly is not listed.
Fix: Add a PluginContractAssembly item.
Example: `[ProvidesContract]` naming `Notes.Contracts.dll` without the item.

<a id="plg118"></a>

## PLG118: Needs schema 3

Severity: error
Cause: Settings, capabilities or tool details need SchemaVersion 3.
Fix: Raise SchemaVersion.
Example: `<Settings>` in a SchemaVersion 2 file.

<a id="plg119"></a>

## PLG119: Setting breaks a rule

Severity: error
Cause: The message names the setting and the rule.
Fix: Correct the [PluginSetting].
Example: A Choice setting with no `[SettingChoice]`.

<a id="plg120"></a>

## PLG120: Page, action or policy item breaks a rule

Severity: error
Cause: The message says which.
Fix: Correct the attribute it names.
Example: A section naming a setting that does not exist.

<a id="plg200"></a>

## PLG200: MissingManifest

Severity: error
Cause: The folder has no plugin.xml.
Fix: Point at the staged plugin folder.
Example: `plugins validate src`.

<a id="plg201"></a>

## PLG201: InvalidManifest

Severity: error
Cause: plugin.xml was refused.
Fix: See the PLG1xx findings.
Example: plugin.xml with an unknown element.

<a id="plg202"></a>

## PLG202: NameMismatch

Severity: error
Cause: The folder or zip name is not the plugin Name.
Fix: Rename it to the plugin Name.
Example: `Notes-1.0.0.zip` extracted into a folder `notes`.

<a id="plg203"></a>

## PLG203: DuplicateId

Severity: error
Cause: Two plugins have one id.
Fix: Remove one.
Example: The same plugin in two folders.

<a id="plg204"></a>

## PLG204: ShadowsBuiltIn

Severity: error
Cause: A user plugin uses a built-in plugin's id.
Fix: Choose another id.
Example: A user plugin with id `aidevhelpers.lint`.

<a id="plg205"></a>

## PLG205: SafeMode

Severity: warning
Cause: The host is in safe mode.
Fix: Restart the host normally.
Example: The server started with safe mode on.

<a id="plg206"></a>

## PLG206: MissingFile

Severity: error
Cause: A listed assembly is not there.
Fix: Rebuild the plugin.
Example: A deleted `Notes.Common.dll`.

<a id="plg207"></a>

## PLG207: HashMismatch

Severity: error
Cause: A file changed after plugin.xml was written.
Fix: Rebuild the plugin.
Example: A DLL rebuilt after packaging.

<a id="plg208"></a>

## PLG208: UnlistedAssembly

Severity: error
Cause: A DLL is not in plugin.xml.
Fix: Remove it, or rebuild the plugin.
Example: A DLL copied into the folder by hand.

<a id="plg209"></a>

## PLG209: MissingReadme

Severity: error
Cause: README.md is not there.
Fix: Add README.md to the project.
Example: A folder without README.md.

<a id="plg210"></a>

## PLG210: ApiVersionMismatch

Severity: error
Cause: The plugin is built for another plugin API.
Fix: Build against the host's Abstractions.
Example: A plugin built for ApiVersion 2 on a version 1 host.

<a id="plg211"></a>

## PLG211: UnreadableFile

Severity: error
Cause: A file cannot be read.
Fix: Check the file and its permissions.
Example: A locked assembly.

<a id="plg212"></a>

## PLG212: IdeNotSupported

Severity: error
Cause: The plugin does not support this IDE.
Fix: Add the IDE, or use FallbackBehavior Standalone.
Example: A vs2026-only plugin in VS Code.

<a id="plg213"></a>

## PLG213: BadEntryPoint

Severity: error
Cause: Core does not have exactly one plugin class.
Fix: Keep one [McpPlugin] class.
Example: Two public classes implementing IMcpPlugin.

<a id="plg214"></a>

## PLG214: IdMismatch

Severity: error
Cause: Code and plugin.xml give different ids.
Fix: Rebuild the plugin.
Example: The id changed in code without a rebuild.

<a id="plg215"></a>

## PLG215: SetupFailed

Severity: error
Cause: Loading or Setup threw.
Fix: Fix the exception in the message.
Example: `Setup` throwing InvalidOperationException.

<a id="plg216"></a>

## PLG216: ToolMismatch

Severity: error
Cause: Registered, described and listed tools differ.
Fix: Register every [McpServerToolType] class in Setup.
Example: `[McpServerToolType]` class never passed to `AddToolType`.

<a id="plg217"></a>

## PLG217: ToolNameTaken

Severity: error
Cause: Another tool has the name.
Fix: Prefix tool names with the plugin's name.
Example: A tool named `build`.

<a id="plg218"></a>

## PLG218: NotTrusted

Severity: warning
Cause: The plugin is not trusted at this version.
Fix: Trust it with the host's plugins command.
Example: A new version not yet trusted.

<a id="plg219"></a>

## PLG219: DeniedByPolicy

Severity: warning
Cause: Policy does not allow the plugin.
Fix: Allow it in the policy.
Example: Policy set to Deny.

<a id="plg220"></a>

## PLG220: MissingContract

Severity: error
Cause: No plugin provides a required contract.
Fix: Install the provider, or make it optional.
Example: `[RequiresContract("acme.notes", "1.0")]` with no provider installed.

<a id="plg221"></a>

## PLG221: ContractCycle

Severity: error
Cause: Plugins require each other.
Fix: Break the cycle.
Example: A requires B and B requires A.

<a id="plg222"></a>

## PLG222: ContractTaken

Severity: error
Cause: Another plugin provides the contract.
Fix: Choose the provider in the host.
Example: Two plugins providing `acme.notes`.

<a id="plg223"></a>

## PLG223: ContractMismatch

Severity: error
Cause: The code does not offer what plugin.xml says.
Fix: Call ProvideContract for every [ProvidesContract].
Example: `[ProvidesContract]` without `ProvideContract` in Setup.

<a id="plg224"></a>

## PLG224: ContributionMismatch

Severity: error
Cause: Pages, policy items or action handler differ from plugin.xml.
Fix: Generate them from attributes; implement ISettingActionHandler for actions.
Example: A `[SettingButton]` without ISettingActionHandler.

<a id="plg300"></a>

## PLG300: Invalid setting value

Severity: warning
Cause: A stored value its setting cannot hold; the default is used.
Fix: Set the value again.
Example: `"retries": "many"` for a Number setting.

<a id="plg301"></a>

## PLG301: Global-only key in a repo file

Severity: warning
Cause: A repo file sets a key only the global level may set; it is ignored.
Fix: Set it at global level.
Example: A repo file setting a GlobalOnly key.

<a id="plg310"></a>

## PLG310: Hosted service failed

Severity: warning
Cause: A hosted service could not start or stopped; the tools stay.
Fix: Read the plugin's log.
Example: `StartAsync` throwing.

<a id="plg400"></a>

## PLG400: Hand-written plugin.xml

Severity: error
Cause: The project generates plugin.xml and also holds one.
Fix: Delete the hand-written file.
Example: A plugin.xml beside the Core csproj.

<a id="plg401"></a>

## PLG401: Staging failed

Severity: error
Cause: The plugin folder could not be built.
Fix: Fix what the message names.
Example: Two assemblies of the same name.

<a id="plg410"></a>

## PLG410: Plugin class shape

Severity: error
Cause: The [McpPlugin] class is not a plain partial class.
Fix: Make it partial, not nested or generic.
Example: `public sealed class NotesPlugin` without `partial`.

<a id="plg411"></a>

## PLG411: Hand-written generated member

Severity: error
Cause: Info, GetTools, GetPages or GetPolicyItems is written by hand.
Fix: Delete it.
Example: A hand-written `Info` property.

<a id="plg412"></a>

## PLG412: Tool marks

Severity: error
Cause: A tool has neither or both of [SafeTool] and [DangerousTool].
Fix: Mark it with one.
Example: A tool with neither `[SafeTool]` nor `[DangerousTool]`.

<a id="plg413"></a>

## PLG413: Tool category

Severity: error
Cause: A tool names another category than the plugin id.
Fix: Remove the [ToolCategory].
Example: `[ToolCategory("other")]` on a tool.

<a id="plg414"></a>

## PLG414: Two plugin classes

Severity: error
Cause: More than one [McpPlugin] class.
Fix: Keep one.
Example: Two `[McpPlugin]` classes.

<a id="plg415"></a>

## PLG415: Dangerous at None

Severity: error
Cause: [DangerousTool] has level None.
Fix: Use [SafeTool].
Example: `[DangerousTool(DangerLevel.None)]`.

<a id="plg417"></a>

## PLG417: Unknown setting or page

Severity: error
Cause: An attribute names a setting or page that is not declared.
Fix: Declare it, or correct the name.
Example: `[SettingsSection]` naming an undeclared page.

<a id="plg500"></a>

## PLG500: Writes to standard output

Severity: warning
Cause: stdout carries the server's protocol.
Fix: Log through ILogger.
Example: `Console.WriteLine("done")`.

<a id="plg501"></a>

## PLG501: Tool without description

Severity: error
Cause: A tool has no [Description].
Fix: Say what the tool does.
Example: `[McpServerTool]` without `[Description]`.

<a id="plg502"></a>

## PLG502: Parameter without description

Severity: warning
Cause: A tool parameter has no [Description].
Fix: Describe it.
Example: `string name` without `[Description]`.

<a id="plg503"></a>

## PLG503: Process use not declared

Severity: warning
Cause: The plugin uses processes without the capability.
Fix: Add [PluginCapability(PluginCapability.Process)].
Example: `Process.Start("git")`.

<a id="plg504"></a>

## PLG504: Network use not declared

Severity: warning
Cause: The plugin uses the network without the capability.
Fix: Add [PluginCapability(PluginCapability.Network)].
Example: `new HttpClient()`.

<a id="plg505"></a>

## PLG505: Self-made ApprovalTicket

Severity: warning
Cause: The host refuses tickets it did not issue.
Fix: Ask IContractApprovals.
Example: `new ApprovalTicket("x")`.

<a id="plg506"></a>

## PLG506: Secret-looking text

Severity: info
Cause: A literal looks like a key or token.
Fix: Use a Secret setting.
Example: `"ghp_..."` in source.

<a id="plg520"></a>

## PLG520: Description too long

Severity: error
Cause: A tool description is over 1024 characters.
Fix: Shorten it.
Example: A 2000 character description.

<a id="plg521"></a>

## PLG521: Tool list too large

Severity: warning
Cause: The estimate is over 4000 tokens; over 8000 is an error.
Fix: Shorten descriptions or split the plugin.
Example: 40 tools with long descriptions.

<a id="plg522"></a>

## PLG522: Slow Setup

Severity: warning
Cause: Setup took more than a second.
Fix: Move work into a hosted service or the first call.
Example: `Thread.Sleep(2000)` in Setup.

<a id="plg523"></a>

## PLG523: Load timed out

Severity: error
Cause: Loading did not finish within 10 seconds.
Fix: Do not block in constructors or Setup.
Example: Waiting on a network call in Setup.

<a id="plg524"></a>

## PLG524: Load crashed

Severity: error
Cause: The load process ended without a result.
Fix: Find the crash or exit call in startup code.
Example: `Environment.Exit` in Setup.

<a id="plg525"></a>

## PLG525: Provider not given

Severity: warning
Cause: A required contract's provider was not passed; nothing was loaded.
Fix: Pass --provider.
Example: Validating a consumer without its provider.

<a id="plg526"></a>

## PLG526: Documents

Severity: error
Cause: README is empty, or CHANGELOG has no entry for the version.
Fix: Write them.
Example: No `## 1.0.0` entry for version 1.0.0.

<a id="plg527"></a>

## PLG527: Build failed

Severity: error
Cause: The project did not build to one staged plugin.
Fix: Fix the build.
Example: A compile error.

<a id="plg530"></a>

## PLG530: No smoke tests

Severity: error
Cause: The smoke project is missing or has no [PluginSmokeTest] method.
Fix: Add tests/<Name>.Smoke with at least one.
Example: A smoke project with only helper classes.

<a id="plg531"></a>

## PLG531: Smoke test failed

Severity: error
Cause: A smoke test threw, a tool reported an error or the test ran too long.
Fix: Fix the tool or the test.
Example: A tool throwing McpException.

<a id="plg532"></a>

## PLG532: Dangerous call denied

Severity: error
Cause: A smoke test called a dangerous tool it did not allow; the tool did not run.
Fix: Add the tool to Allow if the test means it.
Example: `ctx.CallToolAsync("notes_delete")` without `Allow`.

<a id="plg533"></a>

## PLG533: Smoke project invalid

Severity: error
Cause: It does not build, references the plugin, or a test has the wrong signature.
Fix: Reference only the testing package and write public static Task methods.
Example: A ProjectReference to the Core project.

<a id="plg225"></a>

## PLG225: HostContractNotForUserPlugins

Severity: error
Cause: A user or dev plugin requires a host contract (`aidevhelpers.` namespace). Only built-in plugins may use one.
Fix: Remove the host contract from the plugin, or ship the plugin as a built-in.
Example: `<Contract Id="aidevhelpers.elevation" Range="1.0" />` in a user plugin's Requires.

<a id="plg226"></a>

## PLG226: HostContractNotImplemented

Severity: error
Cause: A built-in plugin requires a host contract the host does not offer at a version the plugin accepts.
Fix: Wait for the host version that offers it, or widen the required range.
Example: `<Contract Id="aidevhelpers.model" Range="1.0" />` before the host offers model access.

<a id="plg121"></a>

## PLG121: Time limit out of range

Severity: error
Cause: A tool's TimeLimitSeconds is not a whole number from 1 to 1800.
Fix: Use a whole number of seconds from 1 to 1800, or leave it out for the 2-minute default.
Example: `TimeLimitSeconds="7200"` on a tool.

<a id="plg122"></a>

## PLG122: Provides a host contract

Severity: error
Cause: A plugin provides a contract id in the host's namespace (`aidevhelpers.`).
Fix: Rename the contract. Only the host provides host contracts.
Example: `<Contract Id="aidevhelpers.elevation" />` under Provides.

<a id="plg123"></a>

## PLG123: Schema 4 field in an older schema

Severity: error
Cause: A time limit, a replaced category, a model capability or a host contract is used in a file with SchemaVersion below 4.
Fix: Raise SchemaVersion to 4.
Example: `TimeLimitSeconds` on a tool in a SchemaVersion 3 file.

<a id="plg124"></a>

## PLG124: Unknown model capability

Severity: error
Cause: ModelCapability is not a value the host knows.
Fix: Use one of the listed values, or leave the attribute out.
Example: `ModelCapability="Vision"` on the plugin root.
