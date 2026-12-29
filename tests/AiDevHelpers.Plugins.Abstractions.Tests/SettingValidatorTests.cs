using AiDevHelpers.Plugins.Settings;
using Xunit;

namespace AiDevHelpers.Plugins.Abstractions.Tests;

public sealed class SettingValidatorTests
{
    private static SettingDescriptor Make(SettingKind kind) => new("k", kind, "K", "A k.")
    {
        Min = 1,
        Max = 5,
        Choices = [new("a", "A"), new("b", "B")],
    };

    [Theory]
    [InlineData(SettingKind.Toggle, "true", true)]
    [InlineData(SettingKind.Toggle, "yes", false)]
    [InlineData(SettingKind.Number, "3", true)]
    [InlineData(SettingKind.Number, "9", false)]
    [InlineData(SettingKind.Number, "NaN", false)]
    [InlineData(SettingKind.Dropdown, "b", true)]
    [InlineData(SettingKind.Dropdown, "c", false)]
    [InlineData(SettingKind.MultiSelect, """["a","b"]""", true)]
    [InlineData(SettingKind.MultiSelect, """["c"]""", false)]
    [InlineData(SettingKind.MultiSelect, "a", false)]
    [InlineData(SettingKind.List, """["x"]""", true)]
    [InlineData(SettingKind.List, "[1]", false)]
    [InlineData(SettingKind.List, "x", false)]
    [InlineData(SettingKind.Object, """{"a":1}""", true)]
    [InlineData(SettingKind.Object, "[1]", false)]
    [InlineData(SettingKind.Text, "anything", true)]
    [InlineData(SettingKind.Secret, "hunter2", false)]
    public void AValueIsCheckedAgainstItsKind(SettingKind kind, string value, bool valid)
        => Assert.Equal(valid, SettingValidator.IsValid(Make(kind), value));

    [Fact]
    public void TheErrorCodeIsFixed() => Assert.Equal("PLG300", SettingValidator.InvalidValueCode);
}
