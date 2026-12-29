using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using AiDevHelpers.Plugins.Manifest;

// Stages a built plugin: the DLLs the host does not have, README, CHANGELOG, satellites and a plugin.xml made of what the
// source generator recorded in the assembly plus the files' hashes. Plugin code is not run.
try
{
    var values = args.Length == 1 && args[0].StartsWith('@') ? File.ReadAllLines(args[0][1..]) : args;
    var options = values.Select(v => v.Split('=', 2)).ToLookup(pair => pair[0], pair => pair[1], StringComparer.Ordinal);
    string One(string name) => options[name].Single();

    var assembly = One("--assembly");
    var binaries = One("--binaries");
    var project = One("--project");
    var fragment = ReadFragment(assembly)
        ?? throw new InvalidDataException($"{Path.GetFileName(assembly)} has no plugin: mark a partial class with [McpPlugin].");
    var root = fragment.Root!;
    XNamespace ns = root.Name.Namespace;
    var name = (string)root.Attribute("Name")!;
    if (!name.All(char.IsAsciiLetterOrDigit))
    {
        throw new InvalidDataException($"The plugin name {name} must be letters and digits.");
    }

    var core = Path.GetFileName(assembly);
    var common = One("--common");
    var contracts = options["--contract"].ToList();
    var ides = options["--ide"].Select(v => v.Split('=', 2)).ToDictionary(v => v[0], v => v[1], StringComparer.Ordinal);
    var excluded = options["--required"].ToHashSet(StringComparer.OrdinalIgnoreCase);
    var libraries = Directory.GetFiles(binaries, "*.dll").Select(Path.GetFileName).Select(f => f!)
        .Where(f => !IsHostProvided(f) && !excluded.Contains(f) && f != core && f != common && !contracts.Contains(f) && !ides.ContainsValue(f))
        .Order(StringComparer.Ordinal).ToList();

    // Only this plugin's own folder is cleared, so a removed dependency does not linger.
    var folder = Path.Combine(One("--stage"), name);
    if (Directory.Exists(folder))
    {
        Directory.Delete(folder, recursive: true);
    }

    Directory.CreateDirectory(folder);
    var shipped = new List<string>();
    XElement Add(string element, string file, params object[] more)
    {
        var target = Path.Combine(folder, file);
        File.Copy(Path.Combine(binaries, file), target);
        shipped.Add(file);
        return new XElement(ns + element, new XAttribute("File", file), new XAttribute("Sha256", Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(target)))), more);
    }

    var assemblies = new XElement(ns + "Assemblies", Add("Common", common), Add("Core", core));
    assemblies.Add(ides.OrderBy(i => i.Key, StringComparer.Ordinal).Select(i => Add("IdeAssembly", i.Value, new XAttribute("Ide", i.Key))).ToList());
    assemblies.Add(libraries.Select(f => Add("Library", f)).ToList());
    assemblies.Add(contracts.Order(StringComparer.Ordinal).Select(f => Add("Contract", f)).ToList());
    root.Element(ns + "SupportedIdes")!.AddAfterSelf(assemblies);

    foreach (var document in new[] { "README.md", "CHANGELOG.md" })
    {
        var source = Path.Combine(project, document);
        if (!File.Exists(source))
        {
            throw new InvalidDataException($"{document} is missing from {project}.");
        }

        File.Copy(source, Path.Combine(folder, document));
    }

    foreach (var culture in Directory.GetDirectories(binaries))
    {
        foreach (var satellite in Directory.GetFiles(culture, "*.resources.dll")
            .Where(f => shipped.Contains(Path.GetFileName(f).Replace(".resources.dll", ".dll", StringComparison.Ordinal))))
        {
            var into = Directory.CreateDirectory(Path.Combine(folder, Path.GetFileName(culture)));
            File.Copy(satellite, Path.Combine(into.FullName, Path.GetFileName(satellite)));
        }
    }

    var manifest = Path.Combine(folder, "plugin.xml");
    File.WriteAllText(manifest, fragment.ToString().ReplaceLineEndings("\n") + "\n", new UTF8Encoding(false));
    IReadOnlyList<ManifestError> errors;
    using (var stream = File.OpenRead(manifest))
    {
        errors = PluginManifestReader.Read(stream).Errors;
    }

    foreach (var error in errors)
    {
        Console.Error.WriteLine($"{manifest}: error {error.Code}: {error.Message}");
    }

    if (errors.Count > 0)
    {
        File.Delete(manifest);
        return 1;
    }

    Console.WriteLine($"Staged {folder}");
    if (options["--zip"].SingleOrDefault() is { } packages)
    {
        var zip = Path.Combine(Directory.CreateDirectory(Path.GetFullPath(packages, project)).FullName, $"{name}-{(string)root.Attribute("Version")!}.zip");
        File.Delete(zip);
        ZipFile.CreateFromDirectory(folder, zip);
        Console.WriteLine($"Packed {zip}");
    }

    return 0;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or BadImageFormatException or InvalidOperationException)
{
    Console.Error.WriteLine($"plugin: error PLG301: {ex.Message}");
    return 1;
}

// What the host already has; a plugin never ships these.
#pragma warning disable CA1861 // A build tool: allocation per file does not matter.
static bool IsHostProvided(string file) =>
    file.Equals("AiDevHelpers.Plugins.Abstractions.dll", StringComparison.OrdinalIgnoreCase)
    || file.Equals("Microsoft.Extensions.Primitives.dll", StringComparison.OrdinalIgnoreCase)
    || file.Equals("Microsoft.Extensions.Hosting.Abstractions.dll", StringComparison.OrdinalIgnoreCase)
    || file.Equals("Microsoft.Extensions.Diagnostics.Abstractions.dll", StringComparison.OrdinalIgnoreCase)
    || file.Equals("Microsoft.Extensions.FileProviders.Abstractions.dll", StringComparison.OrdinalIgnoreCase)
    || new[] { "ModelContextProtocol", "Microsoft.Extensions.DependencyInjection", "Microsoft.Extensions.Configuration", "Microsoft.Extensions.Logging", "Microsoft.Extensions.Options", "Microsoft.Extensions.AI" }
        .Any(prefix => file.StartsWith(prefix + ".", StringComparison.OrdinalIgnoreCase));

static XDocument? ReadFragment(string assembly)
{
    using var stream = File.OpenRead(assembly);
    using var pe = new PEReader(stream);
    var reader = pe.GetMetadataReader();
    foreach (var handle in reader.GetAssemblyDefinition().GetCustomAttributes())
    {
        var attribute = reader.GetCustomAttribute(handle);

        // Only AssemblyMetadataAttribute holds two strings for certain; other blobs are not read.
        if (attribute.Constructor.Kind != HandleKind.MemberReference
            || reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent is not { Kind: HandleKind.TypeReference } parent
            || !reader.StringComparer.Equals(reader.GetTypeReference((TypeReferenceHandle)parent).Name, "AssemblyMetadataAttribute"))
        {
            continue;
        }

        var blob = reader.GetBlobReader(attribute.Value);
        blob.ReadUInt16();
        if (blob.ReadSerializedString() == "AiDevHelpers.PluginManifest")
        {
            return XDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(blob.ReadSerializedString()!)));
        }
    }

    return null;
}
