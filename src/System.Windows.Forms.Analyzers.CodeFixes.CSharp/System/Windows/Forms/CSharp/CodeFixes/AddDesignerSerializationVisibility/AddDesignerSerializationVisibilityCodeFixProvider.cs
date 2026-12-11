// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Immutable;
using System.Composition;
using System.Windows.Forms.Analyzers.CodeFixes.Resources;
using System.Windows.Forms.Analyzers.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Simplification;

namespace System.Windows.Forms.CSharp.CodeFixes.AddDesignerSerializationVisibility;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AddDesignerSerializationVisibilityCodeFixProvider)), Shared]
internal sealed class AddDesignerSerializationVisibilityCodeFixProvider : CodeFixProvider
{
    private const string SystemComponentModelName = "System.ComponentModel";
    private const string DesignerSerializationVisibilityAttributeName = "DesignerSerializationVisibility";
    private const string DesignerSerializationVisibilityAttributeFullName = "System.ComponentModel.DesignerSerializationVisibilityAttribute";

    public sealed override ImmutableArray<string> FixableDiagnosticIds
        => [DiagnosticIDs.MissingPropertySerializationConfiguration];

    // Fix All handles each document in one pass, so all flagged properties get the attribute
    // and the using directive is added at most once per document.
    public sealed override FixAllProvider GetFixAllProvider()
        => FixAllProvider.Create(async (fixAllContext, document, diagnostics) =>
        {
            SyntaxNode root = (await document.GetSyntaxRootAsync(fixAllContext.CancellationToken).ConfigureAwait(false))!;

            return await AddDesignerSerializationAttributeAsync(
                document,
                [.. diagnostics.Select(d => FindPropertyOrIndexerDeclaration(root, d)).Distinct()],
                fixAllContext.CancellationToken).ConfigureAwait(false);
        });

    public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        // Cannot be null - otherwise we wouldn't have a diagnostic of that ID.
        SyntaxNode root = (await context
            .Document
            .GetSyntaxRootAsync(context.CancellationToken)
            .ConfigureAwait(false))!;

        Diagnostic diagnostic = context.Diagnostics.First();
        BasePropertyDeclarationSyntax propertyDeclaration = FindPropertyOrIndexerDeclaration(root, diagnostic);

