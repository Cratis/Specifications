// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Composition.Hosting;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Host.Mef;
using Microsoft.CodeAnalysis.Text;

const string core = "Cratis.Specifications";
const string version = "0.0.0-ci";
const string ide = "Cratis.Specifications.CodeFixes.dll";
const string analyzer = "Cratis.Specifications.CodeAnalysis.dll";
const string analyzerFolder = "analyzers/dotnet/cs/";
const string methodId = "CRSPEC0004";
const string typeId = "CRSPEC0006";
const string inheritedFactId = "CRSPEC0013";
const string xunitFact = "Xunit.FactAttribute";

var (assets, packages, flavor) = (args[0], args[1], args[2]);
using var assetsJson = JsonDocument.Parse(File.ReadAllText(assets));
var libraries = assetsJson.RootElement.GetProperty("libraries");
var packageFolders = assetsJson.RootElement.GetProperty("packageFolders").EnumerateObject().Select(folder => folder.Name).ToArray();
var target = assetsJson.RootElement.GetProperty("targets").EnumerateObject().Single().Value;
var coreLibrary = libraries.GetProperty($"{core}/{version}");
var idePath = InspectPackage(core, coreLibrary, isCore: true)!;
if (flavor != core)
{
    InspectPackage(flavor, libraries.GetProperty($"{flavor}/{version}"), isCore: false);
}

CheckDependencies($"{flavor}/{version}");

var ideAssembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(idePath);
using var composition = new ContainerConfiguration().WithAssemblies(MefHostServices.DefaultAssemblies.Append(ideAssembly)).CreateContainer();
var providers = composition.GetExports<CodeFixProvider>().Where(provider => provider.GetType().Assembly == ideAssembly).ToArray();
if (providers.Length != 3 || !providers.SelectMany(provider => provider.FixableDiagnosticIds).Order().SequenceEqual(new[] { methodId, typeId, inheritedFactId }))
{
    throw new InvalidOperationException("The restored IDE assembly did not expose exactly the three Cratis code fixes.");
}

var analyzerPath = ResolveAsset(coreLibrary, analyzerFolder + analyzer);
var analyzerReference = new AnalyzerFileReference(analyzerPath, new AssemblyLoader());
var analyzers = analyzerReference.GetAnalyzers(LanguageNames.CSharp);
var references = Directory.EnumerateFiles(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "*.dll")
    .Concat(target.EnumerateObject().SelectMany(library => library.Value.TryGetProperty("compile", out var compile)
        ? compile.EnumerateObject().Where(asset => asset.Name.EndsWith(".dll", StringComparison.Ordinal)).Select(asset => ResolveAsset(libraries.GetProperty(library.Name), asset.Name))
        : []))
    .Select(path => MetadataReference.CreateFromFile(path));
var attribute = flavor switch
{
    core or "Cratis.Specifications.XUnit" or "Cratis.Specifications.XUnit.v3" => xunitFact,
    "Cratis.Specifications.NUnit" or "Cratis.Specifications.NUnit5" => "NUnit.Framework.TestAttribute",
    "Cratis.Specifications.TUnit" => "TUnit.Core.TestAttribute",
    "Cratis.Specifications.Runner" => null,
    _ => throw new InvalidOperationException($"Unknown flavor: {flavor}.")
};

using var workspace = new AdhocWorkspace(MefHostServices.Create(composition));
var project = workspace.AddProject("PackageProbe", LanguageNames.CSharp)
    .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
    .AddMetadataReferences(references);
var source = $$"""
    public class when_running : Cratis.Specifications.Specification
    {
        void should_run() { }
    }

    internal class when_hidden : Cratis.Specifications.Specification
    {
        {{(attribute is null ? "" : $"[global::{attribute}]")}} public void should_also_run() { }
    }

    public abstract class a_shared_outcome : Cratis.Specifications.Specification
    {
        {{(attribute == xunitFact ? $"[global::{attribute}] void should_run_when_inherited() {{ }}" : "")}}
    }
    """;
if (flavor == core)
{
    project = project.AddDocument("Specification.cs", "namespace Cratis.Specifications { public class Specification { } }").Project;
}

var document = project.AddDocument("Example.cs", SourceText.From(source));
if (attribute is not null)
{
    foreach (var id in attribute == xunitFact ? new[] { methodId, typeId, inheritedFactId } : [methodId, typeId])
    {
        var diagnostic = (await Analyze(document)).Single(diagnostic => diagnostic.Id == id);
        var provider = providers.Single(provider => provider.FixableDiagnosticIds.Contains(id));
        var actions = new List<CodeAction>();
        await provider.RegisterCodeFixesAsync(new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None));
        var operations = await actions.Single().GetOperationsAsync(CancellationToken.None);
        document = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution.GetDocument(document.Id)!;
    }
}
else if (!analyzers.SelectMany(item => item.SupportedDiagnostics).Any(item => item.Id == methodId))
{
    throw new InvalidOperationException("The restored compiler analyzer did not load for the native runner probe.");
}

