// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Collections;
using System.Xml.Linq;

namespace System.Resources.Tests;

// NB: doesn't require thread affinity
public class ResXResourceWriterTests
{
    private readonly byte[] _testBytes = [1, 2, 3];
    private readonly string _testString1 = "TestString1";
    private readonly string _testString2 = "TestString2";
    private readonly string _resxFileName = "test.resx";
    private readonly DateTime _testDateTime = new(2023, 5, 4);
    private readonly Func<Type, string> _typeNameConverter = type => type?.AssemblyQualifiedName ?? string.Empty;

    [Fact]
    public void TestRoundTrip()
    {
        string key = "Some.Key.Name";
        string value = "Some.Key.Value";

        using MemoryStream stream = new();
        using (ResXResourceWriter writer = new(stream))
        {
            writer.AddResource(key, value);
        }

        byte[] buffer = stream.ToArray();
        using ResXResourceReader reader = new(new MemoryStream(buffer));
        var dictionary = new Dictionary<object, object>();
        IDictionaryEnumerator dictionaryEnumerator = reader.GetEnumerator();
        while (dictionaryEnumerator.MoveNext())
        {
            dictionary.Add(dictionaryEnumerator.Key, dictionaryEnumerator.Value);
        }

        KeyValuePair<object, object> pair = Assert.Single(dictionary);
        Assert.Equal(key, pair.Key);
        Assert.Equal(value, pair.Value);
    }

