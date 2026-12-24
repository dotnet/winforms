// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Tests;

public class MetaHeaderTests
{
    [Fact]
    public void Ctor_Default()
    {
        MetaHeader mh = new();
        Assert.Equal(0, mh.HeaderSize);
        Assert.Equal(0, mh.MaxRecord);
        Assert.Equal(0, mh.NoObjects);
        Assert.Equal(0, mh.NoParameters);
        Assert.Equal(0, mh.Size);
        Assert.Equal(0, mh.Type);
        Assert.Equal(0, mh.Version);
    }

    [Theory]
    [InlineData(short.MaxValue)]
    [InlineData(0)]
    [InlineData(short.MinValue)]
    public void ShortProperties_SetValues_ReturnsExpected(short value)
    {
        MetaHeader mh = new()
        {
            HeaderSize = value,
            NoObjects = value,
            NoParameters = value,
            Type = value,
            Version = value
        };

        Assert.Equal(value, mh.HeaderSize);
        Assert.Equal(value, mh.NoObjects);
        Assert.Equal(value, mh.NoParameters);
        Assert.Equal(value, mh.Type);
        Assert.Equal(value, mh.Version);
    }

    [Theory]
    [InlineData(int.MaxValue)]
    [InlineData(0)]
    [InlineData(int.MinValue)]
    public void IntProperties_SetValues_ReturnsExpected(int value)
    {
        MetaHeader mh = new()
        {
            Size = value,
            MaxRecord = value
        };
        Assert.Equal(value, mh.Size);
        Assert.Equal(value, mh.MaxRecord);
    }

    [Fact]
    public void Properties_SetDistinctRawValues_RoundTripIndependently()
    {
        // Distinct values expose aliased fields. These are raw DTO values, not a WMF sent to the native parser.
        MetaHeader header = new()
        {
            Type = -123,
            HeaderSize = 321,
            Version = short.MinValue,
            Size = 0x12345678,
            NoObjects = short.MaxValue,
            MaxRecord = -0x23456789,
            NoParameters = -456
        };

        var expected = (
            Type: (short)-123,
            HeaderSize: (short)321,
            Version: short.MinValue,
            Size: 0x12345678,
            NoObjects: short.MaxValue,
            MaxRecord: -0x23456789,
            NoParameters: (short)-456);
        Assert.Equal(expected, GetFields(header));

        // Check each write before a later setter can hide an unintended change.
        header.Type = expected.Type = 123;
        Assert.Equal(expected, GetFields(header));
        header.HeaderSize = expected.HeaderSize = -321;
        Assert.Equal(expected, GetFields(header));
        header.Version = expected.Version = short.MaxValue - 1;
        Assert.Equal(expected, GetFields(header));
        header.Size = expected.Size = -0x12345678;
        Assert.Equal(expected, GetFields(header));
        header.NoObjects = expected.NoObjects = short.MinValue + 1;
        Assert.Equal(expected, GetFields(header));
        header.MaxRecord = expected.MaxRecord = 0x23456789;
        Assert.Equal(expected, GetFields(header));
        header.NoParameters = expected.NoParameters = 456;
        Assert.Equal(expected, GetFields(header));
    }

    [Fact]
    public void WmfHeader_ProjectedFromMetafile_ReturnsIndependentSnapshots()
    {
        // Read the same classic header through each entry point and edit one snapshot without changing the others.
        string path = Helpers.GetTestBitmapPath("telescope_01.wmf");
        using FileStream stream = File.OpenRead(path);
        using Metafile metafile = new(path);
        MetafileHeader metafileHeader = metafile.GetMetafileHeader();
        MetaHeader snapshot = metafileHeader.WmfHeader;
        MetaHeader sibling = metafileHeader.WmfHeader;
        MetaHeader fromFile = Metafile.GetMetafileHeader(path).WmfHeader;
        MetaHeader fromStream = Metafile.GetMetafileHeader(stream).WmfHeader;
        var original = GetFields(snapshot);

        Assert.Equal(original, GetFields(sibling));
        Assert.Equal(original, GetFields(fromFile));
        Assert.Equal(original, GetFields(fromStream));

        snapshot.Type = -1;
        snapshot.HeaderSize = -2;
        snapshot.Version = -3;
        snapshot.Size = -4;
        snapshot.NoObjects = -5;
        snapshot.MaxRecord = -6;
        snapshot.NoParameters = -7;

        Assert.Equal(((short)-1, (short)-2, (short)-3, -4, (short)-5, -6, (short)-7), GetFields(snapshot));
        Assert.Equal(original, GetFields(sibling));
        Assert.Equal(original, GetFields(fromFile));
        Assert.Equal(original, GetFields(fromStream));
        Assert.Equal(original, GetFields(metafileHeader.WmfHeader));
        Assert.Equal(original, GetFields(metafile.GetMetafileHeader().WmfHeader));
    }

    private static (short Type, short HeaderSize, short Version, int Size, short NoObjects, int MaxRecord, short NoParameters)
        GetFields(MetaHeader header)
        => (header.Type, header.HeaderSize, header.Version, header.Size, header.NoObjects, header.MaxRecord, header.NoParameters);
}
