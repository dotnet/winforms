// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Buffers.Binary;
using System.ComponentModel.Design.Serialization;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.DotNet.RemoteExecutor;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;

namespace System.ComponentModel.TypeConverterTests;

// On IoT: "Unable to find an entry point named 'CreateIconFromResourceEx'"
[ConditionalClass(typeof(PlatformDetection), nameof(PlatformDetection.IsNotWindowsIoTCore))]
public class IconConverterTest
{
    private readonly Icon _icon;
    private readonly IconConverter _icoConv;
    private readonly IconConverter _icoConvFrmTD;
    private readonly string _iconStr;
    private readonly byte[] _iconBytes;

    public IconConverterTest()
    {
        _icon = new Icon(Path.Join("bitmaps", "TestIcon.ico"));
        _iconStr = _icon.ToString();

        using (MemoryStream destStream = new())
        {
            _icon.Save(destStream);
            _iconBytes = destStream.ToArray();
        }

        _icoConv = new IconConverter();
        _icoConvFrmTD = (IconConverter)TypeDescriptor.GetConverter(_icon);
    }

    [Fact]
    public void TestCanConvertFrom()
    {
        Assert.True(_icoConv.CanConvertFrom(typeof(byte[])), "byte[] (no context)");
        Assert.True(_icoConv.CanConvertFrom(null, typeof(byte[])), "byte[]");
        Assert.True(_icoConv.CanConvertFrom(null, _iconBytes.GetType()), "_iconBytes.GetType()");
        Assert.False(_icoConv.CanConvertFrom(null, typeof(string)), "string");
        Assert.False(_icoConv.CanConvertFrom(null, typeof(Rectangle)), "Rectangle");
        Assert.False(_icoConv.CanConvertFrom(null, typeof(Point)), "Point");
        Assert.False(_icoConv.CanConvertFrom(null, typeof(PointF)), "PointF");
        Assert.False(_icoConv.CanConvertFrom(null, typeof(Size)), "Size");
        Assert.False(_icoConv.CanConvertFrom(null, typeof(SizeF)), "SizeF");
        Assert.False(_icoConv.CanConvertFrom(null, typeof(object)), "object");
        Assert.False(_icoConv.CanConvertFrom(null, typeof(int)), "int");
        Assert.False(_icoConv.CanConvertFrom(null, typeof(Metafile)), "Metafile");
        Assert.False(_icoConv.CanConvertFrom(null, typeof(Icon)), "Icon");
        Assert.False(_icoConv.CanConvertFrom(null, typeof(Image)), "Image");
        Assert.False(_icoConv.CanConvertFrom(null, typeof(InstanceDescriptor)), "InstanceDescriptor");

        Assert.True(_icoConvFrmTD.CanConvertFrom(typeof(byte[])), "TD byte[] (no context)");
        Assert.True(_icoConvFrmTD.CanConvertFrom(null, typeof(byte[])), "TD byte[]");
        Assert.True(_icoConvFrmTD.CanConvertFrom(null, _iconBytes.GetType()), "TD _iconBytes.GetType()");
        Assert.False(_icoConvFrmTD.CanConvertFrom(null, typeof(string)), "TD string");
        Assert.False(_icoConvFrmTD.CanConvertFrom(null, typeof(Rectangle)), "TD Rectangle");
        Assert.False(_icoConvFrmTD.CanConvertFrom(null, typeof(Point)), "TD Point");
        Assert.False(_icoConvFrmTD.CanConvertFrom(null, typeof(PointF)), "TD PointF");
        Assert.False(_icoConvFrmTD.CanConvertFrom(null, typeof(Size)), "TD Size");
        Assert.False(_icoConvFrmTD.CanConvertFrom(null, typeof(SizeF)), "TD SizeF");
        Assert.False(_icoConvFrmTD.CanConvertFrom(null, typeof(object)), "TD object");
        Assert.False(_icoConvFrmTD.CanConvertFrom(null, typeof(int)), "TD int");
        Assert.False(_icoConvFrmTD.CanConvertFrom(null, typeof(Metafile)), "TD Metafile");
    }

