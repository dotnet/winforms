' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Collections.ObjectModel
Imports System.Threading
Imports Microsoft.VisualBasic.ApplicationServices
Imports Xunit

Namespace Microsoft.VisualBasic.Forms.Tests

    ''' <summary>
    '''  Tests normal shutdown without starting a WinForms message loop.
    ''' </summary>
    Public Class WindowsFormsApplicationBaseShutdownEventTests

        <StaTheory>
        <InlineData(True)>
        <InlineData(False)>
        Public Sub Run_SaveMySettingsOnExit_RetainsPreferenceThroughShutdown(saveOnExit As Boolean)
            ' Normal completion notifies settings consumers once, whether saving is enabled or turned back off.
            Dim previousContext As SynchronizationContext = SynchronizationContext.Current

            Try
                Dim app As New ShutdownTestApplication()
                Using context As System.Windows.Forms.ApplicationContext = app.ApplicationContext
                    Dim shutdownCalls As Integer = 0
                    AddHandler app.Shutdown,
                        Sub(sender, e)
                            shutdownCalls += 1
                            Assert.True(app.RunCompleted)
                            Assert.Same(app, sender)
                            Assert.Same(EventArgs.Empty, e)
                            Assert.Equal(saveOnExit, app.SaveMySettingsOnExit)
                        End Sub

                    app.SaveMySettingsOnExit = True
                    If Not saveOnExit Then
                        app.SaveMySettingsOnExit = False
                    End If

                    Assert.Equal(0, shutdownCalls)
                    app.Run(Array.Empty(Of String)())

                    Assert.Equal(1, shutdownCalls)
                    Assert.Equal(saveOnExit, app.SaveMySettingsOnExit)
                End Using
            Finally
                SynchronizationContext.SetSynchronizationContext(previousContext)
            End Try
        End Sub

        ''' <summary>
        '''  Runs the application model without applying WinForms defaults or creating windows.
        ''' </summary>
        Private NotInheritable Class ShutdownTestApplication
            Inherits WindowsFormsApplicationBase

            Public Sub New()
                MyBase.New(AuthenticationMode.ApplicationDefined)
                IsSingleInstance = False
            End Sub

            Public Property RunCompleted As Boolean

            ''' <inheritdoc/>
            Protected Overrides Function OnInitialize(commandLineArgs As ReadOnlyCollection(Of String)) As Boolean
                Return True
            End Function

            ''' <inheritdoc/>
            Protected Overrides Sub OnRun()
                RunCompleted = True
            End Sub
        End Class
    End Class
End Namespace