var remaining = await Analyze(document);
if (remaining.Any(diagnostic => diagnostic.Id is methodId or typeId or inheritedFactId || diagnostic.Severity == DiagnosticSeverity.Error))
{
    throw new InvalidOperationException(string.Join(Environment.NewLine, remaining));
}

Console.WriteLine($"Verified restored IDE and analyzer assets for {flavor}.");

async Task<ImmutableArray<Diagnostic>> Analyze(Document current)
{
    var compilation = await current.Project.GetCompilationAsync() ?? throw new InvalidOperationException("No compilation produced.");
    return compilation.GetDiagnostics().AddRange(await compilation.WithAnalyzers(analyzers).GetAnalyzerDiagnosticsAsync());
}

string? InspectPackage(string name, JsonElement library, bool isCore)
{
    using var archive = ZipFile.OpenRead(Path.Combine(packages, $"{name}.{version}.nupkg"));
    var ideEntries = archive.Entries.Where(entry => string.Equals(entry.Name, ide, StringComparison.OrdinalIgnoreCase)).ToArray();
    if (ideEntries.Length != (isCore ? 1 : 0) || (isCore && ideEntries[0].FullName != analyzerFolder + ide) ||
        archive.Entries.Any(entry => IsIdeDependency(entry.Name)))
    {
        throw new InvalidOperationException($"Unexpected IDE assets in {name}.");
    }

    var nuspec = archive.Entries.Single(entry => entry.Name.EndsWith(".nuspec", StringComparison.Ordinal));
    using var manifest = nuspec.Open();
    if (XDocument.Load(manifest).Descendants().Where(element => element.Name.LocalName == "dependency")
            .Any(element => IsIdeDependency((string?)element.Attribute("id") ?? "")))
    {
        throw new InvalidOperationException($"{name} declares an IDE dependency.");
    }

    var restoredIdeEntries = library.GetProperty("files").EnumerateArray().Select(entry => entry.GetString())
        .Where(file => file?.EndsWith($"/{ide}", StringComparison.OrdinalIgnoreCase) == true).ToArray();
    if (restoredIdeEntries.Length != ideEntries.Length || (isCore && restoredIdeEntries[0] != ideEntries[0].FullName))
    {
        throw new InvalidOperationException($"Unexpected restored IDE assets for {name}.");
    }

    if (!isCore)
    {
        return null;
    }

    var ideFile = ResolveAsset(library, ideEntries[0].FullName);
    using var packedIde = ideEntries[0].Open();
    using var content = new MemoryStream();
    packedIde.CopyTo(content);
    if (!content.ToArray().AsSpan().SequenceEqual(File.ReadAllBytes(ideFile)))
    {
        throw new InvalidOperationException("The restored IDE assembly differs from the freshly packed assembly.");
    }

    return ideFile;
}

void CheckDependencies(string root)
{
    var versions = target.EnumerateObject().ToDictionary(library => library.Name.Split('/')[0], library => library.Name, StringComparer.OrdinalIgnoreCase);
    var pending = new Stack<string>([root]);
    var checkedPackages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    while (pending.TryPop(out var key))
    {
        if (!checkedPackages.Add(key))
        {
            continue;
        }

        var entry = target.GetProperty(key);
        if (entry.TryGetProperty("runtime", out var runtime) && runtime.EnumerateObject().Any(asset => Path.GetFileName(asset.Name) == ide))
        {
            throw new InvalidOperationException($"The IDE assembly is a runtime asset of {key}.");
        }

        if (!entry.TryGetProperty("dependencies", out var dependencies))
        {
            continue;
        }

        foreach (var dependency in dependencies.EnumerateObject())
        {
            if (IsIdeDependency(dependency.Name))
            {
                throw new InvalidOperationException($"The runtime package graph contains tooling dependency {dependency.Name} through {key}.");
            }

            pending.Push(versions[dependency.Name]);
        }
    }
}

string ResolveAsset(JsonElement library, string asset) => packageFolders
    .Select(folder => Path.GetFullPath(Path.Combine(folder, library.GetProperty("path").GetString()!, asset)))
    .First(File.Exists);

static bool IsIdeDependency(string name) => name.StartsWith("Microsoft.CodeAnalysis", StringComparison.OrdinalIgnoreCase) ||
    name.StartsWith("System.Composition", StringComparison.OrdinalIgnoreCase) ||
    name.Equals("Cratis.Specifications.CodeFixes", StringComparison.OrdinalIgnoreCase);

sealed class AssemblyLoader : IAnalyzerAssemblyLoader
{
    public void AddDependencyLocation(string fullPath)
    {
    }

    public Assembly LoadFromPath(string fullPath) => AssemblyLoadContext.Default.LoadFromAssemblyPath(fullPath);
}
