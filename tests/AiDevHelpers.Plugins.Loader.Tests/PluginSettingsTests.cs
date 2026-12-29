using System.Collections.Concurrent;
using AiDevHelpers.Plugins.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AiDevHelpers.Plugins.Loader.Tests;

public sealed class PluginSettingsTests
{
    private static readonly SettingDescriptor[] Declared =
    [
        new("name", SettingKind.Text, "Name", "A name.") { Default = "def", Scope = SettingScopeMode.GlobalAndRepo },
        new("count", SettingKind.Number, "Count", "How many.") { Default = "3", Min = 1, Max = 5 },
        new("list", SettingKind.List, "List", "Items."),
        new("plain", SettingKind.Text, "Plain", "No scope given."),
        new("global", SettingKind.Text, "Global", "Global only.") { Scope = SettingScopeMode.GlobalOnly },
        new("local", SettingKind.Text, "Local", "Repo only.") { Scope = SettingScopeMode.RepoOnly },
        new("confirm", SettingKind.Toggle, "Confirm", "Ask first.") { Default = "false", Scope = SettingScopeMode.GlobalAndRepo, Security = SettingSecurity.TightenOnly },
        new("mode", SettingKind.Dropdown, "Mode", "How strict.")
        {
            Default = "warn",
            Scope = SettingScopeMode.GlobalAndRepo,
            Security = SettingSecurity.TightenOnly,
            Choices = [new("off", "Off"), new("warn", "Warn"), new("block", "Block")],
        },
        new("guard", SettingKind.Text, "Guard", "Repo cannot change.") { Scope = SettingScopeMode.GlobalAndRepo, Security = SettingSecurity.GlobalOnly },
        new("token", SettingKind.Secret, "Token", "A token."),
    ];

    private sealed class Values : IPluginValueSource
    {
        public ConcurrentDictionary<(string Key, string? Repo), string> Map { get; } = new();

        public Action? Listener { get; private set; }

        public string? Find(string pluginId, string key, string? repository) => Map.GetValueOrDefault((key, repository));

        public IDisposable OnChanged(string pluginId, Action changed)
        {
            Listener = changed;
            return new Stop(() => Listener = null);
        }

        private sealed class Stop(Action stop) : IDisposable
        {
            public void Dispose() => stop();
        }
    }

    private sealed class Secrets(Func<CancellationToken, ValueTask<string?>> answer) : ISecretResolver
    {
        public ValueTask<string?> ResolveAsync(string pluginId, string key, CancellationToken cancellationToken) => answer(cancellationToken);
    }

    private static PluginSettings Create(Values values, Func<string?>? repo = null, ISecretResolver? secrets = null)
        => new("acme.files", Declared, values, repo ?? (() => null), secrets, TimeSpan.FromMilliseconds(100), NullLogger.Instance);

    [Fact]
    public void ADeclaredDefaultIsReadWhenNothingIsSet()
    {
        using var settings = Create(new Values());

        Assert.Equal("def", settings.Get<string>("name"));
        Assert.Equal(3, settings.Get<int>("count"));
        Assert.Null(settings.Get<string>("global"));
    }

    [Fact]
    public void ARepoValueWinsOverGlobalAndScopeIsKept()
    {
        var values = new Values();
        values.Map[("name", null)] = "g";
        values.Map[("name", "r1")] = "r";
        values.Map[("global", "r1")] = "ignored";
        values.Map[("local", null)] = "ignored";
        values.Map[("guard", null)] = "g";
        values.Map[("guard", "r1")] = "ignored";
        values.Map[("list", null)] = """["a","b"]""";
        using var settings = Create(values, () => "r1");

        Assert.Equal("r", settings.Get<string>("name"));
        Assert.Null(settings.Get<string>("global"));
        Assert.Null(settings.Get<string>("local"));
        Assert.Equal("g", settings.Get<string>("guard"));
        Assert.Equal(["a", "b"], settings.Get<string[]>("list")!);
    }

    [Fact]
    public void ARepoIsIgnoredUnlessThePluginOptsInAndABrokenListFallsBack()
    {
        var values = new Values();
        values.Map[("plain", "r1")] = "ignored";
        values.Map[("list", null)] = "not json";
        using var settings = Create(values, () => "r1");

        Assert.Null(settings.Get<string>("plain"));
        Assert.Null(settings.Get<string[]>("list"));
    }

    [Theory]
    [InlineData("confirm", "true", "false", "true")]
    [InlineData("confirm", "false", "true", "true")]
    [InlineData("mode", "block", "off", "block")]
    [InlineData("mode", "off", "block", "block")]
    [InlineData("mode", "warn", "nonsense", "warn")]
    public void ARepoCanOnlyTightenASecuritySetting(string key, string global, string repo, string expected)
    {
        var values = new Values();
        values.Map[(key, null)] = global;
        values.Map[(key, "r1")] = repo;
        using var settings = Create(values, () => "r1");

        Assert.Equal(expected, settings.Get<string>(key));
    }

    [Theory]
    [InlineData("many")]
    [InlineData("9")]
    public void AValueTheSettingCannotHoldFallsBack(string bad)
    {
        var values = new Values();
        values.Map[("count", null)] = bad;
        using var settings = Create(values);

        Assert.Equal(3, settings.Get<int>("count"));
    }

    [Fact]
    public async Task TwoCallsInTwoReposSeeTheirOwnValues()
    {
        var values = new Values();
        values.Map[("name", "r1")] = "one";
        values.Map[("name", "r2")] = "two";
        var ambient = new AsyncLocal<string?>();
        using var settings = Create(values, () => ambient.Value);

        async Task<string?> Call(string repo)
        {
            ambient.Value = repo;
            await Task.Yield();
            return settings.Get<string>("name");
        }

        Assert.Equal("one,two", string.Join(',', await Task.WhenAll(Call("r1"), Call("r2"))));
        Assert.Equal("def", settings.Get<string>("name"));
    }

    [Fact]
    public async Task ASecretComesOnlyFromTheResolver()
    {
        var values = new Values();
        values.Map[("token", null)] = "from-the-file";
        using var none = Create(values);
        using var vault = Create(values, secrets: new Secrets(_ => ValueTask.FromResult<string?>("s3")));
        using var broken = Create(values, secrets: new Secrets(_ => throw new InvalidOperationException("vault")));
        using var hung = Create(values, secrets: new Secrets(async _ =>
        {
            await Task.Delay(Timeout.Infinite, CancellationToken.None);
            return null;
        }));

        Assert.Null(await none.GetSecretAsync("token"));
        Assert.Equal("s3", await vault.GetSecretAsync("token"));
        Assert.Null(await broken.GetSecretAsync("token"));
        Assert.Null(await hung.GetSecretAsync("token"));
        Assert.Throws<InvalidOperationException>(() => vault.Get<string>("token"));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await vault.GetSecretAsync("name"));
    }

    [Fact]
    public void AnUndeclaredKeyIsThePluginsError()
    {
        using var settings = Create(new Values());

        Assert.Throws<ArgumentException>(() => settings.Get<string>("nope"));
    }

    [Fact]
    public void AChangeIsPassedOnUntilDisposedAndAThrowingHandlerIsContained()
    {
        var values = new Values();
        var seen = 0;
        var settings = Create(values);
        settings.Watch();
        settings.Changed += (_, _) => throw new InvalidOperationException("plugin bug");
        settings.Changed += (_, _) => seen++;

        values.Listener!();
        settings.Dispose();

        Assert.Equal(1, seen);
        Assert.Null(values.Listener);
    }
}
