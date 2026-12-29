using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace AiDevHelpers.Plugins.Sdk.Tests;

public sealed class AnalyzerTests
{
    private const string Plugin = "[McpPlugin(\"a.b\", \"B\", \"d\")] public partial class P { } ";

    [Theory]
    [InlineData("PLG500", "class C { void M() => System.Console.WriteLine(1); }")]
    [InlineData("PLG500", "class C { void M() => System.Console.Out.Flush(); }")]
    [InlineData("PLG501", "class C { [McpServerTool] public void M() { } }")]
    [InlineData("PLG502", "class C { [McpServerTool, D(\"d\")] public void M(string a) { } }")]
    [InlineData("PLG503", Plugin + "class C { void M() => System.Diagnostics.Process.Start(\"x\"); }")]
    [InlineData("PLG504", Plugin + "class C { object M() => new System.Net.Http.HttpClient(); }")]
    [InlineData("PLG505", "class C { object M() => new ApprovalTicket(\"made-up\"); }")]
    [InlineData("PLG506", "class C { string s = \"ghp_0123456789abcdefghij\"; }")]
    public async Task ARuleFires(string code, string source) => Assert.Contains(await RunAsync(source), d => d.Id == code);

    [Theory]
    [InlineData("class C { void M() => System.Console.Error.WriteLine(1); }")]
    [InlineData("class C { [McpServerTool, D(\"d\")] public void M([D(\"a\")] string a, System.IDisposable service, System.Threading.CancellationToken token) { } }")]
    [InlineData("[McpPlugin(\"a.b\", \"B\", \"d\"), PluginCapability(AiDevHelpers.Plugins.Manifest.PluginCapability.Process)] public partial class P { } class C { void M() => System.Diagnostics.Process.Start(\"x\"); }")]
    [InlineData("class C { void M() => System.Diagnostics.Process.Start(\"x\"); }")]
    [InlineData("class C { string s = \"sk-short\"; }")]
    public async Task CleanCodeIsLeftAlone(string source) => Assert.Empty(await RunAsync(source));

    private static async Task<ImmutableArray<Diagnostic>> RunAsync(string source)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Select(p => MetadataReference.CreateFromFile(p));
        var compilation = CSharpCompilation.Create(
            "P",
            [CSharpSyntaxTree.ParseText("using AiDevHelpers.Plugins; using ModelContextProtocol.Server; using D = System.ComponentModel.DescriptionAttribute; " + source)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        return await compilation.WithAnalyzers([new PluginAnalyzer()]).GetAnalyzerDiagnosticsAsync();
    }
}