        // Register a code action that will invoke the fix.
        context.RegisterCodeFix(
            CodeAction.Create(
                title: SR.AddDesignerSerializationVisibilityCodeFixTitle,
                createChangedDocument: c => AddDesignerSerializationAttributeAsync(context.Document, [propertyDeclaration], c),
                equivalenceKey: nameof(SR.AddDesignerSerializationVisibilityCodeFixTitle)),
            diagnostic);
    }

    // Find the property or indexer declaration identified by the diagnostic.
    private static BasePropertyDeclarationSyntax FindPropertyOrIndexerDeclaration(SyntaxNode root, Diagnostic diagnostic)
        => root.FindToken(diagnostic.Location.SourceSpan.Start)
            .Parent!
            .AncestorsAndSelf()
            .OfType<BasePropertyDeclarationSyntax>()
            .First();

    private static async Task<Document> AddDesignerSerializationAttributeAsync(
        Document document,
        ImmutableArray<BasePropertyDeclarationSyntax> propertyDeclarations,
        CancellationToken cancellationToken)
    {
        // (Remember: We can't throw here, as we are in a code fixer. But this also cannot be null.)
        SyntaxNode root = (await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false))!;
        SemanticModel semanticModel = (await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false))!;

        // Let's make sure, the attribute we want to add is not already applied to the property itself.
        // Attributes on other targets, such as the backing field, do not count.
        propertyDeclarations = [.. propertyDeclarations.Where(p =>
            semanticModel.GetDeclaredSymbol(p, cancellationToken) is not ISymbol symbol
            || !symbol.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == DesignerSerializationVisibilityAttributeFullName))];

        if (propertyDeclarations.IsEmpty)
        {
            // Already there, nothing to do.
            return document;
        }

        CompilationUnitSyntax compilationUnit = (CompilationUnitSyntax)root;

        if (HasConditionalDirective(compilationUnit)
            || semanticModel.Compilation.SyntaxTrees.Any(t => t != root.SyntaxTree
                && t.GetRoot(cancellationToken) is CompilationUnitSyntax otherUnit
                && HasConditionalDirective(otherUnit)
                && HasGlobalUsing(otherUnit))
            || propertyDeclarations
                .SelectMany(p => GetRelatedTypeDeclarations(semanticModel.GetDeclaredSymbol(p, cancellationToken)?.ContainingType))
                .Select(r => r.SyntaxTree)
                .Where(tree => tree != root.SyntaxTree)
                .Distinct()
                .Any(tree => tree.GetRoot(cancellationToken) is CompilationUnitSyntax unit && HasConditionalDirective(unit)))
        {
            // Using directives, including global ones in other files, and declarations, such as types that shadow
            // the attribute or its enum, can differ between configurations. That includes members of the
            // containing, outer and base types declared in other files. Neither adding a using directive nor
            // shortening the names based on the active configuration is safe, so the names stay fully qualified.
            return document.WithSyntaxRoot(compilationUnit.ReplaceNodes(
                propertyDeclarations,
                (_, property) => AddAttribute(property, qualifier: $"global::{SystemComponentModelName}", simplify: false)));
        }

        // System.ComponentModel needs no new using directive if every property is declared inside it, or if
        // a using directive in scope of every property imports it: at the top level, inside a namespace, or as
        // a global using in another file. An alias does not count.
        bool isNamespaceImported = propertyDeclarations.All(p =>
            IsInsideSystemComponentModel(semanticModel.GetDeclaredSymbol(p, cancellationToken)?.ContainingNamespace)
            || semanticModel
                .GetImportScopes(p.SpanStart, cancellationToken)
                .Any(scope => scope.Imports.Any(i => i.NamespaceOrType is INamespaceSymbol importedNamespace
                    && importedNamespace.ToDisplayString() == SystemComponentModelName)));

        // Produce a new root, which has the updated properties with the attribute.
        compilationUnit = compilationUnit.ReplaceNodes(propertyDeclarations, (_, property) => AddAttribute(
            property,
            qualifier: $"global::{SystemComponentModelName}",
            simplify: true));

        if (isNamespaceImported)
        {
            return document.WithSyntaxRoot(compilationUnit);
        }

        UsingDirectiveSyntax usingDirective = SyntaxFactory
            .UsingDirective(SyntaxFactory.ParseName(SystemComponentModelName));

        usingDirective = usingDirective
            .NormalizeWhitespace()
            .WithTrailingTrivia(SyntaxFactory.CarriageReturnLineFeed)
            .WithAdditionalAnnotations(Formatter.Annotation);

        if (compilationUnit.Usings.Count == 0)
        {
            // The new using directive becomes the first one. A file header banner and #define directives in
            // front of the following token stay on top, and a blank line separates the using directive
            // from what follows.
            SyntaxToken nextToken = compilationUnit.AttributeLists.Count > 0
                ? compilationUnit.AttributeLists[0].GetFirstToken()
                : compilationUnit.Members.First().GetFirstToken();

            SyntaxTriviaList nextTokenTrivia = nextToken.LeadingTrivia;
            int bannerLength = GetFileBannerLength(nextTokenTrivia);

            usingDirective = usingDirective.WithLeadingTrivia(nextTokenTrivia.Take(bannerLength));

            compilationUnit = compilationUnit.ReplaceToken(
                nextToken,
                nextToken.WithLeadingTrivia(
                    nextTokenTrivia.Skip(bannerLength).Prepend(SyntaxFactory.CarriageReturnLineFeed)));
        }

        // Generate the new document:
        return document.WithSyntaxRoot(compilationUnit.AddUsings(usingDirective));
    }

    private static bool IsInsideSystemComponentModel(INamespaceSymbol? containingNamespace)
    {
        for (INamespaceSymbol? ns = containingNamespace; ns is not null; ns = ns.ContainingNamespace)
        {
            if (ns.ToDisplayString() == SystemComponentModelName)
            {
                return true;
            }
        }

        return false;
    }

    // Returns the declarations of the type, its outer types and its base types, whose members can shadow names.
    private static IEnumerable<SyntaxReference> GetRelatedTypeDeclarations(INamedTypeSymbol? type)
    {
        for (INamedTypeSymbol? outerType = type; outerType is not null; outerType = outerType.ContainingType)
        {
            for (INamedTypeSymbol? baseType = outerType; baseType is not null; baseType = baseType.BaseType)
            {
                foreach (SyntaxReference reference in baseType.DeclaringSyntaxReferences)
                {
                    yield return reference;
                }
            }
        }
    }

    // Returns whether the file contains an #if directive, active or not.
    private static bool HasConditionalDirective(CompilationUnitSyntax compilationUnit)
        => compilationUnit.ContainsDirectives
            && compilationUnit.GetFirstDirective(d => d.IsKind(SyntaxKind.IfDirectiveTrivia)) is not null;

    // Returns whether the file may contain a global using directive in some configuration: it has an active one,
    // or its inactive text contains the 'global' keyword, which could also turn a following active using
    // directive into a global one. Each inactive block is tokenized on its own, so comments do not matter.
    private static bool HasGlobalUsing(CompilationUnitSyntax compilationUnit)
        => compilationUnit.Usings.Any(u => !u.GlobalKeyword.IsKind(SyntaxKind.None))
            || compilationUnit.DescendantTrivia().Any(t => t.IsKind(SyntaxKind.DisabledTextTrivia)
                && SyntaxFactory.ParseTokens(t.ToString()).Any(token => token.Text == "global"));
    private static BasePropertyDeclarationSyntax AddAttribute(
        BasePropertyDeclarationSyntax propertyDeclarationSyntax,
        string qualifier,
        bool simplify)
    {
        // Generate the Attribute we need to put on the property. The names are qualified so that they bind to
        // System.ComponentModel. With simplification, the simplifier shortens them where that does not change
        // their meaning.
        AttributeSyntax designerSerializationVisibilityAttribute = SyntaxFactory.Attribute(
            SyntaxFactory.ParseName($"{qualifier}.{DesignerSerializationVisibilityAttributeName}"),
            SyntaxFactory.ParseAttributeArgumentList(
                $"({qualifier}.{DesignerSerializationVisibilityAttributeName}.Hidden)"));

        if (simplify)
        {
            designerSerializationVisibilityAttribute = designerSerializationVisibilityAttribute
                .WithAdditionalAnnotations(Simplifier.Annotation);
        }

        SyntaxTriviaList leadingTrivia = propertyDeclarationSyntax.GetLeadingTrivia();

        // Add the attribute to the property, and add the leading trivia back:
        return propertyDeclarationSyntax
            .WithoutLeadingTrivia()
            .AddAttributeLists(
                SyntaxFactory.AttributeList(
                    SyntaxFactory.SingletonSeparatedList(designerSerializationVisibilityAttribute)))
            .WithLeadingTrivia(leadingTrivia);
    }

    // Returns the number of leading trivia items that must stay in front of the new using directive: a file
    // banner of comments that ends with a blank line, and any #define or #undef directives, which C# requires
    // before the first token. Blank lines after these stay in front too. Comments directly above the
    // declaration stay with it. Conditional directives do not occur here: the fix adds no using directive then.
    private static int GetFileBannerLength(SyntaxTriviaList trivia)
    {
        int bannerLength = 0;
        bool blankLinesExtend = true;
        bool lineHasComment = false;

        for (int i = 0; i < trivia.Count; i++)
        {
            switch (trivia[i].Kind())
            {
                case SyntaxKind.DefineDirectiveTrivia or SyntaxKind.UndefDirectiveTrivia:
                    bannerLength = i + 1;
                    blankLinesExtend = true;
                    lineHasComment = false;
                    break;
                case SyntaxKind.EndOfLineTrivia:
                    if (blankLinesExtend && !lineHasComment)
                    {
                        bannerLength = i + 1;
                    }

                    lineHasComment = false;
                    break;
                case SyntaxKind.SingleLineCommentTrivia or SyntaxKind.MultiLineCommentTrivia:
                    lineHasComment = true;
                    break;
                case SyntaxKind.WhitespaceTrivia:
                    break;
                default:
                    blankLinesExtend = false;
                    break;
            }
        }

        return bannerLength;
    }
}
