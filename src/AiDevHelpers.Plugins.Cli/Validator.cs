using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using AiDevHelpers.Plugins.Loader;
using AiDevHelpers.Plugins.Manifest;

namespace AiDevHelpers.Plugins.Cli;

/// <summary>
/// Checks a plugin folder, zip or project: the files without running them, then a load in a child process. The load runs the
/// plugin's Setup, so validate your own plugins only.
/// </summary>
public static class Validator
{
    public static Task<Report> ValidateAsync(string input, IReadOnlyList<string> providers, TimeSpan timeout, CancellationToken cancellationToken) =>
        RunAsync(input, providers, timeout, smoke: null, deadline: default, cancellationToken);

    /// <summary>Validate, then run the smoke project's tests against the same staged folder.</summary>
    public static Task<Report> DevAsync(string project, string? smoke, IReadOnlyList<string> providers, TimeSpan deadline, CancellationToken cancellationToken)
    {
        var name = Path.GetFileNameWithoutExtension(project);
        name = name.EndsWith(".Core", StringComparison.Ordinal) ? name[..^5] : name;
        var folder = Path.GetDirectoryName(Path.GetFullPath(project))!;
        smoke ??= Path.GetFullPath(Path.Combine(folder, "..", "..", "tests", name + ".Smoke", name + ".Smoke.csproj"));
        return RunAsync(project, providers, TimeSpan.FromSeconds(10), smoke, deadline, cancellationToken);
    }

