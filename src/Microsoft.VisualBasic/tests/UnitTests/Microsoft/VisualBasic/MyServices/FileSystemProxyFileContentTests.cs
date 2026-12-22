// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace Microsoft.VisualBasic.MyServices.Tests;

public class FileSystemProxyFileContentTests : FileCleanupTestBase
{
    private const string Text = "H\u00e9\u20ac\U0001F600";

    private static readonly byte[] s_original = [.. "a,b\r\n"u8];

    private static readonly string[] s_readOperations =
    [
        "ReadAllBytes",
        "ReadAllText",
        "ReadAllText(encoding)",
        "OpenTextFileReader",
        "OpenTextFileReader(encoding)",
        "OpenTextFieldParser",
        "OpenTextFieldParser(delimiters)",
        "OpenTextFieldParser(fieldWidths)"
    ];

    private static readonly string[] s_writeOperations =
    [
        "WriteAllBytes",
        "WriteAllBytes(append)",
        "WriteAllText",
        "WriteAllText(append)",
        "WriteAllText(encoding)",
        "WriteAllText(encoding, append)",
        "OpenTextFileWriter",
        "OpenTextFileWriter(append)",
        "OpenTextFileWriter(encoding)",
        "OpenTextFileWriter(encoding, append)"
    ];

    private readonly FileSystemProxy _fileSystem = new Devices.ServerComputer().FileSystem;

    public static TheoryData<string> ReadOperations => [.. s_readOperations];

    public static TheoryData<string> WriteOperations => [.. s_writeOperations];

    public static TheoryData<string> AllOperations => [.. s_readOperations, .. s_writeOperations];

