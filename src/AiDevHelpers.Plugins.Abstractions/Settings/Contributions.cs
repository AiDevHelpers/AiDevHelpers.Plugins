using System.Text.Json;
using System.Text.Json.Serialization;

namespace AiDevHelpers.Plugins.Settings;

/// <summary>
/// The version of the descriptor model. It rises only when a change breaks a host that reads descriptors. Titles and descriptions
/// are resource keys of the plugin; a host shows the text as written when the plugin has no such key.
/// </summary>
public static class SettingsModel
{
    /// <summary>The current version.</summary>
    public const int Version = 1;
}

/// <summary>A page of settings.</summary>
public sealed class PageDescriptor
{
    /// <summary>Creates the page.</summary>
    /// <param name="id">The id, unique in the plugin.</param>
    /// <param name="title">The accessible name.</param>
    /// <param name="sections">Its sections.</param>
    [JsonConstructor]
    public PageDescriptor(string id, string title, IReadOnlyList<SectionDescriptor> sections)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(sections);
        Id = id;
        Title = title;
        Sections = sections;
    }

    /// <summary>The id, unique in the plugin.</summary>
    public string Id { get; }

    /// <summary>The accessible name.</summary>
    public string Title { get; }

    /// <summary>Its sections.</summary>
    public IReadOnlyList<SectionDescriptor> Sections { get; }

    /// <summary>Its place among the plugin's pages.</summary>
    public int Order { get; init; }
}

/// <summary>A part of a page. It names settings by key; each is declared once in the plugin's settings.</summary>
public sealed class SectionDescriptor
{
    /// <summary>Creates the section.</summary>
    /// <param name="id">The id, unique in the page.</param>
    /// <param name="title">The accessible name.</param>
    /// <param name="settings">The keys it shows.</param>
    [JsonConstructor]
    public SectionDescriptor(string id, string title, IReadOnlyList<string> settings)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(settings);
        Id = id;
        Title = title;
        Settings = settings;
    }

    /// <summary>The id, unique in the page.</summary>
    public string Id { get; }

    /// <summary>The accessible name.</summary>
    public string Title { get; }

    /// <summary>The keys it shows.</summary>
    public IReadOnlyList<string> Settings { get; }

    /// <summary>Its place on the page.</summary>
    public int Order { get; init; }
}

/// <summary>
/// One row a plugin adds to the policy: a mode for some of its own tools or provided contracts. A level or mode this build does
/// not know reads as the strictest one.
/// </summary>
public sealed class PolicyItemDescriptor
{
    /// <summary>Creates the item.</summary>
    /// <param name="id">The id, unique in the plugin.</param>
    /// <param name="title">The accessible name.</param>
    /// <param name="description">The accessible description.</param>
    /// <param name="defaultMode">The mode before the person chooses one.</param>
    /// <param name="danger">How dangerous what it governs is.</param>
    [JsonConstructor]
    public PolicyItemDescriptor(string id, string title, string description, ToolMode defaultMode, DangerLevel danger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        Id = id;
        Title = title;
        Description = description;
        DefaultMode = Enum.IsDefined(defaultMode) ? defaultMode : ToolMode.Deny;
        Danger = Enum.IsDefined(danger) ? danger : DangerLevel.Critical;
    }

    /// <summary>The id, unique in the plugin.</summary>
    public string Id { get; }

    /// <summary>The accessible name.</summary>
    public string Title { get; }

    /// <summary>The accessible description.</summary>
    public string Description { get; }

    /// <summary>The mode before the person chooses one.</summary>
    [JsonInclude]
    [JsonRequired]
    [JsonConverter(typeof(StrictestModeConverter))]
    public ToolMode DefaultMode { get; private init; }

    /// <summary>How dangerous what it governs is.</summary>
    [JsonInclude]
    [JsonRequired]
    [JsonConverter(typeof(StrictestDangerConverter))]
    public DangerLevel Danger { get; private init; }

    /// <summary>Whether a repo may tighten it; it can never loosen it.</summary>
    public SettingSecurity Security { get; init; } = SettingSecurity.GlobalOnly;

    /// <summary>The plugin's own tools it governs.</summary>
    public IReadOnlyList<string> Tools { get; init; } = [];

    /// <summary>The contracts the plugin provides that it governs.</summary>
    public IReadOnlyList<string> Contracts { get; init; } = [];
}

/// <summary>What an action on a setting did.</summary>
/// <param name="Success">True when it worked.</param>
/// <param name="Message">What to tell the person.</param>
/// <param name="Refresh">True when the shown values should be read again.</param>
public sealed record ActionResult(bool Success, string Message, bool Refresh = false);

/// <summary>Every plugin has this; the list may be empty. It must match the pages plugin.xml declares.</summary>
public interface ISettingsContributor
{
    /// <summary>The plugin's pages.</summary>
    IReadOnlyList<PageDescriptor> GetPages();
}

/// <summary>Runs the Invoke actions of a plugin's settings. The host decides whether the person may.</summary>
public interface ISettingActionHandler
{
    /// <summary>Runs one action.</summary>
    /// <param name="actionId">The id plugin.xml declares.</param>
    /// <param name="cancellationToken">Cancelled when the host stops waiting.</param>
    Task<ActionResult> InvokeAsync(string actionId, CancellationToken cancellationToken);
}

/// <summary>Adds policy rows. They must match the ones plugin.xml declares.</summary>
public interface IPolicyContributor
{
    /// <summary>The plugin's policy rows.</summary>
    IReadOnlyList<PolicyItemDescriptor> GetPolicyItems();
}

internal abstract class StrictestConverter<T>(T strictest) : JsonConverter<T>
    where T : struct, Enum
{
    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
        {
            return reader.TryGetInt32(out var number) && Enum.IsDefined(typeof(T), number) ? (T)Enum.ToObject(typeof(T), number) : strictest;
        }

        if (reader.TokenType != JsonTokenType.String)
        {
            reader.Skip();
            return strictest;
        }

        var text = reader.GetString();
        return Enum.GetNames<T>().Contains(text, StringComparer.Ordinal) ? Enum.Parse<T>(text!) : strictest;
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
}

[System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Created by the serializer from the attribute.")]
internal sealed class StrictestModeConverter() : StrictestConverter<ToolMode>(ToolMode.Deny);

[System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Created by the serializer from the attribute.")]
internal sealed class StrictestDangerConverter() : StrictestConverter<DangerLevel>(DangerLevel.Critical);
