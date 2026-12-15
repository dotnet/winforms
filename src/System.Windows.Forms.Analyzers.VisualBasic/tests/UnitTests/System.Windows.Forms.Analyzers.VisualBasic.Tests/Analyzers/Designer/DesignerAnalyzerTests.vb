' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Collections.Immutable
Imports System.IO
Imports System.Windows.Forms.Analyzers.Tests
Imports System.Windows.Forms.VisualBasic.Analyzers.Designer
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Testing
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Xunit

''' <summary>
'''  Tests the Visual Basic WinForms Designer guardrails.
''' </summary>
<ForceGC()>
<SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests require Roslyn reference assembly extraction")>
Public Class DesignerAnalyzerTests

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

    Private Shared ReadOnly s_windowsDesktopReferences As ReferenceAssemblies =
        ReferenceAssemblies.Net.Net90.AddPackages(
            ImmutableArray.Create(New PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")))

    <Fact>
    Public Async Function InitializeComponent_ValidGeneratedCode_NoDiagnostic() As Task
        Const designerSource As String = "
Imports System.ComponentModel
Imports System.Windows.Forms

Namespace Test

    Partial Class Form1
        Private components As IContainer

        Protected Overrides Sub Dispose(disposing As Boolean)
            components?.Dispose()
            MyBase.Dispose(disposing)
        End Sub

        Private Sub InitializeComponent()
            Button1 = New Button()
            Controls.Add(Button1)
        End Sub

        Private WithEvents Button1 As Button
    End Class
End Namespace
"

        Dim testCase As AnalyzerTestCase = CreateTestCase(designerSource)

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of DesignerFileStructureAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    <Fact>
    Public Async Function InitializeComponent_ControlFlow_ReportsDiagnostics() As Task
        Const designerSource As String = "
Imports System.Windows.Forms

Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
            {|WFO3000:For|} i As Integer = 0 To Controls.Count
            Next

            {|WFO3000:For|} Each control As Control In Controls
            Next

            {|WFO3000:While|} DesignMode
            End While

            {|WFO3000:Do|}
            Loop While DesignMode

            {|WFO3000:If|} DesignMode Then
            End If

            {|WFO3000:If|} DesignMode Then Text = Name

            {|WFO3000:Select|} Case Controls.Count
            End Select

            {|WFO3000:GoTo|} Done
Done:
            {|WFO3000:Try|}
            Catch
            End Try

            {|WFO3000:SyncLock|} Me
            End SyncLock
        End Sub
    End Class
End Namespace
"

        Dim testCase As AnalyzerTestCase = CreateTestCase(designerSource)

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    <Fact>
    Public Async Function InitializeComponent_CodeDomUnsupportedExpressions_ReportDiagnostics() As Task
        Const designerSource As String = "
Imports System
Imports System.Windows.Forms

Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
            Dim name As String = {|WFO3005:NameOf|}(Form1)
            Dim text As String = {|WFO3009:$""|}{name}: {Controls.Count}""
            Dim handler As EventHandler = {|WFO3010:Sub|}(sender, e) Text = text
            Dim value As Object = {|WFO3007:If|}(Tag, Me)
            Dim control As Control = {|WFO3008:Parent|}?.Parent
            Dim count As Integer = {|WFO3006:If|}(DesignMode, 0, Controls.Count)
        End Sub
    End Class
End Namespace
"

        Dim testCase As AnalyzerTestCase = CreateTestCase(designerSource)

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    <Fact>
    Public Async Function DesignerMembers_ReportStructuralDiagnostics() As Task
        Const designerSource As String = "
Imports System
Imports System.Windows.Forms

Namespace Test

    Partial Class Form1
        Private WithEvents Button1 As Button

        Private Sub InitializeComponent()
            Button1 = New Button()
        End Sub

        Public Property {|WFO3001:Value|} As Integer
        Public Event {|WFO3003:Changed|} As EventHandler
        Public Delegate Sub {|WFO3003:Callback|}()
    End Class
End Namespace
"

        Dim testCase As AnalyzerTestCase = CreateTestCase(designerSource)
        testCase.ExpectedDiagnostics.Add(
            New DiagnosticResult("WFO3002", Microsoft.CodeAnalysis.DiagnosticSeverity.Warning).
                WithSpan("/0/Form1.Designer.vb", 8, 28, 8, 35).
                WithArguments("Button1"))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of DesignerFileStructureAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    <Fact>
    Public Async Function MainFileField_ReferencedByInitializeComponent_ReportsDiagnostic() As Task
        Const mainSource As String = "
Imports System.Windows.Forms

Namespace Test

    Partial Class Form1
        Inherits Form

        Private WithEvents {|WFO3002:Button1|} As Button

        Public Sub New()
            InitializeComponent()
        End Sub
    End Class
End Namespace
"

        Const designerSource As String = "
Imports System.Windows.Forms

Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
            Button1 = New Button()
            Controls.Add(Button1)
        End Sub
    End Class
End Namespace
"

        Dim testCase As New AnalyzerTestCase(
            ReferenceAssemblies.Net.Net90Windows,
            New AnalyzerTestSource("Form1.vb", mainSource),
            New AnalyzerTestSource("Form1.Designer.vb", designerSource))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of DesignerFileStructureAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    <Fact>
    Public Async Function DesignerFile_MalformedMembers_ReportUnexpectedMember() As Task
        Const designerSource As String = "
Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
        End Sub

        Private Sub {|WFO3001:Dispose|}(disposing As Integer)
        End Sub
    End Class
End Namespace
"

        Dim testCase As AnalyzerTestCase = CreateTestCase(designerSource)

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of DesignerFileStructureAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    <Fact>
    Public Async Function UnrelatedDesignerNamedFile_NoDiagnostic() As Task
        Const mainSource As String = "
Namespace Test

    Partial Class Model
    End Class
End Namespace
"

        Const designerSource As String = "
Namespace Test

    Partial Class Model
        Private Sub InitializeComponent()
            If True Then
            End If
        End Sub

        Public Property Value As Integer
    End Class
End Namespace
"

        Dim testCase As New AnalyzerTestCase(
            ReferenceAssemblies.Net.Net90Windows,
            New AnalyzerTestSource("Model.vb", mainSource),
            New AnalyzerTestSource("Model.Designer.vb", designerSource))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of DesignerFileStructureAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' Scenario: Guardrail diagnostics are emitted only for a matching designer file, regardless of suffix casing.
    <Theory>
    <InlineData("Form1.Designer.vb", True)>
    <InlineData("Form1.dEsIgNeR.vB", True)>
    <InlineData("Form1.generated.vb", False)>
    <InlineData("Form1.Designer.generated.vb", False)>
    Public Async Function DesignerPair_FileNameControlsDiagnostic(path As String, expected As Boolean) As Task
        Dim token As String = If(expected, "{|#0:If|}", "If")
        Dim designerSource As String = $"
Namespace Test
    Partial Class Form1
        Private Sub InitializeComponent()
            {token} DesignMode Then
            End If
        End Sub
    End Class
End Namespace
"
        Dim testCase As New AnalyzerTestCase(
            ReferenceAssemblies.Net.Net90Windows,
            New AnalyzerTestSource("Form1.vb", MainSource),
            New AnalyzerTestSource(path, designerSource))

        If expected Then
            testCase.ExpectedDiagnostics.Add(
                New DiagnosticResult("WFO3000", Microsoft.CodeAnalysis.DiagnosticSeverity.Error).
                    WithLocation(0).
                    WithArguments("If statement"))
        End If

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' Scenario: Analyzer configuration changes the severity of a diagnostic for a valid designer pair.
    <Theory>
    <InlineData("warning", Microsoft.CodeAnalysis.DiagnosticSeverity.Warning)>
    <InlineData("error", Microsoft.CodeAnalysis.DiagnosticSeverity.Error)>
    Public Async Function DesignerPair_DiagnosticSeverityFollowsConfiguration(
        severity As String, expected As Microsoft.CodeAnalysis.DiagnosticSeverity) As Task
        Dim testCase As AnalyzerTestCase = CreateTestCase(
            "
Namespace Test
    Partial Class Form1
        Private Sub InitializeComponent()
            {|#0:If|} DesignMode Then
            End If
        End Sub
    End Class
End Namespace
")
        testCase.AnalyzerConfigFiles.Add(
            ("/.globalconfig", $"is_global = true{vbLf}dotnet_diagnostic.WFO3000.severity = {severity}{vbLf}"))
        testCase.ExpectedDiagnostics.Add(
            New DiagnosticResult("WFO3000", expected).WithLocation(0).WithArguments("If statement"))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    ' Scenario: Shipped VB form and control-library templates remain valid designer pairs with project imports.
    <Theory>
    <InlineData("WinFormsApplication-VisualBasic", "Form1")>
    <InlineData("WinFormsControlLibrary-VisualBasic", "UserControl1")>
    Public Async Function ProjectTemplate_DesignerPairHasNoDiagnostics(template As String, typeName As String) As Task
        Dim folder As String = Path.Combine(
            CurrentReferences.RepoRootPath, "pkg", "Microsoft.Dotnet.WinForms.ProjectTemplates", "content", template)
        Dim mainName As String = $"{typeName}.vb"
        Dim designerName As String = $"{typeName}.Designer.vb"
        Dim designerSource As String = File.ReadAllText(Path.Combine(folder, designerName))
        Dim testCase As New AnalyzerTestCase(
            ReferenceAssemblies.Net.Net90Windows,
            New AnalyzerTestSource(mainName, File.ReadAllText(Path.Combine(folder, mainName))),
            New AnalyzerTestSource(designerName, designerSource))
        Dim globalImports As GlobalImport() = {
            GlobalImport.Parse("System.Data"),
            GlobalImport.Parse("System.Drawing"),
            GlobalImport.Parse("System.Windows.Forms")
        }

        Dim initializerTest = AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(Of InitializeComponentAnalyzer)(testCase)
        initializerTest.SolutionTransforms.Add(
            Function(solution, projectId) solution.WithProjectCompilationOptions(
                projectId,
                DirectCast(solution.GetProject(projectId).CompilationOptions, VisualBasicCompilationOptions).
                    WithGlobalImports(globalImports)))
        Await initializerTest.RunAsync(TestContext.Current.CancellationToken)

        Dim structureTest = AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(Of DesignerFileStructureAnalyzer)(testCase)
        structureTest.SolutionTransforms.Add(
            Function(solution, projectId) solution.WithProjectCompilationOptions(
                projectId,
                DirectCast(solution.GetProject(projectId).CompilationOptions, VisualBasicCompilationOptions).
                    WithGlobalImports(globalImports)))
        Await structureTest.RunAsync(TestContext.Current.CancellationToken)

        Dim eventTest = AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(Of DesignerEventAnalyzer)(testCase)
        eventTest.SolutionTransforms.Add(
            Function(solution, projectId) solution.WithProjectCompilationOptions(
                projectId,
                DirectCast(solution.GetProject(projectId).CompilationOptions, VisualBasicCompilationOptions).
                    WithGlobalImports(globalImports)))
        Await eventTest.RunAsync(TestContext.Current.CancellationToken)

        Const initialization As String = "components = New System.ComponentModel.Container()"
        Dim insertionIndex As Integer = designerSource.IndexOf(initialization, StringComparison.Ordinal)
        Assert.True(insertionIndex >= 0)
        testCase.Sources(1) = New AnalyzerTestSource(
            designerName, designerSource.Insert(insertionIndex, "{|#0:If|} DesignMode Then" & vbLf & "End If" & vbLf))
        testCase.ExpectedDiagnostics.Add(
            New DiagnosticResult("WFO3000", Microsoft.CodeAnalysis.DiagnosticSeverity.Error).
                WithLocation(0).
                WithArguments("If statement"))
        Dim sentinelTest = AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(Of InitializeComponentAnalyzer)(testCase)
        sentinelTest.SolutionTransforms.Add(
            Function(solution, projectId) solution.WithProjectCompilationOptions(
                projectId,
                DirectCast(solution.GetProject(projectId).CompilationOptions, VisualBasicCompilationOptions).
                    WithGlobalImports(globalImports)))
        Await sentinelTest.RunAsync(TestContext.Current.CancellationToken)
    End Function

    <Fact>
    Public Async Function InitializeComponent_DiagnosticSuppressedByAnalyzerConfig() As Task
        Const designerSource As String = "
Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
            If DesignMode Then
            End If
        End Sub
    End Class
End Namespace
"

        Dim testCase As AnalyzerTestCase = CreateTestCase(designerSource)
        testCase.AnalyzerConfigFiles.Add(
            (
                "/.globalconfig",
                "
is_global = true

dotnet_diagnostic.WFO3000.severity = none
"))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    Private Shared Function CreateTestCase(designerSource As String) As AnalyzerTestCase
        Return New AnalyzerTestCase(
            ReferenceAssemblies.Net.Net90Windows,
            New AnalyzerTestSource("Form1.vb", MainSource),
            New AnalyzerTestSource("Form1.Designer.vb", designerSource))
    End Function

    <Theory>
    <InlineData("InitializeComponent")>
    <InlineData("initializecomponent")>
    <InlineData("INITIALIZECOMPONENT()")>
    Public Async Function InitializeComponent_OptionalSyntax_ReportsControlFlow(declaration As String) As Task
        Dim testCase As AnalyzerTestCase = CreateTestCase(
            $"
Namespace Test
    Partial Class Form1
        Private Sub {declaration}
            {{|WFO3000:If|}} True Then
            End If
        End Sub
    End Class
End Namespace
")

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)

        Dim structureCase As AnalyzerTestCase = CreateTestCase(
            testCase.Sources(1).Source.Replace("{|WFO3000:If|}", "If"))
        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of DesignerFileStructureAnalyzer)(structureCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    <Theory>
    <InlineData("System.ComponentModel.Component", True)>
    <InlineData("ActualComponent", True)>
    <InlineData("DerivedComponent", True)>
    <InlineData("Other.Component", False)>
    <InlineData("Other.Control", False)>
    Public Async Function DesignerType_UsesFrameworkIdentity(baseType As String, expected As Boolean) As Task
        Dim condition As String = If(expected, "{|WFO3000:If|}", "If")
        Dim testCase As New AnalyzerTestCase(
            ReferenceAssemblies.Net.Net90Windows,
            New AnalyzerTestSource("Form1.vb", $"
Imports ActualComponent = System.ComponentModel.Component
Class DerivedComponent
    Inherits ActualComponent
End Class
Namespace Other
    Class Component
    End Class
    Class Control
    End Class
End Namespace
Partial Class Form1
    Inherits {baseType}
End Class
"),
            New AnalyzerTestSource("Form1.Designer.vb", $"
Partial Class Form1
    Private Sub InitializeComponent()
        {condition} True Then
        End If
    End Sub
End Class
"))
        Dim test = AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(Of InitializeComponentAnalyzer)(testCase)
        test.SolutionTransforms.Add(
            Function(solution, projectId) solution.WithProjectCompilationOptions(
                projectId,
                DirectCast(solution.GetProject(projectId).CompilationOptions,
                    Microsoft.CodeAnalysis.VisualBasic.VisualBasicCompilationOptions).WithRootNamespace("TestRoot")))

        Await test.RunAsync(TestContext.Current.CancellationToken)
    End Function

    <Fact>
    Public Async Function InitializeComponent_UsingAndAwait_ReportDiagnostics() As Task
        Dim testCase As AnalyzerTestCase = CreateTestCase(
            "
Namespace Test
    Partial Class Form1
        Private Async Sub InitializeComponent()
            {|WFO3000:Using|} component As New System.ComponentModel.Component()
            End Using
            {|WFO3000:Await|} System.Threading.Tasks.Task.CompletedTask
        End Sub
    End Class
End Namespace
")
        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    <Fact>
    Public Async Function DesignerMembers_EventAndDelegateForms_ReportEventOrDelegateDiagnostic() As Task
        ' Every event and delegate form declared directly in the guarded Designer partial is reported once
        ' as WFO3003 at its name with the matching kind, while other unexpected members stay WFO3001 and
        ' declarations nested in an unguarded type or outside the class are not reported.
        Const mainSource As String = "
Imports System
Imports System.Windows.Forms

Namespace Test

    Interface INotifier
        Event Notified As EventHandler
    End Interface

    Partial Class Form1
        Inherits Form
        Implements INotifier

        Public Sub New()
            InitializeComponent()
        End Sub
    End Class
End Namespace
"

        Const designerSource As String = "
Imports System

Namespace Test

    Delegate Sub NamespaceCallback()

    Partial Class Form1
        Private Sub InitializeComponent()
        End Sub

        Public Shared Event {|#0:SharedChanged|} As EventHandler
        Public Event {|#1:Moved|}(x As Integer)

        Public Custom Event {|#2:Custom|} As EventHandler
            AddHandler(value As EventHandler)
            End AddHandler
            RemoveHandler(value As EventHandler)
            End RemoveHandler
            RaiseEvent(sender As Object, e As EventArgs)
            End RaiseEvent
        End Event

        Public Event {|#3:Notified|} As EventHandler Implements INotifier.Notified
        Public Delegate Function {|#4:Factory|}(Of T)(value As Integer) As T
        Public Property {|#5:Value|} As Integer

        Private Class {|#6:Nested|}
            Public Event NestedChanged As EventHandler
            Public Delegate Sub NestedCallback()
        End Class
    End Class
End Namespace
"

        Dim testCase As New AnalyzerTestCase(
            s_windowsDesktopReferences,
            New AnalyzerTestSource("Form1.vb", mainSource),
            New AnalyzerTestSource("Form1.Designer.vb", designerSource))
        testCase.ExpectedDiagnostics.AddRange(
        {
            EventOrDelegate(0, "Event", "SharedChanged"),
            EventOrDelegate(1, "Event", "Moved"),
            EventOrDelegate(2, "Event", "Custom"),
            EventOrDelegate(3, "Event", "Notified"),
            EventOrDelegate(4, "Delegate", "Factory"),
            New DiagnosticResult("WFO3001", DiagnosticSeverity.Error).WithLocation(5).WithArguments("Value"),
            New DiagnosticResult("WFO3001", DiagnosticSeverity.Error).WithLocation(6).WithArguments("Nested")
        })

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(Of DesignerFileStructureAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    <Fact>
    Public Async Function UserCode_EventAndDelegateDeclarations_NoDiagnostic() As Task
        ' Events and delegates declared in user-code partials of a guarded Designer type are legal; only the
        ' declaration placed in the Designer partial is reported.
        Const mainSource As String = "
Imports System
Imports System.Windows.Forms

Namespace Test

    Partial Class Form1
        Inherits Form

        Public Sub New()
            InitializeComponent()
        End Sub

        Public Event Changed As EventHandler
        Public Shared Event SharedChanged As EventHandler
        Public Event Moved(x As Integer)

        Public Custom Event Custom As EventHandler
            AddHandler(value As EventHandler)
            End AddHandler
            RemoveHandler(value As EventHandler)
            End RemoveHandler
            RaiseEvent(sender As Object, e As EventArgs)
            End RaiseEvent
        End Event

        Public Delegate Function Factory(Of T)(value As Integer) As T
    End Class
End Namespace
"

        Const eventsSource As String = "
Imports System

Namespace Test

    Partial Class Form1
        Public Event Closed As EventHandler
        Public Delegate Sub Callback()
    End Class
End Namespace
"

        Const designerSource As String = "
Imports System

Namespace Test

    Partial Class Form1
        Private Sub InitializeComponent()
        End Sub

        Public Event {|#0:DesignerChanged|} As EventHandler
    End Class
End Namespace
"

        Dim testCase As New AnalyzerTestCase(
            s_windowsDesktopReferences,
            New AnalyzerTestSource("Form1.vb", mainSource),
            New AnalyzerTestSource("Form1.Events.vb", eventsSource),
            New AnalyzerTestSource("Form1.Designer.vb", designerSource))
        testCase.ExpectedDiagnostics.Add(EventOrDelegate(0, "Event", "DesignerChanged"))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(Of DesignerFileStructureAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    <Theory>
    <InlineData("Form1.vb", "Form1.designer.vb", "Inherits System.Windows.Forms.Form", "Sub InitializeComponent()", True)>
    <InlineData("Form1.vb", "Form1.g.vb", "Inherits System.Windows.Forms.Form", "Sub InitializeComponent()", False)>
    <InlineData("Form1.vb", "Form1.Designer.vb", "", "Sub InitializeComponent()", False)>
    <InlineData("Form1.vb", "Form1.Designer.vb", "Inherits System.Windows.Forms.Form", "Sub InitializeComponent(value As Integer)", False)>
    <InlineData("Form1.vb", "Form1.Designer.vb", "Inherits System.Windows.Forms.Form", "Shared Sub InitializeComponent()", False)>
    <InlineData("Form1.vb", "Form1.Designer.vb", "Inherits System.Windows.Forms.Form", "Sub InitializeComponent(Of T)()", False)>
    <InlineData(Nothing, "Form1.Designer.vb", "Inherits System.Windows.Forms.Form", "Sub InitializeComponent()", False)>
    Public Async Function EventAndDelegate_DesignerPairGuards_ReportOnlyForGuardedType(
        userPath As String,
        designerPath As String,
        baseClause As String,
        initializeComponent As String,
        expected As Boolean) As Task
        ' Event and delegate declarations are reported only when the file name (case-insensitively), the
        ' component base type, a separate user partial and a valid InitializeComponent identify a Designer pair.
        Dim designerBaseClause As String = If(userPath Is Nothing, baseClause, "")
        Dim eventName As String = If(expected, "{|#0:Changed|}", "Changed")
        Dim delegateName As String = If(expected, "{|#1:Callback|}", "Callback")

        Dim testCase As New AnalyzerTestCase(
            s_windowsDesktopReferences,
            New AnalyzerTestSource(designerPath, $"
Namespace Test
    Partial Class Form1
        {designerBaseClause}

        Private {initializeComponent}
        End Sub

        Public Event {eventName} As System.EventHandler
        Public Delegate Sub {delegateName}()
    End Class
End Namespace
"))

        If userPath IsNot Nothing Then
            testCase.Sources.Add(New AnalyzerTestSource(userPath, $"
Namespace Test
    Partial Class Form1
        {baseClause}
    End Class
End Namespace
"))
        End If

        If expected Then
            testCase.ExpectedDiagnostics.AddRange(
            {
                EventOrDelegate(0, "Event", "Changed"),
                EventOrDelegate(1, "Delegate", "Callback")
            })
        End If

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(Of DesignerFileStructureAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    <Fact>
    Public Async Function EventAndDelegate_InitializeComponentOnlyInUserCode_NoDiagnostic() As Task
        ' A Designer-named partial is not guarded when the only valid InitializeComponent is declared in
        ' user code, so its event and delegate declarations are not reported.
        Dim testCase As New AnalyzerTestCase(
            s_windowsDesktopReferences,
            New AnalyzerTestSource("Form1.vb", "
Namespace Test
    Partial Class Form1
        Inherits System.Windows.Forms.Form

        Private Sub InitializeComponent()
        End Sub
    End Class
End Namespace
"),
            New AnalyzerTestSource("Form1.Designer.vb", "
Namespace Test
    Partial Class Form1
        Public Event Changed As System.EventHandler
        Public Delegate Sub Callback()
    End Class
End Namespace
"))

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(Of DesignerFileStructureAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    Private Shared Function EventOrDelegate(location As Integer, kind As String, name As String) As DiagnosticResult
        Return New DiagnosticResult("WFO3003", DiagnosticSeverity.Error).
            WithLocation(location).
            WithArguments(kind, name)
    End Function
End Class
