namespace AiDevHelpers.Plugins.Manifest;

/// <summary>The kind of model access a plugin needs from the host (schema 4).</summary>
public enum ModelCapability
{
    /// <summary>No model access.</summary>
    None,

    /// <summary>Text completion: a system and a user text in, a reply out.</summary>
    Completion,
}

/// <summary>What a plugin is for. Numbers are fixed and only ever added; a type this build does not know reads as <see cref="Unknown"/>.</summary>
public enum PluginType
{
    /// <summary>A type this build does not know.</summary>
    Unknown = 0,

    /// <summary>A type with no base.</summary>
    Other = 1,

    /// <summary>Edits files.</summary>
    FileEditor = 2,

    /// <summary>Writes code.</summary>
    CodeWriter = 3,

    /// <summary>Runs tests.</summary>
    TestRunner = 4,

    /// <summary>Runs builds.</summary>
    BuildRunner = 5,

    /// <summary>Debugs.</summary>
    Debugger = 6,

    /// <summary>Source control.</summary>
    SourceControl = 7,

    /// <summary>Terminal sessions.</summary>
    Terminal = 8,

    /// <summary>Containers.</summary>
    Container = 9,

    /// <summary>Windows Subsystem for Linux.</summary>
    Wsl = 10,

    /// <summary>Secrets.</summary>
    Secrets = 11,

    /// <summary>Elevation.</summary>
    Elevation = 12,

    /// <summary>Logging.</summary>
    Logging = 13,

    /// <summary>Context cleaning.</summary>
    ContextCleaner = 14,

    /// <summary>Instruction injection.</summary>
    InstructionInjector = 15,

    /// <summary>Provides skills.</summary>
    SkillProvider = 16,

    /// <summary>Provides models.</summary>
    ModelProvider = 17,

    /// <summary>Quality gates.</summary>
    Gate = 18,

    /// <summary>.NET tools.</summary>
    DotNetTools = 19,

    /// <summary>Lint and localization.</summary>
    QualityTools = 20,

    /// <summary>Error tools.</summary>
    ErrorTools = 21,

    /// <summary>Bookmarks.</summary>
    Bookmark = 22,

    /// <summary>Markdown helpers.</summary>
    MarkdownHelper = 23,

    /// <summary>IDE tools.</summary>
    IdeTools = 24,

    /// <summary>Provides routes.</summary>
    RouteProvider = 25,

    /// <summary>Provides settings.</summary>
    SettingsProvider = 26,

    /// <summary>Dogfooding.</summary>
    Dogfood = 27,

    /// <summary>Plugin authoring.</summary>
    Author = 28,

    /// <summary>A sample.</summary>
    Sample = 29,
}

/// <summary>What a plugin does when the active IDE is not one it lists.</summary>
public enum IdeFallback
{
    /// <summary>Runs its own IDE-free implementation.</summary>
    Standalone = 0,

    /// <summary>Is not supported there; the support matrix names alternatives.</summary>
    NotSupported = 1,
}

/// <summary>What a data folder entry holds.</summary>
public enum DataEntryKind
{
    /// <summary>Scratch files.</summary>
    Temp = 0,

    /// <summary>A cache that can be rebuilt.</summary>
    Cache = 1,

    /// <summary>State the plugin keeps.</summary>
    State = 2,

    /// <summary>A generated key.</summary>
    Key = 3,
}

/// <summary>How a missing data entry is made again.</summary>
public enum DataRebuild
{
    /// <summary>Create it empty.</summary>
    CreateEmpty = 0,

    /// <summary>Run the plugin's rebuild step.</summary>
    RunRebuildStep = 1,

    /// <summary>Generate a new key.</summary>
    RegenerateKey = 2,

    /// <summary>Ask the person to enter it again.</summary>
    AskUser = 3,
}
