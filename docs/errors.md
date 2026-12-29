# Error codes

Codes are never reused or renumbered once released. `plugins validate` reads this file.

<a id="plg100"></a>

## PLG100: Not well-formed XML

Severity: error
Cause: plugin.xml cannot be parsed.
Fix: Rebuild to generate it again, or fix the XML.

<a id="plg101"></a>

## PLG101: Does not match the schema

Severity: error
Cause: An element or value is not allowed by plugin.xsd.
Fix: Fix the attribute or XML the message names.

<a id="plg102"></a>

## PLG102: Newer schema version

Severity: error
Cause: plugin.xml is newer than this host reads.
Fix: Update the host, or build with an older SDK.

<a id="plg103"></a>

## PLG103: Unreadable value

Severity: error
Cause: A value cannot be read.
Fix: Correct the value the message names.

<a id="plg110"></a>

## PLG110: IDE list does not fit IsIdeBased

Severity: error
Cause: IsIdeBased and SupportedIdes disagree.
Fix: List IDEs only for an IDE based plugin.

<a id="plg111"></a>

## PLG111: IDE without assembly

Severity: error
Cause: A supported IDE has no assembly.
Fix: Add a PluginIdeAssembly item for the IDE.

<a id="plg113"></a>

## PLG113: Data entry twice

Severity: error
Cause: A data entry is declared twice.
Fix: Remove one [PluginData].

<a id="plg114"></a>

## PLG114: Contracts need a newer schema

Severity: error
Cause: Contracts need SchemaVersion 2.
Fix: Raise SchemaVersion.

<a id="plg115"></a>

## PLG115: Contract twice

Severity: error
Cause: A contract is declared twice.
Fix: Remove one declaration.

<a id="plg116"></a>

## PLG116: Requires its own contract

Severity: error
Cause: A plugin requires a contract it provides.
Fix: Remove the [RequiresContract].

<a id="plg117"></a>

## PLG117: Contract assembly not listed

Severity: error
Cause: A provided contract's assembly is not listed.
Fix: Add a PluginContractAssembly item.

<a id="plg118"></a>

## PLG118: Needs schema 3

Severity: error
Cause: Settings, capabilities or tool details need SchemaVersion 3.
Fix: Raise SchemaVersion.

<a id="plg119"></a>

## PLG119: Setting breaks a rule

Severity: error
Cause: The message names the setting and the rule.
Fix: Correct the [PluginSetting].

<a id="plg120"></a>

## PLG120: Page, action or policy item breaks a rule

Severity: error
Cause: The message says which.
Fix: Correct the attribute it names.

<a id="plg200"></a>

## PLG200: MissingManifest

Severity: error
Cause: The folder has no plugin.xml.
Fix: Point at the staged plugin folder.

<a id="plg201"></a>

## PLG201: InvalidManifest

Severity: error
Cause: plugin.xml was refused.
Fix: See the PLG1xx findings.

<a id="plg202"></a>

## PLG202: NameMismatch

Severity: error
Cause: The folder or zip name is not the plugin Name.
Fix: Rename it to the plugin Name.

<a id="plg203"></a>

## PLG203: DuplicateId

Severity: error
Cause: Two plugins have one id.
Fix: Remove one.

<a id="plg204"></a>

## PLG204: ShadowsBuiltIn

Severity: error
Cause: A user plugin uses a built-in plugin's id.
Fix: Choose another id.

<a id="plg205"></a>

## PLG205: SafeMode

Severity: warning
Cause: The host is in safe mode.
Fix: Restart the host normally.

<a id="plg206"></a>

## PLG206: MissingFile

Severity: error
Cause: A listed assembly is not there.
Fix: Rebuild the plugin.

<a id="plg207"></a>

## PLG207: HashMismatch

Severity: error
Cause: A file changed after plugin.xml was written.
Fix: Rebuild the plugin.

<a id="plg208"></a>

## PLG208: UnlistedAssembly

Severity: error
Cause: A DLL is not in plugin.xml.
Fix: Remove it, or rebuild the plugin.

<a id="plg209"></a>

## PLG209: MissingReadme

Severity: error
Cause: README.md is not there.
Fix: Add README.md to the project.

<a id="plg210"></a>

## PLG210: ApiVersionMismatch

Severity: error
Cause: The plugin is built for another plugin API.
Fix: Build against the host's Abstractions.

<a id="plg211"></a>

## PLG211: UnreadableFile

Severity: error
Cause: A file cannot be read.
Fix: Check the file and its permissions.

<a id="plg212"></a>

## PLG212: IdeNotSupported

Severity: error
Cause: The plugin does not support this IDE.
Fix: Add the IDE, or use FallbackBehavior Standalone.

<a id="plg213"></a>

## PLG213: BadEntryPoint

Severity: error
Cause: Core does not have exactly one plugin class.
Fix: Keep one [McpPlugin] class.

<a id="plg214"></a>

## PLG214: IdMismatch

Severity: error
Cause: Code and plugin.xml give different ids.
Fix: Rebuild the plugin.

<a id="plg215"></a>

## PLG215: SetupFailed

Severity: error
Cause: Loading or Setup threw.
Fix: Fix the exception in the message.

<a id="plg216"></a>

## PLG216: ToolMismatch

Severity: error
Cause: Registered, described and listed tools differ.
Fix: Register every [McpServerToolType] class in Setup.

<a id="plg217"></a>

## PLG217: ToolNameTaken

Severity: error
Cause: Another tool has the name.
Fix: Prefix tool names with the plugin's name.

<a id="plg218"></a>

## PLG218: NotTrusted

