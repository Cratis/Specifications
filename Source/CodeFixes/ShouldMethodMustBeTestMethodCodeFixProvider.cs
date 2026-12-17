// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace Cratis.Specifications.CodeFixes;

/// <summary>
/// Adds the test attribute for the single supported framework referenced by the specification.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ShouldMethodMustBeTestMethodCodeFixProvider)), Shared]
public sealed class ShouldMethodMustBeTestMethodCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc/>
    public override ImmutableArray<string> FixableDiagnosticIds => ["CRSPEC0004"];

    /// <inheritdoc/>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc/>
    public override Task RegisterCodeFixesAsync(CodeFixContext context) =>
        SpecificationCodeFix.Register<MethodDeclarationSyntax>(context, "Add test attribute", "Cratis.Specifications.CRSPEC0004.AddTestAttribute", Repair);

    static Task<MethodDeclarationSyntax?> Repair(Document document, MethodDeclarationSyntax declaration, SemanticModel model, CancellationToken cancellationToken)
    {
        if (declaration.Parent is not ClassDeclarationSyntax type ||
            model.GetDeclaredSymbol(declaration, cancellationToken) is not { } method || !IsEligibleMethod(declaration, method, model.Compilation) ||
            SpecificationDeclaration.HasConditionalModifiers(declaration, declaration.Modifiers, declaration.ReturnType.GetFirstToken()) ||
            method.ContainingType.DeclaredAccessibility != Accessibility.Public || !SpecificationDeclaration.IsEligible(type, method.ContainingType, cancellationToken) ||
            TestFramework.Resolve(model, declaration.Identifier, cancellationToken) is not { } framework ||
            SpecificationDeclaration.HasErrors(model, declaration, cancellationToken))
        {
            return Task.FromResult<MethodDeclarationSyntax?>(null);
        }

        if (framework.RequiresPublicMethod)
        {
            if (SpecificationDeclaration.AccessibilityModifierCount(declaration.Modifiers) > 1 ||
                (method.IsVirtual && method.DeclaredAccessibility != Accessibility.Public))
            {
                return Task.FromResult<MethodDeclarationSyntax?>(null);
            }

            declaration = SpecificationDeclaration.WithPublicModifier(declaration, declaration.Modifiers, declaration.ReturnType.GetFirstToken(), static (node, modifiers) => node.WithModifiers(modifiers));
        }

        var attribute = SyntaxFactory.AttributeList(SyntaxFactory.SingletonSeparatedList(framework.AttributeSyntax))
            .WithLeadingTrivia(declaration.GetLeadingTrivia())
            .WithTrailingTrivia(SyntaxFactory.ElasticCarriageReturnLineFeed)
            .WithAdditionalAnnotations(Formatter.Annotation);
        declaration = declaration.WithoutLeadingTrivia();
        var updated = declaration.WithAttributeLists(declaration.AttributeLists.Insert(0, attribute));
        return Task.FromResult<MethodDeclarationSyntax?>(updated);
    }

    static bool IsEligibleMethod(MethodDeclarationSyntax declaration, IMethodSymbol method, Compilation compilation) =>
        IsConcreteInstanceMethod(declaration, method) && method.Name.StartsWith("should_", StringComparison.Ordinal) &&
        !method.GetAttributes().Any(TestFramework.IsTestOrDataAttribute) &&
        (method.ReturnsVoid ? !method.IsAsync : IsTask(method.ReturnType, compilation));

    static bool IsConcreteInstanceMethod(MethodDeclarationSyntax declaration, IMethodSymbol method) =>
        method is
        {
            MethodKind: MethodKind.Ordinary,
            IsStatic: false,
            IsAbstract: false,
            IsOverride: false,
            IsExtern: false,
            IsGenericMethod: false,
            IsVararg: false,
            ReturnsByRef: false,
            ReturnsByRefReadonly: false,
            Parameters.IsEmpty: true,
            ExplicitInterfaceImplementations.IsEmpty: true
        } && !declaration.Modifiers.Any(SyntaxKind.PartialKeyword) && declaration is { Body: not null } or { ExpressionBody: not null };

    static bool IsTask(ITypeSymbol returnType, Compilation compilation) =>
        SymbolEqualityComparer.Default.Equals(returnType, compilation.GetTypeByMetadataName("System.Threading.Tasks.Task")) &&
        SymbolEqualityComparer.Default.Equals(returnType.ContainingAssembly, compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly);
}
