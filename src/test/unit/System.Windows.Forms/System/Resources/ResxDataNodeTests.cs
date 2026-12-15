// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Reflection;
using System.Text;
using System.Windows.Forms.TestUtilities;
using Moq;

namespace System.Resources.Tests;

// NB: doesn't require thread affinity
public class ResxDataNodeTests
{
    [Fact]
    public void ResxDataNode_Reader_DeclaredType_UsesTypeResolutionService()
    {
        // A declared type and comment can be inspected before the value is converted.
        const string declaredType = "Example.Number, Example.Assembly";
        string data = $"""
            <data name="Count" type="{declaredType}">
              <value>42</value>
              <comment>Number of items</comment>
            </data>
            """;
        Mock<ITypeResolutionService> resolver = new(MockBehavior.Strict);
        resolver.Setup(service => service.GetType(declaredType, false)).Returns(typeof(int));
        using ResXResourceReader reader = ResXResourceReader.FromFileContents(ResxHelper.CreateResx(data));
        reader.UseResXDataNodes = true;
        IDictionaryEnumerator entries = reader.GetEnumerator();

        Assert.True(entries.MoveNext());
        Assert.Equal("Count", entries.Key);
        ResXDataNode node = Assert.IsType<ResXDataNode>(entries.Value);
        Assert.Equal("Count", node.Name);
        Assert.Equal("Number of items", node.Comment);
        Assert.Null(node.FileRef);
        Assert.Equal(typeof(int).AssemblyQualifiedName, node.GetValueTypeName(resolver.Object));
        Assert.Equal(42, node.GetValue(resolver.Object));
        resolver.Verify(service => service.GetType(declaredType, false), Times.AtLeastOnce());
        Assert.False(entries.MoveNext());
    }

    [Fact]
    public void ResxDataNode_Reader_AssemblyNames_ResolveDeclaredType()
    {
        // An unqualified declared type is resolved from the supplied assembly names.
        string data = """
            <data name="Color" type="System.Drawing.Color">
              <value>Red</value>
            </data>
            """;
        using ResXResourceReader reader = ResXResourceReader.FromFileContents(ResxHelper.CreateResx(data));
        reader.UseResXDataNodes = true;
        IDictionaryEnumerator entries = reader.GetEnumerator();
        Assert.True(entries.MoveNext());
        ResXDataNode node = Assert.IsType<ResXDataNode>(entries.Value);
        AssemblyName[] assemblies = [typeof(Color).Assembly.GetName()];

        Assert.Equal(typeof(Color).AssemblyQualifiedName, node.GetValueTypeName(assemblies));
        Assert.Equal(Color.Red, node.GetValue(assemblies));
    }

    [Fact]
    public void ResxDataNode_Reader_UnknownType_DefersFailure()
    {
        // Unknown type metadata remains available until the caller requests the value.
        const string declaredType = "Missing.ResourceType, Missing.ResourceAssembly";
        string data = $"""
            <data name="Missing" type="{declaredType}">
              <value>unused</value>
              <comment>Unresolved</comment>
            </data>
            """;
        using ResXResourceReader reader = ResXResourceReader.FromFileContents(ResxHelper.CreateResx(data));
        reader.UseResXDataNodes = true;
        IDictionaryEnumerator entries = reader.GetEnumerator();
        Assert.True(entries.MoveNext());
        ResXDataNode node = Assert.IsType<ResXDataNode>(entries.Value);

        Assert.Equal("Missing", node.Name);
        Assert.Equal("Unresolved", node.Comment);
        Assert.Equal(declaredType, node.GetValueTypeName(typeResolver: null));
        Assert.Throws<TypeLoadException>(() => node.GetValue(typeResolver: null));
    }

    [Fact]
    public void ResxDataNode_Reader_InvalidTypedValue_DefersConversion()
    {
        // A malformed integer does not prevent inspection of its declared metadata.
        string data = """
            <data name="BadNumber" type="System.Int32">
              <value>not a number</value>
            </data>
            """;
        using ResXResourceReader reader = ResXResourceReader.FromFileContents(ResxHelper.CreateResx(data));
        reader.UseResXDataNodes = true;
        IDictionaryEnumerator entries = reader.GetEnumerator();
        Assert.True(entries.MoveNext());
        ResXDataNode node = Assert.IsType<ResXDataNode>(entries.Value);

        Assert.Equal("BadNumber", node.Name);
        Assert.Equal(typeof(int).AssemblyQualifiedName, node.GetValueTypeName(typeResolver: null));
        Assert.Throws<ArgumentException>(() => node.GetValue(typeResolver: null));
    }

