// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using Windows.Win32.UI.Controls.Dialogs;
using static Windows.Win32.UI.Controls.Dialogs.OPEN_FILENAME_FLAGS;

namespace System.Windows.Forms.Tests;

public class OpenFileDialogTests
{
    [WinFormsFact]
    public void OpenFileDialog_Ctor_Default()
    {
        using OpenFileDialog dialog = new();
        Assert.True(dialog.CheckFileExists);
        Assert.False(dialog.Multiselect);
        Assert.False(dialog.ReadOnlyChecked);
        Assert.True(dialog.SelectReadOnly);
        Assert.False(dialog.ShowPreview);
        Assert.False(dialog.ShowReadOnly);
    }

    [WinFormsTheory]
    [BoolData]
    public void OpenFileDialog_CheckFileExists_Set_GetReturnsExpected(bool value)
    {
        using OpenFileDialog dialog = new()
        {
            CheckFileExists = value
        };
        Assert.Equal(value, dialog.CheckFileExists);

        // Set same.
        dialog.CheckFileExists = value;
        Assert.Equal(value, dialog.CheckFileExists);

        // Set different.
        dialog.CheckFileExists = !value;
        Assert.Equal(!value, dialog.CheckFileExists);
    }

    [WinFormsTheory]
    [BoolData]
    public void OpenFileDialog_Multiselect_Set_GetReturnsExpected(bool value)
    {
        using OpenFileDialog dialog = new()
        {
            Multiselect = value
        };
        Assert.Equal(value, dialog.Multiselect);

        // Set same.
        dialog.Multiselect = value;
        Assert.Equal(value, dialog.Multiselect);

        // Set different.
        dialog.Multiselect = !value;
        Assert.Equal(!value, dialog.Multiselect);
    }

    [WinFormsTheory]
    [BoolData]
    public void OpenFileDialog_ReadOnlyChecked_Set_GetReturnsExpected(bool value)
    {
        using OpenFileDialog dialog = new()
        {
            ReadOnlyChecked = value
        };
        Assert.Equal(value, dialog.ReadOnlyChecked);

        // Set same.
        dialog.ReadOnlyChecked = value;
        Assert.Equal(value, dialog.ReadOnlyChecked);

        // Set different.
        dialog.ReadOnlyChecked = !value;
        Assert.Equal(!value, dialog.ReadOnlyChecked);
    }

    [WinFormsTheory]
    [BoolData]
    public void OpenFileDialog_SelectReadOnly_Set_GetReturnsExpected(bool value)
    {
        using OpenFileDialog dialog = new()
        {
            SelectReadOnly = value
        };
        Assert.Equal(value, dialog.SelectReadOnly);

        // Set same.
        dialog.SelectReadOnly = value;
        Assert.Equal(value, dialog.SelectReadOnly);

        // Set different.
        dialog.SelectReadOnly = !value;
        Assert.Equal(!value, dialog.SelectReadOnly);
    }

    [WinFormsTheory]
    [BoolData]
    public void OpenFileDialog_ShowPreview_Set_GetReturnsExpected(bool value)
    {
        using OpenFileDialog dialog = new()
        {
            ShowPreview = value
        };
        Assert.Equal(value, dialog.ShowPreview);

        // Set same.
        dialog.ShowPreview = value;
        Assert.Equal(value, dialog.ShowPreview);

        // Set different.
        dialog.ShowPreview = !value;
        Assert.Equal(!value, dialog.ShowPreview);
    }

    [WinFormsTheory]
    [BoolData]
    public void OpenFileDialog_ShowReadOnly_Set_GetReturnsExpected(bool value)
    {
        using OpenFileDialog dialog = new()
        {
            ShowReadOnly = value
        };
        Assert.Equal(value, dialog.ShowReadOnly);

        // Set same.
        dialog.ShowReadOnly = value;
        Assert.Equal(value, dialog.ShowReadOnly);

        // Set different.
        dialog.ShowReadOnly = !value;
        Assert.Equal(!value, dialog.ShowReadOnly);
    }

    [WinFormsFact]
    public void OpenFileDialog_Reset_Invoke_Success()
    {
        using OpenFileDialog dialog = new()
        {
            CheckFileExists = false,
            Multiselect = true,
            ReadOnlyChecked = true,
            SelectReadOnly = false,
            ShowPreview = true,
            ShowReadOnly = true
        };

        dialog.Reset();
        Assert.True(dialog.CheckFileExists);
        Assert.False(dialog.Multiselect);
        Assert.False(dialog.ReadOnlyChecked);
        Assert.True(dialog.SelectReadOnly);
        Assert.False(dialog.ShowPreview);
        Assert.False(dialog.ShowReadOnly);
    }

