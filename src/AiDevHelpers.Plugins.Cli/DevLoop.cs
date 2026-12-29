using System.Diagnostics;
using System.Xml.Linq;
using AiDevHelpers.Plugins.Manifest;

namespace AiDevHelpers.Plugins.Cli;

/// <summary><c>plugins dev --host</c>: says whether the installed host already loads the built plugin and how to change that.</summary>
public static class DevHost
{
    public static async Task<int> RunAsync(string project, string? hostExe, TextWriter output, CancellationToken cancellationToken)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(project))!;
        var stage = Path.Combine(folder, "obj", "Debug", "net10.0", "plugin");
        var exe = hostExe ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "AiDevHelpers", "AiDevHelpers.Host.exe");
        var status = "no host found";
        if (File.Exists(exe))
        {
            var start = new ProcessStartInfo(exe) { RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in new[] { "plugins", "dev", "list" })
            {
                start.ArgumentList.Add(argument);
            }

            using var process = Process.Start(start)!;
            var listed = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var errors = process.StandardError.ReadToEndAsync(cancellationToken);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(TimeSpan.FromSeconds(30));
            await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
            _ = await errors.ConfigureAwait(false);
            status = (await listed.ConfigureAwait(false)).Contains(stage, StringComparison.OrdinalIgnoreCase)
                ? "the host loads this folder"
                : "the host does not load this folder";
        }

        await output.WriteLineAsync($"Plugin folder: {stage}{(Directory.Exists(stage) ? string.Empty : " (not built yet)")}").ConfigureAwait(false);
        await output.WriteLineAsync($"Host: {exe}: {status}.").ConfigureAwait(false);
        await output.WriteLineAsync("Run these elevated, then restart the server. Rebuilding changes the hashes, so restart after each build.").ConfigureAwait(false);
        await output.WriteLineAsync($"  & \"{exe}\" plugins dev add \"{stage}\"").ConfigureAwait(false);
        var manifest = Directory.Exists(stage) ? Directory.EnumerateFiles(stage, "plugin.xml", SearchOption.AllDirectories).FirstOrDefault() : null;
        var id = manifest is null ? "<plugin id>" : XDocument.Load(manifest).Root?.Attribute("Id")?.Value ?? "<plugin id>";
        // The host denies a plugin that has no policy, so adding the folder is not enough.
        await output.WriteLineAsync($"  & \"{exe}\" plugins enable {id}").ConfigureAwait(false);
        await output.WriteLineAsync("To undo:").ConfigureAwait(false);
        await output.WriteLineAsync($"  & \"{exe}\" plugins dev remove \"{stage}\"").ConfigureAwait(false);
        await output.WriteLineAsync($"  & \"{exe}\" plugins remove {id}").ConfigureAwait(false);
        return 0;
    }
}
