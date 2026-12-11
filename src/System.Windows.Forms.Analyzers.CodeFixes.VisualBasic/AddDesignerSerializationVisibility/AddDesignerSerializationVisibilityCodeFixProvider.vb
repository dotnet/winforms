' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Collections.Immutable
Imports System.Composition
Imports System.Threading
Imports System.Windows.Forms.Analyzers.CodeFixes.Resources
Imports System.Windows.Forms.Analyzers.Diagnostics
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.CodeActions
Imports Microsoft.CodeAnalysis.CodeFixes
Imports Microsoft.CodeAnalysis.Formatting
Imports Microsoft.CodeAnalysis.Simplification
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax

Namespace Global.System.Windows.Forms.VisualBasic.CodeFixes.AddDesignerSerializationVisibility

    <ExportCodeFixProvider(LanguageNames.VisualBasic, Name:=NameOf(AddDesignerSerializationVisibilityCodeFixProvider)), [Shared]>
    Friend NotInheritable Class AddDesignerSerializationVisibilityCodeFixProvider
        Inherits CodeFixProvider

        Private Const SystemComponentModelName As String = "System.ComponentModel"
        Private Const DesignerSerializationVisibilityAttributeName As String = "DesignerSerializationVisibility"
        Private Const DesignerSerializationVisibilityAttributeFullName As String = "System.ComponentModel.DesignerSerializationVisibilityAttribute"

        Public Overrides ReadOnly Property FixableDiagnosticIds As ImmutableArray(Of String)
            Get
                Return ImmutableArray.Create(DiagnosticIDs.MissingPropertySerializationConfiguration)
            End Get
        End Property

        ' Fix All handles each document in one pass, so all flagged properties get the attribute
        ' and the Imports statement is added at most once per document.
        Public Overrides Function GetFixAllProvider() As FixAllProvider
            Return FixAllProvider.Create(
                Async Function(fixAllContext, document, diagnostics)
                    Dim root As SyntaxNode = Await document.
                        GetSyntaxRootAsync(fixAllContext.CancellationToken).
                        ConfigureAwait(False)

                    Return Await AddDesignerSerializationAttributeAsync(
                        document:=document,
                        propertyDeclarations:=diagnostics.
                            Select(Function(d) FindPropertyStatement(root, d)).
                            Distinct().
                            ToImmutableArray(),
                        cancellationToken:=fixAllContext.CancellationToken).
                        ConfigureAwait(False)
                End Function)
        End Function

        Public Overrides Async Function RegisterCodeFixesAsync(context As CodeFixContext) As Task
            ' Cannot be null - otherwise we wouldn't have a diagnostic of that ID.
            Dim root As SyntaxNode = Await context.
                Document.
                GetSyntaxRootAsync(context.CancellationToken).
                ConfigureAwait(False)

            Dim diagnostic As Diagnostic = context.Diagnostics.First()
            Dim propertyDeclaration As PropertyStatementSyntax = FindPropertyStatement(root, diagnostic)

            ' Register a code action that will invoke the fix.
            context.RegisterCodeFix(
                CodeAction.Create(
                    title:=SR.AddDesignerSerializationVisibilityCodeFixTitle,
                    createChangedDocument:=Function(c) AddDesignerSerializationAttributeAsync(
                        document:=context.Document,
                        propertyDeclarations:=ImmutableArray.Create(propertyDeclaration),
                        cancellationToken:=c),
                    equivalenceKey:=NameOf(SR.AddDesignerSerializationVisibilityCodeFixTitle)),
                diagnostic)

        End Function

        ' Find the property statement identified by the diagnostic.
        Private Shared Function FindPropertyStatement(root As SyntaxNode, diagnostic As Diagnostic) As PropertyStatementSyntax
            Return root.
                FindToken(diagnostic.Location.SourceSpan.Start).
                Parent.AncestorsAndSelf().
                OfType(Of PropertyStatementSyntax)().
                First()
        End Function

        Private Shared Async Function AddDesignerSerializationAttributeAsync(
            document As Document,
            propertyDeclarations As ImmutableArray(Of PropertyStatementSyntax),
            cancellationToken As CancellationToken) As Task(Of Document)

            ' (Remember: We can't throw here, as we are in a code fixer. But this also cannot be null.)
            Dim root As SyntaxNode = Await document.
                GetSyntaxRootAsync(cancellationToken).
                ConfigureAwait(False)

            Dim semanticModel As SemanticModel = Await document.
                GetSemanticModelAsync(cancellationToken).
                ConfigureAwait(False)

            ' Let's make sure, the attribute we want to add is not already applied to the property, whatever
            ' spelling it uses:
            propertyDeclarations = propertyDeclarations.
                Where(Function(p) Not If(semanticModel.GetDeclaredSymbol(p, cancellationToken)?.GetAttributes().Any(
                    Function(a) a.AttributeClass?.ToDisplayString() = DesignerSerializationVisibilityAttributeFullName), False)).
                ToImmutableArray()

            If propertyDeclarations.IsEmpty Then
                Return document
            End If

            ' Get the compilation unit:
            Dim compilationUnit As CompilationUnitSyntax = DirectCast(root, CompilationUnitSyntax)

            If HasConditionalDirective(compilationUnit) OrElse
                propertyDeclarations.
                    SelectMany(Function(p) GetRelatedTypeDeclarations(semanticModel.GetDeclaredSymbol(p, cancellationToken)?.ContainingType)).
                    Select(Function(r) r.SyntaxTree).
                    Where(Function(tree) tree IsNot root.SyntaxTree).
                    Distinct().
                    Any(Function(tree) HasConditionalDirective(DirectCast(tree.GetRoot(cancellationToken), CompilationUnitSyntax))) Then

                ' Imports statements and declarations, such as types that shadow the attribute or its enum, can
                ' differ between configurations. That includes members of the containing, outer and base types
                ' declared in other files. Neither adding an Imports statement nor shortening the names
                ' based on the active configuration is safe, so the names stay fully qualified.
                Return document.WithSyntaxRoot(
                    compilationUnit.ReplaceNodes(
                        propertyDeclarations,
                        Function(original, rewritten) AddAttribute(
                            rewritten,
                            qualifier:=$"Global.{SystemComponentModelName}",
                            simplify:=False)))
            End If

            ' Produce a new root, which has the updated properties with the attribute.
            compilationUnit = compilationUnit.ReplaceNodes(
                propertyDeclarations,
                Function(original, rewritten) AddAttribute(rewritten, qualifier:=$"Global.{SystemComponentModelName}", simplify:=True))

            ' Let's check if we already have the Imports directive:
            If compilationUnit.DescendantNodes().
                OfType(Of ImportsStatementSyntax)().
                Any(Function(i) i?.ImportsClauses.FirstOrDefault()?.ToString() = SystemComponentModelName) Then

                Return document.WithSyntaxRoot(compilationUnit)
            End If

            Dim importsStatement As ImportsStatementSyntax = SyntaxFactory.
                    ImportsStatement(SyntaxFactory.SingletonSeparatedList(Of ImportsClauseSyntax)(
                        SyntaxFactory.SimpleImportsClause(
                            SyntaxFactory.ParseName(SystemComponentModelName)))).
                    WithAdditionalAnnotations(Simplifier.Annotation, Formatter.Annotation)

            importsStatement = importsStatement.
                NormalizeWhitespace().
                WithTrailingTrivia(SyntaxFactory.CarriageReturnLineFeed).
                WithAdditionalAnnotations(Formatter.Annotation)

            If compilationUnit.Imports.Count = 0 Then

                ' The new Imports statement follows any Option statements and becomes the first Imports
                ' statement. A file header banner in front of the following token
                ' stays on top, and a blank line separates the Imports statement from what follows.
                Dim nextToken As SyntaxToken = If(
                    compilationUnit.Attributes.Count > 0,
                    compilationUnit.Attributes(0).GetFirstToken(),
                    compilationUnit.Members.First().GetFirstToken())

                Dim nextTokenTrivia As SyntaxTriviaList = nextToken.LeadingTrivia
                Dim bannerLength As Integer = GetFileBannerLength(nextTokenTrivia)

                importsStatement = importsStatement.WithLeadingTrivia(nextTokenTrivia.Take(bannerLength))

                compilationUnit = compilationUnit.ReplaceToken(
                    nextToken,
                    nextToken.WithLeadingTrivia(
                        nextTokenTrivia.Skip(bannerLength).Prepend(SyntaxFactory.CarriageReturnLineFeed)))
            End If

            ' Generate the new document:
            Return document.WithSyntaxRoot(compilationUnit.AddImports(importsStatement))
        End Function

        ' Returns the declarations of the type, its outer types and its base types, whose members can shadow names.
        Private Shared Iterator Function GetRelatedTypeDeclarations(type As INamedTypeSymbol) As IEnumerable(Of SyntaxReference)
            Dim outerType As INamedTypeSymbol = type
            While outerType IsNot Nothing
                Dim baseType As INamedTypeSymbol = outerType
                While baseType IsNot Nothing
                    For Each reference As SyntaxReference In baseType.DeclaringSyntaxReferences
                        Yield reference
                    Next

                    baseType = baseType.BaseType
                End While

                outerType = outerType.ContainingType
            End While
        End Function

        ' Returns whether the file contains an #If directive, active or not.
        Private Shared Function HasConditionalDirective(compilationUnit As CompilationUnitSyntax) As Boolean
            Return compilationUnit.ContainsDirectives AndAlso
                compilationUnit.GetFirstDirective(Function(d) d.IsKind(SyntaxKind.IfDirectiveTrivia)) IsNot Nothing
        End Function

        Private Shared Function AddAttribute(
            propertyDeclarationSyntax As PropertyStatementSyntax,
            qualifier As String,
            simplify As Boolean) As PropertyStatementSyntax

            ' Generate the Attribute we need to put on the property. The names are qualified so that they bind to
            ' System.ComponentModel. With simplification, the simplifier shortens them where that does not change
            ' their meaning.
            Dim designerSerializationVisibilityAttribute As AttributeSyntax =
                SyntaxFactory.Attribute(
                    Nothing,
                    SyntaxFactory.ParseTypeName($"{qualifier}.{DesignerSerializationVisibilityAttributeName}"),
                    SyntaxFactory.ParseArgumentList($"({qualifier}.{DesignerSerializationVisibilityAttributeName}.Hidden)"))

            If simplify Then
                designerSerializationVisibilityAttribute = designerSerializationVisibilityAttribute.
                    WithAdditionalAnnotations(Simplifier.Annotation)
            End If

            ' Make sure, we keep the white spaces before and after the property
            Dim leadingTrivia As SyntaxTriviaList = propertyDeclarationSyntax.GetLeadingTrivia()

            ' Add the attribute to the property, and restore the original trivia:
            Return propertyDeclarationSyntax.
                WithoutLeadingTrivia().
                AddAttributeLists(
                    SyntaxFactory.AttributeList(
                        SyntaxFactory.SingletonSeparatedList(designerSerializationVisibilityAttribute))).
                WithLeadingTrivia(leadingTrivia)
        End Function

        ' Returns the number of leading trivia items that form a file banner: comments that end with a blank
        ' line. Comments directly above the declaration, documentation comments and directives stay with it.
        Private Shared Function GetFileBannerLength(trivia As SyntaxTriviaList) As Integer
            Dim bannerLength As Integer = 0
            Dim lineHasComment As Boolean = False

            For i As Integer = 0 To trivia.Count - 1
                Select Case trivia(i).Kind()
                    Case SyntaxKind.EndOfLineTrivia
                        If Not lineHasComment Then
                            bannerLength = i + 1
                        End If

                        lineHasComment = False
                    Case SyntaxKind.CommentTrivia
                        lineHasComment = True
                    Case SyntaxKind.WhitespaceTrivia
                    Case Else
                        Exit For
                End Select
            Next

            Return bannerLength
        End Function
    End Class
End Namespace
