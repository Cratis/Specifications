// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Cratis.Specifications.CodeAnalysis;

/// <summary>
/// Shared helpers for reasoning about Cratis specification types and their test methods.
/// </summary>
public static class SpecificationFacts
{
    /// <summary>
    /// The full name of the base type all specifications derive from.
    /// </summary>
    public const string SpecificationBaseTypeName = "Cratis.Specifications.Specification";

    const string RunnerAssemblyName = "Cratis.Specifications.Runner";
    const string SpecificationTypeName = "Specification";
    const string SpecificationsNamespaceName = "Specifications";
    const string CratisNamespaceName = "Cratis";

    /// <summary>
    /// The namespace segment that marks a reusable specification context.
    /// </summary>
    public const string GivenNamespaceSegment = "given";

    /// <summary>
    /// The suffix that marks a shared specification helper type exempt from the one-per-file rule.
    /// </summary>
    public const string SpecHelpersSuffix = "SpecHelpers";

    /// <summary>
    /// The prefix a specification fact method reads as.
    /// </summary>
    public const string ShouldPrefix = "should_";

    /// <summary>
    /// The convention-discovered lifecycle method names.
    /// </summary>
    public static readonly ImmutableArray<string> LifecycleMethodNames = ["Establish", "Given", "Because", "When", "Destroy"];

    static readonly HashSet<string> _testMethodAttributeNames =
    [
        with(System.StringComparer.Ordinal),
        // xUnit
        "FactAttribute",
        "TheoryAttribute",

        // NUnit and TUnit (TUnit.Core.TestAttribute)
        "TestAttribute",
        "TestCaseAttribute"
    ];

    /// <summary>
    /// Determines whether the given type derives from the specification base type.
    /// </summary>
    /// <param name="type">The type to inspect.</param>
    /// <returns>True if the type derives from <see cref="SpecificationBaseTypeName"/>.</returns>
    public static bool DerivesFromSpecification(INamedTypeSymbol? type)
    {
        for (var current = type?.BaseType; current is not null; current = current.BaseType)
        {
            if (IsSpecificationBaseType(current))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Determines whether the given type is a specification of the Cratis specification runner, which discovers
    /// facts by convention (no test attribute) and accepts specifications of any accessibility.
    /// </summary>
    /// <param name="type">The type to inspect.</param>
    /// <returns>True if the type derives from the specification base type of the runner assembly.</returns>
    public static bool IsRunnerSpecification(INamedTypeSymbol? type)
    {
        for (var current = type?.BaseType; current is not null; current = current.BaseType)
        {
            if (IsSpecificationBaseType(current))
            {
                return current.ContainingAssembly?.Name == RunnerAssemblyName;
            }
        }

        return false;
    }

    // Compares the symbol name and containing namespaces instead of formatting a display string, which would allocate for every base type visited.
    static bool IsSpecificationBaseType(INamedTypeSymbol type)
    {
        if (type.Name != SpecificationTypeName || type.ContainingType is not null || type.IsGenericType)
        {
            return false;
        }

        var specifications = type.ContainingNamespace;
        if (specifications is null || specifications.Name != SpecificationsNamespaceName)
        {
            return false;
        }

        var cratis = specifications.ContainingNamespace;
        return cratis is not null && cratis.Name == CratisNamespaceName && cratis.ContainingNamespace is { IsGlobalNamespace: true };
    }

    /// <summary>
    /// Determines whether the method is a test method (carries a known xUnit, NUnit or TUnit test attribute, or one derived from it).
    /// </summary>
    /// <param name="method">The method to inspect.</param>
    /// <returns>True if the method carries a recognized test attribute.</returns>
    public static bool IsTestMethod(IMethodSymbol method) =>
        method.GetAttributes().Any(attribute => IsTestMethodAttribute(attribute.AttributeClass));

    /// <summary>
    /// Determines whether the attribute type is, or derives from, a recognized xUnit, NUnit or TUnit test attribute.
    /// </summary>
    /// <param name="attributeClass">The attribute type to inspect.</param>
    /// <returns>True if it is a recognized test attribute.</returns>
    public static bool IsTestMethodAttribute(INamedTypeSymbol? attributeClass)
    {
        for (var current = attributeClass; current is not null; current = current.BaseType)
        {
            if (_testMethodAttributeNames.Contains(current.Name))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Determines whether the method carries the xUnit fact or theory attribute, or one derived from it.
    /// </summary>
    /// <param name="method">The method to inspect.</param>
    /// <returns>True if the method is an xUnit test method.</returns>
    public static bool IsXunitTestMethod(IMethodSymbol method)
    {
        foreach (var attribute in method.GetAttributes())
        {
            for (var current = attribute.AttributeClass; current is not null; current = current.BaseType)
            {
                // The native runner has a FactAttribute of its own and runs inherited private facts.
                if ((current.Name is "FactAttribute" or "TheoryAttribute") && current.ContainingNamespace is { Name: "Xunit", ContainingNamespace.IsGlobalNamespace: true })
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Determines whether the type and every type that contains it are publicly accessible.
    /// </summary>
    /// <param name="type">The type to inspect.</param>
    /// <returns>True if the type is effectively public.</returns>
    public static bool IsEffectivelyPublic(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (current.DeclaredAccessibility != Accessibility.Public)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Determines whether the type declares at least one test method.
    /// </summary>
    /// <param name="type">The type to inspect.</param>
    /// <returns>True if any member is a test method.</returns>
    public static bool HasTestMethod(INamedTypeSymbol type) =>
        type.GetMembers().OfType<IMethodSymbol>().Any(IsTestMethod);

    /// <summary>
    /// Determines whether the type is declared inside a 'given' namespace.
    /// </summary>
    /// <param name="type">The type to inspect.</param>
    /// <returns>True if any containing namespace segment is 'given'.</returns>
    public static bool IsInGivenNamespace(INamedTypeSymbol type)
    {
        for (var ns = type.ContainingNamespace; ns is not null && !ns.IsGlobalNamespace; ns = ns.ContainingNamespace)
        {
            if (ns.Name == GivenNamespaceSegment)
            {
                return true;
            }
        }

        return false;
    }
}
