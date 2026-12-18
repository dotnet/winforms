// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text;
using Microsoft.DotNet.RemoteExecutor;
using Microsoft.VisualBasic.FileIO;
using SearchOption = Microsoft.VisualBasic.FileIO.SearchOption;

namespace Microsoft.VisualBasic.MyServices.Tests;

// File tests cloned from Microsoft.VisualBasic.FileIO.Tests.FileSystemTests.
public class FileSystemProxyTests : FileCleanupTestBase
{
    private const string DestData = "xXy";
    private const string SourceData = "aAb";

    private readonly FileSystemProxy _fileSystem = new Devices.ServerComputer().FileSystem;

    protected override void Dispose(bool disposing)
    {
        // Remove this test's owned fixtures; the base class only deletes an empty test directory.
        try
        {
            Directory.Delete(TestDirectory, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        base.Dispose(disposing);
    }

    private static bool HasExpectedData(string FileNameWithPath, string ExpectedData)
    {
        string actualData = File.ReadAllText(FileNameWithPath);
        return ExpectedData == actualData;
    }

    private static void WriteFile(string FileName, string TestData)
    {
        File.WriteAllText(FileName, TestData);
    }

    [Fact]
    public void CombinePathTest_BadBaseDirectory_RelativePath()
    {
        Assert.Throws<ArgumentNullException>(() => _fileSystem.CombinePath(null, "Test2"));
        Assert.Throws<ArgumentNullException>(() => _fileSystem.CombinePath("", "Test2"));
    }

    [Fact]
    public void CombinePathTest_BaseDirectory_RelativePath()
    {
        var TestDirInfo = new DirectoryInfo(TestDirectory);
        string Root = TestDirInfo.Root.Name;
        Assert.Equal(_fileSystem.CombinePath(Root, "Test2"), Path.Join(Root, "Test2"));
    }

    [Fact]
    public void CombinePathTest_RootDirectory_RelativePath()
    {
        Assert.Equal(_fileSystem.CombinePath(TestDirectory, null), TestDirectory);
        Assert.Equal(_fileSystem.CombinePath(TestDirectory, ""), TestDirectory);
        Assert.Equal(_fileSystem.CombinePath(TestDirectory, "Test"), Path.Join(TestDirectory, "Test"));
    }

    [Fact]
    public void CombinePath_NormalizesDotSegmentsAndTrailingSeparator()
    {
        // Combining noncanonical parts resolves dot segments and removes the final separator.
        string baseDirectory = Path.Join(TestDirectory, ".");
        Assert.Equal(Path.Join(TestDirectory, "result"), _fileSystem.CombinePath(baseDirectory, @"unused\..\result\"));
    }

    [Fact]
    public void CombinePath_RejectsMalformedParts()
    {
        // A NUL in either supplied path is invalid.
        Assert.Throws<ArgumentException>(() => _fileSystem.CombinePath(TestDirectory + "\0", "result"));
        Assert.Throws<ArgumentException>(() => _fileSystem.CombinePath(TestDirectory, "re\0sult"));
    }

    [Fact]
    public void CombinePath_WithoutRelativePathOnlyRequiresNonemptyBase()
    {
        // With no second path, a nonempty base is still required but is returned verbatim.
        Assert.Throws<ArgumentNullException>("baseDirectory", () => _fileSystem.CombinePath(null, null));
        Assert.Throws<ArgumentNullException>("baseDirectory", () => _fileSystem.CombinePath("", ""));
        string malformedBase = TestDirectory + "\0";
        Assert.Equal(malformedBase, _fileSystem.CombinePath(malformedBase, null));
        Assert.Equal(malformedBase, _fileSystem.CombinePath(malformedBase, ""));
    }

    [Fact]
    public void CopyDirectory_SourceDirectoryName_DestinationDirectoryName()
    {
        string FullPathToSourceDirectory = Path.Join(TestDirectory, "SourceDirectory");
        Directory.CreateDirectory(FullPathToSourceDirectory);
        for (int i = 0; i < 6; i++)
        {
            CreateTestFile(SourceData, PathFromBase: "SourceDirectory", TestFileName: $"NewFile{i}");
        }

        string FullPathToTargetDirectory = Path.Join(TestDirectory, "TargetDirectory");
        _fileSystem.CopyDirectory(FullPathToSourceDirectory, FullPathToTargetDirectory);
        Assert.Equal(Directory.GetFiles(FullPathToSourceDirectory).Length, Directory.GetFiles(FullPathToTargetDirectory).Length);
        foreach (string CurrentFile in Directory.GetFiles(FullPathToTargetDirectory))
        {
            // Ensure copy transferred written data
            Assert.True(HasExpectedData(CurrentFile, SourceData));
        }

        Directory.Delete(FullPathToTargetDirectory, recursive: true);
        Directory.CreateDirectory(FullPathToTargetDirectory);
        CreateTestFile(TestData: SourceData, PathFromBase: "TargetDirectory", TestFileName: $"NewFile0");
        Assert.Throws<IOException>(() => _fileSystem.CopyDirectory(FullPathToSourceDirectory, FullPathToTargetDirectory));
    }

    [Fact]
    public void CopyDirectory_SourceDirectoryName_DestinationDirectoryName_OverwriteFalse()
    {
        string FullPathToSourceDirectory = Path.Join(TestDirectory, "SourceDirectory");
        string FullPathToTargetDirectory = Path.Join(TestDirectory, "TargetDirectory");
        Directory.CreateDirectory(FullPathToSourceDirectory);
        for (int i = 0; i < 6; i++)
        {
            CreateTestFile(SourceData, PathFromBase: "SourceDirectory", TestFileName: $"NewFile{i}");
        }

        _fileSystem.CopyDirectory(FullPathToSourceDirectory, FullPathToTargetDirectory, overwrite: false);
        Assert.Equal(Directory.GetFiles(FullPathToSourceDirectory).Length, Directory.GetFiles(FullPathToTargetDirectory).Length);
        foreach (string CurrentFile in Directory.GetFiles(FullPathToTargetDirectory))
        {
            // Ensure copy transferred written data
            Assert.True(HasExpectedData(CurrentFile, SourceData));
        }

        Directory.Delete(FullPathToTargetDirectory, recursive: true);
        Directory.CreateDirectory(FullPathToTargetDirectory);
        CreateTestFile(DestData, PathFromBase: "TargetDirectory", TestFileName: $"NewFile0");
        Assert.Throws<IOException>(() => _fileSystem.CopyDirectory(FullPathToSourceDirectory, FullPathToTargetDirectory, overwrite: false));
        Assert.Equal(Directory.GetFiles(FullPathToTargetDirectory).Length, Directory.GetFiles(FullPathToSourceDirectory).Length);
        foreach (string CurrentFile in Directory.GetFiles(FullPathToTargetDirectory))
        {
            Assert.True(HasExpectedData(CurrentFile, CurrentFile.EndsWith('0') ? DestData : SourceData));
        }
    }

    [Fact]
    public void CopyDirectory_SourceDirectoryName_DestinationDirectoryName_OverwriteTrue()
    {
        string FullPathToSourceDirectory = Path.Join(TestDirectory, "SourceDirectory");
        string FullPathToTargetDirectory = Path.Join(TestDirectory, "TargetDirectory");
        Directory.CreateDirectory(FullPathToSourceDirectory);
        Directory.CreateDirectory(FullPathToTargetDirectory);
        for (int i = 0; i < 6; i++)
        {
            CreateTestFile(SourceData, PathFromBase: "SourceDirectory", TestFileName: $"NewFile{i}");
        }

        _fileSystem.CopyDirectory(FullPathToSourceDirectory, FullPathToTargetDirectory, overwrite: true);
        Assert.Equal(Directory.GetFiles(FullPathToSourceDirectory).Length, Directory.GetFiles(FullPathToTargetDirectory).Length);
        foreach (string CurrentFile in Directory.GetFiles(FullPathToTargetDirectory))
        {
            // Ensure copy transferred written data
            Assert.True(HasExpectedData(CurrentFile, SourceData));
        }
    }

    [Fact]
    public void CopyFile_FileSourceFileName_DestinationFileName()
    {
        string testFileSource = GetTestFilePath();
        string testFileDest = GetTestFilePath();

        // Write and copy file
        WriteFile(testFileSource, SourceData);
        WriteFile(testFileDest, DestData);
        Assert.Throws<IOException>(() => _fileSystem.CopyFile(testFileSource, testFileDest));

        // Ensure copy didn't overwrite existing data
        Assert.True(HasExpectedData(testFileDest, DestData));

        // Get a new destination name
        testFileDest = GetTestFilePath();
        _fileSystem.CopyFile(testFileSource, testFileDest);

        // Ensure copy transferred written data
        Assert.True(HasExpectedData(testFileDest, SourceData));
    }

    [Fact]
    public void CopyFile_FileSourceFileName_DestinationFileName_OverwriteFalse()
    {
        string testFileSource = GetTestFilePath();
        string testFileDest = GetTestFilePath();

        // Write and copy file
        WriteFile(testFileSource, SourceData);
        WriteFile(testFileDest, DestData);
        Assert.Throws<IOException>(() => _fileSystem.CopyFile(testFileSource, testFileDest, overwrite: false));

        // Ensure copy didn't overwrite existing data
        Assert.True(HasExpectedData(testFileDest, DestData));
    }

    [Fact]
    public void CopyFile_FileSourceFileName_DestinationFileName_OverwriteTrue()
    {
        string testFileSource = GetTestFilePath();
        string testFileDest = GetTestFilePath();

        // Write and copy file
        WriteFile(testFileSource, SourceData);
        WriteFile(testFileDest, DestData);
        _fileSystem.CopyFile(testFileSource, testFileDest, overwrite: true);

        // Ensure copy transferred written data
        Assert.True(HasExpectedData(testFileDest, SourceData));
    }

    [Fact]
    public void CreateDirectory_Directory()
    {
        string FullPathToNewDirectory = Path.Join(TestDirectory, "NewDirectory");
        Assert.False(Directory.Exists(FullPathToNewDirectory));
        _fileSystem.CreateDirectory(FullPathToNewDirectory);
        Assert.True(Directory.Exists(FullPathToNewDirectory));
    }

    [Fact]
    public void CreateDirectory_IsIdempotentAndPreservesContents()
    {
        // Creating a directory builds missing parents, and creating it again by an equivalent path keeps its contents.
        string child = Path.Join(TestDirectory, "parent", "child");
        _fileSystem.CreateDirectory(Path.Join(TestDirectory, "parent", ".", "child") + Path.DirectorySeparatorChar);
        Assert.True(Directory.Exists(child));
        string file = CreateTestFile(SourceData, TestFileName: "kept.txt", PathFromBase: Path.Join("parent", "child"));
        string nested = Path.Join(child, "nested");
        Directory.CreateDirectory(nested);

        _fileSystem.CreateDirectory(child);
        _fileSystem.CreateDirectory(Path.Join(TestDirectory, "parent"));

        Assert.True(HasExpectedData(file, SourceData));
        Assert.True(Directory.Exists(nested));
        Assert.Equal([file], Directory.GetFiles(child));
    }

    [Fact]
    public void CreateDirectory_RejectsExistingFileAndInvalidPaths()
    {
        // A path that names an existing file is not replaced by a directory, and malformed paths create nothing.
        string file = CreateTestFile(SourceData, TestFileName: "occupied");
        Assert.Throws<IOException>(() => _fileSystem.CreateDirectory(file));
        Assert.True(HasExpectedData(file, SourceData));
        Assert.False(Directory.Exists(file));

        Assert.Throws<ArgumentNullException>(() => _fileSystem.CreateDirectory(null));
        Assert.Throws<ArgumentException>(() => _fileSystem.CreateDirectory(""));
        Assert.Throws<ArgumentException>(() => _fileSystem.CreateDirectory(Path.Join(TestDirectory, "bad\0directory")));
        Assert.Empty(Directory.GetDirectories(TestDirectory));
    }

    [Fact]
    public void CurrentDirectoryGet()
    {
        string CurrentDirectory = Directory.GetCurrentDirectory();
        Assert.Equal(_fileSystem.CurrentDirectory, CurrentDirectory);
    }

    [Fact]
    public void CurrentDirectorySet()
    {
        // Change only the child process's directory and verify it through System.IO.
        RemoteExecutor.Invoke(static target =>
        {
            string saved = Directory.GetCurrentDirectory();
            FileSystemProxy fileSystem = new Devices.ServerComputer().FileSystem;
            try
            {
                fileSystem.CurrentDirectory = Path.Join(target, ".");
                Assert.Equal(target, Directory.GetCurrentDirectory());
                Assert.Equal(target, fileSystem.CurrentDirectory);

                Assert.Throws<ArgumentNullException>(() => { fileSystem.CurrentDirectory = null!; });
                Assert.Throws<ArgumentException>(() => { fileSystem.CurrentDirectory = ""; });
                Assert.Throws<ArgumentException>(() => { fileSystem.CurrentDirectory = target + "\0"; });
                Assert.Throws<DirectoryNotFoundException>(() => { fileSystem.CurrentDirectory = Path.Join(target, "missing"); });
                Assert.Equal(target, Directory.GetCurrentDirectory());
            }
            finally
            {
                Directory.SetCurrentDirectory(saved);
            }

            return RemoteExecutor.SuccessExitCode;
        }, TestDirectory, new RemoteInvokeOptions { TimeOut = 60_000 }).Dispose();
    }

    [Fact]
    public void DeleteDirectory_Directory_DeleteAllContents()
    {
        string FullPathToNewDirectory = Path.Join(TestDirectory, "NewDirectory");
        Directory.CreateDirectory(FullPathToNewDirectory);
        Assert.True(Directory.Exists(FullPathToNewDirectory));
        string testFileSource = CreateTestFile(SourceData, PathFromBase: "NewDirectory", TestFileName: "TestFile");
        Assert.True(File.Exists(testFileSource));
        _fileSystem.DeleteDirectory(FullPathToNewDirectory, DeleteDirectoryOption.DeleteAllContents);
        Assert.False(Directory.Exists(FullPathToNewDirectory));
    }

    [Fact]
    public void DeleteDirectory_Directory_ThrowIfDirectoryNonEmpty()
    {
        string FullPathToNewDirectory = Path.Join(TestDirectory, "NewDirectory");
        _fileSystem.CreateDirectory(FullPathToNewDirectory);
        Assert.True(Directory.Exists(FullPathToNewDirectory));
        string testFileSource = CreateTestFile(SourceData, PathFromBase: "NewDirectory", TestFileName: "TestFile");

        Assert.True(File.Exists(testFileSource));
        Assert.Throws<IOException>(() => _fileSystem.DeleteDirectory(FullPathToNewDirectory, DeleteDirectoryOption.ThrowIfDirectoryNonEmpty));
        Assert.True(Directory.Exists(FullPathToNewDirectory));
        Assert.True(File.Exists(testFileSource));
    }

    [Fact]
    public void DeleteFile_File()
    {
        string testFileSource = CreateTestFile(SourceData, TestFileName: GetTestFileName());

        Assert.True(File.Exists(testFileSource));
        _fileSystem.DeleteFile(testFileSource);
        Assert.False(File.Exists(testFileSource));
    }

    [Fact]
    public void DirectoryExists_Directory()
    {
        // Directory existence is true only for directories and reports false, rather than throwing, for files and malformed input.
        Assert.True(_fileSystem.DirectoryExists(TestDirectory));
        Assert.True(_fileSystem.DirectoryExists(TestDirectory + Path.DirectorySeparatorChar));
        Assert.False(_fileSystem.DirectoryExists(Path.Join(TestDirectory, "NewDirectory")));

        string file = CreateTestFile(SourceData, TestFileName: GetTestFileName());
        Assert.False(_fileSystem.DirectoryExists(file));
        Assert.False(_fileSystem.DirectoryExists(null));
        Assert.False(_fileSystem.DirectoryExists(""));
        Assert.False(_fileSystem.DirectoryExists(TestDirectory + "\0"));
    }

    // Not tested:
    //   public System.Collections.ObjectModel.ReadOnlyCollection<System.IO.DriveInfo> Drives { get { throw null; } }

    [Fact]
    public void FileExists_File()
    {
        // File existence is true only for files and reports false, rather than throwing, for directories,
        // trailing separators and malformed input.
        string testFileSource = CreateTestFile(SourceData, TestFileName: GetTestFileName());
        Assert.True(_fileSystem.FileExists(testFileSource));
        Assert.False(_fileSystem.FileExists(testFileSource + Path.DirectorySeparatorChar));
        Assert.False(_fileSystem.FileExists(testFileSource + Path.AltDirectorySeparatorChar));
        Assert.False(_fileSystem.FileExists(TestDirectory));
        Assert.False(_fileSystem.FileExists(null));
        Assert.False(_fileSystem.FileExists(""));
        Assert.False(_fileSystem.FileExists(testFileSource + "\0"));
        File.Delete(testFileSource);
        Assert.False(_fileSystem.FileExists(testFileSource));
    }

    [Fact]
    public void FindInFiles_ForwardsCaseRecursionAndWildcards()
    {
        // Content search honors case sensitivity, top-level versus recursive scope and file-name patterns together.
        string exact = CreateTestFile("Hello World", TestFileName: "exact.txt");
        string lower = CreateTestFile("hello world", TestFileName: "lower.txt");
        string log = CreateTestFile("HELLO", TestFileName: "shout.log");
        Directory.CreateDirectory(Path.Join(TestDirectory, "sub"));
        string nested = CreateTestFile("say hello", TestFileName: "nested.txt", PathFromBase: "sub");

        AssertSamePaths(_fileSystem.FindInFiles(TestDirectory, "Hello", ignoreCase: false, SearchOption.SearchTopLevelOnly), exact);
        AssertSamePaths(_fileSystem.FindInFiles(TestDirectory, "hello", ignoreCase: true, SearchOption.SearchTopLevelOnly), exact, lower, log);
        AssertSamePaths(_fileSystem.FindInFiles(TestDirectory, "hello", ignoreCase: true, SearchOption.SearchAllSubDirectories), exact, lower, log, nested);
        AssertSamePaths(_fileSystem.FindInFiles(TestDirectory, "hello", ignoreCase: true, SearchOption.SearchAllSubDirectories, "*.TXT"), exact, lower, nested);
        AssertSamePaths(_fileSystem.FindInFiles(TestDirectory, "Hello", ignoreCase: false, SearchOption.SearchAllSubDirectories, "*.TXT"), exact);
        Assert.Empty(_fileSystem.FindInFiles(TestDirectory, "goodbye", ignoreCase: true, SearchOption.SearchAllSubDirectories));
    }

    [Fact]
    public void FindInFiles_EmptyText_ReturnsFileNameMatches()
    {
        // Without search text every file matching the name patterns is returned, including empty files.
        string empty = Path.Join(TestDirectory, "empty.txt");
        File.WriteAllBytes(empty, []);
        string data = CreateTestFile(SourceData, TestFileName: "data.txt");
        string log = CreateTestFile(SourceData, TestFileName: "data.log");

        AssertSamePaths(_fileSystem.FindInFiles(TestDirectory, "", ignoreCase: false, SearchOption.SearchTopLevelOnly), empty, data, log);
        AssertSamePaths(_fileSystem.FindInFiles(TestDirectory, null, ignoreCase: false, SearchOption.SearchTopLevelOnly, "*.txt"), empty, data);
    }

    [Fact]
    public void FindInFiles_DecodesDetectedEncodingsAndTextAcrossReadBlocks()
    {
        // Content search decodes files by their byte order mark (defaulting to UTF-8) and finds text split across read blocks.
        const string Text = "Gr\u00FC\u00DFe";
        string utf16 = Path.Join(TestDirectory, "utf16.txt");
        File.WriteAllText(utf16, $"before {Text} after", Encoding.Unicode);
        string utf8WithMark = Path.Join(TestDirectory, "utf8-mark.txt");
        File.WriteAllText(utf8WithMark, $"before {Text} after", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        string utf8 = Path.Join(TestDirectory, "utf8.txt");
        File.WriteAllText(utf8, $"before {Text} after", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        // Without a byte order mark, UTF-16 bytes are decoded as UTF-8 and the text is not found.
        File.WriteAllBytes(Path.Join(TestDirectory, "utf16-unmarked.txt"), Encoding.Unicode.GetBytes($"before {Text} after"));

        // The search reads 1024-byte blocks; place the text so it starts four bytes before the first block ends.
        string split = Path.Join(TestDirectory, "split.txt");
        File.WriteAllText(split, new string('x', 1020) + "needle", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        AssertSamePaths(_fileSystem.FindInFiles(TestDirectory, Text, ignoreCase: false, SearchOption.SearchTopLevelOnly), utf16, utf8WithMark, utf8);
        AssertSamePaths(_fileSystem.FindInFiles(TestDirectory, "needle", ignoreCase: false, SearchOption.SearchTopLevelOnly), split);
    }

    [Fact]
    public void FindInFiles_SkipsFileThatCannotBeOpened()
    {
        // A file locked by another handle is treated as not containing the text instead of failing the whole search.
        string open = CreateTestFile("needle", TestFileName: "open.txt");
        string locked = CreateTestFile("needle", TestFileName: "locked.txt");
        using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            AssertSamePaths(_fileSystem.FindInFiles(TestDirectory, "needle", ignoreCase: false, SearchOption.SearchTopLevelOnly), open);

            // A name-only search does not open files, so the locked file is still listed.
            AssertSamePaths(_fileSystem.FindInFiles(TestDirectory, "", ignoreCase: false, SearchOption.SearchTopLevelOnly), open, locked);
        }

        AssertSamePaths(_fileSystem.FindInFiles(TestDirectory, "needle", ignoreCase: false, SearchOption.SearchTopLevelOnly), open, locked);
    }

    [Fact]
    public void GetDirectories_Directory()
    {
        var DirectoryList = _fileSystem.GetDirectories(TestDirectory);
        Assert.Empty(DirectoryList);
        for (int i = 0; i < 6; i++)
        {
            Directory.CreateDirectory(Path.Join(TestDirectory, $"GetDirectories_DirectoryNewSubDirectory{i}"));
        }

        DirectoryList = _fileSystem.GetDirectories(TestDirectory);
        Assert.Equal(6, DirectoryList.Count);
        for (int i = 0; i < 6; i++)
        {
            Assert.Contains(Path.Join(TestDirectory, $"GetDirectories_DirectoryNewSubDirectory{i}"), DirectoryList);
        }

        Directory.CreateDirectory(Path.Join(TestDirectory, $"GetDirectories_DirectoryNewSubDirectory0", $"NewSubSubDirectory"));
        DirectoryList = _fileSystem.GetDirectories(TestDirectory);
        Assert.Equal(6, DirectoryList.Count);
    }

    [Fact]
    public void GetDirectories_Directory_SearchOption()
    {
        var DirectoryList = _fileSystem.GetDirectories(TestDirectory, SearchOption.SearchTopLevelOnly);
        Assert.Empty(DirectoryList);
        for (int i = 0; i < 6; i++)
        {
            Directory.CreateDirectory(Path.Join(TestDirectory, $"GetDirectories_Directory_SearchOptionNewSubDirectory{i}"));
        }

        DirectoryList = _fileSystem.GetDirectories(TestDirectory, SearchOption.SearchTopLevelOnly);
        Assert.Equal(6, DirectoryList.Count);
        for (int i = 0; i < 6; i++)
        {
            Assert.Contains(Path.Join(TestDirectory, $"GetDirectories_Directory_SearchOptionNewSubDirectory{i}"), DirectoryList);
        }

        Directory.CreateDirectory(Path.Join(TestDirectory, $"GetDirectories_Directory_SearchOptionNewSubDirectory0", $"NewSubSubDirectory"));
        DirectoryList = _fileSystem.GetDirectories(TestDirectory, SearchOption.SearchTopLevelOnly);
        Assert.Equal(6, DirectoryList.Count);
        DirectoryList = _fileSystem.GetDirectories(TestDirectory, SearchOption.SearchAllSubDirectories);
        Assert.Equal(7, DirectoryList.Count);
    }

    [Fact]
    public void GetDirectories_Directory_SearchOption_Wildcards()
    {
        var DirectoryList = _fileSystem.GetDirectories(TestDirectory, SearchOption.SearchTopLevelOnly, "*");
        Assert.Empty(DirectoryList);
        List<string> CreatedDirectories = [];
        for (int i = 0; i < 6; i++)
        {
            CreatedDirectories.Add(Directory.CreateDirectory(Path.Join(TestDirectory, $"NewSubDirectory00{i}")).Name);
        }

        DirectoryList = _fileSystem.GetDirectories(TestDirectory, SearchOption.SearchTopLevelOnly, "*000", "*001");
        Assert.Equal(2, DirectoryList.Count);
        for (int i = 0; i < 2; i++)
        {
            string DirectoryName = Path.Join(TestDirectory, $"NewSubDirectory00{i}");
            Assert.Contains(DirectoryName, DirectoryList);
        }

        Directory.CreateDirectory(Path.Join(TestDirectory, $"NewSubDirectory000", $"NewSubSubDirectory000"));
        DirectoryList = _fileSystem.GetDirectories(TestDirectory, SearchOption.SearchTopLevelOnly, "*000");
        Assert.Single(DirectoryList);
        DirectoryList = _fileSystem.GetDirectories(TestDirectory, SearchOption.SearchAllSubDirectories, "*000");
        Assert.Equal(2, DirectoryList.Count);
    }

    [Fact]
    public void GetDirectories_Wildcards_MatchCaseInsensitivelyWithoutDuplicates()
    {
        // Directory patterns match directory names case-insensitively at every searched level, skip matching files
        // and report overlapping matches once.
        string one = Path.Join(TestDirectory, "Data_One");
        string two = Path.Join(TestDirectory, "data_two");
        string nested = Path.Join(TestDirectory, "logs", "DATA_nested");
        Directory.CreateDirectory(one);
        Directory.CreateDirectory(two);
        Directory.CreateDirectory(nested);
        CreateTestFile(SourceData, TestFileName: "DATA_file.txt");
        CreateTestFile(SourceData, TestFileName: "data_file.txt", PathFromBase: "logs");

        AssertSamePaths(_fileSystem.GetDirectories(TestDirectory, SearchOption.SearchTopLevelOnly, "DATA*", "*_one"), one, two);
        AssertSamePaths(_fileSystem.GetDirectories(TestDirectory, SearchOption.SearchAllSubDirectories, "data*"), one, two, nested);
    }

    [Fact]
    public void GetDirectoryInfo_Directory()
    {
        for (int i = 0; i < 6; i++)
        {
            Directory.CreateDirectory(Path.Join(TestDirectory, $"NewSubDirectory{i}"));
        }

        Directory.CreateDirectory(Path.Join(TestDirectory, $"NewSubDirectory0", $"NewSubSubDirectory"));
        var info = _fileSystem.GetDirectoryInfo(TestDirectory);
        var infoFromIO = new DirectoryInfo(TestDirectory);
        Assert.Equal(info.CreationTime, infoFromIO.CreationTime);
        Assert.Equal(info.Extension, infoFromIO.Extension);
        Assert.Equal(info.FullName, TestDirectory);
        Assert.Equal(info.LastAccessTime, infoFromIO.LastAccessTime);
        Assert.Equal(info.Name, infoFromIO.Name);
        Assert.Equal(info.Parent.ToString(), infoFromIO.Parent.ToString());
        Assert.Equal(info.Root.Name, infoFromIO.Root.Name);
    }

    [Fact]
    public void GetDirectoryInfo_MissingDirectory()
    {
        // A missing directory still has a normalized identity, without being created.
        string expected = Path.Join(TestDirectory, "missing");
        DirectoryInfo info = _fileSystem.GetDirectoryInfo(Path.Join(TestDirectory, ".", "missing"));
        Assert.Equal(expected, info.FullName);
        Assert.False(info.Exists);
    }

    [Fact]
    public void GetDirectoryInfo_InvalidPath()
    {
        // Directory metadata follows DirectoryInfo validation for null, empty and malformed paths.
        Assert.Throws<ArgumentNullException>(() => _fileSystem.GetDirectoryInfo(null));
        Assert.Throws<ArgumentException>(() => _fileSystem.GetDirectoryInfo(""));
        Assert.Throws<ArgumentException>(() => _fileSystem.GetDirectoryInfo(TestDirectory + "\0"));
    }

    [Fact]
    public void GetDriveInfo_Drive()
    {
        // A bare drive letter and its full root identify the same drive without opening it.
        string root = Path.GetPathRoot(Environment.SystemDirectory);
        Assert.Equal(root, _fileSystem.GetDriveInfo(root).Name);
        Assert.Equal(root, _fileSystem.GetDriveInfo(root[..1]).Name);
    }

    [Fact]
    public void GetDriveInfo_InvalidDrive()
    {
        // A drive name must be present and start with a valid drive letter.
        Assert.Throws<ArgumentNullException>(() => _fileSystem.GetDriveInfo(null));
        Assert.Throws<ArgumentException>(() => _fileSystem.GetDriveInfo(""));
        Assert.Throws<ArgumentException>(() => _fileSystem.GetDriveInfo("1"));
    }

    [Fact]
    public void GetFileInfo_File()
    {
        string TestFile = CreateTestFile(SourceData, TestFileName: GetTestFileName());

        var FileInfoFromSystemIO = new FileInfo(TestFile);
        Assert.NotNull(FileInfoFromSystemIO);

        var info = _fileSystem.GetFileInfo(TestFile);
        Assert.NotNull(info);
        Assert.True(info.Exists);
        Assert.Equal(info.Attributes, FileInfoFromSystemIO.Attributes);
        Assert.Equal(info.CreationTime, FileInfoFromSystemIO.CreationTime);
        Assert.True(info.CreationTime > DateTime.MinValue);
        Assert.Equal(info.DirectoryName, FileInfoFromSystemIO.DirectoryName);
        Assert.Equal(info.Extension, FileInfoFromSystemIO.Extension);
        Assert.Equal(info.FullName, FileInfoFromSystemIO.FullName);
        Assert.Equal(info.IsReadOnly, FileInfoFromSystemIO.IsReadOnly);
        Assert.Equal(info.LastAccessTime, FileInfoFromSystemIO.LastAccessTime);
        Assert.Equal(info.LastWriteTime, FileInfoFromSystemIO.LastWriteTime);
        Assert.Equal(info.Length, FileInfoFromSystemIO.Length);
        Assert.Equal(info.Name, FileInfoFromSystemIO.Name);
    }

    [Fact]
    public void GetFileInfo_MissingFile()
    {
        // A missing file still has a normalized identity, without being created.
        string expected = Path.Join(TestDirectory, "missing.txt");
        FileInfo info = _fileSystem.GetFileInfo(Path.Join(TestDirectory, ".", "missing.txt"));
        Assert.Equal(expected, info.FullName);
        Assert.False(info.Exists);
    }

    [Fact]
    public void GetFileInfo_InvalidPath()
    {
        // File metadata treats empty like null and rejects malformed paths and trailing separators.
        Assert.Throws<ArgumentNullException>("file", () => _fileSystem.GetFileInfo(null));
        Assert.Throws<ArgumentNullException>("file", () => _fileSystem.GetFileInfo(""));
        Assert.Throws<ArgumentException>(() => _fileSystem.GetFileInfo(Path.Join(TestDirectory, "bad\0file")));
        Assert.Throws<ArgumentException>("file", () => _fileSystem.GetFileInfo(Path.Join(TestDirectory, "not-a-file\\")));
    }

    [Fact]
    public void GetFiles_Directory()
    {
        var FileList = _fileSystem.GetFiles(TestDirectory);
        Assert.Empty(FileList);
        for (int i = 0; i < 6; i++)
        {
            CreateTestFile(SourceData, PathFromBase: null, TestFileName: $"NewFile{i}");
        }

        FileList = _fileSystem.GetFiles(TestDirectory);
        Assert.Equal(6, FileList.Count);
        for (int i = 0; i < 6; i++)
        {
            Assert.Contains(Path.Join(TestDirectory, $"NewFile{i}"), FileList);
        }

        Directory.CreateDirectory(Path.Join(TestDirectory, "GetFiles_DirectoryNewSubDirectory"));
        CreateTestFile(SourceData, PathFromBase: "GetFiles_DirectoryNewSubDirectory", TestFileName: "NewFile");
        FileList = _fileSystem.GetFiles(TestDirectory);
        Assert.Equal(6, FileList.Count);
    }

    [Fact]
    public void GetFiles_Directory_SearchOption()
    {
        string NewSubDirectoryPath = Path.Join(TestDirectory, "GetFiles_Directory_SearchOptionNewSubDirectory");
        Directory.CreateDirectory(NewSubDirectoryPath);
        CreateTestFile(SourceData, PathFromBase: "GetFiles_Directory_SearchOptionNewSubDirectory", TestFileName: "NewFile");
        var FileList = _fileSystem.GetFiles(TestDirectory);
        Assert.Empty(FileList);
        for (int i = 0; i < 6; i++)
        {
            CreateTestFile(SourceData, PathFromBase: null, TestFileName: $"NewFile{i}");
        }

        FileList = _fileSystem.GetFiles(TestDirectory, SearchOption.SearchTopLevelOnly);
        CreateTestFile(SourceData, PathFromBase: null, TestFileName: "NewFile");
        Assert.Equal(6, FileList.Count);
        for (int i = 0; i < 6; i++)
        {
            Assert.Contains(Path.Join(TestDirectory, $"NewFile{i}"), FileList);
        }

        FileList = _fileSystem.GetFiles(TestDirectory, SearchOption.SearchAllSubDirectories);
        Assert.Equal(8, FileList.Count);
        for (int i = 0; i < 7; i++)
        {
            Assert.True(File.Exists(FileList[i]));
        }
    }

    [Fact]
    public void GetFiles_Directory_SearchOption_Wildcards()
    {
        var FileList = _fileSystem.GetFiles(TestDirectory);
        Assert.Empty(FileList);
        List<string> TestFileList = [];
        for (int i = 0; i < 6; i++)
        {
            TestFileList.Add(CreateTestFile(SourceData, PathFromBase: null, TestFileName: $"NewFile{i}{(i % 2 == 0 ? ".vb" : ".cs")}"));
        }

        FileList = _fileSystem.GetFiles(TestDirectory, SearchOption.SearchTopLevelOnly, "*.vb");
        Assert.Equal(3, FileList.Count);
        for (int i = 0; i < 3; i++)
        {
            Assert.Contains(FileList[i], TestFileList);
        }

        string NewSubDirectoryPath = Path.Join(TestDirectory, "GetFiles_Directory_SearchOption_WildcardsNewSubDirectory");
        Directory.CreateDirectory(NewSubDirectoryPath);
        TestFileList.Add(CreateTestFile(SourceData, PathFromBase: "GetFiles_Directory_SearchOption_WildcardsNewSubDirectory", TestFileName: "NewFile.cs"));
        FileList = _fileSystem.GetFiles(TestDirectory, SearchOption.SearchAllSubDirectories, "*.cs");
        Assert.Contains(TestFileList[^1], FileList);
        Assert.Equal(4, FileList.Count);
    }

    [Fact]
    public void GetFiles_Wildcards_MatchCaseInsensitivelyWithoutDuplicates()
    {
        // File patterns match names case-insensitively, '?' matches at most one character, and overlapping patterns return a file once.
        string upper = CreateTestFile(SourceData, TestFileName: "Alpha.TXT");
        string lower = CreateTestFile(SourceData, TestFileName: "beta.txt");
        CreateTestFile(SourceData, TestFileName: "gamma.log");
        string single = CreateTestFile(SourceData, TestFileName: "file1.dat");
        string bare = CreateTestFile(SourceData, TestFileName: "file.dat");
        CreateTestFile(SourceData, TestFileName: "file10.dat");

        AssertSamePaths(_fileSystem.GetFiles(TestDirectory, SearchOption.SearchTopLevelOnly, "*.txt", "ALPHA.*"), upper, lower);

        // Windows pattern matching lets '?' also match no character immediately before a period.
        AssertSamePaths(_fileSystem.GetFiles(TestDirectory, SearchOption.SearchTopLevelOnly, "file?.dat"), single, bare);
        Assert.Empty(_fileSystem.GetFiles(TestDirectory, SearchOption.SearchTopLevelOnly, "*.missing"));
    }

    [Fact]
    public void GetName_Path()
    {
        Assert.Equal(_fileSystem.GetName(TestDirectory), Path.GetFileName(TestDirectory));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData(@"folder\report.txt", "report.txt")]
    [InlineData(@"folder\", "")]
    public void GetName_ExtractsFinalPathSegment(string path, string expected)
    {
        // Extract a name lexically, preserving null and returning no name after a separator.
        Assert.Equal(expected, _fileSystem.GetName(path));
    }

    [Fact]
    public void GetName_DoesNotValidateFileSystemCharacters()
    {
        // Extracting a name is lexical even when the name could not be used on disk.
        Assert.Equal("bad\0name.txt", _fileSystem.GetName("folder\\bad\0name.txt"));
    }

    [Fact]
    public void GetParentPath_Path()
    {
        Assert.Equal(_fileSystem.GetParentPath(TestDirectory), Path.GetDirectoryName(TestDirectory));
    }

    [Theory]
    [InlineData(@"folder\\subfolder\child\", @"folder\subfolder")]
    [InlineData(@"folder\..\child\report.txt", @"folder\..\child")]
    public void GetParentPath_RelativePath(string path, string expected)
    {
        // Normalize separators without resolving dot segments or anchoring relative input to the cwd.
        Assert.Equal(expected, _fileSystem.GetParentPath(path));
    }

    [Fact]
    public void GetParentPath_InvalidPath()
    {
        // A root has no parent; null, empty and malformed paths also fail validation.
        Assert.Throws<ArgumentException>("path", () => _fileSystem.GetParentPath(Path.GetPathRoot(TestDirectory)));
        Assert.Throws<ArgumentNullException>(() => _fileSystem.GetParentPath(null));
        Assert.Throws<ArgumentException>(() => _fileSystem.GetParentPath(""));
        Assert.Throws<ArgumentException>(() => _fileSystem.GetParentPath(TestDirectory + "\0"));
    }

    [Fact]
    public void GetTempFileName()
    {
        string TempFile = _fileSystem.GetTempFileName();
        Assert.True(File.Exists(TempFile));
        Assert.Equal(0, (new FileInfo(TempFile)).Length);
        File.Delete(TempFile);
    }

    [Fact]
    public void MoveDirectory_SourceDirectoryName_DestinationDirectoryName()
    {
        string FullPathToSourceDirectory = Path.Join(TestDirectory, "SourceDirectory");
        string FullPathToTargetDirectory = Path.Join(TestDirectory, "TargetDirectory");
        Directory.CreateDirectory(FullPathToSourceDirectory);
        for (int i = 0; i < 6; i++)
        {
            CreateTestFile(SourceData, PathFromBase: "SourceDirectory", TestFileName: $"NewFile{i}");
        }

        _fileSystem.MoveDirectory(FullPathToSourceDirectory, FullPathToTargetDirectory);
        Assert.Equal(6, Directory.GetFiles(FullPathToTargetDirectory).Length);
        Assert.False(Directory.Exists(FullPathToSourceDirectory));
        foreach (string CurrentFile in Directory.GetFiles(FullPathToTargetDirectory))
        {
            // Ensure move transferred written data
            Assert.True(HasExpectedData(CurrentFile, SourceData));
        }

        Directory.Move(FullPathToTargetDirectory, FullPathToSourceDirectory);
        Directory.CreateDirectory(FullPathToTargetDirectory);
        CreateTestFile(SourceData, PathFromBase: "TargetDirectory", TestFileName: "NewFile0");
        Assert.Throws<IOException>(() => _fileSystem.MoveDirectory(FullPathToSourceDirectory, FullPathToTargetDirectory));
    }

    [Fact]
    public void MoveDirectory_SourceDirectoryName_DestinationDirectoryName_OverwriteFalse()
    {
        string FullPathToSourceDirectory = Path.Join(TestDirectory, "SourceDirectory");
        string FullPathToTargetDirectory = Path.Join(TestDirectory, "TargetDirectory");
        Directory.CreateDirectory(FullPathToSourceDirectory);
        for (int i = 0; i < 6; i++)
        {
            CreateTestFile(SourceData, PathFromBase: "SourceDirectory", TestFileName: $"NewFile{i}");
        }

        _fileSystem.MoveDirectory(FullPathToSourceDirectory, FullPathToTargetDirectory, overwrite: false);
        Assert.Equal(6, Directory.GetFiles(FullPathToTargetDirectory).Length);
        Assert.False(Directory.Exists(FullPathToSourceDirectory));
        foreach (string CurrentFile in Directory.GetFiles(FullPathToTargetDirectory))
        {
            // Ensure move transferred written data
            Assert.True(HasExpectedData(CurrentFile, SourceData));
        }

        Directory.Move(FullPathToTargetDirectory, FullPathToSourceDirectory);
        Directory.CreateDirectory(FullPathToTargetDirectory);
        string NewFile0WithPath = CreateTestFile(DestData, PathFromBase: "TargetDirectory", TestFileName: "NewFile0");
        Assert.Throws<IOException>(() => _fileSystem.MoveDirectory(FullPathToSourceDirectory, FullPathToTargetDirectory, overwrite: false));
        string[] RemainingSourceFilesWithPath = Directory.GetFiles(FullPathToSourceDirectory);
        // We couldn't move one file
        Assert.Single(RemainingSourceFilesWithPath);
        // Ensure the file left has correct data
        Assert.True(HasExpectedData(RemainingSourceFilesWithPath[0], SourceData));

        string[] DestinationFilesWithPath = Directory.GetFiles(FullPathToTargetDirectory);
        Assert.Equal(6, DestinationFilesWithPath.Length);
        foreach (string CurrentFile in DestinationFilesWithPath)
        {
            Assert.True(HasExpectedData(CurrentFile, CurrentFile.EndsWith('0') ? DestData : SourceData));
        }
    }

    [Fact]
    public void MoveDirectory_SourceDirectoryName_DestinationDirectoryName_OverwriteTrue()
    {
        string FullPathToSourceDirectory = Path.Join(TestDirectory, "SourceDirectory");
        string FullPathToTargetDirectory = Path.Join(TestDirectory, "TargetDirectory");
        Directory.CreateDirectory(FullPathToSourceDirectory);
        Directory.CreateDirectory(FullPathToTargetDirectory);
        for (int i = 0; i < 6; i++)
        {
            CreateTestFile(SourceData, PathFromBase: "SourceDirectory", TestFileName: $"NewFile{i}");
        }

        _fileSystem.MoveDirectory(FullPathToSourceDirectory, FullPathToTargetDirectory, overwrite: true);
        Assert.False(Directory.Exists(FullPathToSourceDirectory));
        Assert.Equal(6, Directory.GetFiles(FullPathToTargetDirectory).Length);
        foreach (string CurrentFile in Directory.GetFiles(FullPathToTargetDirectory))
        {
            // Ensure copy transferred written data
            Assert.True(HasExpectedData(CurrentFile, SourceData));
        }
    }

    [Fact]
    public void MoveFile_SourceFileName_DestinationFileName()
    {
        string SourceFileNameWithPath = CreateTestFile(SourceData, TestFileName: GetTestFileName());
        string DestinationFileNameWithPath = Path.Join(TestDirectory, "NewName");
        _fileSystem.MoveFile(SourceFileNameWithPath, DestinationFileNameWithPath);
        Assert.False(File.Exists(SourceFileNameWithPath));
        Assert.True(File.Exists(DestinationFileNameWithPath));
        Assert.True(HasExpectedData(DestinationFileNameWithPath, SourceData));

        SourceFileNameWithPath = DestinationFileNameWithPath;
        DestinationFileNameWithPath = CreateTestFile(DestData, TestFileName: GetTestFileName());
        Assert.Throws<IOException>(() => _fileSystem.MoveFile(SourceFileNameWithPath, DestinationFileNameWithPath));
        // Make sure we did not override existing file
        Assert.True(HasExpectedData(DestinationFileNameWithPath, DestData));
        Assert.True(File.Exists(SourceFileNameWithPath));
    }

    [Fact]
    public void MoveFile_SourceFileName_DestinationFileName_OverwriteFalse()
    {
        string SourceFileNameWithPath = CreateTestFile(SourceData, TestFileName: GetTestFileName());
        string DestinationFileNameWithPath = Path.Join(TestDirectory, "NewName");
        _fileSystem.MoveFile(SourceFileNameWithPath, DestinationFileNameWithPath, overwrite: false);
        Assert.False(File.Exists(SourceFileNameWithPath));
        Assert.True(File.Exists(DestinationFileNameWithPath));
        Assert.True(HasExpectedData(DestinationFileNameWithPath, SourceData));
        SourceFileNameWithPath = DestinationFileNameWithPath;
        DestinationFileNameWithPath = CreateTestFile(DestData, TestFileName: GetTestFileName());
        Assert.Throws<IOException>(() => _fileSystem.MoveFile(SourceFileNameWithPath, DestinationFileNameWithPath, overwrite: false));
        // Make sure we did not override existing file
        Assert.True(HasExpectedData(DestinationFileNameWithPath, DestData));
        Assert.True(File.Exists(SourceFileNameWithPath));
    }

    [Fact]
    public void MoveFile_SourceFileName_DestinationFileName_OverwriteTrue()
    {
        string SourceFileNameWithPath = CreateTestFile(SourceData, TestFileName: GetTestFileName());
        string DestinationFileNameWithPath = Path.Join(TestDirectory, "NewName");
        _fileSystem.MoveFile(SourceFileNameWithPath, DestinationFileNameWithPath, overwrite: true);
        Assert.False(File.Exists(SourceFileNameWithPath));
        Assert.True(File.Exists(DestinationFileNameWithPath));
        Assert.True(HasExpectedData(DestinationFileNameWithPath, SourceData));
        CreateTestFile(DestData, PathFromBase: null, TestFileName: (new FileInfo(SourceFileNameWithPath)).Name);
        _fileSystem.MoveFile(sourceFileName: DestinationFileNameWithPath, destinationFileName: SourceFileNameWithPath, overwrite: true);
        Assert.True(File.Exists(SourceFileNameWithPath));
        Assert.False(File.Exists(DestinationFileNameWithPath));
        Assert.True(HasExpectedData(SourceFileNameWithPath, SourceData));
    }

    // Not tested:
    //   public Microsoft.VisualBasic.FileIO.TextFieldParser OpenTextFieldParser(string file) { throw null; }
    //   public Microsoft.VisualBasic.FileIO.TextFieldParser OpenTextFieldParser(string file, params int[] fieldWidths) { throw null; }
    //   public Microsoft.VisualBasic.FileIO.TextFieldParser OpenTextFieldParser(string file, params string[] delimiters) { throw null; }
    //   public System.IO.StreamReader OpenTextFileReader(string file) { throw null; }
    //   public System.IO.StreamReader OpenTextFileReader(string file, System.Text.Encoding encoding) { throw null; }
    //   public System.IO.StreamWriter OpenTextFileWriter(string file, bool append) { throw null; }
    //   public System.IO.StreamWriter OpenTextFileWriter(string file, bool append, System.Text.Encoding encoding) { throw null; }
    //   public byte[] ReadAllBytes(string file) { throw null; }
    //   public string ReadAllText(string file) { throw null; }
    //   public string ReadAllText(string file, System.Text.Encoding encoding) { throw null; }

    [Fact]
    public void RenameDirectory_Directory_NewName()
    {
        // <exception cref="IO.FileNotFoundException">If directory does not point to an existing directory.</exception>
        Assert.Throws<DirectoryNotFoundException>(() => _fileSystem.RenameDirectory(Path.Join(TestDirectory, "DoesNotExistDirectory"), "NewDirectory"));
        string OrigDirectoryWithPath = Path.Join(TestDirectory, "OriginalDirectory");
        Directory.CreateDirectory(OrigDirectoryWithPath);
        // <exception cref="System.ArgumentException">If newName is null or Empty String.</exception>
        Assert.Throws<ArgumentNullException>(() => _fileSystem.RenameDirectory(OrigDirectoryWithPath, ""));
        string DirectoryNameWithPath = Path.Join(TestDirectory, "DoesNotExist");
        // <exception cref="System.ArgumentException">If contains path information.</exception>
        Assert.Throws<ArgumentException>(() => _fileSystem.RenameDirectory(OrigDirectoryWithPath, DirectoryNameWithPath));
        _fileSystem.RenameDirectory(OrigDirectoryWithPath, "NewFDirectory");
        string NewFDirectoryPath = Path.Join(TestDirectory, "NewFDirectory");
        Assert.True(Directory.Exists(NewFDirectoryPath));
        Assert.False(Directory.Exists(OrigDirectoryWithPath));
        // <exception cref="IO.IOException">
        //  If directory points to a root directory or if there's an existing directory or
        //  an existing file with the same name.
        // </exception>
        Directory.CreateDirectory(OrigDirectoryWithPath);
        Assert.Throws<IOException>(() => _fileSystem.RenameDirectory(NewFDirectoryPath, "OriginalDirectory"));
    }

    [Fact]
    public void RenameFile_File_NewName()
    {
        // <exception cref="IO.FileNotFoundException">If file does not point to an existing file.</exception>
        Assert.Throws<FileNotFoundException>(() => _fileSystem.RenameFile(Path.Join(TestDirectory, "DoesNotExistFile"), "NewFile"));
        string OrigFileWithPath = CreateTestFile(SourceData, TestFileName: GetTestFileName());
        string ExistingFileWithPath = CreateTestFile(DestData, TestFileName: GetTestFileName());
        // <exception cref="System.ArgumentException">If newName is null or Empty String.</exception>
        Assert.Throws<ArgumentNullException>(() => _fileSystem.RenameFile(OrigFileWithPath, ""));
        // <exception cref="System.ArgumentException">If contains path information.</exception>
        Assert.Throws<ArgumentException>(() => _fileSystem.RenameFile(OrigFileWithPath, ExistingFileWithPath));
        _fileSystem.RenameFile(OrigFileWithPath, "NewFile");
        string NewFileWithPath = Path.Join(TestDirectory, "NewFile");
        Assert.True(File.Exists(NewFileWithPath));
        Assert.False(File.Exists(OrigFileWithPath));
        // <exception cref="IO.IOException">If there's an existing directory or an existing file with the same name.</exception>
        Assert.Throws<IOException>(() => _fileSystem.RenameFile(NewFileWithPath, "NewFile"));
        Directory.CreateDirectory(Path.Join(TestDirectory, "NewFDirectory"));
        Assert.Throws<IOException>(() => _fileSystem.RenameFile(NewFileWithPath, "NewFDirectory"));
    }

    [Fact]
    public void SpecialDirectories()
    {
        var specialDirectories = _fileSystem.SpecialDirectories;
        Assert.NotNull(specialDirectories);
        Assert.Same(specialDirectories, _fileSystem.SpecialDirectories);
    }

    [Theory]
    [InlineData(nameof(FileSystemProxy.GetFiles))]
    [InlineData(nameof(FileSystemProxy.GetDirectories))]
    [InlineData(nameof(FileSystemProxy.FindInFiles))]
    public void Search_RejectsInvalidArgumentsAndNonDirectoryRoots(string api)
    {
        // Searches validate the option, root path and patterns, and fail for a missing root or a file root,
        // unlike the existence checks that only report false.
        string file = CreateTestFile(SourceData, TestFileName: "root.txt");
        string missing = Path.Join(TestDirectory, "missing");

        Assert.Throws<InvalidEnumArgumentException>("searchType", () => Search(api, TestDirectory, (SearchOption)99));
        Assert.Throws<ArgumentNullException>(() => Search(api, null, SearchOption.SearchTopLevelOnly));
        Assert.Throws<ArgumentException>(() => Search(api, "", SearchOption.SearchTopLevelOnly));
        Assert.Throws<ArgumentException>(() => Search(api, TestDirectory + "\0", SearchOption.SearchTopLevelOnly));
        Assert.Throws<ArgumentNullException>("wildcards", () => Search(api, TestDirectory, SearchOption.SearchTopLevelOnly, ""));
        Assert.Throws<ArgumentNullException>("wildcards", () => Search(api, TestDirectory, SearchOption.SearchTopLevelOnly, "*.txt", "   "));

        Assert.False(_fileSystem.DirectoryExists(missing));
        Assert.Throws<DirectoryNotFoundException>(() => Search(api, missing, SearchOption.SearchTopLevelOnly));
        Assert.False(Directory.Exists(missing));

        Assert.False(_fileSystem.DirectoryExists(file));
        Assert.ThrowsAny<IOException>(() => Search(api, file, SearchOption.SearchTopLevelOnly));
        Assert.True(HasExpectedData(file, SourceData));
    }

    // Not tested:
    //   public void WriteAllBytes(string file, byte[] data, bool append) { }
    //   public void WriteAllText(string file, string text, bool append) { }
    //   public void WriteAllText(string file, string text, bool append, System.Text.Encoding encoding) { }

    private static void AssertSamePaths(IEnumerable<string> actual, params string[] expected) =>
        Assert.Equal(expected.Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));

    private ReadOnlyCollection<string> Search(string api, string directory, SearchOption searchType, params string[] wildcards) => api switch
    {
        nameof(FileSystemProxy.GetFiles) => _fileSystem.GetFiles(directory, searchType, wildcards),
        nameof(FileSystemProxy.GetDirectories) => _fileSystem.GetDirectories(directory, searchType, wildcards),
        _ => _fileSystem.FindInFiles(directory, SourceData, ignoreCase: false, searchType, wildcards),
    };

    private string CreateTestFile(string TestData, string TestFileName, string PathFromBase = null)
    {
        Assert.False(string.IsNullOrEmpty(TestFileName));
        string TempFileNameWithPath = TestDirectory;
        if (!string.IsNullOrEmpty(PathFromBase))
        {
            TempFileNameWithPath = Path.Join(TempFileNameWithPath, PathFromBase);
        }

        TempFileNameWithPath = Path.Join(TempFileNameWithPath, TestFileName);
        Assert.False(File.Exists(TempFileNameWithPath), $"File {TempFileNameWithPath} should not exist!");
        WriteFile(TempFileNameWithPath, TestData);
        return TempFileNameWithPath;
    }
}
