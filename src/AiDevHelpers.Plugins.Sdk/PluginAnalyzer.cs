using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace AiDevHelpers.Plugins.Sdk;

/// <summary>
/// Hints for the plugin project that references the SDK. They see only that project and only direct use, so they are help for the
/// author, not enforcement.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PluginAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Stdout = Rule("PLG500", DiagnosticSeverity.Warning, "{0} writes to standard output, which belongs to the server's protocol; log through ILogger");
    private static readonly DiagnosticDescriptor ToolDescription = Rule("PLG501", DiagnosticSeverity.Error, "The tool {0} has no [Description]");
    private static readonly DiagnosticDescriptor ParameterDescription = Rule("PLG502", DiagnosticSeverity.Warning, "The parameter {0} has no [Description]");
    private static readonly DiagnosticDescriptor ProcessUse = Rule("PLG503", DiagnosticSeverity.Warning, "{0} starts or controls processes: declare [PluginCapability(PluginCapability.Process)]");
    private static readonly DiagnosticDescriptor NetworkUse = Rule("PLG504", DiagnosticSeverity.Warning, "{0} uses the network: declare [PluginCapability(PluginCapability.Network)]");
    private static readonly DiagnosticDescriptor Ticket = Rule("PLG505", DiagnosticSeverity.Warning, "An ApprovalTicket a plugin makes itself is refused; ask IContractApprovals for one");
    private static readonly DiagnosticDescriptor Secret = Rule("PLG506", DiagnosticSeverity.Info, "This text looks like a secret; keep it in a Secret setting");

    private static readonly string[] SecretPrefixes = { "ghp_", "github_pat_", "sk-", "AKIA", "-----BEGIN PRIVATE KEY", "-----BEGIN RSA PRIVATE KEY" };
    private static readonly string[] NetworkTypes =
    {
        "System.Net.Http.HttpClient", "System.Net.Sockets.Socket", "System.Net.Sockets.TcpClient", "System.Net.Sockets.TcpListener",
        "System.Net.Sockets.UdpClient", "System.Net.WebSockets.ClientWebSocket", "System.Net.HttpListener",
    };

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(Stdout, ToolDescription, ParameterDescription, ProcessUse, NetworkUse, Ticket, Secret);

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static DiagnosticDescriptor Rule(string id, DiagnosticSeverity severity, string message) => new(
        id, message, message, "Plugin", severity, true,
        helpLinkUri: "https://github.com/AiDevHelpers/AiDevHelpers.Plugins/blob/main/docs/errors.md#" + id.ToLowerInvariant());

    private static void Start(CompilationStartAnalysisContext context)
    {
        // Only the project with the plugin class says what the plugin may do, so only there is a missing capability known.
        var plugin = Types(context.Compilation.Assembly.GlobalNamespace)
            .FirstOrDefault(t => t.GetAttributes().Any(a => a.AttributeClass?.Name == "McpPluginAttribute"));
        var declared = plugin?.GetAttributes().Where(a => a.AttributeClass?.Name == "PluginCapabilityAttribute" && a.ConstructorArguments.Length == 1)
            .Select(a => a.ConstructorArguments[0]).Select(c => c.Type!.GetMembers().OfType<IFieldSymbol>().FirstOrDefault(f => Equals(f.ConstantValue, c.Value))?.Name)
            .ToImmutableHashSet();

        context.RegisterSymbolAction(Method, SymbolKind.Method);
        context.RegisterOperationAction(
            operation =>
            {
                var (type, member) = operation.Operation switch
                {
                    IInvocationOperation call => (call.TargetMethod.ContainingType, call.TargetMethod.Name),
                    IPropertyReferenceOperation property => (property.Property.ContainingType, property.Property.Name),
                    IObjectCreationOperation creation => (creation.Constructor?.ContainingType, ".ctor"),
                    _ => (null, string.Empty),
                };
                if (type == null)
                {
                    return;
                }

                var name = type.ToDisplayString();
                void Report(DiagnosticDescriptor rule, params object[] args) =>
                    operation.ReportDiagnostic(Diagnostic.Create(rule, operation.Operation.Syntax.GetLocation(), args));
                if (name == "System.Console" && (member.StartsWith("Write", StringComparison.Ordinal) || member is "Out" or "OpenStandardOutput"))
                {
                    Report(Stdout, "Console." + member);
                }
                else if (name == "AiDevHelpers.Plugins.ApprovalTicket" && member == ".ctor")
                {
                    Report(Ticket);
                }
                else if (declared != null && !declared.Contains("Process") && name is "System.Diagnostics.Process" or "System.Diagnostics.ProcessStartInfo")
                {
                    Report(ProcessUse, type.Name);
                }
                else if (declared != null && !declared.Contains("Network") && NetworkTypes.Contains(name))
                {
                    Report(NetworkUse, type.Name);
                }
            },
            OperationKind.Invocation,
            OperationKind.PropertyReference,
            OperationKind.ObjectCreation);
        context.RegisterOperationAction(
            operation =>
            {
                if (operation.Operation.ConstantValue.Value is string text && SecretPrefixes.Any(p => text.Length > p.Length + 8 && text.StartsWith(p, StringComparison.Ordinal)))
                {
                    operation.ReportDiagnostic(Diagnostic.Create(Secret, operation.Operation.Syntax.GetLocation()));
                }
            },
            OperationKind.Literal);
    }

    private static void Method(SymbolAnalysisContext context)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (!Has(method, "McpServerToolAttribute"))
        {
            return;
        }

        if (!Described(method))
        {
            context.ReportDiagnostic(Diagnostic.Create(ToolDescription, method.Locations.FirstOrDefault(), method.Name));
        }

        // The SDK fills interfaces (services) and the token itself; the caller never sees them.
        foreach (var parameter in method.Parameters.Where(p => p.Type.TypeKind != TypeKind.Interface && p.Type.Name != "CancellationToken" && !Described(p)))
        {
            context.ReportDiagnostic(Diagnostic.Create(ParameterDescription, parameter.Locations.FirstOrDefault(), parameter.Name));
        }
    }

    private static bool Has(ISymbol symbol, string attribute) => symbol.GetAttributes().Any(a => a.AttributeClass?.Name == attribute);

    private static bool Described(ISymbol symbol) => symbol.GetAttributes().Any(a =>
        a.AttributeClass?.Name == "DescriptionAttribute" && a.ConstructorArguments.Length == 1 && !string.IsNullOrWhiteSpace(a.ConstructorArguments[0].Value as string));

    private static System.Collections.Generic.IEnumerable<INamedTypeSymbol> Types(INamespaceSymbol scope) =>
        scope.GetTypeMembers().Concat(scope.GetNamespaceMembers().SelectMany(Types));
}
