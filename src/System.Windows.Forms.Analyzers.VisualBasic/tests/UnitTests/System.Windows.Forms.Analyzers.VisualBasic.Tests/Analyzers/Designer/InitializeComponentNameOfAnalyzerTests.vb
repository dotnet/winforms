' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Collections.Immutable
Imports System.Windows.Forms.Analyzers.Tests
Imports System.Windows.Forms.VisualBasic.Analyzers.Designer
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Testing
Imports Xunit

''' <summary>
'''  Tests the Visual Basic WinForms Designer guardrail for <c>NameOf</c> expressions in <c>InitializeComponent</c>.
''' </summary>
<ForceGC()>
<SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests require Roslyn reference assembly extraction")>
Public Class InitializeComponentNameOfAnalyzerTests

    Private Shared ReadOnly s_referenceAssemblies As ReferenceAssemblies =
        ReferenceAssemblies.Net.Net90.AddPackages(
            ImmutableArray.Create(New PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")))

    Private Const NameOfMessage As String =
        "CodeDOM cannot represent nameof in InitializeComponent; replace it with the serialized string literal"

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

    ' A single NameOf expression in InitializeComponent reports exactly one warning on the NameOf keyword,
    ' and the message tells the user to replace it with the serialized string literal.
    <Fact>
    Public Async Function NameOf_ReportsLiteralGuidanceOnKeyword() As Task
        Dim testCase As AnalyzerTestCase = CreateTestCase("
Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
            Text = {|#0:NameOf|}(Text)
        End Sub
    End Class
End Namespace
")
        testCase.ExpectedDiagnostics.Add(
            New DiagnosticResult("WFO3005", DiagnosticSeverity.Warning).
                WithLocation(0).
                WithMessage(NameOfMessage))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' Every supported NameOf operand shape, and the case-insensitive spellings of the NameOf keyword,
    ' are reported on the keyword once per expression, including constant locals and nested initializers.
    <Theory>
    <InlineData("Text = {|WFO3005:NameOf|}(Controls.Count)")>
    <InlineData("Text = {|WFO3005:NameOf|}(System.Windows.Forms.Button)")>
    <InlineData("Text = {|WFO3005:NameOf|}(InitializeComponent)")>
    <InlineData("Text = {|WFO3005:nameof|}(Text)")>
    <InlineData("Text = {|WFO3005:NAMEOF|}(Text)")>
    <InlineData("Const name As String = {|WFO3005:NameOf|}(Text)")>
    <InlineData("Text = {|WFO3005:NameOf|}(Form1) & {|WFO3005:NameOf|}(Text)")>
    <InlineData("Controls.Add(New Button With {.Name = {|WFO3005:NameOf|}(Button)})")>
    Public Async Function NameOfExpression_ReportsOncePerExpression(statement As String) As Task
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

    ' NameOf is a reserved keyword in Visual Basic, so a user method can only be named [NameOf].
    ' Calls to that method through the escaped name or a qualified name are ordinary invocations and are
    ' not reported, while the unescaped NameOf keyword is still the NameOf operator and is reported.
    <Theory>
    <InlineData("Text = [NameOf](Text)")>
    <InlineData("Text = Me.NameOf(Text)")>
    <InlineData("Text = Helpers.NameOf(Text)")>
    <InlineData("Text = {|WFO3005:NameOf|}(Text)")>
    Public Async Function UserMethodNamedNameOf_OnlyKeywordReports(statement As String) As Task
        Dim testCase As AnalyzerTestCase = CreateTestCase($"
Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
            {statement}
        End Sub
    End Class
End Namespace
")
        testCase.Sources.Add(New AnalyzerTestSource("Members.vb", "
Namespace Test

    Partial Class Form1
        Private Function [NameOf](value As String) As String
            Return value
        End Function
    End Class

    Module Helpers
        Public Function [NameOf](value As String) As String
            Return value
        End Function
    End Module
End Namespace
"))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' The replacements recommended by the diagnostic, a string literal or a call into user code,
    ' are accepted in InitializeComponent.
    <Fact>
    Public Async Function LiteralAndUserCodeReplacements_NoDiagnostic() As Task
        Dim testCase As AnalyzerTestCase = CreateTestCase("
Imports System.Windows.Forms

Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
            Button1 = New Button()
            Button1.Name = ""Button1""
            Text = GetTitle()
            Controls.Add(Button1)
        End Sub

        Private WithEvents Button1 As Button
    End Class
End Namespace
")
        testCase.Sources.Add(New AnalyzerTestSource("Title.vb", "
Namespace Test

    Partial Class Form1
        Private Function GetTitle() As String
            Return NameOf(Form1)
        End Function
    End Class
End Namespace
"))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' NameOf is only reported inside the designer-generated InitializeComponent. Other members of the
    ' Designer file and InitializeComponent overloads that the designer does not own are ignored.
    <Theory>
    <InlineData("
        Private Function Describe() As String
            Return NameOf(Text)
        End Function")>
    <InlineData("
        Private Sub InitializeComponent(value As Integer)
            Text = NameOf(value)
        End Sub")>
    <InlineData("
        Private Shared Sub InitializeComponent(value As String)
            Dim name As String = NameOf(value)
        End Sub")>
    <InlineData("
        Private ReadOnly title As String = NameOf(Form1)")>
    Public Async Function NameOfOutsideDesignerInitializeComponent_NoDiagnostic(member As String) As Task
        Dim testCase As AnalyzerTestCase = CreateTestCase($"
Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
        End Sub
{member}
    End Class
End Namespace
")

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' An InitializeComponent outside a Designer file, or in a Designer-named file of a type that is not
    ' a component, is not designer-generated code and its NameOf is not reported.
    <Theory>
    <InlineData("Form1.vb", "System.Windows.Forms.Form")>
    <InlineData("Form1.Designer.vb", "Object")>
    Public Async Function NameOfOutsideDesignerPair_NoDiagnostic(designerPath As String, baseType As String) As Task
        Dim testCase As New AnalyzerTestCase(
            s_referenceAssemblies,
            New AnalyzerTestSource("Form1.User.vb", $"
Namespace Test

    Partial Class Form1
        Inherits {baseType}
    End Class
End Namespace
"),
            New AnalyzerTestSource(designerPath, "
Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
            Dim text As String = NameOf(Form1)
        End Sub
    End Class
End Namespace
"))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' A component declared only in a Designer file has no user partial, so it is not a designer pair
    ' and its NameOf is not reported.
    <Fact>
    Public Async Function NameOfInDesignerFileWithoutUserPartial_NoDiagnostic() As Task
        Dim testCase As New AnalyzerTestCase(
            s_referenceAssemblies,
            New AnalyzerTestSource("Form1.Designer.vb", "
Namespace Test

    Partial Class Form1
        Inherits System.Windows.Forms.Form

        Private Sub InitializeComponent()
            Text = NameOf(Text)
        End Sub
    End Class
End Namespace
"))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' NameOf inside a single-line or multi-line lambda is not reported separately; only the enclosing
    ' lambda is reported, so one unsupported construct does not produce duplicate diagnostics.
    <Theory>
    <InlineData("Dim title As Func(Of String) = {|WFO3010:Function|}() NameOf(Text)")>
    <InlineData("
            Dim update As Action = {|WFO3010:Sub|}()
                                       Text = NameOf(Text)
                                   End Sub")>
    Public Async Function NameOfInsideLambda_ReportsOnlyLambda(statement As String) As Task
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

    ' The NameOf diagnostic honors analyzer configuration: it can be lowered to a suggestion or disabled.
    <Theory>
    <InlineData("suggestion", DiagnosticSeverity.Info)>
    <InlineData("none", Nothing)>
    Public Async Function NameOf_SeverityFromAnalyzerConfig(configuredSeverity As String, expectedSeverity As DiagnosticSeverity?) As Task
        Dim testCase As AnalyzerTestCase = CreateTestCase("
Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
            Text = {|#0:NameOf|}(Text)
        End Sub
    End Class
End Namespace
")
        testCase.AnalyzerConfigFiles.Add(
            (
                "/.globalconfig",
                $"
is_global = true

dotnet_diagnostic.WFO3005.severity = {configuredSeverity}
"))

        If expectedSeverity.HasValue Then
            testCase.ExpectedDiagnostics.Add(
                New DiagnosticResult("WFO3005", expectedSeverity.Value).
                    WithLocation(0).
                    WithMessage(NameOfMessage))
        End If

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
