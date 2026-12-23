// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Specifications.CodeFixes;

/// <summary>
/// Makes a private test method public, so it runs for the specifications that inherit it.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(InheritedFactMustNotBePrivateCodeFixProvider)), Shared]
public sealed class InheritedFactMustNotBePrivateCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc/>
    public override ImmutableArray<string> FixableDiagnosticIds => ["CRSPEC0013"];

    /// <inheritdoc/>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc/>
    public override Task RegisterCodeFixesAsync(CodeFixContext context) =>
        SpecificationCodeFix.Register<MethodDeclarationSyntax>(context, "Make test method public", "Cratis.Specifications.CRSPEC0013.MakePublic", Repair);

    static async Task<MethodDeclarationSyntax?> Repair(Document document, MethodDeclarationSyntax declaration, SemanticModel model, CancellationToken cancellationToken)
    {
        var afterModifiers = declaration.ReturnType.GetFirstToken();
        if (model.GetDeclaredSymbol(declaration, cancellationToken) is not { DeclaredAccessibility: Accessibility.Private } method ||
            !method.GetAttributes().Any(TestFramework.IsTestOrDataAttribute) ||
            declaration.Modifiers.Any(SyntaxKind.PartialKeyword) ||
            SpecificationDeclaration.AccessibilityModifierCount(declaration.Modifiers) > 1 ||
            SpecificationDeclaration.HasConditionalModifiers(declaration, declaration.Modifiers, afterModifiers))
        {
            return null;
        }

        var updated = SpecificationDeclaration.WithPublicModifier(declaration, declaration.Modifiers, afterModifiers, static (node, modifiers) => node.WithModifiers(modifiers));

        // A public method cannot expose a less accessible parameter or return type.
        var annotation = new SyntaxAnnotation();
        var root = await model.SyntaxTree.GetRootAsync(cancellationToken);
        var proposed = document.WithSyntaxRoot(root.ReplaceNode(declaration, updated.WithAdditionalAnnotations(annotation)));
        var proposedModel = await proposed.GetSemanticModelAsync(cancellationToken);
        var proposedRoot = await proposed.GetSyntaxRootAsync(cancellationToken);
        var proposedDeclaration = proposedRoot?.GetAnnotatedNodes(annotation).Single();
        return proposedModel is null || proposedDeclaration is null || SpecificationDeclaration.HasErrors(proposedModel, proposedDeclaration, cancellationToken) ? null : updated;
    }
}
