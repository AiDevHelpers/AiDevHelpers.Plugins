using AiDevHelpers.Plugins.Settings;
using Xunit;

namespace AiDevHelpers.Plugins.Abstractions.Tests;

public sealed class SettingRulesTests
{
    private static readonly SettingDescriptor Level = new("level", SettingKind.Dropdown, "Level", "How strict.")
    {
        Scope = SettingScopeMode.GlobalAndRepo,
        Security = SettingSecurity.TightenOnly,
        Default = "b",
        Choices = [new("a", "A"), new("b", "B"), new("c", "C")],
    };

    private static readonly SettingDescriptor Name = new("name", SettingKind.Number, "Name", "A number.") { Scope = SettingScopeMode.GlobalAndRepo, Default = "1" };

    [Theory]
    [InlineData(null, null, "b", SettingSource.Default, false, false)]
    [InlineData("a", null, "a", SettingSource.Global, false, false)]
    [InlineData("b", "c", "c", SettingSource.Repo, false, false)]
    [InlineData("b", "b", "b", SettingSource.Repo, false, false)]
    [InlineData("c", "a", "c", SettingSource.Global, false, true)]
    [InlineData(null, "a", "b", SettingSource.Default, false, true)]
    [InlineData("zzz", null, "b", SettingSource.Default, true, false)]
    public void ARepoMayOnlyTighten(string? global, string? repo, string value, SettingSource source, bool globalIgnored, bool repoIgnored)
        => Assert.Equal(new EffectiveSetting(value, source, globalIgnored, repoIgnored), SettingRules.Resolve(Level, global, repo));

    [Fact]
    public void AnInvalidOrDisallowedRepoValueIsReportedAsIgnored()
    {
        Assert.Equal(new EffectiveSetting("2", SettingSource.Global, false, true), SettingRules.Resolve(Name, "2", "x"));
        var globalOnly = new SettingDescriptor("g", SettingKind.Text, "G", "G.");
        Assert.Equal(new EffectiveSetting("u", SettingSource.Global, false, true), SettingRules.Resolve(globalOnly, "u", "r"));
        Assert.Equal((0, 1, 2), ((int)SettingSource.Default, (int)SettingSource.Global, (int)SettingSource.Repo));
    }

    [Fact]
    public void AnUnknownActionDangerReadsAsCritical()
    {
        var read = System.Text.Json.JsonSerializer.Deserialize<SettingAction>("""{"Id":"a","Kind":"Invoke","Title":"A","Description":"A.","Danger":"Extreme"}""")!;

        Assert.Equal(DangerLevel.Critical, read.Danger);
    }
}
