' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Collections.Immutable
Imports System.Windows.Forms.VisualBasic.Analyzers.MissingPropertySerializationConfiguration
Imports System.Windows.Forms.VisualBasic.CodeFixes.AddDesignerSerializationVisibility
Imports Microsoft.CodeAnalysis.Testing
Imports Xunit

<ForceGC()>
<SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests hit OutOfMemoryException on x86 due to memory-mapped NuGet package extraction")>
Public Class AddDesignerSerializationVisibilityCodeFixProviderTests

    Private Shared ReadOnly s_referenceAssemblies As ReferenceAssemblies =
        ReferenceAssemblies.Net.Net90.AddPackages(
            ImmutableArray.Create(New PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")))

    Private Shared Async Function VerifyCodeFixAsync(
        sources As AnalyzerTestSource(),
        fixedSources As AnalyzerTestSource(),
        Optional numberOfFixAllInDocumentIterations As Integer = 1) As Task

        Dim testCase As New AnalyzerTestCase(s_referenceAssemblies, sources) With
        {
            .NumberOfFixAllIterations = 1
        }

        testCase.FixedSources.AddRange(fixedSources)

        Dim test = AnalyzerTestFactory.CreateVisualBasicCodeFixTest(
            Of MissingPropertySerializationConfigurationAnalyzer,
               AddDesignerSerializationVisibilityCodeFixProvider)(testCase)

        ' Fail on compiler warnings too, so a duplicated Imports statement is caught.
        test.CompilerDiagnostics = CompilerDiagnostics.Warnings
        test.NumberOfFixAllInDocumentIterations = numberOfFixAllInDocumentIterations

        Await test.RunAsync(TestContext.Current.CancellationToken).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    Private Shared Function VerifyCodeFixAsync(source As String, fixedSource As String) As Task
        Return VerifyCodeFixAsync(
            {New AnalyzerTestSource("Test0.vb", source)},
            {New AnalyzerTestSource("Test0.vb", fixedSource)})
    End Function

    <Fact>
    Public Async Function CodeFix_FileWithoutImports_AddsImportsAndHiddenAttribute() As Task
        ' Scenario: the fix is applied in a file without any Imports statements. It must add
        ' 'Imports System.ComponentModel' so the short attribute name compiles, and separate it
        ' from the namespace declaration with a blank line.
        Const source As String =
"Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        Public Property [|Value|] As Integer
    End Class

End Namespace
"

        Const fixedSource As String =
"Imports System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Value As Integer
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFix_FileHeaderWithoutImports_KeepsFileHeaderFirst() As Task
        ' Scenario: a file that starts with a license header comment and has no Imports statements.
        ' The added Imports statement must not be placed above the file header.
        Const source As String =
"' File header comment.

Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        Public Property [|Value|] As Integer
    End Class

End Namespace
"

        Const fixedSource As String =
"' File header comment.

Imports System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Value As Integer
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFix_CommentDirectlyAboveFirstDeclaration_StaysWithDeclaration() As Task
        ' Scenario: a file without Imports statements starts with a comment that describes the first
        ' declaration (no blank line in between). The comment is not a file header, so the new Imports
        ' statement goes above it and the comment stays attached to the declaration.
        Const source As String =
"' Describes the namespace below.
Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        Public Property [|Value|] As Integer
    End Class

End Namespace
"

        Const fixedSource As String =
"Imports System.ComponentModel

' Describes the namespace below.
Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Value As Integer
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFix_InactiveNestedEnumShadowsFrameworkEnum_KeepsGloballyQualifiedNames() As Task
        ' Scenario: the control declares a nested enum named DesignerSerializationVisibility only in an
        ' inactive #If branch. In that configuration a shortened argument would bind to the nested enum,
        ' which has no Hidden member, so the fix keeps the names fully qualified.
        Const source As String =
"Imports System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

#If LEGACY Then
        Public Enum DesignerSerializationVisibility
            Shown
        End Enum
#End If

        Public Property [|Value|] As Integer
    End Class

End Namespace
"

        Const fixedSource As String =
"Imports System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

#If LEGACY Then
        Public Enum DesignerSerializationVisibility
            Shown
        End Enum
#End If

        <Global.System.ComponentModel.DesignerSerializationVisibility(Global.System.ComponentModel.DesignerSerializationVisibility.Hidden)>
        Public Property Value As Integer
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFix_InactiveNestedEnumInOtherPartialFile_KeepsGloballyQualifiedNames() As Task
        ' Scenario: another part of the partial control, in another file, declares a nested enum named
        ' DesignerSerializationVisibility only in an inactive #If branch. In that configuration shortened names
        ' would bind to the nested enum, which has no Hidden member, so the fix keeps the names fully qualified.
        Const otherPart As String =
"Namespace Sample

    Partial Friend Class MyControl
#If LEGACY Then
        Public Enum DesignerSerializationVisibility
            Shown
        End Enum
#End If
    End Class

End Namespace
"

        Const source As String =
"Namespace Sample

    Partial Friend Class MyControl
        Inherits System.Windows.Forms.Control

        Public Property [|Value|] As Integer
    End Class

End Namespace
"

        Const fixedSource As String =
"Namespace Sample

    Partial Friend Class MyControl
        Inherits System.Windows.Forms.Control

        <Global.System.ComponentModel.DesignerSerializationVisibility(Global.System.ComponentModel.DesignerSerializationVisibility.Hidden)>
        Public Property Value As Integer
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(
            {New AnalyzerTestSource("Test0.vb", source), New AnalyzerTestSource("MyControl.Legacy.vb", otherPart)},
            {New AnalyzerTestSource("Test0.vb", fixedSource), New AnalyzerTestSource("MyControl.Legacy.vb", otherPart)}).
            ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFix_UnrelatedAttributeClassWithSameName_StillAddsFrameworkAttribute() As Task
        ' Scenario: the property already has an unrelated attribute class named DesignerSerializationVisibility
        ' from the control's namespace, and the file uses conditional compilation, so the fix adds no Imports
        ' statement. The existing attribute is not the framework attribute, so the fix must still add the
        ' framework one and resolve the diagnostic.
        Const source As String =
"Imports System.Windows.Forms

Namespace Sample

    Friend NotInheritable Class DesignerSerializationVisibility
        Inherits System.Attribute
    End Class

    Friend Class MyControl
        Inherits Control

        <DesignerSerializationVisibility>
        Public Property [|Value|] As Integer

#If DEBUG Then
        Friend Sub Trace()
        End Sub
#End If
    End Class

End Namespace
"

        Const fixedSource As String =
"Imports System.Windows.Forms

Namespace Sample

    Friend NotInheritable Class DesignerSerializationVisibility
        Inherits System.Attribute
    End Class

    Friend Class MyControl
        Inherits Control

        <DesignerSerializationVisibility>
        <Global.System.ComponentModel.DesignerSerializationVisibility(Global.System.ComponentModel.DesignerSerializationVisibility.Hidden)>
        Public Property Value As Integer

#If DEBUG Then
        Friend Sub Trace()
        End Sub
#End If
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFix_NestedEnumShadowsFrameworkEnum_KeepsQualifiedEnumReference() As Task
        ' Scenario: the control declares its own nested enum named DesignerSerializationVisibility
        ' without a Hidden member. The generated argument must still refer to the framework enum, so
        ' the fixed code compiles.
        Const source As String =
"Imports System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        Public Enum DesignerSerializationVisibility
            Shown
        End Enum

        Public Property [|Value|] As Integer
    End Class

End Namespace
"

        Const fixedSource As String =
"Imports System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        Public Enum DesignerSerializationVisibility
            Shown
        End Enum

        <DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
        Public Property Value As Integer
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFix_OptionStatementWithoutImports_PlacesImportsAfterOptions() As Task
        ' Scenario: the file starts with an Option statement and has no Imports statements.
        ' The Imports statement must follow the Option statement, as Visual Basic requires.
        Const source As String =
"Option Strict On

Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        Public Property [|Value|] As Integer
    End Class

End Namespace
"

        Const fixedSource As String =
"Option Strict On

Imports System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Value As Integer
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFix_OtherImportsPresent_AppendsSystemComponentModelImports() As Task
        ' Scenario: the file already has unrelated Imports statements. The fix appends
        ' 'Imports System.ComponentModel' after them without disturbing the existing ones.
        Const source As String =
"Imports System.Drawing
Imports System.Windows.Forms

Namespace Sample

    Friend Class MyControl
        Inherits Control

        Public Property [|Accent|] As Color
    End Class

End Namespace
"

        Const fixedSource As String =
"Imports System.Drawing
Imports System.Windows.Forms
Imports System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits Control

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Accent As Color
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFix_ConditionalUnrelatedImports_KeepsQualifiedNamesWithoutImports() As Task
        ' Scenario: an unrelated Imports statement is inside an #If block. A new Imports statement next to it
        ' would be conditional too, and names shortened by it would not compile in the other configuration,
        ' so the fix adds no Imports statement and keeps the names qualified.
        Const source As String =
"Imports System.Windows.Forms
#If Not LEGACY Then
Imports System.Drawing
#End If

Namespace Sample

    Friend Class MyControl
        Inherits Control

        Public Property [|Value|] As Integer
    End Class

End Namespace
"

        Const fixedSource As String =
"Imports System.Windows.Forms
#If Not LEGACY Then
Imports System.Drawing
#End If

Namespace Sample

    Friend Class MyControl
        Inherits Control

        <Global.System.ComponentModel.DesignerSerializationVisibility(Global.System.ComponentModel.DesignerSerializationVisibility.Hidden)>
        Public Property Value As Integer
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFix_ConditionalSystemComponentModelImports_KeepsQualifiedNames() As Task
        ' Scenario: 'Imports System.ComponentModel' exists only inside an #If block. Short names would not
        ' compile in the other configuration, so the fix keeps the names qualified.
        Const source As String =
"Imports System.Windows.Forms
#If Not LEGACY Then
Imports System.ComponentModel
#End If

Namespace Sample

    Friend Class MyControl
        Inherits Control

        Public Property [|Value|] As Integer
    End Class

End Namespace
"

        Const fixedSource As String =
"Imports System.Windows.Forms
#If Not LEGACY Then
Imports System.ComponentModel
#End If

Namespace Sample

    Friend Class MyControl
        Inherits Control

        <Global.System.ComponentModel.DesignerSerializationVisibility(Global.System.ComponentModel.DesignerSerializationVisibility.Hidden)>
        Public Property Value As Integer
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFix_InactiveConditionalSystemComponentModelImports_DoesNotAddDuplicate() As Task
        ' Scenario: 'Imports System.ComponentModel' exists only in an inactive #If branch. A new Imports
        ' statement would duplicate it in the other configuration, which is a compiler error, so the fix
        ' keeps the names qualified.
        Const source As String =
"Imports System.Windows.Forms
#If LEGACY Then
Imports System.ComponentModel
#End If

Namespace Sample

    Friend Class MyControl
        Inherits Control

        Public Property [|Value|] As Integer
    End Class

End Namespace
"

        Const fixedSource As String =
"Imports System.Windows.Forms
#If LEGACY Then
Imports System.ComponentModel
#End If

Namespace Sample

    Friend Class MyControl
        Inherits Control

        <Global.System.ComponentModel.DesignerSerializationVisibility(Global.System.ComponentModel.DesignerSerializationVisibility.Hidden)>
        Public Property Value As Integer
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFix_InactiveShadowingNamespace_KeepsGloballyQualifiedNames() As Task
        ' Scenario: a namespace Sample.System.ComponentModel exists only in an inactive #If branch. In that
        ' configuration it shadows the framework namespace inside Sample, so the qualified names need the
        ' Global prefix even though they would bind correctly in the active configuration.
        Const source As String =
"Imports System.Windows.Forms

#If LEGACY Then
Namespace Sample.System.ComponentModel
    Friend Class Marker
    End Class
End Namespace
#End If

Namespace Sample

    Friend Class MyControl
        Inherits Control

        Public Property [|Value|] As Integer
    End Class

End Namespace
"

        Const fixedSource As String =
"Imports System.Windows.Forms

#If LEGACY Then
Namespace Sample.System.ComponentModel
    Friend Class Marker
    End Class
End Namespace
#End If

Namespace Sample

    Friend Class MyControl
        Inherits Control

        <Global.System.ComponentModel.DesignerSerializationVisibility(Global.System.ComponentModel.DesignerSerializationVisibility.Hidden)>
        Public Property Value As Integer
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function
    <Fact>
    Public Async Function CodeFix_SystemComponentModelAlreadyImported_DoesNotDuplicateImports() As Task
        ' Scenario: 'Imports System.ComponentModel' is already present. The fix must only add the
        ' attribute; a second Imports statement for the same namespace is a compiler diagnostic.
        Const source As String =
"Imports System.ComponentModel
Imports System.Windows.Forms

Namespace Sample

    Friend Class MyControl
        Inherits Control

        Public Property [|Value|] As Integer
    End Class

End Namespace
"

        Const fixedSource As String =
"Imports System.ComponentModel
Imports System.Windows.Forms

Namespace Sample

    Friend Class MyControl
        Inherits Control

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Value As Integer
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFix_SystemComponentModelInMultiClauseImports_DoesNotDuplicateImports() As Task
        ' Scenario: System.ComponentModel is imported as the second clause of a single Imports
        ' statement. The fix must recognize it and must not add another Imports statement.
        Const source As String =
"Imports System.Windows.Forms, System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits Control

        Public Property [|Value|] As Integer
    End Class

End Namespace
"

        Const fixedSource As String =
"Imports System.Windows.Forms, System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits Control

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Value As Integer
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFix_AliasedSystemComponentModelImports_AddsUsableImports() As Task
        ' Scenario: System.ComponentModel is only imported through an alias, which does not bring
        ' the unqualified attribute name into scope. The fixed code must still compile.
        Const source As String =
"Imports CM = System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        <CM.Category(""Data"")>
        Public Property [|Value|] As Integer
    End Class

End Namespace
"

        Const fixedSource As String =
"Imports CM = System.ComponentModel
Imports System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        <CM.Category(""Data"")>
        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Value As Integer
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFix_ExistingAttributesAndAccessorBodies_ArePreserved() As Task
        ' Scenario: the property already has a multi-attribute list, documentation, a region
        ' directive and accessor bodies with comments. The fix must add a separate attribute list
        ' after the existing ones and leave the documentation, directives and bodies untouched.
        Const source As String =
"Imports System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        Private _caption As String = String.Empty

#Region ""Properties""

        ''' <summary>
        '''  Gets or sets the caption.
        ''' </summary>
        <Browsable(True), Category(""Appearance"")>
        <Description(""The caption."")>
        Public Property [|Caption|] As String
            ' Keep this comment.
            Get
                Return _caption
            End Get
            Set(value As String)
                _caption = If(value, String.Empty) ' Trailing comment.
                Invalidate()
            End Set
        End Property

#End Region

    End Class

End Namespace
"

        Const fixedSource As String =
"Imports System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        Private _caption As String = String.Empty

#Region ""Properties""

        ''' <summary>
        '''  Gets or sets the caption.
        ''' </summary>
        <Browsable(True), Category(""Appearance"")>
        <Description(""The caption."")>
        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Caption As String
            ' Keep this comment.
            Get
                Return _caption
            End Get
            Set(value As String)
                _caption = If(value, String.Empty) ' Trailing comment.
                Invalidate()
            End Set
        End Property

#End Region

    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFix_InitializerAndFriendAccessors_KeepDeclarations() As Task
        ' Scenario: properties with an initializer, a Friend setter and Friend accessibility are
        ' all fixed. Only the attribute is added; modifiers, accessors and initializers stay
        ' exactly as written.
        Const source As String =
"Imports System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        Private _count As Integer

        Public Property [|Factor|] As Single = 1.5F

        Public Property [|Count|] As Integer
            Get
                Return _count
            End Get
            Friend Set(value As Integer)
                _count = value
            End Set
        End Property

        Friend Property [|Secret|] As Integer
    End Class

End Namespace
"

        Const fixedSource As String =
"Imports System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        Private _count As Integer

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Factor As Single = 1.5F

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Count As Integer
            Get
                Return _count
            End Get
            Friend Set(value As Integer)
                _count = value
            End Set
        End Property

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Friend Property Secret As Integer
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFix_AlreadyConfiguredProperties_AreNotChanged() As Task
        ' Scenario: one property is flagged next to properties that already carry the Hidden
        ' attribute or a DefaultValue. Applying the fix must touch only the flagged property and
        ' must not add a second attribute to the already-configured ones.
        Const source As String =
"Imports System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Configured As Integer

        <DefaultValue(0)>
        Public Property WithDefault As Integer

        Public Property [|Pending|] As Integer
    End Class

End Namespace
"

        Const fixedSource As String =
"Imports System.ComponentModel

Namespace Sample

    Friend Class MyControl
        Inherits System.Windows.Forms.Control

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Configured As Integer

        <DefaultValue(0)>
        Public Property WithDefault As Integer

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Pending As Integer
    End Class

End Namespace
"

        Await VerifyCodeFixAsync(source, fixedSource).ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function CodeFixAll_MultipleTypesAndDocuments_AddsOneImportsPerDocument() As Task
        ' Scenario: several flagged properties in two types of one file and in a second file.
        ' Fix All must add exactly one attribute per property and exactly one Imports statement
        ' per document.
        Const first As String =
"Namespace Sample

    Friend Class FirstControl
        Inherits System.Windows.Forms.Control

        Public Property [|Alpha|] As Integer

        Public Property [|Beta|] As Integer
    End Class

    Friend Class FirstComponent
        Inherits System.ComponentModel.Component

        Public Property [|Gamma|] As String = """"
    End Class

End Namespace
"

        Const second As String =
"Imports System.Drawing

Namespace Sample

    Friend Class SecondControl
        Inherits System.Windows.Forms.Control

        Public Property [|Delta|] As Point
    End Class

End Namespace
"

        Const firstFixed As String =
"Imports System.ComponentModel

Namespace Sample

    Friend Class FirstControl
        Inherits System.Windows.Forms.Control

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Alpha As Integer

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Beta As Integer
    End Class

    Friend Class FirstComponent
        Inherits System.ComponentModel.Component

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Gamma As String = """"
    End Class

End Namespace
"

        Const secondFixed As String =
"Imports System.Drawing
Imports System.ComponentModel

Namespace Sample

    Friend Class SecondControl
        Inherits System.Windows.Forms.Control

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Delta As Point
    End Class

End Namespace
"

        ' Fix All in document scope fixes one document per iteration.
        Await VerifyCodeFixAsync(
            {New AnalyzerTestSource("First.vb", first), New AnalyzerTestSource("Second.vb", second)},
            {New AnalyzerTestSource("First.vb", firstFixed), New AnalyzerTestSource("Second.vb", secondFixed)},
            numberOfFixAllInDocumentIterations:=2).ConfigureAwait(continueOnCapturedContext:=True)
    End Function
End Class
