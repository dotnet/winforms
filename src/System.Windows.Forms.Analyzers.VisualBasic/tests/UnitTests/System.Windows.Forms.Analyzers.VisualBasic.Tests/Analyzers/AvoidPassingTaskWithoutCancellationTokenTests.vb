' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Collections.Immutable
Imports System.IO
Imports System.Windows.Forms.Analyzers.Diagnostics
Imports System.Windows.Forms.VisualBasic.Analyzers.AvoidPassingTaskWithoutCancellationToken
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Testing
Imports Xunit

<ForceGC()>
<SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests hit OutOfMemoryException on x86 due to memory-mapped NuGet package extraction")>
Public Class AvoidPassingTaskWithoutCancellationTokenTests

    Private Const TestCode As String = "
Imports System
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows.Forms

Namespace VisualBasicControls

    Public Module Program

        Public Sub Main()

            Dim control As New Control()

            ' A sync Action delegate is always fine.
            Dim okAction As New Action(Sub() control.Text = ""Hello, World!"")

            ' A sync Func delegate is also fine.
            Dim okFunc As New Func(Of Integer)(Function() 42)

            ' Just a Task we will get in trouble since it's handled as a fire and forget.
            Dim notOkAsyncFunc As New Func(Of Task)(Function() 
                control.Text = ""Hello, World!""
                Return Task.CompletedTask
            End Function)

            ' A Task returning a value will also get us in trouble since it's handled as a fire and forget.
            Dim notOkAsyncFunc2 As New Func(Of Task(Of Integer))(Function() 
                control.Text = ""Hello, World!""
                Return Task.FromResult(42)
            End Function)

            ' OK.
            Dim task1 = control.InvokeAsync(okAction)

            ' Also OK.
            Dim task2 = control.InvokeAsync(okFunc)

            ' Concerning. - Most likely fire and forget by accident. We should warn about this.
            Dim task3 = control.InvokeAsync(notOkAsyncFunc, System.Threading.CancellationToken.None)

            ' Again: Concerning. - Most likely fire and forget by accident. We should warn about this.
            Dim task4 = control.InvokeAsync(notOkAsyncFunc, System.Threading.CancellationToken.None)

            ' And again concerning. - We should warn about this, too.
            Dim task5 = control.InvokeAsync(notOkAsyncFunc2, System.Threading.CancellationToken.None)

            ' This is OK, since we're passing a cancellation token.
            Dim okAsyncFunc = New Func(Of CancellationToken, ValueTask)(Function(cancellation) 
                control.Text = ""Hello, World!""
                Return ValueTask.CompletedTask
            End Function)

            ' This is also OK, again, because we're passing a cancellation token.
            Dim okAsyncFunc2 = New Func(Of CancellationToken, ValueTask(Of Integer))(Function(cancellation) 
                control.Text = ""Hello, World!""
                Return ValueTask.FromResult(42)
            End Function)

            ' And let's test that, too:
            Dim task6 = control.InvokeAsync(okAsyncFunc, System.Threading.CancellationToken.None)

            ' And that, too:
            Dim task7 = control.InvokeAsync(okAsyncFunc2, System.Threading.CancellationToken.None)

        End Sub

    End Module

End Namespace

