// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Text;

namespace Cratis.Specifications.CodeFixes;

static class SpecificationCodeFix
{
    public static async Task Register<T>(
        CodeFixContext context,
        string title,
        string equivalenceKey,
        Func<Document, T, SemanticModel, CancellationToken, Task<T?>> repair) where T : SyntaxNode
    {
        foreach (var diagnostic in context.Diagnostics)
        {
            var span = diagnostic.Location.SourceSpan;
            if (await TryEdit(context.Document, span, repair, context.CancellationToken) is null)
            {
                continue;
            }

            context.RegisterCodeFix(CodeAction.Create(title, async cancellationToken =>
                await TryEdit(context.Document, span, repair, cancellationToken) ?? context.Document,
                equivalenceKey), diagnostic);
        }
    }

    static async Task<Document?> TryEdit<T>(Document document, TextSpan span, Func<Document, T, SemanticModel, CancellationToken, Task<T?>> repair, CancellationToken cancellationToken)
        where T : SyntaxNode
    {
        cancellationToken.ThrowIfCancellationRequested();
        var root = await document.GetSyntaxRootAsync(cancellationToken);
        if (root is null || !root.Span.Contains(span) || !await SpecificationDeclaration.SupportsEdits(document, root, cancellationToken))
        {
            return null;
        }

        var token = root.FindToken(span.Start);
        if (token.Span != span || token.Parent is not T declaration || await document.GetSemanticModelAsync(cancellationToken) is not { } model)
        {
            return null;
        }

        var replacement = await repair(document, declaration, model, cancellationToken);
        return replacement is null ? null : document.WithSyntaxRoot(root.ReplaceNode(declaration, replacement));
    }
}
