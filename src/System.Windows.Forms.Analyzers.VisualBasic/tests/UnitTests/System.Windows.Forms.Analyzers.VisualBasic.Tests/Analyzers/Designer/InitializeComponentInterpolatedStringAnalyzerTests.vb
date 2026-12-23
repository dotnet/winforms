' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Collections.Immutable
Imports System.Windows.Forms.Analyzers.Tests
Imports System.Windows.Forms.VisualBasic.Analyzers.Designer
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Testing
Imports Xunit

''' <summary>
'''  Tests the Visual Basic WinForms Designer guardrail for interpolated strings in <c>InitializeComponent</c>.
''' </summary>
<ForceGC()>
<SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests require Roslyn reference assembly extraction")>
Public Class InitializeComponentInterpolatedStringAnalyzerTests

    Private Shared ReadOnly s_referenceAssemblies As ReferenceAssemblies =
        ReferenceAssemblies.Net.Net90.AddPackages(
            ImmutableArray.Create(New PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")))

    Private Const InterpolatedStringMessage As String =
        "CodeDOM cannot represent interpolated strings in InitializeComponent; use the serialized string literal or a supported resource lookup"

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

    ' A single interpolated string in InitializeComponent reports exactly one warning on its opening $" token,
    ' and the message tells the user to use the serialized string literal or a resource lookup instead.
    <Fact>
    Public Async Function InterpolatedString_ReportsLiteralGuidanceOnOpeningToken() As Task
        Dim testCase As AnalyzerTestCase = CreateTestCase("
Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
            Text = {|#0:$""|}Name: {Name}""
        End Sub
    End Class
End Namespace
")
        testCase.ExpectedDiagnostics.Add(
            New DiagnosticResult("WFO3009", DiagnosticSeverity.Warning).
                WithLocation(0).
                WithMessage(InterpolatedStringMessage))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' Every Visual Basic interpolated string form is reported once on its opening $" token, whether it has
    ' no holes, escaped quotes or braces, alignment and format clauses, converts to FormattableString or sits
    ' inside an object initializer. Plain string literals inside interpolation holes do not add reports, and
    ' each of two concatenated strings is reported.
    <Theory>
    <InlineData("Text = {|WFO3009:$""|}plain""")>
    <InlineData("Text = {|WFO3009:$""|}say """"hi"""" {Name}""")>
    <InlineData("Text = {|WFO3009:$""|}{{literal}} {Name}""")>
    <InlineData("Text = {|WFO3009:$""|}{Controls.Count,5:D3}""")>
    <InlineData("Text = {|WFO3009:$""|}{String.Concat(""a"", ""b"")}""")>
    <InlineData("Text = {|WFO3009:$""|}{Name}"" & {|WFO3009:$""|}{Controls.Count}""")>
    <InlineData("Dim formattable As System.FormattableString = {|WFO3009:$""|}{Name}"" : Text = formattable.Format")>
    <InlineData("Controls.Add(New Button With {.Text = {|WFO3009:$""|}{Name}""})")>
    Public Async Function InterpolatedStringForms_ReportOncePerString(statement As String) As Task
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

    ' An interpolated string nested inside another interpolation hole is a separate unsupported expression,
    ' so the outer and inner strings each produce exactly one warning on their own opening token.
    <Fact>
    Public Async Function NestedInterpolatedString_ReportsOuterAndInnerOnce() As Task
        Dim testCase As AnalyzerTestCase = CreateTestCase("
Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
            Text = {|#0:$""|}outer {{|#1:$""|}inner {Name}""}""
        End Sub
    End Class
End Namespace
")
        testCase.ExpectedDiagnostics.Add(
            New DiagnosticResult("WFO3009", DiagnosticSeverity.Warning).
                WithLocation(0).
                WithMessage(InterpolatedStringMessage))
        testCase.ExpectedDiagnostics.Add(
            New DiagnosticResult("WFO3009", DiagnosticSeverity.Warning).
                WithLocation(1).
                WithMessage(InterpolatedStringMessage))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' Ordinary string literals remain valid in InitializeComponent, including literals that contain braces
    ' or $" text, concatenation and String.Format calls.
    <Theory>
    <InlineData("Text = ""Name: {Name}""")>
    <InlineData("Text = ""$""""{Name}""""""")>
    <InlineData("Text = ""Name: "" & Name")>
    <InlineData("Text = String.Format(""{0}: {1}"", Name, Controls.Count)")>
    Public Async Function PlainStringLiteral_NoDiagnostic(statement As String) As Task
        Dim testCase As AnalyzerTestCase = CreateTestCase($"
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

    ' Interpolated strings are reported only in the Designer InitializeComponent. User code, the Designer
    ' Dispose method, a non-component type in a .Designer.vb file and an InitializeComponent declared in a
    ' user code file remain valid, while the interpolated strings in the Designer InitializeComponent of a
    ' form and of a non-control component in the same compilation are each reported once.
    <Fact>
    Public Async Function InterpolatedString_ReportsOnlyInDesignerInitializeComponent() As Task
        Dim testCase As New AnalyzerTestCase(
            s_referenceAssemblies,
            New AnalyzerTestSource("Form1.vb", "
Imports System.Windows.Forms

Namespace Test

    Partial Class Form1
        Inherits Form

        Public Sub New()
            InitializeComponent()
            Text = $""{Name} (user)""
        End Sub

        Private Function BuildCaption() As String
            Return $""{Name}: {Controls.Count}""
        End Function
    End Class
End Namespace
"),
            New AnalyzerTestSource("Form1.Designer.vb", "
Namespace Test

    Partial Class Form1
        Protected Overrides Sub Dispose(disposing As Boolean)
            Text = $""Disposing {Name}""
            MyBase.Dispose(disposing)
        End Sub

        Private Sub InitializeComponent()
            Text = BuildCaption()
            Name = {|WFO3009:$""|}Form{Controls.Count}""
        End Sub
    End Class
End Namespace
"),
            New AnalyzerTestSource("Model.vb", "
Namespace Test

    Partial Class Model
        Public Property Value As String
    End Class
End Namespace
"),
            New AnalyzerTestSource("Model.Designer.vb", "
Namespace Test

    Partial Class Model
        Private Sub InitializeComponent()
            Value = $""{Value}!""
        End Sub
    End Class
End Namespace
"),
            New AnalyzerTestSource("Widget.vb", "
Namespace Test

    Partial Class Widget
        Inherits System.ComponentModel.Component

        Private Property Value As String

        Private Sub InitializeComponent()
            Value = $""{Site}""
        End Sub
    End Class
End Namespace
"),
            New AnalyzerTestSource("Worker.vb", "
Namespace Test

    Partial Class Worker
        Inherits System.ComponentModel.Component

        Private Property Value As String
    End Class
End Namespace
"),
            New AnalyzerTestSource("Worker.Designer.vb", "
Namespace Test

    Partial Class Worker
        Private Sub InitializeComponent()
            Value = {|WFO3009:$""|}{Site}""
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
