// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Cratis.Specifications.CodeAnalysis.Analyzers;

/// <summary>
/// Analyzer that reports private xUnit facts on a specification other specifications derive from, since they never run there.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class InheritedFactMustNotBePrivateAnalyzer : DiagnosticAnalyzer
{
    const string AnyDerivedSpecification = "any specification that derives from it";

    static readonly DiagnosticDescriptor _rule = new(
        id: DiagnosticIds.InheritedFactMustNotBePrivate,
        title: "Inherited test methods must not be private",
        messageFormat: "Test method '{0}' is private in '{1}', so it never runs for {2}; make it public",
        category: "Reliability",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "xUnit finds test methods by reflection on the concrete class, which does not return the private methods of a base class. A private [Fact] or [Theory] on a base specification is silently skipped for every specification that derives from it, also when the derived specification has test methods of its own. Make the test method public, or move the shared setup to a 'given' context when the derived specification should not repeat it.");

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [_rule];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            // Looked up from the base class instead of reported at compilation end, so that the IDE shows the diagnostic and offers its fix.
            var assembly = start.Compilation.Assembly;
            var derived = new Lazy<Dictionary<INamedTypeSymbol, string>>(() => FindDerivedSpecifications(assembly.GlobalNamespace), LazyThreadSafetyMode.ExecutionAndPublication);
            start.RegisterSymbolAction(symbol => AnalyzeMethod(symbol, derived), SymbolKind.Method);
        });
    }

    static void AnalyzeMethod(SymbolAnalysisContext context, Lazy<Dictionary<INamedTypeSymbol, string>> derived)
    {
        var method = (IMethodSymbol)context.Symbol;
        var type = method.ContainingType;

        if (method.MethodKind != MethodKind.Ordinary ||
            method.DeclaredAccessibility != Accessibility.Private ||
            type.TypeKind != TypeKind.Class ||
            !SpecificationFacts.IsXunitTestMethod(method) ||
            !SpecificationFacts.DerivesFromSpecification(type))
        {
            return;
        }

        // CRSPEC0003 already reports a test method on a 'given' context.
        if (SpecificationFacts.IsInGivenNamespace(type))
        {
            return;
        }

        var skipped = derived.Value.TryGetValue(type.OriginalDefinition, out var name) ? $"'{name}'" : AnyDerivedSpecification;
        if (name is null && !type.IsAbstract)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            _rule,
            method.Locations.FirstOrDefault(),
            method.Name,
            type.Name,
            skipped));
    }

    // Maps every base class to the name of one concrete specification that derives from it, the first in ordinal order to keep the message stable.
    static Dictionary<INamedTypeSymbol, string> FindDerivedSpecifications(INamespaceSymbol root)
    {
        var derived = new Dictionary<INamedTypeSymbol, string>(SymbolEqualityComparer.Default);
        var pending = new Stack<INamespaceOrTypeSymbol>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            foreach (var member in current is INamespaceSymbol @namespace ? @namespace.GetMembers() : current.GetTypeMembers().Cast<INamespaceOrTypeSymbol>())
            {
                pending.Push(member);
            }

            if (current is not INamedTypeSymbol { TypeKind: TypeKind.Class, IsAbstract: false } type || !SpecificationFacts.DerivesFromSpecification(type))
            {
                continue;
            }

            for (var baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
            {
                var definition = baseType.OriginalDefinition;
                if (!derived.TryGetValue(definition, out var existing) || string.CompareOrdinal(type.Name, existing) < 0)
                {
                    derived[definition] = type.Name;
                }
            }
        }

        return derived;
    }
}
