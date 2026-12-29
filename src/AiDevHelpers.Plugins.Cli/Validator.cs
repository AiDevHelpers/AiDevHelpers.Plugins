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
    public static async Task<Report> ValidateAsync(string input, IReadOnlyList<string> providers, TimeSpan timeout, CancellationToken cancellationToken)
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
        var missing = plugin.Manifest.Requires.Where(q => !q.Optional && !provided.Contains(q.Id)).Select(q => q.Id).ToList();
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
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true };
        foreach (var argument in new[] { typeof(Validator).Assembly.Location, "load", root, folder, result, ide ?? string.Empty })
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
            report.Add("PLG523", $"Loading did not finish within {timeout.TotalSeconds:0} seconds.");
            return;
        }

        if (!File.Exists(result))
        {
            var last = (await errors.ConfigureAwait(false)).Trim().Split('\n').FirstOrDefault()?.Trim();
            report.Add("PLG524", $"Loading ended with exit code {child.ExitCode} and no result. {last}");
            return;
        }

        _ = output;
        foreach (var finding in JsonSerializer.Deserialize<List<Finding>>(await File.ReadAllTextAsync(result, cancellationToken).ConfigureAwait(false), Report.Json)!)
        {
            report.Add(finding.Code, finding.Message, finding.Severity);
        }
    }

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
            var build = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true };
            foreach (var argument in new[] { "build", path, "--nologo", "-v:q", "-p:PluginStageRoot=" + stage })
            {
                build.ArgumentList.Add(argument);
            }

            using var process = Process.Start(build)!;
            var output = await process.StandardOutput.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            var staged = Directory.Exists(stage) ? Directory.GetDirectories(stage) : [];
            if (process.ExitCode != 0 || staged.Length != 1)
            {
                var first = output.Split('\n').FirstOrDefault(l => l.Contains(" error ", StringComparison.Ordinal))?.Trim();
                report.Add("PLG527", process.ExitCode != 0 ? $"The build failed. {first}" : "The build staged no plugin: the project needs AiDevHelpers.Plugins.Sdk and PluginCommonAssembly.");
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
