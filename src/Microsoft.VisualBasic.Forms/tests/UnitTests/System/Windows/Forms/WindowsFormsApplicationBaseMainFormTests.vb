' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Threading
Imports System.Windows.Forms
Imports FluentAssertions
Imports Microsoft.VisualBasic.ApplicationServices
Imports Xunit

Imports VbUtils = Microsoft.VisualBasic.CompilerServices.ExceptionUtils

Namespace Microsoft.VisualBasic.Forms.Tests

    ' These tests never initialize the application or start a message loop. Every OnRun call is arranged to fail
    ' before Application.Run, and every form stays handle-free and hidden. Constructing the application captures
    ' (and may install) the thread's synchronization context, so each test restores the original context.
    Public Class WindowsFormsApplicationBaseMainFormTests

        <WinFormsFact>
        Public Sub OnRun_OverrideLeavesMainFormUnset_CallsOverrideOnceThenThrowsNoStartupFormException()
            ' OnRun asks the OnCreateMainForm override for the main form. When the override does not provide one,
            ' OnRun throws NoStartupFormException after calling the override exactly once.
            RunWithApplication(
                Sub(app)
                    Dim mainFormWasUnsetDuringCreate As Boolean
                    app.CreateMainForm =
                        Sub()
                            mainFormWasUnsetDuringCreate = app.MainFormCore Is Nothing
                        End Sub

                    Dim testCode As Action = Sub() app.CallOnRun()

                    testCode.Should.Throw(Of NoStartupFormException)().
                        WithMessage(VbUtils.GetResourceString(SR.AppModel_NoStartupForm))
                    app.CreateMainFormCallCount.Should.Be(1)
                    mainFormWasUnsetDuringCreate.Should.BeTrue()
                    app.MainFormCore.Should.BeNull()
                    app.ApplicationContext.MainForm.Should.BeNull()
                End Sub)
        End Sub

        <WinFormsFact>
        Public Sub OnRun_DefaultOnCreateMainForm_ThrowsNoStartupFormException()
            ' The base OnCreateMainForm does not create a main form, so an application that does not override it
            ' fails with NoStartupFormException.
            RunWithApplication(
                Sub(app)
                    Dim testCode As Action = Sub() app.CallOnRun()

                    testCode.Should.Throw(Of NoStartupFormException)()
                    app.CreateMainFormCallCount.Should.Be(1)
                    app.MainFormCore.Should.BeNull()
                End Sub)
        End Sub

        <WinFormsFact>
        Public Sub OnRun_OverrideThrows_PropagatesOriginalException()
            ' An exception thrown while creating the main form propagates from OnRun unchanged instead of being
            ' replaced by NoStartupFormException.
            RunWithApplication(
                Sub(app)
                    Dim expected As New InvalidOperationException()
                    app.CreateMainForm = Sub() Throw expected

                    Dim testCode As Action = Sub() app.CallOnRun()

                    testCode.Should.Throw(Of InvalidOperationException)().Which.Should.BeSameAs(expected)
                    app.CreateMainFormCallCount.Should.Be(1)
                    app.MainFormCore.Should.BeNull()
                End Sub)
        End Sub

        <WinFormsFact>
        Public Sub MainForm_SetNothing_ThrowsArgumentNullExceptionAndKeepsCurrentMainForm()
            ' Assigning Nothing to MainForm is rejected with the property name, both before and after a main form
            ' exists, and never clears the current main form.
            RunWithApplication(
                Sub(app)
                    Dim testCode As Action = Sub() app.MainFormCore = Nothing

                    testCode.Should.Throw(Of ArgumentNullException)().
                        Which.ParamName.Should.Be("MainForm")
                    app.MainFormCore.Should.BeNull()
                    app.ApplicationContext.MainForm.Should.BeNull()

                    Using mainForm As New Form()
                        app.MainFormCore = mainForm

                        testCode.Should.Throw(Of ArgumentNullException)().
                            Which.ParamName.Should.Be("MainForm")
                        app.MainFormCore.Should.BeSameAs(mainForm)
                        app.ApplicationContext.MainForm.Should.BeSameAs(mainForm)
                    End Using
                End Sub)
        End Sub

        <WinFormsFact>
        Public Sub MainForm_SetToSplashScreen_ThrowsArgumentExceptionAndKeepsBothForms()
            ' A form already used as the splash screen cannot become the main form, whether or not a main form
            ' exists. The rejected assignment keeps the current main form and splash screen.
            RunWithApplication(
                Sub(app)
                    Using splash As New Form(), mainForm As New Form()
                        app.SplashScreen = splash
                        Dim testCode As Action = Sub() app.MainFormCore = splash

                        testCode.Should.Throw(Of ArgumentException)().
                            WithMessage(VbUtils.GetResourceString(SR.AppModel_SplashAndMainFormTheSame))
                        app.MainFormCore.Should.BeNull()
                        app.SplashScreen.Should.BeSameAs(splash)

                        app.MainFormCore = mainForm
                        testCode.Should.Throw(Of ArgumentException)()
                        app.MainFormCore.Should.BeSameAs(mainForm)
                        app.ApplicationContext.MainForm.Should.BeSameAs(mainForm)
                        app.SplashScreen.Should.BeSameAs(splash)
                    End Using
                End Sub)
        End Sub

        <WinFormsFact>
        Public Sub SplashScreen_SetToMainForm_ThrowsArgumentExceptionAndKeepsBothForms()
            ' The main form cannot become the splash screen, whether or not a splash screen exists. The rejected
            ' assignment keeps both forms, and clearing the splash screen is still allowed.
            RunWithApplication(
                Sub(app)
                    Using mainForm As New Form(), splash As New Form()
                        app.MainFormCore = mainForm
                        Dim testCode As Action = Sub() app.SplashScreen = mainForm

                        testCode.Should.Throw(Of ArgumentException)().
                            WithMessage(VbUtils.GetResourceString(SR.AppModel_SplashAndMainFormTheSame))
                        app.SplashScreen.Should.BeNull()
                        app.MainFormCore.Should.BeSameAs(mainForm)

                        app.SplashScreen = splash
                        testCode.Should.Throw(Of ArgumentException)()
                        app.SplashScreen.Should.BeSameAs(splash)
                        app.MainFormCore.Should.BeSameAs(mainForm)

                        app.SplashScreen = Nothing
                        app.SplashScreen.Should.BeNull()
                        app.MainFormCore.Should.BeSameAs(mainForm)
                    End Using
                End Sub)
        End Sub

        <WinFormsTheory>
        <InlineData(True)>
        <InlineData(False)>
        Public Sub MainFormAndSplashScreen_DistinctForms_KeepTheirIdentities(assignMainFormFirst As Boolean)
            ' Distinct forms can be the main form and splash screen in either assignment order. The application
            ' context tracks the same main form, the main form can be replaced, and a former splash screen can
            ' become the main form once it is no longer the splash screen.
            RunWithApplication(
                Sub(app)
                    Using mainForm As New Form(), splash As New Form(), replacement As New Form()
                        If assignMainFormFirst Then
                            app.MainFormCore = mainForm
                            app.SplashScreen = splash
                        Else
                            app.SplashScreen = splash
                            app.MainFormCore = mainForm
                        End If

                        app.MainFormCore.Should.BeSameAs(mainForm)
                        app.ApplicationContext.MainForm.Should.BeSameAs(mainForm)
                        app.SplashScreen.Should.BeSameAs(splash)

                        app.MainFormCore = replacement
                        app.MainFormCore.Should.BeSameAs(replacement)
                        app.ApplicationContext.MainForm.Should.BeSameAs(replacement)
                        app.SplashScreen.Should.BeSameAs(splash)

                        app.SplashScreen = Nothing
                        app.MainFormCore = splash
                        app.MainFormCore.Should.BeSameAs(splash)
                        app.ApplicationContext.MainForm.Should.BeSameAs(splash)
                        app.SplashScreen.Should.BeNull()

                        mainForm.IsHandleCreated.Should.BeFalse()
                        splash.IsHandleCreated.Should.BeFalse()
                        replacement.IsHandleCreated.Should.BeFalse()
                    End Using
                End Sub)
        End Sub

        Private Shared Sub RunWithApplication(test As Action(Of MainFormTestApplication))
            Dim originalContext As SynchronizationContext = SynchronizationContext.Current
            Try
                test(New MainFormTestApplication())
            Finally
                SynchronizationContext.SetSynchronizationContext(originalContext)
            End Try
        End Sub

        Private NotInheritable Class MainFormTestApplication
            Inherits WindowsFormsApplicationBase

            Public Sub New()
                MyBase.New(AuthenticationMode.ApplicationDefined)
            End Sub

            Public Property CreateMainForm As Action

            Public Property CreateMainFormCallCount As Integer

            Public Property MainFormCore As Form
                Get
                    Return MainForm
                End Get
                Set(value As Form)
                    MainForm = value
                End Set
            End Property

            Public Sub CallOnRun()
                OnRun()
            End Sub

            Protected Overrides Sub OnCreateMainForm()
                CreateMainFormCallCount += 1
                If CreateMainForm Is Nothing Then
                    MyBase.OnCreateMainForm()
                Else
                    CreateMainForm.Invoke()
                End If
            End Sub
        End Class

    End Class
End Namespace
