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
/// Makes a specification public without changing any of its base types or members.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(SpecificationMustBePublicCodeFixProvider)), Shared]
public sealed class SpecificationMustBePublicCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc/>
    public override ImmutableArray<string> FixableDiagnosticIds => ["CRSPEC0006"];

    /// <inheritdoc/>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc/>
    public override Task RegisterCodeFixesAsync(CodeFixContext context) =>
        SpecificationCodeFix.Register<ClassDeclarationSyntax>(context, "Make specification public", "Cratis.Specifications.CRSPEC0006.MakePublic", Repair);

    static async Task<ClassDeclarationSyntax?> Repair(Document document, ClassDeclarationSyntax declaration, SemanticModel model, CancellationToken cancellationToken)
    {
        if (model.GetDeclaredSymbol(declaration, cancellationToken) is not { IsAbstract: false, DeclaredAccessibility: Accessibility.Internal } type ||
            !SpecificationDeclaration.IsEligible(declaration, type, cancellationToken) ||
            !SpecificationDeclaration.HasPublicBaseChain(type, cancellationToken) ||
            SpecificationDeclaration.AccessibilityModifierCount(declaration.Modifiers) > 1 ||
            SpecificationDeclaration.HasConditionalModifiers(declaration, declaration.Modifiers, declaration.Keyword) ||
            TestFramework.Resolve(model, declaration.Identifier, cancellationToken) is not { } framework ||
            !framework.HasTestMethod(type, cancellationToken))
        {
            return null;
        }

        var updated = SpecificationDeclaration.WithPublicModifier(declaration, declaration.Modifiers, declaration.Keyword, static (node, modifiers) => node.WithModifiers(modifiers));
        var annotation = new SyntaxAnnotation();
        var root = await model.SyntaxTree.GetRootAsync(cancellationToken);
        var proposed = document.WithSyntaxRoot(root.ReplaceNode(declaration, updated.WithAdditionalAnnotations(annotation)));
        var proposedModel = await proposed.GetSemanticModelAsync(cancellationToken);
        var proposedRoot = await proposed.GetSyntaxRootAsync(cancellationToken);
        var proposedDeclaration = proposedRoot?.GetAnnotatedNodes(annotation).Single();
        return proposedModel is null || proposedDeclaration is null || SpecificationDeclaration.HasErrors(proposedModel, proposedDeclaration, cancellationToken) ? null : updated;
    }
}