    private static async Task<Report> RunAsync(string input, IReadOnlyList<string> providers, TimeSpan timeout, string? smoke, TimeSpan deadline, CancellationToken cancellationToken)
    {
        var report = new Report();
        var scratch = Path.Combine(Path.GetTempPath(), "plugins-validate-" + Guid.NewGuid().ToString("N"));
        var root = Path.Combine(scratch, "plugins");
        Directory.CreateDirectory(root);
        try
        {
            var folder = await PrepareAsync(input, scratch, root, report, cancellationToken).ConfigureAwait(false);
            if (folder is null)
            {
                return report;
            }

            var provided = new HashSet<string>(StringComparer.Ordinal);
            foreach (var provider in providers)
            {
                var added = await PrepareAsync(provider, scratch, root, report, cancellationToken).ConfigureAwait(false);
                if (added is not null && ReadManifest(added) is { Manifest: { } offering })
                {
                    provided.UnionWith(offering.Provides.Select(p => p.Id));
                }
            }

            await CheckAsync(scratch, root, folder, provided, timeout, report, cancellationToken).ConfigureAwait(false);
            if (smoke is not null && report.Ok)
            {
                await SmokeAsync(scratch, root, folder, smoke, deadline, report, cancellationToken).ConfigureAwait(false);
            }

            return report;
        }
        finally
        {
            try
            {
                Directory.Delete(scratch, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Something the plugin left running may still hold a file.
            }
        }
    }

    /// <summary>The required contracts no --provider offers. A host contract is offered by the host, so it is never missing.</summary>
    internal static IReadOnlyList<string> MissingProviders(PluginManifest manifest, IReadOnlySet<string> provided) =>
        manifest.Requires.Where(q => !q.Optional && !HostContracts.IsReserved(q.Id) && !provided.Contains(q.Id)).Select(q => q.Id).ToList();

    private static async Task CheckAsync(string scratch, string root, string folder, HashSet<string> provided, TimeSpan timeout, Report report, CancellationToken cancellationToken)
    {
        var read = ReadManifest(folder);
        foreach (var error in read?.Errors ?? [])
        {
            report.Add(error.Code, error.Message);
        }

        var found = PluginDiscovery.Discover([new PluginRoot(root, PluginSource.BuiltIn)], safeMode: false);
        var name = Path.GetFileName(folder);
        var skips = found.Skipped.Where(s => Path.GetFileName(s.Folder) == name).ToList();
        var plugin = found.Plugins.FirstOrDefault(p => Path.GetFileName(p.Folder) == name);
        if (plugin is not null && PluginVerifier.Verify(plugin).Skipped is { } unverified)
        {
            skips.Add(unverified);
        }

        // Manifest errors are reported by their own codes, not once more as an invalid manifest.
        foreach (var skip in skips.Where(s => s.Reason != SkipReason.InvalidManifest || (read?.Errors.Count ?? 0) == 0))
        {
            report.Add("PLG" + (200 + (int)skip.Reason).ToString(CultureInfo.InvariantCulture), skip.Message);
        }

        if (plugin is null || skips.Count > 0)
        {
            return;
        }

        CheckDocuments(folder, plugin.Manifest, report);
        var missing = MissingProviders(plugin.Manifest, provided);
        if (missing.Count > 0)
        {
            report.Verified = false;
            report.Add("PLG525", $"Not loaded: no --provider was given for {string.Join(", ", missing)}.");
            return;
        }

        foreach (var ide in plugin.Manifest.SupportedIdes.Cast<string?>().Prepend(null))
        {
            await LoadAsync(scratch, root, folder, ide, timeout, report, cancellationToken).ConfigureAwait(false);
        }
    }

    private static void CheckDocuments(string folder, PluginManifest manifest, Report report)
    {
        var readme = Path.Combine(folder, "README.md");
        if (File.Exists(readme) && string.IsNullOrWhiteSpace(File.ReadAllText(readme)))
        {
            report.Add("PLG526", "README.md is empty.");
        }

        var changelog = Path.Combine(folder, "CHANGELOG.md");
        var version = Regex.Escape(manifest.Version.ToString());
        if (!File.Exists(changelog) || !Regex.IsMatch(File.ReadAllText(changelog), $@"(?<![\d.]){version}(?![\d.])", RegexOptions.None, TimeSpan.FromSeconds(1)))
        {
            report.Add("PLG526", $"CHANGELOG.md has no entry for {manifest.Version}.");
        }
    }

    private static async Task LoadAsync(string scratch, string root, string folder, string? ide, TimeSpan timeout, Report report, CancellationToken cancellationToken)
    {
        var result = Path.Combine(scratch, "result-" + Guid.NewGuid().ToString("N") + ".json");
        var (exit, errors) = await ChildAsync(timeout, cancellationToken, "load", root, folder, result, ide ?? string.Empty).ConfigureAwait(false);
        if (exit is null)
        {
            report.Add("PLG523", $"Loading did not finish within {timeout.TotalSeconds:0} seconds.");
            return;
        }

        if (!File.Exists(result))
        {
            var last = errors.Trim().Split('\n')[0].Trim();
            report.Add("PLG524", $"Loading ended with exit code {exit} and no result. {last}");
            return;
        }

        foreach (var finding in JsonSerializer.Deserialize<List<Finding>>(await File.ReadAllTextAsync(result, cancellationToken).ConfigureAwait(false), Report.Json)!)
        {
            report.Add(finding.Code, finding.Message, finding.Severity);
        }
    }

    private static async Task SmokeAsync(string scratch, string root, string folder, string project, TimeSpan deadline, Report report, CancellationToken cancellationToken)
    {
        if (!File.Exists(project))
        {
            report.Add("PLG530", $"There is no smoke project at {project}.");
            return;
        }

        var output = Path.Combine(scratch, "smoke");
        var (code, text) = await BuildAsync(cancellationToken, "build", project, "--nologo", "-v:q", "-o", output).ConfigureAwait(false);
        var assembly = Path.Combine(output, Path.GetFileNameWithoutExtension(project) + ".dll");
        if (code != 0 || !File.Exists(assembly))
        {
            report.Add("PLG533", $"The smoke project did not build. {FirstError(text)}");
            return;
        }

        var core = ReadManifest(folder)!.Manifest!.Core.File;
        if (File.Exists(Path.Combine(output, core)))
        {
            report.Add("PLG533", $"The smoke project references the plugin ({core}); it calls tools by name and must not.");
            return;
        }

        var result = Path.Combine(scratch, "smoke-result.json");
        var (exit, errors) = await ChildAsync(deadline, cancellationToken, "smoke", root, folder, assembly, result).ConfigureAwait(false);
        if (exit is null)
        {
            report.Add("PLG523", $"The smoke tests did not finish within {deadline.TotalSeconds:0} seconds.");
        }
        else if (!File.Exists(result))
        {
            report.Add("PLG524", $"The smoke tests ended with exit code {exit} and no result. {errors.Trim().Split('\n')[0].Trim()}");
        }
        else
        {
            var outcome = JsonSerializer.Deserialize<SmokeRunner.Outcome>(await File.ReadAllTextAsync(result, cancellationToken).ConfigureAwait(false), Report.Json)!;
            foreach (var finding in outcome.Results)
            {
                report.Add(finding.Code, finding.Message, finding.Severity);
            }

            foreach (var test in outcome.Tests)
            {
                report.Tests.Add(test);
            }
        }
    }

    // The tool run again as a child, so a hang or a crash of plugin code cannot take this process with it.
    private static async Task<(int? Exit, string Errors)> ChildAsync(TimeSpan timeout, CancellationToken cancellationToken, params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true };
        foreach (var argument in arguments.Prepend(typeof(Validator).Assembly.Location))
        {
            start.ArgumentList.Add(argument);
        }

        using var child = Process.Start(start)!;
        child.StandardInput.Close();
        // Drained so a chatty plugin cannot block; what it says is not part of the report.
        var output = child.StandardOutput.ReadToEndAsync(cancellationToken);
        var errors = child.StandardError.ReadToEndAsync(cancellationToken);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        try
        {
            await child.WaitForExitAsync(limit.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            child.Kill(entireProcessTree: true);
            return (null, string.Empty);
        }

        _ = await output.ConfigureAwait(false);
        return (child.ExitCode, await errors.ConfigureAwait(false));
    }

    private static async Task<(int Exit, string Output)> BuildAsync(CancellationToken cancellationToken, params string[] arguments)
    {
        var build = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments)
        {
            build.ArgumentList.Add(argument);
        }

        using var process = Process.Start(build)!;
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errors = process.StandardError.ReadToEndAsync(cancellationToken);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromMinutes(5));
        try
        {
            await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            process.Kill(entireProcessTree: true);
            return (-1, "The build did not finish within 5 minutes.");
        }

