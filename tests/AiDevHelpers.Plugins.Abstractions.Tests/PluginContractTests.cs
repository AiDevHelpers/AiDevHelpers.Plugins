using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AiDevHelpers.Plugins.Tests;

public class PluginContractTests
{
    [Fact]
    public void ApiVersionIsAnIntegerMajor() => Assert.Equal(1, PluginApiVersion.Current);

    [Fact]
    public void PluginInfoKeepsItsFields()
    {
        var info = new PluginInfo("acme.files", "Files", new Version(1, 2, 3), "Edits files.", PluginApiVersion.Current);
        Assert.Equal("acme.files", info.Id);
        Assert.Equal(new Version(1, 2, 3), info.Version);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Has Space")]
    [InlineData("UPPER")]
    [InlineData("no-publisher")]
    [InlineData(".lead.dot")]
    public void PluginInfoRejectsAnInvalidId(string id)
        => Assert.Throws<ArgumentException>(() => new PluginInfo(id, "Name", new Version(1, 0), "d", 1));

    [Fact]
    public void PluginInfoRejectsABlankName()
        => Assert.Throws<ArgumentException>(() => new PluginInfo("acme.files", " ", new Version(1, 0), "d", 1));

    [Fact]
    public void PluginInfoRejectsAnApiVersionBelowOne()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new PluginInfo("acme.files", "Files", new Version(1, 0), "d", 0));

    [Fact]
    public void ToolDescriptorNeedsANameAndACategory()
    {
        Assert.Throws<ArgumentException>(() => new ToolDescriptor("", "files", DangerLevel.None, ToolMode.Allow));
        Assert.Throws<ArgumentException>(() => new ToolDescriptor("read_file", " ", DangerLevel.None, ToolMode.Allow));
        Assert.Throws<ArgumentException>(() => new ToolDescriptor("Read File", "files", DangerLevel.None, ToolMode.Allow));
    }

    [Fact]
    public void ToolDescriptorRejectsAnUndefinedLevelOrMode()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ToolDescriptor("read_file", "files", (DangerLevel)9, ToolMode.Allow));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ToolDescriptor("read_file", "files", DangerLevel.None, (ToolMode)9));
    }

    [Fact]
    public void ToolModeNumbersAreFixed()
    {
        Assert.Equal(0, (int)ToolMode.Allow);
        Assert.Equal(1, (int)ToolMode.Request);
        Assert.Equal(2, (int)ToolMode.Deny);
    }

    [Fact]
    public void APluginRegistersThroughTheNarrowContext()
    {
        var context = new RecordingContext();
        IMcpPlugin plugin = new FilesPlugin();

        plugin.Setup(context);

        Assert.Equal([typeof(FilesTools)], context.ToolTypes);
        Assert.Equal([typeof(IFilesService)], context.Services);
        var tool = Assert.Single(((IToolProvider)plugin).GetTools());
        Assert.Equal("read_file", tool.Name);
    }

    private interface IFilesService;

    private sealed class FilesService : IFilesService;

    private sealed class FilesTools;

    private sealed class FilesPlugin : IMcpPlugin, IToolProvider, AiDevHelpers.Plugins.Settings.ISettingsContributor
    {
        public PluginInfo Info { get; } = new("acme.files", "Files", new Version(1, 0), "Edits files.", PluginApiVersion.Current);

        public void Setup(IPluginContext context)
        {
            context.AddSingleton<IFilesService, FilesService>();
            context.AddToolType(typeof(FilesTools));
        }

        public IReadOnlyList<AiDevHelpers.Plugins.Settings.PageDescriptor> GetPages() => [];

        public IReadOnlyList<ToolDescriptor> GetTools() => [new("read_file", "acme.files", DangerLevel.None, ToolMode.Allow)];
    }

    private sealed class RecordingContext : IPluginContext
    {
        public void ProvideContract<TContract, TImplementation>()
            where TContract : class
            where TImplementation : class, TContract
        {
        }

        public List<Type> ToolTypes { get; } = [];

        public List<Type> Services { get; } = [];

        public string PluginId => "acme.files";

        public string DataDirectory => Path.GetTempPath();

        public IPluginSettings Settings => null!;

        public void AddHostedService<TService>()
            where TService : class, Microsoft.Extensions.Hosting.IHostedService
            => Services.Add(typeof(TService));

        public ILoggerFactory LoggerFactory => NullLoggerFactory.Instance;

        public void AddToolType(Type toolType) => ToolTypes.Add(toolType);

        public void AddSingleton<TService, TImplementation>()
            where TService : class
            where TImplementation : class, TService
            => Services.Add(typeof(TService));

        public void AddSingleton<TService>(Func<IServiceProvider, TService> factory)
            where TService : class
            => Services.Add(typeof(TService));
    }
}
