' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Windows.Forms
Imports Microsoft.VisualBasic.CompilerServices
Imports Xunit

Namespace Microsoft.VisualBasic.Forms.Tests

    ''' <summary>
    '''  Verifies the Visual Basic arguments and results at the message box boundary.
    ''' </summary>
    Public Class MsgBoxTests

        Private Const SystemModalOption As MessageBoxOptions = CType(&H1000, MessageBoxOptions)
        Private Const HelpOption As MessageBoxOptions = CType(&H4000, MessageBoxOptions)
        Private Const SetForegroundOption As MessageBoxOptions = CType(&H10000, MessageBoxOptions)

        <Theory>
        <InlineData("Prompt", "Title", "Prompt", "Title")>
        <InlineData(42, True, "42", "True")>
        <InlineData(False, 42, "False", "42")>
        <InlineData(Nothing, "", Nothing, "")>
        <InlineData("", Nothing, "", "Microsoft.VisualBasic.Forms.Tests")>
        Public Sub MsgBox_ConvertsPromptAndTitle(prompt As Object, title As Object,
                                                expectedText As String, expectedCaption As String)
            ' A missing prompt remains Nothing; only a missing title uses the caller's assembly name.
            Dim displayCalls As Integer = 0
            Dim result As MsgBoxResult = _Interaction.MsgBoxCore(
                prompt, MsgBoxStyle.OkOnly, title, vbHost:=Nothing, callingAssembly:=GetType(MsgBoxTests).Assembly,
                show:=Function(owner, text, caption, buttons, icon, defaultButton, options)
                          displayCalls += 1
                          Assert.Null(owner)
                          Assert.Equal(expectedText, text)
                          Assert.Equal(expectedCaption, caption)
                          Return DialogResult.OK
                      End Function)

            Assert.Equal(1, displayCalls)
            Assert.Equal(MsgBoxResult.Ok, result)
        End Sub

        <Theory>
        <InlineData(Nothing, "Host title")>
        <InlineData("Explicit title", "Explicit title")>
        Public Sub MsgBox_UsesHostOwnerAndDefaultsToHostTitle(title As String, expectedCaption As String)
            ' The host supplies the owner for either title, but only supplies the caption when omitted.
            Dim host As New TestHost()
            Dim displayCalls As Integer = 0
            Dim result As MsgBoxResult = _Interaction.MsgBoxCore(
                "Prompt", MsgBoxStyle.OkOnly, title, host, callingAssembly:=Nothing,
                show:=Function(owner, text, caption, buttons, icon, defaultButton, options)
                          displayCalls += 1
                          Assert.Same(host, owner)
                          Assert.Equal(expectedCaption, caption)
                          Return DialogResult.OK
                      End Function)

            Assert.Equal(1, displayCalls)
            Assert.Equal(MsgBoxResult.Ok, result)
        End Sub

        <Theory>
        <InlineData(True, False, False)>
        <InlineData(False, True, False)>
        <InlineData(True, False, True)>
        Public Sub MsgBox_RejectsUnconvertibleArguments(invalidPrompt As Boolean, invalidTitle As Boolean,
                                                      omitTitle As Boolean)
            ' Conversion fails before display, and an invalid prompt prevents the default title lookup.
            Dim host As New TestHost()
            Dim prompt As Object = If(invalidPrompt, New Object(), "Prompt")
            Dim title As Object = If(invalidTitle, New Object(), If(omitTitle, Nothing, "Title"))
            Assert.Throws(Of ArgumentException)(
                Sub() _Interaction.MsgBoxCore(
                    prompt, MsgBoxStyle.OkOnly, title, host, callingAssembly:=Nothing,
                    show:=Function(owner, text, caption, buttons, icon, defaultButton, options)
                              Throw New InvalidOperationException("The message box must not be shown.")
                          End Function))

            Assert.Equal(0, host.TitleRequests)
        End Sub

        <Theory>
        <InlineData(MsgBoxStyle.OkOnly, MessageBoxButtons.OK, MessageBoxIcon.None,
                    MessageBoxDefaultButton.Button1, CType(0, MessageBoxOptions), DialogResult.OK, MsgBoxResult.Ok)>
        <InlineData(MsgBoxStyle.OkCancel Or MsgBoxStyle.Critical, MessageBoxButtons.OKCancel, MessageBoxIcon.Error,
                    MessageBoxDefaultButton.Button1, CType(0, MessageBoxOptions), DialogResult.Cancel, MsgBoxResult.Cancel)>
        <InlineData(MsgBoxStyle.AbortRetryIgnore Or MsgBoxStyle.Exclamation Or MsgBoxStyle.DefaultButton3 Or MsgBoxStyle.SystemModal,
                    MessageBoxButtons.AbortRetryIgnore, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button3,
                    SystemModalOption, DialogResult.Abort, MsgBoxResult.Abort)>
        <InlineData(MsgBoxStyle.RetryCancel Or MsgBoxStyle.Information Or MsgBoxStyle.DefaultButton2 Or MsgBoxStyle.MsgBoxSetForeground,
                    MessageBoxButtons.RetryCancel, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2,
                    SetForegroundOption, DialogResult.Retry, MsgBoxResult.Retry)>
        <InlineData(MsgBoxStyle.AbortRetryIgnore Or MsgBoxStyle.MsgBoxHelp, MessageBoxButtons.AbortRetryIgnore, MessageBoxIcon.None,
                    MessageBoxDefaultButton.Button1, HelpOption, DialogResult.Ignore, MsgBoxResult.Ignore)>
        <InlineData(MsgBoxStyle.YesNo Or MsgBoxStyle.Question Or MsgBoxStyle.MsgBoxRight Or MsgBoxStyle.MsgBoxRtlReading,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1,
                    MessageBoxOptions.RightAlign Or MessageBoxOptions.RtlReading, DialogResult.Yes, MsgBoxResult.Yes)>
        <InlineData(MsgBoxStyle.YesNoCancel Or MsgBoxStyle.DefaultButton3, MessageBoxButtons.YesNoCancel, MessageBoxIcon.None,
                    MessageBoxDefaultButton.Button3, CType(0, MessageBoxOptions), DialogResult.No, MsgBoxResult.No)>
        <InlineData(MsgBoxStyle.OkOnly, MessageBoxButtons.OK, MessageBoxIcon.None,
                    MessageBoxDefaultButton.Button1, CType(0, MessageBoxOptions), DialogResult.None, CType(0, MsgBoxResult))>
        Public Sub MsgBox_MapsStylesAndResults(style As MsgBoxStyle, expectedButtons As MessageBoxButtons,
                                               expectedIcon As MessageBoxIcon, expectedDefault As MessageBoxDefaultButton,
                                               expectedOptions As MessageBoxOptions, dialogResult As DialogResult,
                                               expectedResult As MsgBoxResult)
            ' Each style group is forwarded independently, and WinForms results map to VB results.
            Dim displayCalls As Integer = 0
            Dim result As MsgBoxResult = _Interaction.MsgBoxCore(
                "Prompt", style, "Title", vbHost:=Nothing, callingAssembly:=Nothing,
                show:=Function(owner, text, caption, buttons, icon, defaultButton, options)
                          displayCalls += 1
                          Assert.Equal(expectedButtons, buttons)
                          Assert.Equal(expectedIcon, icon)
                          Assert.Equal(expectedDefault, defaultButton)
                          Assert.Equal(expectedOptions, options)
                          Return dialogResult
                      End Function)

            Assert.Equal(1, displayCalls)
            Assert.Equal(expectedResult, result)
        End Sub

        <Theory>
        <InlineData(CType(&H6, MsgBoxStyle) Or MsgBoxStyle.Information Or MsgBoxStyle.DefaultButton2 Or MsgBoxStyle.MsgBoxRight)>
        <InlineData(CType(&H50, MsgBoxStyle) Or MsgBoxStyle.YesNo Or MsgBoxStyle.DefaultButton2 Or MsgBoxStyle.MsgBoxRight)>
        <InlineData(CType(&H300, MsgBoxStyle) Or MsgBoxStyle.YesNo Or MsgBoxStyle.Information Or MsgBoxStyle.MsgBoxRight)>
        Public Sub MsgBox_ResetsEntireStyleForInvalidGroups(style As MsgBoxStyle)
            ' An out-of-range button, icon, or default-button group discards even valid groups and options.
            Dim displayCalls As Integer = 0
            Dim result As MsgBoxResult = _Interaction.MsgBoxCore(
                "Prompt", style, "Title", vbHost:=Nothing, callingAssembly:=Nothing,
                show:=Function(owner, text, caption, buttons, icon, defaultButton, options)
                          displayCalls += 1
                          Assert.Equal(MessageBoxButtons.OK, buttons)
                          Assert.Equal(MessageBoxIcon.None, icon)
                          Assert.Equal(MessageBoxDefaultButton.Button1, defaultButton)
                          Assert.Equal(CType(0, MessageBoxOptions), options)
                          Return DialogResult.OK
                      End Function)

            Assert.Equal(1, displayCalls)
            Assert.Equal(MsgBoxResult.Ok, result)
        End Sub

        ''' <summary>
        '''  Provides an owner identity and title without creating a native window.
        ''' </summary>
        Private NotInheritable Class TestHost
            Implements IVbHost, IWin32Window

            Public Property TitleRequests As Integer

            Public ReadOnly Property Handle As IntPtr Implements IWin32Window.Handle
                Get
                    Throw New InvalidOperationException("This host has no native window.")
                End Get
            End Property

            Public Function GetParentWindow() As IWin32Window Implements IVbHost.GetParentWindow
                Return Me
            End Function

            Public Function GetWindowTitle() As String Implements IVbHost.GetWindowTitle
                TitleRequests += 1
                Return "Host title"
            End Function
        End Class
    End Class
End Namespace
