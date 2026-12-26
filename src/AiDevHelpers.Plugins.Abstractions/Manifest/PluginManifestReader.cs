using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;

namespace AiDevHelpers.Plugins.Manifest;

/// <summary>Reads and checks a plugin.xml against the shipped schema and the layout rules. Never throws for bad input.</summary>
public static class PluginManifestReader
{
    /// <summary>The newest plugin.xml schema version this build understands.</summary>
    public const int SupportedSchemaVersion = 1;

    private const string SchemaNamespace = "urn:aidevhelpers:plugin:1";
    private const string SchemaResource = "AiDevHelpers.Plugins.Manifest.plugin.xsd";

    private static readonly Lazy<XmlSchemaSet> Schemas = new(LoadSchemas);

    /// <summary>Reads the manifest from a stream.</summary>
    public static ManifestResult Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var errors = new List<ManifestError>();
        XDocument document;
        try
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 1_000_000 };
            using var reader = XmlReader.Create(stream, settings);
            document = XDocument.Load(reader, LoadOptions.SetLineInfo);
        }
        catch (XmlException exception)
        {
            return Failed("PLG100", $"plugin.xml is not well-formed XML: {exception.Message}");
        }

        // The validator only warns about an element the schema does not declare, so the root is checked here.
        if (document.Root!.Name != XName.Get("Plugin", SchemaNamespace))
        {
            return Failed("PLG101", "plugin.xml does not match the schema: the root element must be Plugin.");
        }

        document.Validate(Schemas.Value, (_, e) => errors.Add(new ManifestError("PLG101", $"plugin.xml does not match the schema: {e.Message}")));
        if (errors.Count > 0)
        {
            return new ManifestResult(null, errors);
        }

        try
        {
            return Build(document.Root!, errors);
        }
        catch (Exception exception) when (exception is FormatException or OverflowException or ArgumentException)
        {
            // The schema limits the shape of a number, not its size.
            return Failed("PLG103", $"plugin.xml has a value that cannot be read: {exception.Message}");
        }
    }

    private static ManifestResult Build(XElement root, List<ManifestError> errors)
    {
        XName N(string local) => XName.Get(local, SchemaNamespace);

        var schemaVersion = int.Parse((string)root.Attribute("SchemaVersion")!, CultureInfo.InvariantCulture);
        if (schemaVersion > SupportedSchemaVersion)
        {
            return Failed("PLG102", $"plugin.xml uses schema version {schemaVersion}; this host reads up to {SupportedSchemaVersion}.");
        }

        var isIdeBased = XmlConvert.ToBoolean((string)root.Attribute("IsIdeBased")!);
        var ides = root.Element(N("SupportedIdes"))!.Elements(N("Ide")).Select(e => e.Value).ToList();
        if (!isIdeBased && ides.Count > 0)
        {
            errors.Add(new ManifestError("PLG110", "A plugin that is not IDE based lists no supported IDEs."));
        }

        if (isIdeBased && ides.Count == 0)
        {
            errors.Add(new ManifestError("PLG110", "An IDE based plugin lists at least one supported IDE."));
        }

        var assemblies = root.Element(N("Assemblies"))!;
        var ideAssemblies = assemblies.Elements(N("IdeAssembly"))
            .GroupBy(e => (string)e.Attribute("Ide")!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => ToEntry(g.First()), StringComparer.Ordinal);
        foreach (var ide in ides.Where(ide => !ideAssemblies.ContainsKey(ide)))
        {
            errors.Add(new ManifestError("PLG111", $"No assembly for the supported IDE {ide}."));
        }

        var dataEntries = root.Element(N("DataEntries"))!.Elements(N("Entry"))
            .Select(e => new DataEntry(
                (string)e.Attribute("Name")!,
                Enum.Parse<DataEntryKind>((string)e.Attribute("Kind")!),
                Enum.Parse<DataRebuild>((string)e.Attribute("Rebuild")!)))
            .ToList();
        foreach (var duplicate in dataEntries.GroupBy(d => d.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            errors.Add(new ManifestError("PLG113", $"The data entry {duplicate.Key} is declared twice."));
        }

        if (errors.Count > 0)
        {
            return new ManifestResult(null, errors);
        }

        var typeText = (string)root.Attribute("Type")!;
        var type = Enum.TryParse<PluginType>(typeText, ignoreCase: false, out var parsed) && Enum.IsDefined(parsed) ? parsed : PluginType.Unknown;
        var fallback = Enum.Parse<IdeFallback>((string?)root.Attribute("FallbackBehavior") ?? nameof(IdeFallback.Standalone));
        var manifest = new PluginManifest(
            (string)root.Attribute("Id")!,
            (string)root.Attribute("Name")!,
            (string)root.Attribute("DisplayNameKey")!,
            Version.Parse((string)root.Attribute("Version")!),
            int.Parse((string)root.Attribute("ApiVersion")!, CultureInfo.InvariantCulture),
            type,
            isIdeBased,
            fallback,
            ides,
            ToEntry(assemblies.Element(N("Common"))!),
            ToEntry(assemblies.Element(N("Core"))!),
            ideAssemblies,
            assemblies.Elements(N("Library")).Select(ToEntry).ToList(),
            root.Element(N("Tools"))!.Elements(N("Tool")).Select(e => (string)e.Attribute("Name")!).ToList(),
            dataEntries);
        return new ManifestResult(manifest, []);
    }

    private static AssemblyEntry ToEntry(XElement element) => new((string)element.Attribute("File")!, (string)element.Attribute("Sha256")!);

    private static ManifestResult Failed(string code, string message) => new(null, [new ManifestError(code, message)]);

    private static XmlSchemaSet LoadSchemas()
    {
        using var stream = typeof(PluginManifestReader).Assembly.GetManifestResourceStream(SchemaResource)
            ?? throw new InvalidOperationException("The plugin.xml schema is not embedded.");
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        var set = new XmlSchemaSet { XmlResolver = null };
        set.Add(SchemaNamespace, reader);
        set.Compile();
        return set;
    }
}