    [WinFormsFact]
    public void OpenFileDialog_OpenFile_SelectedFile_ReturnsReadOnlyStreamSharedForReading()
    {
        // The stream returned for the selected file must expose its contents, refuse writes,
        // and allow other readers but not writers or deletion while it is open.
        using TempFile file = TempFile.Create("selected content");
        using OpenFileDialog dialog = new() { FileName = file.Path };

        using (Stream stream = dialog.OpenFile())
        {
            Assert.True(stream.CanRead);
            Assert.False(stream.CanWrite);
            using (StreamReader reader = new(stream, leaveOpen: true))
            {
                Assert.Equal("selected content", reader.ReadToEnd());
            }

            using (FileStream otherReader = new(file.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                Assert.True(otherReader.CanRead);
            }

            Assert.Throws<IOException>(() =>
            {
                using FileStream writer = new(file.Path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
            });

            Assert.Throws<IOException>(() => File.Delete(file.Path));
            file.AssertExists();
        }

        Assert.Equal(file.Path, dialog.FileName);
        Assert.Equal("selected content", file.ReadAllText());
    }

    [WinFormsFact]
    public void OpenFileDialog_OpenFile_MissingFile_ThrowsFileNotFoundException()
    {
        // When the selected file no longer exists, the file system error reaches the caller
        // unchanged and the selection is kept.
        string path;
        using (TempFile file = TempFile.Create("deleted"))
        {
            path = file.Path;
        }

        Assert.False(File.Exists(path));
        using OpenFileDialog dialog = new() { FileName = path };

        FileNotFoundException exception = Assert.Throws<FileNotFoundException>(dialog.OpenFile);
        Assert.Equal(path, exception.FileName);
        Assert.Equal(path, dialog.FileName);
    }

    [WinFormsFact]
    public void OpenFileDialog_OpenFile_FileLockedExclusively_ThrowsIOException()
    {
        // When another handle holds the selected file without sharing, the sharing violation
        // reaches the caller unchanged and the selection is kept.
        using TempFile file = TempFile.Create("locked");
        using OpenFileDialog dialog = new() { FileName = file.Path };
        using FileStream exclusive = new(file.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Assert.Throws<IOException>(dialog.OpenFile);
        Assert.Equal(file.Path, dialog.FileName);
    }

    [WinFormsFact]
    public void OpenFileDialog_OpenFile_NoSelection_ThrowsIndexOutOfRangeException()
    {
        // Without any selected file there is no first file name to open.
        using OpenFileDialog dialog = new();
        Assert.Empty(dialog.FileNames);

        Assert.Throws<IndexOutOfRangeException>(dialog.OpenFile);
    }

    [WinFormsFact]
    public void OpenFileDialog_OpenFile_EmptyFileName_ThrowsArgumentException()
    {
        // An explicitly empty file name is passed to the file system, which rejects it.
        using OpenFileDialog dialog = new() { FileName = string.Empty };
        Assert.Equal(new[] { string.Empty }, dialog.FileNames);

        Assert.Throws<ArgumentException>(dialog.OpenFile);
    }

    [WinFormsTheory]
    [InlineData(false, 1, false, false)]
    [InlineData(false, 1, true, false)]
    [InlineData(true, 1, false, false)]
    [InlineData(true, 1, true, false)]
    [InlineData(true, 2, false, false)]
    [InlineData(true, 2, true, false)]
    [InlineData(false, 1, false, true)]
    [InlineData(true, 2, true, true)]
    public void OpenFileDialog_FileOk_AcceptOrCancel_CommitsOrRestoresSelection(
        bool multiselect,
        int fileCount,
        bool cancel,
        bool initiallyReadOnly)
    {
        // The dialog reports one or more files, a different filter, and the opposite read-only box state.
        // FileOk handlers see that candidate selection. Accepting commits it and lets the dialog close,
        // while cancelling vetoes the close and restores the previous selection, filter index, and read-only state.
        // CheckFileExists is off so that a parsing regression fails an assertion instead of showing a prompt.
        string directory = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string first = CreateFile(directory, "first.txt", "first");
            string second = CreateFile(directory, "second.txt", "second");
            string previous = Path.Join(directory, "previous.txt");
            string[] expected = fileCount == 1 ? [first] : [first, second];
            string buffer = fileCount == 1 ? first : $"{directory}\0first.txt\0second.txt\0";

            using OpenFileDialog dialog = new()
            {
                Filter = "Text files|*.txt|All files|*.*",
                FilterIndex = 1,
                Multiselect = multiselect,
                CheckFileExists = false,
                ReadOnlyChecked = initiallyReadOnly,
                FileName = previous
            };

            int callCount = 0;
            dialog.FileOk += (sender, e) =>
            {
                Assert.Same(dialog, sender);
                Assert.Equal(expected, dialog.FileNames);
                Assert.Equal(2, dialog.FilterIndex);
                Assert.Equal(!initiallyReadOnly, dialog.ReadOnlyChecked);
                callCount++;
                e.Cancel = cancel;
            };

            nint result = SendFileOk(dialog, buffer, nativeFilterIndex: 2, initiallyReadOnly ? default : OFN_READONLY);

            Assert.Equal(1, callCount);
            Assert.Equal(multiselect, dialog.Multiselect);
            Assert.False(dialog.CheckFileExists);
            if (cancel)
            {
                Assert.Equal(-1, result);
                Assert.Equal(new[] { previous }, dialog.FileNames);
                Assert.Equal(1, dialog.FilterIndex);
                Assert.Equal(initiallyReadOnly, dialog.ReadOnlyChecked);
            }
            else
            {
                Assert.Equal(0, result);
                Assert.Equal(expected, dialog.FileNames);
                Assert.Equal(first, dialog.FileName);
                Assert.Equal(2, dialog.FilterIndex);
                Assert.Equal(!initiallyReadOnly, dialog.ReadOnlyChecked);

                using Stream stream = dialog.OpenFile();
                using StreamReader reader = new(stream);
                Assert.Equal("first", reader.ReadToEnd());
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [WinFormsFact]
    public void OpenFileDialog_FileOk_AcceptAfterCancel_KeepsOnlyAcceptedSelection()
    {
        // A selection rejected by a FileOk handler leaves no trace once a later selection is accepted.
        string directory = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string rejected = CreateFile(directory, "rejected.txt", "rejected");
            string accepted = CreateFile(directory, "accepted.txt", "accepted");

            using OpenFileDialog dialog = new()
            {
                Filter = "Text files|*.txt|All files|*.*",
                ShowReadOnly = true
            };

            int callCount = 0;
            dialog.FileOk += (sender, e) =>
            {
                callCount++;
                e.Cancel = callCount == 1;
            };

            Assert.Equal(-1, SendFileOk(dialog, rejected, nativeFilterIndex: 2, OFN_READONLY));
            Assert.Empty(dialog.FileNames);
            Assert.Equal(1, dialog.FilterIndex);
            Assert.False(dialog.ReadOnlyChecked);

            Assert.Equal(0, SendFileOk(dialog, accepted, nativeFilterIndex: 1, default));
            Assert.Equal(2, callCount);
            Assert.Equal(new[] { accepted }, dialog.FileNames);
            Assert.Equal(1, dialog.FilterIndex);
            Assert.False(dialog.ReadOnlyChecked);
            Assert.True(dialog.ShowReadOnly);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [WinFormsFact]
    public void OpenFileDialog_FileOk_MultiselectFullyQualifiedName_KeptUnchanged()
    {
        // A multiselect result may mix names relative to the reported folder with fully qualified paths.
        // Fully qualified paths are returned as is rather than being joined to the folder.
        string directory = Directory.CreateTempSubdirectory().FullName;
        string otherDirectory = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string first = CreateFile(directory, "first.txt", "first");
            string other = CreateFile(otherDirectory, "other.txt", "other");

            using OpenFileDialog dialog = new() { Multiselect = true, CheckFileExists = false };

            Assert.Equal(0, SendFileOk(dialog, $"{directory}\0first.txt\0{other}\0", nativeFilterIndex: 1, default));
            Assert.Equal(new[] { first, other }, dialog.FileNames);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
            Directory.Delete(otherDirectory, recursive: true);
        }
    }

    [WinFormsFact]
    public void OpenFileDialog_FileOk_AfterShareViolation_SecondNotificationIgnored()
    {
        // After a sharing violation the legacy dialog sends two FileOk notifications for one acceptance.
        // Only the first raises FileOk; the duplicate is vetoed without raising it, and later
        // notifications are handled normally again.
        using TempFile file = TempFile.Create("shared");
        using OpenFileDialog dialog = new();

        int callCount = 0;
        dialog.FileOk += (sender, e) => callCount++;

        Assert.Equal(0, SendNotification(dialog, PInvoke.CDN_SHAREVIOLATION, file.Path, nativeFilterIndex: 1, default));
        Assert.Equal(0, callCount);

        Assert.Equal(0, SendFileOk(dialog, file.Path, nativeFilterIndex: 1, default));
        Assert.Equal(1, callCount);
        Assert.Equal(file.Path, dialog.FileName);

        Assert.Equal(-1, SendFileOk(dialog, file.Path, nativeFilterIndex: 1, default));
        Assert.Equal(1, callCount);

        Assert.Equal(0, SendFileOk(dialog, file.Path, nativeFilterIndex: 1, default));
        Assert.Equal(2, callCount);
    }

    [WinFormsTheory]
    [InlineData(null, 1u, true, true, new string[] { "report.txt", "report.log", "report.dat" }, "report.txt")]
    [InlineData(null, 2u, true, true, new string[] { "report.txt", "report.log", "report.dat" }, "report.log")]
    [InlineData("dat", 1u, true, true, new string[] { "report.dat", "report.txt", "report.log" }, "report.dat")]
    [InlineData("dat", 1u, false, true, new string[0], "report.dat")]
    [InlineData("dat", 1u, false, false, new string[0], "report")]
    [InlineData(null, 3u, false, true, new string[0], "report")]
    public void OpenFileDialog_FileOk_NameWithoutExtension_ResolvedFromFilterSettings(
        string defaultExt,
        uint nativeFilterIndex,
        bool checkFileExists,
        bool validateNames,
        string[] existingFiles,
        string expectedFileName)
    {
        // A name typed without an extension is completed from DefaultExt and the extensions of the filter
        // chosen in the dialog, and turning off ValidateNames leaves the typed name untouched. Whenever
        // CheckFileExists is on, every candidate file exists so that a resolution regression fails an
        // assertion instead of showing a missing-file prompt.
        string directory = Directory.CreateTempSubdirectory().FullName;
        try
        {
            foreach (string existingFile in existingFiles)
            {
                CreateFile(directory, existingFile, existingFile);
            }

            CreateFile(directory, "report", "report");

            using OpenFileDialog dialog = new()
            {
                Filter = "Text files|*.txt|Log files|*.log|All files|*.*",
                DefaultExt = defaultExt,
                CheckFileExists = checkFileExists,
                ValidateNames = validateNames
            };

            string[] fileNamesInFileOk = null;
            dialog.FileOk += (sender, e) => fileNamesInFileOk = dialog.FileNames;

            Assert.Equal(0, SendFileOk(dialog, Path.Join(directory, "report"), nativeFilterIndex, default));

            string expected = Path.Join(directory, expectedFileName);
            Assert.Equal(new[] { expected }, fileNamesInFileOk);
            Assert.Equal(new[] { expected }, dialog.FileNames);
            Assert.Equal((int)nativeFilterIndex, dialog.FilterIndex);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateFile(string directory, string name, string contents)
    {
        string path = Path.Join(directory, name);
        File.WriteAllText(path, contents);
        return path;
    }

    // Sends the CDN_FILEOK notification that the legacy dialog raises when the user accepts a selection,
    // without displaying any dialog. A result of -1 tells the native dialog to stay open.
    private static nint SendFileOk(
        OpenFileDialog dialog,
        string fileBuffer,
        uint nativeFilterIndex,
        OPEN_FILENAME_FLAGS nativeFlags)
        => SendNotification(dialog, PInvoke.CDN_FILEOK, fileBuffer, nativeFilterIndex, nativeFlags);

    // Sends a legacy dialog WM_NOTIFY notification to the hook procedure with a null window handle,
    // so no native window is involved.
    private static unsafe nint SendNotification(
        OpenFileDialog dialog,
        uint code,
        string fileBuffer,
        uint nativeFilterIndex,
        OPEN_FILENAME_FLAGS nativeFlags)
    {
        char[] buffer = new char[fileBuffer.Length + 260];
        fileBuffer.CopyTo(buffer);

        fixed (char* pBuffer = buffer)
        {
            OPENFILENAME ofn = new()
            {
                lStructSize = (uint)sizeof(OPENFILENAME),
                lpstrFile = pBuffer,
                nMaxFile = (uint)buffer.Length,
                nFilterIndex = nativeFilterIndex,
                Flags = nativeFlags
            };

            OFNOTIFY notify = new()
            {
                hdr = new NMHDR { code = code },
                lpOFN = &ofn
            };

            return (nint)dialog.TestAccessor.Dynamic.HookProc(
                IntPtr.Zero,
                (int)PInvokeCore.WM_NOTIFY,
                IntPtr.Zero,
                (IntPtr)(&notify));
        }
    }
}
