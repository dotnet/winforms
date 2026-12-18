' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.IO
Imports System.Text
Imports Microsoft.VisualBasic.Logging
Imports Xunit

Namespace Microsoft.VisualBasic.Forms.Tests

    ''' <summary>
    '''  Verifies the contents and visibility of log files written by <see cref="FileLogTraceListener"/>.
    ''' </summary>
    Public Class FileLogTraceListenerOutputTests
        Inherits VbFileCleanupTestBase

        Private Const LogBaseName As String = "output"
        Private Const LogMessage As String = "caf" & ChrW(&HE9)
        Private ReadOnly _testDirectory As String = CreateTempDirectory($"FileLogTraceListenerOutput-{Guid.NewGuid():N}")

        Private ReadOnly Property LogPath As String
            Get
                Return Path.Join(_testDirectory, LogBaseName & ".log")
            End Get
        End Property

        <Theory>
        <InlineData(True)>
        <InlineData(False)>
        Public Sub WriteLine_ExistingLog_RespectsAppendAndEncoding(append As Boolean)
            ' Appending preserves the original bytes and encoding; replacing truncates the file and uses the requested encoding.
            Dim originalText As String = $"Existing log entry: {LogMessage}{Environment.NewLine}"
            File.WriteAllText(LogPath, originalText, Encoding.Unicode)

            Using listener As FileLogTraceListener = CreateListener()
                listener.Append = append
                listener.Encoding = Encoding.BigEndianUnicode
                listener.WriteLine(LogMessage)
            End Using

            Dim expectedEncoding As Encoding = If(append, Encoding.Unicode, Encoding.BigEndianUnicode)
            Dim expectedText As String = If(append, originalText, String.Empty) & LogMessage & Environment.NewLine
            Assert.Equal(Of Byte)(expectedEncoding.GetPreamble().Concat(expectedEncoding.GetBytes(expectedText)), File.ReadAllBytes(LogPath))
        End Sub

        <Theory>
        <InlineData(False, "")>
        <InlineData(True, "")>
        <InlineData(True, "existing log")>
        Public Sub WriteLine_AppendWithoutPreamble_UsesConfiguredEncoding(createFile As Boolean, originalText As String)
            ' Appending uses the configured encoding when there is no BOM and emits a BOM only if the file starts empty.
            Dim configuredEncoding As Encoding = Encoding.Unicode
            If createFile Then
                File.WriteAllBytes(LogPath, configuredEncoding.GetBytes(originalText))
            End If

            Using listener As FileLogTraceListener = CreateListener()
                listener.Append = True
                listener.Encoding = configuredEncoding
                listener.WriteLine(LogMessage)
            End Using

            Dim expectedBytes As Byte() = configuredEncoding.GetBytes(originalText & LogMessage & Environment.NewLine)
            If originalText.Length = 0 Then
                expectedBytes = configuredEncoding.GetPreamble().Concat(expectedBytes).ToArray()
            End If

            Assert.Equal(Of Byte)(expectedBytes, File.ReadAllBytes(LogPath))
        End Sub

        <Theory>
        <InlineData(Nothing, False)>
        <InlineData(Nothing, True)>
        <InlineData("::", False)>
        <InlineData("::", True)>
        Public Sub TraceEventAndData_WriteDelimitedFieldsAndOptionalHostName(customDelimiter As String, includeHostName As Boolean)
            ' Event fields and individual data values use the same delimiter, and the host name is last when enabled.
            Using listener As FileLogTraceListener = CreateListener()
                If customDelimiter IsNot Nothing Then
                    listener.Delimiter = customDelimiter
                End If

                listener.IncludeHostName = includeHostName
                listener.TraceEvent(Nothing, "source", TraceEventType.Warning, 7, "message")
                listener.TraceData(Nothing, "source", TraceEventType.Information, 8, New Object() {"first", "second"})
            End Using

            Dim delimiter As String = If(customDelimiter, vbTab)
            Dim suffix As String = If(includeHostName, delimiter & Environment.MachineName, String.Empty) & Environment.NewLine
            Dim expected As String = String.Join(delimiter, "source", "Warning", "7", "message") & suffix &
                String.Join(delimiter, "source", "Information", "8", "first", "second") & suffix

            Assert.True(String.Equals(expected, File.ReadAllText(LogPath), StringComparison.Ordinal),
                        "The log must contain the expected fields, delimiters, and optional host suffix.")
        End Sub

        <Theory>
        <InlineData(False)>
        <InlineData(True)>
        Public Sub WriteAndWriteLine_FlushWhileListenerIsOpen(autoFlush As Boolean)
            ' A separate reader sees each write immediately with AutoFlush, or after an explicit Flush when buffering.
            Using listener As FileLogTraceListener = CreateListener()
                listener.Append = False
                listener.AutoFlush = autoFlush
                listener.Write("first")
                Assert.Equal(If(autoFlush, "first", String.Empty), ReadOpenLog())

                listener.WriteLine(" second")
                Dim expected As String = "first second" & Environment.NewLine
                Assert.Equal(If(autoFlush, expected, String.Empty), ReadOpenLog())

                If Not autoFlush Then
                    listener.Flush()
                    Assert.Equal(expected, ReadOpenLog())

                    ' A second flush must preserve the first record rather than reopen the file in overwrite mode.
                    listener.WriteLine("third")
                    Assert.Equal(expected, ReadOpenLog())
                    listener.Flush()
                    Assert.Equal(expected & "third" & Environment.NewLine, ReadOpenLog())
                End If
            End Using
        End Sub

        Private Function CreateListener() As FileLogTraceListener
            Return New FileLogTraceListener() With {
                .CustomLocation = _testDirectory,
                .BaseFileName = LogBaseName,
                .ReserveDiskSpace = 0,
                .DiskSpaceExhaustedBehavior = DiskSpaceExhaustedOption.ThrowException}
        End Function

        Private Function ReadOpenLog() As String
            Using stream As FileStream = File.Open(LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite),
                  reader As New StreamReader(stream, leaveOpen:=True)
                Return reader.ReadToEnd()
            End Using
        End Function
    End Class
End Namespace
