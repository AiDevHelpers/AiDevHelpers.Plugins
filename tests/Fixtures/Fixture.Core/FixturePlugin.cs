using System.ComponentModel;
using AiDevHelpers.Plugins;
using Fixture.Common;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

namespace Fixture.Core;

/// <summary>One plugin whose behavior the tests pick through its configuration.</summary>
public sealed class FixturePlugin : IMcpPlugin, IToolProvider, AiDevHelpers.Plugins.Settings.ISettingsContributor
{
    private string behavior = string.Empty;

    public PluginInfo Info { get; } = new("acme.fixture", "Fixture", new Version(1, 0, 0), "Test fixture.", PluginApiVersion.Current);

    public void Setup(IPluginContext context)
    {
        behavior = context.Settings.Get<string>("behavior") ?? string.Empty;
        if (behavior == "throw")
        {
            throw new InvalidOperationException("boom");
        }

        if (behavior == "slow")
        {
            Thread.Sleep(150);
        }

        if (behavior == "extlib")
        {
            UseExtraLibrary();
        }

        if (behavior == "log")
        {
            context.LoggerFactory.CreateLogger("fixture").LogInformation("set up");
        }

        context.AddSingleton<IEcho, Echoer>();
        var folder = context.DataDirectory;
        context.AddSingleton(_ => new Marker(folder));
        switch (behavior)
        {
            case "hosted" or "hosted-extra":
                context.AddHostedService<Worker>();
                break;
            case "hosted-throw":
                context.AddHostedService<ThrowingWorker>();
                break;
            case "hosted-fault":
                context.AddHostedService<FaultingWorker>();
                break;
            case "hosted-block":
                context.AddHostedService<BlockingWorker>();
                break;
            case "async-only":
                context.AddSingleton(services => new AsyncOnly((Marker)services.GetService(typeof(Marker))!));
                context.AddHostedService<NeedsAsyncOnly>();
                break;
        }

        context.AddToolType(behavior == "instance" ? typeof(InstanceTools) : typeof(FixtureTools));
        if (behavior is "extra" or "hosted-extra")
        {
            context.AddToolType(typeof(ExtraTools));
        }
    }

    // Kept out of Setup so the library is only resolved when this behavior asks for it.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void UseExtraLibrary() => _ = Fixture.ExtLib.Extra.Value();

    public IReadOnlyList<AiDevHelpers.Plugins.Settings.PageDescriptor> GetPages() => behavior switch
    {
        "pages-undeclared" => [new("main", "Main", [])],
        "pages-null" => null!,
        "pages-throw" => throw new InvalidOperationException("no pages"),
        _ => [],
    };

    public IReadOnlyList<ToolDescriptor> GetTools()
        => [new("fixture_echo", behavior == "category" ? "files" : Info.Id, DangerLevel.None, ToolMode.Allow)];
}

public sealed class Echoer : IEcho
{
    public string Echo(string text) => text;
}

public sealed class FixtureTools
{
    [McpServerTool(Name = "fixture_echo")]
    [Description("Echoes the text.")]
    public static string FixtureEcho(string text) => text;
}

public sealed class InstanceTools(IEcho echo)
{
    [McpServerTool(Name = "fixture_echo")]
    public string FixtureEcho(string text) => echo.Echo(text);
}

public sealed class ExtraTools
{
    [McpServerTool(Name = "fixture_extra")]
    public static string FixtureExtra() => string.Empty;
}
