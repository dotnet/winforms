// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Concurrent;
using System.ComponentModel;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Encoder = System.Drawing.Imaging.Encoder;

namespace System.Drawing.Tests;

public partial class ImageTests
{
    private const int PropertyTagLuminanceTable = 0x5090;
    private const int PropertyTagChrominanceTable = 0x5091;
    private const int PropertyTagExifUserComment = 0x9286;
    private const int PropertyTagTypeASCII = 2;
    private const int PropertyTagTypeShort = 3;

    private static readonly ImageLoader[] s_streamLoaders =
    [
        ImageLoader.FromStream,
        ImageLoader.FromStreamWithoutIcm,
        ImageLoader.FromStreamWithIcm,
        ImageLoader.FromStreamWithoutIcmValidated,
        ImageLoader.FromStreamWithoutIcmUnvalidated,
        ImageLoader.FromStreamWithIcmValidated,
        ImageLoader.FromStreamWithIcmUnvalidated
    ];

    [Theory]
    [InlineData(nameof(Image.Width))]
    [InlineData(nameof(Image.Height))]
    public void ImageDimensionProperty_DefaultValueIsZero(string propertyName)
    {
        PropertyDescriptor? property = TypeDescriptor.GetProperties(typeof(Image))[propertyName];
        Assert.NotNull(property);

        DefaultValueAttribute defaultValue = Assert.IsType<DefaultValueAttribute>(
            property.Attributes[typeof(DefaultValueAttribute)]);
        Assert.Equal(0, defaultValue.Value);
    }

