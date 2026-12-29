using System.Text.Json;
using AiDevHelpers.Plugins.Manifest;
using AiDevHelpers.Plugins.Settings;
using Xunit;

namespace AiDevHelpers.Plugins.Abstractions.Tests;

public sealed class ContributionTests
{
    private const string Settings = """
        <Settings>
          <Setting Key="mode" Kind="Text" Title="Mode" Description="The mode.">
            <Action Id="reset" Kind="Invoke" Title="Reset" Description="Clears it." />
            <Action Id="main" Kind="Navigate" Title="Open" Description="Opens the page." />
          </Setting>
        </Settings>
        """;

    private const string Pages = """<Pages><Page Id="main" Title="Main" Order="1"><Section Id="top" Title="Top" Order="2"><SettingRef Key="mode" /></Section></Page></Pages>""";

    private const string Items = """<PolicyItems><PolicyItem Id="writes" Title="Writes" Description="Writing." DefaultMode="Request" Danger="High" Security="TightenOnly" Tools="do_it" /></PolicyItems>""";

    private const string Tool = """<Tool Name="do_it" />""";

    [Fact]
    public void PagesAndPolicyItemsAreRead()
    {
        var manifest = Assert.IsType<PluginManifest>(ManifestSchema3Tests.Read(Tool, Settings + Pages + Items).Manifest);

        var page = Assert.Single(manifest.Pages);
        Assert.Equal(("main", "Main", 1), (page.Id, page.Title, page.Order));
        var section = Assert.Single(page.Sections);
        Assert.Equal(("top", "Top", 2), (section.Id, section.Title, section.Order));
        Assert.Equal(["mode"], section.Settings);
        var item = Assert.Single(manifest.PolicyItems);
        Assert.Equal((ToolMode.Request, DangerLevel.High, SettingSecurity.TightenOnly), (item.DefaultMode, item.Danger, item.Security));
        Assert.Equal(["do_it"], item.Tools);
    }

    [Theory]
    [InlineData("Id=\"main\"", "Id=\"other\"")]
    [InlineData("<SettingRef Key=\"mode\" />", "<SettingRef Key=\"missing\" />")]
    [InlineData("Tools=\"do_it\"", "Tools=\"git_status\"")]
    [InlineData("Tools=\"do_it\"", "Contracts=\"acme.other\"")]
    [InlineData("</Page>", "</Page><Page Id=\"main\" Title=\"Again\" />")]
    [InlineData("</PolicyItems>", "<PolicyItem Id=\"writes\" Title=\"T\" Description=\"D\" DefaultMode=\"Deny\" Danger=\"None\" /></PolicyItems>")]
    public void ABrokenPageActionOrItemIsRefused(string find, string replace)
    {
        var tail = Settings + Pages.Replace(find, replace, StringComparison.Ordinal) + Items.Replace(find, replace, StringComparison.Ordinal);

        Assert.Contains(ManifestSchema3Tests.Read(Tool, tail).Errors, e => e.Code == "PLG120");
    }

    [Fact]
    public void PagesNeedSchemaVersion3AndTightenOnlyADefault()
    {
        Assert.Contains(ManifestSchema3Tests.Read(tail: "<Pages />", schema: 2).Errors, e => e.Code == "PLG118");
        const string open = """<Settings><Setting Key="m" Kind="Dropdown" Title="M" Description="M." Security="TightenOnly"><Choice Value="a" Title="A" /></Setting></Settings>""";
        Assert.Contains(ManifestSchema3Tests.Read(tail: open).Errors, e => e.Code == "PLG119");
    }

    [Fact]
    public void DescriptorsSurviveJsonAndAnUnknownLevelReadsAsTheStrictest()
    {
        var page = new PageDescriptor("main", "Main", [new SectionDescriptor("top", "Top", ["mode"]) { Order = 2 }]) { Order = 1 };
        var item = new PolicyItemDescriptor("writes", "Writes", "Writing.", ToolMode.Request, DangerLevel.Low) { Tools = ["do_it"], Contracts = ["acme.x"], Security = SettingSecurity.TightenOnly };
        var result = new ActionResult(true, "done", Refresh: true);

        Assert.Equal(JsonSerializer.Serialize(page), JsonSerializer.Serialize(JsonSerializer.Deserialize<PageDescriptor>(JsonSerializer.Serialize(page))));
        Assert.Equal(JsonSerializer.Serialize(item), JsonSerializer.Serialize(JsonSerializer.Deserialize<PolicyItemDescriptor>(JsonSerializer.Serialize(item))));
        Assert.Equal(result, JsonSerializer.Deserialize<ActionResult>(JsonSerializer.Serialize(result)));

        foreach (var (mode, danger) in new[] { ("\"Sometimes\"", "\"Extreme\""), ("9", "9") })
        {
            var read = JsonSerializer.Deserialize<PolicyItemDescriptor>($$"""{"Id":"a","Title":"A","Description":"A.","DefaultMode":{{mode}},"Danger":{{danger}}}""")!;
            Assert.Equal((ToolMode.Deny, DangerLevel.Critical), (read.DefaultMode, read.Danger));
        }

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<PolicyItemDescriptor>("""{"Id":"a","Title":"A","Description":"A."}"""));
        Assert.Equal(1, SettingsModel.Version);
    }
}
