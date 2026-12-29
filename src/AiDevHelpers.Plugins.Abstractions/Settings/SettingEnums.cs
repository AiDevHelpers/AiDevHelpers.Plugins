using System.Text.Json;
using System.Text.Json.Serialization;

namespace AiDevHelpers.Plugins.Settings;

/// <summary>How a setting is shown and what it holds. Numbers are fixed and only ever added.</summary>
[JsonConverter(typeof(TolerantEnumConverter<SettingKind>))]
public enum SettingKind
{
    /// <summary>A kind this build does not know.</summary>
    Unknown = 0,

    /// <summary>On or off.</summary>
    Toggle = 1,

    /// <summary>Free text.</summary>
    Text = 2,

    /// <summary>A number.</summary>
    Number = 3,

    /// <summary>One of the choices.</summary>
    Dropdown = 4,

    /// <summary>Any of the choices.</summary>
    MultiSelect = 5,

    /// <summary>A list of text.</summary>
    List = 6,

    /// <summary>A file or folder path.</summary>
    Path = 7,

    /// <summary>A secret; never stored in the settings file.</summary>
    Secret = 8,

    /// <summary>Runs an action.</summary>
    Button = 9,

    /// <summary>Text only.</summary>
    Label = 10,

    /// <summary>A link.</summary>
    Link = 11,

    /// <summary>A structured value.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1720:Identifier contains type name", Justification = "The plan's name for the kind.")]
    Object = 12,
}

/// <summary>Where a setting may be set.</summary>
[JsonConverter(typeof(TolerantEnumConverter<SettingScopeMode>))]
public enum SettingScopeMode
{
    /// <summary>A scope this build does not know.</summary>
    Unknown = 0,

    /// <summary>The global file only.</summary>
    GlobalOnly = 1,

    /// <summary>A repo file only.</summary>
    RepoOnly = 2,

    /// <summary>Global, with a repo override.</summary>
    GlobalAndRepo = 3,
}

/// <summary>The user interfaces that show a setting. Unknown bits are kept.</summary>
[Flags]
public enum SettingSurfaces
{
    /// <summary>No interface.</summary>
    None = 0,

    /// <summary>The tray.</summary>
    Tray = 1,

    /// <summary>Visual Studio.</summary>
    VisualStudio = 2,

    /// <summary>VS Code.</summary>
    VsCode = 4,

    /// <summary>The command line.</summary>
    Cli = 8,
}

/// <summary>What an action on a setting does.</summary>
[JsonConverter(typeof(TolerantEnumConverter<SettingActionKind>))]
public enum SettingActionKind
{
    /// <summary>A kind this build does not know.</summary>
    Unknown = 0,

    /// <summary>Runs plugin code.</summary>
    Invoke = 1,

    /// <summary>Opens a page.</summary>
    Navigate = 2,
}

/// <summary>Whether a repo may change a setting that guards something.</summary>
[JsonConverter(typeof(TolerantEnumConverter<SettingSecurity>))]
public enum SettingSecurity
{
    /// <summary>A rule this build does not know; a host treats it as global only.</summary>
    Unknown = 0,

    /// <summary>Not a security setting.</summary>
    None = 1,

    /// <summary>A repo cannot change it.</summary>
    GlobalOnly = 2,

    /// <summary>A repo may only tighten it: a toggle may only turn on, a dropdown may only move to a later choice.</summary>
    TightenOnly = 3,
}

// A newer plugin or host may write a name or number this build lacks; it must read as Unknown, not fail.
[System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Created by the serializer from the attribute.")]
internal sealed class TolerantEnumConverter<T> : JsonConverter<T>
    where T : struct, Enum
{
    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
        {
            return reader.TryGetInt32(out var number) && Enum.IsDefined(typeof(T), number) ? (T)Enum.ToObject(typeof(T), number) : default;
        }

        if (reader.TokenType != JsonTokenType.String)
        {
            reader.Skip();
            return default;
        }

        var text = reader.GetString();
        return Enum.GetNames<T>().Contains(text, StringComparer.Ordinal) ? Enum.Parse<T>(text!) : default;
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
}
