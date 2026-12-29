using System.Diagnostics;
using System.Reflection;
using System.Text.RegularExpressions;

namespace AiDevHelpers.Plugins.Cli;

/// <summary>What <c>plugins new</c> was asked for.</summary>
public sealed record ScaffoldRequest(string Name, string IdPrefix, string Author)
{
    public string Source { get; init; } = "nupkg";

    public string Ide { get; init; } = string.Empty;

    public string PluginsVersion { get; init; } = Scaffolder.OwnVersion;

    public string PluginsRepository { get; init; } = "https://github.com/AiDevHelpers/AiDevHelpers.Plugins.git";

    public string? Output { get; init; }
}

/// <summary>
/// Creates a plugin from the embedded dotnet new template. It works in a folder beside the target and moves it into place at the
/// end, so a failure leaves nothing half written.
/// </summary>
public static class Scaffolder
{
    private const string Prefix = "template/";

    private static readonly string[] Reserved = ["AiDevHelpers", "Microsoft", "System", "Plugin", "PluginName", "ModelContextProtocol", "Con", "Nul", "Prn", "Aux"];

    public static string OwnVersion => typeof(Scaffolder).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    /// <summary>Why the request cannot be done, or null.</summary>
    public static string? Check(ScaffoldRequest request)
    {
        static bool Matches(string value, string pattern) => Regex.IsMatch(value, pattern, RegexOptions.None, TimeSpan.FromSeconds(1));

        if (!Matches(request.Name, @"^[A-Z][A-Za-z0-9]{1,39}$") || Reserved.Contains(request.Name, StringComparer.OrdinalIgnoreCase))
        {
            return $"'{request.Name}' is not a plugin name: a capital letter, then letters and digits, and not a reserved word.";
        }

        if (!Matches(request.IdPrefix, @"^[a-z][a-z0-9]*(\.[a-z][a-z0-9]*)*$"))
        {
            return "--id-prefix is your own lowercase prefix, such as acme.";
        }

        if (!Matches(request.Author, "^[^<>&\"'\\\\$%\\r\\n]{1,80}$"))
        {
            return "--author is one line without < > & quotes, \\, $ or %.";
        }

        if (request.Source is not ("nupkg" or "submodule"))
        {
            return "--source is nupkg or submodule.";
        }

        if (request.Ide.Length > 0 && !Matches(request.Ide, @"^[a-z][a-z0-9-]*$"))
        {
            return "--ide is an IDE id such as vs2026.";
        }

        if (!Matches(request.PluginsVersion, @"^\d+(\.\d+){1,3}(-[0-9A-Za-z.-]+)?$"))
        {
            return $"'{request.PluginsVersion}' is not a version.";
        }

        var target = Target(request);
        return File.Exists(target) || (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any())
            ? $"{target} is not empty."
            : null;
    }

    public static string Target(ScaffoldRequest request) => Path.GetFullPath(request.Output ?? request.Name);

    public static async Task CreateAsync(ScaffoldRequest request, CancellationToken cancellationToken)
    {
        if (Check(request) is { } problem)
        {
            throw new InvalidOperationException(problem);
        }

        var target = Target(request);
        var parent = Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(parent);
        var work = Path.Combine(Path.GetTempPath(), "plugins-new-" + Guid.NewGuid().ToString("N"));
        var staged = Path.Combine(parent, ".new-" + Guid.NewGuid().ToString("N"));
        try
        {
            var template = Path.Combine(work, "template");
            Extract(template);
            // A private template hive: nothing is installed for the user.
            var hive = Path.Combine(work, "hive");
            await RunAsync("dotnet", parent, cancellationToken, "new", "install", template, "--debug:custom-hive", hive).ConfigureAwait(false);
            await RunAsync(
                "dotnet", parent, cancellationToken, "new", "aidevplugin", "--debug:custom-hive", hive, "-n", request.Name, "-o", staged,
                "--idPrefix", request.IdPrefix, "--pluginAuthor", request.Author, "--source", request.Source, "--ide", request.Ide,
                "--pluginsVersion", request.PluginsVersion).ConfigureAwait(false);
            if (request.Source == "submodule")
            {
                await RunAsync("git", staged, cancellationToken, "init", "-q", "-b", "main").ConfigureAwait(false);
                // A local repository as the source is a path the user typed, so it may be cloned.
                var local = Directory.Exists(request.PluginsRepository) ? "always" : "user";
                await RunAsync(
                    "git", staged, cancellationToken, "-c", "protocol.file.allow=" + local, "submodule", "add", "-q",
                    request.PluginsRepository, "external/Plugins").ConfigureAwait(false);
            }

            if (Directory.Exists(target))
            {
                Directory.Delete(target);
            }

            Directory.Move(staged, target);
        }
        finally
        {
            Delete(staged);
            Delete(work);
        }
    }

    private static void Extract(string folder)
    {
        var assembly = typeof(Scaffolder).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)))
        {
            var path = Path.Combine(folder, name[Prefix.Length..].Replace('\\', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var source = assembly.GetManifestResourceStream(name)!;
            using var file = File.Create(path);
            source.CopyTo(file);
        }
    }

    private static async Task RunAsync(string program, string folder, CancellationToken cancellationToken, params string[] arguments)
    {
        var start = new ProcessStartInfo(program) { WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errors = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"{program} {arguments[0]} failed: {(await errors.ConfigureAwait(false)).Trim()} {(await output.ConfigureAwait(false)).Trim()}");
        }
    }

    private static void Delete(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        try
        {
            // git makes its objects read-only, which stops a plain delete.
            foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A leftover in temp is harmless.
        }
    }
}
