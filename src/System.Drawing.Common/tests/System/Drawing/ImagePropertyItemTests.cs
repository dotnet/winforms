// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;

namespace System.Drawing.Tests;

public class ImagePropertyItemTests
{
    private const int PropertyTagExifUserComment = 0x9286;
    private const int PropertyTagChrominanceTable = 0x5091;
    private const int PropertyTagLuminanceTable = 0x5090;
    private const int CustomPropertyId = 0x7FFF;

    private const short PropertyTagTypeByte = 1;
    private const short PropertyTagTypeASCII = 2;
    private const short PropertyTagTypeShort = 3;
    private const short PropertyTagTypeLong = 4;
    private const short PropertyTagTypeRational = 5;
    private const short PropertyTagTypeUndefined = 7;
    private const short PropertyTagTypeSLong = 9;
    private const short PropertyTagTypeSRational = 10;

    [Fact]
    public void GetPropertyItem_MutatingReturnedItem_DoesNotChangeImage()
    {
        // Each call returns a new managed snapshot with its own value buffer, so editing the
        // returned item (including its bytes in place) leaves the image metadata untouched.
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));

        PropertyItem first = bitmap.GetPropertyItem(PropertyTagExifUserComment)!;
        PropertyItem second = bitmap.GetPropertyItem(PropertyTagExifUserComment)!;
        first.Should().NotBeSameAs(second);
        first.Value.Should().NotBeSameAs(second.Value);
        byte[] original = second.Value!.ToArray();

        first.Id = CustomPropertyId;
        first.Len = 1;
        first.Type = PropertyTagTypeByte;
        first.Value![0] = (byte)'X';

        PropertyItem current = bitmap.GetPropertyItem(PropertyTagExifUserComment)!;
        current.Id.Should().Be(PropertyTagExifUserComment);
        current.Len.Should().Be(29);
        current.Type.Should().Be(PropertyTagTypeASCII);
        current.Value.Should().Equal(original);
        bitmap.PropertyIdList.Should().Equal(PropertyTagExifUserComment, PropertyTagChrominanceTable, PropertyTagLuminanceTable);
    }

    [Fact]
    public void PropertyItems_MutatingReturnedCollection_DoesNotChangeImage()
    {
        // PropertyItems and PropertyIdList hand out fresh arrays of fresh items; replacing elements
        // or editing them does not write back to the image or affect later snapshots.
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));

        PropertyItem[] items = bitmap.PropertyItems;
        int[] ids = bitmap.PropertyIdList;
        PropertyItem[] again = bitmap.PropertyItems;
        items.Should().HaveCount(3);
        for (int i = 0; i < items.Length; i++)
        {
            items[i].Should().NotBeSameAs(again[i]);
            items[i].Value.Should().NotBeSameAs(again[i].Value);
        }

        byte[] luminance = items[2].Value!.ToArray();
        items[0] = items[2];
        items[2].Type = PropertyTagTypeByte;
        items[2].Value![0] = 0xFF;
        ids[0] = CustomPropertyId;

        bitmap.PropertyIdList.Should().Equal(PropertyTagExifUserComment, PropertyTagChrominanceTable, PropertyTagLuminanceTable);
        PropertyItem[] current = bitmap.PropertyItems;
        current[0].Id.Should().Be(PropertyTagExifUserComment);
        current[2].Type.Should().Be(PropertyTagTypeShort);
        current[2].Value.Should().Equal(luminance);
    }

    [Fact]
    public void SetPropertyItem_MutatingItemAfterSet_DoesNotChangeImage()
    {
        // SetPropertyItem copies the value bytes into the image, so the caller keeps ownership of the
        // PropertyItem and its buffer and later edits only take effect if the item is set again.
        using Bitmap bitmap = new(1, 1);
        PropertyItem item = CreatePropertyItem(CustomPropertyId, PropertyTagTypeByte, [1, 2, 3, 4]);

        bitmap.SetPropertyItem(item);
        item.Value![0] = 0xAA;
        item.Len = 2;
        item.Type = PropertyTagTypeUndefined;

        AssertPropertyItem(bitmap.GetPropertyItem(CustomPropertyId), CustomPropertyId, PropertyTagTypeByte, [1, 2, 3, 4]);

        item.Value = [9, 8, 7];
        item.Len = 3;
        AssertPropertyItem(bitmap.GetPropertyItem(CustomPropertyId), CustomPropertyId, PropertyTagTypeByte, [1, 2, 3, 4]);

        bitmap.SetPropertyItem(item);
        AssertPropertyItem(bitmap.GetPropertyItem(CustomPropertyId), CustomPropertyId, PropertyTagTypeUndefined, [9, 8, 7]);
    }

    public static TheoryData<short, byte[]> TypedValues_TestData() => new()
    {
        { PropertyTagTypeByte, [0x00, 0x7F, 0xFF] },
        { PropertyTagTypeASCII, "abc\0"u8.ToArray() },
        { PropertyTagTypeShort, [0x01, 0x00, 0xFF, 0xFF] },
        { PropertyTagTypeLong, [0x78, 0x56, 0x34, 0x12, 0x00, 0x00, 0x00, 0x80] },
        { PropertyTagTypeRational, [0x01, 0x00, 0x00, 0x00, 0x02, 0x00, 0x00, 0x00] },
        { PropertyTagTypeUndefined, [0xDE, 0xAD, 0xBE, 0xEF, 0x00] },
        { PropertyTagTypeSLong, [0xFF, 0xFF, 0xFF, 0xFF] },
        { PropertyTagTypeSRational, [0xFF, 0xFF, 0xFF, 0xFF, 0x03, 0x00, 0x00, 0x00] }
    };

    [Theory]
    [MemberData(nameof(TypedValues_TestData))]
    public void SetPropertyItem_TypedValue_RoundTripsThroughAllAccessors(short type, byte[] value)
    {
        // A property of each standard tag type keeps its id, type, length and exact bytes, the caller's
        // buffer is left untouched, and the single-item getter, the full collection and the id list all
        // report the same metadata.
        using Bitmap bitmap = new(2, 2);
        byte[] expected = value.ToArray();

        bitmap.SetPropertyItem(CreatePropertyItem(CustomPropertyId, type, value));

        value.Should().Equal(expected);
        AssertPropertyItem(bitmap.GetPropertyItem(CustomPropertyId), CustomPropertyId, type, expected);
        bitmap.PropertyIdList.Should().Equal(CustomPropertyId);
        PropertyItem stored = bitmap.PropertyItems.Should().ContainSingle().Subject;
        AssertPropertyItem(stored, CustomPropertyId, type, expected);
    }

    [Fact]
    public void SetPropertyItem_ExistingIdWithDifferentTypeAndLength_ReplacesInPlace()
    {
        // Setting an id that already exists (here a middle one) replaces its type, length and value
        // in its original position, leaving its neighbors and the property count unchanged.
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));
        PropertyItem[] original = bitmap.PropertyItems;

        bitmap.SetPropertyItem(CreatePropertyItem(PropertyTagChrominanceTable, PropertyTagTypeByte, [5, 6, 7]));

        bitmap.PropertyIdList.Should().Equal(PropertyTagExifUserComment, PropertyTagChrominanceTable, PropertyTagLuminanceTable);
        PropertyItem[] updated = bitmap.PropertyItems;
        updated.Should().HaveCount(3);
        AssertPropertyItem(updated[0], PropertyTagExifUserComment, original[0].Type, original[0].Value!);
        AssertPropertyItem(updated[1], PropertyTagChrominanceTable, PropertyTagTypeByte, [5, 6, 7]);
        AssertPropertyItem(updated[2], PropertyTagLuminanceTable, original[2].Type, original[2].Value!);
        AssertPropertyItem(bitmap.GetPropertyItem(PropertyTagChrominanceTable), PropertyTagChrominanceTable, PropertyTagTypeByte, [5, 6, 7]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void SetPropertyItem_LenShorterThanValue_StoresOnlyLenBytes(int len)
    {
        // Len, not Value.Length, decides how many bytes are stored; a shorter Len keeps only the
        // leading bytes. Len never exceeds the buffer here, so native code reads only owned memory.
        using Bitmap bitmap = new(1, 1);
        byte[] value = [10, 11, 12, 13, 14, 15];
        byte[] expected = new byte[] { 10, 11, 12, 13, 14, 15 }[..len];
        PropertyItem item = CreatePropertyItem(CustomPropertyId, PropertyTagTypeUndefined, value);
        item.Len = len;

        bitmap.SetPropertyItem(item);

        value.Should().Equal(10, 11, 12, 13, 14, 15);
        AssertPropertyItem(bitmap.GetPropertyItem(CustomPropertyId), CustomPropertyId, PropertyTagTypeUndefined, expected);
        AssertPropertyItem(bitmap.PropertyItems.Should().ContainSingle().Subject, CustomPropertyId, PropertyTagTypeUndefined, expected);
    }

    public static TheoryData<byte[]?> ZeroLenValues_TestData() => new()
    {
        null,
        Array.Empty<byte>(),
        new byte[] { 1, 2, 3 }
    };

    [Theory]
    [MemberData(nameof(ZeroLenValues_TestData))]
    public void SetPropertyItem_ZeroLen_StoresEmptyValue(byte[]? value)
    {
        // A zero Len stores an empty property whatever buffer is supplied (none, empty or non-empty);
        // reading it back yields a zero-length value rather than null or stale bytes.
        using Bitmap bitmap = new(1, 1);
        PropertyItem item = CreatePropertyItem(CustomPropertyId, PropertyTagTypeUndefined, value);
        item.Len = 0;

        bitmap.SetPropertyItem(item);

        bitmap.PropertyIdList.Should().Equal(CustomPropertyId);
        AssertPropertyItem(bitmap.GetPropertyItem(CustomPropertyId), CustomPropertyId, PropertyTagTypeUndefined, []);
        AssertPropertyItem(bitmap.PropertyItems.Should().ContainSingle().Subject, CustomPropertyId, PropertyTagTypeUndefined, []);
    }

    [Theory]
    [InlineData("nature24bits.jpg", 0)]
    [InlineData("nature24bits.jpg", CustomPropertyId)]
    [InlineData("16x16_nonindexed_24bit.png", 0)]
    [InlineData("16x16_nonindexed_24bit.png", CustomPropertyId)]
    public void GetPropertyItem_AbsentIdOnImageWithMetadata_ThrowsArgumentException(string fileName, int propid)
    {
        // Asking for an id the image does not carry fails even when the image has other metadata,
        // and the failed lookup leaves the existing properties intact.
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath(fileName));
        int[] ids = bitmap.PropertyIdList;
        ids.Should().NotBeEmpty().And.NotContain(propid);

        Action act = () => bitmap.GetPropertyItem(propid);

        act.Should().Throw<ArgumentException>();
        bitmap.PropertyIdList.Should().Equal(ids);
    }

    [Theory]
    [InlineData("nature24bits.jpg")]
    [InlineData("16x16_nonindexed_24bit.png")]
    [InlineData("nature24bits.gif")]
    [InlineData("animated-timer-1fps-repeat-2.gif")]
    [InlineData("almogaver32bits.tif")]
    public void PropertyItems_DecodedImage_MatchesGetPropertyItemAndAcceptsNewItem(string fileName)
    {
        // For each decoder, the collection, the id list and per-id lookups agree on every property's
        // id, type, length and bytes; adding a new property keeps the decoded ones and appends the new one.
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath(fileName));

        PropertyItem[] items = bitmap.PropertyItems;
        items.Should().NotBeEmpty();
        bitmap.PropertyIdList.Should().Equal(items.Select(item => item.Id));
        foreach (PropertyItem item in items)
        {
            item.Value.Should().HaveCount(item.Len);
            AssertPropertyItem(bitmap.GetPropertyItem(item.Id), item.Id, item.Type, item.Value!);
        }

        bitmap.SetPropertyItem(CreatePropertyItem(CustomPropertyId, PropertyTagTypeByte, [42]));

        bitmap.PropertyIdList.Should().Equal(items.Select(item => item.Id).Append(CustomPropertyId));
        AssertPropertyItem(bitmap.GetPropertyItem(CustomPropertyId), CustomPropertyId, PropertyTagTypeByte, [42]);
        PropertyItem[] updated = bitmap.PropertyItems;
        updated.Should().HaveCount(items.Length + 1);
        for (int i = 0; i < items.Length; i++)
        {
            AssertPropertyItem(updated[i], items[i].Id, items[i].Type, items[i].Value!);
        }

        AssertPropertyItem(updated[^1], CustomPropertyId, PropertyTagTypeByte, [42]);
    }

    private static PropertyItem CreatePropertyItem(int id, short type, byte[]? value) => new()
    {
        Id = id,
        Type = type,
        Value = value,
        Len = value?.Length ?? 0
    };

    private static void AssertPropertyItem(PropertyItem? actual, int id, short type, byte[] value)
    {
        actual.Should().NotBeNull();
        actual!.Id.Should().Be(id);
        actual.Type.Should().Be(type);
        actual.Len.Should().Be(value.Length);
        actual.Value.Should().Equal(value);
    }
}
