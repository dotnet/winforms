// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using Microsoft.VisualBasic.FileIO;

namespace Microsoft.VisualBasic.MyServices.Tests;

// Copy and overwrite semantics of FileSystemProxy.CopyFile and CopyDirectory, limited to paths owned by each test.
// Overloads that take a UIOption are only exercised through argument validation that fails before the shell is used.
public class FileSystemProxyCopyTests : FileCleanupTestBase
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

    private string CreateFile(string relativePath, string content)
    {
        string path = Path.Join(TestDirectory, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    // Describes a tree as sorted relative entries: directories end with a separator and files carry their content.
    private static string[] Snapshot(string root) =>
        Sort(
        [
            .. Directory.GetDirectories(root, "*", System.IO.SearchOption.AllDirectories)
                .Select(directory => Path.GetRelativePath(root, directory) + Path.DirectorySeparatorChar),
            .. Directory.GetFiles(root, "*", System.IO.SearchOption.AllDirectories)
                .Select(file => $"{Path.GetRelativePath(root, file)}={File.ReadAllText(file)}")
        ]);

    private static string[] Sort(string[] entries) => [.. entries.Order(StringComparer.OrdinalIgnoreCase)];

    [Fact]
    public void CopyFile_CopiesExactBytesIntoMissingDestinationDirectories()
    {
        // Copying to a path whose parent folders don't exist creates them and duplicates the exact bytes, leaving the source intact.
        byte[] data = [0x00, 0x01, 0x0D, 0x0A, 0x80, 0xFF];
        string source = Path.Join(TestDirectory, "source.bin");
        File.WriteAllBytes(source, data);
        string destination = Path.Join(TestDirectory, "missing", "nested", "copy.bin");

        _fileSystem.CopyFile(source, destination);

        Assert.Equal(data, File.ReadAllBytes(destination));
        Assert.Equal(data, File.ReadAllBytes(source));
    }

    [Fact]
    public void CopyFile_OverwriteTrue_ReplacesLongerDestinationEntirely()
    {
        // Overwriting a longer destination leaves exactly the source content, with no trailing bytes from the old file.
        string source = CreateFile("source.txt", SourceData);
        string destination = CreateFile("destination.txt", "a much longer original destination");

        _fileSystem.CopyFile(source, destination, overwrite: true);

        Assert.Equal(SourceData, File.ReadAllText(destination));
        Assert.Equal(SourceData, File.ReadAllText(source));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CopyFile_OntoItself_ThrowsAndKeepsContent(bool overwrite)
    {
        // Copying a file onto itself, even when spelled with a dot segment, fails regardless of overwrite and keeps its data.
        string source = CreateFile("self.txt", SourceData);
        string samePath = Path.Join(TestDirectory, ".", "self.txt");

        Assert.ThrowsAny<IOException>(() => _fileSystem.CopyFile(source, samePath, overwrite));

        Assert.Equal(SourceData, File.ReadAllText(source));
        Assert.Equal([source], Directory.GetFiles(TestDirectory));
    }

    [Fact]
    public void CopyFile_MissingOrDirectorySource_ThrowsFileNotFoundWithoutCreatingDestination()
    {
        // A source that doesn't exist, or that names a directory, is reported as a missing file before any destination folder is created.
        string destinationParent = Path.Join(TestDirectory, "unused");
        string destination = Path.Join(destinationParent, "copy.txt");
        string missing = Path.Join(TestDirectory, "missing.txt");
        string directory = Path.Join(TestDirectory, "folder");
        Directory.CreateDirectory(directory);

        FileNotFoundException missingException = Assert.Throws<FileNotFoundException>(() => _fileSystem.CopyFile(missing, destination));
        FileNotFoundException directoryException = Assert.Throws<FileNotFoundException>(() => _fileSystem.CopyFile(directory, destination, overwrite: true));

        Assert.Equal(missing, missingException.FileName);
        Assert.Equal(directory, directoryException.FileName);
        Assert.False(Directory.Exists(destinationParent));
        Assert.Empty(Directory.GetFileSystemEntries(directory));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CopyFile_DestinationIsDirectory_ThrowsAndLeavesDirectoryUnchanged(bool overwrite)
    {
        // A destination that is an existing directory is never replaced or written into, even with overwrite.
        string source = CreateFile("source.txt", SourceData);
        string destination = Path.Join(TestDirectory, "existing");
        string kept = CreateFile(Path.Join("existing", "kept.txt"), DestData);

        Assert.Throws<IOException>(() => _fileSystem.CopyFile(source, destination, overwrite));

        Assert.Equal([kept], Directory.GetFileSystemEntries(destination));
        Assert.Equal(DestData, File.ReadAllText(kept));
    }

    [Fact]
    public void CopyFile_RejectsEmptyOrDirectoryStylePathsBeforeCopying()
    {
        // Null or empty file names and names ending in a separator are rejected and identify the offending argument.
        string source = CreateFile("source.txt", SourceData);
        string destination = Path.Join(TestDirectory, "copy.txt");

        Assert.Throws<ArgumentNullException>("sourceFileName", () => _fileSystem.CopyFile(null, destination));
        Assert.Throws<ArgumentNullException>("sourceFileName", () => _fileSystem.CopyFile("", destination, overwrite: true));
        Assert.Throws<ArgumentNullException>("destinationFileName", () => _fileSystem.CopyFile(source, null));
        Assert.Throws<ArgumentNullException>("destinationFileName", () => _fileSystem.CopyFile(source, "", overwrite: true));
        Assert.Throws<ArgumentException>("sourceFileName", () => _fileSystem.CopyFile(source + Path.DirectorySeparatorChar, destination));
        Assert.Throws<ArgumentException>("destinationFileName", () => _fileSystem.CopyFile(source, destination + Path.AltDirectorySeparatorChar, overwrite: true));

        Assert.Equal([source], Directory.GetFileSystemEntries(TestDirectory));
    }

    [Fact]
    public void CopyFile_UndefinedUIOptions_ThrowBeforeCopying()
    {
        // Undefined dialog and cancel options are rejected before the source is checked. The source is missing so that,
        // if validation were skipped, the missing-file check would still stop the call before any shell operation.
        string missingSource = Path.Join(TestDirectory, "missing.txt");
        string destination = Path.Join(TestDirectory, "copy.txt");

        Assert.Throws<InvalidEnumArgumentException>("showUI", () => _fileSystem.CopyFile(missingSource, destination, (UIOption)0));
        Assert.Throws<InvalidEnumArgumentException>("showUI", () => _fileSystem.CopyFile(missingSource, destination, (UIOption)0, UICancelOption.ThrowException));
        Assert.Throws<InvalidEnumArgumentException>("onUserCancel", () => _fileSystem.CopyFile(missingSource, destination, UIOption.OnlyErrorDialogs, (UICancelOption)0));

        Assert.Empty(Directory.GetFileSystemEntries(TestDirectory));
    }

    [Fact]
    public void CopyDirectory_CopiesNestedTreeAndEmptyFoldersIntoMissingParent()
    {
        // Copying creates the destination and its missing parents and reproduces every nested file and empty folder.
        string source = Path.Join(TestDirectory, "source");
        CreateFile(Path.Join("source", "root.txt"), "root");
        CreateFile(Path.Join("source", "a", "child.txt"), "child");
        CreateFile(Path.Join("source", "a", "b", "grandchild.txt"), "grandchild");
        Directory.CreateDirectory(Path.Join(source, "empty", "deeper"));
        string[] expected = Snapshot(source);
        string destination = Path.Join(TestDirectory, "missing", "destination");

        _fileSystem.CopyDirectory(source, destination);

        Assert.Equal(expected, Snapshot(destination));
        Assert.Equal(expected, Snapshot(source));
        Assert.Contains($"empty{Path.DirectorySeparatorChar}deeper{Path.DirectorySeparatorChar}", expected);
    }

    [Fact]
    public void CopyDirectory_OverwriteFalse_MergesOtherEntriesAndReportsNestedConflict()
    {
        // Without overwrite, a nested conflict keeps the destination file and is reported in the exception data, while all other entries are still merged in.
        string source = Path.Join(TestDirectory, "source");
        CreateFile(Path.Join("source", "top.txt"), "top");
        CreateFile(Path.Join("source", "nested", "conflict.txt"), "source conflict");
        CreateFile(Path.Join("source", "nested", "deeper", "new.txt"), "new");
        string destination = Path.Join(TestDirectory, "destination");
        CreateFile(Path.Join("destination", "nested", "conflict.txt"), "destination conflict");
        CreateFile(Path.Join("destination", "extra.txt"), "extra");
        string[] sourceBefore = Snapshot(source);

        IOException exception = Assert.Throws<IOException>(() => _fileSystem.CopyDirectory(source, destination, overwrite: false));

        DictionaryEntry failure = Assert.Single(exception.Data.Cast<DictionaryEntry>());
        Assert.EndsWith(Path.Join("source", "nested", "conflict.txt"), Assert.IsType<string>(failure.Key), StringComparison.OrdinalIgnoreCase);
        char separator = Path.DirectorySeparatorChar;
        Assert.Equal(
            Sort(
            [
                "extra.txt=extra",
                $"nested{separator}",
                $"nested{separator}conflict.txt=destination conflict",
                $"nested{separator}deeper{separator}",
                $"nested{separator}deeper{separator}new.txt=new",
                "top.txt=top"
            ]),
            Snapshot(destination));
        Assert.Equal(sourceBefore, Snapshot(source));
    }

    [Fact]
    public void CopyDirectory_OverwriteTrue_ReplacesNestedConflictAndKeepsDestinationOnlyEntries()
    {
        // Overwriting replaces each conflicting file entirely but merges rather than mirrors, so destination-only entries remain.
        string source = Path.Join(TestDirectory, "source");
        CreateFile(Path.Join("source", "top.txt"), "top");
        CreateFile(Path.Join("source", "nested", "conflict.txt"), SourceData);
        string destination = Path.Join(TestDirectory, "destination");
        CreateFile(Path.Join("destination", "nested", "conflict.txt"), "a much longer destination conflict");
        CreateFile(Path.Join("destination", "nested", "extra.txt"), "extra");
        Directory.CreateDirectory(Path.Join(destination, "kept"));

        _fileSystem.CopyDirectory(source, destination, overwrite: true);

        char separator = Path.DirectorySeparatorChar;
        Assert.Equal(
            Sort(
            [
                $"kept{separator}",
                $"nested{separator}",
                $"nested{separator}conflict.txt={SourceData}",
                $"nested{separator}extra.txt=extra",
                "top.txt=top"
            ]),
            Snapshot(destination));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CopyDirectory_OntoItself_ThrowsWithoutChangingContents(bool overwrite)
    {
        // A directory can't be copied onto itself, even when spelled with a dot segment, different case and a trailing separator.
        // The tree has no files, so without the self-copy check the merge would succeed instead of failing on a file conflict.
        string source = Path.Join(TestDirectory, "source");
        Directory.CreateDirectory(Path.Join(source, "empty"));
        string[] before = Snapshot(source);
        string samePath = Path.Join(TestDirectory, ".", "SOURCE") + Path.DirectorySeparatorChar;

        Assert.Throws<IOException>(() => _fileSystem.CopyDirectory(source, samePath, overwrite));

        Assert.Equal(before, Snapshot(source));
    }

    [Fact]
    public void CopyDirectory_IntoOwnSubdirectory_ThrowsButSiblingWithSharedPrefixSucceeds()
    {
        // A destination nested under the source is rejected as cyclic, while a sibling whose name merely starts with the source name is allowed.
        string source = Path.Join(TestDirectory, "source");
        CreateFile(Path.Join("source", "file.txt"), SourceData);
        string[] before = Snapshot(source);

        Assert.Throws<InvalidOperationException>(() => _fileSystem.CopyDirectory(source, Path.Join(source, "child", "copy"), overwrite: true));
        Assert.Equal(before, Snapshot(source));

        string sibling = Path.Join(TestDirectory, "sourceCopy");
        _fileSystem.CopyDirectory(source, sibling);
        Assert.Equal(before, Snapshot(sibling));
    }

    [Fact]
    public void CopyDirectory_InvalidSourceOrDestination_ThrowsWithoutCopying()
    {
        // A missing source, a source that is a file, or a destination that is an existing file is rejected before anything is copied.
        string destination = Path.Join(TestDirectory, "destination");
        string file = CreateFile("file.txt", DestData);

        Assert.Throws<DirectoryNotFoundException>(() => _fileSystem.CopyDirectory(Path.Join(TestDirectory, "missing"), destination));
        Assert.Throws<DirectoryNotFoundException>(() => _fileSystem.CopyDirectory(file, destination, overwrite: true));
        Assert.False(Directory.Exists(destination));

        string source = Path.Join(TestDirectory, "source");
        CreateFile(Path.Join("source", "inner.txt"), SourceData);
        IOException fileException = Assert.Throws<IOException>(() => _fileSystem.CopyDirectory(source, file, overwrite: true));
        Assert.Contains(file, fileException.Message);

        Assert.Equal(DestData, File.ReadAllText(file));
        Assert.Equal(Sort([$"file.txt={DestData}", $"source{Path.DirectorySeparatorChar}", $"source{Path.DirectorySeparatorChar}inner.txt={SourceData}"]), Snapshot(TestDirectory));
    }

    [Fact]
    public void CopyDirectory_RejectsInvalidArgumentsBeforeCopying()
    {
        // Null, empty or malformed directory paths and undefined dialog or cancel options are rejected before anything is created.
        string source = Path.Join(TestDirectory, "source");
        CreateFile(Path.Join("source", "file.txt"), SourceData);
        string destination = Path.Join(TestDirectory, "destination");

        Assert.Throws<ArgumentNullException>(() => _fileSystem.CopyDirectory(null, destination));
        Assert.Throws<ArgumentException>(() => _fileSystem.CopyDirectory("", destination, overwrite: true));
        Assert.Throws<ArgumentNullException>(() => _fileSystem.CopyDirectory(source, null));
        Assert.Throws<ArgumentException>(() => _fileSystem.CopyDirectory(source, "", overwrite: true));
        Assert.Throws<ArgumentException>(() => _fileSystem.CopyDirectory(source, Path.Join(TestDirectory, "bad\0name")));

        // The source is missing so that, if enum validation were skipped, the missing-directory check would still stop the call before any shell operation.
        string missingSource = Path.Join(TestDirectory, "missing");
        Assert.Throws<InvalidEnumArgumentException>("showUI", () => _fileSystem.CopyDirectory(missingSource, destination, (UIOption)0));
        Assert.Throws<InvalidEnumArgumentException>("showUI", () => _fileSystem.CopyDirectory(missingSource, destination, (UIOption)0, UICancelOption.ThrowException));
        Assert.Throws<InvalidEnumArgumentException>("onUserCancel", () => _fileSystem.CopyDirectory(missingSource, destination, UIOption.OnlyErrorDialogs, (UICancelOption)0));

        Assert.Equal(Sort([$"source{Path.DirectorySeparatorChar}", $"source{Path.DirectorySeparatorChar}file.txt={SourceData}"]), Snapshot(TestDirectory));
    }
}
