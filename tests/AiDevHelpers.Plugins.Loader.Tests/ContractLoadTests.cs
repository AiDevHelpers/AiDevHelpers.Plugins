using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AiDevHelpers.Plugins.Loader.Tests;

public sealed class ContractLoadTests : IDisposable
{
    private readonly string temp = Path.Combine(AppContext.BaseDirectory, "contract-" + Guid.NewGuid().ToString("N"));
    private bool available = true;
    private bool approve = true;
    private readonly MovableClock clock = new();
    private readonly List<OperationApprovalRequest> asked = [];

    public void Dispose()
    {
        if (Directory.Exists(temp))
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private void Add(string name, string tool, string declarations, bool ownContract = false)
    {
        var folder = Path.Combine(temp, "plugins", name);
        Directory.CreateDirectory(folder);
        string Copy(string file)
        {
            var target = Path.Combine(folder, file);
            File.Copy(Path.Combine(AppContext.BaseDirectory, "fixtures", file), target, overwrite: true);
            return $"""File="{file}" Sha256="{Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(target)))}" """;
        }

        File.WriteAllText(Path.Combine(folder, "README.md"), "# " + name);
        var contract = name == "Provider" || ownContract ? $"<Contract {Copy("Fixture.Contracts.dll")}/>" : string.Empty;
        File.WriteAllText(Path.Combine(folder, "plugin.xml"), $"""
            <Plugin xmlns="urn:aidevhelpers:plugin:1" SchemaVersion="2" Id="acme.{name.ToLowerInvariant()}" Name="{name}" DisplayNameKey="Plugin_Name"
                    Version="1.0.0" ApiVersion="1" Type="Other" IsIdeBased="false">
              <SupportedIdes />
              <Assemblies><Common {Copy("Fixture.Common.dll")}/><Core {Copy($"Fixture.{name}.dll")}/>{contract}</Assemblies>
              <Tools><Tool Name="{tool}" /></Tools>
              <DataEntries />
              {declarations}
            </Plugin>
            """);
    }

    private void AddProvider() =>
        Add("Provider", "provider_ping", """<Provides><Contract Id="fixture.notes" Version="1.1" Assembly="Fixture.Contracts.dll" /></Provides>""");

    private void AddBoth()
    {
        AddProvider();
        Add("Consumer", "consumer_read", """<Requires><Contract Id="fixture.notes" Range="1.0" MaxLevel="High" /></Requires>""");
    }

    private PluginLoadReport Load(string behavior = "") => PluginHost.LoadAll(
        [new PluginRoot(Path.Combine(temp, "plugins"), PluginSource.BuiltIn)],
        safeMode: false,
        new Trusted(),
        new Allowed(),
        new PluginLoadOptions(
            Path.Combine(temp, "data"),
            _ => new ConfigurationBuilder().AddInMemoryCollection([new("behavior", behavior)]).Build(),
            NullLoggerFactory.Instance)
        {
            AllowContractCall = _ => available,
            Clock = clock,
            ApproveOperation = (request, _) =>
            {
                asked.Add(request);
                return ValueTask.FromResult(approve);
            },
        });

    private static (object Tools, Type Contract) Consumer(PluginLoadReport report)
    {
        var consumer = report.Loaded.Single(p => p.Info.Id == "acme.consumer");
        var type = consumer.ToolTypes.Single();
        var contract = type.GetConstructors().Single().GetParameters().Single().ParameterType;
        return (ActivatorUtilities.CreateInstance(consumer.Services, type), contract);
    }

    private static string Read(object tools) =>
        (string)tools.GetType().GetMethod("Read")!.Invoke(tools, System.Reflection.BindingFlags.DoNotWrapExceptions, null, ["1"], null)!;

    [Fact]
    public void AConsumerBuiltAgainstAnOlderContractCallsTheNewerProvider()
    {
        AddBoth();

        using var report = Load();

        Assert.Empty(report.Skipped);
        var (tools, contract) = Consumer(report);
        Assert.Equal("note 1", Read(tools));
        var service = report.Loaded.Single(p => p.Info.Id == "acme.consumer").Services.GetRequiredService(contract);
        Assert.DoesNotContain("Fixture.Provider", service.GetType().BaseType!.FullName, StringComparison.Ordinal);
        Assert.False(service is IDisposable);
    }

    [Fact]
    public void AContractThatIsNoLongerAvailableFailsTheCall()
    {
        AddBoth();
        using var report = Load();
        var (tools, _) = Consumer(report);

        available = false;

        Assert.Throws<ContractUnavailableException>(() => Read(tools));
    }

    [Fact]
    public void ACallAfterUnloadFailsTheCall()
    {
        AddBoth();
        var report = Load();
        var (tools, _) = Consumer(report);

        report.Dispose();

        Assert.Throws<ContractUnavailableException>(() => Read(tools));
    }

    [Fact]
    public void AProviderThatDoesNotProvideWhatItDeclaresIsSkippedWithItsConsumer()
    {
        AddBoth();

        using var report = Load("forget");

        Assert.Empty(report.Loaded);
        Assert.Equal([SkipReason.ContractMismatch, SkipReason.MissingContract], report.Skipped.Select(s => s.Reason));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference LoadAndDispose()
    {
        using var report = Load();
        return new WeakReference(AssemblyLoadContext.GetLoadContext(report.Loaded[0].ToolTypes[0].Assembly));
    }

    private static void Collect(WeakReference reference)
    {
        for (var i = 0; reference.IsAlive && i < 20; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }

    [Fact]
    public void AProviderAloneStillUnloads()
    {
        AddProvider();

        var context = LoadAndDispose();
        Collect(context);

        Assert.False(context.IsAlive);
    }

    [Fact]
    public void AProviderAndItsConsumerUnload()
    {
        AddBoth();

        var context = LoadAndDispose();
        Collect(context);

        Assert.False(context.IsAlive);
    }

    [Fact]
    public void AnAbsentOptionalContractLeavesTheConsumerWithoutIt()
    {
        Add("Consumer", "consumer_read", """<Requires><Contract Id="fixture.notes" Range="1.0" Optional="true" /></Requires>""", ownContract: true);

        using var report = Load();

        Assert.Equal("no notes", Read(Consumer(report).Tools));
    }

    private static (object Notes, Type Contract, IContractApprovals Gate) Calls(PluginLoadReport report)
    {
        var (_, contract) = Consumer(report);
        var services = report.Loaded.Single(p => p.Info.Id == "acme.consumer").Services;
        return (services.GetRequiredService(contract), contract, services.GetRequiredService<IContractApprovals>());
    }

    private static object? Call(object notes, Type contract, string method, params object?[] args) =>
        contract.GetMethod(method)!.Invoke(notes, System.Reflection.BindingFlags.DoNotWrapExceptions, null, args, null);

    [Fact]
    public async Task ADeleteRunsOnceWithItsTicketAndTheRequestShowsTheRealValues()
    {
        AddBoth();
        using var report = Load();
        var (notes, contract, gate) = Calls(report);

        var ticket = await gate.RequestAsync(contract, "Delete", "tidy up", ["7"]);

        Assert.True((bool)Call(notes, contract, "Delete", "7", ticket)!);
        var shown = Assert.Single(asked);
        Assert.Equal(("acme.consumer", "acme.provider", DangerLevel.High, "tidy up"), (shown.Caller, shown.Provider, shown.Level, shown.Reason));
        Assert.StartsWith("fixture.notes.Delete", shown.Operation, StringComparison.Ordinal);
        Assert.Contains("\"7\"", shown.Arguments, StringComparison.Ordinal);
        Assert.Throws<ApprovalDeniedException>(() => Call(notes, contract, "Delete", "7", ticket));
    }

    [Fact]
    public async Task ATicketDoesNotCoverOtherArgumentsAnotherMethodOrAChangedList()
    {
        AddBoth();
        using var report = Load();
        var (notes, contract, gate) = Calls(report);
        var ids = new List<string> { "1" };

        var one = await gate.RequestAsync(contract, "Delete", "why", ["1"]);
        var many = await gate.RequestAsync(contract, "DeleteMany", "why", [ids]);
        ids.Add("2");

        Assert.Throws<ApprovalDeniedException>(() => Call(notes, contract, "Delete", "2", one));
        Assert.Throws<ApprovalDeniedException>(() => Call(notes, contract, "DeleteMany", new List<string> { "1" }, one));
        Assert.Throws<ApprovalDeniedException>(() => Call(notes, contract, "DeleteMany", ids, many));
        Assert.Throws<ApprovalDeniedException>(() => Call(notes, contract, "Delete", "1", new ApprovalTicket("made-up")));
        Assert.Throws<ApprovalDeniedException>(() => Call(notes, contract, "Delete", "1", null));
    }

    [Fact]
    public async Task ADeclinedRequestGivesNoTicket()
    {
        AddBoth();
        using var report = Load();
        var (_, contract, gate) = Calls(report);
        approve = false;

        await Assert.ThrowsAsync<ApprovalDeniedException>(() => gate.RequestAsync(contract, "Delete", "why", ["1"]));
    }

    [Fact]
    public async Task ALevelAboveTheDeclaredMaximumIsRefusedWithoutAsking()
    {
        AddProvider();
        Add("Consumer", "consumer_read", """<Requires><Contract Id="fixture.notes" Range="1.0" MaxLevel="Low" /></Requires>""");
        using var report = Load();
        var (_, contract, gate) = Calls(report);

        var refused = await Assert.ThrowsAsync<ApprovalDeniedException>(() => gate.RequestAsync(contract, "Delete", "why", ["1"]));

        Assert.Equal(ApprovalDenial.AboveDeclaredMaximum, refused.Reason);
        Assert.Empty(asked);
    }

    [Fact]
    public async Task ATicketExpiresAfterThirtySeconds()
    {
        AddBoth();
        using var report = Load();
        var (notes, contract, gate) = Calls(report);
        var ticket = await gate.RequestAsync(contract, "Delete", "why", ["1"]);

        clock.Now += TimeSpan.FromSeconds(31);

        Assert.Throws<ApprovalDeniedException>(() => Call(notes, contract, "Delete", "1", ticket));
    }

    [Fact]
    public async Task ATicketRedeemedAtOnceByManyRunsOnce()
    {
        AddBoth();
        using var report = Load();
        var (notes, contract, gate) = Calls(report);
        var ticket = await gate.RequestAsync(contract, "Delete", "why", ["1"]);
        var ran = 0;

        Parallel.For(0, 32, _ =>
        {
            try
            {
                Call(notes, contract, "Delete", "1", ticket);
                Interlocked.Increment(ref ran);
            }
            catch (ApprovalDeniedException)
            {
                // Every call but the first is refused.
            }
        });

        Assert.Equal(1, ran);
    }

    private sealed class MovableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Trusted : IPluginTrustStore
    {
        public bool IsTrusted(DiscoveredPlugin plugin) => true;
    }

    private sealed class Allowed : IPluginPolicy
    {
        public ToolMode? ModeFor(string pluginId) => ToolMode.Allow;
    }
}