    [Fact]
    public void ResxDataNode_Reader_MetadataEntry_DefersConversion()
    {
        // A metadata entry with an invalid value is returned as an inspectable node.
        string data = """
            <metadata name="BadMetadata" type="System.Int32">
              <value>not a number</value>
              <comment>Metadata comment</comment>
            </metadata>
            """;
        using ResXResourceReader reader = ResXResourceReader.FromFileContents(ResxHelper.CreateResx(data));
        reader.UseResXDataNodes = true;
        IDictionaryEnumerator entries = reader.GetEnumerator();
        Assert.True(entries.MoveNext());
        ResXDataNode node = Assert.IsType<ResXDataNode>(entries.Value);

        Assert.Equal("BadMetadata", node.Name);
        Assert.Equal("Metadata comment", node.Comment);
        Assert.Equal(typeof(int).AssemblyQualifiedName, node.GetValueTypeName(typeResolver: null));
        Assert.Throws<ArgumentException>(() => node.GetValue(typeResolver: null));
        Assert.False(entries.MoveNext());
    }

    [Fact]
    public void ResxDataNode_Reader_RelativeFileReference_UsesBasePath()
    {
        // The reference is inspectable while absent and resolves relative to BasePath when read.
        using TempFile file = TempFile.Create();
        string basePath = Path.GetDirectoryName(file.Path)!;
        string fileName = Path.GetFileName(file.Path);
        string data = $"""
            <data name="File" type="System.Resources.ResXFileRef, System.Windows.Forms">
              <value>{fileName};System.String;utf-8</value>
              <comment>External text</comment>
            </data>
            """;
        using ResXResourceReader reader = ResXResourceReader.FromFileContents(ResxHelper.CreateResx(data));
        reader.BasePath = basePath;
        reader.UseResXDataNodes = true;
        IDictionaryEnumerator entries = reader.GetEnumerator();
        Assert.True(entries.MoveNext());
        ResXDataNode node = Assert.IsType<ResXDataNode>(entries.Value);
        ResXFileRef fileRef = Assert.IsType<ResXFileRef>(node.FileRef);

        Assert.Equal("File", node.Name);
        Assert.Equal("External text", node.Comment);
        Assert.Equal(file.Path, fileRef.FileName);
        Assert.Equal("System.String", fileRef.TypeName);
        Assert.Equal(Encoding.UTF8.WebName, fileRef.TextFileEncoding!.WebName);
        Assert.Equal(typeof(string).AssemblyQualifiedName, node.GetValueTypeName(typeResolver: null));
        Assert.Throws<FileNotFoundException>(() => node.GetValue(typeResolver: null));

        File.WriteAllText(file.Path, "external text", Encoding.UTF8);
        Assert.Equal("external text", node.GetValue(typeResolver: null));

        using ResXResourceReader relativeReader = ResXResourceReader.FromFileContents(ResxHelper.CreateResx(data));
        relativeReader.UseResXDataNodes = true;
        IDictionaryEnumerator relativeEntries = relativeReader.GetEnumerator();
        Assert.True(relativeEntries.MoveNext());
        ResXDataNode relativeNode = Assert.IsType<ResXDataNode>(relativeEntries.Value);
        Assert.Equal(fileName, Assert.IsType<ResXFileRef>(relativeNode.FileRef).FileName);
    }

    [Fact]
    public void ResxDataNode_Reader_BinaryValue_FormatterDisabled_DefersFailure()
    {
        // The existing serialized resource can be inspected without enabling unsafe deserialization.
        using BinaryFormatterScope formatterScope = new(enable: false);
        using ResXResourceReader reader = new(Path.Join(AppContext.BaseDirectory, @"Resources\AxHosts.resx"));
        reader.UseResXDataNodes = true;
        IDictionaryEnumerator entries = reader.GetEnumerator();

        Assert.True(entries.MoveNext());
        ResXDataNode node = Assert.IsType<ResXDataNode>(entries.Value);
        Assert.Equal("axWindowsMediaPlayer1.OcxState", node.Name);
        Assert.Equal(typeof(object).AssemblyQualifiedName, node.GetValueTypeName(typeResolver: null));
        Assert.Throws<NotSupportedException>(() => node.GetValue(typeResolver: null));
        Assert.False(entries.MoveNext());
    }

