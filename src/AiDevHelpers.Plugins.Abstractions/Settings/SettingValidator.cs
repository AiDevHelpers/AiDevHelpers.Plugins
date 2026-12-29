using System.Globalization;
using System.Text.Json;

namespace AiDevHelpers.Plugins.Settings;

/// <summary>Whether a stored value fits its setting. The loader, the host's status and its command line all use this one rule.</summary>
public static class SettingValidator
{
    /// <summary>The code a host reports for a stored value its setting cannot hold.</summary>
    public const string InvalidValueCode = "PLG300";

    /// <summary>
    /// True when the text (JSON for a list, multi-select or object) is a value the setting can hold. A secret is never a stored value.
    /// </summary>
    public static bool IsValid(SettingDescriptor setting, string value)
    {
        ArgumentNullException.ThrowIfNull(setting);
        ArgumentNullException.ThrowIfNull(value);
        return setting.Kind switch
        {
            SettingKind.Toggle => bool.TryParse(value, out _),
            SettingKind.Number => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                && double.IsFinite(number) && !(number < setting.Min) && !(number > setting.Max),
            SettingKind.Dropdown => IsChoice(setting, value),
            SettingKind.List => IsJson(value, JsonValueKind.Array, item => item.ValueKind == JsonValueKind.String),
            SettingKind.MultiSelect => IsJson(value, JsonValueKind.Array, item => item.ValueKind == JsonValueKind.String && IsChoice(setting, item.GetString()!)),
            SettingKind.Object => IsJson(value, JsonValueKind.Object, null),
            SettingKind.Secret => false,
            _ => true,
        };
    }

    private static bool IsChoice(SettingDescriptor setting, string value) => setting.Choices.Any(c => string.Equals(c.Value, value, StringComparison.Ordinal));

    private static bool IsJson(string value, JsonValueKind kind, Func<JsonElement, bool>? item)
    {
        try
        {
            using var document = JsonDocument.Parse(value);
            return document.RootElement.ValueKind == kind && (item is null || document.RootElement.EnumerateArray().All(item));
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
