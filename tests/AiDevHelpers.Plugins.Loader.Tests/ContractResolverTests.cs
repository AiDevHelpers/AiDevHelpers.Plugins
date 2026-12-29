using System.Text;
using AiDevHelpers.Plugins.Manifest;
using Xunit;

namespace AiDevHelpers.Plugins.Loader.Tests;

public class ContractResolverTests
{
    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private static ContractCandidate Plugin(string id, string[]? provides = null, string[]? requires = null, PluginSource source = PluginSource.User)
    {
        var provided = string.Concat((provides ?? []).Select(p => p.Split(':')).Select(p => $"""<Contract Id="{p[0]}" Version="{p[1]}" Assembly="C.dll" />"""));
        var required = string.Concat((requires ?? []).Select(r => r.Split(':'))
            .Select(r => $"""<Contract Id="{r[0]}" Range="{r[1]}" Optional="{(r.Length > 2 ? "true" : "false")}" />"""));
        var xml = $"""
            <Plugin xmlns="urn:aidevhelpers:plugin:1" SchemaVersion="2" Id="{id}" Name="P" DisplayNameKey="Plugin_Name"
                    Version="1.0.0" ApiVersion="1" Type="Other" IsIdeBased="false">
              <SupportedIdes />
              <Assemblies>
                <Common File="A.dll" Sha256="{Hash}" />
                <Core File="B.dll" Sha256="{Hash}" />
                <Contract File="C.dll" Sha256="{Hash}" />
              </Assemblies>
              <Tools />
              <DataEntries />
              {(provided.Length > 0 ? $"<Provides>{provided}</Provides>" : string.Empty)}
              {(required.Length > 0 ? $"<Requires>{required}</Requires>" : string.Empty)}
            </Plugin>
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var result = PluginManifestReader.Read(stream);
        Assert.Empty(result.Errors);
        return new ContractCandidate(result.Manifest!, source);
    }

    private static ContractResolution Resolve(Dictionary<string, string>? bindings, params ContractCandidate[] plugins) =>
        ContractResolver.Resolve(plugins, bindings ?? []);

    private static string[] Order(ContractResolution resolution) => [.. resolution.Ordered.Select(c => c.Manifest.Id)];

    private static SkipReason? Reason(ContractResolution resolution, string id) =>
        resolution.Refused.Where(r => r.Candidate.Manifest.Id == id).Select(r => (SkipReason?)r.Reason).SingleOrDefault();

    [Fact]
    public void AProviderLoadsBeforeItsConsumer()
    {
        var result = Resolve(null, Plugin("a.consumer", requires: ["x.notes:1.0"]), Plugin("z.provider", provides: ["x.notes:1.1"]));

        Assert.Equal(["z.provider", "a.consumer"], Order(result));
        Assert.Equal("z.provider", result.Bindings["x.notes"]);
    }

    [Theory]
    [InlineData("2.0")]
    [InlineData("1.2")]
    public void AVersionThatWillNotDoSkipsTheConsumer(string range)
    {
        var result = Resolve(null, Plugin("a.consumer", requires: [$"x.notes:{range}"]), Plugin("z.provider", provides: ["x.notes:1.1"]));

        Assert.Equal(SkipReason.MissingContract, Reason(result, "a.consumer"));
    }

    [Fact]
    public void AMissingOptionalContractSkipsNothing() =>
        Assert.Equal(["a.consumer"], Order(Resolve(null, Plugin("a.consumer", requires: ["x.notes:1.0:optional"]))));

    [Fact]
    public void ASkippedProviderTakesItsConsumersWithIt()
    {
        var result = Resolve(null,
            Plugin("a.top", requires: ["x.middle:1.0"]),
            Plugin("b.middle", provides: ["x.middle:1.0"], requires: ["x.gone:1.0"]));

        Assert.Empty(result.Ordered);
        Assert.Equal(SkipReason.MissingContract, Reason(result, "a.top"));
    }

    [Fact]
    public void ACycleIsRefusedEvenWhenOneSideIsOptional()
    {
        var result = Resolve(null,
            Plugin("a.one", provides: ["x.one:1.0"], requires: ["x.two:1.0"]),
            Plugin("b.two", provides: ["x.two:1.0"], requires: ["x.one:1.0:optional"]),
            Plugin("c.other"));

        Assert.Equal(["c.other"], Order(result));
        Assert.Equal(SkipReason.ContractCycle, Reason(result, "a.one"));
        Assert.Equal(SkipReason.ContractCycle, Reason(result, "b.two"));
    }

    [Fact]
    public void ABuiltInProviderWinsAndTheOtherIsSkipped()
    {
        var result = Resolve(null,
            Plugin("a.user", provides: ["x.notes:1.0"]),
            Plugin("z.builtin", provides: ["x.notes:1.0"], source: PluginSource.BuiltIn));

        Assert.Equal(["z.builtin"], Order(result));
        Assert.Equal(SkipReason.ContractTaken, Reason(result, "a.user"));
    }

    [Fact]
    public void ANewcomerNeverTakesABoundContract()
    {
        var bound = new Dictionary<string, string> { ["x.notes"] = "z.old" };

        var result = Resolve(bound, Plugin("a.new", provides: ["x.notes:1.0"]), Plugin("b.consumer", requires: ["x.notes:1.0"]));

        Assert.Equal(SkipReason.ContractTaken, Reason(result, "a.new"));
        Assert.Equal(SkipReason.MissingContract, Reason(result, "b.consumer"));
        Assert.Equal("z.old", result.Bindings["x.notes"]);
    }
}
