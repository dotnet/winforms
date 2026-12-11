' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Collections.Immutable
Imports System.Windows.Forms.Analyzers.Tests
Imports System.Windows.Forms.VisualBasic.Analyzers.Designer
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Testing
Imports Xunit

''' <summary>
'''  Tests how the Visual Basic InitializeComponent guardrail reports two-argument If expressions.
''' </summary>
<ForceGC()>
<SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests require Roslyn reference assembly extraction")>
Public Class InitializeComponentNullCoalescingTests

    Private Const NullCoalescingDiagnosticId As String = "WFO3007"

    Private Const MainSource As String = "
Imports System.Windows.Forms

Namespace Test

    Partial Class Form1
        Inherits Form

        Public Sub New()
            InitializeComponent()
        End Sub
    End Class
End Namespace
"

    Private Shared ReadOnly s_referenceAssemblies As ReferenceAssemblies = ReferenceAssemblies.Net.Net90.AddPackages(
        ImmutableArray.Create(New PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")))

    ' Each nested two-argument If is reported once as an error at its own If keyword, with no
    ' conditional-expression or generic control-flow report for either the outer or inner expression.
    <Fact>
    Public Async Function InitializeComponent_NestedTwoArgumentIf_ReportsErrorAtEachIf() As Task
        Dim testCase As AnalyzerTestCase = CreateTestCase("
Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
            Tag = {|#0:If|}({|#1:If|}(Tag, Name), Me)
            Tag = {|#2:If|}(Tag, {|#3:If|}(Parent, CObj(Name)))
        End Sub
    End Class
End Namespace
")

        For i As Integer = 0 To 3
            testCase.ExpectedDiagnostics.Add(NullCoalescingError(i))
        Next

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' A single two-argument If is reported exactly once as an error at the If keyword, whether it works on
    ' nullable value types or is nested in an argument or object initializer.
    <Theory>
    <InlineData("Dim index As Integer? = Nothing : TabIndex = {|#0:If|}(index, 0)")>
    <InlineData("Controls.Add({|#0:If|}(Parent, New Button()))")>
    <InlineData("Controls.Add(New Button With {.Text = {|#0:If|}(Name, String.Empty)})")>
    <InlineData("Text = {|#0:If|}(TryCast(Tag, String), String.Empty)")>
    Public Async Function InitializeComponent_TwoArgumentIfVariant_ReportsSingleError(statement As String) As Task
        Dim testCase As AnalyzerTestCase = CreateTestCase($"
Imports System.Windows.Forms

Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
            {statement}
        End Sub
    End Class
End Namespace
")
        testCase.ExpectedDiagnostics.Add(NullCoalescingError(0))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' Two-argument If in user code (including a form's InitializeComponent declared outside a designer file), in
    ' other designer-file members, and in a non-component class's InitializeComponent is ordinary runtime code and
    ' must not be reported.
    <Fact>
    Public Async Function TwoArgumentIfOutsideDesignerInitializeComponent_NoDiagnostic() As Task
        Dim testCase As New AnalyzerTestCase(
            s_referenceAssemblies,
            New AnalyzerTestSource("Form1.vb", "
Imports System.Windows.Forms

Namespace Test

    Partial Class Form1
        Inherits Form

        Public Sub New()
            InitializeComponent()
            Text = If(Name, String.Empty)
            Tag = If(Tag, Me)
        End Sub
    End Class
End Namespace
"),
            New AnalyzerTestSource("Form1.Designer.vb", "
Imports System.ComponentModel
Imports System.Windows.Forms

Namespace Test

    Partial Class Form1
        Private components As IContainer

        Protected Overrides Sub Dispose(disposing As Boolean)
            Dim container As IContainer = If(components, New Container())
            container.Dispose()
            MyBase.Dispose(disposing)
        End Sub

        Private Sub InitializeComponent()
            components = New Container()
            Text = ""Form1""
        End Sub
    End Class
End Namespace
"),
            New AnalyzerTestSource("Form2.vb", "
Imports System.Windows.Forms

Namespace Test

    Partial Class Form2
        Inherits Form

        Public Sub New()
            InitializeComponent()
        End Sub

        Private Sub InitializeComponent()
            Tag = If(Tag, If(Name, CObj(Me)))
        End Sub
    End Class
End Namespace
"),
            New AnalyzerTestSource("Model.vb", "
Namespace Test

    Partial Class Model
    End Class
End Namespace
"),
            New AnalyzerTestSource("Model.Designer.vb", "
Namespace Test

    Partial Class Model
        Private _value As Object

        Private Sub InitializeComponent()
            _value = If(_value, New Object())
        End Sub
    End Class
End Namespace
"))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    Private Shared Function NullCoalescingError(markupLocation As Integer) As DiagnosticResult
        Return New DiagnosticResult(NullCoalescingDiagnosticId, DiagnosticSeverity.Error).
            WithLocation(markupLocation)
    End Function

    Private Shared Function CreateTestCase(designerSource As String) As AnalyzerTestCase
        Return New AnalyzerTestCase(
            s_referenceAssemblies,
            New AnalyzerTestSource("Form1.vb", MainSource),
            New AnalyzerTestSource("Form1.Designer.vb", designerSource))
    End Function
End Class
