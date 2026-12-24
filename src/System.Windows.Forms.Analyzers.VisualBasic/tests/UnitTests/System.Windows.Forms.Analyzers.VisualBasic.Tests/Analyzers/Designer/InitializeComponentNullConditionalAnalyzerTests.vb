' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Collections.Immutable
Imports System.Globalization
Imports System.Windows.Forms.Analyzers.Tests
Imports System.Windows.Forms.VisualBasic.Analyzers.Designer
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Testing
Imports Xunit

''' <summary>
'''  Tests the Visual Basic WinForms Designer guardrail for null-conditional access in <c>InitializeComponent</c>.
''' </summary>
<ForceGC()>
<SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests require Roslyn reference assembly extraction")>
Public Class InitializeComponentNullConditionalAnalyzerTests

    Private Shared ReadOnly s_referenceAssemblies As ReferenceAssemblies =
        ReferenceAssemblies.Net.Net90.AddPackages(
            ImmutableArray.Create(New PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")))

    Private Const NullConditionalMessage As String =
        "CodeDOM cannot represent null-conditional access in InitializeComponent; keep designer assignments explicit and move null-dependent runtime logic to the user partial"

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

    ' A single null-conditional member access in InitializeComponent reports exactly one error that starts
    ' at the receiver, with guidance to keep assignments explicit and move the logic to user code.
    ' The UI culture is scoped to invariant so the English message check does not depend on the runner.
    <Fact>
    Public Async Function NullConditionalMemberAccess_ReportsErrorOnReceiver() As Task
        Using culture As New ThreadCultureChange(Nothing, CultureInfo.InvariantCulture)
            Dim testCase As AnalyzerTestCase = CreateTestCase("
Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
            Text = {|#0:Parent|}?.Text
        End Sub
    End Class
End Namespace
")
            testCase.ExpectedDiagnostics.Add(
                New DiagnosticResult("WFO3008", DiagnosticSeverity.Error).
                    WithLocation(0).
                    WithMessage(NullConditionalMessage))

            Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
                Of InitializeComponentAnalyzer)(testCase).
                RunAsync(TestContext.Current.CancellationToken)
        End Using
    End Function

    ' Invocations, element access, chained and parenthesized receivers, and accesses nested in object
    ' initializers are each reported once per null-conditional operator. Each report is on the first token
    ' of that operator's access: the receiver, or for a chained link the leading "." or "(" of the
    ' preceding member or argument list.
    <Theory>
    <InlineData("{|WFO3008:Parent|}?.SuspendLayout()")>
    <InlineData("Text = {|WFO3008:Parent|}?.ToString()")>
    <InlineData("Controls.Add({|WFO3008:Controls|}?(0))")>
    <InlineData("Text = {|WFO3008:Parent|}?{|WFO3008:.|}Parent?.Text")>
    <InlineData("Text = {|WFO3008:Parent|}?{|WFO3008:.|}Controls?{|WFO3008:(|}0)?.Text")>
    <InlineData("Text = {|WFO3008:(|}Parent)?.Text")>
    <InlineData("Text = {|WFO3008:(|}{|WFO3008:Parent|}?.Parent)?.Text")>
    <InlineData("Tag = {|WFO3008:Parent|}?.Controls.Count")>
    <InlineData("Controls.Add(New Button With {.Text = {|WFO3008:Parent|}?.Text})")>
    Public Async Function NullConditionalForms_ReportOncePerOperator(statement As String) As Task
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

    ' Ordinary member, invocation and element access, including casts and Me-qualified access,
    ' remains supported in InitializeComponent and reports nothing.
    <Theory>
    <InlineData("Text = Parent.Text")>
    <InlineData("Parent.SuspendLayout()")>
    <InlineData("Controls.Add(Controls(0))")>
    <InlineData("Text = Me.Parent.Parent.Text")>
    <InlineData("Text = DirectCast(Me, Control).Parent.Text")>
    <InlineData("Controls.Add(New Button With {.Text = Parent.Text})")>
    Public Async Function OrdinaryMemberAccess_NoDiagnostic(statement As String) As Task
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

    ' Null-conditional access inside single-line and multi-line lambdas is not reported again;
    ' only the enclosing lambda is reported.
    <Fact>
    Public Async Function NullConditionalInLambdas_ReportsOnlyLambda() As Task
        Dim testCase As AnalyzerTestCase = CreateTestCase("
Imports System

Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
            Dim focusParent As Action = {|WFO3010:Sub|}() Parent?.Focus()
            Dim getParentText As Func(Of String) = {|WFO3010:Function|}() Parent?.Text
            Dim suspendParent As Action = {|WFO3010:Sub|}()
                                        Parent?.SuspendLayout()
                                    End Sub
        End Sub
    End Class
End Namespace
")

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' Null-conditional access in the user partial, in other Designer members such as Dispose, and in a
    ' hand-written InitializeComponent outside a Designer file is valid user code; in the same compilation
    ' only the access inside the Designer InitializeComponent is reported.
    <Fact>
    Public Async Function NullConditionalOutsideInitializeComponent_NoDiagnostic() As Task
        Dim testCase As New AnalyzerTestCase(
            s_referenceAssemblies,
            New AnalyzerTestSource("Form1.vb", "
Imports System.Windows.Forms

Namespace Test

    Partial Class Form1
        Inherits Form

        Public Sub New()
            InitializeComponent()
            Text = Parent?.Text
        End Sub

        Private Function GetParentText() As String
            Return Parent?.Controls?(0)?.Text
        End Function
    End Class
End Namespace
"),
            New AnalyzerTestSource("Form2.vb", "
Imports System.Windows.Forms

Namespace Test

    Class Form2
        Inherits Form

        Public Sub New()
            InitializeComponent()
        End Sub

        Private Sub InitializeComponent()
            Text = Parent?.Text
        End Sub
    End Class
End Namespace
"),
            New AnalyzerTestSource("Form1.Designer.vb", "
Namespace Test

    Partial Class Form1
        Private components As System.ComponentModel.IContainer

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                components?.Dispose()
            End If

            MyBase.Dispose(disposing)
        End Sub

        Private Sub InitializeComponent()
            Text = {|WFO3008:Parent|}?.Text
        End Sub
    End Class
End Namespace
"))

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