"

    Public Shared Iterator Function GetReferenceAssemblies() As IEnumerable(Of TheoryDataRow(Of ReferenceAssemblies, String))
        Yield New TheoryDataRow(Of ReferenceAssemblies, String)(
            New ReferenceAssemblies(
                "net9.0",
                New PackageIdentity("Microsoft.NETCore.App.Ref", "9.0.0"),
                Path.Join("ref", "net9.0")).AddPackages(
                ImmutableArray.Create(New PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0"))),
            "")
        ' The latest public API surface area build from this repository.
        Yield New TheoryDataRow(Of ReferenceAssemblies, String)(
            CurrentReferences.NetCoreAppReferences, CurrentReferences.WinFormsRefPath)
    End Function


    <Theory>
    <MemberData(NameOf(GetReferenceAssemblies))>
    Public Async Function VB_AvoidPassingFuncReturningTaskWithoutCancellationAnalyzer(referenceAssemblies As ReferenceAssemblies, pathToWinFormsAssembly As String) As Task
        ' Check the original mixed callback sample against stable .NET 9 and the repository's current API.
        Assert.NotNull(referenceAssemblies)
        Assert.NotNull(pathToWinFormsAssembly)
        Assert.True(pathToWinFormsAssembly = "" Or File.Exists(pathToWinFormsAssembly))

        Dim diagnosticId As String = DiagnosticIDs.AvoidPassingFuncReturningTaskWithoutCancellationToken

        Dim testCase As New AnalyzerTestCase(
            referenceAssemblies,
            New AnalyzerTestSource("Test0.vb", TestCode)) With
            {
                .OutputKind = OutputKind.WindowsApplication
            }

        testCase.ExpectedDiagnostics.AddRange(
            {
                DiagnosticResult.CompilerWarning(diagnosticId).WithSpan(40, 25, 40, 101),
                DiagnosticResult.CompilerWarning(diagnosticId).WithSpan(43, 25, 43, 101),
                DiagnosticResult.CompilerWarning(diagnosticId).WithSpan(46, 25, 46, 102)
            })

        If pathToWinFormsAssembly <> "" Then
            testCase.AdditionalReferences.Add(pathToWinFormsAssembly)
        End If

        Dim context = AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of AvoidPassingTaskWithoutCancellationTokenAnalyzer)(testCase)

        Await context.RunAsync().ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    Public Shared Iterator Function AsyncCallbackCalls() As IEnumerable(Of TheoryDataRow(Of String, String))
        Dim returnTypes As String() = {"Task", "Task(Of Integer)", "ValueTask", "ValueTask(Of Integer)"}
        Dim calls As String() = {
            "control.InvokeAsync(callback)",
            "Me.InvokeAsync(callback, Nothing)",
            "InvokeAsync(callback, cancellationToken:=CancellationToken.None)",
            "control.InvokeAsync(Of {0})(callback, CancellationToken.None)",
            "InvokeAsync(Of {0})(callback)",
            "control.InvokeAsync(Function() callback(), Nothing)",
            "control.InvokeAsync(AddressOf GetValue, Nothing)"
        }

        For Each returnType As String In returnTypes
            For Each callExpression As String In calls
                Yield New TheoryDataRow(Of String, String)(returnType, callExpression.Replace("{0}", returnType))
            Next
        Next
    End Function

    <Theory>
    <MemberData(NameOf(AsyncCallbackCalls))>
    Public Async Function VB_AsyncCallback_ReportsSelectedSynchronousOverload(returnType As String, callExpression As String) As Task
        ' Typed callbacks and nested task assignments force the unsafe overload, including inherited calls and optional tokens.
        Dim source As String = "
Imports System
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows.Forms

Class DerivedControl
    Inherits Control

    Private Sub Run(control As Control, callback As Func(Of RETURN_TYPE))
        Dim result As Task(Of RETURN_TYPE) = {|#0:CALL_EXPRESSION|}
    End Sub

    Private Function GetValue() As RETURN_TYPE
        Throw New NotImplementedException()
    End Function
End Class
".Replace("RETURN_TYPE", returnType).Replace("CALL_EXPRESSION", callExpression)

        Dim testCase As New AnalyzerTestCase(
            CurrentReferences.NetCoreAppReferences,
            New AnalyzerTestSource("Callback.vb", source))
        testCase.AdditionalReferences.Add(CurrentReferences.WinFormsRefPath)
        testCase.ExpectedDiagnostics.Add(
            New DiagnosticResult("WFO2001", DiagnosticSeverity.Warning).WithLocation(0))

        Dim test = AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of AvoidPassingTaskWithoutCancellationTokenAnalyzer)(testCase)
        Await test.RunAsync(TestContext.Current.CancellationToken)
    End Function

    <Fact>
    Public Async Function VB_CorrectAndUnrelatedCallbacks_DoNotReport() As Task
        ' Safe async overloads, synchronous callbacks and an unrelated InvokeAsync must compile without analyzer warnings.
        Const source As String = "
Imports System
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows.Forms

Namespace Results
    Class Task
    End Class
    Class Task(Of T)
    End Class
    Structure ValueTask
    End Structure
    Structure ValueTask(Of T)
    End Structure
End Namespace

Class Other
    Public Function InvokeAsync(Of T)(callback As Func(Of T), Optional cancellationToken As CancellationToken = Nothing) As Task(Of T)
        Return Task.FromResult(callback())
    End Function

    Private Sub Run()
        Dim unrelated As Task(Of Task) = InvokeAsync(Of Task)(Function() Task.CompletedTask)
    End Sub
End Class

Class OtherControl
    Inherits Control

    Public Overloads Function InvokeAsync(Of T)(callback As Func(Of T), mode As Integer) As T
        Return callback()
    End Function

    Private Sub Run()
        Dim result As Task = InvokeAsync(Of Task)(Function() Task.CompletedTask, 0)
        Dim genericResult As ValueTask(Of Integer) = Me.InvokeAsync(Function() ValueTask.FromResult(1), 0)
    End Sub
End Class

Class DerivedControl
    Inherits Control

    Private Sub Run(control As Control, other As Other)
        Dim callback As Func(Of CancellationToken, ValueTask) = Function(token) ValueTask.CompletedTask
        Dim genericCallback As Func(Of CancellationToken, ValueTask(Of Integer)) = Function(token) ValueTask.FromResult(1)
        Dim safe As Task = control.InvokeAsync(callback)
        Dim safeExplicit As Task = InvokeAsync(callback, cancellationToken:=Nothing)
        Dim safeGeneric As Task(Of Integer) = Me.InvokeAsync(genericCallback, CancellationToken.None)
        Dim safeImplicitGeneric As Task(Of Integer) = InvokeAsync(Of Integer)(genericCallback)
        Dim sync As Task(Of Integer) = control.InvokeAsync(Function() 1)
        Dim action As Task = control.InvokeAsync(CType(Sub()
                                                      End Sub, Action), Nothing)
        Dim unrelated As Task(Of Task) = other.InvokeAsync(Function() Task.CompletedTask)
        Dim unrelatedGeneric As Task(Of ValueTask(Of Integer)) = other.InvokeAsync(Function() ValueTask.FromResult(1), Nothing)
        Dim differentName As Task(Of Task) = Task.FromResult(Task.CompletedTask)
        Dim sameName As Task(Of Results.Task) = InvokeAsync(Of Results.Task)(Function() New Results.Task())
        Dim sameGenericName As Task(Of Results.Task(Of Integer)) = InvokeAsync(Of Results.Task(Of Integer))(Function() New Results.Task(Of Integer)())
        Dim sameValueName As Task(Of Results.ValueTask) = control.InvokeAsync(Function() New Results.ValueTask())
        Dim sameGenericValueName As Task(Of Results.ValueTask(Of Integer)) = InvokeAsync(Of Results.ValueTask(Of Integer))(Function() New Results.ValueTask(Of Integer)())
    End Sub
End Class
"

        Dim testCase As New AnalyzerTestCase(
            CurrentReferences.NetCoreAppReferences,
            New AnalyzerTestSource("Callbacks.vb", source))
        testCase.AdditionalReferences.Add(CurrentReferences.WinFormsRefPath)

        Dim test = AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of AvoidPassingTaskWithoutCancellationTokenAnalyzer)(testCase)
        Await test.RunAsync(TestContext.Current.CancellationToken)
    End Function

    <Fact>
    Public Async Function VB_ConditionalCallback_ReportsInvocation() As Task
        ' A null-conditional receiver does not change the selected parameterless async callback overload.
        Const source As String = "
Imports System
Imports System.Threading.Tasks
Imports System.Windows.Forms

Class Caller
    Private Sub Run(control As Control, callback As Func(Of Task))
        Dim result As Task(Of Task) = control?{|#0:.InvokeAsync(callback)|}
    End Sub
End Class
"

        Dim testCase As New AnalyzerTestCase(
            CurrentReferences.NetCoreAppReferences,
            New AnalyzerTestSource("ConditionalCallback.vb", source))
        testCase.AdditionalReferences.Add(CurrentReferences.WinFormsRefPath)
        testCase.ExpectedDiagnostics.Add(
            New DiagnosticResult("WFO2001", DiagnosticSeverity.Warning).WithLocation(0))

        Dim test = AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of AvoidPassingTaskWithoutCancellationTokenAnalyzer)(testCase)
        Await test.RunAsync(TestContext.Current.CancellationToken)
    End Function

End Class
