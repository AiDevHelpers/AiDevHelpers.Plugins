using System.Xml.Linq;
using AiDevHelpers.Plugins.Settings;

namespace AiDevHelpers.Plugins.Manifest;

// The pages and policy rows of plugin.xml. The schema has already limited every name and number read here.
internal static class ManifestContributions
{
    public static List<PageDescriptor> ReadPages(XElement? pages, XNamespace ns, IReadOnlyList<SettingDescriptor> settings, List<ManifestError> errors)
    {
        var result = new List<PageDescriptor>();
        foreach (var page in pages?.Elements(ns + "Page") ?? [])
        {
            var id = (string)page.Attribute("Id")!;
            try
            {
                var sections = page.Elements(ns + "Section").Select(section => new SectionDescriptor(
                    (string)section.Attribute("Id")!,
                    (string)section.Attribute("Title")!,
                    [.. section.Elements(ns + "SettingRef").Select(r => (string)r.Attribute("Key")!)])
                {
                    Order = (int?)section.Attribute("Order") ?? 0,
                }).ToList();
                result.Add(new PageDescriptor(id, (string)page.Attribute("Title")!, sections) { Order = (int?)page.Attribute("Order") ?? 0 });
            }
            catch (ArgumentException)
            {
                errors.Add(Bad($"The page {id} needs a title, for itself and for every section."));
            }
        }

        Unique(result.Select(p => p.Id), "page", errors);
        foreach (var page in result)
        {
            Unique(page.Sections.Select(s => s.Id), "section of the page " + page.Id, errors);
            foreach (var key in page.Sections.SelectMany(s => s.Settings).Where(k => settings.All(s => !string.Equals(s.Key, k, StringComparison.Ordinal))))
            {
                errors.Add(Bad($"The page {page.Id} shows the setting {key}, which is not declared."));
            }
        }

        var actions = settings.SelectMany(s => s.Actions).ToList();
        Unique(actions.Where(a => a.Kind == SettingActionKind.Invoke).Select(a => a.Id), "action", errors);
        foreach (var action in actions.Where(a => a.Kind == SettingActionKind.Navigate && result.All(p => !string.Equals(p.Id, a.Id, StringComparison.Ordinal))))
        {
            errors.Add(Bad($"An action opens the page {action.Id}, which is not declared."));
        }

        return result;
    }

    public static List<PolicyItemDescriptor> ReadPolicyItems(XElement? items, XNamespace ns, IReadOnlyCollection<string> tools, IReadOnlyCollection<string> contracts, List<ManifestError> errors)
    {
        var result = new List<PolicyItemDescriptor>();
        foreach (var item in items?.Elements(ns + "PolicyItem") ?? [])
        {
            var id = (string)item.Attribute("Id")!;
            try
            {
                result.Add(new PolicyItemDescriptor(
                    id,
                    (string)item.Attribute("Title")!,
                    (string)item.Attribute("Description")!,
                    Enum.Parse<ToolMode>((string)item.Attribute("DefaultMode")!),
                    Enum.Parse<DangerLevel>((string)item.Attribute("Danger")!))
                {
                    Security = Enum.Parse<SettingSecurity>((string?)item.Attribute("Security") ?? nameof(SettingSecurity.GlobalOnly)),
                    Tools = Words(item.Attribute("Tools")),
                    Contracts = Words(item.Attribute("Contracts")),
                });
            }
            catch (ArgumentException)
            {
                errors.Add(Bad($"The policy item {id} needs a title and a description."));
            }
        }

        Unique(result.Select(i => i.Id), "policy item", errors);
        foreach (var item in result)
        {
            // A row may govern only what the plugin itself brings.
            foreach (var other in item.Tools.Where(t => !tools.Contains(t)).Concat(item.Contracts.Where(c => !contracts.Contains(c))))
            {
                errors.Add(Bad($"The policy item {item.Id} governs {other}, which this plugin does not declare."));
            }
        }

        return result;
    }

    private static List<string> Words(XAttribute? attribute) => [.. attribute?.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? []];

    private static void Unique(IEnumerable<string> ids, string what, List<ManifestError> errors)
    {
        foreach (var duplicate in ids.GroupBy(i => i, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            errors.Add(Bad($"The {what} {duplicate.Key} is declared twice."));
        }
    }

    private static ManifestError Bad(string problem) => new("PLG120", problem);
}
