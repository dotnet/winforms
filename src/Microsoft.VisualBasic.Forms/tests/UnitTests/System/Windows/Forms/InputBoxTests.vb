' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Option Strict Off

Imports System.Drawing
Imports System.Threading
Imports System.Windows.Forms
Imports FluentAssertions
Imports Microsoft.VisualBasic.CompilerServices
Imports Xunit

Namespace Microsoft.VisualBasic.Forms.Tests

    ' Tests that need the dialog on screen find it in Application.OpenForms once its modal loop is running and
    ' dismiss it with the dialog's own buttons on the dialog's thread. No test sends input or activates a window.
    Public Class InputBoxTests
        Private Const HostTitle As String = "Host window title"

        <WinFormsFact>
        Public Sub VBInputBox_New_ReflectsArgumentsAndCentersWhenNoCoordinates()
            ' The dialog shows the prompt, title and default response it was created with, starts with an empty
            ' result, wires Enter/Escape to the OK/Cancel buttons and is centered on the screen when both
            ' coordinates are -1.
            Using box As New VBInputBox("Enter a value", "Dialog title", "Default response", xPos:=-1, yPos:=-1)
                Dim accessor As Object = TestAccessors.get_TestAccessor(box).Dynamic
                Dim okButton As Button = CType(accessor.OKButton, Button)
                Dim cancelButton As Button = CType(accessor.MyCancelButton, Button)

                box.Text.Should.Be("Dialog title")
                CType(accessor.Label, Label).Text.Should.Be("Enter a value")
                CType(accessor.TextBox, TextBox).Text.Should.Be("Default response")
                box.Output.Should.BeEmpty()
                box.StartPosition.Should.Be(FormStartPosition.CenterScreen)
                box.AcceptButton.Should.BeSameAs(okButton)
                box.CancelButton.Should.BeSameAs(cancelButton)
                cancelButton.DialogResult.Should.Be(DialogResult.Cancel)
                okButton.DialogResult.Should.Be(DialogResult.None)
            End Using
        End Sub

        <WinFormsTheory>
        <InlineData(100, 120, 100, 120)>
        <InlineData(-1, 120, 600, 120)>
        <InlineData(100, -1, 100, 350)>
        Public Sub VBInputBox_New_Coordinates_PositionsDialogManually(xPos As Integer, yPos As Integer, expectedX As Integer, expectedY As Integer)
            ' When at least one coordinate is supplied, the dialog is positioned manually on the desktop. A missing
            ' coordinate (-1) falls back to 600 horizontally or 350 vertically.
            Using box As New VBInputBox("Prompt", "Title", "Default", xPos, yPos)
                box.StartPosition.Should.Be(FormStartPosition.Manual)
                box.DesktopLocation.Should.Be(New Point(expectedX, expectedY))
            End Using
        End Sub

        <WinFormsFact>
        Public Sub VBInputBox_New_LongPrompt_GrowsDialogAndMovesTextBoxDown()
            ' A prompt that does not fit in the default label grows the label and the dialog by the same amount
            ' (as far as Windows allows a window to grow) and moves the response text box down so it stays below
            ' the prompt.
            Dim longPrompt As String = String.Join(vbCrLf, Enumerable.Repeat("Prompt line", 10))

            Using shortBox As New VBInputBox("Short", "Title", "Default", xPos:=-1, yPos:=-1)
                Using longBox As New VBInputBox(longPrompt, "Title", "Default", xPos:=-1, yPos:=-1)
                    Dim shortLabel As Label = CType(TestAccessors.get_TestAccessor(shortBox).Dynamic.Label, Label)
                    Dim longLabel As Label = CType(TestAccessors.get_TestAccessor(longBox).Dynamic.Label, Label)
                    Dim shortTextBox As TextBox = CType(TestAccessors.get_TestAccessor(shortBox).Dynamic.TextBox, TextBox)
                    Dim longTextBox As TextBox = CType(TestAccessors.get_TestAccessor(longBox).Dynamic.TextBox, TextBox)

                    Dim growth As Integer = longLabel.Height - shortLabel.Height
                    Dim textBoxMove As Integer = longTextBox.Top - shortTextBox.Top
                    Dim dialogGrowth As Integer = longBox.Height - shortBox.Height
                    Dim expectedDialogGrowth As Integer = Math.Min(growth, SystemInformation.MaxWindowTrackSize.Height - shortBox.Height)

                    growth.Should.BePositive()
                    textBoxMove.Should.Be(growth)
                    dialogGrowth.Should.Be(expectedDialogGrowth)
                    longTextBox.Top.Should.BeGreaterThanOrEqualTo(longLabel.Bottom)
                End Using
            End Using
        End Sub

        <WinFormsFact>
        Public Sub InputBoxHandler_StartHere_ParentWindowFails_CapturesExceptionWithoutResult()
            ' The helper used for non-STA callers never lets a failure escape its thread: it captures the
            ' exception so the caller can rethrow it, and leaves the result unset.
            Dim failure As New InvalidOperationException("Parent window failure")
            Dim parentWindow As New FailingParentWindow(failure)
            Dim handler As New InputBoxHandler("Prompt", "Title", "Default", XPos:=-1, YPos:=-1, ParentWindow:=parentWindow)
            Dim dialogWasShown As Boolean

            RunShownDialog(Sub(dialog) dialogWasShown = True, Sub() handler.StartHere())

            handler.Exception.Should.BeSameAs(failure)
            handler.Result.Should.BeNull()
            dialogWasShown.Should.BeFalse()
            parentWindow.HandleRequestThreadIds.Should.Equal(Environment.CurrentManagedThreadId)
        End Sub

        <WinFormsFact>
        Public Sub InputBoxHandler_StartHere_Accepted_ReturnsResponse()
            ' The helper shows the dialog with the prompt, title, default response, position and owner it was
            ' created with. When the dialog is accepted, the helper exposes the accepted response and no exception.
            Using owner As New Form()
                Dim handler As New InputBoxHandler("Prompt", "Title", "Default", XPos:=150, YPos:=160, ParentWindow:=owner)
                Dim observation As DialogObservation = Nothing

                RunShownDialog(
                    Sub(dialog)
                        observation = Observe(dialog)
                        Dim accessor As Object = TestAccessors.get_TestAccessor(dialog).Dynamic
                        CType(accessor.TextBox, TextBox).Text = "Accepted response"
                        CType(accessor.OKButton, Button).PerformClick()
                    End Sub,
                    Sub() handler.StartHere())

                handler.Exception.Should.BeNull()
                handler.Result.Should.Be("Accepted response")
                observation.Should.NotBeNull()
                observation.Owner.Should.BeSameAs(owner)
                observation.Title.Should.Be("Title")
                observation.Prompt.Should.Be("Prompt")
                observation.DefaultResponse.Should.Be("Default")
                observation.StartPosition.Should.Be(FormStartPosition.Manual)
                observation.DesktopLocation.Should.Be(New Point(150, 160))
            End Using
        End Sub

        <WinFormsTheory>
        <InlineData(Nothing, 1)>
        <InlineData("", 1)>
        <InlineData("Explicit title", 0)>
        Public Sub InputBox_StaCaller_ParentWindowFails_PropagatesOnCallingThread(title As String, expectedTitleRequests As Integer)
            ' On an STA caller the dialog is shown on the calling thread, so a failure from the host's parent
            ' window propagates unchanged. The host's title is only requested when no title is supplied.
            Dim failure As New InvalidOperationException("Parent window failure")
            Dim parentWindow As New FailingParentWindow(failure)
            Dim host As New InputBoxTestHost(parentWindow)
            Dim dialogWasShown As Boolean

            RunWithHost(
                host,
                Sub()
                    Dim testCode As Action =
                        Sub()
                            RunShownDialog(
                                Sub(dialog) dialogWasShown = True,
                                Sub() Global.Microsoft.VisualBasic._Interaction.InputBox("Prompt", title, "Default", -1, -1))
                        End Sub

                    testCode.Should.Throw(Of InvalidOperationException)().Which.Should.BeSameAs(failure)
                End Sub)

            dialogWasShown.Should.BeFalse()
            host.ParentWindowRequestCount.Should.Be(1)
            host.TitleRequestCount.Should.Be(expectedTitleRequests)
            parentWindow.HandleRequestThreadIds.Should.Equal(Environment.CurrentManagedThreadId)
        End Sub

        <WinFormsFact>
        Public Sub InputBox_MtaCaller_ParentWindowFails_UsesHelperThreadAndRethrows()
            ' An MTA caller cannot show the dialog itself, so InputBox shows it on a separate helper thread and
            ' rethrows any failure from that thread on the caller's thread.
            Dim failure As New InvalidOperationException("Parent window failure")
            Dim parentWindow As New FailingParentWindow(failure)
            Dim host As New InputBoxTestHost(parentWindow)
            Dim callerApartment As ApartmentState = ApartmentState.Unknown
            Dim callerThreadId As Integer
            Dim caught As Exception = Nothing
            Dim returned As Boolean
            Dim dialogWasShown As Boolean

            RunWithHost(
                host,
                Sub()
                    Dim caller As New Thread(New ThreadStart(
                        Sub()
                            callerApartment = Thread.CurrentThread.GetApartmentState()
                            callerThreadId = Environment.CurrentManagedThreadId
                            Try
                                Global.Microsoft.VisualBasic._Interaction.InputBox("Prompt", "Title", "Default", -1, -1)
                            Catch ex As Exception
                                caught = ex
                            End Try
                        End Sub)) With {.IsBackground = True}
                    caller.SetApartmentState(ApartmentState.MTA)

                    RunShownDialog(
                        Sub(dialog) dialogWasShown = True,
                        Sub()
                            caller.Start()
                            returned = JoinCaller(caller)
                        End Sub)
                End Sub)

            returned.Should.BeTrue()
            dialogWasShown.Should.BeFalse()
            callerApartment.Should.Be(ApartmentState.MTA)
            caught.Should.BeSameAs(failure)
            host.ParentWindowRequestCount.Should.Be(1)
            host.TitleRequestCount.Should.Be(0)
            parentWindow.HandleRequestThreadIds.Should.ContainSingle()
            parentWindow.HandleRequestThreadIds(0).Should.NotBe(callerThreadId)
            parentWindow.HandleRequestThreadIds(0).Should.NotBe(Environment.CurrentManagedThreadId)
        End Sub

        <WinFormsFact>
        Public Sub InputBox_MtaCaller_Accepted_ReturnsResponseFromHelperThread()
            ' For an MTA caller the dialog runs on a separate helper thread with the caller's prompt, title, default
            ' response and position. Text accepted there with the OK button is handed back to the MTA caller.
            Dim callerThreadId As Integer
            Dim dialogThreadId As Integer
            Dim observation As DialogObservation = Nothing
            Dim result As String = Nothing
            Dim caught As Exception = Nothing
            Dim returned As Boolean
            Dim dialogWasShownOnTestThread As Boolean
            Dim callbackFailure As Exception = Nothing

            Dim caller As New Thread(New ThreadStart(
                Sub()
                    callerThreadId = Environment.CurrentManagedThreadId
                    Try
                        result = Global.Microsoft.VisualBasic._Interaction.InputBox("Enter a value", "Title", "Default response", 110, 130)
                    Catch ex As Exception
                        caught = ex
                    End Try
                End Sub)) With {.IsBackground = True}
            caller.SetApartmentState(ApartmentState.MTA)

            RunWithHost(
                Nothing,
                Sub()
                    RunShownDialog(
                        Sub(dialog) dialogWasShownOnTestThread = True,
                        Sub()
                            caller.Start()
                            Try
                                Dim clicked As Boolean
                                Dim waitUntil As Date = Date.UtcNow.AddSeconds(60)
                                Do Until clicked OrElse Date.UtcNow > waitUntil OrElse caller.Join(TimeSpan.FromMilliseconds(20))
                                    Dim dialog As VBInputBox = FindShownInputBox(onCurrentThread:=False)
                                    If dialog IsNot Nothing Then
                                        Try
                                            dialog.BeginInvoke(
                                                Sub()
                                                    Try
                                                        If dialog.Visible AndAlso dialog.Modal AndAlso dialog.DialogResult = DialogResult.None Then
                                                            dialogThreadId = Environment.CurrentManagedThreadId
                                                            observation = Observe(dialog)
                                                            Dim accessor As Object = TestAccessors.get_TestAccessor(dialog).Dynamic
                                                            CType(accessor.TextBox, TextBox).Text = "Typed response"
                                                            CType(accessor.OKButton, Button).PerformClick()
                                                        End If
                                                    Catch ex As Exception
                                                        callbackFailure = ex
                                                    End Try
                                                End Sub)
                                            clicked = True
                                        Catch ex As InvalidOperationException
                                            ' The dialog lost its handle before the click was posted; look for it again.
                                        End Try
                                    End If
                                Loop
                            Finally
                                returned = JoinCaller(caller)
                            End Try
                        End Sub)
                End Sub)

            returned.Should.BeTrue()
            caught.Should.BeNull()
            callbackFailure.Should.BeNull()
            dialogWasShownOnTestThread.Should.BeFalse()
            result.Should.Be("Typed response")
            observation.Should.NotBeNull()
            observation.Owner.Should.BeNull()
            observation.Title.Should.Be("Title")
            observation.Prompt.Should.Be("Enter a value")
            observation.DefaultResponse.Should.Be("Default response")
            observation.StartPosition.Should.Be(FormStartPosition.Manual)
            observation.DesktopLocation.Should.Be(New Point(110, 130))
            dialogThreadId.Should.NotBe(0)
            dialogThreadId.Should.NotBe(callerThreadId)
            dialogThreadId.Should.NotBe(Environment.CurrentManagedThreadId)
        End Sub

        <WinFormsTheory>
        <InlineData("", Nothing, True, "Default response")>
        <InlineData("Explicit title", "Typed response", True, "Typed response")>
        <InlineData("Explicit title", "Typed response", False, "")>
        Public Sub InputBox_HostParentWindow_ShowsOwnedDialogAndReturnsResult(title As String, typedResponse As String, accept As Boolean, expectedResult As String)
            ' The dialog is owned by the host's parent window and shows the prompt, the title (from the host
            ' when none is supplied), the default response and the requested position. Clicking OK returns the
            ' response text, while clicking Cancel returns an empty string even after the text was edited.
            Using owner As New Form()
                Dim host As New InputBoxTestHost(owner)
                Dim observation As DialogObservation = Nothing
                Dim result As String = Nothing

                RunWithHost(
                    host,
                    Sub()
                        RunShownDialog(
                            Sub(dialog)
                                observation = Observe(dialog)
                                Dim accessor As Object = TestAccessors.get_TestAccessor(dialog).Dynamic
                                If typedResponse IsNot Nothing Then
                                    CType(accessor.TextBox, TextBox).Text = typedResponse
                                End If

                                CType(If(accept, accessor.OKButton, accessor.MyCancelButton), Button).PerformClick()
                            End Sub,
                            Sub() result = Global.Microsoft.VisualBasic._Interaction.InputBox("Enter a value", title, "Default response", 100, 120))
                    End Sub)

                result.Should.Be(expectedResult)
                observation.Should.NotBeNull()
                observation.Owner.Should.BeSameAs(owner)
                observation.Title.Should.Be(If(String.IsNullOrEmpty(title), HostTitle, title))
                observation.Prompt.Should.Be("Enter a value")
                observation.DefaultResponse.Should.Be("Default response")
                observation.StartPosition.Should.Be(FormStartPosition.Manual)
                observation.DesktopLocation.Should.Be(New Point(100, 120))
                host.ParentWindowRequestCount.Should.Be(1)
                host.TitleRequestCount.Should.Be(If(String.IsNullOrEmpty(title), 1, 0))
            End Using
        End Sub

        <WinFormsFact>
        Public Sub InputBox_NoHost_UsesCallingAssemblyTitleAndNoOwner()
            ' Without a host and without a title, the dialog has no owner, is titled with the name of the assembly
            ' that called InputBox and is centered on the screen. Clicking OK without editing returns the default
            ' response.
            Dim observation As DialogObservation = Nothing
            Dim result As String = Nothing

            RunWithHost(
                Nothing,
                Sub()
                    RunShownDialog(
                        Sub(dialog)
                            observation = Observe(dialog)
                            CType(TestAccessors.get_TestAccessor(dialog).Dynamic.OKButton, Button).PerformClick()
                        End Sub,
                        Sub() result = Global.Microsoft.VisualBasic._Interaction.InputBox("Enter a value", "", "Default response", -1, -1))
                End Sub)

            result.Should.Be("Default response")
            observation.Should.NotBeNull()
            observation.Owner.Should.BeNull()
            observation.Title.Should.Be(GetType(InputBoxTests).Assembly.GetName().Name)
            observation.Prompt.Should.Be("Enter a value")
            observation.StartPosition.Should.Be(FormStartPosition.CenterScreen)
        End Sub

        ' Runs showDialog and, once an InputBox dialog on this thread is visible and its modal loop is idle, passes
        ' the dialog to onShown, which is expected to close it with one of its buttons. A dialog left open by
        ' onShown, or one that cannot be reached from this thread (for example, shown on another thread) within
        ' the timeout, is cancelled so the test fails instead of hanging.
        Private Shared Sub RunShownDialog(onShown As Action(Of VBInputBox), showDialog As Action)
            Dim callbackFailure As Exception = Nothing
            Dim leftOpenByCallback As Boolean
            Dim cancelledByWatchdog As Integer
            Dim watchdogActive As Integer = 1
            Dim idle As EventHandler =
                Sub(sender As Object, e As EventArgs)
                    Dim dialog As VBInputBox = FindShownInputBox(onCurrentThread:=True)
                    If dialog Is Nothing Then
                        Return
                    End If

                    Try
                        onShown(dialog)
                    Catch ex As Exception
                        callbackFailure = ex
                    Finally
                        If dialog.DialogResult = DialogResult.None Then
                            leftOpenByCallback = True
                            dialog.DialogResult = DialogResult.Cancel
                        End If
                    End Try
                End Sub

            Dim cancelStrayDialogs As TimerCallback =
                Sub(state As Object)
                    Try
                        For Each dialog As VBInputBox In SnapshotInputBoxes()
                            If Volatile.Read(watchdogActive) = 1 AndAlso dialog.IsHandleCreated Then
                                Interlocked.Exchange(cancelledByWatchdog, 1)
                                dialog.BeginInvoke(
                                    Sub()
                                        If Volatile.Read(watchdogActive) = 1 AndAlso dialog.DialogResult = DialogResult.None Then
                                            dialog.DialogResult = DialogResult.Cancel
                                        End If
                                    End Sub)
                            End If
                        Next
                    Catch
                        ' The dialog can close or the collection can change while it is inspected; retry on the next tick.
                    End Try
                End Sub

            Dim watchdog As New Global.System.Threading.Timer(cancelStrayDialogs, Nothing, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(1))

            ' Application.OpenForms is created on first use without synchronization. Create it here, before any
            ' dialog thread starts, so a dialog cannot register in a collection that is then replaced.
            GC.KeepAlive(Application.OpenForms)
            AddHandler Application.Idle, idle
            Try
                showDialog()
            Finally
                RemoveHandler Application.Idle, idle

                ' Stop the watchdog and wait for any running tick so it cannot affect a later test.
                Volatile.Write(watchdogActive, 0)
                Using ticksDrained As New ManualResetEvent(initialState:=False)
                    If watchdog.Dispose(ticksDrained) Then
                        ticksDrained.WaitOne()
                    End If
                End Using
            End Try

            callbackFailure.Should.BeNull()
            leftOpenByCallback.Should.BeFalse()
            Volatile.Read(cancelledByWatchdog).Should.Be(0)
        End Sub

        ' Waits for an InputBox caller thread. If the first wait times out, the caller is given more time while the
        ' surrounding RunShownDialog watchdog closes any dialog it left open, and False is returned.
        Private Shared Function JoinCaller(caller As Thread) As Boolean
            If caller.Join(TimeSpan.FromSeconds(60)) Then
                Return True
            End If

            caller.Join(TimeSpan.FromSeconds(60))
            Return False
        End Function

        Private Shared Function FindShownInputBox(onCurrentThread As Boolean) As VBInputBox
            For Each dialog As VBInputBox In SnapshotInputBoxes()
                If dialog.InvokeRequired <> onCurrentThread AndAlso dialog.Modal AndAlso dialog.Visible _
                    AndAlso dialog.DialogResult = DialogResult.None Then
                    Return dialog
                End If
            Next

            Return Nothing
        End Function

        ' Application.OpenForms is changed under a lock that its enumerator does not take, so a snapshot can fail
        ' while another thread opens or closes a form. Such a failure is transient, so the snapshot is retried.
        Private Shared Function SnapshotInputBoxes() As VBInputBox()
            For attempt As Integer = 1 To 100
                Try
                    Return Application.OpenForms.OfType(Of VBInputBox)().ToArray()
                Catch ex As InvalidOperationException
                End Try
            Next

            Return Array.Empty(Of VBInputBox)()
        End Function

        Private Shared Sub RunWithHost(host As IVbHost, testCode As Action)
            Dim originalHost As IVbHost = HostServices.VBHost
            HostServices.VBHost = host
            Try
                testCode()
            Finally
                HostServices.VBHost = originalHost
            End Try
        End Sub

        Private Shared Function Observe(dialog As VBInputBox) As DialogObservation
            Dim accessor As Object = TestAccessors.get_TestAccessor(dialog).Dynamic
            Return New DialogObservation With {
                .Owner = dialog.Owner,
                .Title = dialog.Text,
                .Prompt = CType(accessor.Label, Label).Text,
                .DefaultResponse = CType(accessor.TextBox, TextBox).Text,
                .StartPosition = dialog.StartPosition,
                .DesktopLocation = dialog.DesktopLocation}
        End Function

        Private NotInheritable Class DialogObservation
            Public Property Owner As Form
            Public Property Title As String
            Public Property Prompt As String
            Public Property DefaultResponse As String
            Public Property StartPosition As FormStartPosition
            Public Property DesktopLocation As Point
        End Class

        Private NotInheritable Class InputBoxTestHost
            Implements IVbHost

            Private ReadOnly _parentWindow As IWin32Window

            Public Sub New(parentWindow As IWin32Window)
                _parentWindow = parentWindow
            End Sub

            Public Property ParentWindowRequestCount As Integer
            Public Property TitleRequestCount As Integer

            Public Function GetParentWindow() As IWin32Window Implements IVbHost.GetParentWindow
                ParentWindowRequestCount += 1
                Return _parentWindow
            End Function

            Public Function GetWindowTitle() As String Implements IVbHost.GetWindowTitle
                TitleRequestCount += 1
                Return HostTitle
            End Function
        End Class

        ' A parent window whose handle cannot be obtained. The dialog asks for it before it becomes visible,
        ' so the failure is raised without showing any window.
        Private NotInheritable Class FailingParentWindow
            Implements IWin32Window

            Private ReadOnly _failure As Exception

            Public Sub New(failure As Exception)
                _failure = failure
            End Sub

            Public ReadOnly Property HandleRequestThreadIds As New List(Of Integer)

            Public ReadOnly Property Handle As IntPtr Implements IWin32Window.Handle
                Get
                    HandleRequestThreadIds.Add(Environment.CurrentManagedThreadId)
                    Throw _failure
                End Get
            End Property
        End Class

    End Class
End Namespace
