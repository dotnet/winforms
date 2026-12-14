' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Windows.Forms
Imports FluentAssertions
Imports Microsoft.DotNet.RemoteExecutor
Imports Microsoft.VisualBasic.ApplicationServices
Imports Xunit
Imports VbUnhandledExceptionEventArgs = Microsoft.VisualBasic.ApplicationServices.UnhandledExceptionEventArgs

Namespace Microsoft.VisualBasic.Forms.Tests

    ' Subscribing to UnhandledException replaces the thread's Application.ThreadException handler, constructing
    ' the application replaces the synchronization context, and Run changes process-wide WinForms state.
    ' Every scenario therefore runs in its own child process, which RemoteExecutor terminates on timeout.
    Public Class WindowsFormsApplicationBaseUnhandledExceptionTests

        <Fact>
        Public Sub OnUnhandledException_NoSubscribers_ReturnsFalseWithoutExiting()
            ' With no subscriber, or after the only subscriber is removed, the framework reports that the
            ' exception was not handled and does not act on ExitApplication.
            RunInChildProcess(
                Sub()
                    Dim app As New ExceptionTestApplication()
                    Dim exitRequests As Func(Of Integer) = ShowApplicationExitProbe()

                    Dim args As New VbUnhandledExceptionEventArgs(exitApplication:=True, New InvalidOperationException())
                    app.CallOnUnhandledException(args).Should.BeFalse()

                    Dim subscriber As UnhandledExceptionEventHandler = Sub(sender, e) Throw New InvalidOperationException("Removed subscriber was called.")
                    AddHandler app.UnhandledException, subscriber
                    RemoveHandler app.UnhandledException, subscriber
                    app.CallOnUnhandledException(args).Should.BeFalse()

                    args.ExitApplication.Should.BeTrue()
                    exitRequests.Invoke().Should.Be(0)
                End Sub)
        End Sub

        <Fact>
        Public Sub OnUnhandledException_Subscribers_ReceiveSameArgsInOrderAndShareExitApplication()
            ' Every subscriber receives the application and the original event args in subscription order. A
            ' later subscriber sees an earlier subscriber's ExitApplication change, and the final value decides
            ' whether the application exits.
            RunInChildProcess(
                Sub()
                    Dim app As New ExceptionTestApplication()
                    Dim exitRequests As Func(Of Integer) = ShowApplicationExitProbe()

                    Dim exception As New InvalidOperationException()
                    Dim args As New VbUnhandledExceptionEventArgs(exitApplication:=True, exception)
                    Dim calls As New List(Of String)
                    Dim exitApplicationSeenBySecond As Boolean = True

                    AddHandler app.UnhandledException,
                        Sub(sender, e)
                            Assert.Same(app, sender)
                            e.Should.BeSameAs(args)
                            e.Exception.Should.BeSameAs(exception)
                            calls.Add("first")
                            e.ExitApplication = False
                        End Sub

                    AddHandler app.UnhandledException,
                        Sub(sender, e)
                            Assert.Same(app, sender)
                            e.Should.BeSameAs(args)
                            calls.Add("second")
                            exitApplicationSeenBySecond = e.ExitApplication
                        End Sub

                    app.CallOnUnhandledException(args).Should.BeTrue()

                    calls.Should.Equal("first", "second")
                    exitApplicationSeenBySecond.Should.BeFalse()
                    exitRequests.Invoke().Should.Be(0)

                    ' A subscriber that restores the exit decision makes the framework exit the application.
                    AddHandler app.UnhandledException, Sub(sender, e) e.ExitApplication = True
                    app.CallOnUnhandledException(args).Should.BeTrue()
                    exitRequests.Invoke().Should.Be(1)
                End Sub)
        End Sub

        <Fact>
        Public Sub UnhandledException_ThreadExceptionHandlerFollowsSubscriberLifetime()
            ' The application listens to Application.ThreadException only while it has subscribers. Before the
            ' first subscriber and after the last one is removed, a reported exception is left to WinForms, which
            ' rethrows it here because unhandled exceptions are configured not to be caught. While subscribed,
            ' each subscriber receives the report once, and a subscriber added later receives the next report.
            RunInChildProcess(
                Sub()
                    AppContext.SetSwitch("System.Windows.Forms.DoNotCatchUnhandledExceptions", isEnabled:=True)
                    Dim app As New ExceptionTestApplication()

                    Dim beforeSubscribing As New InvalidOperationException()
                    Dim reportBeforeSubscribing As Action = Sub() System.Windows.Forms.Application.OnThreadException(beforeSubscribing)
                    reportBeforeSubscribing.Should.Throw(Of InvalidOperationException)().Which.Should.BeSameAs(beforeSubscribing)

                    Dim firstException As New InvalidOperationException()
                    Dim firstCalls As Integer
                    Dim secondCalls As Integer

                    Dim first As UnhandledExceptionEventHandler =
                        Sub(sender, e)
                            firstCalls += 1
                            e.Exception.Should.BeSameAs(firstException)
                            e.ExitApplication.Should.BeTrue()
                            e.ExitApplication = False
                        End Sub

                    Dim second As UnhandledExceptionEventHandler =
                        Sub(sender, e)
                            secondCalls += 1
                            e.ExitApplication = False
                        End Sub

                    AddHandler app.UnhandledException, first
                    AddHandler app.UnhandledException, second
                    System.Windows.Forms.Application.OnThreadException(firstException)
                    firstCalls.Should.Be(1)
                    secondCalls.Should.Be(1)

                    RemoveHandler app.UnhandledException, first

                    ' Removing one of several subscribers keeps the handler attached for the remaining one.
                    Dim afterFirstRemoved As New InvalidOperationException()
                    System.Windows.Forms.Application.OnThreadException(afterFirstRemoved)
                    firstCalls.Should.Be(1)
                    secondCalls.Should.Be(2)

                    RemoveHandler app.UnhandledException, second

                    Dim afterRemoving As New InvalidOperationException()
                    Dim reportAfterRemoving As Action = Sub() System.Windows.Forms.Application.OnThreadException(afterRemoving)
                    reportAfterRemoving.Should.Throw(Of InvalidOperationException)().Which.Should.BeSameAs(afterRemoving)

                    Dim secondException As New InvalidOperationException()
                    Dim replacementCalls As Integer
                    AddHandler app.UnhandledException,
                        Sub(sender, e)
                            replacementCalls += 1
                            e.Exception.Should.BeSameAs(secondException)
                            e.ExitApplication = False
                        End Sub

                    System.Windows.Forms.Application.OnThreadException(secondException)
                    replacementCalls.Should.Be(1)
                    firstCalls.Should.Be(1)
                    secondCalls.Should.Be(2)
                End Sub)
        End Sub

        <Theory>
        <InlineData(True)>
        <InlineData(False)>
        Public Sub Run_StartupThrows_SubscriberDecidesWhetherApplicationExits(exitApplication As Boolean)
            ' An exception thrown before the message loop starts reaches the subscriber with ExitApplication set.
            ' Run returns normally because the exception was handled, and the subscriber's decision controls
            ' whether the application exits.
            If RemoteExecutor.IsSupported Then
                Using handle As RemoteInvokeHandle = RemoteExecutor.Invoke(AddressOf StartupThrowsSubscriberDecides, exitApplication.ToString())
                    handle.ExitCode.Should.Be(RemoteExecutor.SuccessExitCode)
                End Using
            End If
        End Sub

        Private Shared Sub StartupThrowsSubscriberDecides(exitApplicationText As String)
            Dim exitApplication As Boolean = Boolean.Parse(exitApplicationText)
            Dim app As New ExceptionTestApplication()
            Dim exception As New InvalidOperationException()
            Dim calls As Integer
            Dim shutdownRaised As Boolean
            Dim exitRequests As Func(Of Integer) = Nothing

            ' The probe is shown after OnInitialize because application defaults must be applied before any window exists.
            AddHandler app.Startup,
                Sub(sender, e)
                    exitRequests = ShowApplicationExitProbe()
                    Throw exception
                End Sub
            AddHandler app.Shutdown, Sub(sender, e) shutdownRaised = True
            AddHandler app.UnhandledException,
                Sub(sender, e)
                    calls += 1
                    Assert.Same(app, sender)
                    e.Exception.Should.BeSameAs(exception)
                    e.ExitApplication.Should.BeTrue()
                    e.ExitApplication = exitApplication
                End Sub

            Dim run As Action = Sub() app.Run(Array.Empty(Of String)())
            run.Should.NotThrow()

            calls.Should.Be(1)
            exitRequests.Invoke().Should.Be(If(exitApplication, 1, 0))
            shutdownRaised.Should.BeFalse()
        End Sub

        <Fact>
        Public Sub Run_StartupThrows_NoSubscriber_RethrowsOriginalException()
            ' Without an UnhandledException subscriber, Run lets the original startup exception propagate.
            RunInChildProcess(
                Sub()
                    Dim app As New ExceptionTestApplication()
                    Dim exception As New InvalidOperationException()
                    AddHandler app.Startup, Sub(sender, e) Throw exception

                    Dim run As Action = Sub() app.Run(Array.Empty(Of String)())
                    run.Should.Throw(Of InvalidOperationException)().Which.Should.BeSameAs(exception)
                End Sub)
        End Sub

        <Fact>
        Public Sub Run_StartupThrows_SubscriberThrows_PropagatesSubscriberException()
            ' If the subscriber itself throws while handling a startup exception, Run propagates the subscriber's
            ' exception instead of swallowing it or raising UnhandledException again.
            RunInChildProcess(
                Sub()
                    Dim app As New ExceptionTestApplication()
                    Dim startupException As New InvalidOperationException()
                    Dim subscriberException As New ArgumentException()
                    Dim calls As Integer

                    AddHandler app.Startup, Sub(sender, e) Throw startupException
                    AddHandler app.UnhandledException,
                        Sub(sender, e)
                            calls += 1
                            e.Exception.Should.BeSameAs(startupException)
                            Throw subscriberException
                        End Sub

                    Dim run As Action = Sub() app.Run(Array.Empty(Of String)())
                    run.Should.Throw(Of ArgumentException)().Which.Should.BeSameAs(subscriberException)
                    calls.Should.Be(1)
                End Sub)
        End Sub

        <Fact>
        Public Sub Run_ThreadExceptionSubscriberThrows_IsNotReportedToSubscriberAgain()
            ' When the subscriber throws while handling an Application.ThreadException report, the application
            ' model recognizes that the exception came from the subscriber and rethrows it from Run instead of
            ' raising UnhandledException recursively.
            RunInChildProcess(
                Sub()
                    Dim app As New ExceptionTestApplication()
                    Dim reportedException As New InvalidOperationException()
                    Dim subscriberException As New ArgumentException()
                    Dim calls As Integer

                    AddHandler app.Startup, Sub(sender, e) System.Windows.Forms.Application.OnThreadException(reportedException)
                    AddHandler app.UnhandledException,
                        Sub(sender, e)
                            calls += 1
                            e.Exception.Should.BeSameAs(reportedException)
                            Throw subscriberException
                        End Sub

                    Dim run As Action = Sub() app.Run(Array.Empty(Of String)())
                    run.Should.Throw(Of ArgumentException)().Which.Should.BeSameAs(subscriberException)
                    calls.Should.Be(1)
                End Sub)
        End Sub

        <Fact>
        Public Sub Run_SubscriberHandlesThreadException_LaterStartupExceptionIsStillReported()
            ' After a subscriber handles an Application.ThreadException report normally, a later exception that
            ' escapes Startup is still reported to the subscriber rather than being treated as the subscriber's
            ' own failure, so a handled report does not disable later exception handling.
            RunInChildProcess(
                Sub()
                    Dim app As New ExceptionTestApplication()
                    Dim reportedException As New InvalidOperationException()
                    Dim startupException As New ArgumentException()
                    Dim received As New List(Of Exception)

                    AddHandler app.Startup,
                        Sub(sender, e)
                            System.Windows.Forms.Application.OnThreadException(reportedException)
                            Throw startupException
                        End Sub
                    AddHandler app.UnhandledException,
                        Sub(sender, e)
                            received.Add(e.Exception)
                            e.ExitApplication = False
                        End Sub

                    Dim run As Action = Sub() app.Run(Array.Empty(Of String)())
                    run.Should.NotThrow()
                    received.Should.Equal(reportedException, startupException)
                End Sub)
        End Sub

        <Theory>
        <InlineData(True)>
        <InlineData(False)>
        Public Sub Run_MessageLoopException_SubscriberDecidesWhetherApplicationExits(exitApplication As Boolean)
            ' An exception thrown by work queued on the running message loop reaches the subscriber. When the
            ' subscriber clears ExitApplication the application keeps running and processes later work; otherwise
            ' the framework closes the main form through Application.Exit.
            If RemoteExecutor.IsSupported Then
                Using handle As RemoteInvokeHandle = RemoteExecutor.Invoke(AddressOf MessageLoopExceptionSubscriberDecides, exitApplication.ToString())
                    handle.ExitCode.Should.Be(RemoteExecutor.SuccessExitCode)
                End Using
            End If
        End Sub

        Private Shared Sub MessageLoopExceptionSubscriberDecides(exitApplicationText As String)
            Dim exitApplication As Boolean = Boolean.Parse(exitApplicationText)
            Dim app As New ExceptionTestApplication()
            Dim exception As New InvalidOperationException()
            Dim calls As Integer
            Dim followUpRan As Boolean
            Dim followUpClosedForm As Boolean
            Dim mainFormVisibleAtFollowUp As Boolean
            Dim closeReason As CloseReason = CloseReason.None
            Dim closeReasonAtFollowUp As CloseReason = CloseReason.None
            Dim shutdownRaised As Boolean

            app.MainFormFactory =
                Function()
                    Dim form As New Form() With {.ShowInTaskbar = False}
                    AddHandler form.FormClosing, Sub(sender, e) If closeReason = CloseReason.None Then closeReason = e.CloseReason
                    AddHandler form.Shown,
                        Sub(sender, e)
                            form.BeginInvoke(Sub() Throw exception)
                            ' The follow-up records whether the exit request already happened. It closes the form only
                            ' when no exit was requested, so it never completes an exit on the framework's behalf.
                            form.BeginInvoke(
                                Sub()
                                    followUpRan = True
                                    closeReasonAtFollowUp = closeReason
                                    mainFormVisibleAtFollowUp = Not form.IsDisposed AndAlso form.Visible
                                    If mainFormVisibleAtFollowUp AndAlso closeReasonAtFollowUp = CloseReason.None Then
                                        followUpClosedForm = True
                                        form.Close()
                                    End If
                                End Sub)
                        End Sub

                    Return form
                End Function

            AddHandler app.Shutdown, Sub(sender, e) shutdownRaised = True
            AddHandler app.UnhandledException,
                Sub(sender, e)
                    calls += 1
                    Assert.Same(app, sender)
                    e.Exception.Should.BeSameAs(exception)
                    e.ExitApplication.Should.BeTrue()
                    e.ExitApplication = exitApplication
                End Sub

            Dim run As Action = Sub() app.Run(Array.Empty(Of String)())
            run.Should.NotThrow()

            calls.Should.Be(1)
            shutdownRaised.Should.BeTrue()
            If exitApplication Then
                closeReason.Should.Be(CloseReason.ApplicationExitCall)
                followUpClosedForm.Should.BeFalse()
            Else
                followUpRan.Should.BeTrue()
                closeReasonAtFollowUp.Should.Be(CloseReason.None)
                mainFormVisibleAtFollowUp.Should.BeTrue()
                followUpClosedForm.Should.BeTrue()
                closeReason.Should.Be(CloseReason.UserClosing)
            End If
        End Sub

        <Fact>
        Public Sub Run_MessageLoopException_NoSubscriber_ThrowExceptionModeRethrowsFromRun()
            ' With WinForms configured to throw unhandled exceptions and no UnhandledException subscriber, an
            ' exception escaping the running message loop propagates out of Run unchanged.
            RunInChildProcess(
                Sub()
                    System.Windows.Forms.Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException)
                    Dim app As New ExceptionTestApplication()
                    Dim exception As New InvalidOperationException()

                    app.MainFormFactory =
                        Function()
                            Dim form As New Form() With {.ShowInTaskbar = False}
                            AddHandler form.Shown, Sub(sender, e) form.BeginInvoke(Sub() Throw exception)
                            Return form
                        End Function

                    Dim run As Action = Sub() app.Run(Array.Empty(Of String)())
                    run.Should.Throw(Of InvalidOperationException)().Which.Should.BeSameAs(exception)
                End Sub)
        End Sub

        ' Application.Exit raises FormClosing with ApplicationExitCall on every open form, even when no message
        ' loop is running, so a shown probe form counts how often the framework asked the application to exit.
        Private Shared Function ShowApplicationExitProbe() As Func(Of Integer)
            Dim exitRequests As Integer
            Dim probe As New Form() With {.ShowInTaskbar = False}
            AddHandler probe.FormClosing,
                Sub(sender, e)
                    If e.CloseReason = CloseReason.ApplicationExitCall Then
                        exitRequests += 1
                    End If
                End Sub

            probe.Show()
            Return Function() exitRequests
        End Function

        Private Shared Sub RunInChildProcess(test As Action)
            If RemoteExecutor.IsSupported Then
                Using handle As RemoteInvokeHandle = RemoteExecutor.Invoke(test)
                    handle.ExitCode.Should.Be(RemoteExecutor.SuccessExitCode)
                End Using
            End If
        End Sub

        Private NotInheritable Class ExceptionTestApplication
            Inherits WindowsFormsApplicationBase

            Public Property MainFormFactory As Func(Of Form)

            Public Function CallOnUnhandledException(e As VbUnhandledExceptionEventArgs) As Boolean
                Return OnUnhandledException(e)
            End Function

            Protected Overrides Sub OnCreateMainForm()
                If MainFormFactory IsNot Nothing Then
                    MainForm = MainFormFactory.Invoke()
                End If
            End Sub
        End Class

    End Class
End Namespace
