using System.Text;
using AiDevHelpers.Plugins.Manifest;
using Xunit;

namespace AiDevHelpers.Plugins.Loader.Tests;

public class HostContractResolverTests
{
    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    /// <summary>A schema 4 plugin that requires the given host contracts (id:range or id:range:optional) and provides nothing.</summary>
    private static ContractCandidate Plugin(string id, PluginSource source, params string[] requires)
    {
        var required = string.Concat(requires.Select(r => r.Split(':'))
            .Select(r => $"""<Contract Id="{r[0]}" Range="{r[1]}" Optional="{(r.Length > 2 ? "true" : "false")}" />"""));
        var xml = $"""
            <Plugin xmlns="urn:aidevhelpers:plugin:1" SchemaVersion="4" Id="{id}" Name="P" DisplayNameKey="Plugin_Name"
                    Version="1.0.0" ApiVersion="1" Type="Other" IsIdeBased="false">
              <SupportedIdes />
              <Assemblies>
                <Common File="A.dll" Sha256="{Hash}" />
                <Core File="B.dll" Sha256="{Hash}" />
              </Assemblies>
              <Tools />
              <DataEntries />
              <Requires>{required}</Requires>
            </Plugin>
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var result = PluginManifestReader.Read(stream);
        Assert.Empty(result.Errors);
        return new ContractCandidate(result.Manifest!, source);
    }

    /// <summary>A schema 4 plugin that provides one ordinary contract (id:version) and requires the given host contracts.</summary>
    private static ContractCandidate Provider(string id, PluginSource source, string contract, params string[] requires)
    {
        var parts = contract.Split(':');
        var required = string.Concat(requires.Select(r => r.Split(':'))
            .Select(r => $"""<Contract Id="{r[0]}" Range="{r[1]}" Optional="{(r.Length > 2 ? "true" : "false")}" />"""));
        var xml = $"""
            <Plugin xmlns="urn:aidevhelpers:plugin:1" SchemaVersion="4" Id="{id}" Name="P" DisplayNameKey="Plugin_Name"
                    Version="1.0.0" ApiVersion="1" Type="Other" IsIdeBased="false">
              <SupportedIdes />
              <Assemblies>
                <Common File="A.dll" Sha256="{Hash}" />
                <Core File="B.dll" Sha256="{Hash}" />
                <Contract File="C.dll" Sha256="{Hash}" />
              </Assemblies>
              <Tools />
              <DataEntries />
              <Provides><Contract Id="{parts[0]}" Version="{parts[1]}" Assembly="C.dll" /></Provides>
              <Requires>{required}</Requires>
            </Plugin>
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var result = PluginManifestReader.Read(stream);
        Assert.Empty(result.Errors);
        return new ContractCandidate(result.Manifest!, source);
    }

    private static readonly IReadOnlyDictionary<string, Version> Offered = new Dictionary<string, Version>(StringComparer.Ordinal)
    {
        [HostContracts.Elevation] = new Version(1, 0),
    };

    private static ContractResolution Resolve(IReadOnlyDictionary<string, Version> offered, params ContractCandidate[] plugins) =>
        ContractResolver.Resolve(plugins, new Dictionary<string, string>(), offered);

    private static SkipReason? Reason(ContractResolution resolution, string id) =>
        resolution.Refused.Where(r => r.Candidate.Manifest.Id == id).Select(r => (SkipReason?)r.Reason).SingleOrDefault();

    [Fact]
    public void ABuiltInPluginGetsAnOfferedHostContract()
    {
        var result = Resolve(Offered, Plugin("acme.files", PluginSource.BuiltIn, $"{HostContracts.Elevation}:1.0"));

        Assert.Equal(["acme.files"], result.Ordered.Select(c => c.Manifest.Id));
        Assert.Empty(result.Refused);
        // The host is not a plugin, so it never appears as a binding.
        Assert.DoesNotContain(HostContracts.Elevation, result.Bindings.Keys);
    }