    [Fact]
    public void TestCanConvertTo()
    {
        Assert.True(_icoConv.CanConvertTo(typeof(string)), "string (no context)");
        Assert.True(_icoConv.CanConvertTo(null, typeof(string)), "string");
        Assert.True(_icoConv.CanConvertTo(null, _iconStr.GetType()), "_iconStr.GetType()");
        Assert.True(_icoConv.CanConvertTo(typeof(byte[])), "byte[] (no context)");
        Assert.True(_icoConv.CanConvertTo(null, typeof(byte[])), "byte[]");
        Assert.True(_icoConv.CanConvertTo(null, _iconBytes.GetType()), "_iconBytes.GetType()");
        Assert.True(_icoConv.CanConvertTo(typeof(Image)), "Image (no context)");
        Assert.True(_icoConv.CanConvertTo(null, typeof(Image)), "Image");
        Assert.True(_icoConv.CanConvertTo(typeof(Bitmap)), "Bitmap (no context)");
        Assert.True(_icoConv.CanConvertTo(null, typeof(Bitmap)), "Bitmap");
        Assert.False(_icoConv.CanConvertTo(null, typeof(Rectangle)), "Rectangle");
        Assert.False(_icoConv.CanConvertTo(null, typeof(Point)), "Point");
        Assert.False(_icoConv.CanConvertTo(null, typeof(PointF)), "PointF");
        Assert.False(_icoConv.CanConvertTo(null, typeof(Size)), "Size");
        Assert.False(_icoConv.CanConvertTo(null, typeof(SizeF)), "SizeF");
        Assert.False(_icoConv.CanConvertTo(null, typeof(object)), "object");
        Assert.False(_icoConv.CanConvertTo(null, typeof(int)), "int");
        Assert.False(_icoConv.CanConvertTo(null, typeof(InstanceDescriptor)), "InstanceDescriptor");
        Assert.False(_icoConv.CanConvertTo(null, typeof(Icon)), "Icon");
        Assert.False(_icoConv.CanConvertTo(null, null), "null");

        Assert.True(_icoConvFrmTD.CanConvertTo(typeof(string)), "TD string (no context)");
        Assert.True(_icoConvFrmTD.CanConvertTo(null, typeof(string)), "TD string");
        Assert.True(_icoConvFrmTD.CanConvertTo(null, _iconStr.GetType()), "TD _iconStr.GetType()");
        Assert.True(_icoConvFrmTD.CanConvertTo(typeof(byte[])), "TD byte[] (no context)");
        Assert.True(_icoConvFrmTD.CanConvertTo(null, typeof(byte[])), "TD byte[]");
        Assert.True(_icoConvFrmTD.CanConvertTo(null, _iconBytes.GetType()), "TD _iconBytes.GetType()");
        Assert.True(_icoConvFrmTD.CanConvertTo(typeof(Image)), "TD Image (no context)");
        Assert.True(_icoConvFrmTD.CanConvertTo(null, typeof(Image)), "TD Image");
        Assert.True(_icoConvFrmTD.CanConvertTo(typeof(Bitmap)), "TD Bitmap (no context)");
        Assert.True(_icoConvFrmTD.CanConvertTo(null, typeof(Bitmap)), "TD Bitmap");
        Assert.False(_icoConvFrmTD.CanConvertTo(null, typeof(Rectangle)), "TD Rectangle");
        Assert.False(_icoConvFrmTD.CanConvertTo(null, typeof(Point)), "TD Point");
        Assert.False(_icoConvFrmTD.CanConvertTo(null, typeof(PointF)), "TD PointF");
        Assert.False(_icoConvFrmTD.CanConvertTo(null, typeof(Size)), "TD Size");
        Assert.False(_icoConvFrmTD.CanConvertTo(null, typeof(SizeF)), "TD SizeF");
        Assert.False(_icoConvFrmTD.CanConvertTo(null, typeof(object)), "TD object");
        Assert.False(_icoConvFrmTD.CanConvertTo(null, typeof(int)), "TD int");
    }

