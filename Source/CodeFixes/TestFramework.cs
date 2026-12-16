// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Specifications.CodeFixes;

/// <summary>
/// The test attribute that can be bound unambiguously in the document.
/// </summary>
sealed class TestFramework(INamedTypeSymbol attribute, INamedTypeSymbol? otherTestAttribute, AttributeSyntax syntax, bool requiresPublicMethod)
{
    static readonly (string Name, string? OtherTestAttribute)[] _testAttributes =
    [
        ("Xunit.FactAttribute", "Xunit.TheoryAttribute"),
        ("NUnit.Framework.TestAttribute", "NUnit.Framework.TestCaseAttribute"),
        ("TUnit.Core.TestAttribute", null)
    ];

    public AttributeSyntax AttributeSyntax => syntax;
    public bool RequiresPublicMethod => requiresPublicMethod;

    public static TestFramework? Resolve(SemanticModel model, SyntaxToken identifier, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var candidates = _testAttributes.SelectMany(entry => model.Compilation.GetTypesByMetadataName(entry.Name)
            .Select(symbol => (entry.Name, entry.OtherTestAttribute, Symbol: symbol))).Take(2).ToArray();
        if (candidates.Length != 1)
        {
            return null;
        }

        var (name, otherTestName, attribute) = candidates[0];
        return IsSupportedAttribute(name, attribute, model.Compilation) ? Bind(model, identifier, name, otherTestName, attribute) : null;
    }

    static bool IsSupportedAttribute(string name, INamedTypeSymbol candidate, Compilation compilation) =>
        !SymbolEqualityComparer.Default.Equals(candidate.ContainingAssembly, compilation.Assembly) &&
        candidate.DeclaredAccessibility == Accessibility.Public && !candidate.IsAbstract &&
        IsExpectedAssembly(name, candidate.ContainingAssembly?.Identity.Name);

    static TestFramework? Bind(SemanticModel model, SyntaxToken identifier, string name, string? otherTestName, INamedTypeSymbol attribute)
    {
        // TUnit uses optional caller-info parameters; the attribute must bind without explicit arguments.
        var syntax = SyntaxFactory.Attribute(SyntaxFactory.ParseName($"global::{name}"));
        if (model.GetSpeculativeSymbolInfo(identifier.SpanStart, syntax).Symbol is not IMethodSymbol constructor ||
            !SymbolEqualityComparer.Default.Equals(constructor.ContainingType, attribute) || constructor.Parameters.Any(parameter => !parameter.IsOptional))
        {
            return null;
        }

        var other = otherTestName is null ? null : attribute.ContainingAssembly.GetTypeByMetadataName(otherTestName);
        // xUnit and TUnit discover non-public methods. NUnit rejects them.
        return new(attribute, other, syntax, name == "NUnit.Framework.TestAttribute");
    }

    public static bool IsTestOrDataAttribute(AttributeData data)
    {
        for (var current = data.AttributeClass; current is not null; current = current.BaseType)
        {
            if (current.Name is "FactAttribute" or "TheoryAttribute" or "TestAttribute" or "TestCaseAttribute" ||
                current.ContainingAssembly?.Identity.Name is "xunit.core" or "xunit.v3.core" or "nunit.framework" or "TUnit.Core")
            {
                return true;
            }
        }

        return false;
    }

    public bool HasTestMethod(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        foreach (var member in type.GetMembers())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (member is IMethodSymbol method && method.GetAttributes().Any(IsTestAttribute))
            {
                return true;
            }
        }

        return false;
    }

    bool IsTestAttribute(AttributeData data)
    {
        for (var current = data.AttributeClass; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, attribute) || SymbolEqualityComparer.Default.Equals(current, otherTestAttribute))
            {
                return true;
            }
        }

        return false;
    }

    static bool IsExpectedAssembly(string name, string? assemblyName) => name switch
    {
        "Xunit.FactAttribute" => assemblyName is "xunit.core" or "xunit.v3.core",
        "NUnit.Framework.TestAttribute" => assemblyName == "nunit.framework",
        "TUnit.Core.TestAttribute" => assemblyName == "TUnit.Core",
        _ => false
    };
}
