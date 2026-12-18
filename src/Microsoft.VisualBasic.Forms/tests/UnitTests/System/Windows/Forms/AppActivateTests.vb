' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Drawing
Imports System.Text
Imports System.Windows.Forms
Imports FluentAssertions
Imports Microsoft.DotNet.RemoteExecutor
Imports Xunit

Imports VbNativeMethods = Microsoft.VisualBasic.CompilerServices.NativeMethods
Imports VbNativeTypes = Microsoft.VisualBasic.CompilerServices.NativeTypes
Imports VbSafeNativeMethods = Microsoft.VisualBasic.CompilerServices.SafeNativeMethods

Namespace Microsoft.VisualBasic.Forms.Tests

    ' Every window these tests expect to be activated is created on the test thread with a unique title. AppActivate
    ' finishes with SetFocus, which takes effect on the calling thread even when the process is not allowed to take
    ' the foreground, so the chosen window is observed through ContainsFocus instead of the shared foreground window.
    ' Where the choice depends on z-order or window ownership, the test first verifies that only its own windows can
    ' be chosen, so a failed precondition stops the test before anything is activated.
    Public Class AppActivateTests

        <WinFormsFact>
        Public Sub AppActivate_ExactTitle_FocusesWindowWithThatTitle()
            ' A window whose title matches exactly is chosen even when another window whose title merely starts with
            ' the same text is higher in the z-order and currently focused.
            Dim title As String = GetUniqueText()
            Using target As Form = ShowForm(title), decoy As Form = ShowForm($"{title} decoy")
                FocusDecoy(decoy)

                Interaction.AppActivate(title)

                target.ContainsFocus.Should.BeTrue()
                decoy.ContainsFocus.Should.BeFalse()
            End Using
        End Sub

        <WinFormsFact>
        Public Sub AppActivate_TitlePrefixInDifferentCase_FocusesWindowStartingWithTitle()
            ' Without an exact match, a window whose title starts with the requested text, compared ignoring case, is
            ' chosen before a window whose title only ends with that text.
            Dim title As String = GetUniqueText()
            Using target As Form = ShowForm($"{title} start"), decoy As Form = ShowForm($"end {title}")
                FocusDecoy(decoy)

                Interaction.AppActivate(title.ToUpperInvariant())

                target.ContainsFocus.Should.BeTrue()
                decoy.ContainsFocus.Should.BeFalse()
            End Using
        End Sub

        <WinFormsFact>
        Public Sub AppActivate_TitleSuffixInDifferentCase_FocusesWindowEndingWithTitle()
            ' When no title matches exactly or starts with the requested text, a window whose title ends with that
            ' text, compared ignoring case, is chosen.
            Dim title As String = GetUniqueText()
            Using target As Form = ShowForm($"end {title}"), decoy As Form = ShowForm(GetUniqueText())
                FocusDecoy(decoy)

                Interaction.AppActivate(title.ToUpperInvariant())

                target.ContainsFocus.Should.BeTrue()
                decoy.ContainsFocus.Should.BeFalse()
            End Using
        End Sub

        <WinFormsFact>
        Public Sub AppActivate_TitleOfDisabledWindow_FocusesItsEnabledOwnedWindow()
            ' A matching window that is disabled, for example while it shows a modal dialog, cannot take input, so
            ' the enabled and visible window it owns is focused instead.
            Dim title As String = GetUniqueText()
            Using owner As Form = ShowForm(title, enabled:=False),
                owned As Form = ShowForm(GetUniqueText(), owner:=owner),
                decoy As Form = ShowForm(GetUniqueText())

                FocusDecoy(decoy)
                GetOwnedWindows(owner).Should.Equal(owned.Handle)

                Interaction.AppActivate(title)

                owned.ContainsFocus.Should.BeTrue()
                owner.ContainsFocus.Should.BeFalse()
                decoy.ContainsFocus.Should.BeFalse()
            End Using
        End Sub

        <WinFormsFact>
        Public Sub AppActivate_TitleOfDisabledWindowChain_FocusesFirstActivatableOwnedWindow()
            ' When the owned window is disabled as well, the search continues through the windows it owns until an
            ' enabled and visible window is found. The search restarts after the first window in z-order, so the
            ' test confirms that the innermost window is not that first window.
            Dim title As String = GetUniqueText()
            Using owner As Form = ShowForm(title, enabled:=False),
                middle As Form = ShowForm(GetUniqueText(), enabled:=False, owner:=owner),
                innermost As Form = ShowForm(GetUniqueText(), owner:=middle),
                decoy As Form = ShowForm(GetUniqueText())

                FocusDecoy(decoy)
                GetOwnedWindows(owner).Should.Equal(middle.Handle)
                GetOwnedWindows(middle).Should.Equal(innermost.Handle)
                VbNativeMethods.GetWindow(middle.Handle, VbNativeTypes.GW_HWNDFIRST).Should.NotBe(innermost.Handle)

                Interaction.AppActivate(title)

                innermost.ContainsFocus.Should.BeTrue()
                middle.ContainsFocus.Should.BeFalse()
                owner.ContainsFocus.Should.BeFalse()
                decoy.ContainsFocus.Should.BeFalse()
            End Using
        End Sub

        <WinFormsFact>
        Public Sub AppActivate_TitleOfHiddenWindow_FocusesItsVisibleOwnedWindow()
            ' A matching window that exists but is hidden is not activated itself; its visible owned window is
            ' focused instead.
            Dim title As String = GetUniqueText()
            Using owner As Form = CreateHiddenForm(title),
                owned As Form = ShowForm(GetUniqueText(), owner:=owner),
                decoy As Form = ShowForm(GetUniqueText())

                FocusDecoy(decoy)
                GetOwnedWindows(owner).Should.Equal(owned.Handle)

                Interaction.AppActivate(title)

                owned.ContainsFocus.Should.BeTrue()
                decoy.ContainsFocus.Should.BeFalse()
            End Using
        End Sub

        <WinFormsFact>
        Public Sub AppActivate_TitleOfHiddenWindowWithoutOwnedWindows_ThrowsArgumentExceptionAndKeepsFocus()
            ' A hidden matching window with nothing it owns that can be activated is reported as not found, and the
            ' currently focused window keeps focus.
            Dim title As String = GetUniqueText()
            Using hidden As Form = CreateHiddenForm(title), decoy As Form = ShowForm(GetUniqueText())
                FocusDecoy(decoy)
                GetOwnedWindows(hidden).Should.BeEmpty()

                Dim testCode As Action = Sub() Interaction.AppActivate(title)

                testCode.Should.ThrowExactly(Of ArgumentException)()
                decoy.ContainsFocus.Should.BeTrue()
            End Using
        End Sub

        <WinFormsFact>
        Public Sub AppActivate_TitleOfDisabledWindowWithOnlyDisabledOwnedWindow_ThrowsArgumentExceptionAndKeepsFocus()
            ' When the matching window and everything it owns are disabled, no window can take input, so the call
            ' reports the title as not found and neither those windows nor any other window receives focus.
            Dim title As String = GetUniqueText()
            Using owner As Form = ShowForm(title, enabled:=False),
                owned As Form = ShowForm(GetUniqueText(), enabled:=False, owner:=owner),
                decoy As Form = ShowForm(GetUniqueText())

                FocusDecoy(decoy)
                GetOwnedWindows(owner).Should.Equal(owned.Handle)
                GetOwnedWindows(owned).Should.BeEmpty()

                Dim testCode As Action = Sub() Interaction.AppActivate(title)

                testCode.Should.ThrowExactly(Of ArgumentException)()
                decoy.ContainsFocus.Should.BeTrue()
                owner.ContainsFocus.Should.BeFalse()
                owned.ContainsFocus.Should.BeFalse()
            End Using
        End Sub

        <Fact>
        Public Sub AppActivate_ProcessId_SkipsDisabledWindowAndFocusesEnabledVisibleWindow()
            ' Activating by process ID focuses the first window of the process, in z-order, that is enabled and
            ' visible. A disabled window shown later, and therefore above it, is skipped. Activation by process ID
            ' considers every window of the process, including windows the test host owns, so the scenario runs in
            ' a separate process whose only windows that can take input are the ones it creates.
            ' Disposing the handle waits for the child with a timeout and rethrows any failure from it.
            If RemoteExecutor.IsSupported Then
                RemoteExecutor.Invoke(AddressOf ActivateOwnProcessSkipsDisabledWindow).Dispose()
            End If
        End Sub

        Private Shared Sub ActivateOwnProcessSkipsDisabledWindow()
            ' The test first confirms that its disabled window is above its enabled window and that the enabled window
            ' is the first such window of this process, so no other window can be activated.
            Using target As Form = ShowForm(GetUniqueText(), topMost:=True),
                disabled As Form = ShowForm(GetUniqueText(), enabled:=False, topMost:=True),
                decoy As Form = ShowForm(GetUniqueText())

                FocusDecoy(decoy)

                Dim processWindows As List(Of IntPtr) = GetTopLevelWindowsInZOrder().
                    Where(Function(hwnd) GetProcessId(hwnd) = Environment.ProcessId).
                    ToList()
                processWindows.IndexOf(disabled.Handle).Should.BeInRange(0, processWindows.IndexOf(target.Handle) - 1)
                Dim firstActivatable As IntPtr = processWindows.First(
                    Function(hwnd) VbSafeNativeMethods.IsWindowEnabled(hwnd) AndAlso VbSafeNativeMethods.IsWindowVisible(hwnd))
                firstActivatable.Should.Be(target.Handle, "the window titled ""{0}"" would be activated instead", GetWindowTitle(firstActivatable))

                Interaction.AppActivate(Environment.ProcessId)

                target.ContainsFocus.Should.BeTrue()
                disabled.ContainsFocus.Should.BeFalse()
                decoy.ContainsFocus.Should.BeFalse()
            End Using
        End Sub

        <WinFormsFact>
        Public Sub AppActivate_ProcessIdWithoutWindows_ThrowsArgumentExceptionAndKeepsFocus()
            ' No process has a negative ID, so no window can belong to it. The call reports the process as not found
            ' instead of activating some other window.
            Const processId As Integer = -1
            Using decoy As Form = ShowForm(GetUniqueText())
                FocusDecoy(decoy)

                Dim testCode As Action = Sub() Interaction.AppActivate(processId)

                testCode.Should.ThrowExactly(Of ArgumentException)()
                decoy.ContainsFocus.Should.BeTrue()
            End Using
        End Sub

        Private Shared Function CreateForm(title As String) As Form
            Return New Form() With {
                .Text = title,
                .ShowInTaskbar = False,
                .StartPosition = FormStartPosition.Manual,
                .Location = New Point(0, 0),
                .Size = New Size(200, 100)}
        End Function

        Private Shared Function CreateHiddenForm(title As String) As Form
            Dim form As Form = CreateForm(title)
            Try
                form.Handle.Should.NotBe(IntPtr.Zero)
                form.Visible.Should.BeFalse()
                Return form
            Catch
                form.Dispose()
                Throw
            End Try
        End Function

        Private Shared Sub FocusDecoy(decoy As Form)
            decoy.Focus().Should.BeTrue()
            decoy.ContainsFocus.Should.BeTrue()
        End Sub

        Private Shared Function GetOwnedWindows(owner As Form) As List(Of IntPtr)
            Dim ownerHandle As IntPtr = owner.Handle
            Return GetTopLevelWindowsInZOrder().
                Where(Function(hwnd) VbNativeMethods.GetWindow(hwnd, VbNativeTypes.GW_OWNER) = ownerHandle).
                ToList()
        End Function

        Private Shared Function GetProcessId(hwnd As IntPtr) As Integer
            Dim processId As Integer
            VbSafeNativeMethods.GetWindowThreadProcessId(hwnd, processId)
            Return processId
        End Function

        Private Shared Function GetTopLevelWindowsInZOrder() As List(Of IntPtr)
            Dim windows As New List(Of IntPtr)
            Dim hwnd As IntPtr = VbNativeMethods.GetWindow(VbNativeMethods.GetDesktopWindow(), VbNativeTypes.GW_CHILD)
            Do While hwnd <> IntPtr.Zero
                windows.Add(hwnd)
                hwnd = VbNativeMethods.GetWindow(hwnd, VbNativeTypes.GW_HWNDNEXT)
            Loop

            Return windows
        End Function

        Private Shared Function GetWindowTitle(hwnd As IntPtr) As String
            Dim title As New StringBuilder(512)
            VbNativeMethods.GetWindowText(hwnd, title, title.Capacity)
            Return title.ToString()
        End Function

        Private Shared Function ShowForm(
            title As String,
            Optional enabled As Boolean = True,
            Optional owner As Form = Nothing,
            Optional topMost As Boolean = False) As Form

            Dim form As Form = CreateForm(title)
            Try
                form.Owner = owner
                form.TopMost = topMost
                form.Show()

                ' A top-level form drops the disabled style when its window is created, so it is disabled only after
                ' it is shown, the same way a form is disabled while it shows a modal dialog.
                form.Enabled = enabled
                VbSafeNativeMethods.IsWindowEnabled(form.Handle).Should.Be(enabled)
                Return form
            Catch
                form.Dispose()
                Throw
            End Try
        End Function

    End Class
End Namespace
