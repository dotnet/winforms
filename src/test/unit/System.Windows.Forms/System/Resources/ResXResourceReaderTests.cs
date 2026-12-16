// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Collections;
using System.Text;
using System.Windows.Forms.TestUtilities;
using System.Xml;
using System.Xml.Linq;

namespace System.Resources.Tests;

public class ResXResourceReaderTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResXResourceReader_Enumerator_StateAndReset(bool metadata)
    {
        // Each enumerator follows IDictionaryEnumerator state rules and can restart independently.
        string element = metadata ? "metadata" : "data";
        using var reader = ResXResourceReader.FromFileContents(ResxHelper.CreateResx(
            $"<{element} name=\"key\"><value>value</value></{element}>"));
        IDictionaryEnumerator enumerator = metadata
            ? reader.GetMetadataEnumerator()
            : Assert.IsAssignableFrom<IDictionaryEnumerator>(((IEnumerable)reader).GetEnumerator());

        Assert.Throws<InvalidOperationException>(() => enumerator.Entry);
        Assert.Throws<InvalidOperationException>(() => enumerator.Key);
        Assert.Throws<InvalidOperationException>(() => enumerator.Value);
        Assert.Throws<InvalidOperationException>(() => enumerator.Current);
        Assert.True(enumerator.MoveNext());
        DictionaryEntry expected = new("key", "value");
        Assert.Equal(expected, enumerator.Entry);
        Assert.Equal(expected, enumerator.Current);
        Assert.Equal(expected.Key, enumerator.Key);
        Assert.Equal(expected.Value, enumerator.Value);
        Assert.False(enumerator.MoveNext());
        Assert.Throws<InvalidOperationException>(() => enumerator.Entry);
        Assert.Throws<InvalidOperationException>(() => enumerator.Key);
        Assert.Throws<InvalidOperationException>(() => enumerator.Value);
        Assert.Throws<InvalidOperationException>(() => enumerator.Current);

        enumerator.Reset();
        Assert.Throws<InvalidOperationException>(() => enumerator.Entry);
        Assert.True(enumerator.MoveNext());
        Assert.Equal(expected, enumerator.Entry);
        IDictionaryEnumerator second = metadata ? reader.GetMetadataEnumerator() : reader.GetEnumerator();
        Assert.True(second.MoveNext());
        Assert.Equal(expected, second.Entry);
        Assert.False(enumerator.MoveNext());
        Assert.Equal(expected, second.Entry);
        Assert.False(second.MoveNext());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResXResourceReader_Dispose_LeavesSuppliedStreamOpen(bool enumerate)
    {
        // Caller-owned streams stay usable whether or not lazy parsing has started.
        byte[] content = Encoding.UTF8.GetBytes(ResxHelper.CreateResx());
        using MemoryStream stream = new(content);
        using (ResXResourceReader reader = new(stream))
        {
            if (enumerate)
            {
                Assert.False(reader.GetEnumerator().MoveNext());
                Assert.True(stream.CanRead);
            }
        }

        Assert.True(stream.CanRead);
        stream.Position = 0;
        Assert.Equal(content[0], stream.ReadByte());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResXResourceReader_Close_ClosesSuppliedTextReader(bool enumerate)
    {
        // Unlike streams, supplied text readers are owned and closed even without enumeration.
        using StringReader input = new(ResxHelper.CreateResx());
        using ResXResourceReader reader = new(input);
        if (enumerate)
        {
            Assert.False(reader.GetEnumerator().MoveNext());
            Assert.Equal(-1, input.Peek());
        }

        reader.Close();
        reader.Close();

        Assert.Throws<ObjectDisposedException>(() => input.Peek());
    }

    [Theory]
    [InlineData("<root><data name=\"key\"><value>text</data></root>", false)]
    [InlineData("<root><data name=\"key\"><value>text</data></root>", true)]
    [InlineData("<root><data name=\"first\"><value>ok</value></data><data name=\"last\"><value>", false)]
    [InlineData("<root><data name=\"first\"><value>ok</value></data><data name=\"last\"><value>", true)]
    public void ResXResourceReader_Enumerate_MalformedXml_Throws(string xml, bool metadata)
    {
        // Both entry points reject truncated or mismatched XML rather than returning partial resources.
        using var reader = ResXResourceReader.FromFileContents(xml);

        ArgumentException exception = Assert.Throws<ArgumentException>(() =>
            metadata ? reader.GetMetadataEnumerator() : reader.GetEnumerator());

        XmlException xmlException = Assert.IsType<XmlException>(exception.InnerException);
        Assert.True(xmlException.LineNumber > 0);
        Assert.True(xmlException.LinePosition > 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResXResourceReader_Enumerate_MissingName_UsesEmptyKey(bool metadata)
    {
        // A missing name is accepted as an empty key in the selected table.
        string element = metadata ? "metadata" : "data";
        using var reader = ResXResourceReader.FromFileContents(ResxHelper.CreateResx(
            $"<{element}><value>value</value></{element}>"));

        IDictionaryEnumerator enumerator = metadata ? reader.GetMetadataEnumerator() : reader.GetEnumerator();

        Assert.True(enumerator.MoveNext());
        Assert.Equal(new DictionaryEntry(string.Empty, "value"), enumerator.Entry);
        Assert.False(enumerator.MoveNext());
        Assert.False((metadata ? reader.GetEnumerator() : reader.GetMetadataEnumerator()).MoveNext());
    }

    [Theory]
    [InlineData("reader")]
    [InlineData("writer")]
    public void ResXResourceReader_Enumerate_MissingTypeHeader_ThrowsAndReleasesFile(string header)
    {
        // Missing document type headers fail validation without retaining an open file handle.
        XDocument document = XDocument.Parse(ResxHelper.CreateResx());
        document.Root.Elements("resheader").Single(element => (string)element.Attribute("name") == header).Remove();
        using TempFile file = TempFile.Create(document.ToString());
        using ResXResourceReader reader = new(file.Path);

        ArgumentException exception = Assert.Throws<ArgumentException>(reader.GetEnumerator);

        Assert.Null(exception.InnerException);
        using FileStream exclusive = new(file.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.True(exclusive.Length > 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResXResourceReader_Enumerate_ReadFailure_Throws(bool metadata)
    {
        // Failure while initializing the XML reader propagates unchanged through either entry point.
        using FailingTextReader input = new();
        using ResXResourceReader reader = new(input);

        Assert.Same(input.Error, Assert.Throws<IOException>(() =>
            metadata ? reader.GetMetadataEnumerator() : reader.GetEnumerator()));
    }

    /// <summary>
    ///  Injects an input failure without accessing the filesystem.
    /// </summary>
    private sealed class FailingTextReader : TextReader
    {
        public IOException Error { get; } = new("Simulated read failure.");

        public override int Read(char[] buffer, int index, int count) => throw Error;
    }

    [Fact]
    public void ResXResourceReader_Deserialize_AxHost_FormatterEnabled_Throws()
    {
        using BinaryFormatterScope formatterScope = new(enable: true);

        string resxPath = Path.GetFullPath(@".\Resources\AxHosts.resx");
        using MemoryStream resourceStream = new();

        // ResourceWriter Dispose calls Generate method which will throw.
        Assert.Throws<PlatformNotSupportedException>(() =>
        {
            using ResourceWriter resourceWriter = new(resourceStream);
            using ResXResourceReader resxReader = new(resxPath);
            var enumerator = resxReader.GetEnumerator();

            Assert.True(enumerator.MoveNext());
            string key = enumerator.Key.ToString();
            object value = enumerator.Value;
            Assert.Equal("axWindowsMediaPlayer1.OcxState", key);
            Assert.Equal(typeof(AxHost.State), value.GetType());
            Assert.False(enumerator.MoveNext());

            resourceWriter.AddResource(key, value);

            // ResourceWriter no longer supports BinaryFormatter in core.
            Assert.Throws<PlatformNotSupportedException>(resourceWriter.Generate);
        });
    }

    [Fact]
    public void ResXResourceReader_Deserialize_AxHost_FormatterDisabled_Throws()
    {
        using BinaryFormatterScope formatterScope = new(enable: false);

        string resxPath = Path.GetFullPath(@".\Resources\AxHosts.resx");
        using MemoryStream resourceStream = new();

        using ResXResourceReader resxReader = new(resxPath);
        Assert.Throws<ArgumentException>(resxReader.GetEnumerator);
    }

    [Fact]
    public void ResXResourceReader_Constructor_FileName()
    {
        // Create a temp file and write the resx to it.
        using TempFile tempFile = TempFile.Create(ResxHelper.CreateResx());
        using ResXResourceReader resXReader = new(tempFile.Path);
        IDictionaryEnumerator enumerator = resXReader.GetEnumerator();
        Assert.NotNull(enumerator);
    }

    [Fact]
    public void ResXResourceReader_Constructor_TextReader()
    {
        using TextReader textReader = new StringReader(ResxHelper.CreateResx());
        using ResXResourceReader resXReader = new(textReader);
        IDictionaryEnumerator enumerator = resXReader.GetEnumerator();
        Assert.NotNull(enumerator);
    }

    [Fact]
    public void ResXResourceReader_Constructor_Stream()
    {
        byte[] resxBytes = Encoding.UTF8.GetBytes(ResxHelper.CreateResx());
        using Stream resxStream = new MemoryStream(resxBytes);
        using ResXResourceReader resXReader = new(resxStream);
        IDictionaryEnumerator enumerator = resXReader.GetEnumerator();
        Assert.NotNull(enumerator);
    }

    [Fact]
    public void ResXResourceReader_FromFileContents()
    {
        using var resXReader = ResXResourceReader.FromFileContents(ResxHelper.CreateResx());
        IDictionaryEnumerator enumerator = resXReader.GetEnumerator();
        Assert.NotNull(enumerator);
    }

    [Fact]
    public void ResXResourceReader_GetEnumerator_String()
    {
        // Arrange
        string keyName1 = "TestString";
        string keyName2 = "TestString2";
        string testValue1 = "TestValue1";
        string testValue2 = "TestValue2";

        IDictionary expectedData = new Hashtable { { keyName1, testValue1 }, { keyName2, testValue2 } };
        string data = $"""
            <data name="{keyName1}" xml:space="preserve">
              <value>{testValue1}</value>
            </data>
            <data name="{keyName2}" xml:space="preserve">
              <value>{testValue2}</value>
            </data>
            """;

        // Act
        using var resXReader = ResXResourceReader.FromFileContents(ResxHelper.CreateResx(data));
        IDictionary actualData = new Hashtable();
        IDictionaryEnumerator enumerator = resXReader.GetEnumerator();

        while (enumerator.MoveNext())
        {
            actualData.Add(enumerator.Key, enumerator.Value);
        }

        // Assert
        Assert.Equal(expectedData, actualData);
    }

    [Fact]
    public void ResXResourceReader_GetEnumerator_Int()
    {
        // Arrange
        string keyName = "TestNumber";
        int testValue = 42;

        IDictionary expectedData = new Hashtable { { keyName, testValue } };
        string data = $"""
            <data name="{keyName}" type="System.Int32">
              <value>{testValue}</value>
            </data>
            """;

        // Act
        using var resXReader = ResXResourceReader.FromFileContents(ResxHelper.CreateResx(data));
        IDictionary actualData = new Hashtable();
        IDictionaryEnumerator enumerator = resXReader.GetEnumerator();
        while (enumerator.MoveNext())
        {
            actualData.Add(enumerator.Key, enumerator.Value);
        }

        // Assert
        Assert.Equal(expectedData, actualData);
    }

    [Fact]
    public void GetMetadataEnumerator_ReturnsMetadataNodes()
    {
        // Arrange
        string metadataName = "TestMetadata";
        string sampleMetadataValue = "Sample metadata";

        IDictionary expectedMetadata = new Hashtable { { metadataName, sampleMetadataValue } };
        string metadata = $"""
            <metadata name="{metadataName}" type="System.String">
              <value>{sampleMetadataValue}</value>
            </metadata>
            """;

        // Act
        using ResXResourceReader resXReader = ResXResourceReader.FromFileContents(ResxHelper.CreateResx(metadata));
        IDictionary actualMetadata = new Hashtable();
        IDictionaryEnumerator metadataEnumerator = resXReader.GetMetadataEnumerator();
        while (metadataEnumerator.MoveNext())
        {
            actualMetadata.Add(metadataEnumerator.Key, metadataEnumerator.Value);
        }

        // Assert
        Assert.Equal(expectedMetadata, actualMetadata);
    }

    [Fact]
    public void ResXResourceReader_GetEnumerator_UnknownType_ThowsException()
    {
        // Arrange
        string unknownType = "System.XYZ";
        string data = $"""
            <data name="UnknownType" type="{unknownType}">
              <value>UnknownValueType</value>
            </data>
            """;

        // Act
        using var resXReader = ResXResourceReader.FromFileContents(ResxHelper.CreateResx(data));

        // Assert
        ArgumentException exception = Assert.Throws<ArgumentException>(() => { IDictionaryEnumerator enumerator = resXReader.GetEnumerator(); });
        Assert.Contains($"ResX file Type {unknownType} in the data", exception.Message);
    }

    [Fact]
    public void ResXResourceReader_GetEnumerator_InvalidValue_ThowsException()
    {
        // Arrange
        string keyName = "TestKey";
        string testValue = "FortyTwo";

        IDictionary expectedData = new Hashtable { { keyName, testValue } };
        string data = $"""
            <data name="{keyName}" type="System.Int32">
              <value>{testValue}</value>
            </data>
            """;

        // Act
        using var resXReader = ResXResourceReader.FromFileContents(ResxHelper.CreateResx(data));

        // Assert
        ArgumentException exception = Assert.Throws<ArgumentException>(() =>
        {
            IDictionaryEnumerator enumerator = resXReader.GetEnumerator();
        });
        Assert.Contains($"ResX file {testValue} is not a valid value for Int32", exception.Message);
    }
}