    [Fact]
    public void ResxDataNode_ResXFileRefConstructor()
    {
        string nodeName = "Node";
        ResXFileRef fileRef = new(string.Empty, string.Empty);
        ResXDataNode dataNode = new(nodeName, fileRef);

        Assert.Equal(nodeName, dataNode.Name);
        Assert.Same(fileRef, dataNode.FileRef);
    }

    [Fact]
    public void ResxDataNode_GetValue_ByteArray_FromDataNodeInfo_Framework()
    {
        using Bitmap bitmap = new(10, 10);
        var converter = TypeDescriptor.GetConverter(bitmap);
        ResXDataNode temp = new("test", converter.ConvertTo(bitmap, typeof(byte[])));
        var dataNodeInfo = temp.GetDataNodeInfo();
        ResXDataNode dataNode = new(dataNodeInfo, basePath: null);

        object? bitmapBytes = dataNode.GetValue(typeResolver: null);
        Bitmap result = Assert.IsType<Bitmap>(converter.ConvertFrom(bitmapBytes!));
        Assert.Equal(bitmap.Size, result.Size);
    }

    [Fact]
    public void ResxDataNode_GetValue_ByteArray_FromDataNodeInfo_Core()
    {
        using Bitmap bitmap = new(10, 10);
        var converter = TypeDescriptor.GetConverter(bitmap);
        ResXDataNode temp = new("test", converter.ConvertTo(bitmap, typeof(byte[])));
        var dataNodeInfo = temp.GetDataNodeInfo();
        dataNodeInfo.TypeName = "System.Byte[], mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089";
        ResXDataNode dataNode = new(dataNodeInfo, basePath: null);

        object? bitmapBytes = dataNode.GetValue(typeResolver: null);
        var result = Assert.IsType<Bitmap>(converter.ConvertFrom(bitmapBytes!));
        Assert.Equal(bitmap.Size, result.Size);
    }

    [Fact]
    public void ResxDataNode_GetValue_Null_FromDataNodeInfo()
    {
        ResXDataNode temp = new("test", value: null);
        var dataNodeInfo = temp.GetDataNodeInfo();
        ResXDataNode dataNode = new(dataNodeInfo, basePath: null);

        object? valueNull = dataNode.GetValue(typeResolver: null);
        Assert.Null(valueNull);
    }

    [Fact]
    public void ResxDataNode_GetValue_String_FromDataNodeInfo()
    {
        ResXDataNode temp = new("testName", "test");
        var dataNodeInfo = temp.GetDataNodeInfo();
        ResXDataNode dataNode = new(dataNodeInfo, basePath: null);

        object? valueString = dataNode.GetValue(typeResolver: null);
        Assert.Equal("test", valueString);
    }

    [Theory]
    [MemberData(nameof(RoundTrip_BinaryFormatted_TestData))]
    public void ResxDataNode_RoundTrip_BinaryFormatted(object? value)
    {
        using BinaryFormatterScope formatterScope = new(enable: false);
        ResXDataNode dataNode = new("Test", value);
        DataNodeInfo nodeInfo = dataNode.GetDataNodeInfo();

        ResXDataNode deserializedDataNode = new(nodeInfo, basePath: null);
        Assert.Equal(value, deserializedDataNode.GetValue(typeResolver: null));
    }

    public static TheoryData<object?> RoundTrip_BinaryFormatted_TestData =>
    [
        new RectangleF(10.0f, 20.0f, 30.0f, 40.0f),
        new PointF(1.0f, 2.0f),
        new List<string> { "Jack", "Queen", "King" },
        new List<int> { 4, 3, 2, 1 },
        new Hashtable(),
        new Hashtable()
        {
            { "This", "That" }
        },
        new Hashtable()
        {
            { "Meaning", 42 }
        },
        new Hashtable()
        {
            { 42, 42 }
        },
        new Hashtable()
        {
            { 42, 42 },
            { 43, 42 }
        },
        new Hashtable()
        {
            { "Hastings", new DateTime(1066, 10, 14) }
        },
        new Hashtable()
        {
            { "Decimal", decimal.MaxValue }
        },
        new Hashtable()
        {
            { "This", "That" },
            { "TheOther", "This" },
            { "That", "This" }
        },
        new Hashtable()
        {
            { "Yowza", null },
            { "Youza", "Anakin" },
            { "Meeza", "Binks" }
        },
        new Hashtable()
        {
            { decimal.MinValue, decimal.MaxValue },
            { float.MinValue, float.MaxValue },
            { DateTime.MinValue, DateTime.MaxValue },
            { TimeSpan.MinValue, TimeSpan.MaxValue }
        },
    ];
}