    [Fact]
    public void TestConvertFrom()
    {
        Icon newIcon = (Icon)_icoConv.ConvertFrom(null, CultureInfo.InvariantCulture, _iconBytes);

        Assert.Equal(_icon.Height, newIcon.Height);
        Assert.Equal(_icon.Width, newIcon.Width);

        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertFrom("System.Drawing.String"));
        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertFrom(null, CultureInfo.InvariantCulture, "System.Drawing.String"));
        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertFrom(null, CultureInfo.InvariantCulture, new Bitmap(20, 20)));
        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertFrom(null, CultureInfo.InvariantCulture, new Point(10, 10)));
        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertFrom(null, CultureInfo.InvariantCulture, new SizeF(10, 10)));
        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertFrom(null, CultureInfo.InvariantCulture, new object()));

        newIcon = (Icon)_icoConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, _iconBytes);

        Assert.Equal(_icon.Height, newIcon.Height);
        Assert.Equal(_icon.Width, newIcon.Width);

        Assert.Throws<NotSupportedException>(() => _icoConvFrmTD.ConvertFrom("System.Drawing.String"));
        Assert.Throws<NotSupportedException>(() => _icoConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, "System.Drawing.String"));
        Assert.Throws<NotSupportedException>(() => _icoConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, new Bitmap(20, 20)));
        Assert.Throws<NotSupportedException>(() => _icoConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, new Point(10, 10)));
        Assert.Throws<NotSupportedException>(() => _icoConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, new SizeF(10, 10)));
        Assert.Throws<NotSupportedException>(() => _icoConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, new object()));
    }

    [Fact]
    public void TestConvertTo()
    {
        Assert.Equal(_iconStr, (string)_icoConv.ConvertTo(null, CultureInfo.InvariantCulture, _icon, typeof(string)));
        Assert.Equal(_iconStr, (string)_icoConv.ConvertTo(_icon, typeof(string)));

        byte[] newIconBytes = (byte[])_icoConv.ConvertTo(null, CultureInfo.InvariantCulture, _icon, _iconBytes.GetType());
        Assert.Equal(_iconBytes, newIconBytes);

        newIconBytes = (byte[])_icoConv.ConvertTo(_icon, _iconBytes.GetType());
        Assert.Equal(_iconBytes, newIconBytes);

        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertTo(null, CultureInfo.InvariantCulture, _icon, typeof(Rectangle)));
        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertTo(null, CultureInfo.InvariantCulture, _icon, _icon.GetType()));
        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertTo(null, CultureInfo.InvariantCulture, _icon, typeof(Size)));
        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertTo(null, CultureInfo.InvariantCulture, _icon, typeof(Point)));
        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertTo(null, CultureInfo.InvariantCulture, _icon, typeof(Metafile)));
        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertTo(null, CultureInfo.InvariantCulture, _icon, typeof(object)));
        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertTo(null, CultureInfo.InvariantCulture, _icon, typeof(int)));

        Assert.Equal(_iconStr, (string)_icoConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _icon, typeof(string)));
        Assert.Equal(_iconStr, (string)_icoConvFrmTD.ConvertTo(_icon, typeof(string)));

        newIconBytes = (byte[])_icoConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _icon, _iconBytes.GetType());
        Assert.Equal(_iconBytes, newIconBytes);

        newIconBytes = (byte[])_icoConvFrmTD.ConvertTo(_icon, _iconBytes.GetType());
        Assert.Equal(_iconBytes, newIconBytes);

        Assert.Throws<NotSupportedException>(() => _icoConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _icon, typeof(Rectangle)));
        Assert.Throws<NotSupportedException>(() => _icoConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _icon, _icon.GetType()));
        Assert.Throws<NotSupportedException>(() => _icoConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _icon, typeof(Size)));
        Assert.Throws<NotSupportedException>(() => _icoConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _icon, typeof(Point)));
        Assert.Throws<NotSupportedException>(() => _icoConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _icon, typeof(Metafile)));
        Assert.Throws<NotSupportedException>(() => _icoConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _icon, typeof(object)));
        Assert.Throws<NotSupportedException>(() => _icoConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _icon, typeof(int)));

        using (new ThreadCultureChange(CultureInfo.CreateSpecificCulture("fr-FR"), CultureInfo.InvariantCulture))
        {
            Assert.Equal("(none)", (string)_icoConv.ConvertTo(null, typeof(string)));
            Assert.Equal("(none)", (string)_icoConv.ConvertTo(null, CultureInfo.CreateSpecificCulture("ru-RU"), null, typeof(string)));

            Assert.Equal("(none)", (string)_icoConvFrmTD.ConvertTo(null, typeof(string)));
            Assert.Equal("(none)", (string)_icoConvFrmTD.ConvertTo(null, CultureInfo.CreateSpecificCulture("de-DE"), null, typeof(string)));
        }
    }

    // Converting an icon loaded at an explicit size to Image or Bitmap must produce a new 32bpp ARGB bitmap
    // of that size whose pixels, including per-pixel alpha, exactly match the selected 32bpp icon image in
    // the file. The bitmap must not share native state with the icon: it remains usable after the icon is
    // disposed, and the icon remains usable after the conversion.
    [Theory]
    [InlineData("48x48_multiple_entries_32bit.ico", 16, 16, typeof(Image))]
    [InlineData("48x48_multiple_entries_32bit.ico", 32, 32, typeof(Image))]
    [InlineData("48x48_multiple_entries_32bit.ico", 48, 48, typeof(Image))]
    [InlineData("48x48_multiple_entries_32bit.ico", 16, 16, typeof(Bitmap))]
    [InlineData("48x48_multiple_entries_32bit.ico", 32, 32, typeof(Bitmap))]
    [InlineData("48x48_multiple_entries_32bit.ico", 48, 48, typeof(Bitmap))]
    [InlineData("10x16_one_entry_32bit.ico", 10, 16, typeof(Image))]
    [InlineData("10x16_one_entry_32bit.ico", 11, 22, typeof(Bitmap))]
    public void ConvertTo_ImageOrBitmap_ReturnsIndependentArgbBitmapMatchingIconImage(string fileName, int width, int height, Type destinationType)
    {
        string path = Helpers.GetTestBitmapPath(fileName);
        byte[] fileBytes = File.ReadAllBytes(path);
        int imageOffset = GetIconImageOffset(fileBytes, width, height);

        Bitmap bitmap;
        using (Icon icon = new(path, width, height))
        {
            object converted = _icoConv.ConvertTo(null, CultureInfo.InvariantCulture, icon, destinationType);
            bitmap = Assert.IsType<Bitmap>(converted);

            using Bitmap second = (Bitmap)_icoConv.ConvertTo(icon, destinationType);
            Assert.NotSame(bitmap, second);

            // An icon created from a handle has no file data, so its size is read from the native icon with
            // GetIconInfo. This proves the source icon's native handle is still valid after the conversions.
            using Icon fromHandle = Icon.FromHandle(icon.Handle);
            Assert.Equal(new Size(width, height), fromHandle.Size);
            Assert.Equal(fileBytes, (byte[])_icoConv.ConvertTo(icon, typeof(byte[])));
        }

        using (bitmap)
        {
            Assert.Equal(new Size(width, height), bitmap.Size);
            Assert.Equal(PixelFormat.Format32bppArgb, bitmap.PixelFormat);

            bool hasTranslucentPixel = false;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Color expected = GetIconImagePixel(fileBytes, imageOffset, width, height, x, y);
                    Assert.Equal(expected.ToArgb(), bitmap.GetPixel(x, y).ToArgb());
                    hasTranslucentPixel |= expected.A is > 0 and < 255;
                }
            }

            // Guards the fixture: the image must contain partial alpha for the comparison to prove alpha is preserved.
            Assert.True(hasTranslucentPixel);
        }
    }

    // Converting an icon to a byte array must preserve the complete original icon file, including the images
    // that were not selected when the icon was loaded, and those bytes must convert back to an icon that
    // serializes to the same bytes. Every image in the converted bytes, including 256x256 images (stored
    // in the directory with a zero width and height, either PNG-compressed or as a bitmap), must still convert
    // to an icon and a bitmap of its full size. Each image is converted as its own single-image icon, so the
    // check does not depend on how Icon picks among several images for a requested size.
    [Theory]
    [InlineData("48x48_multiple_entries_32bit.ico", 16, 3, false)]
    [InlineData("48x48_multiple_entries_4bit.ico", 48, 3, false)]
    [InlineData("256x256_seven_entries_multiple_bits.ico", 24, 7, true)]
    [InlineData("256x256_two_entries_multiple_bits.ico", 48, 2, true)]
    [InlineData("256x256_one_entry_32bit.ico", 256, 1, true)]
    public void ConvertTo_ByteArray_PreservesAllIconImagesAndRoundTrips(string fileName, int size, int imageCount, bool has256Image)
    {
        string path = Helpers.GetTestBitmapPath(fileName);
        byte[] fileBytes = File.ReadAllBytes(path);

        using Icon icon = new(path, size, size);
        Assert.Equal(new Size(size, size), icon.Size);
        byte[] converted = Assert.IsType<byte[]>(_icoConv.ConvertTo(icon, typeof(byte[])));
        Assert.Equal(fileBytes, converted);

        using Icon roundTripped = Assert.IsType<Icon>(_icoConv.ConvertFrom(converted));
        Assert.NotSame(icon, roundTripped);
        Assert.Equal(fileBytes, (byte[])_icoConv.ConvertTo(roundTripped, typeof(byte[])));

        // Guards the fixture and the image extraction: every image is checked, including a 256x256 image where expected.
        List<(byte[] Data, Size Size)> images = [.. GetSingleImageIcons(converted)];
        Assert.Equal(imageCount, images.Count);
        Assert.Equal(has256Image, images.Exists(image => image.Size == new Size(256, 256)));

        foreach ((byte[] imageData, Size imageSize) in images)
        {
            using Icon image = Assert.IsType<Icon>(_icoConv.ConvertFrom(imageData));
            Assert.Equal(imageSize, image.Size);
            Assert.Equal(imageData, (byte[])_icoConv.ConvertTo(image, typeof(byte[])));

            using Bitmap bitmap = Assert.IsType<Bitmap>(_icoConv.ConvertTo(image, typeof(Bitmap)));
            Assert.Equal(imageSize, bitmap.Size);
        }
    }

    // Converting a 256x256 icon image that is stored PNG-compressed to Image or Bitmap must produce a 256x256
    // 32bpp ARGB bitmap whose pixels, including partial alpha, match the stored PNG image. The bitmap must
    // remain usable after the icon is disposed.
    [Theory]
    [InlineData(typeof(Image))]
    [InlineData(typeof(Bitmap))]
    public void ConvertTo_ImageOrBitmap_PngCompressed256Image_PreservesSizeAndAlpha(Type destinationType)
    {
        byte[] fileBytes = File.ReadAllBytes(Helpers.GetTestBitmapPath("256x256_seven_entries_multiple_bits.ico"));
        (byte[] imageData, Size imageSize) = Assert.Single(GetSingleImageIcons(fileBytes), image => image.Size == new Size(256, 256));

        // The single-image icon data has a 22-byte header and directory, followed by the PNG image.
        using Bitmap expected = new(new MemoryStream(imageData, 22, imageData.Length - 22));
        Assert.Equal(imageSize, expected.Size);

        Bitmap bitmap;
        using (Icon icon = Assert.IsType<Icon>(_icoConv.ConvertFrom(null, CultureInfo.InvariantCulture, imageData)))
        {
            Assert.Equal(imageSize, icon.Size);
            bitmap = Assert.IsType<Bitmap>(_icoConv.ConvertTo(icon, destinationType));
        }

        using (bitmap)
        {
            Assert.Equal(imageSize, bitmap.Size);
            Assert.Equal(PixelFormat.Format32bppArgb, bitmap.PixelFormat);

            bool hasTranslucentPixel = false;
            for (int y = 0; y < imageSize.Height; y++)
            {
                for (int x = 0; x < imageSize.Width; x++)
                {
                    Color expectedPixel = expected.GetPixel(x, y);
                    Assert.Equal(expectedPixel.ToArgb(), bitmap.GetPixel(x, y).ToArgb());
                    hasTranslucentPixel |= expectedPixel.A is > 0 and < 255;
                }
            }

            // Guards the fixture: the image must contain partial alpha for the comparison to prove alpha is preserved.
            Assert.True(hasTranslucentPixel);
        }
    }

    // Converting a 256x256 icon image that is stored as an 8bpp bitmap with a transparency (AND) mask to Image
    // or Bitmap must produce a 256x256 bitmap in which every pixel the mask marks as transparent is fully
    // transparent and every other pixel is fully opaque, so the transparency of the full-size image is preserved.
    // The fixture's masked pixels are all black, so one unmasked pixel is recolored to the same black palette entry
    // to prove transparency comes from the mask rather than from treating black as transparent.
    [Theory]
    [InlineData(typeof(Image))]
    [InlineData(typeof(Bitmap))]
    public void ConvertTo_ImageOrBitmap_Bitmap256Image_PreservesSizeAndTransparencyMask(Type destinationType)
    {
        const int Size256 = 256;
        const int HeaderAndEntrySize = 6 + 16;
        const int MaskStride = ((Size256 + 31) / 32) * 4;

        byte[] fileBytes = File.ReadAllBytes(Helpers.GetTestBitmapPath("256x256_two_entries_multiple_bits.ico"));
        (byte[] imageData, Size imageSize) = Assert.Single(GetSingleImageIcons(fileBytes), image => image.Size == new Size(Size256, Size256));

        // The image is a BITMAPINFOHEADER, a color table, 8bpp color rows and then 1bpp mask rows, all bottom-up.
        Span<byte> dib = imageData.AsSpan(HeaderAndEntrySize);
        Assert.Equal(8, BinaryPrimitives.ReadUInt16LittleEndian(dib[14..]));
        int colorCount = BinaryPrimitives.ReadInt32LittleEndian(dib[32..]) is int used and > 0 ? used : 256;
        int pixelOffset = 40 + (colorCount * 4);
        int maskOffset = pixelOffset + (Size256 * Size256);
        Assert.Equal(dib.Length, maskOffset + (MaskStride * Size256));

        int PixelIndexOffset(int x, int y) => pixelOffset + ((Size256 - 1 - y) * Size256) + x;
        bool IsMasked(ReadOnlySpan<byte> data, int x, int y) =>
            (data[maskOffset + ((Size256 - 1 - y) * MaskStride) + (x / 8)] & (0x80 >> (x % 8))) != 0;

        Point masked = new(-1, -1);
        Point recolored = new(-1, -1);
        for (int i = 0; i < Size256 * Size256 && (masked.X < 0 || recolored.X < 0); i++)
        {
            int x = i % Size256;
            int y = i / Size256;
            if (IsMasked(dib, x, y))
            {
                masked = masked.X < 0 ? new(x, y) : masked;
            }
            else
            {
                recolored = recolored.X < 0 ? new(x, y) : recolored;
            }
        }

        // Guards the fixture: the mask must contain both transparent and opaque pixels, and the transparent
        // pixels must use a black palette entry.
        Assert.True(masked.X >= 0 && recolored.X >= 0);
        byte blackIndex = dib[PixelIndexOffset(masked.X, masked.Y)];
        Assert.Equal(0, dib[40 + (blackIndex * 4)] | dib[40 + (blackIndex * 4) + 1] | dib[40 + (blackIndex * 4) + 2]);
        dib[PixelIndexOffset(recolored.X, recolored.Y)] = blackIndex;

        Bitmap bitmap;
        using (Icon icon = Assert.IsType<Icon>(_icoConv.ConvertFrom(null, CultureInfo.InvariantCulture, imageData)))
        {
            Assert.Equal(imageSize, icon.Size);
            bitmap = Assert.IsType<Bitmap>(_icoConv.ConvertTo(icon, destinationType));
        }

        using (bitmap)
        {
            Assert.Equal(imageSize, bitmap.Size);

            for (int y = 0; y < Size256; y++)
            {
                for (int x = 0; x < Size256; x++)
                {
                    Assert.Equal(IsMasked(dib, x, y) ? 0 : 255, bitmap.GetPixel(x, y).A);
                }
            }

            Assert.Equal(Color.Black.ToArgb(), bitmap.GetPixel(recolored.X, recolored.Y).ToArgb());
        }
    }

    public static TheoryData<byte[], Type> MalformedIconData => new()
    {
        // No data, or not enough data for the icon directory header.
        { [], typeof(ArgumentException) },
        { [0, 0, 1, 0], typeof(ArgumentException) },

        // Invalid directory header: reserved field set, cursor resource type, no images.
        { CreateIconData(reserved: 1), typeof(ArgumentException) },
        { CreateIconData(type: 2), typeof(ArgumentException) },
        { CreateIconData(count: 0, entries: []), typeof(ArgumentException) },

        // The directory declares more entries than the data contains.
        { CreateIconData(count: 1, entries: [], imageBytes: 0), typeof(ArgumentException) },
        { CreateIconData(count: 2, imageBytes: 0), typeof(ArgumentException) },

        // The image lies outside of the data, or its offset cannot be represented.
        { CreateIconData(bytesInRes: 100, imageBytes: 10), typeof(ArgumentException) },
        { CreateIconData(imageOffset: 0x8000_0000), typeof(ArgumentException) },

        // The image length cannot be represented, or the image data cannot be read by Windows.
        { CreateIconData(bytesInRes: 0x8000_0000), typeof(Win32Exception) },
        { CreateIconData(bytesInRes: 40, imageBytes: 40), typeof(Win32Exception) },
    };

    // Malformed or truncated icon data must be rejected with a specific exception rather than producing
    // an icon, for both the directly created converter and the converter obtained from TypeDescriptor.
    [Theory]
    [MemberData(nameof(MalformedIconData))]
    public void ConvertFrom_MalformedIconData_Throws(byte[] data, Type expectedExceptionType)
    {
        Assert.Throws(expectedExceptionType, () => _icoConv.ConvertFrom(null, CultureInfo.InvariantCulture, data));
        Assert.Throws(expectedExceptionType, () => _icoConvFrmTD.ConvertFrom(data));
    }

    // A null value has no supported source type and must be rejected as unsupported.
    [Fact]
    public void ConvertFrom_NullValue_ThrowsNotSupportedException()
    {
        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertFrom(null, CultureInfo.InvariantCulture, null));
        Assert.Throws<NotSupportedException>(() => _icoConvFrmTD.ConvertFrom(null));
    }

    public static TheoryData<object, Type> NonIconValues => new()
    {
        { "icon", typeof(string) },
        { new object(), typeof(string) },
        { new byte[] { 0, 0, 1, 0 }, typeof(byte[]) },
        { "icon", typeof(byte[]) },
        { 1, typeof(Image) },
        { "icon", typeof(Bitmap) },
        { null, typeof(byte[]) },
        { null, typeof(Image) },
        { null, typeof(Bitmap) },
    };

    // Only Icon values can be converted to byte arrays, images and strings (with null mapping only to the
    // "(none)" string). Other values, even for supported destination types, must be rejected.
    [Theory]
    [MemberData(nameof(NonIconValues))]
    public void ConvertTo_ValueThatIsNotIcon_ThrowsNotSupportedException(object value, Type destinationType)
    {
        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertTo(null, CultureInfo.InvariantCulture, value, destinationType));
        Assert.Throws<NotSupportedException>(() => _icoConvFrmTD.ConvertTo(value, destinationType));
    }

    // Icons have no InstanceDescriptor support and a missing destination type cannot be converted to.
    // Both are rejected as unsupported conversions, for icon and null values.
    [Fact]
    public void ConvertTo_InstanceDescriptorOrNullDestination_ThrowsNotSupportedException()
    {
        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertTo(null, CultureInfo.InvariantCulture, _icon, typeof(InstanceDescriptor)));
        Assert.Throws<NotSupportedException>(() => _icoConvFrmTD.ConvertTo(_icon, typeof(InstanceDescriptor)));
        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertTo(null, CultureInfo.InvariantCulture, null, typeof(InstanceDescriptor)));
        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertTo(null, CultureInfo.InvariantCulture, _icon, null));
        Assert.Throws<NotSupportedException>(() => _icoConvFrmTD.ConvertTo(_icon, null));
        Assert.Throws<NotSupportedException>(() => _icoConv.ConvertTo(null, CultureInfo.InvariantCulture, null, null));
    }

    // As an expandable converter, the icon exposes only its browsable, read-only Size property to
    // property grids; Handle, Width and Height are hidden.
    [Fact]
    public void GetProperties_Icon_ReturnsReadOnlySizeDescriptor()
    {
        Assert.True(_icoConv.GetPropertiesSupported());
        Assert.True(_icoConvFrmTD.GetPropertiesSupported(null));

        PropertyDescriptorCollection properties = _icoConv.GetProperties(_icon);
        PropertyDescriptor size = Assert.Single(properties.Cast<PropertyDescriptor>());
        Assert.Equal(nameof(Icon.Size), size.Name);
        Assert.Equal(typeof(Size), size.PropertyType);
        Assert.True(size.IsReadOnly);
        Assert.Equal(_icon.Size, size.GetValue(_icon));
    }

    public static bool IsRemoteExecutorSupported => RemoteExecutor.IsSupported;

    // Each icon created from a byte array owns exactly one native icon (a USER object) that is released on
    // Dispose, converting it to other types allocates no further USER objects, and rejecting malformed data
    // leaves none behind. Runs in a separate process so that other tests cannot change the USER object count,
    // and waits for one-time GDI+ startup (which creates USER objects on a background thread) to settle first.
    [Fact(Skip = "Condition not met", SkipUnless = nameof(IsRemoteExecutorSupported))]
    public void ConvertFrom_ByteArray_DoesNotLeakNativeIconHandles()
    {
        RemoteExecutor.Invoke(static () =>
        {
            const int IconCount = 20;
            const int BatchCount = 3;
            const int HandleThreshold = 1;

            IconConverter converter = new();
            byte[] bytes = File.ReadAllBytes(Helpers.GetTestBitmapPath("48x48_multiple_entries_32bit.ico"));
            byte[] unreadableImage = CreateIconData(bytesInRes: 40, imageBytes: 40);

            using Process currentProcess = Process.GetCurrentProcess();
            HANDLE processHandle = new(currentProcess.Handle);

            using (Icon warmUp = (Icon)converter.ConvertFrom(bytes))
            {
                using Bitmap warmUpBitmap = (Bitmap)converter.ConvertTo(warmUp, typeof(Bitmap));
                converter.ConvertTo(warmUp, typeof(byte[]));
                converter.ConvertTo(warmUp, typeof(string));
            }

            Assert.Throws<Win32Exception>(() => converter.ConvertFrom(unreadableImage));

            long baseline = WaitForStableUserObjectCount(processHandle);

            for (int batch = 0; batch < BatchCount; batch++)
            {
                long before = GetUserObjectCount(processHandle);

                Icon[] icons = new Icon[IconCount];
                for (int i = 0; i < IconCount; i++)
                {
                    icons[i] = (Icon)converter.ConvertFrom(bytes);
                }

                long allocated = GetUserObjectCount(processHandle);
                Assert.InRange(allocated - before, IconCount, IconCount + HandleThreshold);

                foreach (Icon icon in icons)
                {
                    using Bitmap bitmap = (Bitmap)converter.ConvertTo(icon, typeof(Bitmap));
                    using Image image = (Image)converter.ConvertTo(icon, typeof(Image));
                    Assert.Equal(bytes, (byte[])converter.ConvertTo(icon, typeof(byte[])));
                    Assert.Equal(icon.ToString(), (string)converter.ConvertTo(icon, typeof(string)));
                }

                Assert.InRange(GetUserObjectCount(processHandle), allocated - HandleThreshold, allocated + HandleThreshold);

                foreach (Icon icon in icons)
                {
                    icon.Dispose();
                    Assert.Throws<ObjectDisposedException>(() => icon.Handle);
                }

                Assert.InRange(GetUserObjectCount(processHandle), before - HandleThreshold, before + HandleThreshold);
            }

            for (int i = 0; i < 100; i++)
            {
                Assert.Throws<ArgumentException>(() => converter.ConvertFrom(Array.Empty<byte>()));
                Assert.Throws<Win32Exception>(() => converter.ConvertFrom(unreadableImage));
            }

            Assert.InRange(GetUserObjectCount(processHandle), baseline - HandleThreshold, baseline + HandleThreshold);
        }).Dispose();
    }

    private static long GetUserObjectCount(HANDLE processHandle)
    {
        Marshal.SetLastPInvokeError(0);
        uint count = PInvokeCore.GetGuiResources(processHandle, GET_GUI_RESOURCES_FLAGS.GR_USEROBJECTS);

        // Zero is a valid count unless the call failed.
        if (count == 0)
        {
            Assert.Equal(0, Marshal.GetLastPInvokeError());
        }

        return count;
    }

    // Waits until the USER object count stops changing, so objects created asynchronously during one-time
    // initialization are not attributed to the operations being measured.
    private static long WaitForStableUserObjectCount(HANDLE processHandle)
    {
        const int RequiredStableReads = 10;
        Stopwatch stopwatch = Stopwatch.StartNew();
        long count = GetUserObjectCount(processHandle);
        int stableReads = 0;

        while (stableReads < RequiredStableReads)
        {
            Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(30), $"The USER object count did not stabilize; last count {count}.");
            Thread.Sleep(50);
            long current = GetUserObjectCount(processHandle);
            stableReads = current == count ? stableReads + 1 : 0;
            count = current;
        }

        return count;
    }

    // Builds icon file data with a single 16x16 32bpp directory entry that can be made invalid through the arguments.
    private static byte[] CreateIconData(
        ushort reserved = 0,
        ushort type = 1,
        ushort count = 1,
        byte[][]? entries = null,
        uint bytesInRes = 40,
        uint imageOffset = 22,
        int imageBytes = 40)
    {
        entries ??= [CreateIconDirectoryEntry(bytesInRes, imageOffset)];

        using MemoryStream stream = new();
        Span<byte> header = stackalloc byte[6];
        BinaryPrimitives.WriteUInt16LittleEndian(header, reserved);
        BinaryPrimitives.WriteUInt16LittleEndian(header[2..], type);
        BinaryPrimitives.WriteUInt16LittleEndian(header[4..], count);
        stream.Write(header);

        foreach (byte[] entry in entries)
        {
            stream.Write(entry);
        }

        stream.Write(new byte[imageBytes]);
        return stream.ToArray();
    }

    private static byte[] CreateIconDirectoryEntry(uint bytesInRes, uint imageOffset)
    {
        byte[] entry = new byte[16];
        entry[0] = 16;
        entry[1] = 16;
        BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(4), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(6), 32);
        BinaryPrimitives.WriteUInt32LittleEndian(entry.AsSpan(8), bytesInRes);
        BinaryPrimitives.WriteUInt32LittleEndian(entry.AsSpan(12), imageOffset);
        return entry;
    }

    // Returns each image in the icon data as separate single-image icon data, together with the size that its
    // directory entry declares. A zero width or height in the directory stands for 256 pixels.
    private static IEnumerable<(byte[] Data, Size Size)> GetSingleImageIcons(byte[] iconData)
    {
        const int HeaderAndEntrySize = 6 + 16;

        int count = BinaryPrimitives.ReadUInt16LittleEndian(iconData.AsSpan(4));
        for (int i = 0; i < count; i++)
        {
            int entryOffset = 6 + (16 * i);
            int bytesInRes = (int)BinaryPrimitives.ReadUInt32LittleEndian(iconData.AsSpan(entryOffset + 8));
            int imageOffset = (int)BinaryPrimitives.ReadUInt32LittleEndian(iconData.AsSpan(entryOffset + 12));

            byte[] single = new byte[HeaderAndEntrySize + bytesInRes];
            iconData.AsSpan(0, 4).CopyTo(single);
            BinaryPrimitives.WriteUInt16LittleEndian(single.AsSpan(4), 1);
            iconData.AsSpan(entryOffset, 16).CopyTo(single.AsSpan(6));
            BinaryPrimitives.WriteUInt32LittleEndian(single.AsSpan(18), HeaderAndEntrySize);
            iconData.AsSpan(imageOffset, bytesInRes).CopyTo(single.AsSpan(HeaderAndEntrySize));

            int width = iconData[entryOffset] == 0 ? 256 : iconData[entryOffset];
            int height = iconData[entryOffset + 1] == 0 ? 256 : iconData[entryOffset + 1];
            yield return (single, new Size(width, height));
        }
    }

    private static int GetIconImageOffset(byte[] iconData, int width, int height)
    {
        int count = BinaryPrimitives.ReadUInt16LittleEndian(iconData.AsSpan(4));
        for (int i = 0; i < count; i++)
        {
            int entryOffset = 6 + (16 * i);
            if (iconData[entryOffset] == width && iconData[entryOffset + 1] == height)
            {
                Assert.Equal(32, BinaryPrimitives.ReadUInt16LittleEndian(iconData.AsSpan(entryOffset + 6)));
                return (int)BinaryPrimitives.ReadUInt32LittleEndian(iconData.AsSpan(entryOffset + 12));
            }
        }

        throw new InvalidOperationException($"The icon data has no {width}x{height} image.");
    }

    // Reads a pixel from an uncompressed 32bpp icon image: a 40-byte BITMAPINFOHEADER followed by
    // bottom-up rows of BGRA pixels.
    private static Color GetIconImagePixel(byte[] iconData, int imageOffset, int width, int height, int x, int y)
    {
        int pixelOffset = imageOffset + 40 + ((((height - 1 - y) * width) + x) * 4);
        return Color.FromArgb(
            iconData[pixelOffset + 3],
            iconData[pixelOffset + 2],
            iconData[pixelOffset + 1],
            iconData[pixelOffset]);
    }
}
