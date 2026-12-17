' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Collections.Immutable
Imports System.Windows.Forms.Analyzers.Tests
Imports System.Windows.Forms.VisualBasic.Analyzers.Designer
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Testing
Imports Xunit

''' <summary>
'''  Tests the Visual Basic WinForms Designer guardrail for three-argument <c>If</c> expressions in
'''  <c>InitializeComponent</c>.
''' </summary>
<ForceGC()>
<SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests require Roslyn reference assembly extraction")>
Public Class InitializeComponentConditionalExpressionAnalyzerTests

    Private Shared ReadOnly s_referenceAssemblies As ReferenceAssemblies =
        ReferenceAssemblies.Net.Net90.AddPackages(
            ImmutableArray.Create(New PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")))

    Private Const ConditionalExpressionMessage As String =
        "CodeDOM cannot represent conditional expressions in InitializeComponent; serialize a fixed value and move runtime-only choices to the user partial"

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

    ' A single three-argument If in InitializeComponent reports exactly one error on the If keyword, and
    ' the message tells the user to serialize a fixed value and move the runtime choice to the user partial.
    <Fact>
    Public Async Function TernaryIf_ReportsFixedValueGuidanceOnIfKeyword() As Task
        Dim testCase As AnalyzerTestCase = CreateTestCase("
Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
            Text = {|#0:If|}(DesignMode, ""Design"", ""Runtime"")
        End Sub
    End Class
End Namespace
")
        testCase.ExpectedDiagnostics.Add(
            New DiagnosticResult("WFO3006", DiagnosticSeverity.Error).
                WithLocation(0).
                WithMessage(ConditionalExpressionMessage))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' Three-argument If expressions are reported wherever they appear in InitializeComponent statements,
    ' with any keyword casing, and nested or sibling If expressions report once each. A constant
    ' condition is still reported because CodeDOM cannot represent the syntax.
    <Theory>
    <InlineData("Dim count As Integer = {|WFO3006:If|}(DesignMode, 0, Controls.Count)")>
    <InlineData("Controls.Add({|WFO3006:If|}(DesignMode, New Button(), New Button()))")>
    <InlineData("Controls.Add(New Button With {.Visible = {|WFO3006:If|}(DesignMode, False, True)})")>
    <InlineData("Width = {|WFO3006:iF|}(DesignMode, 1, 2)")>
    <InlineData("Width = {|WFO3006:If|}(DesignMode, {|WFO3006:If|}(Enabled, 1, 2), 3)")>
    <InlineData("Width = {|WFO3006:If|}(DesignMode, 1, 2) + {|WFO3006:If|}(Enabled, 3, 4)")>
    <InlineData("Width = {|WFO3006:If|}(True, 1, 2)")>
    Public Async Function TernaryIf_ReportsOncePerExpression(statement As String) As Task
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

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' The fixed-value rewrites recommended by the diagnostic are ordinary explicit assignments of
    ' constants and must not be reported.
    <Theory>
    <InlineData("Dim count As Integer = 0")>
    <InlineData("Const count As Integer = 3")>
    <InlineData("Text = ""Runtime""")>
    <InlineData("Visible = True")>
    <InlineData("Controls.Add(New Button With {.Visible = False})")>
    Public Async Function ExplicitConstantAssignment_NoDiagnostic(statement As String) As Task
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

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' A three-argument If inside a lambda is not reported separately: only the enclosing lambda is
    ' reported. A three-argument If outside the lambda is still reported.
    <Theory>
    <InlineData("Dim pick As Func(Of Boolean, Integer) = {|WFO3010:Function|}(value) If(value, 1, 2)")>
    <InlineData("Dim handler As EventHandler = {|WFO3010:Sub|}(sender, e) Text = If(DesignMode, ""a"", ""b"")")>
    <InlineData("Dim pick As Func(Of Boolean, Integer) = {|WFO3006:If|}(DesignMode, Nothing, New Func(Of Boolean, Integer)({|WFO3010:Function|}(value) If(value, 1, 2)))")>
    Public Async Function TernaryIfInLambda_ReportsOnlyLambda(statement As String) As Task
        Dim testCase As AnalyzerTestCase = CreateTestCase($"
Imports System

Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
            {statement}
        End Sub
    End Class
End Namespace
")

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' Runtime choices belong in the user partial and Dispose, so three-argument If expressions there are
    ' not reported.
    <Fact>
    Public Async Function TernaryIfOutsideInitializeComponent_NoDiagnostic() As Task
        Dim testCase As New AnalyzerTestCase(
            s_referenceAssemblies,
            New AnalyzerTestSource("Form1.vb", "
Imports System.Windows.Forms

Namespace Test

    Partial Class Form1
        Inherits Form

        Public Sub New()
            InitializeComponent()
            Text = If(DesignMode, ""Design"", ""Runtime"")
        End Sub
    End Class
End Namespace
"),
            New AnalyzerTestSource("Form1.Designer.vb", "
Namespace Test

    Partial Class Form1
        Protected Overrides Sub Dispose(disposing As Boolean)
            MyBase.Dispose(If(disposing, True, False))
        End Sub

        Private Sub InitializeComponent()
            Text = ""Runtime""
        End Sub
    End Class
End Namespace
"))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' The two-argument If operator, null-conditional access and If statements have their own diagnostics
    ' and are not reported as conditional expressions.
    <Theory>
    <InlineData("Dim value As Object = {|WFO3007:If|}(Tag, Me)")>
    <InlineData("Dim control As Control = {|WFO3008:Parent|}?.Parent")>
    <InlineData("{|WFO3000:If|} DesignMode Then Text = ""Design"" Else Text = ""Runtime""")>
    Public Async Function OtherConditionalConstructs_DoNotReportConditionalExpression(statement As String) As Task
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

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    Private Shared Function CreateTestCase(designerSource As String) As AnalyzerTestCase
        Return New AnalyzerTestCase(
            s_referenceAssemblies,
            New AnalyzerTestSource("Form1.vb", MainSource),
            New AnalyzerTestSource("Form1.Designer.vb", designerSource))
    End Function
End Class