    protected override void Dispose(bool disposing)
    {
        // Remove this test's owned files; the base class only deletes an empty test directory.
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

    [Fact]
    public void WriteAllBytes_AppendExtendsAndOverwriteTruncates()
    {
        // Appending creates a missing file and adds after the existing bytes, while overwriting replaces every
        // previous byte. Byte order mark bytes are stored verbatim rather than treated as text.
        string file = GetTestFilePath();
        byte[] allValues = [.. Enumerable.Range(0, 256).Select(value => (byte)value)];
        byte[] mark = [0xEF, 0xBB, 0xBF];

        _fileSystem.WriteAllBytes(file, allValues, append: true);
        Assert.Equal(allValues, _fileSystem.ReadAllBytes(file));

        _fileSystem.WriteAllBytes(file, mark, append: true);
        Assert.Equal([.. allValues, .. mark], _fileSystem.ReadAllBytes(file));

        _fileSystem.WriteAllBytes(file, mark, append: false);
        Assert.Equal(mark, _fileSystem.ReadAllBytes(file));
        Assert.Equal(string.Empty, _fileSystem.ReadAllText(file));

        _fileSystem.WriteAllBytes(file, [], append: false);
        Assert.Empty(_fileSystem.ReadAllBytes(file));
    }

    [Theory]
    [InlineData("utf-8", true)]
    [InlineData("utf-8-unmarked", false)]
    [InlineData("utf-16", true)]
    [InlineData("utf-16BE", true)]
    [InlineData("utf-32", true)]
    [InlineData("us-ascii", false)]
    [InlineData("latin1", false)]
    public void WriteAllText_WritesRequestedEncodingAndMark(string encodingName, bool hasMark)
    {
        // Text is stored with the requested encoding and its byte order mark, if any. When reading back, a mark
        // selects the encoding; otherwise the caller's fallback encoding is used.
        Encoding encoding = GetEncoding(encodingName);
        string file = GetTestFilePath();
        byte[] body = encoding.GetBytes(Text);

        _fileSystem.WriteAllText(file, Text, append: false, encoding);

        Assert.Equal([.. encoding.GetPreamble(), .. body], File.ReadAllBytes(file));
        Assert.Equal(encoding.GetString(body), _fileSystem.ReadAllText(file, encoding));

        Encoding expectedEncoding = hasMark ? encoding : Encoding.Latin1;
        string expectedText = expectedEncoding.GetString(body);
        Assert.Equal(expectedText, _fileSystem.ReadAllText(file, Encoding.Latin1));
        using StreamReader reader = _fileSystem.OpenTextFileReader(file, Encoding.Latin1);
        Assert.Equal(expectedText, reader.ReadToEnd());
        Assert.Equal(expectedEncoding.CodePage, reader.CurrentEncoding.CodePage);
    }

    [Fact]
    public void WriteAllText_DefaultsToUtf8WithMark()
    {
        // The overload without an encoding writes UTF-8 with a byte order mark and reads it back unchanged.
        string file = GetTestFilePath();

        _fileSystem.WriteAllText(file, Text, append: false);

        Assert.Equal([.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(Text)], File.ReadAllBytes(file));
        Assert.Equal(Text, _fileSystem.ReadAllText(file));
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    [InlineData("utf-16BE")]
    [InlineData("utf-32")]
    public void WriteAllText_AppendContinuesInEncodingOfExistingMark(string existingEncodingName)
    {
        // Appending to a file that starts with a byte order mark continues in that file's encoding without a
        // second mark, even when the caller requests ASCII or relies on the UTF-8 default.
        Encoding existing = GetEncoding(existingEncodingName);
        string file = GetTestFilePath();
        const string Expected = "first\u00e9second\u00e9third";

        _fileSystem.WriteAllText(file, "first\u00e9", append: false, existing);
        _fileSystem.WriteAllText(file, "second\u00e9", append: true, Encoding.ASCII);
        _fileSystem.WriteAllText(file, "third", append: true);

        Assert.Equal([.. existing.GetPreamble(), .. existing.GetBytes(Expected)], File.ReadAllBytes(file));
        Assert.Equal(Expected, _fileSystem.ReadAllText(file));
    }

    [Fact]
    public void WriteAllText_UsesRequestedEncodingWithoutExistingMark()
    {
        // Without an existing mark the requested encoding is used: an unmarked file is extended without inserting a
        // mark, appending creates a missing file with the mark, and overwriting truncates and replaces the encoding.
        string unmarked = GetTestFilePath();
        _fileSystem.WriteAllBytes(unmarked, Encoding.Unicode.GetBytes("ab"), append: false);

        _fileSystem.WriteAllText(unmarked, "d\u00e9", append: true, Encoding.Unicode);

        Assert.Equal(Encoding.Unicode.GetBytes("abd\u00e9"), File.ReadAllBytes(unmarked));
        Assert.Equal("abd\u00e9", _fileSystem.ReadAllText(unmarked, Encoding.Unicode));

        string missing = GetTestFilePath();
        _fileSystem.WriteAllText(missing, "longer text", append: true, Encoding.Unicode);
        Assert.Equal([.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes("longer text")], File.ReadAllBytes(missing));

        string missingWithDefault = GetTestFilePath();
        _fileSystem.WriteAllText(missingWithDefault, "\u00e9", append: true);
        Assert.Equal([.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes("\u00e9")], File.ReadAllBytes(missingWithDefault));

        _fileSystem.WriteAllText(missing, "z", append: false, Encoding.UTF32);
        Assert.Equal([.. Encoding.UTF32.GetPreamble(), .. Encoding.UTF32.GetBytes("z")], File.ReadAllBytes(missing));

        _fileSystem.WriteAllText(missing, "y", append: false);
        Assert.Equal([.. Encoding.UTF8.GetPreamble(), .. "y"u8], File.ReadAllBytes(missing));
    }

    [Fact]
    public void OpenTextFileWriter_ForwardsAppendAndEncoding()
    {
        // Both writer factories append or truncate as requested. The default is UTF-8, and unlike WriteAllText the
        // requested encoding is always used when appending.
        string file = GetTestFilePath();
        using (StreamWriter writer = _fileSystem.OpenTextFileWriter(file, append: false))
        {
            Assert.Same(Encoding.UTF8, writer.Encoding);
            writer.Write("a");
        }

        using (StreamWriter writer = _fileSystem.OpenTextFileWriter(file, append: true))
        {
            writer.Write("b");
        }

        using (StreamWriter writer = _fileSystem.OpenTextFileWriter(file, append: true, Encoding.Unicode))
        {
            Assert.Same(Encoding.Unicode, writer.Encoding);
            writer.Write("c");
        }

        Assert.Equal([.. Encoding.UTF8.GetPreamble(), .. "ab"u8, .. Encoding.Unicode.GetBytes("c")], File.ReadAllBytes(file));

        using (StreamWriter writer = _fileSystem.OpenTextFileWriter(file, append: false, Encoding.BigEndianUnicode))
        {
            writer.Write("d");
        }

        Assert.Equal([.. Encoding.BigEndianUnicode.GetPreamble(), .. Encoding.BigEndianUnicode.GetBytes("d")], File.ReadAllBytes(file));

        using (StreamWriter writer = _fileSystem.OpenTextFileWriter(file, append: false))
        {
            writer.Write("e");
        }

        Assert.Equal([.. Encoding.UTF8.GetPreamble(), .. "e"u8], File.ReadAllBytes(file));
    }

    [Fact]
    public void OpenTextFileWriter_SharesOnlyReadAccess()
    {
        // While the factory's writer is open, a parser that shares writing can read flushed text, but any other
        // writer, even one that shares everything, fails, as do readers that refuse to share with a writer.
        // The writer's output is intact afterwards.
        string file = GetTestFilePath();
        using (StreamWriter writer = _fileSystem.OpenTextFileWriter(file, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
        {
            writer.Write("a,b\r\n");
            writer.Flush();

            using (TextFieldParser parser = _fileSystem.OpenTextFieldParser(file, ","))
            {
                Assert.Equal(["a", "b"], parser.ReadFields());
            }

            Assert.Throws<IOException>(() => new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite).Dispose());
            Assert.Throws<IOException>(() => _fileSystem.ReadAllBytes(file));
            Assert.Throws<IOException>(() => _fileSystem.WriteAllBytes(file, [1], append: true));
            writer.Write("c,d");
        }

        Assert.Equal("a,b\r\nc,d", _fileSystem.ReadAllText(file));
    }

    [Fact]
    public void OpenTextFileReader_DetectsMarkAndOtherwiseUsesRequestedEncoding()
    {
        // The default reader honors a byte order mark. Unmarked bytes are decoded with UTF-8 by default, or with
        // the encoding the caller supplies.
        string marked = GetTestFilePath();
        _fileSystem.WriteAllText(marked, Text, append: false, Encoding.UTF32);
        using (StreamReader reader = _fileSystem.OpenTextFileReader(marked))
        {
            Assert.Equal(Text, reader.ReadToEnd());
            Assert.Equal(Encoding.UTF32.CodePage, reader.CurrentEncoding.CodePage);
        }

        string file = GetTestFilePath();
        _fileSystem.WriteAllBytes(file, [0x41, 0xE9], append: false);

        using (StreamReader reader = _fileSystem.OpenTextFileReader(file))
        {
            Assert.Equal("A\uFFFD", reader.ReadToEnd());
            Assert.Equal(Encoding.UTF8.CodePage, reader.CurrentEncoding.CodePage);
        }

        using (StreamReader reader = _fileSystem.OpenTextFileReader(file, Encoding.Latin1))
        {
            Assert.Equal("A\u00e9", reader.ReadToEnd());
        }

        Assert.Equal("A\uFFFD", _fileSystem.ReadAllText(file));
        Assert.Equal("A\u00e9", _fileSystem.ReadAllText(file, Encoding.Latin1));
    }

    [Fact]
    public void ReadAndWrite_ReportStrictEncodingFailures()
    {
        // Encodings configured to throw report undecodable bytes and unencodable text instead of substituting
        // replacement characters.
        string file = GetTestFilePath();
        _fileSystem.WriteAllBytes(file, [0x41, 0x80], append: false);
        UTF8Encoding strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

        Assert.Throws<DecoderFallbackException>(() => _fileSystem.ReadAllText(file, strict));
        using (StreamReader reader = _fileSystem.OpenTextFileReader(file, strict))
        {
            Assert.Throws<DecoderFallbackException>(() => reader.ReadToEnd());
        }

        Assert.Throws<EncoderFallbackException>(() => _fileSystem.WriteAllText(GetTestFilePath(), "a\uD800b", append: false, strict));
    }

    [Fact]
    public void OpenTextFieldParser_ForwardsDelimiters()
    {
        // Every supplied delimiter splits fields, quoted fields keep embedded delimiters, and a marked file is decoded.
        string file = GetTestFilePath();
        _fileSystem.WriteAllText(file, "a,b;c\r\n\"x;y\",\u00e9\r\n", append: false, Encoding.Unicode);

        using TextFieldParser parser = _fileSystem.OpenTextFieldParser(file, ",", ";");

        Assert.Equal(FieldType.Delimited, parser.TextFieldType);
        Assert.Equal([",", ";"], parser.Delimiters);
        Assert.Null(parser.FieldWidths);
        Assert.Equal(["a", "b", "c"], parser.ReadFields());
        Assert.Equal(["x;y", "\u00e9"], parser.ReadFields());
        Assert.True(parser.EndOfData);
    }

    [Fact]
    public void OpenTextFieldParser_ForwardsFieldWidths()
    {
        // Widths split each line into fixed columns, and a final nonpositive width takes the rest of the line.
        string file = GetTestFilePath();
        _fileSystem.WriteAllText(file, "abcdeRest of line\r\n12345tail\r\n", append: false);

        using TextFieldParser parser = _fileSystem.OpenTextFieldParser(file, 3, 2, -1);

        Assert.Equal(FieldType.FixedWidth, parser.TextFieldType);
        Assert.Equal([3, 2, -1], parser.FieldWidths);
        Assert.Null(parser.Delimiters);
        Assert.Equal(["abc", "de", "Rest of line"], parser.ReadFields());
        Assert.Equal(["123", "45", "tail"], parser.ReadFields());
        Assert.True(parser.EndOfData);
    }

    [Fact]
    public void OpenTextFieldParser_WithoutLayoutReadsLinesInDetectedEncoding()
    {
        // The plain overload leaves the layout unset so lines are read raw; a marked file is decoded with its
        // encoding, and an unmarked file defaults to UTF-8.
        string marked = GetTestFilePath();
        _fileSystem.WriteAllText(marked, "\u00e9,1\r\nnext", append: false, Encoding.BigEndianUnicode);
        using (TextFieldParser parser = _fileSystem.OpenTextFieldParser(marked))
        {
            Assert.Equal(FieldType.Delimited, parser.TextFieldType);
            Assert.Null(parser.Delimiters);
            Assert.Null(parser.FieldWidths);
            Assert.Equal("\u00e9,1", parser.ReadLine());
            Assert.Equal("next", parser.ReadLine());
            Assert.True(parser.EndOfData);
        }

        string unmarked = GetTestFilePath();
        _fileSystem.WriteAllBytes(unmarked, [0xE9], append: false);
        using TextFieldParser unmarkedParser = _fileSystem.OpenTextFieldParser(unmarked);
        Assert.Equal("\uFFFD", unmarkedParser.ReadLine());
    }

    [Fact]
    public void ReadAllApis_RejectInvalidPathsAndNullEncoding()
    {
        // The whole-file readers reject a missing, empty or malformed path and a null encoding.
        string file = GetTestFilePath();
        File.WriteAllBytes(file, s_original);

        Assert.Throws<ArgumentNullException>("path", () => _fileSystem.ReadAllBytes(null));
        Assert.Throws<ArgumentException>("path", () => _fileSystem.ReadAllBytes(string.Empty));
        Assert.Throws<ArgumentException>(() => _fileSystem.ReadAllBytes(file + "\0"));
        Assert.Throws<ArgumentNullException>("path", () => _fileSystem.ReadAllText(null));
        Assert.Throws<ArgumentException>("path", () => _fileSystem.ReadAllText(string.Empty));
        Assert.Throws<ArgumentException>(() => _fileSystem.ReadAllText(file + "\0"));
        Assert.Throws<ArgumentNullException>("path", () => _fileSystem.ReadAllText(null, Encoding.UTF8));
        Assert.Throws<ArgumentNullException>("encoding", () => _fileSystem.ReadAllText(file, null));
    }

    [Theory]
    [InlineData("OpenTextFileReader", "file")]
    [InlineData("OpenTextFileReader(encoding)", "file")]
    [InlineData("OpenTextFieldParser", "path")]
    [InlineData("OpenTextFieldParser(delimiters)", "path")]
    [InlineData("OpenTextFieldParser(fieldWidths)", "path")]
    [InlineData("WriteAllBytes", "file")]
    [InlineData("WriteAllBytes(append)", "file")]
    [InlineData("WriteAllText", "file")]
    [InlineData("WriteAllText(append)", "file")]
    [InlineData("WriteAllText(encoding)", "file")]
    [InlineData("WriteAllText(encoding, append)", "file")]
    [InlineData("OpenTextFileWriter", "file")]
    [InlineData("OpenTextFileWriter(append)", "file")]
    [InlineData("OpenTextFileWriter(encoding)", "file")]
    [InlineData("OpenTextFileWriter(encoding, append)", "file")]
    public void FilePathOperations_RejectInvalidPaths(string operation, string paramName)
    {
        // A missing or empty path, a path ending in a separator, or a path containing NUL is rejected without
        // creating anything.
        string newPath = Path.Join(TestDirectory, "new");

        Assert.Throws<ArgumentNullException>(paramName, () => Use(operation, null));
        Assert.Throws<ArgumentNullException>(paramName, () => Use(operation, string.Empty));
        Assert.Throws<ArgumentException>(paramName, () => Use(operation, newPath + Path.DirectorySeparatorChar));
        Assert.Throws<ArgumentException>(paramName, () => Use(operation, newPath + Path.AltDirectorySeparatorChar));
        Assert.Throws<ArgumentException>(() => Use(operation, newPath + "\0"));

        Assert.Empty(Directory.EnumerateFileSystemEntries(TestDirectory));
    }

    [Theory]
    [MemberData(nameof(ReadOperations))]
    public void ReadOperations_ThrowForMissingFile(string operation)
    {
        // Reading a file that does not exist reports it as not found and does not create it.
        string missing = Path.Join(TestDirectory, "missing.txt");

        Assert.Throws<FileNotFoundException>(() => Use(operation, missing));

        Assert.False(File.Exists(missing));
    }

    [Theory]
    [MemberData(nameof(WriteOperations))]
    public void WriteOperations_ThrowForMissingDirectory(string operation)
    {
        // Writing, including appending, does not create a missing parent directory.
        string missingDirectory = Path.Join(TestDirectory, "missing");

        Assert.Throws<DirectoryNotFoundException>(() => Use(operation, Path.Join(missingDirectory, "file.txt")));

        Assert.False(Directory.Exists(missingDirectory));
    }

    [Theory]
    [MemberData(nameof(AllOperations))]
    public void Operations_ThrowWhileTestHoldsExclusiveLock(string operation)
    {
        // A file the test holds open without sharing can be neither read nor written, and stays unchanged.
        string file = GetTestFilePath();
        File.WriteAllBytes(file, s_original);

        using (FileStream exclusive = new(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Throws<IOException>(() => Use(operation, file));
        }

        Assert.Equal(s_original, File.ReadAllBytes(file));
    }

    [Theory]
    [MemberData(nameof(ReadOperations))]
    public void ReadOperations_SucceedWhileTestSharesRead(string operation)
    {
        // Readers coexist with a test handle that only reads and shares reading.
        string file = GetTestFilePath();
        File.WriteAllBytes(file, s_original);

        using FileStream shared = new(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        Use(operation, file);
    }

    [Theory]
    [MemberData(nameof(WriteOperations))]
    public void WriteOperations_ThrowWhileTestSharesOnlyRead(string operation)
    {
        // A test handle that shares only reading blocks every writer, including appends, and the file stays unchanged.
        string file = GetTestFilePath();
        File.WriteAllBytes(file, s_original);

        using (FileStream shared = new(file, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Throws<IOException>(() => Use(operation, file));
        }

        Assert.Equal(s_original, File.ReadAllBytes(file));
    }

    private static Encoding GetEncoding(string name) => name switch
    {
        "utf-8" => Encoding.UTF8,
        "utf-8-unmarked" => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        "utf-16" => Encoding.Unicode,
        "utf-16BE" => Encoding.BigEndianUnicode,
        "utf-32" => Encoding.UTF32,
        "us-ascii" => Encoding.ASCII,
        "latin1" => Encoding.Latin1,
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    private void Use(string operation, string file)
    {
        switch (operation)
        {
            case "ReadAllBytes":
                _ = _fileSystem.ReadAllBytes(file);
                break;
            case "ReadAllText":
                _ = _fileSystem.ReadAllText(file);
                break;
            case "ReadAllText(encoding)":
                _ = _fileSystem.ReadAllText(file, Encoding.Unicode);
                break;
            case "OpenTextFileReader":
                _fileSystem.OpenTextFileReader(file).Dispose();
                break;
            case "OpenTextFileReader(encoding)":
                _fileSystem.OpenTextFileReader(file, Encoding.Unicode).Dispose();
                break;
            case "OpenTextFieldParser":
                _fileSystem.OpenTextFieldParser(file).Dispose();
                break;
            case "OpenTextFieldParser(delimiters)":
                _fileSystem.OpenTextFieldParser(file, ",").Dispose();
                break;
            case "OpenTextFieldParser(fieldWidths)":
                _fileSystem.OpenTextFieldParser(file, 1, -1).Dispose();
                break;
            case "WriteAllBytes":
                _fileSystem.WriteAllBytes(file, [0x7A], append: false);
                break;
            case "WriteAllBytes(append)":
                _fileSystem.WriteAllBytes(file, [0x7A], append: true);
                break;
            case "WriteAllText":
                _fileSystem.WriteAllText(file, "z", append: false);
                break;
            case "WriteAllText(append)":
                _fileSystem.WriteAllText(file, "z", append: true);
                break;
            case "WriteAllText(encoding)":
                _fileSystem.WriteAllText(file, "z", append: false, Encoding.Unicode);
                break;
            case "WriteAllText(encoding, append)":
                _fileSystem.WriteAllText(file, "z", append: true, Encoding.Unicode);
                break;
            case "OpenTextFileWriter":
                _fileSystem.OpenTextFileWriter(file, append: false).Dispose();
                break;
            case "OpenTextFileWriter(append)":
                _fileSystem.OpenTextFileWriter(file, append: true).Dispose();
                break;
            case "OpenTextFileWriter(encoding)":
                _fileSystem.OpenTextFileWriter(file, append: false, Encoding.Unicode).Dispose();
                break;
            case "OpenTextFileWriter(encoding, append)":
                _fileSystem.OpenTextFileWriter(file, append: true, Encoding.Unicode).Dispose();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation));
        }
    }
}
