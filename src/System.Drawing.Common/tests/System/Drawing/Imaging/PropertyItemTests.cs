// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using NativePropertyItem = Windows.Win32.Graphics.GdiPlus.PropertyItem;

namespace System.Drawing.Imaging.Tests;

public class PropertyItemTests
{
    private const int PropertyTagLuminanceTable = 0x5090;
    private const int PropertyTagChrominanceTable = 0x5091;
    private const int PropertyTagImageDescription = 0x010E;
    private const int PropertyTagSoftwareUsed = 0x0131;
    private const int PropertyTagExifUserComment = 0x9286;
    private const int PropertyTagCustom = 0x7FFF;
    private const short PropertyTagTypeASCII = 2;
    private const short PropertyTagTypeShort = 3;
    private const short PropertyTagTypeUndefined = 7;

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    [InlineData(-1)]
    public void Id_Set_GetReturnsExpected(int value)
    {
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));
        PropertyItem item = bitmap.GetPropertyItem(PropertyTagLuminanceTable);
        item.Id = value;
        Assert.Equal(value, item.Id);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    [InlineData(-1)]
    public void Len_Set_GetReturnsExpected(int value)
    {
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));
        PropertyItem item = bitmap.GetPropertyItem(PropertyTagLuminanceTable);
        item.Len = value;
        Assert.Equal(value, item.Len);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    [InlineData(-1)]
    public void Type_Set_GetReturnsExpected(short value)
    {
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));
        PropertyItem item = bitmap.GetPropertyItem(PropertyTagLuminanceTable);
        item.Type = value;
        Assert.Equal(value, item.Type);
    }

    public static IEnumerable<TheoryDataRow<byte[]?>> Value_Set_TestData()
    {
        yield return new(null);
        yield return new(Array.Empty<byte>());
        yield return new(new byte[] { 1, 2, 3 });
    }

    [Theory]
    [MemberData(nameof(Value_Set_TestData))]
    public void Value_Set_GetReturnsExpected(byte[]? value)
    {
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));
        PropertyItem item = bitmap.GetPropertyItem(PropertyTagLuminanceTable);
        item.Value = value;
        Assert.Same(value, item.Value);
    }

    public static IEnumerable<TheoryDataRow<int, int, object, byte[]>> Properties_TestData()
    {
        yield return new(int.MaxValue, int.MaxValue, short.MaxValue, new byte[1] { 0 });
        yield return new(int.MinValue, int.MinValue, short.MinValue, new byte[2] { 1, 1 });
        yield return new(0, 0, 0, Array.Empty<byte>());
    }

    [Theory]
    [MemberData(nameof(Properties_TestData))]
    public void Properties_SetValues_ReturnsExpected(int id, int len,
#pragma warning disable xUnit1039 // Preserve boxed short and integer rows; xUnit converts the integer to short.
        short type,
#pragma warning restore xUnit1039
        byte[] value)
    {
        using Bitmap image = new(Helpers.GetTestBitmapPath("16x16_nonindexed_24bit.png"));
        using Image clone = (Image)image.Clone();

        PropertyItem[] propItems = clone.PropertyItems;
        PropertyItem propItem = propItems[0];
        Assert.Equal(771, propItem.Id);
        Assert.Equal(1, propItem.Len);
        Assert.Equal(1, propItem.Type);
        Assert.Equal(new byte[1] { 0 }, propItem.Value);

        propItem.Id = id;
        propItem.Len = len;
        propItem.Type = type;
        propItem.Value = value;

        Assert.Equal(id, propItem.Id);
        Assert.Equal(len, propItem.Len);
        Assert.Equal(type, propItem.Type);
        Assert.Equal(value, propItem.Value);
    }

    [Fact]
    public void Ctor_Default_StartsEmptyAndRoundTripsValues()
    {
        // A new metadata entry has no id, length, type or value until the caller fills it in, and each
        // field keeps exactly what was assigned, including a value buffer whose size differs from Len.
        PropertyItem item = new();

        Assert.Equal(0, item.Id);
        Assert.Equal(0, item.Len);
        Assert.Equal(0, item.Type);
        Assert.Null(item.Value);

        byte[] value = [1, 2, 3];
        item.Id = PropertyTagImageDescription;
        item.Len = 8;
        item.Type = PropertyTagTypeASCII;
        item.Value = value;

        Assert.Equal(PropertyTagImageDescription, item.Id);
        Assert.Equal(8, item.Len);
        Assert.Equal(PropertyTagTypeASCII, item.Type);
        Assert.Same(value, item.Value);

        item.Value = null;
        Assert.Null(item.Value);
        Assert.Equal(8, item.Len);
    }

    [Fact]
    public unsafe void FromNative_Null_ThrowsArgumentNullException()
    {
        // Converting a missing native metadata record is rejected instead of producing an empty entry.
        AssertExtensions.Throws<ArgumentNullException>("native", () => PropertyItem.FromNative(null));
    }

    public static IEnumerable<TheoryDataRow<uint, ushort, byte[], int, short>> FromNative_TestData()
    {
        yield return new(PropertyTagImageDescription, (ushort)PropertyTagTypeASCII, [(byte)'h', (byte)'i', 0], PropertyTagImageDescription, PropertyTagTypeASCII);
        yield return new(uint.MaxValue, ushort.MaxValue, [0xFF], -1, -1);
        yield return new(0x8000_0000, 0x8000, [], int.MinValue, short.MinValue);
    }

    [Theory]
    [MemberData(nameof(FromNative_TestData))]
    public unsafe void FromNative_CopiesFieldsAndValue(uint nativeId, ushort nativeType, byte[] nativeValue, int expectedId, short expectedType)
    {
        // A metadata record read from GDI+ keeps its id and type bit patterns (reinterpreted as signed
        // values), takes Len from the native length, and owns a copy of exactly that many value bytes,
        // so later changes to the native buffer don't leak into the managed entry.
        byte[] buffer = [.. nativeValue, 0xAA];
        PropertyItem item;
        fixed (byte* pValue = buffer)
        {
            NativePropertyItem native = new()
            {
                id = nativeId,
                length = (uint)nativeValue.Length,
                type = nativeType,
                value = pValue
            };

            item = PropertyItem.FromNative(&native);
        }

        buffer.AsSpan().Fill(0x55);

        Assert.Equal(expectedId, item.Id);
        Assert.Equal(nativeValue.Length, item.Len);
        Assert.Equal(expectedType, item.Type);
        Assert.NotNull(item.Value);
        Assert.Equal(nativeValue, item.Value);
    }

    [Theory]
    [InlineData((short)0, 1)]
    [InlineData((short)99, 2)]
    [InlineData((short)-1, 4)]
    [InlineData((short)5, 3)]
    public void SetPropertyItem_NonStandardTypeOrLength_InMemoryImageStoresEntryVerbatim(short type, int len)
    {
        // An in-memory image doesn't validate metadata: unknown tag types, and a length that doesn't fit
        // the declared type (RATIONAL needs 8 bytes per value), are stored and read back unchanged. Only
        // encoders decide which entries are meaningful.
        using Bitmap bitmap = new(4, 4);
        byte[] value = [.. Enumerable.Range(1, len).Select(i => (byte)i)];
        PropertyItem item = new() { Id = PropertyTagCustom, Type = type, Len = len, Value = value };

        bitmap.SetPropertyItem(item);

        PropertyItem stored = bitmap.GetPropertyItem(PropertyTagCustom)!;
        Assert.Equal(PropertyTagCustom, stored.Id);
        Assert.Equal(type, stored.Type);
        Assert.Equal(len, stored.Len);
        Assert.Equal(value, stored.Value);
    }

    public static IEnumerable<TheoryDataRow<string, int[]>> Save_CustomEntries_TestData()
    {
        yield return new(nameof(ImageFormat.Jpeg), [PropertyTagImageDescription, PropertyTagSoftwareUsed, PropertyTagExifUserComment, PropertyTagCustom]);
        yield return new(nameof(ImageFormat.Tiff), [PropertyTagImageDescription, PropertyTagSoftwareUsed, PropertyTagExifUserComment, PropertyTagCustom]);
        yield return new(nameof(ImageFormat.Png), [PropertyTagImageDescription, PropertyTagSoftwareUsed]);
        yield return new(nameof(ImageFormat.Gif), []);
        yield return new(nameof(ImageFormat.Bmp), []);
    }

    [Theory]
    [MemberData(nameof(Save_CustomEntries_TestData))]
    public void Save_CustomEntries_EncoderDeterminesPersistedEntries(string formatName, int[] expectedPersistedIds)
    {
        // Saving an image hands its metadata to the encoder, which decides what the file format can hold.
        // JPEG and TIFF keep text, UNDEFINED and unknown SHORT entries; PNG keeps only its text entries;
        // GIF and BMP keep none. Entries that survive come back with identical type, length and bytes.
        PropertyItem[] custom =
        [
            new() { Id = PropertyTagImageDescription, Type = PropertyTagTypeASCII, Len = 3, Value = [(byte)'h', (byte)'i', 0] },
            new() { Id = PropertyTagSoftwareUsed, Type = PropertyTagTypeASCII, Len = 3, Value = [(byte)'a', (byte)'b', 0] },
            new() { Id = PropertyTagExifUserComment, Type = PropertyTagTypeUndefined, Len = 4, Value = [1, 2, 3, 4] },
            new() { Id = PropertyTagCustom, Type = PropertyTagTypeShort, Len = 2, Value = [5, 6] }
        ];

        using Bitmap bitmap = new(4, 4);
        foreach (PropertyItem item in custom)
        {
            bitmap.SetPropertyItem(item);
        }

        ImageFormat format = (ImageFormat)typeof(ImageFormat).GetProperty(formatName)!.GetValue(null)!;
        using Bitmap reloaded = SaveAndReload(bitmap, format);

        int[] customIds = [.. custom.Select(item => item.Id)];
        Assert.Equal(expectedPersistedIds.Order(), reloaded.PropertyIdList.Where(customIds.Contains).Order());
        foreach (int id in expectedPersistedIds)
        {
            PropertyItem expected = custom.Single(item => item.Id == id);
            PropertyItem actual = reloaded.GetPropertyItem(id)!;
            Assert.Equal(expected.Type, actual.Type);
            Assert.Equal(expected.Len, actual.Len);
            Assert.Equal(expected.Value, actual.Value);
        }
    }

    [Fact]
    public void Save_Jpeg_EncoderReplacesQuantizationTableEntry()
    {
        // The JPEG encoder owns its quantization tables: even a well-formed 64-entry chrominance table set
        // by the caller is ignored, and the reloaded image reports the same table as an image saved
        // without one.
        byte[] customTable = new byte[64 * sizeof(short)];
        for (int i = 0; i < customTable.Length; i += sizeof(short))
        {
            customTable[i] = 7;
        }

        using Bitmap bitmap = new(4, 4);
        bitmap.SetPropertyItem(new PropertyItem { Id = PropertyTagChrominanceTable, Type = PropertyTagTypeShort, Len = customTable.Length, Value = customTable });
        Assert.Equal(customTable, bitmap.GetPropertyItem(PropertyTagChrominanceTable)!.Value);

        using Bitmap reloaded = SaveAndReload(bitmap, ImageFormat.Jpeg);
        using Bitmap control = new(4, 4);
        using Bitmap reloadedControl = SaveAndReload(control, ImageFormat.Jpeg);

        PropertyItem table = reloaded.GetPropertyItem(PropertyTagChrominanceTable)!;
        Assert.Equal(PropertyTagTypeShort, table.Type);
        Assert.Equal(customTable.Length, table.Len);
        Assert.NotEqual(customTable, table.Value);
        Assert.Equal(reloadedControl.GetPropertyItem(PropertyTagChrominanceTable)!.Value, table.Value);
    }

    private static Bitmap SaveAndReload(Bitmap bitmap, ImageFormat format)
    {
        // The decoded bitmap keeps reading from its stream, so the stream must outlive this method.
        MemoryStream stream = new();
        bitmap.Save(stream, format);
        stream.Position = 0;
        Bitmap reloaded = new(stream);
        Assert.Equal(format, reloaded.RawFormat);
        return reloaded;
    }
}
