using System.IO.Compression;
using System.Text.RegularExpressions;
using AiDevHelpers.Plugins.Loader;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

if (args.Length != 1 || !File.Exists(args[0]))
{
    Console.Error.WriteLine("usage: PluginCheck <PluginName>-<version>.zip");
    return 2;
}

var zip = Path.GetFullPath(args[0]);
var match = Regex.Match(Path.GetFileName(zip), @"^(?<name>.+)-\d+(\.\d+)+\.zip$", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));
if (!match.Success)
{
    Console.Error.WriteLine("The file name must be <PluginName>-<version>.zip.");
    return 1;
}

// Scratch stays beside the zip. The loader reads the assemblies into memory, so the folder can be deleted afterwards.
var scratch = Path.Combine(Path.GetDirectoryName(zip)!, ".check-" + Guid.NewGuid().ToString("N"));
try
{
    var root = Path.Combine(scratch, "plugins");
    await ZipFile.ExtractToDirectoryAsync(zip, Path.Combine(root, match.Groups["name"].Value)).ConfigureAwait(false);
    var discovery = PluginDiscovery.Discover([new PluginRoot(root, PluginSource.BuiltIn)], safeMode: false);
    var skipped = discovery.Skipped.ToList();
    foreach (var plugin in discovery.Plugins)
    {
        var verified = PluginVerifier.Verify(plugin);
        if (verified.Plugin is null)
        {
            skipped.Add(verified.Skipped!);
            continue;
        }

        var options = new PluginLoadOptions(Path.Combine(scratch, "data"), _ => new ConfigurationBuilder().Build(), NullLoggerFactory.Instance);
        var result = PluginActivator.Load(verified.Plugin, options);
        if (result.Plugin is null)
        {
            skipped.Add(result.Skipped!);
            continue;
        }

        using var loaded = result.Plugin;
        Console.WriteLine($"OK {loaded.Info.Id} {plugin.Manifest.Version}: {string.Join(", ", loaded.Tools.Select(t => t.Name))}");
    }

    foreach (var skip in skipped)
    {
        Console.Error.WriteLine($"{skip.Reason}: {skip.Message}");
    }

    return skipped.Count == 0 && discovery.Plugins.Count == 1 ? 0 : 1;
}
finally
{
    if (Directory.Exists(scratch))
    {
        Directory.Delete(scratch, recursive: true);
    }
}
