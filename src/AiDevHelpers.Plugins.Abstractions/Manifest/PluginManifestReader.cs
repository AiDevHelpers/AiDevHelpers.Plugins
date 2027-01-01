using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;

namespace AiDevHelpers.Plugins.Manifest;

/// <summary>Reads and checks a plugin.xml against the shipped schema and the layout rules. Never throws for bad input.</summary>
public static class PluginManifestReader
{
    /// <summary>The newest plugin.xml schema version this build understands.</summary>
    public const int SupportedSchemaVersion = 4;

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

        // A newer schema is named before the old schema rejects what it does not know.
        if (int.TryParse((string?)document.Root.Attribute("SchemaVersion"), NumberStyles.None, CultureInfo.InvariantCulture, out var declared)
            && declared > SupportedSchemaVersion)
        {
            return Failed("PLG102", $"plugin.xml uses schema version {declared}; this host reads up to {SupportedSchemaVersion}.");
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

        var contractAssemblies = assemblies.Elements(N("Contract")).Select(ToEntry).ToList();
        var provides = root.Element(N("Provides"))?.Elements(N("Contract"))
            .Select(e => new ProvidedContract((string)e.Attribute("Id")!, Version.Parse((string)e.Attribute("Version")!), (string)e.Attribute("Assembly")!))
            .ToList() ?? [];
        var requires = root.Element(N("Requires"))?.Elements(N("Contract"))
            .Select(e => new RequiredContract(
                (string)e.Attribute("Id")!,
                Version.Parse((string)e.Attribute("Range")!),
                XmlConvert.ToBoolean((string?)e.Attribute("Optional") ?? "false"),
                e.Attribute("MaxLevel") is { } level ? Enum.Parse<DangerLevel>(level.Value) : null))
            .ToList() ?? [];
        if (schemaVersion < 2 && (contractAssemblies.Count > 0 || provides.Count > 0 || requires.Count > 0))
        {
            errors.Add(new ManifestError("PLG114", "Contracts need SchemaVersion 2."));
        }

        foreach (var duplicate in provides.Select(c => c.Id).GroupBy(id => id, StringComparer.Ordinal)
            .Concat(requires.Select(c => c.Id).GroupBy(id => id, StringComparer.Ordinal)).Where(g => g.Count() > 1))
        {
            errors.Add(new ManifestError("PLG115", $"The contract {duplicate.Key} is declared twice."));
        }

        foreach (var self in provides.Where(c => requires.Any(q => string.Equals(q.Id, c.Id, StringComparison.Ordinal))))
        {
            errors.Add(new ManifestError("PLG116", $"A plugin cannot require the contract {self.Id} it provides."));
        }

        // The host's own contract ids are never provided by a plugin, whatever the schema.
        foreach (var reserved in provides.Where(c => HostContracts.IsReserved(c.Id)))
        {
            errors.Add(new ManifestError("PLG122", $"The contract {reserved.Id} is in the host's namespace and cannot be provided by a plugin."));
        }

        foreach (var lost in provides.Where(c => !contractAssemblies.Any(e => string.Equals(e.File, c.Assembly, StringComparison.OrdinalIgnoreCase))))
        {
            errors.Add(new ManifestError("PLG117", $"{lost.Assembly} is not listed as a contract assembly."));
        }

        var toolDetails = root.Element(N("Tools"))!.Elements(N("Tool"))
            .Select(e => new ManifestTool(
                (string)e.Attribute("Name")!,
                (string?)e.Attribute("Category"),
                e.Attribute("Danger") is { Value: not "None" } danger ? Enum.Parse<DangerLevel>(danger.Value) : null,
                e.Attribute("DefaultMode") is { } mode ? Enum.Parse<ToolMode>(mode.Value) : null,
                ReadTimeLimit(e, errors)))
            .ToList();
        var settingsElement = root.Element(N("Settings"));
        var capabilitiesElement = root.Element(N("Capabilities"));
        var describesTools = root.Element(N("Tools"))!.Elements(N("Tool"))
            .Any(e => e.Attribute("Category") is not null || e.Attribute("Danger") is not null || e.Attribute("DefaultMode") is not null);
        var pagesElement = root.Element(N("Pages"));
        var policyElement = root.Element(N("PolicyItems"));
        if (schemaVersion < 3 && (settingsElement is not null || capabilitiesElement is not null || describesTools || pagesElement is not null || policyElement is not null))
        {
            errors.Add(new ManifestError("PLG118", "Settings, pages, policy items, capabilities and tool category, danger or default mode need SchemaVersion 3."));
        }

        // Schema 4 fields: each one is refused under an older schema with its own code, so a plugin cannot get them silently.
        var timeLimitTools = root.Element(N("Tools"))!.Elements(N("Tool")).Any(e => e.Attribute("TimeLimitSeconds") is not null);
        var replacesAttribute = root.Attribute("Replaces");
        var modelCapabilityAttribute = root.Attribute("ModelCapability");
        var hostRequires = requires.Any(q => HostContracts.IsReserved(q.Id));
        if (schemaVersion < 4 && (timeLimitTools || replacesAttribute is not null || modelCapabilityAttribute is not null || hostRequires))
        {
            errors.Add(new ManifestError("PLG123", "A time limit, a replaced category, a model capability and a host contract need SchemaVersion 4."));
        }

        ModelCapability? modelCapability = null;
        if (modelCapabilityAttribute is not null)
        {
            var names = Enum.GetNames<ModelCapability>();
            if (Array.IndexOf(names, modelCapabilityAttribute.Value) >= 0)
            {
                modelCapability = Enum.Parse<ModelCapability>(modelCapabilityAttribute.Value, ignoreCase: false);
            }
            else
            {
                errors.Add(new ManifestError("PLG124", $"The model capability {modelCapabilityAttribute.Value} is not one of: {string.Join(", ", names)}."));
            }
        }

        var replaces = (string?)replacesAttribute;

        var settings = ManifestSettings.Read(settingsElement, SchemaNamespace, errors);
        var pages = ManifestContributions.ReadPages(pagesElement, SchemaNamespace, settings, errors);
        var policyItems = ManifestContributions.ReadPolicyItems(policyElement, SchemaNamespace, [.. toolDetails.Select(t => t.Name)], [.. provides.Select(p => p.Id)], errors);
        var capabilities = capabilitiesElement?.Elements(N("Capability"))
            .Select(e => Enum.Parse<PluginCapability>((string)e.Attribute("Name")!))
            .Distinct()
            .ToList() ?? [];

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
            toolDetails.Select(t => t.Name).ToList(),
            dataEntries)
        {
            ToolDetails = toolDetails,
            Settings = settings,
            Pages = pages,
            PolicyItems = policyItems,
            Capabilities = capabilities,
            ContractAssemblies = contractAssemblies,
            Provides = provides,
            Requires = requires,
            SchemaVersion = schemaVersion,
            Replaces = replaces,
            ModelCapability = modelCapability,
        };
        return new ManifestResult(manifest, []);
    }

    /// <summary>Reads a tool's time limit. Anything that is not a whole number of seconds in range is refused; the default is used meanwhile.</summary>
    private static int ReadTimeLimit(XElement tool, List<ManifestError> errors)
    {
        var text = (string?)tool.Attribute("TimeLimitSeconds");
        if (text is null)
        {
            return HostLimits.DefaultToolTimeSeconds;
        }

        if (long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds is >= 1 and <= HostLimits.MaxToolTimeSeconds)
        {
            return (int)seconds;
        }

        errors.Add(new ManifestError("PLG121", $"The tool {(string)tool.Attribute("Name")!} declares a time limit that is not a whole number of seconds from 1 to {HostLimits.MaxToolTimeSeconds}."));
        return HostLimits.DefaultToolTimeSeconds;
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