        _ = await errors.ConfigureAwait(false);
        return (process.ExitCode, await output.ConfigureAwait(false));
    }

    private static string? FirstError(string output) => output.Split('\n').FirstOrDefault(l => l.Contains(" error ", StringComparison.Ordinal))?.Trim();

    // A folder or zip is copied under its own name, so a wrong name is still found; a project is built first.
    private static async Task<string?> PrepareAsync(string input, string scratch, string root, Report report, CancellationToken cancellationToken)
    {
        var path = Path.GetFullPath(input);
        if (Directory.Exists(path))
        {
            var target = Path.Combine(root, Path.GetFileName(Path.TrimEndingDirectorySeparator(path)));
            foreach (var file in Directory.GetFiles(path, "*", SearchOption.AllDirectories))
            {
                var copy = Path.Combine(target, Path.GetRelativePath(path, file));
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(file, copy, overwrite: true);
            }

            return target;
        }

        if (File.Exists(path) && path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            var match = Regex.Match(Path.GetFileName(path), @"^(?<name>[A-Za-z0-9]+)-\d+(\.\d+)+\.zip$", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));
            if (!match.Success)
            {
                report.Add("PLG202", "A plugin zip is named <Name>-<version>.zip.");
                return null;
            }

            var target = Path.Combine(root, match.Groups["name"].Value);
            await ZipFile.ExtractToDirectoryAsync(path, target, cancellationToken).ConfigureAwait(false);
            return target;
        }

        if (File.Exists(path) && path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
        {
            var stage = Path.Combine(scratch, "stage-" + Guid.NewGuid().ToString("N"));
            var (code, output) = await BuildAsync(cancellationToken, "build", path, "--nologo", "-v:q", "-p:PluginStageRoot=" + stage).ConfigureAwait(false);
            var staged = Directory.Exists(stage) ? Directory.GetDirectories(stage) : [];
            if (code != 0 || staged.Length != 1)
            {
                var first = FirstError(output);
                report.Add("PLG527", code != 0 ? $"The build failed. {first}" : "The build staged no plugin: the project needs AiDevHelpers.Plugins.Sdk and PluginCommonAssembly.");
                return null;
            }

            return await PrepareAsync(staged[0], scratch, root, report, cancellationToken).ConfigureAwait(false);
        }

        report.Add("PLG200", $"{input} is not a plugin folder, zip or project.");
        return null;
    }

    private static ManifestResult? ReadManifest(string folder)
    {
        var file = Path.Combine(folder, "plugin.xml");
        if (!File.Exists(file))
        {
            return null;
        }

        using var stream = File.OpenRead(file);
        return PluginManifestReader.Read(stream);
    }
}
