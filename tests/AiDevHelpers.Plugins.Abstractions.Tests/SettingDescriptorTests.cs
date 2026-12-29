using System.Text.Json;
using AiDevHelpers.Plugins.Settings;
using Xunit;

namespace AiDevHelpers.Plugins.Abstractions.Tests;

public sealed class SettingDescriptorTests
{
    [Fact]
    public void EveryEnumNumberIsFixed()
    {
        Assert.Equal(
            ["Unknown=0", "Toggle=1", "Text=2", "Number=3", "Dropdown=4", "MultiSelect=5", "List=6", "Path=7", "Secret=8", "Button=9", "Label=10", "Link=11", "Object=12"],
            Numbers<SettingKind>());
        Assert.Equal(["Unknown=0", "GlobalOnly=1", "RepoOnly=2", "GlobalAndRepo=3"], Numbers<SettingScopeMode>());
        Assert.Equal(["None=0", "Tray=1", "VisualStudio=2", "VsCode=4", "Cli=8"], Numbers<SettingSurfaces>());
        Assert.Equal(["Unknown=0", "Invoke=1", "Navigate=2"], Numbers<SettingActionKind>());
        Assert.Equal(["Unknown=0", "None=1", "GlobalOnly=2", "TightenOnly=3"], Numbers<SettingSecurity>());
    }

    [Fact]
    public void ADescriptorSurvivesAJsonRoundTrip()
    {
        var descriptor = new SettingDescriptor("behavior", SettingKind.Dropdown, "Behavior", "How it behaves.")
        {
            Default = "quiet",
            Scope = SettingScopeMode.RepoOnly,
            Choices = [new SettingChoice("quiet", "Quiet"), new SettingChoice("loud", "Loud")],
            Min = 1,
            Max = 5,
            Group = "main",
            Order = 2,
            Advanced = true,
            VisibleWhen = new SettingCondition("enabled", "true"),
            Reloadable = false,
            Surfaces = SettingSurfaces.Tray | SettingSurfaces.Cli,
            Actions = [new SettingAction("reset", SettingActionKind.Invoke, "Reset", "Restores it.")],
            Security = SettingSecurity.TightenOnly,
        };

        var json = JsonSerializer.Serialize(descriptor);
        var read = JsonSerializer.Deserialize<SettingDescriptor>(json)!;

        Assert.Equal(json, JsonSerializer.Serialize(read));
        Assert.Equal(SettingKind.Dropdown, read.Kind);
        Assert.Equal("loud", read.Choices[1].Value);
        Assert.Equal("reset", read.Actions[0].Id);
    }

    [Theory]
    [InlineData("\"Holographic\"")]
    [InlineData("99")]
    public void AnEnumValueThisBuildDoesNotKnowReadsAsUnknown(string value)
    {
        var json = $$"""{"Key":"k","Kind":{{value}},"Title":"t","Description":"d","Scope":{{value}},"Security":{{value}}}""";

        var read = JsonSerializer.Deserialize<SettingDescriptor>(json)!;

        Assert.Equal(SettingKind.Unknown, read.Kind);
        Assert.Equal(SettingScopeMode.Unknown, read.Scope);
        Assert.Equal(SettingSecurity.Unknown, read.Security);
    }

    [Theory]
    [InlineData("", "Title", "Description")]
    [InlineData("key", " ", "Description")]
    [InlineData("key", "Title", "")]
    public void ADescriptorCannotLackItsKeyOrAccessibleText(string key, string title, string description)
        => Assert.ThrowsAny<ArgumentException>(() => new SettingDescriptor(key, SettingKind.Text, title, description));

    [Fact]
    public void OnlyTheSecretKindIsSecret()
    {
        Assert.True(new SettingDescriptor("token", SettingKind.Secret, "Token", "A token.").IsSecret);
        Assert.False(new SettingDescriptor("name", SettingKind.Text, "Name", "A name.").IsSecret);
    }

    private static string[] Numbers<T>()
        where T : struct, Enum
        => [.. Enum.GetValues<T>().Select(v => $"{v}={Convert.ToInt32(v, System.Globalization.CultureInfo.InvariantCulture)}")];
}