    public static TheoryData<object, bool> RoundTrip_BoundaryValues_TestData
    {
        get
        {
            TheoryData<object, bool> data = new();
            object[] values =
            [
                null,
                string.Empty,
                " \t\r\n<&>\"' \u03A9 ",
                Array.Empty<byte>(),
                Enumerable.Range(0, 81).Select(i => (byte)i).ToArray(),
                int.MaxValue,
                decimal.MinValue,
                ' ',
                TimeSpan.FromTicks(123456789)
            ];

            foreach (object value in values)
            {
                data.Add(value, false);
                data.Add(value, true);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(RoundTrip_BoundaryValues_TestData))]
    public void ResXResourceWriter_RoundTrip_BoundaryValues(object value, bool metadata)
    {
        // Nulls, empty values, escaped whitespace and converter-backed values survive either table.
        using StringWriter output = new();
        using ResXResourceWriter writer = new(output);
        if (metadata)
        {
            writer.AddMetadata("value", value);
        }
        else
        {
            writer.AddResource("value", value);
        }

        writer.Generate();
        using var reader = ResXResourceReader.FromFileContents(output.ToString());
        IDictionaryEnumerator enumerator = metadata ? reader.GetMetadataEnumerator() : reader.GetEnumerator();

        Assert.True(enumerator.MoveNext());
        Assert.Equal("value", enumerator.Key);
        Assert.Equal(value, enumerator.Value);
        Assert.False(enumerator.MoveNext());
        Assert.False((metadata ? reader.GetEnumerator() : reader.GetMetadataEnumerator()).MoveNext());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResXResourceWriter_RoundTrip_DataNodeComment(bool objectOverload)
    {
        // Both node overloads preserve XML-sensitive comments as well as the resource value.
        const string Comment = "Translator: <keep> & \"quote\"\nsecond line";
        const string Value = " <value> & text ";
        ResXDataNode node = new("message", Value) { Comment = Comment };
        using StringWriter output = new();
        using ResXResourceWriter writer = new(output);
        if (objectOverload)
        {
            writer.AddResource("ignored", (object)node);
        }
        else
        {
            writer.AddResource(node);
        }

        writer.Generate();
        using var reader = ResXResourceReader.FromFileContents(output.ToString());
        reader.UseResXDataNodes = true;
        IDictionaryEnumerator enumerator = reader.GetEnumerator();
        Assert.True(enumerator.MoveNext());
        Assert.Equal("message", enumerator.Key);
        ResXDataNode result = Assert.IsType<ResXDataNode>(enumerator.Value);
        Assert.Equal("message", result.Name);
        Assert.Equal(Comment, result.Comment);
        Assert.Equal(Value, result.GetValue(typeResolver: null));
        Assert.False(enumerator.MoveNext());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResXResourceWriter_RoundTrip_DuplicateNames(bool metadata)
    {
        // Repeated rows are emitted; reading keeps the last exact key without merging case or tables.
        using StringWriter output = new();
        using ResXResourceWriter writer = new(output);
        Action<string, string> add = metadata ? writer.AddMetadata : writer.AddResource;
        add("key", "first");
        add("key", "last");
        add("KEY", "uppercase");
        if (metadata)
        {
            writer.AddResource("key", "resource");
        }
        else
        {
            writer.AddMetadata("key", "metadata");
        }

        writer.Generate();
        XDocument document = XDocument.Parse(output.ToString());
        Assert.Equal(
            [("key", "first"), ("key", "last"), ("KEY", "uppercase")],
            document.Root.Elements(metadata ? "metadata" : "data")
                .Select(element => ((string)element.Attribute("name"), element.Element("value").Value)));

        using var reader = ResXResourceReader.FromFileContents(output.ToString());
        IDictionaryEnumerator enumerator = metadata ? reader.GetMetadataEnumerator() : reader.GetEnumerator();
        Dictionary<string, string> actual = new();
        while (enumerator.MoveNext())
        {
            actual.Add((string)enumerator.Key, (string)enumerator.Value);
        }

        Assert.Equal(2, actual.Count);
        Assert.Equal("last", actual["key"]);
        Assert.Equal("uppercase", actual["KEY"]);

        IDictionaryEnumerator other = metadata ? reader.GetEnumerator() : reader.GetMetadataEnumerator();
        Assert.True(other.MoveNext());
        Assert.Equal("key", other.Key);
        Assert.Equal(metadata ? "resource" : "metadata", other.Value);
        Assert.False(other.MoveNext());
    }

    [Fact]
    public void ResXResourceWriter_Generate_FlushesAndRejectsFurtherWrites()
    {
        // Generate completes readable XML without closing the sink, and seals both resource tables.
        using StringWriter output = new();
        using ResXResourceWriter writer = new(output);
        writer.AddResource("resource", "value");
        writer.AddMetadata("metadata", "value");

        writer.Generate();

        using var reader = ResXResourceReader.FromFileContents(output.ToString());
        Assert.True(reader.GetEnumerator().MoveNext());
        Assert.True(reader.GetMetadataEnumerator().MoveNext());
        Assert.Throws<InvalidOperationException>(writer.Generate);
        Assert.Throws<InvalidOperationException>(() => writer.AddResource("late", "value"));
        Assert.Throws<InvalidOperationException>(() => writer.AddMetadata("late", "value"));
        Assert.Throws<InvalidOperationException>(() => writer.AddResource(new ResXDataNode("late", "value")));
        output.Write(string.Empty);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResXResourceWriter_Dispose_Stream(bool generate)
    {
        // Disposal generates pending resources and closes the supplied stream, even after explicit generation.
        using MemoryStream stream = new();
        using (ResXResourceWriter writer = new(stream))
        {
            writer.AddResource("resource", "value");
            if (generate)
            {
                writer.Generate();
                Assert.True(stream.CanWrite);
                using MemoryStream generatedInput = new(stream.ToArray());
                using ResXResourceReader generatedReader = new(generatedInput);
                Assert.True(generatedReader.GetEnumerator().MoveNext());
            }
        }

        Assert.False(stream.CanWrite);
        using MemoryStream input = new(stream.ToArray());
        using ResXResourceReader reader = new(input);
        IDictionaryEnumerator enumerator = reader.GetEnumerator();
        Assert.True(enumerator.MoveNext());
        Assert.Equal(new DictionaryEntry("resource", "value"), enumerator.Entry);
        Assert.False(enumerator.MoveNext());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResXResourceWriter_Close_TextWriter(bool generate)
    {
        // Close owns the text sink and is repeatable without attempting to generate the document twice.
        using StringWriter output = new();
        using ResXResourceWriter writer = new(output);
        writer.AddResource("resource", "value");
        if (generate)
        {
            writer.Generate();
        }

        writer.Close();
        writer.Close();

        Assert.Throws<ObjectDisposedException>(() => output.Write("closed"));
        using var reader = ResXResourceReader.FromFileContents(output.ToString());
        IDictionaryEnumerator enumerator = reader.GetEnumerator();
        Assert.True(enumerator.MoveNext());
        Assert.Equal(new DictionaryEntry("resource", "value"), enumerator.Entry);
        Assert.False(enumerator.MoveNext());
    }

    [Fact]
    public void ResXResourceWriter_RoundTrip_File_ReleasesHandles()
    {
        // A generated file can be read and exclusively reopened without waiting for reader disposal.
        using TempFile file = TempFile.Create();
        using (ResXResourceWriter writer = new(file.Path))
        {
            writer.AddResource("resource", "value");
            writer.AddMetadata("metadata", 42);
        }

        using ResXResourceReader reader = new(file.Path);
        IDictionaryEnumerator resources = reader.GetEnumerator();
        Assert.True(resources.MoveNext());
        Assert.Equal(new DictionaryEntry("resource", "value"), resources.Entry);
        Assert.False(resources.MoveNext());
        IDictionaryEnumerator metadata = reader.GetMetadataEnumerator();
        Assert.True(metadata.MoveNext());
        Assert.Equal(new DictionaryEntry("metadata", 42), metadata.Entry);
        Assert.False(metadata.MoveNext());

        using FileStream exclusive = new(file.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.True(exclusive.Length > 0);
    }

    [Fact]
    public void ResXResourceWriter_Generate_FlushFailure_Propagates()
    {
        // A deterministic sink failure must reach the caller instead of reporting a successful save.
        using FailingFlushWriter output = new();
        using ResXResourceWriter writer = new(output);
        writer.AddResource("resource", "value");
        output.FailOnFlush = true;
        try
        {
            Assert.Same(output.Error, Assert.Throws<IOException>(writer.Generate));
        }
        finally
        {
            output.FailOnFlush = false;
        }
    }

    /// <summary>
    ///  Injects a flush failure without depending on file permissions or external storage.
    /// </summary>
    private sealed class FailingFlushWriter : StringWriter
    {
        public bool FailOnFlush { get; set; }

        public IOException Error { get; } = new("Simulated flush failure.");

        public override void Flush()
        {
            if (FailOnFlush)
            {
                throw Error;
            }

            base.Flush();
        }
    }

    [Fact]
    public void ResXResourceWriter_Constructor_FileName_CreatesInstance()
    {
        // Arrange
        string fileName = _resxFileName;

        // Act
        using ResXResourceWriter writer = new(fileName);

        // Assert
        Assert.NotNull(writer);
    }

    [Fact]
    public void ResXResourceWriter_Constructor_FileNameAndTypeNameConverter_CreatesInstance()
    {
        // Arrange
        string fileName = _resxFileName;

        // Act
        using ResXResourceWriter writer = new(fileName, _typeNameConverter);

        // Assert
        Assert.NotNull(writer);
    }

    [Fact]
    public void ResXResourceWriter_Constructor_Stream_CreatesInstance()
    {
        // Arrange
        using MemoryStream stream = new();

        // Act
        using ResXResourceWriter writer = new(stream);

        // Assert
        Assert.NotNull(writer);
    }

    [Fact]
    public void ResXResourceWriter_Constructor_StreamAndTypeNameConverter_CreatesInstance()
    {
        // Arrange
        using MemoryStream stream = new();

        // Act
        using ResXResourceWriter writer = new(stream, _typeNameConverter);

        // Assert
        Assert.NotNull(writer);
    }

    [Fact]
    public void ResXResourceWriter_Constructor_TextWriter_CreatesInstance()
    {
        // Arrange
        using StringWriter stringWriter = new();

        // Act
        using ResXResourceWriter writer = new(stringWriter);

        // Assert
        Assert.NotNull(writer);
    }

    [Fact]
    public void ResXResourceWriter_Constructor_TextWriterAndTypeNameConverter_CreatesInstance()
    {
        // Arrange
        using StringWriter stringWriter = new();

        // Act
        using ResXResourceWriter writer = new(stringWriter, _typeNameConverter);

        // Assert
        Assert.NotNull(writer);
    }

    [Fact]
    public void ResXResourceWriter_AddMetadata_ByteValue_AddsMetadataToResourceFile()
    {
        // Arrange
        using ResXResourceWriter writer = new(_resxFileName);

        // Act
        writer.AddMetadata(_testString1, _testBytes);
        writer.Generate();
        writer.Close();

        // Assert
        using ResXResourceReader reader = new(_resxFileName);
        var metadataEnumerator = reader.GetMetadataEnumerator();
        Assert.True(metadataEnumerator.MoveNext());

        var currentEntry = (DictionaryEntry)metadataEnumerator.Current;
        Assert.Equal(_testString1, currentEntry.Key);
        Assert.Equal(_testBytes, currentEntry.Value);
    }

    [Fact]
    public void ResXResourceWriter_AddMetadata_StringValue_AddsMetadataToResourceFile()
    {
        // Arrange
        using ResXResourceWriter writer = new(_resxFileName);

        // Act
        writer.AddMetadata(_testString1, _testString2);
        writer.Generate();
        writer.Close();

        // Assert
        using ResXResourceReader reader = new(_resxFileName);
        var metadataEnumerator = reader.GetMetadataEnumerator();
        Assert.True(metadataEnumerator.MoveNext());

        var currentEntry = (DictionaryEntry)metadataEnumerator.Current;
        Assert.Equal(_testString1, currentEntry.Key);
        Assert.Equal(_testString2, currentEntry.Value);
    }

    [Fact]
    public void ResXResourceWriter_AddMetadata_ObjectValue_AddsMetadataToResourceFile()
    {
        // Arrange
        using ResXResourceWriter writer = new(_resxFileName);

        // Act
        writer.AddMetadata(_testString1, _testDateTime);
        writer.Generate();
        writer.Close();

        // Assert
        using ResXResourceReader reader = new(_resxFileName);
        var metadataEnumerator = reader.GetMetadataEnumerator();
        Assert.True(metadataEnumerator.MoveNext());

        var currentEntry = (DictionaryEntry)metadataEnumerator.Current;
        Assert.Equal(_testString1, currentEntry.Key);
        Assert.Equal(_testDateTime, currentEntry.Value);
    }

    [Fact]
    public void ResXResourceWriter_AddResource_ByteValue_AddsResourceToResourceFile()
    {
        // Arrange
        using ResXResourceWriter writer = new(_resxFileName);

        // Act
        writer.AddResource(_testString1, _testBytes);
        writer.Generate();
        writer.Close();

        // Assert
        using ResXResourceReader reader = new(_resxFileName);
        var enumerator = reader.GetEnumerator();
        Assert.True(enumerator.MoveNext());

        var currentEntry = (DictionaryEntry)enumerator.Current;
        Assert.Equal(_testString1, currentEntry.Key);
        Assert.Equal(_testBytes, currentEntry.Value);
    }

    [Fact]
    public void ResXResourceWriter_AddResource_StringValue_AddsResourceToResourceFile()
    {
        // Arrange
        using ResXResourceWriter writer = new(_resxFileName);

        // Act
        writer.AddResource(_testString1, _testString2);
        writer.Generate();
        writer.Close();

        // Assert
        using ResXResourceReader reader = new(_resxFileName);
        var enumerator = reader.GetEnumerator();
        Assert.True(enumerator.MoveNext());

        var currentEntry = (DictionaryEntry)enumerator.Current;
        Assert.Equal(_testString1, currentEntry.Key);
        Assert.Equal(_testString2, currentEntry.Value);
    }

    [Fact]
    public void ResXResourceWriter_AddResource_ObjectValue_AddsResourceToResourceFile()
    {
        // Arrange
        using ResXResourceWriter writer = new(_resxFileName);

        // Act
        writer.AddResource(_testString1, _testDateTime);
        writer.Generate();
        writer.Close();

        // Assert
        using ResXResourceReader reader = new(_resxFileName);
        var enumerator = reader.GetEnumerator();
        Assert.True(enumerator.MoveNext());

        var currentEntry = (DictionaryEntry)enumerator.Current;
        Assert.Equal(_testString1, currentEntry.Key);
        Assert.Equal(_testDateTime, currentEntry.Value);
    }

    [Fact]
    public void ResXResourceWriter_AddResource_ResxDataNodeValue_AddsResourceToResourceFile()
    {
        // Arrange
        ResXDataNode dataNode = new(_testString1, _testDateTime);
        using ResXResourceWriter writer = new(_resxFileName);

        // Act
        writer.AddResource(_testString1, dataNode);
        writer.Generate();
        writer.Close();

        // Assert
        using ResXResourceReader reader = new(_resxFileName);
        var enumerator = reader.GetEnumerator();
        Assert.True(enumerator.MoveNext());

        var currentEntry = (DictionaryEntry)enumerator.Current;
        Assert.Equal(_testString1, currentEntry.Key);
        Assert.Equal(_testDateTime, currentEntry.Value);
    }

    [Fact]
    public void ResXResourceWriter_AddAlias_WithNullAssemblyName_ThrowNullException()
    {
        // Arrange
        using ResXResourceWriter writer = new(_resxFileName);

        // Act and Assert
        Assert.Throws<ArgumentNullException>(() =>
        {
            writer.AddAlias(aliasName: "MyAlias", assemblyName: null);
        });
    }
}
