using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace AiDevHelpers.Plugins.Sdk;

/// <summary>
/// Gives the [McpPlugin] class its Info, tool list, pages and policy items, and records the rest of plugin.xml in the assembly
/// for the manifest tool. What can only be judged from the whole manifest is left to the manifest reader.
/// </summary>
#pragma warning disable CA1861 // Short arrays at build time.
[Generator]
public sealed class PluginGenerator : IIncrementalGenerator
{
    private const string Prefix = "AiDevHelpers.Plugins.";
    private static readonly XNamespace Ns = "urn:aidevhelpers:plugin:1";

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context) =>
        context.RegisterSourceOutput(context.CompilationProvider.Combine(context.AnalyzerConfigOptionsProvider), (output, input) => Generate(output, input.Left, input.Right));

    private static void Generate(SourceProductionContext output, Compilation compilation, AnalyzerConfigOptionsProvider options)
    {
        var types = Types(compilation.Assembly.GlobalNamespace).ToList();
        var plugins = types.Where(t => Attribute(t, Prefix + "McpPluginAttribute") != null).ToList();
        if (plugins.Count == 0)
        {
            return;
        }

        var plugin = plugins[0];
        var failed = false;
        void Report(string id, string message, ISymbol at)
        {
            failed = true;
            var descriptor = new DiagnosticDescriptor(id, message, "{0}", "Plugin", DiagnosticSeverity.Error, true,
                helpLinkUri: "https://github.com/AiDevHelpers/AiDevHelpers.Plugins/blob/main/docs/errors.md#" + id.ToLowerInvariant());
            output.ReportDiagnostic(Diagnostic.Create(descriptor, at.Locations.FirstOrDefault(), message));
        }

        if (plugins.Count > 1)
        {
            Report("PLG414", "A plugin assembly has one [McpPlugin] class.", plugins[1]);
        }

        var partial = plugin.DeclaringSyntaxReferences.Select(r => r.GetSyntax()).OfType<ClassDeclarationSyntax>()
            .All(c => c.Modifiers.Any(SyntaxKind.PartialKeyword));
        if (!partial || plugin.ContainingType != null || plugin.IsGenericType)
        {
            Report("PLG410", "The [McpPlugin] class must be a partial class that is not nested or generic.", plugin);
        }

        foreach (var member in new[] { "Info", "GetTools", "GetPages", "GetPolicyItems" }.Where(m => plugin.GetMembers(m).Length > 0))
        {
            Report("PLG411", $"{member} is generated from the attributes: remove the hand-written one.", plugin);
        }

        options.GlobalOptions.TryGetValue("build_property.PluginVersion", out var version);
        version = string.IsNullOrEmpty(version) ? "1.0.0" : version!;
        var main = Attribute(plugin, Prefix + "McpPluginAttribute")!;
        var id = Text(main, 0);
        var name = Text(main, 1);
        var description = Text(main, 2);
        var apiVersion = (int)(compilation.GetTypeByMetadataName(Prefix + "PluginApiVersion")?.GetMembers("Current").OfType<IFieldSymbol>().FirstOrDefault()?.ConstantValue ?? 1);

        var tools = Tools(types, id, Report);

        var root = new XElement(
            Ns + "Plugin",
            new XAttribute("SchemaVersion", 3),
            new XAttribute("Id", id),
            new XAttribute("Name", name),
            new XAttribute("DisplayNameKey", Named(main, "DisplayNameKey") as string ?? "Plugin_Name"),
            new XAttribute("Version", version),
            new XAttribute("ApiVersion", apiVersion),
            new XAttribute("Type", EnumName(main, "Type") ?? "Other"),
            new XAttribute("IsIdeBased", Named(main, "IsIdeBased") as bool? ?? false),
            new XAttribute("FallbackBehavior", EnumName(main, "FallbackBehavior") ?? "Standalone"),
            new XElement(Ns + "SupportedIdes", Words(main, "SupportedIdes").Select(i => new XElement(Ns + "Ide", i))),
            new XElement(Ns + "Tools", tools.Select(t => new XElement(
                Ns + "Tool",
                new XAttribute("Name", t.Name),
                new XAttribute("Category", id),
                new XAttribute("Danger", t.Danger),
                new XAttribute("DefaultMode", t.Mode)))),
            new XElement(Ns + "DataEntries", All(plugin, "PluginDataAttribute").Select(a => new XElement(
                Ns + "Entry",
                new XAttribute("Name", Text(a, 0)),
                new XAttribute("Kind", EnumName(a.ConstructorArguments[1])),
                new XAttribute("Rebuild", EnumName(a.ConstructorArguments[2]))))));

        AddList(root, "Provides", All(plugin, "ProvidesContractAttribute").Select(a => new XElement(
            Ns + "Contract", new XAttribute("Id", Text(a, 0)), new XAttribute("Version", Text(a, 1)), new XAttribute("Assembly", Text(a, 2)))));
        AddList(root, "Requires", All(plugin, "RequiresContractAttribute").Select(a =>
        {
            var contract = new XElement(Ns + "Contract", new XAttribute("Id", Text(a, 0)), new XAttribute("Range", Text(a, 1)));
            if (Named(a, "Optional") as bool? == true)
            {
                contract.Add(new XAttribute("Optional", true));
            }

            var level = EnumName(a, "MaxLevel");
            if (level != null && level != "None")
            {
                contract.Add(new XAttribute("MaxLevel", level));
            }

            return contract;
        }));
        AddList(root, "Settings", Settings(plugin, Report));

        var sections = All(plugin, "SettingsSectionAttribute").ToList();
        var pages = All(plugin, "SettingsPageAttribute").ToList();
        foreach (var orphan in sections.Where(s => pages.All(p => Text(p, 0) != Text(s, 0))))
        {
            Report("PLG417", $"The section {Text(orphan, 1)} belongs to the page {Text(orphan, 0)}, which is not declared.", plugin);
        }

        AddList(root, "Pages", pages.Select(p => new XElement(
            Ns + "Page",
            new XAttribute("Id", Text(p, 0)),
            new XAttribute("Title", Text(p, 1)),
            new XAttribute("Order", Named(p, "Order") ?? 0),
            sections.Where(s => Text(s, 0) == Text(p, 0)).Select(s => new XElement(
                Ns + "Section",
                new XAttribute("Id", Text(s, 1)),
                new XAttribute("Title", Text(s, 2)),
                new XAttribute("Order", Named(s, "Order") ?? 0),
                Values(s.ConstructorArguments[3]).Select(k => new XElement(Ns + "SettingRef", new XAttribute("Key", k))))))));

        var items = All(plugin, "PolicyItemAttribute").ToList();
        AddList(root, "PolicyItems", items.Select(a =>
        {
            var item = new XElement(
                Ns + "PolicyItem",
                new XAttribute("Id", Text(a, 0)),
                new XAttribute("Title", Text(a, 1)),
                new XAttribute("Description", Text(a, 2)),
                new XAttribute("DefaultMode", EnumName(a.ConstructorArguments[3])),
                new XAttribute("Danger", EnumName(a.ConstructorArguments[4])),
                new XAttribute("Security", EnumName(a, "Security") ?? "GlobalOnly"));
            foreach (var list in new[] { "Tools", "Contracts" })
            {
                var words = Words(a, list);
                if (words.Count > 0)
                {
                    item.Add(new XAttribute(list, string.Join(" ", words)));
                }
            }

            return item;
        }));
        AddList(root, "Capabilities", All(plugin, "PluginCapabilityAttribute").Select(a => new XElement(
            Ns + "Capability", new XAttribute("Name", EnumName(a.ConstructorArguments[0])))));

        if (failed)
        {
            return;
        }

        output.AddSource("Plugin.g.cs", Code(plugin, root, id, name, version, description, items.Count > 0));
    }

    private static string Code(INamedTypeSymbol plugin, XElement root, string id, string name, string version, string description, bool hasPolicy)
    {
        var code = new StringBuilder("// <auto-generated/>\n#nullable enable\n");
        code.Append("[assembly: global::System.Reflection.AssemblyMetadata(\"AiDevHelpers.PluginManifest\", \"")
            .Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(root.ToString()))).Append("\")]\n");
        var space = plugin.ContainingNamespace.IsGlobalNamespace ? null : plugin.ContainingNamespace.ToDisplayString();
        if (space != null)
        {
            code.Append("namespace ").Append(space).Append("\n{\n");
        }

        code.Append("partial class ").Append(plugin.Name)
            .Append(" : global::AiDevHelpers.Plugins.IMcpPlugin, global::AiDevHelpers.Plugins.IToolProvider, global::AiDevHelpers.Plugins.Settings.ISettingsContributor");
        if (hasPolicy)
        {
            code.Append(", global::AiDevHelpers.Plugins.Settings.IPolicyContributor");
        }

        code.Append("\n{\n");
        code.Append("    public global::AiDevHelpers.Plugins.PluginInfo Info { get; } = new(").Append(Literal(id)).Append(", ").Append(Literal(name))
            .Append(", new global::System.Version(").Append(Literal(version)).Append("), ").Append(Literal(description))
            .Append(", global::AiDevHelpers.Plugins.PluginApiVersion.Current);\n");

        List(code, "ToolDescriptor", "GetTools", root.Element(Ns + "Tools")!.Elements().Select(t =>
            $"new({Literal(t, "Name")}, {Literal(t, "Category")}, global::AiDevHelpers.Plugins.DangerLevel.{(string)t.Attribute("Danger")!}, global::AiDevHelpers.Plugins.ToolMode.{(string)t.Attribute("DefaultMode")!})"));
        List(code, "Settings.PageDescriptor", "GetPages", root.Elements(Ns + "Pages").Elements().Select(p =>
            $"new({Literal(p, "Id")}, {Literal(p, "Title")}, new global::AiDevHelpers.Plugins.Settings.SectionDescriptor[] {{ {string.Join(", ", p.Elements().Select(s => $"new({Literal(s, "Id")}, {Literal(s, "Title")}, new string[] {{ {string.Join(", ", s.Elements().Select(r => Literal(r, "Key")))} }}) {{ Order = {(string)s.Attribute("Order")!} }}"))} }}) {{ Order = {(string)p.Attribute("Order")!} }}"));
        if (hasPolicy)
        {
            List(code, "Settings.PolicyItemDescriptor", "GetPolicyItems", root.Elements(Ns + "PolicyItems").Elements().Select(i =>
                $"new({Literal(i, "Id")}, {Literal(i, "Title")}, {Literal(i, "Description")}, global::AiDevHelpers.Plugins.ToolMode.{(string)i.Attribute("DefaultMode")!}, global::AiDevHelpers.Plugins.DangerLevel.{(string)i.Attribute("Danger")!}) {{ Security = global::AiDevHelpers.Plugins.Settings.SettingSecurity.{(string)i.Attribute("Security")!}, Tools = new string[] {{ {Quoted(i, "Tools")} }}, Contracts = new string[] {{ {Quoted(i, "Contracts")} }} }}"));
        }

        code.Append("}\n");
        if (space != null)
        {
            code.Append("}\n");
        }

        return code.ToString();
    }

    private static void List(StringBuilder code, string type, string method, IEnumerable<string> items)
    {
        code.Append("    public global::System.Collections.Generic.IReadOnlyList<global::AiDevHelpers.Plugins.").Append(type).Append("> ").Append(method)
            .Append("() => new global::AiDevHelpers.Plugins.").Append(type).Append("[]\n    {\n");
        foreach (var item in items)
        {
            code.Append("        ").Append(item).Append(",\n");
        }

        code.Append("    };\n");
    }

    private static IEnumerable<XElement> Settings(INamedTypeSymbol plugin, Action<string, string, ISymbol> report)
    {
        var settings = All(plugin, "PluginSettingAttribute").ToList();
        var parts = new[] { "SettingChoiceAttribute", "SettingVisibleWhenAttribute", "SettingButtonAttribute" };
        foreach (var part in parts.SelectMany(p => All(plugin, p)).Where(a => settings.All(s => Text(s, 0) != Text(a, 0))))
        {
            report("PLG417", $"The setting {Text(part, 0)} is not declared.", plugin);
        }

        foreach (var setting in settings)
        {
            var key = Text(setting, 0);
            var element = new XElement(
                Ns + "Setting",
                All(plugin, "SettingChoiceAttribute").Where(a => Text(a, 0) == key)
                    .Select(a => new XElement(Ns + "Choice", new XAttribute("Value", Text(a, 1)), new XAttribute("Title", Text(a, 2)))),
                All(plugin, "SettingVisibleWhenAttribute").Where(a => Text(a, 0) == key)
                    .Select(a => new XElement(Ns + "VisibleWhen", new XAttribute("Key", Text(a, 1)), new XAttribute("Value", Text(a, 2)))),
                All(plugin, "SettingButtonAttribute").Where(a => Text(a, 0) == key).Select(a => new XElement(
                    Ns + "Action",
                    new XAttribute("Id", Text(a, 1)),
                    new XAttribute("Kind", EnumName(a.ConstructorArguments[2])),
                    new XAttribute("Title", Text(a, 3)),
                    new XAttribute("Description", Text(a, 4)),
                    new XAttribute("Danger", EnumName(a, "Danger") ?? "None"))),
                new XAttribute("Key", key),
                new XAttribute("Kind", EnumName(setting.ConstructorArguments[1])),
                new XAttribute("Title", Text(setting, 2)),
                new XAttribute("Description", Text(setting, 3)));
            foreach (var argument in setting.NamedArguments)
            {
                var value = argument.Value;
                switch (argument.Key)
                {
                    case "Scope":
                    case "Security":
                        element.Add(new XAttribute(argument.Key, EnumName(value)));
                        break;
                    case "Surfaces":
                        var flags = value.Type!.GetMembers().OfType<IFieldSymbol>()
                            .Where(f => f.ConstantValue is int bit && bit != 0 && ((int)value.Value! & bit) == bit).Select(f => f.Name);
                        element.Add(new XAttribute("Surfaces", string.Join(" ", flags)));
                        break;
                    default:
                        if (value.Value != null && !(value.Value is double number && double.IsNaN(number)))
                        {
                            element.Add(new XAttribute(argument.Key, value.Value));
                        }

                        break;
                }
            }

            yield return element;
        }
    }

    private static List<(string Name, string Danger, string Mode)> Tools(List<INamedTypeSymbol> types, string pluginId, Action<string, string, ISymbol> report)
    {
        var tools = new List<(string, string, string)>();
        foreach (var type in types.Where(t => Attribute(t, "ModelContextProtocol.Server.McpServerToolTypeAttribute") != null))
        {
            foreach (var method in type.GetMembers().OfType<IMethodSymbol>())
            {
                var tool = Attribute(method, "ModelContextProtocol.Server.McpServerToolAttribute");
                if (tool == null)
                {
                    continue;
                }

                var category = Attribute(method, Prefix + "ToolCategoryAttribute") ?? Attribute(type, Prefix + "ToolCategoryAttribute");
                if (category != null && Text(category, 0) != pluginId)
                {
                    report("PLG413", $"A plugin's tool has the plugin id as its category: {method.Name} says {Text(category, 0)}.", method);
                }

                var safe = Attribute(method, Prefix + "SafeToolAttribute") != null;
                var dangerous = Attribute(method, Prefix + "DangerousToolAttribute");
                if (safe == (dangerous != null))
                {
                    report("PLG412", $"Mark {method.Name} with exactly one of [SafeTool] and [DangerousTool].", method);
                    continue;
                }

                // The level is a constructor argument with a default, so it is always there.
                var danger = dangerous == null ? "None" : EnumName(dangerous.ConstructorArguments[0]);
                if (dangerous != null && danger == "None")
                {
                    report("PLG415", $"{method.Name} cannot be dangerous at level None: use [SafeTool].", method);
                }

                var mode = Attribute(method, Prefix + "ToolDefaultModeAttribute") is { } chosen
                    ? EnumName(chosen.ConstructorArguments[0])
                    : safe ? "Allow" : "Request";
                tools.Add((Named(tool, "Name") as string ?? ToolName(method), danger, mode));
            }
        }

        return tools;
    }

    // The name the MCP SDK gives an unnamed tool: the method's, without an Async suffix on asynchronous methods, in snake_case.
    private static string ToolName(IMethodSymbol method)
    {
        var name = method.Name;
        var returns = method.ReturnType.OriginalDefinition.ToDisplayString();
        if (name.Length > 5 && name.EndsWith("Async", StringComparison.Ordinal)
            && (returns.StartsWith("System.Threading.Tasks.", StringComparison.Ordinal) || returns.StartsWith("System.Collections.Generic.IAsyncEnumerable", StringComparison.Ordinal)))
        {
            name = name.Substring(0, name.Length - 5);
        }

        var text = new StringBuilder();
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c) && i > 0 && name[i - 1] != '_'
                && (!char.IsUpper(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1]))))
            {
                text.Append('_');
            }

            text.Append(char.ToLowerInvariant(c));
        }

        return text.ToString();
    }

    private static IEnumerable<INamedTypeSymbol> Types(INamespaceOrTypeSymbol scope)
    {
        foreach (var member in scope.GetMembers().OfType<INamespaceOrTypeSymbol>())
        {
            if (member is INamedTypeSymbol type)
            {
                yield return type;
            }

            foreach (var inner in Types(member))
            {
                yield return inner;
            }
        }
    }

    private static AttributeData? Attribute(ISymbol symbol, string name) => symbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == name);

    private static IEnumerable<AttributeData> All(ISymbol symbol, string name) => symbol.GetAttributes().Where(a => a.AttributeClass?.ToDisplayString() == Prefix + name);

    private static string Text(AttributeData attribute, int index) => attribute.ConstructorArguments[index].Value as string ?? string.Empty;

    private static object? Named(AttributeData attribute, string name) => attribute.NamedArguments.FirstOrDefault(a => a.Key == name).Value is { Kind: not TypedConstantKind.Array } found ? found.Value : null;

    private static List<string> Words(AttributeData attribute, string name)
    {
        var found = attribute.NamedArguments.FirstOrDefault(a => a.Key == name).Value;
        return found.Kind == TypedConstantKind.Array ? Values(found).ToList() : new List<string>();
    }

    private static IEnumerable<string> Values(TypedConstant array) => array.Values.Select(v => v.Value as string ?? string.Empty);

    private static string EnumName(TypedConstant value) =>
        value.Type!.GetMembers().OfType<IFieldSymbol>().FirstOrDefault(f => f.HasConstantValue && Equals(f.ConstantValue, value.Value))?.Name
        ?? Convert.ToString(value.Value, CultureInfo.InvariantCulture)!;

    private static string? EnumName(AttributeData attribute, string name)
    {
        var found = attribute.NamedArguments.FirstOrDefault(a => a.Key == name);
        return found.Key == null ? null : EnumName(found.Value);
    }

    private static void AddList(XElement root, string name, IEnumerable<XElement> children)
    {
        var list = children.ToList();
        if (list.Count > 0)
        {
            root.Add(new XElement(Ns + name, list));
        }
    }

    private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, true);

    private static string Literal(XElement element, string attribute) => Literal((string)element.Attribute(attribute)!);

    private static string Quoted(XElement element, string attribute) =>
        string.Join(", ", (((string?)element.Attribute(attribute)) ?? string.Empty).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(Literal));
}