Severity: warning
Cause: The plugin is not trusted at this version.
Fix: Trust it with the host's plugins command.

<a id="plg219"></a>

## PLG219: DeniedByPolicy

Severity: warning
Cause: Policy does not allow the plugin.
Fix: Allow it in the policy.

<a id="plg220"></a>

## PLG220: MissingContract

Severity: error
Cause: No plugin provides a required contract.
Fix: Install the provider, or make it optional.

<a id="plg221"></a>

## PLG221: ContractCycle

Severity: error
Cause: Plugins require each other.
Fix: Break the cycle.

<a id="plg222"></a>

## PLG222: ContractTaken

Severity: error
Cause: Another plugin provides the contract.
Fix: Choose the provider in the host.

<a id="plg223"></a>

## PLG223: ContractMismatch

Severity: error
Cause: The code does not offer what plugin.xml says.
Fix: Call ProvideContract for every [ProvidesContract].

<a id="plg224"></a>

## PLG224: ContributionMismatch

Severity: error
Cause: Pages, policy items or action handler differ from plugin.xml.
Fix: Generate them from attributes; implement ISettingActionHandler for actions.

<a id="plg300"></a>

## PLG300: Invalid setting value

Severity: warning
Cause: A stored value its setting cannot hold; the default is used.
Fix: Set the value again.

<a id="plg301"></a>

## PLG301: Global-only key in a repo file

Severity: warning
Cause: A repo file sets a key only the global level may set; it is ignored.
Fix: Set it at global level.

<a id="plg310"></a>

## PLG310: Hosted service failed

Severity: warning
Cause: A hosted service could not start or stopped; the tools stay.
Fix: Read the plugin's log.

<a id="plg400"></a>

## PLG400: Hand-written plugin.xml

Severity: error
Cause: The project generates plugin.xml and also holds one.
Fix: Delete the hand-written file.

<a id="plg401"></a>

## PLG401: Staging failed

Severity: error
Cause: The plugin folder could not be built.
Fix: Fix what the message names.

<a id="plg410"></a>

## PLG410: Plugin class shape

Severity: error
Cause: The [McpPlugin] class is not a plain partial class.
Fix: Make it partial, not nested or generic.

<a id="plg411"></a>

## PLG411: Hand-written generated member

Severity: error
Cause: Info, GetTools, GetPages or GetPolicyItems is written by hand.
Fix: Delete it.

<a id="plg412"></a>

## PLG412: Tool marks

Severity: error
Cause: A tool has neither or both of [SafeTool] and [DangerousTool].
Fix: Mark it with one.

<a id="plg413"></a>

## PLG413: Tool category

Severity: error
Cause: A tool names another category than the plugin id.
Fix: Remove the [ToolCategory].

<a id="plg414"></a>

## PLG414: Two plugin classes

Severity: error
Cause: More than one [McpPlugin] class.
Fix: Keep one.

<a id="plg415"></a>

## PLG415: Dangerous at None

Severity: error
Cause: [DangerousTool] has level None.
Fix: Use [SafeTool].

<a id="plg417"></a>

## PLG417: Unknown setting or page

Severity: error
Cause: An attribute names a setting or page that is not declared.
Fix: Declare it, or correct the name.

<a id="plg500"></a>

## PLG500: Writes to standard output

Severity: warning
Cause: stdout carries the server's protocol.
Fix: Log through ILogger.

<a id="plg501"></a>

## PLG501: Tool without description

Severity: error
Cause: A tool has no [Description].
Fix: Say what the tool does.

<a id="plg502"></a>

## PLG502: Parameter without description

Severity: warning
Cause: A tool parameter has no [Description].
Fix: Describe it.

<a id="plg503"></a>

## PLG503: Process use not declared

Severity: warning
Cause: The plugin uses processes without the capability.
Fix: Add [PluginCapability(PluginCapability.Process)].

<a id="plg504"></a>

## PLG504: Network use not declared

Severity: warning
Cause: The plugin uses the network without the capability.
Fix: Add [PluginCapability(PluginCapability.Network)].

<a id="plg505"></a>

## PLG505: Self-made ApprovalTicket

Severity: warning
Cause: The host refuses tickets it did not issue.
Fix: Ask IContractApprovals.

<a id="plg506"></a>

## PLG506: Secret-looking text

Severity: info
Cause: A literal looks like a key or token.
Fix: Use a Secret setting.

<a id="plg520"></a>

## PLG520: Description too long

Severity: error
Cause: A tool description is over 1024 characters.
Fix: Shorten it.

<a id="plg521"></a>

## PLG521: Tool list too large

Severity: warning
Cause: The estimate is over 4000 tokens; over 8000 is an error.
Fix: Shorten descriptions or split the plugin.

<a id="plg522"></a>

## PLG522: Slow Setup

Severity: warning
Cause: Setup took more than a second.
Fix: Move work into a hosted service or the first call.

<a id="plg523"></a>

## PLG523: Load timed out

Severity: error
Cause: Loading did not finish within 10 seconds.
Fix: Do not block in constructors or Setup.

<a id="plg524"></a>

## PLG524: Load crashed

Severity: error
Cause: The load process ended without a result.
Fix: Find the crash or exit call in startup code.

<a id="plg525"></a>

## PLG525: Provider not given

Severity: warning
Cause: A required contract's provider was not passed; nothing was loaded.
Fix: Pass --provider.

<a id="plg526"></a>

## PLG526: Documents

Severity: error
Cause: README is empty, or CHANGELOG has no entry for the version.
Fix: Write them.

<a id="plg527"></a>

## PLG527: Build failed

Severity: error
Cause: The project did not build to one staged plugin.
Fix: Fix the build.