    [Fact]
    public void Save_StreamImageFormat_DoesNotGrowNativeMemoryAcrossCollections()
    {
        if (PlatformDetection.IsNetFramework)
        {
            Assert.Skip("Regression is tracked for System.Drawing.Common 9+ path used in .NET.");
        }

        const int iterationCount = 500;
        const long allowedGrowthBytes = 64L * 1024 * 1024;

        static long NativeMemory() =>
            Process.GetCurrentProcess().PrivateMemorySize64 - GC.GetGCMemoryInfo().TotalCommittedBytes;

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        long before = NativeMemory();

        for (int i = 0; i < iterationCount; i++)
        {
            new Bitmap(1500, 1500).Save(new MemoryStream(), ImageFormat.Bmp);
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        long leakedBytes = NativeMemory() - before;
        Assert.True(leakedBytes < allowedGrowthBytes, $"Unexpected native memory growth: {leakedBytes / 1024 / 1024} MB");
    }

    [Fact]
    public void PropertyIdList_GetBitmapJpg_Success()
    {
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));
        Assert.Equal([PropertyTagExifUserComment, PropertyTagChrominanceTable, PropertyTagLuminanceTable], bitmap.PropertyIdList);
        Assert.NotSame(bitmap.PropertyIdList, bitmap.PropertyIdList);
    }

    [Fact]
    public void PropertyIdList_GetEmptyMemoryBitmap_ReturnsExpected()
    {
        using Bitmap bitmap = new(1, 1);
        Assert.Empty(bitmap.PropertyIdList);
        Assert.Same(bitmap.PropertyIdList, bitmap.PropertyIdList);
    }

    [Fact]
    public void PropertyItems_GetBitmapJpg_Success()
    {
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));
        PropertyItem[] items = bitmap.PropertyItems;
        Assert.Equal(3, items.Length);
        Assert.Equal(PropertyTagExifUserComment, items[0].Id);
        Assert.Equal(29, items[0].Len);
        Assert.Equal(PropertyTagTypeASCII, items[0].Type);
        Assert.Equal("LEAD Technologies Inc. V1.01\0", Encoding.ASCII.GetString(items[0].Value));
        Assert.Equal(PropertyTagChrominanceTable, items[1].Id);
        Assert.Equal(128, items[1].Len);
        Assert.Equal(PropertyTagTypeShort, items[1].Type);
        Assert.Equal(new byte[]
        {
            0x16, 0x00, 0x17, 0x00, 0x1F, 0x00, 0x3E, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x17,
            0x00, 0x1B, 0x00, 0x22, 0x00, 0x57, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x1F,
            0x00, 0x22, 0x00, 0x49, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x3E,
            0x00, 0x57, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82,
            0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82,
            0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82,
            0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82,
            0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00
        }, items[1].Value);
        Assert.Equal(PropertyTagLuminanceTable, items[2].Id);
        Assert.Equal(128, items[2].Len);
        Assert.Equal(PropertyTagTypeShort, items[2].Type);
        Assert.Equal(new byte[]
        {
            0x15, 0x00, 0x0E, 0x00, 0x0D, 0x00, 0x15, 0x00, 0x1F, 0x00, 0x34, 0x00, 0x43, 0x00, 0x50, 0x00, 0x0F,
            0x00, 0x0F, 0x00, 0x12, 0x00, 0x19, 0x00, 0x22, 0x00, 0x4C, 0x00, 0x4F, 0x00, 0x48, 0x00, 0x12,
            0x00, 0x11, 0x00, 0x15, 0x00, 0x1F, 0x00, 0x34, 0x00, 0x4B, 0x00, 0x5B, 0x00, 0x49, 0x00, 0x12,
            0x00, 0x16, 0x00, 0x1D, 0x00, 0x26, 0x00, 0x43, 0x00, 0x72, 0x00, 0x69, 0x00, 0x51, 0x00, 0x17,
            0x00, 0x1D, 0x00, 0x30, 0x00, 0x49, 0x00, 0x59, 0x00, 0x8F, 0x00, 0x87, 0x00, 0x65, 0x00, 0x1F,
            0x00, 0x2E, 0x00, 0x48, 0x00, 0x54, 0x00, 0x6A, 0x00, 0x89, 0x00, 0x95, 0x00, 0x79, 0x00, 0x40,
            0x00, 0x54, 0x00, 0x66, 0x00, 0x72, 0x00, 0x87, 0x00, 0x9F, 0x00, 0x9E, 0x00, 0x85, 0x00, 0x5F,
            0x00, 0x79, 0x00, 0x7D, 0x00, 0x81, 0x00, 0x93, 0x00, 0x84, 0x00, 0x87, 0x00, 0x82, 0x00,
        }, items[2].Value);

        Assert.NotSame(items, bitmap.PropertyItems);
    }

    [Fact]
    public void PropertyItems_GetEmptyBitmapBmp_Success()
    {
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("almogaver1bit.bmp"));
        Assert.Empty(bitmap.PropertyItems);
        Assert.Same(bitmap.PropertyItems, bitmap.PropertyItems);
    }

    [Fact]
    public void PropertyItems_GetEmptyMemoryBitmap_ReturnsExpected()
    {
        using Bitmap bitmap = new(1, 1);
        Assert.Empty(bitmap.PropertyItems);
        Assert.Same(bitmap.PropertyItems, bitmap.PropertyItems);
    }

    [Fact]
    public void GetPropertyItem_InvokeExistsBitmapBmp_Success()
    {
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));
        PropertyItem item = bitmap.GetPropertyItem(PropertyTagExifUserComment);
        Assert.Equal(PropertyTagExifUserComment, item.Id);
        Assert.Equal(29, item.Len);
        Assert.Equal(PropertyTagTypeASCII, item.Type);
        Assert.Equal("LEAD Technologies Inc. V1.01\0", Encoding.ASCII.GetString(item.Value));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-1)]
    public void GetPropertyItem_NoSuchPropertyItemEmptyMemoryBitmap_ThrowsArgumentException(int propid)
    {
        using Bitmap bitmap = new(1, 1);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.GetPropertyItem(propid));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-1)]
    public void GetPropertyItem_NoSuchPropertyItemEmptyImageBitmapBmp_ThrowsArgumentException(int propid)
    {
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("almogaver1bit.bmp"));
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.GetPropertyItem(propid));
    }

    [Fact]
    public void RemovePropertyItem_InvokeMemoryBitmap_Success()
    {
        using Bitmap source = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));
        PropertyItem item1 = source.GetPropertyItem(PropertyTagExifUserComment);
        PropertyItem item2 = source.GetPropertyItem(PropertyTagChrominanceTable);
        PropertyItem item3 = source.GetPropertyItem(PropertyTagLuminanceTable);
        using Bitmap bitmap = new(1, 1);
        bitmap.SetPropertyItem(item1);
        bitmap.SetPropertyItem(item2);
        bitmap.SetPropertyItem(item3);

        bitmap.RemovePropertyItem(PropertyTagExifUserComment);
        Assert.Equal([PropertyTagChrominanceTable, PropertyTagLuminanceTable], bitmap.PropertyIdList);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.GetPropertyItem(PropertyTagExifUserComment));
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.RemovePropertyItem(PropertyTagExifUserComment));

        bitmap.RemovePropertyItem(PropertyTagLuminanceTable);
        Assert.Equal([PropertyTagChrominanceTable], bitmap.PropertyIdList);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.GetPropertyItem(PropertyTagLuminanceTable));
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.RemovePropertyItem(PropertyTagLuminanceTable));

        bitmap.RemovePropertyItem(PropertyTagChrominanceTable);
        Assert.Empty(bitmap.PropertyIdList);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.GetPropertyItem(PropertyTagChrominanceTable));
        Assert.Throws<ExternalException>(() => bitmap.RemovePropertyItem(PropertyTagChrominanceTable));
    }

    [Fact]
    public void RemovePropertyItem_InvokeBitmapJpg_Success()
    {
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));
        bitmap.RemovePropertyItem(PropertyTagExifUserComment);
        Assert.Equal([PropertyTagChrominanceTable, PropertyTagLuminanceTable], bitmap.PropertyIdList);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.GetPropertyItem(PropertyTagExifUserComment));
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.RemovePropertyItem(PropertyTagExifUserComment));

        bitmap.RemovePropertyItem(PropertyTagLuminanceTable);
        Assert.Equal([PropertyTagChrominanceTable], bitmap.PropertyIdList);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.GetPropertyItem(PropertyTagLuminanceTable));
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.RemovePropertyItem(PropertyTagLuminanceTable));

        bitmap.RemovePropertyItem(PropertyTagChrominanceTable);
        Assert.Empty(bitmap.PropertyIdList);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.GetPropertyItem(PropertyTagChrominanceTable));
        Assert.Throws<ExternalException>(() => bitmap.RemovePropertyItem(PropertyTagChrominanceTable));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-1)]
    public void RemovePropertyItem_NoSuchPropertyItemEmptyMemoryBitmap_ThrowsExternalException(int propid)
    {
        using Bitmap bitmap = new(1, 1);
        Assert.Throws<ExternalException>(() => bitmap.RemovePropertyItem(propid));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-1)]
    public void RemovePropertyItem_NoSuchPropertyItemEmptyImageBitmapBmp_ThrowsExternalException(int propid)
    {
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("almogaver1bit.bmp"));
        Assert.Throws<ExternalException>(() => bitmap.RemovePropertyItem(propid));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-1)]
    public void RemovePropertyItem_NoSuchPropertyNotEmptyMemoryBitmap_ThrowsArgumentException(int propid)
    {
        using Bitmap source = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));
        PropertyItem item1 = source.GetPropertyItem(PropertyTagExifUserComment);
        PropertyItem item2 = source.GetPropertyItem(PropertyTagChrominanceTable);
        PropertyItem item3 = source.GetPropertyItem(PropertyTagLuminanceTable);
        using Bitmap bitmap = new(1, 1);
        bitmap.SetPropertyItem(item1);
        bitmap.SetPropertyItem(item2);
        bitmap.SetPropertyItem(item3);

        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.RemovePropertyItem(propid));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-1)]
    public void RemovePropertyItem_NoSuchPropertyNotEmptyBitmapJpg_ThrowsArgumentException(int propid)
    {
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.RemovePropertyItem(propid));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-1)]
    public void SetPropertyItem_InvokeMemoryBitmap_Success(int propid)
    {
        using Bitmap source = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));
        using Bitmap bitmap = new(1, 1);

        // Change data.
        PropertyItem item = source.GetPropertyItem(PropertyTagExifUserComment);
        item.Value = "Hello World\0"u8.ToArray();
        item.Len = item.Value.Length;

        bitmap.SetPropertyItem(item);

        Assert.Equal([PropertyTagExifUserComment], bitmap.PropertyIdList);
        PropertyItem[] items = bitmap.PropertyItems;
        Assert.Single(items);
        Assert.Equal(PropertyTagExifUserComment, items[0].Id);
        Assert.Equal(12, items[0].Len);
        Assert.Equal(PropertyTagTypeASCII, items[0].Type);
        Assert.Equal("Hello World\0", Encoding.ASCII.GetString(items[0].Value));

        // New data.
        item.Id = propid;
        item.Value = "New Value\0"u8.ToArray();
        item.Len = item.Value.Length;

        bitmap.SetPropertyItem(item);

        Assert.Equal([PropertyTagExifUserComment, propid], bitmap.PropertyIdList);
        items = bitmap.PropertyItems;
        Assert.Equal(2, items.Length);
        Assert.Equal(PropertyTagExifUserComment, items[0].Id);
        Assert.Equal(12, items[0].Len);
        Assert.Equal(PropertyTagTypeASCII, items[0].Type);
        Assert.Equal("Hello World\0", Encoding.ASCII.GetString(items[0].Value));
        Assert.Equal(propid, items[1].Id);
        Assert.Equal(10, items[1].Len);
        Assert.Equal(PropertyTagTypeASCII, items[1].Type);
        Assert.Equal("New Value\0", Encoding.ASCII.GetString(items[1].Value));

        // Set same.
        bitmap.SetPropertyItem(item);

        Assert.Equal([PropertyTagExifUserComment, propid], bitmap.PropertyIdList);
        items = bitmap.PropertyItems;
        Assert.Equal(2, items.Length);
        Assert.Equal(PropertyTagExifUserComment, items[0].Id);
        Assert.Equal(12, items[0].Len);
        Assert.Equal(PropertyTagTypeASCII, items[0].Type);
        Assert.Equal("Hello World\0", Encoding.ASCII.GetString(items[0].Value));
        Assert.Equal(propid, items[1].Id);
        Assert.Equal(10, items[1].Len);
        Assert.Equal(PropertyTagTypeASCII, items[1].Type);
        Assert.Equal("New Value\0", Encoding.ASCII.GetString(items[1].Value));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-1)]
    public void SetPropertyItem_InvokeBitmapJpg_Success(int propid)
    {
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));

        // Change data.
        PropertyItem item = bitmap.GetPropertyItem(PropertyTagExifUserComment);
        item.Value = "Hello World\0"u8.ToArray();
        item.Len = item.Value.Length;

        bitmap.SetPropertyItem(item);

        Assert.Equal([PropertyTagExifUserComment, PropertyTagChrominanceTable, PropertyTagLuminanceTable], bitmap.PropertyIdList);
        PropertyItem[] items = bitmap.PropertyItems;
        Assert.Equal(3, items.Length);
        Assert.Equal(PropertyTagExifUserComment, items[0].Id);
        Assert.Equal(12, items[0].Len);
        Assert.Equal(PropertyTagTypeASCII, items[0].Type);
        Assert.Equal("Hello World\0", Encoding.ASCII.GetString(items[0].Value));
        Assert.Equal(PropertyTagChrominanceTable, items[1].Id);
        Assert.Equal(128, items[1].Len);
        Assert.Equal(PropertyTagTypeShort, items[1].Type);
        Assert.Equal(new byte[]
        {
            0x16, 0x00, 0x17, 0x00, 0x1F, 0x00, 0x3E, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x17,
            0x00, 0x1B, 0x00, 0x22, 0x00, 0x57, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x1F,
            0x00, 0x22, 0x00, 0x49, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x3E,
            0x00, 0x57, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82,
            0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82,
            0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82,
            0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82,
            0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00
        }, items[1].Value);
        Assert.Equal(PropertyTagLuminanceTable, items[2].Id);
        Assert.Equal(128, items[2].Len);
        Assert.Equal(PropertyTagTypeShort, items[2].Type);
        Assert.Equal(new byte[]
        {
            0x15, 0x00, 0x0E, 0x00, 0x0D, 0x00, 0x15, 0x00, 0x1F, 0x00, 0x34, 0x00, 0x43, 0x00, 0x50, 0x00, 0x0F,
            0x00, 0x0F, 0x00, 0x12, 0x00, 0x19, 0x00, 0x22, 0x00, 0x4C, 0x00, 0x4F, 0x00, 0x48, 0x00, 0x12,
            0x00, 0x11, 0x00, 0x15, 0x00, 0x1F, 0x00, 0x34, 0x00, 0x4B, 0x00, 0x5B, 0x00, 0x49, 0x00, 0x12,
            0x00, 0x16, 0x00, 0x1D, 0x00, 0x26, 0x00, 0x43, 0x00, 0x72, 0x00, 0x69, 0x00, 0x51, 0x00, 0x17,
            0x00, 0x1D, 0x00, 0x30, 0x00, 0x49, 0x00, 0x59, 0x00, 0x8F, 0x00, 0x87, 0x00, 0x65, 0x00, 0x1F,
            0x00, 0x2E, 0x00, 0x48, 0x00, 0x54, 0x00, 0x6A, 0x00, 0x89, 0x00, 0x95, 0x00, 0x79, 0x00, 0x40,
            0x00, 0x54, 0x00, 0x66, 0x00, 0x72, 0x00, 0x87, 0x00, 0x9F, 0x00, 0x9E, 0x00, 0x85, 0x00, 0x5F,
            0x00, 0x79, 0x00, 0x7D, 0x00, 0x81, 0x00, 0x93, 0x00, 0x84, 0x00, 0x87, 0x00, 0x82, 0x00,
        }, items[2].Value);

        // New data.
        item.Id = propid;
        item.Value = "New Value\0"u8.ToArray();
        item.Len = item.Value.Length;

        bitmap.SetPropertyItem(item);

        Assert.Equal([PropertyTagExifUserComment, PropertyTagChrominanceTable, PropertyTagLuminanceTable, propid], bitmap.PropertyIdList);
        items = bitmap.PropertyItems;
        Assert.Equal(4, items.Length);
        Assert.Equal(PropertyTagExifUserComment, items[0].Id);
        Assert.Equal(12, items[0].Len);
        Assert.Equal(PropertyTagTypeASCII, items[0].Type);
        Assert.Equal("Hello World\0", Encoding.ASCII.GetString(items[0].Value));
        Assert.Equal(PropertyTagChrominanceTable, items[1].Id);
        Assert.Equal(128, items[1].Len);
        Assert.Equal(PropertyTagTypeShort, items[1].Type);
        Assert.Equal(new byte[]
        {
            0x16, 0x00, 0x17, 0x00, 0x1F, 0x00, 0x3E, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x17,
            0x00, 0x1B, 0x00, 0x22, 0x00, 0x57, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x1F,
            0x00, 0x22, 0x00, 0x49, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x3E,
            0x00, 0x57, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82,
            0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82,
            0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82,
            0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82,
            0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00
        }, items[1].Value);
        Assert.Equal(PropertyTagLuminanceTable, items[2].Id);
        Assert.Equal(128, items[2].Len);
        Assert.Equal(PropertyTagTypeShort, items[2].Type);
        Assert.Equal(new byte[]
        {
            0x15, 0x00, 0x0E, 0x00, 0x0D, 0x00, 0x15, 0x00, 0x1F, 0x00, 0x34, 0x00, 0x43, 0x00, 0x50, 0x00, 0x0F,
            0x00, 0x0F, 0x00, 0x12, 0x00, 0x19, 0x00, 0x22, 0x00, 0x4C, 0x00, 0x4F, 0x00, 0x48, 0x00, 0x12,
            0x00, 0x11, 0x00, 0x15, 0x00, 0x1F, 0x00, 0x34, 0x00, 0x4B, 0x00, 0x5B, 0x00, 0x49, 0x00, 0x12,
            0x00, 0x16, 0x00, 0x1D, 0x00, 0x26, 0x00, 0x43, 0x00, 0x72, 0x00, 0x69, 0x00, 0x51, 0x00, 0x17,
            0x00, 0x1D, 0x00, 0x30, 0x00, 0x49, 0x00, 0x59, 0x00, 0x8F, 0x00, 0x87, 0x00, 0x65, 0x00, 0x1F,
            0x00, 0x2E, 0x00, 0x48, 0x00, 0x54, 0x00, 0x6A, 0x00, 0x89, 0x00, 0x95, 0x00, 0x79, 0x00, 0x40,
            0x00, 0x54, 0x00, 0x66, 0x00, 0x72, 0x00, 0x87, 0x00, 0x9F, 0x00, 0x9E, 0x00, 0x85, 0x00, 0x5F,
            0x00, 0x79, 0x00, 0x7D, 0x00, 0x81, 0x00, 0x93, 0x00, 0x84, 0x00, 0x87, 0x00, 0x82, 0x00,
        }, items[2].Value);
        Assert.Equal(propid, items[3].Id);
        Assert.Equal(10, items[3].Len);
        Assert.Equal(PropertyTagTypeASCII, items[3].Type);
        Assert.Equal("New Value\0", Encoding.ASCII.GetString(items[3].Value));

        // Set same.
        bitmap.SetPropertyItem(item);

        Assert.Equal([PropertyTagExifUserComment, PropertyTagChrominanceTable, PropertyTagLuminanceTable, propid], bitmap.PropertyIdList);
        items = bitmap.PropertyItems;
        Assert.Equal(4, items.Length);
        Assert.Equal(PropertyTagExifUserComment, items[0].Id);
        Assert.Equal(12, items[0].Len);
        Assert.Equal(PropertyTagTypeASCII, items[0].Type);
        Assert.Equal("Hello World\0", Encoding.ASCII.GetString(items[0].Value));
        Assert.Equal(PropertyTagChrominanceTable, items[1].Id);
        Assert.Equal(128, items[1].Len);
        Assert.Equal(PropertyTagTypeShort, items[1].Type);
        Assert.Equal(new byte[]
        {
            0x16, 0x00, 0x17, 0x00, 0x1F, 0x00, 0x3E, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x17,
            0x00, 0x1B, 0x00, 0x22, 0x00, 0x57, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x1F,
            0x00, 0x22, 0x00, 0x49, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x3E,
            0x00, 0x57, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82,
            0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82,
            0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82,
            0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82,
            0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00, 0x82, 0x00
        }, items[1].Value);
        Assert.Equal(PropertyTagLuminanceTable, items[2].Id);
        Assert.Equal(128, items[2].Len);
        Assert.Equal(PropertyTagTypeShort, items[2].Type);
        Assert.Equal(new byte[]
        {
            0x15, 0x00, 0x0E, 0x00, 0x0D, 0x00, 0x15, 0x00, 0x1F, 0x00, 0x34, 0x00, 0x43, 0x00, 0x50, 0x00, 0x0F,
            0x00, 0x0F, 0x00, 0x12, 0x00, 0x19, 0x00, 0x22, 0x00, 0x4C, 0x00, 0x4F, 0x00, 0x48, 0x00, 0x12,
            0x00, 0x11, 0x00, 0x15, 0x00, 0x1F, 0x00, 0x34, 0x00, 0x4B, 0x00, 0x5B, 0x00, 0x49, 0x00, 0x12,
            0x00, 0x16, 0x00, 0x1D, 0x00, 0x26, 0x00, 0x43, 0x00, 0x72, 0x00, 0x69, 0x00, 0x51, 0x00, 0x17,
            0x00, 0x1D, 0x00, 0x30, 0x00, 0x49, 0x00, 0x59, 0x00, 0x8F, 0x00, 0x87, 0x00, 0x65, 0x00, 0x1F,
            0x00, 0x2E, 0x00, 0x48, 0x00, 0x54, 0x00, 0x6A, 0x00, 0x89, 0x00, 0x95, 0x00, 0x79, 0x00, 0x40,
            0x00, 0x54, 0x00, 0x66, 0x00, 0x72, 0x00, 0x87, 0x00, 0x9F, 0x00, 0x9E, 0x00, 0x85, 0x00, 0x5F,
            0x00, 0x79, 0x00, 0x7D, 0x00, 0x81, 0x00, 0x93, 0x00, 0x84, 0x00, 0x87, 0x00, 0x82, 0x00,
        }, items[2].Value);
        Assert.Equal(propid, items[3].Id);
        Assert.Equal(10, items[3].Len);
        Assert.Equal(PropertyTagTypeASCII, items[3].Type);
        Assert.Equal("New Value\0", Encoding.ASCII.GetString(items[3].Value));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-1)]
    public void SetPropertyItem_InvokeBitmapBmp_Success(int propid)
    {
        using Bitmap source = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("almogaver1bit.bmp"));

        // Change data.
        PropertyItem item = source.GetPropertyItem(PropertyTagExifUserComment);
        item.Value = "Hello World\0"u8.ToArray();
        item.Len = item.Value.Length;

        bitmap.SetPropertyItem(item);

        Assert.Equal([PropertyTagExifUserComment], bitmap.PropertyIdList);
        PropertyItem[] items = bitmap.PropertyItems;
        Assert.Single(items);
        Assert.Equal(PropertyTagExifUserComment, items[0].Id);
        Assert.Equal(12, items[0].Len);
        Assert.Equal(PropertyTagTypeASCII, items[0].Type);
        Assert.Equal("Hello World\0", Encoding.ASCII.GetString(items[0].Value));

        // New data.
        item.Id = propid;
        item.Value = "New Value\0"u8.ToArray();
        item.Len = item.Value.Length;

        bitmap.SetPropertyItem(item);

        Assert.Equal([PropertyTagExifUserComment, propid], bitmap.PropertyIdList);
        items = bitmap.PropertyItems;
        Assert.Equal(2, items.Length);
        Assert.Equal(PropertyTagExifUserComment, items[0].Id);
        Assert.Equal(12, items[0].Len);
        Assert.Equal(PropertyTagTypeASCII, items[0].Type);
        Assert.Equal("Hello World\0", Encoding.ASCII.GetString(items[0].Value));
        Assert.Equal(propid, items[1].Id);
        Assert.Equal(10, items[1].Len);
        Assert.Equal(PropertyTagTypeASCII, items[1].Type);
        Assert.Equal("New Value\0", Encoding.ASCII.GetString(items[1].Value));

        // Set same.
        bitmap.SetPropertyItem(item);

        Assert.Equal([PropertyTagExifUserComment, propid], bitmap.PropertyIdList);
        items = bitmap.PropertyItems;
        Assert.Equal(2, items.Length);
        Assert.Equal(PropertyTagExifUserComment, items[0].Id);
        Assert.Equal(12, items[0].Len);
        Assert.Equal(PropertyTagTypeASCII, items[0].Type);
        Assert.Equal("Hello World\0", Encoding.ASCII.GetString(items[0].Value));
        Assert.Equal(propid, items[1].Id);
        Assert.Equal(10, items[1].Len);
        Assert.Equal(PropertyTagTypeASCII, items[1].Type);
        Assert.Equal("New Value\0", Encoding.ASCII.GetString(items[1].Value));
    }

    public static IEnumerable<TheoryDataRow<byte[]>> InvalidBytes_TestData()
    {
        // The icon data has two values; these tests use only the bytes.
        foreach (TheoryDataRow<byte[], Type> data in IconTests.Ctor_InvalidBytesInStream_TestData())
        {
            yield return new(data.Data.Item1);
        }
    }

    [Theory]
    [MemberData(nameof(InvalidBytes_TestData))]
    public void FromFile_InvalidBytes_ThrowsExternalException(byte[] bytes)
    {
        using var file = TempFile.Create(bytes);
        Assert.Throws<ExternalException>(() => Image.FromFile(file.Path));
        Assert.Throws<ExternalException>(() => Image.FromFile(file.Path, useEmbeddedColorManagement: true));
    }

    [Fact]
    public void FromFile_NullFileName_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException>("path", () => Image.FromFile(null));
        AssertExtensions.Throws<ArgumentNullException>("path", () => Image.FromFile(null, useEmbeddedColorManagement: true));
    }

    [Fact]
    public void FromFile_EmptyFileName_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentException>("path", null, () => Image.FromFile(string.Empty));
        AssertExtensions.Throws<ArgumentException>("path", null, () => Image.FromFile(string.Empty, useEmbeddedColorManagement: true));
    }

    [Fact]
    public void FromFile_LongSegment_ThrowsException()
    {
        // Throws PathTooLongException on Desktop and FileNotFoundException elsewhere.
        if (PlatformDetection.IsNetFramework)
        {
            string fileName = new('a', 261);

            Assert.Throws<PathTooLongException>(() => Image.FromFile(fileName));
            Assert.Throws<PathTooLongException>(() => Image.FromFile(fileName,
                useEmbeddedColorManagement: true));
        }
        else
        {
            string fileName = new('a', 261);

            Assert.Throws<FileNotFoundException>(() => Image.FromFile(fileName));
            Assert.Throws<FileNotFoundException>(() => Image.FromFile(fileName,
                useEmbeddedColorManagement: true));
        }
    }

    [Fact]
    public void FromFile_NoSuchFile_ThrowsFileNotFoundException()
    {
        Assert.Throws<FileNotFoundException>(() => Image.FromFile("NoSuchFile"));
        Assert.Throws<FileNotFoundException>(() => Image.FromFile("NoSuchFile", useEmbeddedColorManagement: true));
    }

    [Theory]
    [MemberData(nameof(InvalidBytes_TestData))]
    public void FromStream_InvalidBytes_ThrowsArgumentException(byte[] bytes)
    {
        // Empty data, and data with an icon signature but a malformed icon directory, must be rejected by every stream
        // overload, including those that skip image data validation, because GDI+ cannot create an image from it.
        // A failed load must leave the stream where it started.
        using MemoryStream stream = new();
        stream.Write(bytes, 0, bytes.Length);
        stream.Position = 0;

        AssertExtensions.Throws<ArgumentException>(null, () => Image.FromStream(stream));
        Assert.Equal(0, stream.Position);

        AssertExtensions.Throws<ArgumentException>(null, () => Image.FromStream(stream, useEmbeddedColorManagement: true));
        Assert.Equal(0, stream.Position);
        AssertExtensions.Throws<ArgumentException>(null, () => Image.FromStream(stream, useEmbeddedColorManagement: true, validateImageData: true));
        Assert.Equal(0, stream.Position);
        AssertExtensions.Throws<ArgumentException>(null, () => Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: false));
        Assert.Equal(0, stream.Position);
        AssertExtensions.Throws<ArgumentException>(null, () => Image.FromStream(stream, useEmbeddedColorManagement: true, validateImageData: false));
        Assert.Equal(0, stream.Position);
    }

    [Fact]
    public void FromStream_NullStream_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException, ArgumentException>("stream", null, () => Image.FromStream(null));
        AssertExtensions.Throws<ArgumentNullException, ArgumentException>("stream", null, () => Image.FromStream(null, useEmbeddedColorManagement: true));
        AssertExtensions.Throws<ArgumentNullException, ArgumentException>("stream", null, () => Image.FromStream(null, useEmbeddedColorManagement: true, validateImageData: true));
    }

    public enum ImageLoader
    {
        FromFile,
        FromFileWithoutIcm,
        FromFileWithIcm,
        FromStream,
        FromStreamWithoutIcm,
        FromStreamWithIcm,
        FromStreamWithoutIcmValidated,
        FromStreamWithoutIcmUnvalidated,
        FromStreamWithIcmValidated,
        FromStreamWithIcmUnvalidated
    }

    public static TheoryData<ImageLoader> ImageLoaders => [.. Enum.GetValues<ImageLoader>()];

    public static IEnumerable<TheoryDataRow<string, ImageFormat, Size, PixelFormat, ImageLoader>> FromFileOrStream_RasterImage_TestData()
    {
        (string FileName, ImageFormat Format, Size Size, PixelFormat PixelFormat)[] fixtures =
        [
            ("bitmap_173x183_indexed_8bit.bmp", ImageFormat.Bmp, new Size(173, 183), PixelFormat.Format8bppIndexed),
            ("nature24bits.gif", ImageFormat.Gif, new Size(110, 100), PixelFormat.Format8bppIndexed),
            ("16x16_nonindexed_24bit.png", ImageFormat.Png, new Size(16, 16), PixelFormat.Format24bppRgb),
            ("nature24bits.jpg", ImageFormat.Jpeg, new Size(110, 100), PixelFormat.Format24bppRgb),
            ("almogaver32bits.tif", ImageFormat.Tiff, new Size(173, 183), PixelFormat.Format24bppRgb),
            ("16x16_one_entry_4bit.ico", ImageFormat.Icon, new Size(16, 16), PixelFormat.Format32bppArgb)
        ];

        foreach ((string fileName, ImageFormat format, Size size, PixelFormat pixelFormat) in fixtures)
        {
            foreach (ImageLoader loader in Enum.GetValues<ImageLoader>())
            {
                yield return new(fileName, format, size, pixelFormat, loader);
            }
        }
    }

    [Theory]
    [MemberData(nameof(FromFileOrStream_RasterImage_TestData))]
    public void FromFileOrStream_RasterImage_LoadsExpectedBitmap(
        string fileName,
        ImageFormat expectedFormat,
        Size expectedSize,
        PixelFormat expectedPixelFormat,
        ImageLoader loader)
    {
        // Every public loader overload, with or without embedded color management and with or without up-front
        // validation, must decode each supported raster format into a bitmap with the source format, size and
        // pixel format. Its pixels must match a load of the same data through the other source kind (file versus
        // stream) with the same color management setting, so file loads and stream loads (including lazily decoded,
        // unvalidated ones) observe the same image data.
        string path = Helpers.GetTestBitmapPath(fileName);
        bool useIcm = UsesEmbeddedColorManagement(loader);

        // The caller must keep a source stream open for the lifetime of an image loaded from it.
        using MemoryStream stream = new(File.ReadAllBytes(path));
        using MemoryStream referenceStream = new(File.ReadAllBytes(path));
        using Image image = LoadImage(loader, path, stream);
        using Image reference = IsStreamLoader(loader)
            ? Image.FromFile(path, useIcm)
            : Image.FromStream(referenceStream, useIcm, validateImageData: true);

        Bitmap bitmap = image.Should().BeOfType<Bitmap>().Subject;
        bitmap.RawFormat.Should().Be(expectedFormat);
        bitmap.Size.Should().Be(expectedSize);
        bitmap.PixelFormat.Should().Be(expectedPixelFormat);
        GetArgbPixels(bitmap).Should().Equal(GetArgbPixels(reference.Should().BeOfType<Bitmap>().Subject));
    }

    public static IEnumerable<TheoryDataRow<string, ImageFormat, MetafileType, int, ImageLoader>> FromFileOrStream_Metafile_TestData()
    {
        foreach (ImageLoader loader in Enum.GetValues<ImageLoader>())
        {
            yield return new("telescope_01.wmf", ImageFormat.Wmf, MetafileType.WmfPlaceable, 3474, loader);
            yield return new("milkmateya01.emf", ImageFormat.Emf, MetafileType.Emf, 20456, loader);
        }
    }

    [Theory]
    [MemberData(nameof(FromFileOrStream_Metafile_TestData))]
    public void FromFileOrStream_Metafile_LoadsExpectedMetafile(
        string fileName,
        ImageFormat expectedFormat,
        MetafileType expectedType,
        int expectedMetafileSize,
        ImageLoader loader)
    {
        // Supported metafile formats must load as metafiles through every public loader overload, keeping the
        // header of the source data and reporting the same size as a load through the other source kind.
        string path = Helpers.GetTestBitmapPath(fileName);
        bool useIcm = UsesEmbeddedColorManagement(loader);

        using MemoryStream stream = new(File.ReadAllBytes(path));
        using MemoryStream referenceStream = new(File.ReadAllBytes(path));
        using Image image = LoadImage(loader, path, stream);
        using Image reference = IsStreamLoader(loader)
            ? Image.FromFile(path, useIcm)
            : Image.FromStream(referenceStream, useIcm, validateImageData: true);

        Metafile metafile = image.Should().BeOfType<Metafile>().Subject;
        metafile.RawFormat.Should().Be(expectedFormat);
        MetafileHeader header = metafile.GetMetafileHeader();
        header.Type.Should().Be(expectedType);
        header.MetafileSize.Should().Be(expectedMetafileSize);
        metafile.Size.IsEmpty.Should().BeFalse();
        metafile.Size.Should().Be(reference.Size);
    }

    [Theory]
    [MemberData(nameof(ImageLoaders))]
    public void FromFileOrStream_AnimatedGif_SaveAsGifWritesOriginalBytes(ImageLoader loader)
    {
        // GDI+ cannot re-encode an animated GIF, so the loaders keep the original bytes of an animated GIF and
        // saving it back as GIF must reproduce the source exactly, with every frame.
        string path = Helpers.GetTestBitmapPath("animated-timer-1fps-repeat-2.gif");
        byte[] original = File.ReadAllBytes(path);

        using MemoryStream stream = new(original);
        using Image image = LoadImage(loader, path, stream);
        image.GetFrameCount(FrameDimension.Time).Should().BeGreaterThan(1);

        using MemoryStream saved = new();
        image.Save(saved, ImageFormat.Gif);
        saved.ToArray().Should().Equal(original);
    }

    public static IEnumerable<TheoryDataRow<string, int>> TruncatedHeader_TestData()
    {
        // Each prefix keeps the complete format signature of a valid image but ends partway through its header.
        yield return new("bitmap_173x183_indexed_8bit.bmp", 30);
        yield return new("nature24bits.gif", 10);
        yield return new("16x16_nonindexed_24bit.png", 20);
        yield return new("nature24bits.jpg", 10);
        yield return new("almogaver32bits.tif", 6);
    }

    [Theory]
    [MemberData(nameof(TruncatedHeader_TestData))]
    public void FromFile_TruncatedHeader_ThrowsExternalException(string fileName, int length)
    {
        // A file that starts like a supported image but is cut off inside its header must fail to load, with and
        // without embedded color management.
        byte[] bytes = File.ReadAllBytes(Helpers.GetTestBitmapPath(fileName))[..length];
        using var file = TempFile.Create(bytes);

        Assert.Throws<ExternalException>(() => Image.FromFile(file.Path));
        Assert.Throws<ExternalException>(() => Image.FromFile(file.Path, useEmbeddedColorManagement: false));
        Assert.Throws<ExternalException>(() => Image.FromFile(file.Path, useEmbeddedColorManagement: true));
    }

    [Theory]
    [MemberData(nameof(TruncatedHeader_TestData))]
    public void FromStream_TruncatedHeader_ThrowsArgumentException(string fileName, int length)
    {
        // Data that starts like a supported image but is cut off inside its header must be rejected by every stream
        // overload; skipping image data validation must not let an image without a complete header load.
        byte[] bytes = File.ReadAllBytes(Helpers.GetTestBitmapPath(fileName))[..length];
        using MemoryStream stream = new(bytes);

        foreach (ImageLoader loader in s_streamLoaders)
        {
            stream.Position = 0;
            AssertExtensions.Throws<ArgumentException>(null, () => LoadImage(loader, path: string.Empty, stream));
        }
    }

    public static IEnumerable<TheoryDataRow<ImageLoader, bool>> StreamLoaderValidation_TestData()
    {
        yield return new(ImageLoader.FromStream, true);
        yield return new(ImageLoader.FromStreamWithoutIcm, true);
        yield return new(ImageLoader.FromStreamWithIcm, true);
        yield return new(ImageLoader.FromStreamWithoutIcmValidated, true);
        yield return new(ImageLoader.FromStreamWithoutIcmUnvalidated, false);
        yield return new(ImageLoader.FromStreamWithIcmValidated, true);
        yield return new(ImageLoader.FromStreamWithIcmUnvalidated, false);
    }

    [Theory]
    [MemberData(nameof(StreamLoaderValidation_TestData))]
    public void FromStream_FirstPixelAccess_ReadsSourceStreamOnlyWhenNotValidated(ImageLoader loader, bool validatesImageData)
    {
        // Validating image data (which the overloads without a validateImageData argument do by default) decodes the
        // image while it is loaded. Without validation, decoding is deferred until the pixels are first used and reads
        // the caller's stream at that point, which is why the caller must keep the stream open for the lifetime of the
        // image. Either way, the decoded pixels must match a file load with the same color management setting.
        string path = Helpers.GetTestBitmapPath("bitmap_173x183_indexed_8bit.bmp");
        using Image reference = Image.FromFile(path, UsesEmbeddedColorManagement(loader));

        using ReadCountingStream stream = new(File.ReadAllBytes(path));
        using Image image = LoadImage(loader, path: string.Empty, stream);
        long bytesReadByLoad = stream.BytesRead;

        byte[] pixels = GetArgbPixels(image.Should().BeOfType<Bitmap>().Subject);

        long bytesReadByPixelAccess = stream.BytesRead - bytesReadByLoad;
        if (validatesImageData)
        {
            bytesReadByPixelAccess.Should().Be(0);
        }
        else
        {
            bytesReadByPixelAccess.Should().BeGreaterThan(0);
        }

        pixels.Should().Equal(GetArgbPixels(reference.Should().BeOfType<Bitmap>().Subject));
    }

    private sealed class ReadCountingStream(byte[] data) : MemoryStream(data)
    {
        public long BytesRead { get; private set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int read = base.Read(buffer, offset, count);
            BytesRead += read;
            return read;
        }

        public override int Read(Span<byte> buffer)
        {
            int read = base.Read(buffer);
            BytesRead += read;
            return read;
        }
    }

    private static Image LoadImage(ImageLoader loader, string path, Stream stream) => loader switch
    {
        ImageLoader.FromFile => Image.FromFile(path),
        ImageLoader.FromFileWithoutIcm => Image.FromFile(path, useEmbeddedColorManagement: false),
        ImageLoader.FromFileWithIcm => Image.FromFile(path, useEmbeddedColorManagement: true),
        ImageLoader.FromStream => Image.FromStream(stream),
        ImageLoader.FromStreamWithoutIcm => Image.FromStream(stream, useEmbeddedColorManagement: false),
        ImageLoader.FromStreamWithIcm => Image.FromStream(stream, useEmbeddedColorManagement: true),
        ImageLoader.FromStreamWithoutIcmValidated => Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true),
        ImageLoader.FromStreamWithoutIcmUnvalidated => Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: false),
        ImageLoader.FromStreamWithIcmValidated => Image.FromStream(stream, useEmbeddedColorManagement: true, validateImageData: true),
        ImageLoader.FromStreamWithIcmUnvalidated => Image.FromStream(stream, useEmbeddedColorManagement: true, validateImageData: false),
        _ => throw new ArgumentOutOfRangeException(nameof(loader))
    };

    private static bool IsStreamLoader(ImageLoader loader) => s_streamLoaders.Contains(loader);

    private static bool UsesEmbeddedColorManagement(ImageLoader loader) => loader
        is ImageLoader.FromFileWithIcm
        or ImageLoader.FromStreamWithIcm
        or ImageLoader.FromStreamWithIcmValidated
        or ImageLoader.FromStreamWithIcmUnvalidated;

    private static byte[] GetArgbPixels(Bitmap bitmap)
    {
        Rectangle bounds = new(Point.Empty, bitmap.Size);
        BitmapData data = bitmap.LockBits(bounds, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int rowLength = bounds.Width * 4;
            byte[] pixels = new byte[rowLength * bounds.Height];
            for (int y = 0; y < bounds.Height; y++)
            {
                Marshal.Copy(data.Scan0 + (y * data.Stride), pixels, y * rowLength, rowLength);
            }

            return pixels;
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    [Theory]
    [InlineData(PixelFormat.Format1bppIndexed, 1)]
    [InlineData(PixelFormat.Format4bppIndexed, 4)]
    [InlineData(PixelFormat.Format8bppIndexed, 8)]
    [InlineData(PixelFormat.Format16bppArgb1555, 16)]
    [InlineData(PixelFormat.Format16bppGrayScale, 16)]
    [InlineData(PixelFormat.Format16bppRgb555, 16)]
    [InlineData(PixelFormat.Format16bppRgb565, 16)]
    [InlineData(PixelFormat.Format24bppRgb, 24)]
    [InlineData(PixelFormat.Format32bppArgb, 32)]
    [InlineData(PixelFormat.Format32bppPArgb, 32)]
    [InlineData(PixelFormat.Format32bppRgb, 32)]
    [InlineData(PixelFormat.Format48bppRgb, 48)]
    [InlineData(PixelFormat.Format64bppArgb, 64)]
    [InlineData(PixelFormat.Format64bppPArgb, 64)]
    public void GetPixelFormatSize_ReturnsExpected(PixelFormat format, int expectedSize)
    {
        Assert.Equal(expectedSize, Image.GetPixelFormatSize(format));
    }

    [Theory]
    [InlineData(PixelFormat.Format16bppArgb1555, true)]
    [InlineData(PixelFormat.Format32bppArgb, true)]
    [InlineData(PixelFormat.Format32bppPArgb, true)]
    [InlineData(PixelFormat.Format64bppArgb, true)]
    [InlineData(PixelFormat.Format64bppPArgb, true)]
    [InlineData(PixelFormat.Format16bppGrayScale, false)]
    [InlineData(PixelFormat.Format16bppRgb555, false)]
    [InlineData(PixelFormat.Format16bppRgb565, false)]
    [InlineData(PixelFormat.Format1bppIndexed, false)]
    [InlineData(PixelFormat.Format24bppRgb, false)]
    [InlineData(PixelFormat.Format32bppRgb, false)]
    [InlineData(PixelFormat.Format48bppRgb, false)]
    [InlineData(PixelFormat.Format4bppIndexed, false)]
    [InlineData(PixelFormat.Format8bppIndexed, false)]
    public void IsAlphaPixelFormat_ReturnsExpected(PixelFormat format, bool expected)
    {
        Assert.Equal(expected, Image.IsAlphaPixelFormat(format));
    }

    public static IEnumerable<TheoryDataRow<ImageFormat, Guid[]>> GetEncoderParameterList_ReturnsExpected_TestData()
    {
        yield return new(
            ImageFormat.Tiff,
            new Guid[]
            {
                Encoder.Compression.Guid,
                Encoder.ColorDepth.Guid,
                Encoder.SaveFlag.Guid,
                new(unchecked((int)0xa219bbc9), unchecked(0x0a9d), unchecked(0x4005), [0xa3, 0xee, 0x3a, 0x42, 0x1b, 0x8b, 0xb0, 0x6c]) /* Encoder.SaveAsCmyk.Guid */
            }
        );

#if !NETFRAMEWORK
        // NetFX doesn't support pointer-type encoder parameters, and doesn't define Encoder.ImageItems. Skip this test
        // on NetFX.
        yield return new(
            ImageFormat.Jpeg,
            new Guid[]
            {
                Encoder.Transformation.Guid,
                Encoder.Quality.Guid,
                Encoder.LuminanceTable.Guid,
                Encoder.ChrominanceTable.Guid,
                Encoder.ImageItems.Guid
            }
        );

        // GIF consumes multi-frame image items and the save flag; PNG only consumes image items.
        yield return new(ImageFormat.Gif, [Encoder.ImageItems.Guid, Encoder.SaveFlag.Guid]);
        yield return new(ImageFormat.Png, [Encoder.ImageItems.Guid]);
#endif
    }

    [Theory]
    [MemberData(nameof(GetEncoderParameterList_ReturnsExpected_TestData))]
    public void GetEncoderParameterList_ReturnsExpected(ImageFormat format, Guid[] expectedParameters)
    {
        if (PlatformDetection.IsNetFramework)
        {
            Assert.Skip("This is a known bug for .NET Framework");
        }

        ImageCodecInfo[] codecs = ImageCodecInfo.GetImageEncoders();
        ImageCodecInfo codec = codecs.Single(c => c.FormatID == format.Guid);

        using Bitmap bitmap = new(1, 1);
        EncoderParameters paramList = bitmap.GetEncoderParameterList(codec.Clsid);

        Assert.Equal(
            expectedParameters,
            paramList.Param.Select(p => p.Encoder.Guid));
    }

    [Fact]
    public void GetEncoderParameterList_Bmp_ThrowsNotImplementedException()
    {
        // The BMP encoder exposes no parameter categories; GDI+ reports that as not implemented rather than an empty list.
        ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders().Single(c => c.FormatID == ImageFormat.Bmp.Guid);
        using Bitmap bitmap = new(1, 1);

        Action action = () => bitmap.GetEncoderParameterList(codec.Clsid);

        action.Should().Throw<NotImplementedException>();
    }

    public static TheoryData<ImageFormat, Guid> Save_CategoryNotConsumedByCodec_TestData => new()
    {
        { ImageFormat.Bmp, Encoder.Quality.Guid },
        { ImageFormat.Png, Encoder.Quality.Guid },
        { ImageFormat.Png, Guid.Empty },
        { ImageFormat.Gif, Encoder.Compression.Guid },
        { ImageFormat.Jpeg, Encoder.Compression.Guid },
        { ImageFormat.Jpeg, new Guid("5f2e6a3c-7d41-4b8e-9a0c-1e2f3a4b5c6d") },
        { ImageFormat.Tiff, Encoder.Quality.Guid },
        { ImageFormat.Tiff, Encoder.ScanMethod.Guid }
    };

    [Theory]
    [MemberData(nameof(Save_CategoryNotConsumedByCodec_TestData))]
    public void Save_CategoryNotConsumedByCodec_IsIgnored(ImageFormat format, Guid category)
    {
        // A codec silently ignores a parameter whose category it does not consume (another codec's category, an
        // arbitrary identifier or Guid.Empty): the encoded bytes match a save without any parameters.
        ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders().Single(c => c.FormatID == format.Guid);
        using Bitmap bitmap = new(4, 4);
        bitmap.SetPixel(1, 2, Color.Red);

        using MemoryStream expected = new();
        bitmap.Save(expected, codec, encoderParams: null);
        expected.Length.Should().BeGreaterThan(0);

        using EncoderParameters parameters = new(1);
        parameters.Param[0] = new EncoderParameter(new Encoder(category), 0L);
        using MemoryStream actual = new();
        bitmap.Save(actual, codec, parameters);

        actual.ToArray().Should().Equal(expected.ToArray());
    }

    public static TheoryData<ImageFormat, Guid> Save_ConsumedCategoryWithUnsupportedValue_TestData => new()
    {
        { ImageFormat.Jpeg, Encoder.LuminanceTable.Guid },
        { ImageFormat.Jpeg, Encoder.ChrominanceTable.Guid },
        { ImageFormat.Jpeg, Encoder.ImageItems.Guid },
        { ImageFormat.Gif, Encoder.ImageItems.Guid },
        { ImageFormat.Png, Encoder.ImageItems.Guid },
        { ImageFormat.Tiff, Encoder.Compression.Guid },
        { ImageFormat.Tiff, Encoder.ColorDepth.Guid }
    };

    [Theory]
    [MemberData(nameof(Save_ConsumedCategoryWithUnsupportedValue_TestData))]
    public void Save_ConsumedCategoryWithUnsupportedValue_ThrowsArgumentException(ImageFormat format, Guid category)
    {
        // A codec validates the categories it consumes: a single long value of 0 is not a valid luminance or
        // chrominance table, image item pointer, TIFF compression or TIFF color depth, so the save is rejected.
        ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders().Single(c => c.FormatID == format.Guid);
        using Bitmap bitmap = new(4, 4);
        using EncoderParameters parameters = new(1);
        parameters.Param[0] = new EncoderParameter(new Encoder(category), 0L);
        using MemoryStream stream = new();

        Action action = () => bitmap.Save(stream, codec, parameters);

        action.Should().ThrowExactly<ArgumentException>();
    }

    [Fact]
    public void Save_InvalidDirectory_ThrowsDirectoryNotFoundException()
    {
        using Bitmap bitmap = new(1, 1);
        string badTarget = Path.Join("NoSuchDirectory", "NoSuchFile");
        AssertExtensions.Throws<DirectoryNotFoundException>(() => bitmap.Save(badTarget), $"The directory NoSuchDirectory of the filename {badTarget} does not exist.");
    }

    // Regression test for https://github.com/dotnet/winforms/issues/14884.    //
    // ImageCodecInfoHelper caches the encoder CLSIDs in a static array field (s_encoders). The cache used to be
    // published (assigned to the static field) before its elements were populated, so a thread that was still in
    // the middle of filling the array in could race with another thread that observed the non-null, but not yet
    // fully populated, array. The racing thread would see (Guid.Empty, Guid.Empty) entries and Image.Save would
    // then throw ArgumentNullException for the "encoder" parameter, even though a valid encoder exists.

    [Fact]
    public void GetEncoderClsid_ConcurrentAccess_NeverReturnsEmptyGuidForKnownFormat()
    {
        Guid expectedPngEncoder = ImageCodecInfo.GetImageEncoders().Single(codec => codec.FormatID == ImageFormat.Png.Guid).Clsid;

        for (int iteration = 0; iteration < 10; iteration++)
        {
            // Force the helper to rebuild its cache from scratch on the next access so this test exercises the
            // publish-before-populate race on every iteration, rather than relying on the cache already
            // populated by a prior test.
            ResetEncoderCache();

            ConcurrentBag<Guid> results = [];
            Parallel.For(0, Environment.ProcessorCount * 4, _ => results.Add(ImageCodecInfoHelper.GetEncoderClsid(ImageFormat.Png.Guid)));

            Assert.All(results, actualEncoder => Assert.Equal(expectedPngEncoder, actualEncoder));
        }
    }

    // Regression test for https://github.com/dotnet/winforms/issues/14884. Mirrors the reproduction from the
    // issue: multiple threads saving different bitmaps concurrently used to intermittently fail with
    // "System.ArgumentNullException : Value cannot be null. (Parameter 'encoder')".
    [Fact]
    public void Save_ConcurrentThreads_DoesNotThrowArgumentNullException()
    {
        ResetEncoderCache();

        Bitmap[] bitmaps = [.. Enumerable.Range(0, 10).Select(_ => new Bitmap(16, 16))];
        try
        {
            Parallel.ForEach(bitmaps, bitmap =>
            {
                using MemoryStream stream = new();
                bitmap.Save(stream, ImageFormat.Png);
            });
        }
        finally
        {
            foreach (Bitmap bitmap in bitmaps)
            {
                bitmap.Dispose();
            }
        }
    }

    private static void ResetEncoderCache()
    {
        FieldInfo field = typeof(ImageCodecInfoHelper).GetField("s_encoders", BindingFlags.Static | BindingFlags.NonPublic)!;
        field.SetValue(null, null);
    }

    [Fact]
    public unsafe void FromStream_NativeMetafile()
    {
        // Create a memory metafile from the screen DC
        HDC hdc = PInvokeCore.CreateEnhMetaFile(HDC.Null, default, null, default(PCWSTR));
        using CreatePenScope pen = new(Color.Red);
        using SelectObjectScope penScope = new(hdc, pen);
        PInvokeCore.Rectangle(hdc, 10, 10, 100, 100);
        HENHMETAFILE hemf = PInvokeCore.CloseEnhMetaFile(hdc);

        uint length = PInvokeCore.GetEnhMetaFileBits(hemf, 0, null);
        byte[] buffer = new byte[length];
        length = PInvokeCore.GetEnhMetaFileBits(hemf, buffer);
        PInvokeCore.DeleteEnhMetaFile(hemf);

        MemoryStream stream = new(buffer);
        using Image image = Image.FromStream(stream);
        image.Size.Should().Be(new Size(90, 90));

        // The stream must be at the beginning for WMF/EMF
        stream.Position = 10;
        Action action = () => Image.FromStream(stream);
        action.Should().Throw<ArgumentException>();

        // https://github.com/dotnet/winforms/issues/12951
        stream.Position = 0;
        using Image image2 = Image.FromStream(new NonSeekableStreamWrapper(stream));
    }

    public class NonSeekableStreamWrapper : Stream
    {
        private readonly Stream _innerStream;

        public NonSeekableStreamWrapper(Stream innerStream) =>
            _innerStream = innerStream ?? throw new ArgumentNullException(nameof(innerStream));

        public override bool CanRead => _innerStream.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => _innerStream.CanWrite;
        public override long Length => throw new NotSupportedException("This stream does not support seeking.");
        public override long Position
        {
            get => throw new NotSupportedException("This stream does not support seeking.");
            set => throw new NotSupportedException("This stream does not support seeking.");
        }

        public override void Flush() => _innerStream.Flush();

        public override int Read(byte[] buffer, int offset, int count) => _innerStream.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException("This stream does not support seeking.");

        public override void SetLength(long value) => _innerStream.SetLength(value);

        public override void Write(byte[] buffer, int offset, int count) => _innerStream.Write(buffer, offset, count);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _innerStream.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
