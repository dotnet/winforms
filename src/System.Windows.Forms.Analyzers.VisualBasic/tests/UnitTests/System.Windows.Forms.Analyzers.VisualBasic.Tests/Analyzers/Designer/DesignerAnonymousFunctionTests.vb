' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Windows.Forms.VisualBasic.Analyzers.Designer
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Testing
Imports Xunit

''' <summary>
'''  Tests the Visual Basic designer diagnostic for anonymous functions.
''' </summary>
<ForceGC()>
Public NotInheritable Class DesignerAnonymousFunctionTests

    Private Const DefaultUserSource As String = "
Imports System.ComponentModel

Partial Class TestComponent
    Inherits Component
End Class
"

    <Fact>
    Public Function InitializeComponent_SubAndFunctionLambdas_ReportNamedHandlerGuidance() As Task
        ' Both Sub and Function forms are reported at their first token, including an Async modifier.
        Const designerSource As String = "
Option Strict On

Imports System
Imports System.ComponentModel
Imports System.Threading.Tasks

Partial Class TestComponent
    Private Sub InitializeComponent()
        Dim child As New Component()
        AddHandler child.Disposed,
            {|#0:Sub|}(sender As Object, e As EventArgs)
                GC.KeepAlive(sender)
            End Sub

        Dim getValue As Func(Of Integer) = {|#1:Function|}() 1
        Dim getValueAsync As Func(Of Task(Of Integer)) =
            {|#2:Async|} Function()
                Await Task.Yield()
                Return getValue()
            End Function
        GC.KeepAlive(getValueAsync)
    End Sub
End Class
"

        Return VerifyAsync(designerSource, {AnonymousFunctionAt(0), AnonymousFunctionAt(1), AnonymousFunctionAt(2)})
    End Function

    <Fact>
    Public Function InitializeComponent_NestedLambdas_ReportOnlyOuterLambda() As Task
        ' The inner lambda belongs to the outer Function body and must not be reported separately.
        Const designerSource As String = "
Option Strict On

Imports System

Partial Class TestComponent
    Private Sub InitializeComponent()
        Dim getValue As Func(Of Integer) =
            {|#0:Function|}()
                Dim getActualValue As Func(Of Integer) = Function() 1
                Return getActualValue()
            End Function
        GC.KeepAlive(getValue)
    End Sub
End Class
"

        Return VerifyAsync(designerSource, {AnonymousFunctionAt(0)})
    End Function

    <Fact>
    Public Function InitializeComponent_NamedHandlerAndRuntimeLambda_NoDiagnostic() As Task
        ' AddressOf is valid for a local component, and a lambda in the user partial is outside designer initialization.
        Const designerSource As String = "
Option Strict On

Imports System.ComponentModel

Partial Class TestComponent
    Private Sub InitializeComponent()
        Dim child As New Component()
        AddHandler child.Disposed, AddressOf OnChildDisposed
    End Sub
End Class
"

        Const userSource As String = "
Option Strict On

Imports System
Imports System.ComponentModel

Partial Class TestComponent
    Inherits Component

    Public Sub New()
        InitializeComponent()
    End Sub

    Private Sub OnChildDisposed(sender As Object, e As EventArgs)
        Dim getValue As Func(Of Integer) = Function() 1
        GC.KeepAlive(getValue)
    End Sub
End Class
"

        Return VerifyAsync(designerSource, Array.Empty(Of DiagnosticResult)(), userSource)
    End Function

    Private Shared Function AnonymousFunctionAt(location As Integer) As DiagnosticResult
        Return New DiagnosticResult("WFO3010", DiagnosticSeverity.Error).
            WithLocation(location).
            WithMessage("CodeDOM cannot represent lambdas in InitializeComponent; use a named method in the user partial, with Handles for designer member events or AddressOf for local component events")
    End Function

    Private Shared Function VerifyAsync(
        designerSource As String,
        expectedDiagnostics As DiagnosticResult(),
        Optional userSource As String = DefaultUserSource) As Task

        Dim testCase As New AnalyzerTestCase(
            ReferenceAssemblies.Net.Net90,
            New AnalyzerTestSource("TestComponent.vb", userSource),
            New AnalyzerTestSource("TestComponent.Designer.vb", designerSource))
        testCase.ExpectedDiagnostics.AddRange(expectedDiagnostics)

        Return AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(Of InitializeComponentAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function
End Class
