using AiDevHelpers.Plugins.Testing;
using Xunit;

namespace AiDevHelpers.Plugins.Testing.Tests;

public interface ICounter
{
    int Count();
}

public sealed class Counter : ICounter
{
    public int Count() => 3;
}

public sealed class ProviderPluginTests
{
    private sealed class CounterPlugin : IMcpPlugin, IToolProvider
    {
        public PluginInfo Info { get; } = new("acme.counter", "Counter", new Version(1, 0, 0), "Counts.", PluginApiVersion.Current);

        public void Setup(IPluginContext context) => context.ProvideContract<ICounter, Counter>();

        public IReadOnlyList<ToolDescriptor> GetTools() => [];
    }

    [Fact]
    public async Task APluginThatProvidesAContractStartsInTheTestHost()
    {
        var manifest = Path.Combine(AppContext.BaseDirectory, "counter-" + Guid.NewGuid().ToString("N") + ".xml");
        await File.WriteAllTextAsync(manifest, """
            <Plugin xmlns="urn:aidevhelpers:plugin:1" SchemaVersion="2" Id="acme.counter" Name="Counter" DisplayNameKey="Plugin_Name"
                    Version="1.0.0" ApiVersion="1" Type="Other" IsIdeBased="false">
              <SupportedIdes />
              <Assemblies><Common File="A.dll" Sha256="" /><Core File="B.dll" Sha256="" /><Contract File="C.dll" Sha256="" /></Assemblies>
              <Tools />
              <DataEntries />
              <Provides><Contract Id="acme.counter" Version="1.0" Assembly="C.dll" /></Provides>
            </Plugin>
            """);

        await using var host = await PluginTestHost.StartAsync(new CounterPlugin(), manifest);

        Assert.Equal("acme.counter", host.Info.Id);
    }
}
