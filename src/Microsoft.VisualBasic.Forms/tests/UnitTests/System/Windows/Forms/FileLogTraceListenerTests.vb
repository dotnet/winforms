' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Runtime.CompilerServices
Imports System.Text
Imports System.Windows.Forms
Imports FluentAssertions
Imports Microsoft.VisualBasic.Logging
Imports Xunit

Namespace Microsoft.VisualBasic.Forms.Tests

    Public Class FileLogTraceListenerTests
        Inherits VbFileCleanupTestBase

        ' Scenario: verify the listener's default and updated properties using only a custom log directory.
        <WinFormsFact>
        Public Sub ListenerProperties()
            Dim testDirectory As String = CreateUniqueTestDirectory()
            Try
                Using listener As New FileLogTraceListener(NameOf(FileLogTraceListenerTests)) With {
                    .Location = LogFileLocation.Custom,
                    .CustomLocation = testDirectory}

                    Dim expectedBaseFileName As String = Path.GetFileNameWithoutExtension(Application.ExecutablePath)
                    listener.BaseFileName.Should.BeEquivalentTo(expectedBaseFileName)

                    listener.Name.Should.NotBeNull()

                    listener.AutoFlush.Should.BeFalse()
                    listener.AutoFlush = True
                    listener.AutoFlush.Should.BeTrue()

                    listener.IncludeHostName.Should.BeFalse()
                    listener.IncludeHostName = True
                    listener.IncludeHostName.Should.BeTrue()

                    listener.Append.Should.BeTrue()
                    listener.Append = False
                    listener.Append.Should.BeFalse()

                    listener.DiskSpaceExhaustedBehavior.Should.Be(DiskSpaceExhaustedOption.DiscardMessages)
                    listener.DiskSpaceExhaustedBehavior = DiskSpaceExhaustedOption.ThrowException
                    listener.DiskSpaceExhaustedBehavior.Should.Be(DiskSpaceExhaustedOption.ThrowException)

                    listener.FullLogFileName.Should.BeEquivalentTo(Path.Join(testDirectory, $"{expectedBaseFileName}.log"))

                    listener.LogFileCreationSchedule.Should.Be(LogFileCreationScheduleOption.None)
                    listener.LogFileCreationSchedule = LogFileCreationScheduleOption.Daily
                    listener.LogFileCreationSchedule.Should.Be(LogFileCreationScheduleOption.Daily)
                    listener.LogFileCreationSchedule = LogFileCreationScheduleOption.Weekly
                    listener.LogFileCreationSchedule.Should.Be(LogFileCreationScheduleOption.Weekly)

                    listener.MaxFileSize.Should.Be(5_000_000L)
                    listener.MaxFileSize = 500_000L
                    listener.MaxFileSize.Should.Be(500_000L)

                    listener.ReserveDiskSpace.Should.Be(10_000_000L)
                    listener.ReserveDiskSpace = 1_000_000L
                    listener.ReserveDiskSpace.Should.Be(1_000_000L)

                    listener.Delimiter.Should.Be(vbTab)
                    listener.Delimiter = ";"
                    listener.Delimiter.Should.Be(";")

                    listener.Encoding.Should.Be(Encoding.UTF8)
                    listener.Encoding = Encoding.ASCII
                    listener.Encoding.Should.Be(Encoding.ASCII)

                    listener.TraceOutputOptions.Should.Be(TraceOptions.None)
                    listener.TraceOutputOptions = TraceOptions.Callstack
                    listener.TraceOutputOptions.Should.Be(TraceOptions.Callstack)

                    CStr(TestAccessors.get_TestAccessor(listener).Dynamic.HostName).Should.NotBeEmpty()

                    Dim listenerStream As FileLogTraceListener.ReferencedStream = GetListenerStream(listener)
                    listenerStream.Should.NotBeNull()
                    listenerStream.IsInUse.Should.BeTrue()
                    listenerStream.FileSize.Should.Be(0)
                End Using
            Finally
                DeleteTestDirectory(testDirectory)
            End Try
        End Sub

        <WinFormsTheory>
        <NullAndEmptyStringData>
        Public Sub ListenerSetInvalidBaseFileNamePropertyThrows(value As String)
            Dim testDirectory As String = CreateTempDirectory()
            Using listener As New FileLogTraceListener(NameOf(FileLogTraceListenerTests)) _
                With {.Location = LogFileLocation.Custom, .CustomLocation = testDirectory}

                CType(Sub()
                          listener.BaseFileName = value
                      End Sub, Action).Should.Throw(Of ArgumentNullException)()
            End Using
        End Sub

        <WinFormsTheory>
        <InlineData(-1)>
        <InlineData(0)>
        <InlineData(999)>
        Public Sub ListenerSetInvalidMaxFileSizePropertiesThrows(value As Long)
            Dim testDirectory As String = CreateTempDirectory()
            Using listener As New FileLogTraceListener(NameOf(FileLogTraceListenerTests)) _
                With {.Location = LogFileLocation.Custom, .CustomLocation = testDirectory}

                CType(Sub()
                          listener.MaxFileSize = value
                      End Sub, Action).Should.Throw(Of ArgumentException)()
            End Using
        End Sub

        <WinFormsFact>
        Public Sub ListenerSetInvalidReserveDiskSpacePropertiesThrows()
            Dim testDirectory As String = CreateTempDirectory()
            Using listener As New FileLogTraceListener(NameOf(FileLogTraceListenerTests)) _
                With {.Location = LogFileLocation.Custom, .CustomLocation = testDirectory}

                CType(Sub()
                          listener.ReserveDiskSpace = -1
                      End Sub, Action).Should.Throw(Of ArgumentException)()
            End Using
        End Sub

        <WinFormsFact>
        Public Sub ConstructorDoesNotInitializeCustomLocation()
            Using listener As New FileLogTraceListener(NameOf(FileLogTraceListenerTests))
                CType(TestAccessors.get_TestAccessor(listener).Dynamic()._customLocation, String).Should.BeNull()
            End Using
        End Sub

        <WinFormsFact>
        Public Sub ListenerSetInvalidTraceOptionsPropertiesThrows()
            Dim testDirectory As String = CreateTempDirectory()
            Using listener As New FileLogTraceListener(NameOf(FileLogTraceListenerTests)) _
                With {.Location = LogFileLocation.Custom, .CustomLocation = testDirectory}

                CType(Sub()
                          listener.TraceOutputOptions = DirectCast(-1, TraceOptions)
                      End Sub, Action).Should.Throw(Of ArgumentException)()
            End Using
        End Sub

        ' Scenario: the CommonApplicationDirectory location places the log directly in the common
        ' application data folder. The path is resolved without opening a stream, so no log file
        ' is created in the shared folder.
        <WinFormsFact>
        Public Sub LocationPropertyWithCommonApplicationDirectoryLocation()
            Using listener As New FileLogTraceListener() With {
                .Location = LogFileLocation.CommonApplicationDirectory}

                AssertResolvedLogFileNameWithoutOpening(listener, Application.CommonAppDataPath)
            End Using
        End Sub

        <WinFormsFact>
        Public Sub LocationPropertyWithCustomLocation()
            Dim testCode As Action =
                Sub()
                    Dim testDirectory As String = CreateTempDirectory()
                    Using listener As New FileLogTraceListener() With {
                        .Location = LogFileLocation.Custom,
                        .CustomLocation = testDirectory}

                        listener.Location.Should.Be(LogFileLocation.Custom)
                        listener.CustomLocation.Should.Be(testDirectory)
                    End Using
                End Sub

            testCode.Should.NotThrow()
        End Sub

        <WinFormsFact>
        Public Sub LocationPropertyWithCustomLocationEmptyThrows()
            Dim testCode As Action =
                Sub()
                    Dim testDirectory As String = CreateTempDirectory()
                    Using listener As New FileLogTraceListener() With {
                        .Location = LogFileLocation.Custom,
                        .CustomLocation = String.Empty}
                    End Using
                End Sub

            testCode.Should.Throw(Of ArgumentException)()
        End Sub

        <WinFormsFact>
        Public Sub LocationPropertyWithCustomLocationNullThrows()
            Dim testCode As Action =
                Sub()
                    Dim testDirectory As String = CreateTempDirectory()
                    Using listener As New FileLogTraceListener() With {
                        .Location = LogFileLocation.Custom,
                        .CustomLocation = Nothing}
                    End Using
                End Sub

            testCode.Should.Throw(Of ArgumentNullException)()
        End Sub

        ' Scenario: the ExecutableDirectory location places the log next to the test executable. The
        ' path is resolved without opening a stream, so no log file is created in that folder.
        <WinFormsFact>
        Public Sub LocationPropertyWithExecutableDirectoryLocation()
            Using listener As New FileLogTraceListener() With {
                .Location = LogFileLocation.ExecutableDirectory}

                AssertResolvedLogFileNameWithoutOpening(listener, Path.GetDirectoryName(Application.ExecutablePath))
            End Using
        End Sub

        ' Scenario: the LocalUserApplicationDirectory location places the log directly in the user
        ' application data folder. The path is resolved without opening a stream, so no log file is
        ' created in the shared folder.
        <WinFormsFact>
        Public Sub LocationPropertyWithLocalUserApplicationDirectoryLocation()
            Using listener As New FileLogTraceListener() With {
                .Location = LogFileLocation.LocalUserApplicationDirectory}

                AssertResolvedLogFileNameWithoutOpening(listener, Application.UserAppDataPath)
            End Using
        End Sub

        ' Scenario: the TempDirectory location places the log directly in the system temporary folder.
        ' The path is resolved without opening a stream, so no log file is created in that folder.
        <WinFormsFact>
        Public Sub LocationPropertyWithTempDirectoryLocation()
            Using listener As New FileLogTraceListener() With {
                .Location = LogFileLocation.TempDirectory}

                AssertResolvedLogFileNameWithoutOpening(listener, Path.GetTempPath())
            End Using
        End Sub

        ' Scenario: selecting the Custom location without assigning CustomLocation falls back to the
        ' user application data folder. The path is resolved without opening a stream.
        <WinFormsFact>
        Public Sub LocationPropertyWithCustomLocationNotSetUsesUserAppDataPath()
            Using listener As New FileLogTraceListener() With {
                .Location = LogFileLocation.Custom}

                AssertResolvedLogFileNameWithoutOpening(listener, Application.UserAppDataPath)
            End Using
        End Sub

        ' Scenario: assigning CustomLocation switches Location to Custom, normalizes the path, creates
        ' the missing directory and uses it for the log file.
        <WinFormsFact>
        Public Sub CustomLocationPropertyCreatesNormalizedDirectoryAndSelectsCustomLocation()
            Dim testDirectory As String = CreateUniqueTestDirectory()
            Try
                Dim expectedDirectory As String = Path.Join(testDirectory, "logs")
                Dim unnormalizedDirectory As String = Path.Join(testDirectory, "unused", "..", "logs")
                Directory.Exists(expectedDirectory).Should.BeFalse()

                Using listener As New FileLogTraceListener() With {.BaseFileName = TestBaseFileName}
                    listener.Location.Should.Be(LogFileLocation.LocalUserApplicationDirectory)

                    listener.CustomLocation = unnormalizedDirectory

                    listener.Location.Should.Be(LogFileLocation.Custom)
                    listener.CustomLocation.Should.Be(expectedDirectory)
                    Directory.Exists(expectedDirectory).Should.BeTrue()
                    Directory.Exists(Path.Join(testDirectory, "unused")).Should.BeFalse()
                    listener.FullLogFileName.Should.Be(Path.Join(expectedDirectory, $"{TestBaseFileName}.log"))
                End Using
            Finally
                DeleteTestDirectory(testDirectory)
            End Try
        End Sub

        ' Scenario: the creation schedule controls the date stamp in the log file name: none, the
        ' current day, or the first day (Sunday) of the current week. Expectations are derived from
        ' dates read immediately before and after the name is selected, so a midnight rollover while
        ' the test runs (including between the weekly stamp's two separate clock reads) is accepted
        ' instead of causing a false failure.
        <WinFormsTheory>
        <InlineData(LogFileCreationScheduleOption.None)>
        <InlineData(LogFileCreationScheduleOption.Daily)>
        <InlineData(LogFileCreationScheduleOption.Weekly)>
        Public Sub FullLogFileNameUsesCreationScheduleDateStamp(schedule As LogFileCreationScheduleOption)
            Dim testDirectory As String = CreateUniqueTestDirectory()
            Try
                Using listener As New FileLogTraceListener() With {
                    .CustomLocation = testDirectory,
                    .BaseFileName = TestBaseFileName,
                    .LogFileCreationSchedule = schedule}

                    Dim before As Date = Now
                    Dim fullLogFileName As String = listener.FullLogFileName
                    Dim after As Date = Now

                    fullLogFileName.Should.BeOneOf(ExpectedLogFileNames(testDirectory, TestBaseFileName, schedule, before, after))
                    File.Exists(fullLogFileName).Should.BeTrue()
                End Using
            Finally
                DeleteTestDirectory(testDirectory)
            End Try
        End Sub

        ' Scenario: location, directory, base name and schedule supplied as configuration attributes
        ' select the log file path in the same way as the corresponding properties.
        <WinFormsFact>
        Public Sub FullLogFileNameUsesPathSettingsFromAttributes()
            Dim testDirectory As String = CreateUniqueTestDirectory()
            Try
                Using listener As New FileLogTraceListener()
                    listener.Attributes.Add("location", "Custom")
                    listener.Attributes.Add("customlocation", testDirectory)
                    listener.Attributes.Add("basefilename", "ConfiguredLog")
                    listener.Attributes.Add("logfilecreationschedule", "Daily")

                    ' Verify the configured directory before opening the log so a regression cannot
                    ' create a log file outside the test directory.
                    listener.Location.Should.Be(LogFileLocation.Custom)
                    listener.CustomLocation.Should.Be(testDirectory)
                    listener.BaseFileName.Should.Be("ConfiguredLog")
                    listener.LogFileCreationSchedule.Should.Be(LogFileCreationScheduleOption.Daily)

                    Dim before As Date = Now
                    Dim fullLogFileName As String = listener.FullLogFileName
                    Dim after As Date = Now

                    fullLogFileName.Should.BeOneOf(ExpectedLogFileNames(testDirectory, "ConfiguredLog", LogFileCreationScheduleOption.Daily, before, after))
                End Using
            Finally
                DeleteTestDirectory(testDirectory)
            End Try
        End Sub

        ' Scenario: changing a path-related setting while the log is open closes and releases the
        ' current file; later output goes to the newly selected file and earlier output stays in the
        ' original file.
        <WinFormsTheory>
        <InlineData(NameOf(FileLogTraceListener.BaseFileName))>
        <InlineData(NameOf(FileLogTraceListener.CustomLocation))>
        <InlineData(NameOf(FileLogTraceListener.LogFileCreationSchedule))>
        Public Sub ChangingPathSettingSwitchesToNewLogFile(settingName As String)
            Dim testDirectory As String = CreateUniqueTestDirectory()
            Try
                Dim originalFileName As String
                Dim switchedFileName As String
                Dim expectedFileNames As String()

                Using listener As New FileLogTraceListener() With {
                    .CustomLocation = testDirectory,
                    .BaseFileName = TestBaseFileName,
                    .ReserveDiskSpace = 0}

                    originalFileName = listener.FullLogFileName
                    originalFileName.Should.Be(ExpectedLogFileName(testDirectory, TestBaseFileName, LogFileCreationScheduleOption.None, Now))
                    listener.WriteLine("before switch")
                    Dim originalStream As FileLogTraceListener.ReferencedStream = GetListenerStream(listener)

                    Dim before As Date = Now
                    Select Case settingName
                        Case NameOf(FileLogTraceListener.BaseFileName)
                            listener.BaseFileName = "RenamedLog"
                        Case NameOf(FileLogTraceListener.CustomLocation)
                            listener.CustomLocation = Path.Join(testDirectory, "moved")
                        Case NameOf(FileLogTraceListener.LogFileCreationSchedule)
                            listener.LogFileCreationSchedule = LogFileCreationScheduleOption.Daily
                        Case Else
                            Throw New ArgumentOutOfRangeException(NameOf(settingName))
                    End Select

                    originalStream.IsInUse.Should.BeFalse()
                    AssertFileIsNotLocked(originalFileName)

                    listener.WriteLine("after switch")
                    switchedFileName = listener.FullLogFileName
                    Dim after As Date = Now

                    Select Case settingName
                        Case NameOf(FileLogTraceListener.BaseFileName)
                            expectedFileNames = {ExpectedLogFileName(testDirectory, "RenamedLog", LogFileCreationScheduleOption.None, before)}
                        Case NameOf(FileLogTraceListener.CustomLocation)
                            expectedFileNames = {ExpectedLogFileName(Path.Join(testDirectory, "moved"), TestBaseFileName, LogFileCreationScheduleOption.None, before)}
                        Case Else
                            expectedFileNames = ExpectedLogFileNames(testDirectory, TestBaseFileName, LogFileCreationScheduleOption.Daily, before, after)
                    End Select
                End Using

                switchedFileName.Should.BeOneOf(expectedFileNames)
                Dim originalContent As String = File.ReadAllText(originalFileName)
                originalContent.Should.Contain("before switch")
                originalContent.Should.NotContain("after switch")
                Dim switchedContent As String = File.ReadAllText(switchedFileName)
                switchedContent.Should.Contain("after switch")
                switchedContent.Should.NotContain("before switch")
            Finally
                DeleteTestDirectory(testDirectory)
            End Try
        End Sub

        ' Scenario: switching from the custom directory to a standard location closes and releases the
        ' custom log file and selects the standard directory. The new path is resolved without opening
        ' it, so nothing is written to the shared temporary folder.
        <WinFormsFact>
        Public Sub ChangingLocationClosesCustomLogFileAndSelectsStandardDirectory()
            Dim testDirectory As String = CreateUniqueTestDirectory()
            Try
                Dim originalFileName As String
                Using listener As New FileLogTraceListener() With {
                    .CustomLocation = testDirectory,
                    .BaseFileName = TestBaseFileName}

                    originalFileName = listener.FullLogFileName
                    Dim originalStream As FileLogTraceListener.ReferencedStream = GetListenerStream(listener)

                    listener.Location = LogFileLocation.TempDirectory

                    originalStream.IsInUse.Should.BeFalse()
                    AssertFileIsNotLocked(originalFileName)
                    AssertResolvedLogFileNameWithoutOpening(listener, Path.GetTempPath())
                End Using

                File.Exists(originalFileName).Should.BeTrue()
            Finally
                DeleteTestDirectory(testDirectory)
            End Try
        End Sub

        ' Scenario: assigning a path-related setting its current value (base file names compare
        ' case-insensitively) keeps the open stream and file name instead of switching files.
        <WinFormsTheory>
        <InlineData(NameOf(FileLogTraceListener.BaseFileName))>
        <InlineData(NameOf(FileLogTraceListener.CustomLocation))>
        <InlineData(NameOf(FileLogTraceListener.Location))>
        <InlineData(NameOf(FileLogTraceListener.LogFileCreationSchedule))>
        Public Sub SettingPathSettingToCurrentValueKeepsOpenLogFile(settingName As String)
            Dim testDirectory As String = CreateUniqueTestDirectory()
            Try
                Using listener As New FileLogTraceListener() With {
                    .CustomLocation = testDirectory,
                    .BaseFileName = TestBaseFileName}

                    Dim originalFileName As String = listener.FullLogFileName
                    Dim originalStream As FileLogTraceListener.ReferencedStream = GetListenerStream(listener)

                    Select Case settingName
                        Case NameOf(FileLogTraceListener.BaseFileName)
                            listener.BaseFileName = TestBaseFileName.ToUpperInvariant()
                            listener.BaseFileName.Should.Be(TestBaseFileName)
                        Case NameOf(FileLogTraceListener.CustomLocation)
                            listener.CustomLocation = testDirectory
                        Case NameOf(FileLogTraceListener.Location)
                            listener.Location = LogFileLocation.Custom
                        Case NameOf(FileLogTraceListener.LogFileCreationSchedule)
                            listener.LogFileCreationSchedule = LogFileCreationScheduleOption.None
                        Case Else
                            Throw New ArgumentOutOfRangeException(NameOf(settingName))
                    End Select

                    originalStream.IsInUse.Should.BeTrue()
                    GetListenerStream(listener).Should.BeSameAs(originalStream)
                    listener.FullLogFileName.Should.Be(originalFileName)
                End Using
            Finally
                DeleteTestDirectory(testDirectory)
            End Try
        End Sub

        ' Scenario: when one of two listeners sharing a log file switches to a new base name, only its
        ' own reference is released. The other listener keeps writing to the original file, and a new
        ' appending listener joins that still-open file instead of selecting a numbered alternate.
        <WinFormsFact>
        Public Sub ChangingPathSettingOnSharedLogFileKeepsFileOpenForOtherListener()
            Dim testDirectory As String = CreateUniqueTestDirectory()
            Try
                Dim sharedFileName As String
                Dim renamedFileName As String
                Using first As New FileLogTraceListener() With {
                    .CustomLocation = testDirectory,
                    .BaseFileName = TestBaseFileName,
                    .ReserveDiskSpace = 0}

                    Using second As New FileLogTraceListener() With {
                        .CustomLocation = testDirectory,
                        .BaseFileName = TestBaseFileName,
                        .ReserveDiskSpace = 0}

                        sharedFileName = first.FullLogFileName
                        second.FullLogFileName.Should.Be(sharedFileName)
                        Dim sharedStream As FileLogTraceListener.ReferencedStream = GetListenerStream(second)
                        GetListenerStream(first).Should.BeSameAs(sharedStream)

                        first.BaseFileName = "RenamedLog"

                        sharedStream.IsInUse.Should.BeTrue()
                        GetListenerStream(second).Should.BeSameAs(sharedStream)
                        first.WriteLine("first listener after switch")
                        second.WriteLine("second listener after switch")
                        renamedFileName = first.FullLogFileName
                        renamedFileName.Should.Be(ExpectedLogFileName(testDirectory, "RenamedLog", LogFileCreationScheduleOption.None, Now))

                        Using third As New FileLogTraceListener() With {
                            .CustomLocation = testDirectory,
                            .BaseFileName = TestBaseFileName,
                            .ReserveDiskSpace = 0}

                            third.FullLogFileName.Should.Be(sharedFileName)
                            GetListenerStream(third).Should.BeSameAs(sharedStream)
                            third.WriteLine("third listener")
                        End Using
                    End Using
                End Using

                Dim sharedContent As String = File.ReadAllText(sharedFileName)
                sharedContent.Should.Contain("second listener after switch")
                sharedContent.Should.Contain("third listener")
                sharedContent.Should.NotContain("first listener after switch")
                File.ReadAllText(renamedFileName).Should.Contain("first listener after switch")
                File.Exists(ExpectedAlternateFileName(testDirectory, 1)).Should.BeFalse()
            Finally
                DeleteTestDirectory(testDirectory)
            End Try
        End Sub

        ' Scenario: while another listener in the process has the log open, listeners that overwrite
        ' instead of appending select the next numbered alternate file name.
        <WinFormsFact>
        Public Sub OverwritingListenersSelectNumberedAlternateFileNames()
            Dim testDirectory As String = CreateUniqueTestDirectory()
            Try
                Using first As New FileLogTraceListener() With {
                    .CustomLocation = testDirectory,
                    .BaseFileName = TestBaseFileName}

                    first.FullLogFileName.Should.Be(ExpectedLogFileName(testDirectory, TestBaseFileName, LogFileCreationScheduleOption.None, Now))

                    Using second As New FileLogTraceListener() With {
                        .CustomLocation = testDirectory,
                        .BaseFileName = TestBaseFileName,
                        .Append = False}

                        second.FullLogFileName.Should.Be(ExpectedAlternateFileName(testDirectory, 1))

                        Using third As New FileLogTraceListener() With {
                            .CustomLocation = testDirectory,
                            .BaseFileName = TestBaseFileName,
                            .Append = False}

                            third.FullLogFileName.Should.Be(ExpectedAlternateFileName(testDirectory, 2))
                        End Using
                    End Using
                End Using
            Finally
                DeleteTestDirectory(testDirectory)
            End Try
        End Sub

        ' Scenario: an appending listener shares the file that another listener in the process already
        ' has open instead of selecting an alternate name, so both listeners write to one file.
        <WinFormsFact>
        Public Sub AppendingListenersShareOpenLogFile()
            Dim testDirectory As String = CreateUniqueTestDirectory()
            Try
                Dim sharedFileName As String
                Using first As New FileLogTraceListener() With {
                    .CustomLocation = testDirectory,
                    .BaseFileName = TestBaseFileName,
                    .ReserveDiskSpace = 0}

                    Using second As New FileLogTraceListener() With {
                        .CustomLocation = testDirectory,
                        .BaseFileName = TestBaseFileName,
                        .ReserveDiskSpace = 0}

                        sharedFileName = first.FullLogFileName
                        second.FullLogFileName.Should.Be(sharedFileName)
                        first.WriteLine("first listener")
                        second.WriteLine("second listener")
                    End Using
                End Using

                Dim content As String = File.ReadAllText(sharedFileName)
                content.Should.Contain("first listener")
                content.Should.Contain("second listener")
                File.Exists(ExpectedAlternateFileName(testDirectory, 1)).Should.BeFalse()
            Finally
                DeleteTestDirectory(testDirectory)
            End Try
        End Sub

        ' Scenario: when log file names are locked by another owner, the listener skips each locked name
        ' and opens the first free numbered alternate, for both appending and overwriting listeners,
        ' leaving the locked files untouched.
        <WinFormsTheory>
        <InlineData(1, True)>
        <InlineData(2, True)>
        <InlineData(1, False)>
        <InlineData(2, False)>
        Public Sub LockedLogFilesSelectNextFreeAlternateFileName(lockedFileCount As Integer, append As Boolean)
            Dim testDirectory As String = CreateUniqueTestDirectory()
            Dim lockedStreams As New List(Of FileStream)
            Try
                For i As Integer = 0 To lockedFileCount - 1
                    Dim lockedFileName As String = If(i = 0,
                        ExpectedLogFileName(testDirectory, TestBaseFileName, LogFileCreationScheduleOption.None, Now),
                        ExpectedAlternateFileName(testDirectory, i))
                    lockedStreams.Add(New FileStream(lockedFileName, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                Next

                Using listener As New FileLogTraceListener() With {
                    .CustomLocation = testDirectory,
                    .BaseFileName = TestBaseFileName,
                    .Append = append}

                    listener.FullLogFileName.Should.Be(ExpectedAlternateFileName(testDirectory, lockedFileCount))
                End Using

                For Each lockedStream As FileStream In lockedStreams
                    lockedStream.Length.Should.Be(0)
                Next
            Finally
                For Each lockedStream As FileStream In lockedStreams
                    lockedStream.Dispose()
                Next

                DeleteTestDirectory(testDirectory)
            End Try
        End Sub

        Private Const TestBaseFileName As String = "PathSelectionLog"

        Private Shared Sub AssertFileIsNotLocked(fileName As String)
            Using exclusiveStream As New FileStream(fileName, FileMode.Open, FileAccess.ReadWrite, FileShare.None)
            End Using
        End Sub

        Private Shared Sub AssertResolvedLogFileNameWithoutOpening(listener As FileLogTraceListener, expectedDirectory As String)
            Dim accessor As Object = TestAccessors.get_TestAccessor(listener).Dynamic
            CStr(accessor.LogFileName).Should.Be(Path.Join(expectedDirectory, listener.BaseFileName))
            CType(accessor._stream, FileLogTraceListener.ReferencedStream).Should.BeNull()
        End Sub

        Private Shared Sub DeleteTestDirectory(testDirectory As String)
            If Directory.Exists(testDirectory) Then
                Directory.Delete(testDirectory, recursive:=True)
            End If
        End Sub

        Private Shared Function ExpectedAlternateFileName(logDirectory As String, fileNumber As Integer) As String
            Return Path.GetFullPath(Path.Join(logDirectory, FormattableString.Invariant($"{TestBaseFileName}-{fileNumber}.log")))
        End Function

        Private Shared Function ExpectedLogFileName(
            logDirectory As String,
            baseFileName As String,
            schedule As LogFileCreationScheduleOption,
            day As Date) As String

            Dim fileName As String = baseFileName
            Select Case schedule
                Case LogFileCreationScheduleOption.Daily
                    fileName &= $"-{day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}"
                Case LogFileCreationScheduleOption.Weekly
                    fileName &= $"-{day.Date.AddDays(-CInt(day.DayOfWeek)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}"
            End Select

            Return Path.GetFullPath(Path.Join(logDirectory, $"{fileName}.log"))
        End Function

        ' Returns every name the listener may legitimately select when the clock advances between the
        ' before and after reads. The weekly stamp reads the clock twice (the date and the day of the
        ' week), so a rollover between those reads can combine the earlier date with the later day.
        Private Shared Function ExpectedLogFileNames(
            logDirectory As String,
            baseFileName As String,
            schedule As LogFileCreationScheduleOption,
            before As Date,
            after As Date) As String()

            Dim names As New List(Of String) From {
                ExpectedLogFileName(logDirectory, baseFileName, schedule, before),
                ExpectedLogFileName(logDirectory, baseFileName, schedule, after)}

            If schedule = LogFileCreationScheduleOption.Weekly Then
                Dim mixedStamp As String = before.Date.AddDays(-CInt(after.DayOfWeek)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                names.Add(Path.GetFullPath(Path.Join(logDirectory, $"{baseFileName}-{mixedStamp}.log")))
            End If

            Return names.ToArray()
        End Function

        Private Shared Function GetListenerStream(listener As FileLogTraceListener) As FileLogTraceListener.ReferencedStream
            Return CType(TestAccessors.get_TestAccessor(listener).Dynamic.ListenerStream, FileLogTraceListener.ReferencedStream)
        End Function

        Private Function CreateUniqueTestDirectory(<CallerMemberName> Optional memberName As String = Nothing) As String
            Return CreateTempDirectory($"{memberName}{Guid.NewGuid():N}")
        End Function

    End Class
End Namespace