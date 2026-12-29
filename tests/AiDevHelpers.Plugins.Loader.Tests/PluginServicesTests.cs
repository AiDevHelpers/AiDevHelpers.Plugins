using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AiDevHelpers.Plugins.Loader.Tests;

public sealed class PluginServicesTests : IDisposable
{
    private readonly string temp = Path.Combine(AppContext.BaseDirectory, "services-" + Guid.NewGuid().ToString("N"));
    private readonly Recorder log = new();

    public void Dispose()
    {
        if (Directory.Exists(temp))
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private PluginLoadReport Load(string behavior)
    {
        var folder = Path.Combine(temp, "plugins", "Fixture");
        Directory.CreateDirectory(folder);
        string Copy(string name)
        {
            var target = Path.Combine(folder, name);
            File.Copy(Path.Combine(AppContext.BaseDirectory, "fixtures", name), target, overwrite: true);
            return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(target)));
        }

        var common = Copy("Fixture.Common.dll");
        var core = Copy("Fixture.Core.dll");
        File.WriteAllText(Path.Combine(folder, "README.md"), "# Fixture");
        File.WriteAllText(Path.Combine(folder, "plugin.xml"), $"""
            <Plugin xmlns="urn:aidevhelpers:plugin:1" SchemaVersion="3" Id="acme.fixture" Name="Fixture" DisplayNameKey="Plugin_Name"
                    Version="1.2.0" ApiVersion="1" Type="Other" IsIdeBased="false">
              <SupportedIdes />
              <Assemblies><Common File="Fixture.Common.dll" Sha256="{common}" /><Core File="Fixture.Core.dll" Sha256="{core}" /></Assemblies>
              <Tools><Tool Name="fixture_echo" /></Tools>
              <DataEntries />
              {BehaviorValues.Settings}
            </Plugin>
            """);
        return PluginHost.LoadAll(
            [new PluginRoot(Path.Combine(temp, "plugins"), PluginSource.BuiltIn)],
            safeMode: false,
            new Trusted(),
            new Allowed(),
            new PluginLoadOptions(Path.Combine(temp, "data"), log) { Values = new BehaviorValues(behavior), ServiceTimeout = TimeSpan.FromMilliseconds(500) });
    }

    private bool Marked(string name) => File.Exists(Path.Combine(temp, "data", "Fixture", name));

    [Fact]
    public void AHostedServiceStartsWithThePluginAndStopsWithIt()
    {
        var report = Load("hosted");

        Assert.True(Marked("started"));
        Assert.False(Marked("stopped"));
        report.Dispose();
        Assert.True(Marked("stopped"));
    }

    [Theory]
    [InlineData("hosted-throw")]
    [InlineData("hosted-block")]
    public void AStartThatFailsIsLoggedAndTheToolsStay(string behavior)
    {
        using var report = Load(behavior);

        Assert.Single(Assert.Single(report.Loaded).Tools);
        Assert.Contains(log.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("could not start", StringComparison.Ordinal));
    }

    [Fact]
    public void AnAsyncOnlyDisposableServiceIsDisposed()
    {
        var report = Load("async-only");

        report.Dispose();

        Assert.True(Marked("disposed"));
        Assert.DoesNotContain(log.Entries, e => e.Level == LogLevel.Warning);
    }

    [Fact]
    public void APluginThatFailsToLoadStartsNothing()
    {
        using var report = Load("hosted-extra");

        Assert.Empty(report.Loaded);
        Assert.False(Marked("started"));
    }

    [Fact]
    public void WhatAPluginLogsCarriesItsIdAsCategoryAndItsVersionAsScope()
    {
        using var report = Load("log");

        var entry = Assert.Single(log.Entries, e => e.Message == "set up");
        Assert.Equal("acme.fixture", entry.Category);
        Assert.Contains(new KeyValuePair<string, object>("PluginId", "acme.fixture"), entry.Scope);
        Assert.Contains(new KeyValuePair<string, object>("PluginVersion", "1.2.0"), entry.Scope);
        Assert.False(log.Disposed);
        Assert.Equal(0, log.Providers);
    }

    private sealed class Trusted : IPluginTrustStore
    {
        public bool IsTrusted(DiscoveredPlugin plugin) => true;
    }

    private sealed class Allowed : IPluginPolicy
    {
        public ToolMode? ModeFor(string pluginId) => ToolMode.Allow;
    }

    private sealed record Entry(string Category, LogLevel Level, string Message, KeyValuePair<string, object>[] Scope);

    private sealed class Recorder : ILoggerFactory
    {
        private readonly LoggerExternalScopeProvider scopes = new();

        public ConcurrentQueue<Entry> Entries { get; } = new();

        public bool Disposed { get; private set; }

        public int Providers { get; private set; }

        public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

        public void AddProvider(ILoggerProvider provider) => Providers++;

        public void Dispose() => Disposed = true;

        private sealed class Logger(Recorder owner, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => owner.scopes.Push(state);

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                var values = new List<KeyValuePair<string, object>>();
                owner.scopes.ForEachScope((scope, all) => all.AddRange(scope as IEnumerable<KeyValuePair<string, object>> ?? []), values);
                owner.Entries.Enqueue(new Entry(category, logLevel, formatter(state, exception), [.. values]));
            }
        }
    }
}