    [Theory]
    [InlineData(PluginSource.User)]
    [InlineData(PluginSource.Dev)]
    public void AUserOrDevPluginRequiringAHostContractIsRefusedWithItsOwnReason(PluginSource source)
    {
        var result = Resolve(Offered, Plugin("acme.files", source, $"{HostContracts.Elevation}:1.0"));

        Assert.Equal(SkipReason.HostContractNotForUserPlugins, Reason(result, "acme.files"));
        Assert.NotEqual(SkipReason.MissingContract, Reason(result, "acme.files"));
    }

    [Fact]
    public void TheOriginCheckComesBeforeTheHostOffer()
    {
        // The host does not offer it, but the refusal must name the origin, not the missing offer.
        var result = Resolve(new Dictionary<string, Version>(), Plugin("acme.files", PluginSource.User, $"{HostContracts.Elevation}:1.0"));

        Assert.Equal(SkipReason.HostContractNotForUserPlugins, Reason(result, "acme.files"));
    }

    [Fact]
    public void ABuiltInPluginRequiringAnUnofferedHostContractIsNotImplemented()
    {
        var result = Resolve(new Dictionary<string, Version>(), Plugin("acme.files", PluginSource.BuiltIn, $"{HostContracts.Model}:1.0"));

        Assert.Equal(SkipReason.HostContractNotImplemented, Reason(result, "acme.files"));
        Assert.NotEqual(SkipReason.MissingContract, Reason(result, "acme.files"));
    }

    [Fact]
    public void AnOfferedVersionOutsideTheRangeIsNotImplemented()
    {
        var result = Resolve(Offered, Plugin("acme.files", PluginSource.BuiltIn, $"{HostContracts.Elevation}:2.0"));

        Assert.Equal(SkipReason.HostContractNotImplemented, Reason(result, "acme.files"));
    }

    [Fact]
    public void AnOptionalUnofferedHostContractDoesNotSkipThePlugin()
    {
        var result = Resolve(new Dictionary<string, Version>(), Plugin("acme.files", PluginSource.BuiltIn, $"{HostContracts.Model}:1.0:optional"));

        Assert.Equal(["acme.files"], result.Ordered.Select(c => c.Manifest.Id));
        Assert.Empty(result.Refused);
    }

    [Fact]
    public void AUserPluginRequiringAnOptionalHostContractIsStillRefused()
    {
        var result = Resolve(Offered, Plugin("acme.files", PluginSource.User, $"{HostContracts.Elevation}:1.0:optional"));

        Assert.Equal(SkipReason.HostContractNotForUserPlugins, Reason(result, "acme.files"));
    }

    [Fact]
    public void ADependentOfARefusedBuiltInIsSkippedAsMissingContract()
    {
        // The provider refuses (host contract not implemented), so its consumer loses the contract it needs.
        var provider = Provider("acme.provider", PluginSource.BuiltIn, "acme.notes:1.0", $"{HostContracts.Model}:1.0");
        var consumer = Plugin("acme.consumer", PluginSource.BuiltIn, "acme.notes:1.0");

        var result = Resolve(new Dictionary<string, Version>(), provider, consumer);

        Assert.Equal(SkipReason.HostContractNotImplemented, Reason(result, "acme.provider"));
        Assert.Equal(SkipReason.MissingContract, Reason(result, "acme.consumer"));
    }

    [Fact]
    public void TheSameRefusalsComeOutForEveryOrderOfTheInput()
    {
        var user = Plugin("acme.user", PluginSource.User, $"{HostContracts.Elevation}:1.0");
        var built = Plugin("acme.files", PluginSource.BuiltIn, $"{HostContracts.Model}:1.0");

        var forward = Resolve(Offered, user, built);
        var backward = Resolve(Offered, built, user);

        Assert.Equal(
            forward.Refused.Select(r => (r.Candidate.Manifest.Id, r.Reason)).OrderBy(x => x.Id).ToArray(),
            backward.Refused.Select(r => (r.Candidate.Manifest.Id, r.Reason)).OrderBy(x => x.Id).ToArray());
    }
}
