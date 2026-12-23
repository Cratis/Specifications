// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Collections.Immutable;
using Cratis.Specifications.CodeAnalysis.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Cratis.Specifications.CodeAnalysis.Specs.Testing;

internal static class CodeFixScenario
{
    public const string MethodId = "CRSPEC0004";
    public const string TypeId = "CRSPEC0006";
    public const string InheritedFactId = "CRSPEC0013";
    public const string BaseType = "namespace Cratis.Specifications { public class Specification { } }";

    public const string Xunit2 = "xunit.core";
    public const string Xunit3 = "xunit.v3.core";
    public const string NUnit = "nunit.framework";
    public const string NUnit5 = "nunit.framework/5";
    public const string TUnit = "TUnit.Core";

    static readonly ConcurrentDictionary<string, MetadataReference> _frameworks = new();

    public static Document Create(string source, string[] frameworks, bool native = false, string fileName = "Test0.cs", string[]? preprocessorSymbols = null)
    {
        var project = TestProject.CreateProject(native ? source : source + "\n" + BaseType, native);
        if (preprocessorSymbols is not null)
        {
            project = project.WithParseOptions(((CSharpParseOptions)project.ParseOptions).WithPreprocessorSymbols(preprocessorSymbols));
        }

        return project.AddMetadataReferences(frameworks.Select(name => _frameworks.GetOrAdd(name, CreateFramework)))
            .Documents.Single().WithName(fileName).WithFilePath(fileName);
    }

    public static async Task<ImmutableArray<Diagnostic>> Diagnostics(Document document, string id)
    {
        DiagnosticAnalyzer analyzer = id switch
        {
            MethodId => new ShouldMethodMustBeTestMethodAnalyzer(),
            InheritedFactId => new InheritedFactMustNotBePrivateAnalyzer(),
            _ => new SpecificationMustBePublicAnalyzer()
        };
        var compilation = await document.Project.GetCompilationAsync();
        return await compilation.WithAnalyzers([analyzer]).GetAnalyzerDiagnosticsAsync();
    }

    public static async Task<List<CodeAction>> Actions(CodeFixProvider provider, Document document, Diagnostic diagnostic)
    {
        var actions = new List<CodeAction>();
        await provider.RegisterCodeFixesAsync(new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None));
        return actions;
    }

    public static async Task<Document> Apply(CodeAction action, Document document)
    {
        var operations = await action.GetOperationsAsync(CancellationToken.None);
        return operations.OfType<ApplyChangesOperation>().Single().ChangedSolution.GetDocument(document.Id);
    }

    public static async Task<Document> ApplyFixAll(CodeFixProvider provider, Document document, string id)
    {
        var diagnostics = await Diagnostics(document, id);
        var first = diagnostics.MinBy(diagnostic => diagnostic.Location.SourceSpan.Start);
        var action = Assert.Single(await Actions(provider, document, first));
        var context = new FixAllContext(document, provider, FixAllScope.Document, action.EquivalenceKey, provider.FixableDiagnosticIds, new DocumentDiagnostics(diagnostics), CancellationToken.None);
        var fix = await provider.GetFixAllProvider().GetFixAsync(context);
        return await Apply(fix, document);
    }

    public static async Task AssertCompiles(Document document)
    {
        var compilation = await document.Project.GetCompilationAsync();
        Assert.Empty(compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
    }

    public static async Task<Diagnostic> DiagnosticAt(Document document, string id, string identifier)
    {
        var tree = await document.GetSyntaxTreeAsync();
        var token = (await tree.GetRootAsync()).DescendantTokens().First(token => token.ValueText == identifier);
        var rule = new DiagnosticDescriptor(id, "Test diagnostic", "Test diagnostic", "Test", DiagnosticSeverity.Warning, true);
        return Diagnostic.Create(rule, Location.Create(tree, new TextSpan(token.SpanStart, token.Span.Length)));
    }

    static MetadataReference CreateFramework(string framework)
    {
        var (assembly, attributeNamespace, attribute) = framework switch
        {
            Xunit2 or Xunit3 => (framework, "Xunit", "Fact"),
            NUnit or NUnit5 => (NUnit, "NUnit.Framework", "Test"),
            TUnit => (TUnit, "TUnit.Core", "Test"),
            _ => (framework, "Xunit", "Fact")
        };
        var major = framework == NUnit5 ? 5 : 4;
        var parameters = framework == TUnit ? "([System.Runtime.CompilerServices.CallerFilePath] string file = \"\", [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)" : "";
        var source = $$"""
            [assembly: System.Reflection.AssemblyVersion("{{major}}.0.0.0")]
            namespace {{attributeNamespace}}
            {
                [System.AttributeUsage(System.AttributeTargets.Method)]
                public class {{attribute}}Attribute{{parameters}} : System.Attribute { }
            }
            """;
        var compilation = CSharpCompilation.Create(
            assembly,
            [CSharpSyntaxTree.ParseText(source)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        return MetadataReference.CreateFromImage(stream.ToArray());
    }

    sealed class DocumentDiagnostics(ImmutableArray<Diagnostic> diagnostics) : FixAllContext.DiagnosticProvider
    {
        public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);

        public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);

        public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>([]);
    }
}
