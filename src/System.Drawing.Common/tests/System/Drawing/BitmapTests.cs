// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// (C) 2004 Ximian, Inc. http://www.ximian.com
// Copyright (C) 2004,2006-2007 Novell, Inc (http://www.novell.com)
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
//
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

using System.Buffers.Binary;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace System.Drawing.Tests;

public class BitmapTests : FileCleanupTestBase
{
    public static IEnumerable<TheoryDataRow<string, int, int, PixelFormat, ImageFormat>> Ctor_FilePath_TestData()
    {
        yield return new("16x16_one_entry_4bit.ico", 16, 16, PixelFormat.Format32bppArgb, ImageFormat.Icon);
        yield return new("bitmap_173x183_indexed_8bit.bmp", 173, 183, PixelFormat.Format8bppIndexed, ImageFormat.Bmp);
        yield return new("16x16_nonindexed_24bit.png", 16, 16, PixelFormat.Format24bppRgb, ImageFormat.Png);
    }

    [Theory]
    [MemberData(nameof(Ctor_FilePath_TestData))]
    public void Ctor_FilePath(string filename, int width, int height, PixelFormat pixelFormat, ImageFormat rawFormat)
    {
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath(filename));
        Assert.Equal(width, bitmap.Width);
        Assert.Equal(height, bitmap.Height);
        Assert.Equal(pixelFormat, bitmap.PixelFormat);
        Assert.Equal(rawFormat, bitmap.RawFormat);
    }

    [Theory]
    [MemberData(nameof(Ctor_FilePath_TestData))]
    public void Ctor_FilePath_UseIcm(string filename, int width, int height, PixelFormat pixelFormat, ImageFormat rawFormat)
    {
        foreach (bool useIcm in new bool[] { true, false })
        {
            using Bitmap bitmap = new(Helpers.GetTestBitmapPath(filename), useIcm);
            Assert.Equal(width, bitmap.Width);
            Assert.Equal(height, bitmap.Height);
            Assert.Equal(pixelFormat, bitmap.PixelFormat);
            Assert.Equal(rawFormat, bitmap.RawFormat);
        }
    }

    [Fact]
    public void Ctor_NullFilePath_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException>("path", () => new Bitmap((string)null));
        AssertExtensions.Throws<ArgumentNullException>("path", () => new Bitmap((string)null, false));
    }

    [Theory]
    [InlineData("", "path")]
    [InlineData("\0", "path")]
    [InlineData("NoSuchPath", null)]
    public void Ctor_InvalidFilePath_ThrowsArgumentException(string filename, string? paramName)
    {
        AssertExtensions.Throws<ArgumentException>(paramName, null, () => new Bitmap(filename));
        AssertExtensions.Throws<ArgumentException>(paramName, null, () => new Bitmap(filename, false));
        AssertExtensions.Throws<ArgumentException>(paramName, null, () => new Bitmap(filename, true));
    }

    [Theory]
    [InlineData(typeof(BitmapTests))]
    [InlineData(typeof(ImageTests))]
    public void Ctor_Type_ResourceName(Type type)
    {
        // The resource name is resolved relative to the namespace of the given type, so any type in the namespace
        // the image is embedded under finds it, and the decoded pixels match the same image loaded from its file.
        using Bitmap bitmap = new(type, "bitmap_173x183_indexed_8bit.bmp");
        Assert.Equal(173, bitmap.Width);
        Assert.Equal(183, bitmap.Height);
        Assert.Equal(PixelFormat.Format8bppIndexed, bitmap.PixelFormat);
        Assert.Equal(ImageFormat.Bmp, bitmap.RawFormat);

        using Bitmap fromFile = new(Helpers.GetTestBitmapPath("bitmap_173x183_indexed_8bit.bmp"));
        AssertSamePixels(fromFile, bitmap);
    }

    [Fact]
    public void Ctor_NullType_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException, NullReferenceException>("type", () => new Bitmap(null, "name"));
    }

    [Theory]
    [InlineData(typeof(Bitmap), "")]
    [InlineData(typeof(Bitmap), "bitmap_173x183_indexed_8bit.bmp")]
    [InlineData(typeof(BitmapTests), "bitmap_173x183_INDEXED_8bit.bmp")]
    [InlineData(typeof(BitmapTests), "empty.file")]
    [InlineData(typeof(BitmapTests), "System.Drawing.Tests.bitmap_173x183_indexed_8bit.bmp")]
    [InlineData(typeof(Imaging.Tests.ImageAttributesTests), "bitmap_173x183_indexed_8bit.bmp")]
    public void Ctor_InvalidResource_ThrowsArgumentException(Type type, string resource)
    {
        // Missing resources are rejected: the name is case-sensitive and is always prefixed with the namespace of
        // the type, so a fully qualified name or a type from another namespace of the same assembly does not find
        // it. An existing resource with no image data is rejected as well.
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(type, resource));
    }

    [Fact]
    public void Ctor_InvalidResource_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException, ArgumentException>("resource", null, () => new Bitmap(typeof(Bitmap), null));
    }

    [Theory]
    [MemberData(nameof(Ctor_FilePath_TestData))]
    public void Ctor_Stream(string filename, int width, int height, PixelFormat pixelFormat, ImageFormat rawFormat)
    {
        // Loading from a stream must produce the same image, down to every pixel, as loading the file by path.
        string path = Helpers.GetTestBitmapPath(filename);
        using Stream stream = File.OpenRead(path);
        using Bitmap bitmap = new(stream);
        Assert.Equal(width, bitmap.Width);
        Assert.Equal(height, bitmap.Height);
        Assert.Equal(pixelFormat, bitmap.PixelFormat);
        Assert.Equal(rawFormat, bitmap.RawFormat);

        using Bitmap fromFile = new(path);
        AssertSamePixels(fromFile, bitmap);
    }

    [Theory]
    [MemberData(nameof(Ctor_FilePath_TestData))]
    public void Ctor_Stream_UseIcm(string filename, int width, int height, PixelFormat pixelFormat, ImageFormat rawFormat)
    {
        foreach (bool useIcm in new bool[] { true, false })
        {
            using Stream stream = File.OpenRead(Helpers.GetTestBitmapPath(filename));
            using Bitmap bitmap = new(stream, useIcm);
            Assert.Equal(width, bitmap.Width);
            Assert.Equal(height, bitmap.Height);
            Assert.Equal(pixelFormat, bitmap.PixelFormat);
            Assert.Equal(rawFormat, bitmap.RawFormat);
        }
    }

    [Fact]
    public void Ctor_NullStream_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException, ArgumentException>("stream", null, () => new Bitmap((Stream)null));
        AssertExtensions.Throws<ArgumentNullException, ArgumentException>("stream", null, () => new Bitmap((Stream)null, false));
    }

    [Fact]
    public void Ctor_InvalidBytesInStream_ThrowsArgumentException()
    {
        using MemoryStream stream = new([]);
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(stream));
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(stream, false));
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(stream, true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public void Ctor_FilePath_LoadsExactPixels(bool? useIcm)
    {
        // Every file path overload must decode the exact pixels of an image that has no embedded color profile.
        // Color management only applies a profile embedded in the image, so useIcm must not alter these pixels.
        using TempFile file = TempFile.Create(CreateTestBmp());

        using Bitmap bitmap = CreateBitmap(file.Path, useIcm);
        AssertTestBmp(bitmap);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public void Ctor_Stream_LoadsExactPixels(bool? useIcm)
    {
        // Every stream overload must decode the exact pixels of an image that has no embedded color profile,
        // whether or not color management is requested.
        using MemoryStream stream = new(CreateTestBmp());

        using Bitmap bitmap = CreateBitmap(stream, useIcm);
        AssertTestBmp(bitmap);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public void Ctor_NonSeekableStream_ReadsFromCurrentPosition(bool? useIcm)
    {
        // A non-seekable stream is consumed from its current position, so data the caller has already read past
        // (here a prefix in front of the image) is not part of the image that is decoded.
        byte[] prefix = "Prefix"u8.ToArray();
        using MemoryStream source = new([.. prefix, .. CreateTestBmp()]);
        source.Position = prefix.Length;
        using TestStream stream = new(source, canSeek: false);

        using Bitmap bitmap = CreateBitmap(stream, useIcm);
        AssertTestBmp(bitmap);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public void Ctor_UnreadableNonSeekableStream_ThrowsNotSupportedException(bool? useIcm)
    {
        // A non-seekable stream is copied into memory before it is decoded, so a stream that cannot be read is
        // rejected by that copy.
        using MemoryStream source = new(CreateTestBmp());
        using TestStream stream = new(source, canRead: false, canSeek: false);

        Assert.Throws<NotSupportedException>(() => { using Bitmap _ = CreateBitmap(stream, useIcm); });
    }

    [Theory]
    [InlineData("Empty")]
    [InlineData("NotAnImage")]
    public void Ctor_UnrecognizedImageData_ThrowsArgumentException(string content)
    {
        // Data that is empty or is not in any image format must be rejected with ArgumentException by every file
        // path and stream overload.
        byte[] data = content == "Empty" ? [] : "This is plain text, not an image."u8.ToArray();
        using TempFile file = TempFile.Create(data);

        foreach (bool? useIcm in new bool?[] { null, false, true })
        {
            AssertExtensions.Throws<ArgumentException>(null, () => { using Bitmap _ = CreateBitmap(file.Path, useIcm); });

            using MemoryStream stream = new(data);
            AssertExtensions.Throws<ArgumentException>(null, () => { using Bitmap _ = CreateBitmap(stream, useIcm); });
        }
    }

    [Fact]
    public void Ctor_TruncatedImageHeader_Throws()
    {
        // A BMP that ends inside its header is recognized as a BMP but cannot be decoded, so every file path and
        // stream overload must reject it. The exception is translated from the GDI+ failure status, which depends
        // on the decoding stage that detects the truncation, so any of the GDI+ failure exceptions is accepted.
        byte[] data = CreateTestBmp()[..30];
        using TempFile file = TempFile.Create(data);

        foreach (bool? useIcm in new bool?[] { null, false, true })
        {
            AssertGdiPlusFailure(Record.Exception(() => { using Bitmap _ = CreateBitmap(file.Path, useIcm); }));

            using MemoryStream stream = new(data);
            AssertGdiPlusFailure(Record.Exception(() => { using Bitmap _ = CreateBitmap(stream, useIcm); }));
        }

        static void AssertGdiPlusFailure(Exception? exception) =>
            Assert.True(
                exception is ArgumentException or ExternalException or OutOfMemoryException,
                $"Expected a GDI+ failure exception, but got: {exception?.ToString() ?? "no exception"}");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ctor_Stream_AnimatedGif_LoadsAllFrames(bool canSeek)
    {
        // A multi-frame GIF loaded from a seekable or non-seekable stream must expose the same frames, with the
        // same pixels, as the GIF loaded from its file.
        string path = Helpers.GetTestBitmapPath("animated-timer-1fps-repeat-2.gif");
        using Bitmap fromFile = new(path);
        int frameCount = fromFile.GetFrameCount(FrameDimension.Time);
        Assert.True(frameCount > 1);

        using MemoryStream source = new(File.ReadAllBytes(path));
        using TestStream stream = new(source, canSeek: canSeek);
        using Bitmap bitmap = new(stream);

        Assert.Equal(ImageFormat.Gif, bitmap.RawFormat);
        Assert.Equal(frameCount, bitmap.GetFrameCount(FrameDimension.Time));
        for (int frame = 0; frame < frameCount; frame++)
        {
            fromFile.SelectActiveFrame(FrameDimension.Time, frame);
            bitmap.SelectActiveFrame(FrameDimension.Time, frame);
            AssertSamePixels(fromFile, bitmap);
        }
    }

    [Theory]
    [InlineData(10, 10)]
    [InlineData(5, 15)]
    public void Ctor_Width_Height(int width, int height)
    {
        using Bitmap bitmap = new(width, height);
        Assert.Equal(width, bitmap.Width);
        Assert.Equal(height, bitmap.Height);
        Assert.Equal(PixelFormat.Format32bppArgb, bitmap.PixelFormat);
        Assert.Equal(ImageFormat.MemoryBmp, bitmap.RawFormat);
    }

    [Theory]
    [InlineData(10, 10, PixelFormat.Format1bppIndexed)]
    [InlineData(10, 10, PixelFormat.Format8bppIndexed)]
    [InlineData(1, 1, PixelFormat.Format16bppArgb1555)]
    [InlineData(1, 1, PixelFormat.Format16bppRgb555)]
    [InlineData(1, 1, PixelFormat.Format16bppRgb565)]
    [InlineData(1, 1, PixelFormat.Format16bppGrayScale)]
    [InlineData(1, 1, PixelFormat.Format24bppRgb)]
    [InlineData(1, 1, PixelFormat.Format32bppRgb)]
    [InlineData(5, 15, PixelFormat.Format32bppArgb)]
    [InlineData(1, 1, PixelFormat.Format32bppPArgb)]
    [InlineData(10, 10, PixelFormat.Format48bppRgb)]
    [InlineData(10, 10, PixelFormat.Format4bppIndexed)]
    [InlineData(1, 1, PixelFormat.Format64bppArgb)]
    [InlineData(1, 1, PixelFormat.Format64bppPArgb)]
    public void Ctor_Width_Height_PixelFormat(int width, int height, PixelFormat pixelFormat)
    {
        using Bitmap bitmap = new(width, height, pixelFormat);
        Assert.Equal(width, bitmap.Width);
        Assert.Equal(height, bitmap.Height);
        Assert.Equal(pixelFormat, bitmap.PixelFormat);
        Assert.Equal(ImageFormat.MemoryBmp, bitmap.RawFormat);
    }

    public static IEnumerable<TheoryDataRow<int, int, int, PixelFormat, IntPtr>> Ctor_Width_Height_Stride_PixelFormat_Scan0_TestData()
    {
        yield return new(10, 10, 0, PixelFormat.Format8bppIndexed, IntPtr.Zero);
        yield return new(5, 15, int.MaxValue, PixelFormat.Format32bppArgb, IntPtr.Zero);
        yield return new(5, 15, int.MinValue, PixelFormat.Format24bppRgb, IntPtr.Zero);
        yield return new(1, 1, 1, PixelFormat.Format1bppIndexed, IntPtr.Zero);
    }

    [Theory]
    [MemberData(nameof(Ctor_Width_Height_Stride_PixelFormat_Scan0_TestData))]
    public void Ctor_Width_Height_Stride_PixelFormat_Scan0(int width, int height, int stride, PixelFormat pixelFormat, IntPtr scan0)
    {
        using Bitmap bitmap = new(width, height, stride, pixelFormat, scan0);
        Assert.Equal(width, bitmap.Width);
        Assert.Equal(height, bitmap.Height);
        Assert.Equal(pixelFormat, bitmap.PixelFormat);
        Assert.Equal(ImageFormat.MemoryBmp, bitmap.RawFormat);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(ushort.MaxValue * 513)]
    [InlineData(int.MaxValue)]
    public void Ctor_InvalidWidth_ThrowsArgumentException(int width)
    {
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(width, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(width, 1, Graphics.FromImage(new Bitmap(1, 1))));
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(new Bitmap(1, 1), width, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(new Bitmap(1, 1), new Size(width, 1)));
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(width, 1, PixelFormat.Format16bppArgb1555));
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(width, 1, 0, PixelFormat.Format16bppArgb1555, IntPtr.Zero));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(ushort.MaxValue * 513)]
    [InlineData(int.MaxValue)]
    public void Ctor_InvalidHeight_ThrowsArgumentException(int height)
    {
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(1, height));
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(1, height, Graphics.FromImage(new Bitmap(1, 1))));
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(new Bitmap(1, 1), 1, height));
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(new Bitmap(1, 1), new Size(1, height)));
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(1, height, PixelFormat.Format16bppArgb1555));
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(1, height, 0, PixelFormat.Format16bppArgb1555, IntPtr.Zero));
    }

    [Theory]
    [InlineData(PixelFormat.Undefined - 1)]
    [InlineData(PixelFormat.Undefined)]
    [InlineData(PixelFormat.Gdi - 1)]
    [InlineData(PixelFormat.Max)]
    [InlineData(PixelFormat.Indexed)]
    [InlineData(PixelFormat.Gdi)]
    [InlineData(PixelFormat.Alpha)]
    [InlineData(PixelFormat.PAlpha)]
    [InlineData(PixelFormat.Extended)]
    [InlineData(PixelFormat.Canonical)]
    public void Ctor_InvalidPixelFormat_ThrowsArgumentException(PixelFormat format)
    {
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(1, 1, format));
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(1, 1, 0, format, IntPtr.Zero));
    }

    [Fact]
    public void Ctor_InvalidScan0_ThrowsArgumentException()
    {
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(1, 1, 0, PixelFormat.Format16bppArgb1555, 10));
    }

    public static IEnumerable<TheoryDataRow<Bitmap, int, int>> Image_TestData()
    {
        yield return new(new Bitmap(1, 1, PixelFormat.Format16bppRgb555), 1, 1);
        yield return new(new Bitmap(1, 1, PixelFormat.Format16bppRgb565), 1, 1);
        yield return new(new Bitmap(1, 1, PixelFormat.Format24bppRgb), 1, 1);
        yield return new(new Bitmap(1, 1, PixelFormat.Format32bppArgb), 1, 1);
        yield return new(new Bitmap(1, 1, PixelFormat.Format32bppPArgb), 1, 1);
        yield return new(new Bitmap(1, 1, PixelFormat.Format48bppRgb), 1, 1);
        yield return new(new Bitmap(1, 1, PixelFormat.Format64bppArgb), 1, 1);
        yield return new(new Bitmap(1, 1, PixelFormat.Format64bppPArgb), 1, 1);

        yield return new(new Bitmap(Helpers.GetTestBitmapPath("16x16_one_entry_4bit.ico")), 16, 16);
        yield return new(new Bitmap(Helpers.GetTestBitmapPath("16x16_nonindexed_24bit.png")), 32, 48);
    }

    [Theory]
    [MemberData(nameof(Image_TestData))]
    public void Ctor_Width_Height_Graphics(Bitmap image, int width, int height)
    {
        using Graphics graphics = Graphics.FromImage(image);
        using Bitmap bitmap = new(width, height, graphics);
        Assert.Equal(width, bitmap.Width);
        Assert.Equal(height, bitmap.Height);
        Assert.Equal(PixelFormat.Format32bppPArgb, bitmap.PixelFormat);
        Assert.Equal(ImageFormat.MemoryBmp, bitmap.RawFormat);
    }

    [Fact]
    public void Ctor_NullGraphics_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException>("g", null, () => new Bitmap(1, 1, null));
    }

    [Fact]
    public void Ctor_Image()
    {
        using Bitmap image = new(Helpers.GetTestBitmapPath("16x16_one_entry_4bit.ico"));
        using Bitmap bitmap = new(image);
        Assert.Equal(16, bitmap.Width);
        Assert.Equal(16, bitmap.Height);
        Assert.Equal(PixelFormat.Format32bppArgb, bitmap.PixelFormat);
        Assert.Equal(ImageFormat.MemoryBmp, bitmap.RawFormat);
    }

    [Fact]
    public void Ctor_NullImageWithoutSize_ThrowsNullReferenceException()
    {
        Assert.Throws<NullReferenceException>(() => new Bitmap((Image)null));
    }

    [Theory]
    [MemberData(nameof(Image_TestData))]
    public void Ctor_Image_Width_Height(Image image, int width, int height)
    {
        using Bitmap bitmap = new(image, width, height);
        Assert.Equal(width, bitmap.Width);
        Assert.Equal(height, bitmap.Height);
        Assert.Equal(PixelFormat.Format32bppArgb, bitmap.PixelFormat);
        Assert.Equal(ImageFormat.MemoryBmp, bitmap.RawFormat);
    }

    [Theory]
    [MemberData(nameof(Image_TestData))]
    public void Ctor_Size(Image image, int width, int height)
    {
        using Bitmap bitmap = new(image, new Size(width, height));
        Assert.Equal(width, bitmap.Width);
        Assert.Equal(height, bitmap.Height);
        Assert.Equal(PixelFormat.Format32bppArgb, bitmap.PixelFormat);
        Assert.Equal(ImageFormat.MemoryBmp, bitmap.RawFormat);
    }

    [Fact]
    public void Ctor_NullImageWithSize_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException>("original", "image", () => new Bitmap(null, new Size(1, 2)));
        AssertExtensions.Throws<ArgumentNullException>("original", "image", () => new Bitmap(null, 1, 2));
    }

    [Fact]
    public void Ctor_DisposedImage_ThrowsArgumentException()
    {
        Bitmap image = new(1, 1);
        image.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(image));
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(image, 1, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => new Bitmap(image, new Size(1, 1)));
    }

    public static IEnumerable<TheoryDataRow<Bitmap, Rectangle, PixelFormat>> Clone_TestData()
    {
        yield return new(new Bitmap(3, 3, PixelFormat.Format32bppArgb), new Rectangle(0, 0, 3, 3), PixelFormat.Format32bppArgb);
        yield return new(new Bitmap(3, 3, PixelFormat.Format32bppArgb), new Rectangle(0, 0, 3, 3), PixelFormat.Format24bppRgb);
        yield return new(new Bitmap(3, 3, PixelFormat.Format1bppIndexed), new Rectangle(1, 1, 1, 1), PixelFormat.Format64bppArgb);
        yield return new(new Bitmap(3, 3, PixelFormat.Format64bppPArgb), new Rectangle(1, 1, 1, 1), PixelFormat.Format16bppRgb565);
        yield return new(CreateCloneSource(), new Rectangle(1, 2, 3, 2), PixelFormat.Format32bppArgb);
        yield return new(CreateCloneSource(), new Rectangle(2, 1, 3, 2), PixelFormat.Format24bppRgb);
    }

    private static Bitmap CreateCloneSource()
    {
        Bitmap bitmap = new(5, 4, PixelFormat.Format32bppArgb);
        for (int x = 0; x < bitmap.Width; x++)
        {
            for (int y = 0; y < bitmap.Height; y++)
            {
                bitmap.SetPixel(x, y, Color.FromArgb((x + y) % 2 == 0 ? 128 : 255, 16 + x * 40, 8 + y * 50, (x + y) * 24));
            }
        }

        return bitmap;
    }

    private static Color[,] GetCloneSourcePixels(Bitmap bitmap)
    {
        Color[,] pixels = new Color[bitmap.Width, bitmap.Height];
        for (int x = 0; x < bitmap.Width; x++)
        {
            for (int y = 0; y < bitmap.Height; y++)
            {
                pixels[x, y] = bitmap.GetPixel(x, y);
            }
        }

        return pixels;
    }

    private static void AssertClonePixels(Color[,] sourcePixels, Bitmap clone, Rectangle rectangle, PixelFormat targetFormat)
    {
        for (int x = 0; x < rectangle.Width; x++)
        {
            for (int y = 0; y < rectangle.Height; y++)
            {
                Color sourceColor = sourcePixels[rectangle.X + x, rectangle.Y + y];
                Color expectedColor = Image.IsAlphaPixelFormat(targetFormat)
                    ? sourceColor
                    : Color.FromArgb(255, sourceColor.R, sourceColor.G, sourceColor.B);
                Assert.Equal(expectedColor, clone.GetPixel(x, y));
            }
        }
    }

    [Theory]
    [MemberData(nameof(Clone_TestData))]
    public void Clone_Rectangle_ReturnsExpected(Bitmap bitmap, Rectangle rectangle, PixelFormat targetFormat)
    {
        // An offset, asymmetric crop preserves each pixel and applies the requested alpha conversion.
        try
        {
            Color[,] sourcePixels = GetCloneSourcePixels(bitmap);
            PixelFormat sourceFormat = bitmap.PixelFormat;
            Size sourceSize = bitmap.Size;
            using Bitmap clone = bitmap.Clone(rectangle, targetFormat);
            Assert.NotSame(bitmap, clone);

            Assert.Equal(rectangle.Width, clone.Width);
            Assert.Equal(rectangle.Height, clone.Height);
            Assert.Equal(targetFormat, clone.PixelFormat);
            Assert.Equal(bitmap.RawFormat, clone.RawFormat);

            AssertClonePixels(sourcePixels, clone, rectangle, targetFormat);
            Assert.Equal(sourceFormat, bitmap.PixelFormat);
            Assert.Equal(sourceSize, bitmap.Size);
            AssertClonePixels(sourcePixels, bitmap, new Rectangle(Point.Empty, sourceSize), sourceFormat);
        }
        finally
        {
            bitmap.Dispose();
        }
    }

    [Theory]
    [MemberData(nameof(Clone_TestData))]
    public void Clone_RectangleF_ReturnsExpected(Bitmap bitmap, Rectangle rectangle, PixelFormat format)
    {
        // Integral floating-point bounds select the same pixels without relying on fractional rounding.
        try
        {
            Color[,] sourcePixels = GetCloneSourcePixels(bitmap);
            PixelFormat sourceFormat = bitmap.PixelFormat;
            Size sourceSize = bitmap.Size;
            using Bitmap clone = bitmap.Clone((RectangleF)rectangle, format);
            Assert.NotSame(bitmap, clone);

            Assert.Equal(rectangle.Width, clone.Width);
            Assert.Equal(rectangle.Height, clone.Height);
            Assert.Equal(format, clone.PixelFormat);
            Assert.Equal(bitmap.RawFormat, clone.RawFormat);
            AssertClonePixels(sourcePixels, clone, rectangle, format);
            Assert.Equal(sourceFormat, bitmap.PixelFormat);
            Assert.Equal(sourceSize, bitmap.Size);
            AssertClonePixels(sourcePixels, bitmap, new Rectangle(Point.Empty, sourceSize), sourceFormat);
        }
        finally
        {
            bitmap.Dispose();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Clone_Rectangle_MutationsAndCloneDisposalAreIndependent(bool useRectangleF)
    {
        // Editing either image does not change the other, and disposing the clone leaves its source usable.
        using Bitmap bitmap = CreateCloneSource();
        Rectangle rectangle = new(1, 1, 3, 2);
        using Bitmap clone = useRectangleF
            ? bitmap.Clone((RectangleF)rectangle, bitmap.PixelFormat)
            : bitmap.Clone(rectangle, bitmap.PixelFormat);
        Color originalClonePixel = clone.GetPixel(0, 0);
        Color originalSourcePixel = bitmap.GetPixel(rectangle.Right - 1, rectangle.Bottom - 1);

        Color sourceEdit = Color.FromArgb(255, 1, 2, 3);
        bitmap.SetPixel(rectangle.X, rectangle.Y, sourceEdit);
        Assert.Equal(sourceEdit, bitmap.GetPixel(rectangle.X, rectangle.Y));
        Assert.Equal(originalClonePixel, clone.GetPixel(0, 0));

        Color cloneEdit = Color.FromArgb(255, 4, 5, 6);
        clone.SetPixel(clone.Width - 1, clone.Height - 1, cloneEdit);
        Assert.Equal(cloneEdit, clone.GetPixel(clone.Width - 1, clone.Height - 1));
        Assert.Equal(originalSourcePixel, bitmap.GetPixel(rectangle.Right - 1, rectangle.Bottom - 1));

        clone.Dispose();
        Color replacement = Color.FromArgb(128, 7, 8, 9);
        bitmap.SetPixel(rectangle.X, rectangle.Y, replacement);
        Assert.Equal(replacement, bitmap.GetPixel(rectangle.X, rectangle.Y));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Clone_Rectangle_SourceDisposalLeavesCloneUsable(bool useRectangleF)
    {
        // A rectangular clone retains its pixels and remains writable after its source is disposed.
        using Bitmap bitmap = CreateCloneSource();
        Rectangle rectangle = new(1, 1, 3, 2);
        Color expected = bitmap.GetPixel(rectangle.X, rectangle.Y);
        using Bitmap clone = useRectangleF
            ? bitmap.Clone((RectangleF)rectangle, bitmap.PixelFormat)
            : bitmap.Clone(rectangle, bitmap.PixelFormat);

        bitmap.Dispose();
        Assert.Equal(expected, clone.GetPixel(0, 0));

        Color replacement = Color.FromArgb(128, 7, 8, 9);
        clone.SetPixel(clone.Width - 1, clone.Height - 1, replacement);
        Assert.Equal(replacement, clone.GetPixel(clone.Width - 1, clone.Height - 1));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void Clone_ZeroWidthOrHeightRect_ThrowsArgumentException(int width, int height)
    {
        using Bitmap bitmap = new(3, 3);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.Clone(new Rectangle(0, 0, width, height), bitmap.PixelFormat));
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.Clone(new RectangleF(0, 0, width, height), bitmap.PixelFormat));
    }

    [Theory]
    [InlineData(0, 0, 4, 1)]
    [InlineData(0, 0, 1, 4)]
    [InlineData(1, 0, 3, 1)]
    [InlineData(0, 1, 1, 3)]
    [InlineData(4, 1, 1, 1)]
    [InlineData(1, 4, 1, 1)]
    public void Clone_InvalidRect_ThrowsExternalException(int x, int y, int width, int height)
    {
        using Bitmap bitmap = new(3, 3);
        Assert.Throws<ExternalException>(() => bitmap.Clone(new Rectangle(x, y, width, height), bitmap.PixelFormat));
        Assert.Throws<ExternalException>(() => bitmap.Clone(new RectangleF(x, y, width, height), bitmap.PixelFormat));
    }

    [Theory]
    [InlineData(PixelFormat.Max)]
    [InlineData(PixelFormat.Indexed)]
    [InlineData(PixelFormat.Gdi)]
    [InlineData(PixelFormat.Alpha)]
    [InlineData(PixelFormat.PAlpha)]
    [InlineData(PixelFormat.Extended)]
    [InlineData(PixelFormat.Format16bppGrayScale)]
    [InlineData(PixelFormat.Canonical)]
    public void Clone_InvalidPixelFormat_ThrowsExternalException(PixelFormat format)
    {
        using Bitmap bitmap = new(1, 1);
        Assert.Throws<ExternalException>(() => bitmap.Clone(new Rectangle(0, 0, 1, 1), format));
        Assert.Throws<ExternalException>(() => bitmap.Clone(new RectangleF(0, 0, 1, 1), format));
    }

    [Fact]
    public void Clone_GrayscaleFormat_ThrowsExternalException()
    {
        using Bitmap bitmap = new(1, 1, PixelFormat.Format16bppGrayScale);
        Assert.Throws<ExternalException>(() => bitmap.Clone(new Rectangle(0, 0, 1, 1), PixelFormat.Format32bppArgb));
        Assert.Throws<ExternalException>(() => bitmap.Clone(new RectangleF(0, 0, 1, 1), PixelFormat.Format32bppArgb));
    }

    [Fact]
    public void Clone_ValidBitmap_Success()
    {
        using Bitmap bitmap = new(1, 1);
        using Bitmap clone = Assert.IsType<Bitmap>(bitmap.Clone());
        Assert.NotSame(bitmap, clone);
        Assert.Equal(1, clone.Width);
        Assert.Equal(1, clone.Height);
    }

    [Fact]
    public void Clone_Disposed_ThrowsArgumentException()
    {
        Bitmap bitmap = new(1, 1);
        bitmap.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, bitmap.Clone);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.Clone(new Rectangle(0, 0, 1, 1), PixelFormat.Format32bppArgb));
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.Clone(new RectangleF(0, 0, 1, 1), PixelFormat.Format32bppArgb));
    }

    [Fact]
    public void GetFrameCount_NewBitmap_ReturnsZero()
    {
        using Bitmap bitmap = new(1, 1);
        Assert.Equal(1, bitmap.GetFrameCount(FrameDimension.Page));
        Assert.Equal(1, bitmap.GetFrameCount(FrameDimension.Resolution));
        Assert.Equal(1, bitmap.GetFrameCount(FrameDimension.Time));
        Assert.Equal(1, bitmap.GetFrameCount(new FrameDimension(Guid.Empty)));
    }

    [Fact]
    public void GetFrameCount_Disposed_ThrowsArgumentException()
    {
        Bitmap bitmap = new(1, 1);
        bitmap.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.GetFrameCount(FrameDimension.Page));
    }

    [Fact]
    public void FrameDimensionsList_Disposed_ThrowsArgumentException()
    {
        // Once the image is disposed it can no longer report which frame dimensions it supports.
        Bitmap bitmap = new(1, 1);
        bitmap.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.FrameDimensionsList);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void SelectActiveFrame_InvalidFrameIndex_ThrowsArgumentException(int index)
    {
        using Bitmap bitmap = new(1, 1);
        Assert.Equal(0, bitmap.SelectActiveFrame(FrameDimension.Page, index));
        Assert.Equal(0, bitmap.SelectActiveFrame(FrameDimension.Resolution, index));
        Assert.Equal(0, bitmap.SelectActiveFrame(FrameDimension.Time, index));
        Assert.Equal(0, bitmap.SelectActiveFrame(new FrameDimension(Guid.Empty), index));
    }

    [Fact]
    public void SelectActiveFrame_Disposed_ThrowsArgumentException()
    {
        Bitmap bitmap = new(1, 1);
        bitmap.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.SelectActiveFrame(FrameDimension.Page, 0));
    }

    public static IEnumerable<TheoryDataRow<Bitmap, int, int, Color>> GetPixel_TestData()
    {
        yield return new(new Bitmap(1, 1, PixelFormat.Format1bppIndexed), 0, 0, Color.FromArgb(0, 0, 0));
        yield return new(new Bitmap(1, 1, PixelFormat.Format4bppIndexed), 0, 0, Color.FromArgb(0, 0, 0));
        yield return new(new Bitmap(1, 1, PixelFormat.Format8bppIndexed), 0, 0, Color.FromArgb(0, 0, 0));
        yield return new(new Bitmap(100, 100, PixelFormat.Format32bppRgb), 0, 0, Color.FromArgb(0, 0, 0));
        yield return new(new Bitmap(100, 100, PixelFormat.Format32bppRgb), 99, 99, Color.FromArgb(0, 0, 0));
    }

    [Theory]
    [MemberData(nameof(GetPixel_TestData))]
    public void GetPixel_ValidPixelFormat_Success(Bitmap bitmap, int x, int y, Color color)
    {
        try
        {
            Assert.Equal(color, bitmap.GetPixel(x, y));
        }
        finally
        {
            bitmap.Dispose();
        }
    }

    [Theory]
    [InlineData(PixelFormat.Format24bppRgb)]
    [InlineData(PixelFormat.Format32bppRgb)]
    [InlineData(PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format32bppPArgb)]
    public void GetPixel_GraphicsInitialized_ReturnsExpected(PixelFormat format)
    {
        // Read asymmetric channels initialized independently of SetPixel at every coordinate.
        using Bitmap bitmap = new(3, 2, format);
        Color expected = Color.FromArgb(255, 19, 137, 241);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(expected);
            graphics.FillRectangle(Brushes.Red, 2, 0, 1, 1);
            graphics.FillRectangle(Brushes.Lime, 0, 1, 1, 1);
        }

        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Color expectedPixel = (x, y) switch
                {
                    (2, 0) => Color.FromArgb(255, 255, 0, 0),
                    (0, 1) => Color.FromArgb(255, 0, 255, 0),
                    _ => expected
                };
                Assert.Equal(expectedPixel, bitmap.GetPixel(x, y));
            }
        }
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(3)]
    [InlineData(int.MaxValue)]
    public void GetPixel_InvalidX_ThrowsArgumentOutOfRangeException(int x)
    {
        // Reject values outside the width, including integer extremes.
        using Bitmap bitmap = new(3, 2);
        AssertExtensions.Throws<ArgumentOutOfRangeException>("x", () => bitmap.GetPixel(x, 0));
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public void GetPixel_InvalidY_ThrowsArgumentOutOfRangeException(int y)
    {
        // Reject values outside the height independently of the larger width.
        using Bitmap bitmap = new(3, 2);
        AssertExtensions.Throws<ArgumentOutOfRangeException>("y", () => bitmap.GetPixel(0, y));
    }

    [Fact]
    public void GetPixel_GrayScalePixelFormat_ThrowsArgumentException()
    {
        using Bitmap bitmap = new(1, 1, PixelFormat.Format16bppGrayScale);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.GetPixel(0, 0));
    }

    [Fact]
    public void GetPixel_Disposed_ThrowsArgumentException()
    {
        Bitmap bitmap = new(1, 1);
        bitmap.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.GetPixel(0, 0));
    }

    public static IEnumerable<TheoryDataRow<int, int, PixelFormat>> GetHbitmap_TestData()
    {
        yield return new(1, 1, PixelFormat.Format32bppRgb);
        yield return new(32, 32, PixelFormat.Format32bppArgb);
        yield return new(512, 512, PixelFormat.Format16bppRgb555);
    }

    [Theory]
    [MemberData(nameof(GetHbitmap_TestData))]
    public void GetHbitmap_FromHbitmap_ReturnsExpected(int width, int height, PixelFormat format)
    {
        // Exported handles belong to the caller and survive disposal of the source and imported copies.
        using Bitmap bitmap = new(width, height, format);
        using OwnedBitmapHandle handle = new(bitmap.GetHbitmap());
        try
        {
            Assert.False(handle.IsInvalid);

            using Bitmap result = Image.FromHbitmap(handle.DangerousGetHandle());
            Assert.Equal(width, result.Width);
            Assert.Equal(height, result.Height);
            Assert.Equal(PixelFormat.Format32bppRgb, result.PixelFormat);
            Assert.Equal(ImageFormat.MemoryBmp, result.RawFormat);
        }
        finally
        {
            bitmap.Dispose();
        }

        // Hbitmap survives original bitmap disposal.
        using (Bitmap result = Image.FromHbitmap(handle.DangerousGetHandle()))
        {
            Assert.Equal(width, result.Width);
            Assert.Equal(height, result.Height);
            Assert.Equal(PixelFormat.Format32bppRgb, result.PixelFormat);
            Assert.Equal(ImageFormat.MemoryBmp, result.RawFormat);
        }

        // Hbitmap can be used multiple times.
        using (Bitmap result = Image.FromHbitmap(handle.DangerousGetHandle()))
        {
            Assert.Equal(width, result.Width);
            Assert.Equal(height, result.Height);
            Assert.Equal(PixelFormat.Format32bppRgb, result.PixelFormat);
            Assert.Equal(ImageFormat.MemoryBmp, result.RawFormat);
        }
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(short.MaxValue, 1)]
    [InlineData(1, short.MaxValue)]
    public void GetHbitmap_Grayscale_ThrowsArgumentException(int width, int height)
    {
        using Bitmap bitmap = new(width, height, PixelFormat.Format16bppGrayScale);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.GetHbitmap());
    }

    [Fact]
    public void GetHbitmap_Disposed_ThrowsArgumentException()
    {
        Bitmap bitmap = new(1, 1);
        bitmap.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.GetHbitmap());
    }

    [Fact]
    public void FromHbitmap_InvalidHandle_ThrowsExternalException()
    {
        // A null native bitmap is rejected without manufacturing an invalid pointer.
        Assert.Throws<ExternalException>(() => Image.FromHbitmap(IntPtr.Zero));
        Assert.Throws<ExternalException>(() => Image.FromHbitmap(IntPtr.Zero, IntPtr.Zero));
    }

    public static IEnumerable<TheoryDataRow<string, int, int>> FromHicon_Icon_TestData()
    {
        yield return new("16x16_one_entry_4bit.ico", 16, 16);
        yield return new("32x32_one_entry_4bit.ico", 32, 32);
        yield return new("64x64_one_entry_8bit.ico", 64, 64);
        yield return new("96x96_one_entry_8bit.ico", 96, 96);
    }

    [Theory]
    [MemberData(nameof(FromHicon_Icon_TestData))]
    public void FromHicon_IconHandle_ReturnsExpected(string fileName, int width, int height)
    {
        // Imports borrow the fixture handle; only this fixture and the separately exported icon own handles.
        using OwnedIconHandle source = CreateOwnedIcon(fileName, width, height);
        AssertHiconBitmap(source.DangerousGetHandle(), width, height);
        using Bitmap bitmap = Bitmap.FromHicon(source.DangerousGetHandle());
        using OwnedIconHandle handle = new(bitmap.GetHicon());
        bitmap.Dispose();
        source.Dispose();

        // Hicon survives bitmap and icon disposal.
        AssertHiconBitmap(handle.DangerousGetHandle(), width, height);
    }

    public static IEnumerable<TheoryDataRow<int, int, PixelFormat>> FromHicon_TestData()
    {
        yield return new(1, 1, PixelFormat.Format32bppRgb);
        yield return new(32, 32, PixelFormat.Format32bppRgb);
        yield return new(512, 512, PixelFormat.Format16bppRgb555);
    }

    [Theory]
    [MemberData(nameof(FromHicon_TestData))]
    public void GetHicon_FromHicon_ReturnsExpected(int width, int height, PixelFormat format)
    {
        // Create native handles during execution, not theory discovery, and always destroy owned exports.
        using Bitmap bitmap = new(width, height, format);
        using OwnedIconHandle handle = new(bitmap.GetHicon());
        AssertHiconBitmap(handle.DangerousGetHandle(), width, height);
    }

    private static void AssertHiconBitmap(IntPtr handle, int width, int height)
    {
        Assert.NotEqual(IntPtr.Zero, handle);

        using Bitmap result = Bitmap.FromHicon(handle);
        Assert.Equal(width, result.Width);
        Assert.Equal(height, result.Height);
        Assert.Equal(PixelFormat.Format32bppArgb, result.PixelFormat);
        Assert.Equal(ImageFormat.MemoryBmp, result.RawFormat);
        Assert.Equal(335888, result.Flags);
        Assert.Empty(result.Palette.Entries);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void GetHbitmap_FromHbitmap_PreservesPixelsAndBorrowedHandle(bool defaultBackground, bool explicitPalette)
    {
        // HBITMAP imports discard alpha; transparent pixels are flattened against the export background.
        using Bitmap source = new(2, 1, PixelFormat.Format32bppArgb);
        source.SetPixel(0, 0, Color.FromArgb(255, 17, 83, 149));
        source.SetPixel(1, 0, Color.FromArgb(0, 0, 0, 0));
        Color background = defaultBackground ? Color.LightGray : Color.FromArgb(255, 97, 31, 97);
        using OwnedBitmapHandle handle = new(defaultBackground ? source.GetHbitmap() : source.GetHbitmap(background));
        Assert.False(handle.IsInvalid);
        source.Dispose();

        for (int i = 0; i < 2; i++)
        {
            using Bitmap imported = explicitPalette
                ? Image.FromHbitmap(handle.DangerousGetHandle(), IntPtr.Zero)
                : Image.FromHbitmap(handle.DangerousGetHandle());
            Assert.Equal(new Size(2, 1), imported.Size);
            Assert.Equal(Color.FromArgb(255, 17, 83, 149), imported.GetPixel(0, 0));
            Assert.Equal(background.ToArgb(), imported.GetPixel(1, 0).ToArgb());
        }

        Assert.True(PInvokeCore.DeleteObject((HGDIOBJ)handle.DangerousGetHandle()));
        handle.SetHandleAsInvalid();
    }

    [Fact]
    public void GetHicon_FromHicon_PreservesPixelsAndBorrowedHandle()
    {
        // Verify opaque color and the transparent mask without assuming partial alpha survives FromHicon.
        using Bitmap source = new(2, 1, PixelFormat.Format32bppArgb);
        source.SetPixel(0, 0, Color.FromArgb(255, 17, 83, 149));
        source.SetPixel(1, 0, Color.FromArgb(0, 0, 0, 0));
        using OwnedIconHandle handle = new(source.GetHicon());
        Assert.False(handle.IsInvalid);
        source.Dispose();

        for (int i = 0; i < 2; i++)
        {
            using Bitmap imported = Bitmap.FromHicon(handle.DangerousGetHandle());
            Assert.Equal(new Size(2, 1), imported.Size);
            Assert.Equal(Color.FromArgb(255, 17, 83, 149), imported.GetPixel(0, 0));
            Assert.Equal(0, imported.GetPixel(1, 0).A);
        }

        Assert.True(PInvokeCore.DestroyIcon((HICON)handle.DangerousGetHandle()));
        handle.SetHandleAsInvalid();
    }

    /// <summary>
    ///  Owns a bitmap exported by GDI+ and releases it with DeleteObject.
    /// </summary>
    private sealed class OwnedBitmapHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public OwnedBitmapHandle(IntPtr handle) : base(ownsHandle: true) => SetHandle(handle);

        protected override bool ReleaseHandle() => PInvokeCore.DeleteObject((HGDIOBJ)handle);
    }

    /// <summary>
    ///  Owns an icon exported by GDI+ and releases it with DestroyIcon.
    /// </summary>
    private sealed class OwnedIconHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public OwnedIconHandle(IntPtr handle) : base(ownsHandle: true) => SetHandle(handle);

        protected override bool ReleaseHandle() => PInvokeCore.DestroyIcon((HICON)handle);
    }

    private static unsafe OwnedIconHandle CreateOwnedIcon(string fileName, int width, int height)
    {
        byte[] file = File.ReadAllBytes(Helpers.GetTestBitmapPath(fileName));
        // These single-entry ICO fixtures contain an image resource after the 6-byte header and 16-byte entry.
        int length = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(14, 4));
        int offset = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(18, 4));
        // Win32 requires DWORD alignment; the ICO payload begins at an unaligned file offset.
        byte[] resource = file.AsSpan(offset, length).ToArray();
        fixed (byte* bits = resource)
        {
            OwnedIconHandle handle = new((IntPtr)PInvoke.CreateIconFromResourceEx(
                bits, (uint)resource.Length, fIcon: true, 0x00030000, width, height, 0));
            Assert.False(handle.IsInvalid);
            return handle;
        }
    }

    [Fact]
    public void FromHbitmap_IconHandle_ThrowsExternalException()
    {
        // A live icon is not a GDI bitmap; rejection must leave the caller-owned icon usable.
        using OwnedIconHandle handle = CreateOwnedIcon("16x16_one_entry_4bit.ico", 16, 16);
        Assert.Throws<ExternalException>(() => Image.FromHbitmap(handle.DangerousGetHandle()));
        AssertHiconBitmap(handle.DangerousGetHandle(), 16, 16);
    }

    [Fact]
    public void FromHicon_BitmapHandle_ThrowsArgumentException()
    {
        // A live GDI bitmap is not an icon; rejection must not consume the borrowed bitmap.
        using Bitmap source = new(1, 1);
        using OwnedBitmapHandle handle = new(source.GetHbitmap());
        AssertExtensions.Throws<ArgumentException>(null, () => Bitmap.FromHicon(handle.DangerousGetHandle()));
        using Bitmap imported = Image.FromHbitmap(handle.DangerousGetHandle());
        Assert.Equal(new Size(1, 1), imported.Size);
    }

    [Fact]
    public void GetHicon_Grayscale_ThrowsArgumentException()
    {
        using Bitmap bitmap = new(1, 1, PixelFormat.Format16bppGrayScale);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.GetHicon());
    }

    [Fact]
    public void GetHicon_Disposed_ThrowsArgumentException()
    {
        Bitmap bitmap = new(1, 1);
        bitmap.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.GetHicon());
    }

    [Fact]
    public void SaveWmfAsPngDoesNotChangeImageBoundaries()
    {
        if (PlatformDetection.IsWindows7)
        {
            Assert.Skip("GDI+ 1.1 is not supported");
        }

        if (PlatformDetection.IsArmOrArm64Process)
        {
            // https://github.com/dotnet/winforms/issues/8817
            Assert.Skip("Arm precision");
        }

        string output = $"{GetTestFilePath()}.png";
        using Stream wmfStream = File.OpenRead(Helpers.GetTestBitmapPath("gdiwmfboundariesbug.wmf"));
        using Image bitmapFromWmf = Image.FromStream(wmfStream);
        bitmapFromWmf.Save(output, ImageFormat.Png);

        using Stream expectedPngStream = File.OpenRead(Helpers.GetTestBitmapPath("gdiwmfboundariesbug-output.png"));
        using Image expectedPngBitmap = Image.FromStream(expectedPngStream);

        using Stream outputPngStream = File.OpenRead(output);
        using Image outputPngBitmap = Image.FromStream(outputPngStream);

        Assert.Equal(expectedPngBitmap.HorizontalResolution, outputPngBitmap.HorizontalResolution);
        Assert.Equal(expectedPngBitmap.VerticalResolution, outputPngBitmap.VerticalResolution);
        Assert.Equal(expectedPngBitmap.Size, outputPngBitmap.Size);
        Assert.Equal(expectedPngBitmap.PhysicalDimension, outputPngBitmap.PhysicalDimension);
        Assert.Equal(expectedPngBitmap.PixelFormat, outputPngBitmap.PixelFormat);
    }

    [Fact]
    public void FromHicon_InvalidHandle_ThrowsArgumentException()
    {
        // Null is a safely rejected native icon input.
        AssertExtensions.Throws<ArgumentException>(null, () => Bitmap.FromHicon(IntPtr.Zero));
    }

    [Fact]
    public void FromHicon_1bppIcon_ThrowsArgumentException()
    {
        // GDI+ cannot import this monochrome icon; the fixture avoids display-dependent Icon construction.
        using OwnedIconHandle icon = CreateOwnedIcon("48x48_one_entry_1bit.ico", 48, 48);
        AssertExtensions.Throws<ArgumentException>(null, () => Bitmap.FromHicon(icon.DangerousGetHandle()));
    }

    [Fact]
    public void FromResource_MissingBitmap_ThrowsArgumentException()
    {
        // A null module and an unknown resource name are safely rejected by native lookup.
        AssertExtensions.Throws<ArgumentException>(null, () => Bitmap.FromResource(IntPtr.Zero, "Name"));
    }

    [Fact]
    public void FromResource_InvalidBitmapName_ThrowsArgumentException()
    {
        // A null name is rejected in managed code before native resource lookup.
        Assert.Throws<ArgumentNullException>("bitmapName", () => Bitmap.FromResource(IntPtr.Zero, null!));
    }

    [Theory]
    [InlineData(PixelFormat.Format24bppRgb)]
    [InlineData(PixelFormat.Format32bppRgb)]
    [InlineData(PixelFormat.Format32bppArgb)]
    public void MakeTransparent_NoColorWithMatches_SetsMatchingPixelsToTransparent(PixelFormat format)
    {
        // The bottom-left opaque color is removed while other colors survive conversion to ARGB.
        using Bitmap bitmap = new(10, 10, format);
        for (int x = 0; x < bitmap.Width; x++)
        {
            for (int y = 0; y < bitmap.Height; y++)
            {
                if (y % 2 == 0)
                {
                    bitmap.SetPixel(x, y, Color.LightGray);
                }
                else
                {
                    bitmap.SetPixel(x, y, Color.Red);
                }
            }
        }

        bitmap.MakeTransparent();
        Assert.Equal(PixelFormat.Format32bppArgb, bitmap.PixelFormat);
        Assert.Equal(new Size(10, 10), bitmap.Size);
        for (int x = 0; x < bitmap.Width; x++)
        {
            for (int y = 0; y < bitmap.Height; y++)
            {
                if (y % 2 == 0)
                {
                    Assert.Equal(Color.FromArgb(255, 211, 211, 211), bitmap.GetPixel(x, y));
                }
                else
                {
                    Assert.Equal(Color.FromArgb(0, 0, 0, 0), bitmap.GetPixel(x, y));
                }
            }
        }
    }

    [Theory]
    [InlineData(PixelFormat.Format24bppRgb)]
    [InlineData(PixelFormat.Format32bppRgb)]
    [InlineData(PixelFormat.Format32bppArgb)]
    public void MakeTransparent_CustomColorExists_SetsMatchingPixelsToTransparent(PixelFormat format)
    {
        // An explicit key removes only matching pixels, including when RGB storage must be converted.
        using Bitmap bitmap = new(10, 10, format);
        for (int x = 0; x < bitmap.Width; x++)
        {
            for (int y = 0; y < bitmap.Height; y++)
            {
                if (y % 2 == 0)
                {
                    bitmap.SetPixel(x, y, Color.Blue);
                }
                else
                {
                    bitmap.SetPixel(x, y, Color.Red);
                }
            }
        }

        bitmap.MakeTransparent(Color.Blue);
        Assert.Equal(PixelFormat.Format32bppArgb, bitmap.PixelFormat);
        for (int x = 0; x < bitmap.Width; x++)
        {
            for (int y = 0; y < bitmap.Height; y++)
            {
                if (y % 2 == 0)
                {
                    Assert.Equal(Color.FromArgb(0, 0, 0, 0), bitmap.GetPixel(x, y));
                }
                else
                {
                    Assert.Equal(Color.FromArgb(255, 255, 0, 0), bitmap.GetPixel(x, y));
                }
            }
        }
    }

    [Theory]
    [InlineData(PixelFormat.Format24bppRgb)]
    [InlineData(PixelFormat.Format32bppRgb)]
    [InlineData(PixelFormat.Format32bppArgb)]
    public void MakeTransparent_CustomColorDoesNotExist_PreservesPixels(PixelFormat format)
    {
        // Even a missing key converts the format, without changing any pixel colors.
        using Bitmap bitmap = new(10, 10, format);
        for (int x = 0; x < bitmap.Width; x++)
        {
            for (int y = 0; y < bitmap.Height; y++)
            {
                bitmap.SetPixel(x, y, Color.Blue);
            }
        }

        bitmap.MakeTransparent(Color.Red);
        Assert.Equal(PixelFormat.Format32bppArgb, bitmap.PixelFormat);
        for (int x = 0; x < bitmap.Width; x++)
        {
            for (int y = 0; y < bitmap.Height; y++)
            {
                Assert.Equal(Color.FromArgb(255, 0, 0, 255), bitmap.GetPixel(x, y));
            }
        }
    }

    [Theory]
    [InlineData(PixelFormat.Format1bppIndexed, true, true)]
    [InlineData(PixelFormat.Format4bppIndexed, true, true)]
    [InlineData(PixelFormat.Format8bppIndexed, true, true)]
    [InlineData(PixelFormat.Format1bppIndexed, false, true)]
    [InlineData(PixelFormat.Format4bppIndexed, false, true)]
    [InlineData(PixelFormat.Format8bppIndexed, false, true)]
    [InlineData(PixelFormat.Format1bppIndexed, false, false)]
    [InlineData(PixelFormat.Format4bppIndexed, false, false)]
    [InlineData(PixelFormat.Format8bppIndexed, false, false)]
    public void MakeTransparent_Indexed_ConvertsToArgb(PixelFormat format, bool useDefaultKey, bool keyExists)
    {
        // Both overloads expand palette indices to ARGB, preserving non-key pixels even for an absent key.
        using Bitmap bitmap = new(2, 2, format);
        ColorPalette palette = bitmap.Palette;
        palette.Entries[0] = Color.Red;
        palette.Entries[1] = Color.Blue;
        bitmap.Palette = palette;
        BitmapData data = bitmap.LockBits(new Rectangle(0, 0, 2, 2), ImageLockMode.WriteOnly, format);
        try
        {
            for (int y = 0; y < 2; y++)
            {
                byte indices = format switch
                {
                    PixelFormat.Format1bppIndexed => y == 0 ? (byte)0x80 : (byte)0x40,
                    PixelFormat.Format4bppIndexed => y == 0 ? (byte)0x10 : (byte)0x01,
                    _ => (byte)(1 - y)
                };
                Marshal.WriteByte(data.Scan0, y * data.Stride, indices);
                if (format == PixelFormat.Format8bppIndexed)
                {
                    Marshal.WriteByte(data.Scan0, (y * data.Stride) + 1, (byte)y);
                }
            }
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        Assert.Equal(Color.Blue.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(1, 0).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(0, 1).ToArgb());
        Assert.Equal(Color.Blue.ToArgb(), bitmap.GetPixel(1, 1).ToArgb());

        if (useDefaultKey)
        {
            bitmap.MakeTransparent();
        }
        else
        {
            bitmap.MakeTransparent(keyExists ? Color.Red : Color.Lime);
        }

        Assert.Equal(PixelFormat.Format32bppArgb, bitmap.PixelFormat);
        Assert.Equal(ImageFormat.MemoryBmp, bitmap.RawFormat);
        Assert.Equal(new Size(2, 2), bitmap.Size);
        Assert.Equal(Color.Blue.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());
        Assert.Equal(keyExists ? 0 : Color.Red.ToArgb(), bitmap.GetPixel(1, 0).ToArgb());
        Assert.Equal(keyExists ? 0 : Color.Red.ToArgb(), bitmap.GetPixel(0, 1).ToArgb());
        Assert.Equal(Color.Blue.ToArgb(), bitmap.GetPixel(1, 1).ToArgb());
    }

    [Theory]
    [InlineData(PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format32bppPArgb)]
    public void MakeTransparent_ExistingAlpha_PreservesNonMatchingPixels(PixelFormat format)
    {
        // Explicit keying removes red without discarding existing transparency or opaque dark pixels.
        using Bitmap bitmap = new(5, 1, format);
        bitmap.SetPixel(0, 0, Color.Red);
        bitmap.SetPixel(1, 0, Color.FromArgb(128, 0, 0, 0));
        bitmap.SetPixel(2, 0, Color.Black);
        bitmap.SetPixel(3, 0, Color.FromArgb(0, 0, 0, 0));
        bitmap.SetPixel(4, 0, Color.FromArgb(128, 0, 0, 255));
        Color translucentBlue = bitmap.GetPixel(4, 0);

        bitmap.MakeTransparent(Color.Red);

        Assert.Equal(PixelFormat.Format32bppArgb, bitmap.PixelFormat);
        Assert.Equal(0, bitmap.GetPixel(0, 0).ToArgb());
        Assert.Equal(Color.FromArgb(128, 0, 0, 0), bitmap.GetPixel(1, 0));
        Assert.Equal(Color.Black.ToArgb(), bitmap.GetPixel(2, 0).ToArgb());
        Assert.Equal(0, bitmap.GetPixel(3, 0).ToArgb());
        Color actualBlue = bitmap.GetPixel(4, 0);
        Assert.Equal(translucentBlue.A, actualBlue.A);
        Assert.Equal(translucentBlue.R, actualBlue.R);
        Assert.Equal(translucentBlue.G, actualBlue.G);
        Assert.InRange((int)actualBlue.B, translucentBlue.B - 1, translucentBlue.B + 1);
    }

    [Theory]
    [InlineData(PixelFormat.Format32bppArgb, 0)]
    [InlineData(PixelFormat.Format32bppArgb, 128)]
    [InlineData(PixelFormat.Format32bppArgb, 254)]
    [InlineData(PixelFormat.Format32bppPArgb, 0)]
    [InlineData(PixelFormat.Format32bppPArgb, 128)]
    [InlineData(PixelFormat.Format32bppPArgb, 254)]
    public void MakeTransparent_TransparentDefaultKey_PreservesAllPixels(PixelFormat format, int alpha)
    {
        // A non-opaque bottom-left key is a no-op, not a request to remove opaque black.
        using Bitmap bitmap = new(2, 2, format);
        bitmap.SetPixel(0, 0, Color.Black);
        bitmap.SetPixel(1, 0, Color.FromArgb(255, 1, 1, 1));
        bitmap.SetPixel(0, 1, Color.FromArgb(alpha, 0, 0, 0));
        bitmap.SetPixel(1, 1, Color.Red);

        bitmap.MakeTransparent();

        Assert.Equal(format, bitmap.PixelFormat);
        Assert.Equal(new Size(2, 2), bitmap.Size);
        Assert.Equal(Color.Black.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());
        Assert.Equal(Color.FromArgb(255, 1, 1, 1), bitmap.GetPixel(1, 0));
        Assert.Equal(Color.FromArgb(alpha, 0, 0, 0), bitmap.GetPixel(0, 1));
        Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(1, 1).ToArgb());
    }

    [Fact]
    public void MakeTransparent_Disposed_ThrowsArgumentException()
    {
        Bitmap bitmap = new(1, 1);
        bitmap.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, bitmap.MakeTransparent);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.MakeTransparent(Color.Red));
    }

    [Fact]
    public void MakeTransparent_GrayscalePixelFormat_ThrowsArgumentException()
    {
        using Bitmap bitmap = new(1, 1, PixelFormat.Format16bppGrayScale);
        AssertExtensions.Throws<ArgumentException>(null, bitmap.MakeTransparent);

        try
        {
            bitmap.MakeTransparent(Color.Red);
        }
        catch (ExternalException)
        {
            // This stopped throwing on Windows 11 and then started again.
        }
    }

    [Fact]
    public void MakeTransparent_Icon_ThrowsInvalidOperationException()
    {
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("16x16_one_entry_4bit.ico"));
        Assert.Throws<InvalidOperationException>(() => bitmap.MakeTransparent(Color.Red));
    }

    public static IEnumerable<TheoryDataRow<PixelFormat, int, int, Color, Color>> SetPixel_TestData()
    {
        PixelFormat[] formats =
        [
            PixelFormat.Format24bppRgb,
            PixelFormat.Format32bppRgb,
            PixelFormat.Format32bppArgb,
            PixelFormat.Format32bppPArgb
        ];
        (int X, int Y)[] coordinates = [(0, 0), (2, 0), (0, 3), (2, 3), (1, 1)];
        Color color = Color.FromArgb(128, 64, 32, 16);
        foreach (PixelFormat format in formats)
        {
            Color expected = format switch
            {
                PixelFormat.Format32bppArgb => color,
                PixelFormat.Format32bppPArgb => Color.FromArgb(128, 63, 31, 15),
                _ => Color.FromArgb(255, 64, 32, 16)
            };
            foreach ((int x, int y) in coordinates)
            {
                yield return new(format, x, y, color, expected);
            }
        }

        foreach (int alpha in new[] { 0, 1, 73, 254, 255 })
        {
            Color argb = Color.FromArgb(alpha, 19, 137, 241);
            yield return new(PixelFormat.Format32bppArgb, 1, 1, argb, argb);
        }
    }

    [Theory]
    [MemberData(nameof(SetPixel_TestData))]
    public void SetPixel_ValidPixelFormat_Success(PixelFormat format, int x, int y, Color color, Color expected)
    {
        // Writing a boundary or interior pixel must preserve every independently initialized neighbor.
        using Bitmap bitmap = new(3, 4, format);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.Blue);
        }

        bitmap.SetPixel(x, y, color);
        for (int row = 0; row < bitmap.Height; row++)
        {
            for (int column = 0; column < bitmap.Width; column++)
            {
                Color expectedPixel = column == x && row == y ? expected : Color.FromArgb(255, 0, 0, 255);
                Assert.Equal(expectedPixel, bitmap.GetPixel(column, row));
            }
        }
    }

    [Theory]
    [InlineData(PixelFormat.Format1bppIndexed)]
    [InlineData(PixelFormat.Format4bppIndexed)]
    [InlineData(PixelFormat.Format8bppIndexed)]
    public void SetPixel_IndexedPixelFormat_ThrowsInvalidOperationException(PixelFormat format)
    {
        using Bitmap bitmap = new(1, 1, format);
        Assert.Throws<InvalidOperationException>(() => bitmap.SetPixel(0, 0, Color.Red));
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(3)]
    [InlineData(int.MaxValue)]
    public void SetPixel_InvalidX_ThrowsArgumentOutOfRangeException(int x)
    {
        // Reject values outside the width, including integer extremes.
        using Bitmap bitmap = new(3, 2);
        AssertExtensions.Throws<ArgumentOutOfRangeException>("x", () => bitmap.SetPixel(x, 0, Color.Red));
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public void SetPixel_InvalidY_ThrowsArgumentOutOfRangeException(int y)
    {
        // Reject values outside the height independently of the larger width.
        using Bitmap bitmap = new(3, 2);
        AssertExtensions.Throws<ArgumentOutOfRangeException>("y", () => bitmap.SetPixel(0, y, Color.Red));
    }

    [Fact]
    public void SetPixel_GrayScalePixelFormat_ThrowsArgumentException()
    {
        using Bitmap bitmap = new(1, 1, PixelFormat.Format16bppGrayScale);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.SetPixel(0, 0, Color.Red));
    }

    [Fact]
    public void SetPixel_Disposed_ThrowsArgumentException()
    {
        Bitmap bitmap = new(1, 1);
        bitmap.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.SetPixel(0, 0, Color.Red));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(float.PositiveInfinity, float.PositiveInfinity)]
    [InlineData(float.MaxValue, float.MaxValue)]
    public void SetResolution_ValidDpi_Success(float xDpi, float yDpi)
    {
        using Bitmap bitmap = new(1, 1);
        bitmap.SetResolution(xDpi, yDpi);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(float.NaN)]
    [InlineData(float.NegativeInfinity)]
    public void SetResolution_InvalidXDpi_ThrowsArgumentException(float xDpi)
    {
        using Bitmap bitmap = new(1, 1);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.SetResolution(xDpi, 1));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(float.NaN)]
    [InlineData(float.NegativeInfinity)]
    public void SetResolution_InvalidYDpi_ThrowsArgumentException(float yDpi)
    {
        using Bitmap bitmap = new(1, 1);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.SetResolution(1, yDpi));
    }

    [Fact]
    public void SetResolution_Disposed_ThrowsArgumentException()
    {
        Bitmap bitmap = new(1, 1);
        bitmap.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.SetResolution(1, 1));
    }

    public static IEnumerable<TheoryDataRow<Bitmap, Rectangle, ImageLockMode, PixelFormat, int, int>> LockBits_TestData()
    {
        static Bitmap bitmap() => new(2, 2, PixelFormat.Format32bppArgb);
        yield return new(bitmap(), new Rectangle(0, 0, 2, 2), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb, 8, 1);
        yield return new(bitmap(), new Rectangle(0, 0, 2, 2), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb, 8, 3);
        yield return new(bitmap(), new Rectangle(0, 0, 2, 2), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb, 8, 2);

        yield return new(new Bitmap(100, 100, PixelFormat.Format32bppRgb), new Rectangle(0, 0, 100, 100), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb, 400, 1);
        yield return new(new Bitmap(100, 100, PixelFormat.Format32bppRgb), new Rectangle(0, 0, 100, 100), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb, 400, 3);
        yield return new(new Bitmap(100, 100, PixelFormat.Format32bppRgb), new Rectangle(0, 0, 100, 100), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb, 400, 2);

        yield return new(new Bitmap(100, 100, PixelFormat.Format32bppRgb), new Rectangle(0, 0, 100, 100), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb, 300, 65537);
        yield return new(new Bitmap(100, 100, PixelFormat.Format32bppRgb), new Rectangle(0, 0, 100, 100), ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb, 300, 65539);
        yield return new(new Bitmap(100, 100, PixelFormat.Format32bppRgb), new Rectangle(0, 0, 100, 100), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb, 300, 65538);

        yield return new(new Bitmap(100, 100, PixelFormat.Format24bppRgb), new Rectangle(0, 0, 100, 100), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb, 300, 1);
        yield return new(new Bitmap(100, 100, PixelFormat.Format24bppRgb), new Rectangle(0, 0, 100, 100), ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb, 300, 3);
        yield return new(new Bitmap(100, 100, PixelFormat.Format24bppRgb), new Rectangle(0, 0, 100, 100), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb, 300, 2);

        yield return new(new Bitmap(100, 100, PixelFormat.Format24bppRgb), new Rectangle(0, 0, 100, 100), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb, 400, 65537);
        yield return new(new Bitmap(100, 100, PixelFormat.Format24bppRgb), new Rectangle(0, 0, 100, 100), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb, 400, 65539);
        yield return new(new Bitmap(100, 100, PixelFormat.Format24bppRgb), new Rectangle(0, 0, 100, 100), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb, 400, 65538);

        yield return new(new Bitmap(100, 100, PixelFormat.Format8bppIndexed), new Rectangle(0, 0, 100, 100), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb, 300, 65537);

        yield return new(new Bitmap(100, 100, PixelFormat.Format8bppIndexed), new Rectangle(0, 0, 100, 100), ImageLockMode.ReadOnly, PixelFormat.Format8bppIndexed, 100, 1);
        yield return new(new Bitmap(100, 100, PixelFormat.Format8bppIndexed), new Rectangle(0, 0, 100, 100), ImageLockMode.ReadWrite, PixelFormat.Format8bppIndexed, 100, 3);
        yield return new(new Bitmap(100, 100, PixelFormat.Format8bppIndexed), new Rectangle(0, 0, 100, 100), ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed, 100, 2);

        yield return new(new Bitmap(184, 184, PixelFormat.Format1bppIndexed), new Rectangle(0, 0, 184, 184), ImageLockMode.ReadOnly, PixelFormat.Format1bppIndexed, 24, 1);
        yield return new(new Bitmap(184, 184, PixelFormat.Format1bppIndexed), new Rectangle(0, 0, 184, 184), ImageLockMode.ReadWrite, PixelFormat.Format1bppIndexed, 24, 3);
        yield return new(new Bitmap(184, 184, PixelFormat.Format1bppIndexed), new Rectangle(0, 0, 184, 184), ImageLockMode.WriteOnly, PixelFormat.Format1bppIndexed, 24, 2);

        yield return new(bitmap(), new Rectangle(1, 1, 1, 1), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb, 8, 1);
        yield return new(bitmap(), new Rectangle(1, 1, 1, 1), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb, 8, 3);
        yield return new(bitmap(), new Rectangle(1, 1, 1, 1), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb, 8, 2);

        yield return new(bitmap(), new Rectangle(1, 1, 1, 1), ImageLockMode.ReadOnly - 1, PixelFormat.Format32bppArgb, 8, 0);

        yield return new(bitmap(), new Rectangle(0, 0, 2, 2), ImageLockMode.WriteOnly, PixelFormat.Format16bppGrayScale, 4, 65538);

        yield return new(new Bitmap(100, 100, PixelFormat.Format32bppRgb), new Rectangle(0, 0, 100, 100), ImageLockMode.ReadOnly, PixelFormat.Format8bppIndexed, 100, 65537);
        yield return new(new Bitmap(100, 100, PixelFormat.Format32bppRgb), new Rectangle(0, 0, 100, 100), ImageLockMode.ReadWrite, PixelFormat.Format8bppIndexed, 100, 65539);
        yield return new(new Bitmap(100, 100, PixelFormat.Format32bppRgb), new Rectangle(0, 0, 100, 100), ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed, 100, 65538);

        yield return new(new Bitmap(100, 100, PixelFormat.Format8bppIndexed), new Rectangle(0, 0, 100, 100), ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb, 300, 65539);
        yield return new(new Bitmap(100, 100, PixelFormat.Format8bppIndexed), new Rectangle(0, 0, 100, 100), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb, 300, 65538);
    }

    [Theory(Skip = "Condition not met", SkipType = typeof(PlatformDetection), SkipUnless = nameof(PlatformDetection.IsNotArm64Process))] // [ActiveIssue("https://github.com/dotnet/winforms/issues/8817")]
    [MemberData(nameof(LockBits_TestData))]
    public void LockBits_Invoke_Success(Bitmap bitmap, Rectangle rectangle, ImageLockMode lockMode, PixelFormat pixelFormat, int expectedStride, int expectedReserved)
    {
        try
        {
            BitmapData data = bitmap.LockBits(rectangle, lockMode, pixelFormat);
            Assert.Equal(pixelFormat, data.PixelFormat);
            Assert.Equal(rectangle.Width, data.Width);
            Assert.Equal(rectangle.Height, data.Height);
            Assert.Equal(expectedStride, data.Stride);

            // "Reserved" is documented as "Reserved. Do not use.", so it's not clear whether we actually need to test this in any unit tests.
            Assert.Equal(expectedReserved, data.Reserved);

            // Locking with 16bppGrayscale succeeds, but the data can't be unlocked.
            if (pixelFormat == PixelFormat.Format16bppGrayScale)
            {
                AssertExtensions.Throws<ArgumentException>(null, () => bitmap.UnlockBits(data));
            }
            else
            {
                bitmap.UnlockBits(data);
            }
        }
        finally
        {
            bitmap.Dispose();
        }
    }

    [Theory]
    [InlineData(ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb, false)]
    [InlineData(ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb, false)]
    [InlineData(ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb, false)]
    [InlineData(ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb, false)]
    [InlineData(ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb, false)]
    [InlineData(ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb, false)]
    [InlineData(ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb, true)]
    [InlineData(ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb, true)]
    [InlineData(ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb, true)]
    [InlineData(ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb, true)]
    [InlineData(ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb, true)]
    [InlineData(ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb, true)]
    public void LockBits_MapsRows(ImageLockMode mode, PixelFormat format, bool subrectangle)
    {
        // Full-image and non-origin multi-row locks must map pixels and write back only the selected rectangle.
        using Bitmap bitmap = new(5, 4, PixelFormat.Format32bppArgb);
        byte[] expected = CreateLockBitsPixels(format);
        WriteLockBitsPixels(bitmap, expected);
        Rectangle rectangle = subrectangle ? new(2, 1, 3, 2) : new(0, 0, 5, 4);
        int bytesPerPixel = Image.GetPixelFormatSize(format) / 8;
        BitmapData data = bitmap.LockBits(rectangle, mode, format);
        try
        {
            Assert.Equal(rectangle.Width, data.Width);
            Assert.Equal(rectangle.Height, data.Height);
            Assert.Equal(format, data.PixelFormat);
            Assert.Equal(format == PixelFormat.Format24bppRgb ? (rectangle.Width * 3 + 3) & ~3 : 20, data.Stride);
            Assert.NotEqual(IntPtr.Zero, data.Scan0);
            for (int y = 0; y < rectangle.Height; y++)
            {
                for (int x = 0; x < rectangle.Width; x++)
                {
                    for (int channel = 0; channel < bytesPerPixel; channel++)
                    {
                        int imageOffset = ((y + rectangle.Y) * 5 + x + rectangle.X) * 4 + channel;
                        int lockOffset = y * data.Stride + x * bytesPerPixel + channel;
                        if (mode != ImageLockMode.WriteOnly)
                        {
                            Assert.Equal(expected[imageOffset], Marshal.ReadByte(data.Scan0, lockOffset));
                        }

                        if (mode != ImageLockMode.ReadOnly)
                        {
                            byte value = (byte)(100 + y * 20 + x * 4 + channel);
                            Marshal.WriteByte(data.Scan0, lockOffset, value);
                            expected[imageOffset] = value;
                        }
                    }
                }
            }
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        AssertLockBitsPixels(bitmap, expected);
    }

    [Theory]
    [InlineData(ImageLockMode.ReadOnly, false, false)]
    [InlineData(ImageLockMode.WriteOnly, false, false)]
    [InlineData(ImageLockMode.ReadWrite, false, false)]
    [InlineData(ImageLockMode.ReadOnly, true, false)]
    [InlineData(ImageLockMode.WriteOnly, true, false)]
    [InlineData(ImageLockMode.ReadWrite, true, false)]
    [InlineData(ImageLockMode.ReadOnly, false, true)]
    [InlineData(ImageLockMode.WriteOnly, false, true)]
    [InlineData(ImageLockMode.ReadWrite, false, true)]
    [InlineData(ImageLockMode.ReadOnly, true, true)]
    [InlineData(ImageLockMode.WriteOnly, true, true)]
    [InlineData(ImageLockMode.ReadWrite, true, true)]
    public unsafe void LockBits_UserInputBuffer_MapsRows(ImageLockMode mode, bool negativeStride, bool subrectangle)
    {
        // Caller-owned rows, including bottom-up storage, must map pixels without writing outside the pitched rows.
        using Bitmap bitmap = new(5, 4, PixelFormat.Format32bppArgb);
        byte[] expected = CreateLockBitsPixels();
        WriteLockBitsPixels(bitmap, expected);
        Rectangle rectangle = subrectangle ? new(2, 1, 3, 2) : new(0, 0, 5, 4);
        const int Pitch = 24;
        // Either stride sign remains inside the allocation even if a native regression reverses it.
        const int GuardSize = Pitch * 4;
        const byte Sentinel = 0xCC;
        byte[] buffer = new byte[GuardSize + Pitch * 4 + GuardSize];
        Array.Fill(buffer, Sentinel);
        int stride = negativeStride ? -Pitch : Pitch;
        int firstRow = GuardSize + (negativeStride ? (rectangle.Height - 1) * Pitch : 0);
        fixed (byte* pointer = buffer)
        {
            IntPtr scan0 = (IntPtr)(pointer + firstRow);
            BitmapData supplied = new()
            {
                Width = rectangle.Width,
                Height = rectangle.Height,
                Stride = stride,
                PixelFormat = PixelFormat.Format24bppRgb,
                Scan0 = scan0
            };
            BitmapData data = bitmap.LockBits(rectangle, mode | ImageLockMode.UserInputBuffer, PixelFormat.Format24bppRgb, supplied);
            try
            {
                Assert.Same(supplied, data);
                Assert.Equal(rectangle.Width, data.Width);
                Assert.Equal(rectangle.Height, data.Height);
                Assert.Equal(stride, data.Stride);
                Assert.Equal(PixelFormat.Format24bppRgb, data.PixelFormat);
                Assert.Equal(scan0, data.Scan0);
                for (int y = 0; y < rectangle.Height; y++)
                {
                    for (int x = 0; x < rectangle.Width; x++)
                    {
                        for (int channel = 0; channel < 3; channel++)
                        {
                            int imageOffset = ((y + rectangle.Y) * 5 + x + rectangle.X) * 4 + channel;
                            int bufferOffset = firstRow + y * stride + x * 3 + channel;
                            if (mode != ImageLockMode.WriteOnly)
                            {
                                Assert.Equal(expected[imageOffset], buffer[bufferOffset]);
                            }

                            byte value = (byte)(100 + y * 20 + x * 4 + channel);
                            buffer[bufferOffset] = value;
                            if (mode != ImageLockMode.ReadOnly)
                            {
                                expected[imageOffset] = value;
                            }
                        }
                    }
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }

        for (int offset = 0; offset < buffer.Length; offset++)
        {
            int relative = offset - GuardSize;
            bool activeRow = relative >= 0 && relative < rectangle.Height * Pitch;
            if (!activeRow)
            {
                Assert.Equal(Sentinel, buffer[offset]);
            }
        }

        AssertLockBitsPixels(bitmap, expected);
    }

    [Theory]
    [InlineData(ImageLockMode.ReadOnly)]
    [InlineData(ImageLockMode.WriteOnly)]
    [InlineData(ImageLockMode.ReadWrite)]
    public void LockBits_UserInputBuffer_NullScan0_ThrowsArgumentException(ImageLockMode mode)
    {
        // Combined user-buffer modes require storage; rejection must leave the bitmap lockable.
        using Bitmap bitmap = new(4, 4, PixelFormat.Format32bppArgb);
        BitmapData supplied = new() { Width = 4, Height = 4, Stride = 16, PixelFormat = PixelFormat.Format32bppArgb };
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.LockBits(new(0, 0, 4, 4), mode | ImageLockMode.UserInputBuffer, PixelFormat.Format32bppArgb, supplied));
        Assert.Equal(IntPtr.Zero, supplied.Scan0);
        BitmapData data = bitmap.LockBits(new(0, 0, 4, 4), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        bitmap.UnlockBits(data);
    }

    [Theory]
    [InlineData(ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb)]
    [InlineData(ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb)]
    [InlineData(ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb)]
    [InlineData(ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb)]
    [InlineData(ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb)]
    [InlineData(ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb)]
    public void LockBits_SuppliedBitmapData_OverwritesStaleFields(ImageLockMode mode, PixelFormat format)
    {
        // A caller-supplied descriptor is filled in place; stale values, including Reserved, never survive a lock.
        using Bitmap bitmap = new(5, 4, PixelFormat.Format32bppArgb);
        Rectangle rectangle = new(2, 1, 3, 2);
        // Converted locks use a packed copy; same-format locks expose the bitmap's own row pitch.
        int expectedStride = format == PixelFormat.Format24bppRgb ? (rectangle.Width * 3 + 3) & ~3 : bitmap.Width * 4;

        int expectedReserved = GetNativeLockReserved(bitmap.Size, bitmap.PixelFormat, rectangle, mode, format);
        int staleReserved = ~expectedReserved;
        BitmapData supplied = new();

        for (int attempt = 0; attempt < 2; attempt++)
        {
            // The same descriptor is reused for a second lock, reseeded so carried-over values cannot pass.
            supplied.Width = 99;
            supplied.Height = 98;
            supplied.Stride = 97;
            supplied.PixelFormat = PixelFormat.Format1bppIndexed;
            supplied.Scan0 = 12345;
            supplied.Reserved = staleReserved;

            BitmapData data = bitmap.LockBits(rectangle, mode, format, supplied);
            try
            {
                Assert.Same(supplied, data);
                Assert.Equal(rectangle.Width, data.Width);
                Assert.Equal(rectangle.Height, data.Height);
                Assert.Equal(expectedStride, data.Stride);
                Assert.Equal(format, data.PixelFormat);
                Assert.NotEqual(IntPtr.Zero, data.Scan0);
                Assert.NotEqual((IntPtr)12345, data.Scan0);
                Assert.Equal(expectedReserved, data.Reserved);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }
    }

    [Fact]
    public unsafe void UnlockBits_IgnoresReplacedScan0()
    {
        // Unlocking a library-owned conversion buffer commits the locked copy and never touches an address the caller
        // assigned afterwards. Locking in a different format forces a temporary copy, so the commit happens during unlock.
        using Bitmap bitmap = new(1, 1, PixelFormat.Format32bppArgb);
        bitmap.SetPixel(0, 0, Color.Red);
        BitmapData data = bitmap.LockBits(new(0, 0, 1, 1), ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
        Assert.Equal(PixelFormat.Format24bppRgb, data.PixelFormat);

        // 24bpp pixels are stored as blue, green, red.
        Marshal.WriteByte(data.Scan0, 0, 0xFF);
        Marshal.WriteByte(data.Scan0, 1, 0x00);
        Marshal.WriteByte(data.Scan0, 2, 0x00);

        const byte Sentinel = 0xCC;
        byte[] replacement = new byte[16];
        Array.Fill(replacement, Sentinel);
        fixed (byte* pointer = replacement)
        {
            data.Scan0 = (IntPtr)pointer;
            data.Stride = 4;
            bitmap.UnlockBits(data);
        }

        Assert.All(replacement, value => Assert.Equal(Sentinel, value));
        Assert.Equal(Color.Blue.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());
    }

    [Fact]
    public unsafe void UnlockBits_UserInputBuffer_ReleasesCallerBuffer()
    {
        // After unlocking, the bitmap neither reads from nor writes to the caller-owned buffer.
        using Bitmap bitmap = new(2, 2, PixelFormat.Format32bppArgb);
        Rectangle rectangle = new(0, 0, 2, 2);
        const ImageLockMode Mode = ImageLockMode.ReadWrite | ImageLockMode.UserInputBuffer;
        int expectedReserved = GetNativeLockReserved(bitmap.Size, bitmap.PixelFormat, rectangle, Mode, PixelFormat.Format32bppArgb);
        int[] buffer = new int[4];
        fixed (int* pointer = buffer)
        {
            BitmapData supplied = new()
            {
                Width = 2,
                Height = 2,
                Stride = 8,
                PixelFormat = PixelFormat.Format32bppArgb,
                Scan0 = (IntPtr)pointer,
                Reserved = ~expectedReserved
            };

            bitmap.LockBits(rectangle, Mode, PixelFormat.Format32bppArgb, supplied);
            try
            {
                Assert.Equal(expectedReserved, supplied.Reserved);
                buffer[0] = Color.Green.ToArgb();
            }
            finally
            {
                bitmap.UnlockBits(supplied);
            }

            // Unlocking only releases the lock; the descriptor keeps describing the caller's buffer.
            Assert.Equal((IntPtr)pointer, supplied.Scan0);
            Assert.Equal(8, supplied.Stride);
            Assert.Equal(Color.Green.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());

            const int Sentinel = unchecked((int)0xCCCCCCCC);
            Array.Fill(buffer, Sentinel);
            Assert.Equal(Color.Green.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());

            bitmap.SetPixel(1, 1, Color.Red);
            BitmapData data = bitmap.LockBits(new(0, 0, 2, 2), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                Assert.NotEqual((IntPtr)pointer, data.Scan0);
                Marshal.WriteInt32(data.Scan0, Color.Blue.ToArgb());
            }
            finally
            {
                bitmap.UnlockBits(data);
            }

            Assert.All(buffer, value => Assert.Equal(Sentinel, value));
            Assert.Equal(Color.Blue.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());
            Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(1, 1).ToArgb());
        }
    }

    // Locks an equivalent GDI+ bitmap without the managed wrapper and returns the opaque Reserved value GDI+ produces.
    // Callers hold a live Bitmap, so GDI+ is already initialized.
    private static unsafe int GetNativeLockReserved(Size size, PixelFormat bitmapFormat, Rectangle rectangle, ImageLockMode mode, PixelFormat lockFormat)
    {
        Assert.Equal(0, GdipCreateBitmapFromScan0(size.Width, size.Height, 0, (int)bitmapFormat, null, out nint nativeBitmap));
        try
        {
            int bytesPerPixel = Image.GetPixelFormatSize(lockFormat) / 8;
            int stride = (rectangle.Width * bytesPerPixel + 3) & ~3;
            byte[] userBuffer = new byte[stride * rectangle.Height];
            fixed (byte* scan0 = userBuffer)
            {
                NativeBitmapData data = new()
                {
                    Width = (uint)rectangle.Width,
                    Height = (uint)rectangle.Height,
                    Stride = stride,
                    PixelFormat = (int)lockFormat,
                    Scan0 = (nint)scan0
                };

                Assert.Equal(0, GdipBitmapLockBits(nativeBitmap, &rectangle, (uint)mode, (int)lockFormat, &data));
                int reserved = (int)data.Reserved;
                Assert.Equal(0, GdipBitmapUnlockBits(nativeBitmap, &data));
                return reserved;
            }
        }
        finally
        {
            Assert.Equal(0, GdipDisposeImage(nativeBitmap));
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeBitmapData
    {
        public uint Width;
        public uint Height;
        public int Stride;
        public int PixelFormat;
        public nint Scan0;
        public nuint Reserved;
    }

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern unsafe int GdipCreateBitmapFromScan0(int width, int height, int stride, int format, byte* scan0, out nint bitmap);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern unsafe int GdipBitmapLockBits(nint bitmap, Rectangle* rect, uint flags, int format, NativeBitmapData* lockedBitmapData);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern unsafe int GdipBitmapUnlockBits(nint bitmap, NativeBitmapData* lockedBitmapData);

    [DllImport("gdiplus.dll", ExactSpelling = true)]
    private static extern int GdipDisposeImage(nint image);

    private static byte[] CreateLockBitsPixels(PixelFormat format = PixelFormat.Format24bppRgb)
    {
        byte[] pixels = new byte[5 * 4 * 4];
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 5; x++)
            {
                int offset = (y * 5 + x) * 4;
                pixels[offset] = (byte)(10 + x);
                pixels[offset + 1] = (byte)(40 + y);
                pixels[offset + 2] = (byte)(70 + x + y * 5);
                pixels[offset + 3] = format == PixelFormat.Format32bppArgb ? (byte)(128 + x + y * 5) : (byte)255;
            }
        }

        return pixels;
    }

    private static void WriteLockBitsPixels(Bitmap bitmap, byte[] pixels)
    {
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 5; x++)
            {
                int offset = (y * 5 + x) * 4;
                bitmap.SetPixel(x, y, Color.FromArgb(pixels[offset + 3], pixels[offset + 2], pixels[offset + 1], pixels[offset]));
            }
        }
    }

    private static void AssertLockBitsPixels(Bitmap bitmap, byte[] expected)
    {
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 5; x++)
            {
                int offset = (y * 5 + x) * 4;
                Color color = Color.FromArgb(expected[offset + 3], expected[offset + 2], expected[offset + 1], expected[offset]);
                Assert.Equal(color, bitmap.GetPixel(x, y));
            }
        }
    }

    [Fact]
    public void LockBits_NullBitmapData_ThrowsArgumentNullException()
    {
        using Bitmap bitmap = new(1, 1);
        AssertExtensions.Throws<ArgumentNullException>("bitmapData", () => bitmap.LockBits(Rectangle.Empty, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb, null));
    }

    [Theory]
    [InlineData(-1, 0, 1, 1)]
    [InlineData(2, 0, 1, 1)]
    [InlineData(0, -1, 1, 1)]
    [InlineData(0, 2, 1, 1)]
    [InlineData(0, 0, -1, 1)]
    [InlineData(0, 0, 3, 1)]
    [InlineData(0, 0, 1, -1)]
    [InlineData(0, 0, 1, 3)]
    [InlineData(1, 0, 2, 1)]
    [InlineData(1, 1, 1, 0)]
    [InlineData(1, 1, 0, 1)]
    public void LockBits_InvalidRect_ThrowsArgumentException(int x, int y, int width, int height)
    {
        using Bitmap bitmap = new(2, 2);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.LockBits(new Rectangle(x, y, width, height), ImageLockMode.ReadOnly, bitmap.PixelFormat));

        BitmapData bitmapData = new();
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.LockBits(new Rectangle(x, y, width, height), ImageLockMode.ReadOnly, bitmap.PixelFormat, bitmapData));
        Assert.Equal(IntPtr.Zero, bitmapData.Scan0);
    }

    [Theory]
    [InlineData(PixelFormat.DontCare)]
    [InlineData(PixelFormat.Max)]
    [InlineData(PixelFormat.Indexed)]
    [InlineData(PixelFormat.Gdi)]
    [InlineData(PixelFormat.Alpha)]
    [InlineData(PixelFormat.PAlpha)]
    [InlineData(PixelFormat.Extended)]
    [InlineData(PixelFormat.Canonical)]
    public void LockBits_InvalidPixelFormat_ThrowsArgumentException(PixelFormat format)
    {
        using Bitmap bitmap = new(1, 1);
        foreach (ImageLockMode lockMode in Enum.GetValues(typeof(ImageLockMode)))
        {
            AssertExtensions.Throws<ArgumentException>(null, () => bitmap.LockBits(new Rectangle(0, 0, 1, 1), lockMode, format));

            BitmapData bitmapData = new();
            AssertExtensions.Throws<ArgumentException>(null, () => bitmap.LockBits(new Rectangle(0, 0, 1, 1), lockMode, format, bitmapData));
            Assert.Equal(IntPtr.Zero, bitmapData.Scan0);
        }
    }

    [Fact]
    public void LockBits_ReadOnlyGrayscale_ThrowsArgumentException()
    {
        using Bitmap bitmap = new(1, 1);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadOnly, PixelFormat.Format16bppGrayScale));
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadOnly, PixelFormat.Format16bppGrayScale, new BitmapData()));

        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadWrite, PixelFormat.Format16bppGrayScale));
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadWrite, PixelFormat.Format16bppGrayScale, new BitmapData()));

        BitmapData data = bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.WriteOnly, PixelFormat.Format16bppGrayScale);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.UnlockBits(data));
    }

    [Theory]
    [InlineData((ImageLockMode)(-1))]
    [InlineData(ImageLockMode.UserInputBuffer + 1)]
    [InlineData(ImageLockMode.UserInputBuffer)]
    public void LockBits_InvalidLockMode_ThrowsArgumentException(ImageLockMode lockMode)
    {
        using Bitmap bitmap = new(1, 1);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.LockBits(new Rectangle(0, 0, 1, 1), lockMode, bitmap.PixelFormat));

        BitmapData bitmapData = new();
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.LockBits(new Rectangle(0, 0, 1, 1), lockMode, bitmap.PixelFormat, bitmapData));
        Assert.Equal(IntPtr.Zero, bitmapData.Scan0);
    }

    [Fact]
    public void LockBits_Disposed_ThrowsArgumentException()
    {
        Bitmap bitmap = new(1, 1);
        bitmap.Dispose();
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb));

        BitmapData bitmapData = new();
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb, bitmapData));
        Assert.Equal(IntPtr.Zero, bitmapData.Scan0);
    }

    [Fact]
    public unsafe void LockBits_AlreadyLocked_ThrowsInvalidOperationException()
    {
        // Rejected overlapping and disjoint locks must not prevent a balanced unlock and subsequent lock.
        using Bitmap bitmap = new(2, 2);
        BitmapData data = bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadOnly, bitmap.PixelFormat);
        try
        {
            Assert.Throws<InvalidOperationException>(() => bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadOnly, bitmap.PixelFormat));
            Assert.Throws<InvalidOperationException>(() => bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadOnly, bitmap.PixelFormat, new BitmapData()));

            Assert.Throws<InvalidOperationException>(() => bitmap.LockBits(new Rectangle(1, 1, 1, 1), ImageLockMode.ReadOnly, bitmap.PixelFormat));
            Assert.Throws<InvalidOperationException>(() => bitmap.LockBits(new Rectangle(1, 1, 1, 1), ImageLockMode.ReadOnly, bitmap.PixelFormat, new BitmapData()));

            byte[] buffer = new byte[64];
            Array.Fill(buffer, (byte)0xCC);
            fixed (byte* pointer = buffer)
            {
                BitmapData supplied = new()
                {
                    Width = 1,
                    Height = 1,
                    Stride = 8,
                    PixelFormat = PixelFormat.Format32bppArgb,
                    Scan0 = (IntPtr)(pointer + 16)
                };
                BitmapData? unexpected = null;
                try
                {
                    Assert.Throws<InvalidOperationException>(() =>
                        unexpected = bitmap.LockBits(new(1, 1, 1, 1), ImageLockMode.ReadWrite | ImageLockMode.UserInputBuffer, bitmap.PixelFormat, supplied));
                    Assert.All(buffer, value => Assert.Equal((byte)0xCC, value));
                }
                finally
                {
                    if (unexpected is not null)
                    {
                        bitmap.UnlockBits(unexpected);
                    }
                }
            }
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        data = bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadOnly, bitmap.PixelFormat);
        bitmap.UnlockBits(data);
    }

    [Theory]
    [InlineData(0, -1)]
    [InlineData(0, 2)]
    [InlineData(1, 2)]
    public void UnlockBits_InvalidHeightWidth_Nop(int offset, int invalidParameter)
    {
        using Bitmap bitmap = new(2, 2);
        BitmapData data = bitmap.LockBits(new Rectangle(offset, offset, 1, 1), ImageLockMode.ReadOnly, bitmap.PixelFormat);
        data.Height = invalidParameter;
        data.Width = invalidParameter;

        bitmap.UnlockBits(data);
    }

    [Fact]
    public void UnlockBits_Scan0Zero_Nop()
    {
        using Bitmap bitmap = new(1, 1);
        BitmapData data = bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadOnly, bitmap.PixelFormat);
        data.Scan0 = IntPtr.Zero;

        bitmap.UnlockBits(data);
    }

    [Theory]
    [InlineData(PixelFormat.Indexed)]
    [InlineData(PixelFormat.Gdi)]
    public void UnlockBits_InvalidPixelFormat_Nop(PixelFormat format)
    {
        using Bitmap bitmap = new(1, 1);
        BitmapData data = bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadOnly, bitmap.PixelFormat);
        data.PixelFormat = format;

        bitmap.UnlockBits(data);
    }

    [Fact]
    public void UnlockBits_NullBitmapData_ThrowsArgumentNullException()
    {
        using Bitmap bitmap = new(1, 1);
        AssertExtensions.Throws<ArgumentNullException>("bitmapdata", () => bitmap.UnlockBits(null));
    }

    [Fact]
    public void UnlockBits_NotLocked_ThrowsExternalException()
    {
        using Bitmap bitmap = new(1, 1);
        Assert.Throws<ExternalException>(() => bitmap.UnlockBits(new BitmapData()));
    }

    [Fact]
    public void UnlockBits_AlreadyUnlocked_ThrowsExternalException()
    {
        // A released descriptor keeps its last values but cannot release the lock a second time.
        using Bitmap bitmap = new(1, 1);
        BitmapData data = bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadOnly, bitmap.PixelFormat);
        IntPtr scan0 = data.Scan0;
        int reserved = data.Reserved;
        bitmap.UnlockBits(data);

        Assert.Equal(1, data.Width);
        Assert.Equal(1, data.Height);
        Assert.Equal(4, data.Stride);
        Assert.Equal(bitmap.PixelFormat, data.PixelFormat);
        Assert.Equal(scan0, data.Scan0);
        Assert.Equal(reserved, data.Reserved);
        Assert.Throws<ExternalException>(() => bitmap.UnlockBits(data));
        Assert.Throws<ExternalException>(() => bitmap.UnlockBits(new BitmapData()));

        data = bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadOnly, bitmap.PixelFormat);
        bitmap.UnlockBits(data);
    }

    [Fact]
    public void UnlockBits_Disposed_ThrowsArgumentException()
    {
        Bitmap bitmap = new(1, 1);
        bitmap.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.UnlockBits(new BitmapData()));
    }

    [Fact]
    public void Size_Disposed_ThrowsArgumentException()
    {
        Bitmap bitmap = new(1, 1);
        bitmap.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.Width);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.Height);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.Size);
    }

    [Theory]
    [InlineData(PixelFormat.Format16bppArgb1555)]
    [InlineData(PixelFormat.Format16bppRgb555)]
    [InlineData(PixelFormat.Format16bppRgb565)]
    [InlineData(PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format32bppPArgb)]
    [InlineData(PixelFormat.Format32bppRgb)]
    [InlineData(PixelFormat.Format24bppRgb)]
    public void CustomPixelFormat_GetPixels_ReturnsExpected(PixelFormat format)
    {
        bool alpha = Image.IsAlphaPixelFormat(format);
        int size = Image.GetPixelFormatSize(format) / 8 * 2;
        using Bitmap bitmap = new(2, 1, format);
        Color a = Color.FromArgb(128, 64, 32, 16);
        Color b = Color.FromArgb(192, 96, 48, 24);
        bitmap.SetPixel(0, 0, a);
        bitmap.SetPixel(1, 0, b);
        Color c = bitmap.GetPixel(0, 0);
        Color d = bitmap.GetPixel(1, 0);
        if (size == 4)
        {
            Assert.Equal(255, c.A);
            Assert.Equal(66, c.R);
            if (format == PixelFormat.Format16bppRgb565)
            {
                Assert.Equal(32, c.G);
            }
            else
            {
                Assert.Equal(33, c.G);
            }

            Assert.Equal(16, c.B);

            Assert.Equal(255, d.A);
            Assert.Equal(99, d.R);
            if (format == PixelFormat.Format16bppRgb565)
            {
                Assert.Equal(48, d.G);
            }
            else
            {
                Assert.Equal(49, d.G);
            }

            Assert.Equal(24, d.B);
        }
        else if (alpha)
        {
            if (format == PixelFormat.Format32bppPArgb)
            {
                Assert.Equal(a.A, c.A);
                Assert.Equal(a.R - 1, c.R);
                Assert.Equal(a.G - 1, c.G);
                Assert.Equal(a.B - 1, c.B);

                Assert.Equal(b.A, d.A);
                Assert.Equal(b.R - 1, d.R);
                Assert.Equal(b.G - 1, d.G);
                Assert.Equal(b.B - 1, d.B);
            }
            else
            {
                Assert.Equal(a, c);
                Assert.Equal(b, d);
            }
        }
        else
        {
            Assert.Equal(Color.FromArgb(255, 64, 32, 16), c);
            Assert.Equal(Color.FromArgb(255, 96, 48, 24), d);
        }

        BitmapData bitmapData = bitmap.LockBits(new Rectangle(0, 0, 2, 1), ImageLockMode.ReadOnly, format);
        try
        {
            byte[] data = new byte[size];
            Marshal.Copy(bitmapData.Scan0, data, 0, size);
            if (format == PixelFormat.Format32bppPArgb)
            {
                Assert.Equal(Math.Ceiling((float)c.B * c.A / 255), data[0]);
                Assert.Equal(Math.Ceiling((float)c.G * c.A / 255), data[1]);
                Assert.Equal(Math.Ceiling((float)c.R * c.A / 255), data[2]);
                Assert.Equal(c.A, data[3]);
                Assert.Equal(Math.Ceiling((float)d.B * d.A / 255), data[4]);
                Assert.Equal(Math.Ceiling((float)d.G * d.A / 255), data[5]);
                Assert.Equal(Math.Ceiling((float)d.R * d.A / 255), data[6]);
                Assert.Equal(d.A, data[7]);
            }
            else if (size == 4)
            {
                switch (format)
                {
                    case PixelFormat.Format16bppRgb565:
                        Assert.Equal(2, data[0]);
                        Assert.Equal(65, data[1]);
                        Assert.Equal(131, data[2]);
                        Assert.Equal(97, data[3]);
                        break;
                    case PixelFormat.Format16bppArgb1555:
                        Assert.Equal(130, data[0]);
                        Assert.Equal(160, data[1]);
                        Assert.Equal(195, data[2]);
                        Assert.Equal(176, data[3]);
                        break;
                    case PixelFormat.Format16bppRgb555:
                        Assert.Equal(130, data[0]);
                        Assert.Equal(32, data[1]);
                        Assert.Equal(195, data[2]);
                        Assert.Equal(48, data[3]);
                        break;
                }
            }
            else
            {
                int n = 0;
                Assert.Equal(c.B, data[n++]);
                Assert.Equal(c.G, data[n++]);
                Assert.Equal(c.R, data[n++]);
                if (size % 4 == 0)
                {
                    if (format == PixelFormat.Format32bppRgb)
                    {
                        Assert.Equal(128, data[n++]);
                    }
                    else
                    {
                        Assert.Equal(c.A, data[n++]);
                    }
                }

                Assert.Equal(d.B, data[n++]);
                Assert.Equal(d.G, data[n++]);
                Assert.Equal(d.R, data[n++]);
                if (size % 4 == 0)
                {
                    if (format == PixelFormat.Format32bppRgb)
                    {
                        Assert.Equal(192, data[n++]);
                    }
                    else
                    {
                        Assert.Equal(d.A, data[n++]);
                    }
                }
            }
        }
        finally
        {
            bitmap.UnlockBits(bitmapData);
        }
    }

    public static TheoryData<PixelFormat, int, int[]> Palette_TestData => new()
    {
        { PixelFormat.Format1bppIndexed, 2, new int[] { -16777216, -1 } },
        { PixelFormat.Format4bppIndexed, 0, new int[] { -16777216, -8388608, -16744448, -8355840, -16777088, -8388480, -16744320, -8355712, -4144960, -65536, -16711936, -256, -16776961, -65281, -16711681, -1, } },
        { PixelFormat.Format8bppIndexed, 4, new int[] { -16777216, -8388608, -16744448, -8355840, -16777088, -8388480, -16744320, -8355712, -4144960, -65536, -16711936, -256, -16776961, -65281, -16711681, -1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -16777216, -16777165, -16777114, -16777063, -16777012, -16776961, -16764160, -16764109, -16764058, -16764007, -16763956, -16763905, -16751104, -16751053, -16751002, -16750951, -16750900, -16750849, -16738048, -16737997, -16737946, -16737895, -16737844, -16737793, -16724992, -16724941, -16724890, -16724839, -16724788, -16724737, -16711936, -16711885, -16711834, -16711783, -16711732, -16711681, -13434880, -13434829, -13434778, -13434727, -13434676, -13434625, -13421824, -13421773, -13421722, -13421671, -13421620, -13421569, -13408768, -13408717, -13408666, -13408615, -13408564, -13408513, -13395712, -13395661, -13395610, -13395559, -13395508, -13395457, -13382656, -13382605, -13382554, -13382503, -13382452, -13382401, -13369600, -13369549, -13369498, -13369447, -13369396, -13369345, -10092544, -10092493, -10092442, -10092391, -10092340, -10092289, -10079488, -10079437, -10079386, -10079335, -10079284, -10079233, -10066432, -10066381, -10066330, -10066279, -10066228, -10066177, -10053376, -10053325, -10053274, -10053223, -10053172, -10053121, -10040320, -10040269, -10040218, -10040167, -10040116, -10040065, -10027264, -10027213, -10027162, -10027111, -10027060, -10027009, -6750208, -6750157, -6750106, -6750055, -6750004, -6749953, -6737152, -6737101, -6737050, -6736999, -6736948, -6736897, -6724096, -6724045, -6723994, -6723943, -6723892, -6723841, -6711040, -6710989, -6710938, -6710887, -6710836, -6710785, -6697984, -6697933, -6697882, -6697831, -6697780, -6697729, -6684928, -6684877, -6684826, -6684775, -6684724, -6684673, -3407872, -3407821, -3407770, -3407719, -3407668, -3407617, -3394816, -3394765, -3394714, -3394663, -3394612, -3394561, -3381760, -3381709, -3381658, -3381607, -3381556, -3381505, -3368704, -3368653, -3368602, -3368551, -3368500, -3368449, -3355648, -3355597, -3355546, -3355495, -3355444, -3355393, -3342592, -3342541, -3342490, -3342439, -3342388, -3342337, -65536, -65485, -65434, -65383, -65332, -65281, -52480, -52429, -52378, -52327, -52276, -52225, -39424, -39373, -39322, -39271, -39220, -39169, -26368, -26317, -26266, -26215, -26164, -26113, -13312, -13261, -13210, -13159, -13108, -13057, -256, -205, -154, -103, -52, -1 } }
    };

    // Scenario: A new indexed bitmap exposes the GDI+ default palette for its depth, including the native
    // flags that describe it (grayscale for 1bpp, none for 4bpp and halftone for 8bpp).
    [Theory]
    [MemberData(nameof(Palette_TestData))]
    public void Palette_Get_ReturnsExpected(PixelFormat pixelFormat, int expectedFlags, int[] expectedEntries)
    {
        using Bitmap bitmap = new(1, 1, pixelFormat);
        ColorPalette palette = bitmap.Palette;
        Assert.Equal(expectedFlags, palette.Flags);
        Assert.Equal(1 << Image.GetPixelFormatSize(pixelFormat), palette.Entries.Length);
        Assert.Equal(expectedEntries, palette.Entries.Select(c => c.ToArgb()));
    }

    // Scenario: Bitmaps whose pixels store colors directly have no palette entries.
    [Theory]
    [InlineData(PixelFormat.Format16bppRgb555)]
    [InlineData(PixelFormat.Format16bppRgb565)]
    [InlineData(PixelFormat.Format16bppArgb1555)]
    [InlineData(PixelFormat.Format16bppGrayScale)]
    [InlineData(PixelFormat.Format24bppRgb)]
    [InlineData(PixelFormat.Format32bppRgb)]
    [InlineData(PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format32bppPArgb)]
    [InlineData(PixelFormat.Format48bppRgb)]
    [InlineData(PixelFormat.Format64bppArgb)]
    [InlineData(PixelFormat.Format64bppPArgb)]
    public void Palette_Get_NonIndexedFormat_ReturnsEmptyEntries(PixelFormat pixelFormat)
    {
        using Bitmap bitmap = new(1, 1, pixelFormat);
        bitmap.Palette.Entries.Should().BeEmpty();
    }

    // Raw first scan line bytes that place palette index 0 in the first pixel and the highest index in the second.
    public static TheoryData<PixelFormat, byte[]> Palette_IndexedRow_TestData => new()
    {
        { PixelFormat.Format1bppIndexed, [0x40] },
        { PixelFormat.Format4bppIndexed, [0x0F] },
        { PixelFormat.Format8bppIndexed, [0x00, 0xFF] }
    };

    // Scenario: The getter returns a new copy of the native palette on every call, so editing the returned entries
    // changes neither the bitmap's palette nor its pixel colors until the edited palette is assigned back.
    [Theory]
    [MemberData(nameof(Palette_IndexedRow_TestData))]
    public void Palette_Get_ReturnsCopyThatMustBeAssignedBack(PixelFormat pixelFormat, byte[] indexRow)
    {
        using Bitmap bitmap = new(2, 1, pixelFormat);
        WritePaletteIndexRow(bitmap, indexRow);
        int[] originalEntries = bitmap.Palette.Entries.Select(c => c.ToArgb()).ToArray();
        int last = originalEntries.Length - 1;
        Color first = Color.FromArgb(255, 10, 20, 30);
        Color highest = Color.FromArgb(255, 200, 150, 100);

        ColorPalette palette = bitmap.Palette;
        palette.Should().NotBeSameAs(bitmap.Palette);
        palette.Entries.Should().NotBeSameAs(bitmap.Palette.Entries);
        palette.Entries[0] = first;
        palette.Entries[last] = highest;

        bitmap.Palette.Entries.Select(c => c.ToArgb()).Should().Equal(originalEntries);
        bitmap.GetPixel(0, 0).ToArgb().Should().Be(originalEntries[0]);
        bitmap.GetPixel(1, 0).ToArgb().Should().Be(originalEntries[last]);

        bitmap.Palette = palette;

        bitmap.Palette.Entries[0].ToArgb().Should().Be(first.ToArgb());
        bitmap.Palette.Entries[last].ToArgb().Should().Be(highest.ToArgb());
        bitmap.GetPixel(0, 0).ToArgb().Should().Be(first.ToArgb());
        bitmap.GetPixel(1, 0).ToArgb().Should().Be(highest.ToArgb());
    }

    // Scenario: Assigning a palette copies it into the bitmap, so later edits to the assigned object are ignored.
    [Fact]
    public void Palette_Set_CopiesAssignedPalette()
    {
        using Bitmap bitmap = new(1, 1, PixelFormat.Format8bppIndexed);
        ColorPalette palette = bitmap.Palette;
        palette.Entries[0] = Color.FromArgb(255, 10, 20, 30);
        bitmap.Palette = palette;

        palette.Entries[0] = Color.FromArgb(255, 200, 150, 100);

        bitmap.Palette.Entries[0].ToArgb().Should().Be(Color.FromArgb(255, 10, 20, 30).ToArgb());
        bitmap.GetPixel(0, 0).ToArgb().Should().Be(Color.FromArgb(255, 10, 20, 30).ToArgb());
    }

    // Scenario: Replacing the palette recolors indexed pixels through their stored indices, which stay unchanged,
    // including the highest index the format can address.
    [Theory]
    [MemberData(nameof(Palette_IndexedRow_TestData))]
    public void Palette_Set_RecolorsPixelsWithoutChangingIndices(PixelFormat pixelFormat, byte[] indexRow)
    {
        using Bitmap bitmap = new(2, 1, pixelFormat);
        WritePaletteIndexRow(bitmap, indexRow);
        int count = 1 << Image.GetPixelFormatSize(pixelFormat);

        Color[] original = CreateDistinctColors(count, seed: 1);
        bitmap.Palette = new ColorPalette(original);
        bitmap.GetPixel(0, 0).ToArgb().Should().Be(original[0].ToArgb());
        bitmap.GetPixel(1, 0).ToArgb().Should().Be(original[count - 1].ToArgb());

        Color[] replacement = CreateDistinctColors(count, seed: 2);
        bitmap.Palette = new ColorPalette(replacement);

        bitmap.Palette.Entries.Select(c => c.ToArgb()).Should().Equal(replacement.Select(c => c.ToArgb()));
        bitmap.GetPixel(0, 0).ToArgb().Should().Be(replacement[0].ToArgb());
        bitmap.GetPixel(1, 0).ToArgb().Should().Be(replacement[count - 1].ToArgb());
        ReadPaletteIndexRow(bitmap, indexRow.Length).Should().Equal(indexRow);
    }

    // Scenario: An indexed bitmap accepts a palette with fewer or more entries than its depth can address and
    // reports exactly the assigned entries and flags afterwards.
    [Theory]
    [InlineData(PixelFormat.Format1bppIndexed, 1)]
    [InlineData(PixelFormat.Format1bppIndexed, 256)]
    [InlineData(PixelFormat.Format4bppIndexed, 2)]
    [InlineData(PixelFormat.Format8bppIndexed, 2)]
    public void Palette_Set_DifferentEntryCount_ReplacesPalette(PixelFormat pixelFormat, int entryCount)
    {
        using Bitmap bitmap = new(1, 1, pixelFormat);
        Color[] colors = CreateDistinctColors(entryCount, seed: 3);

        bitmap.Palette = new ColorPalette(colors);

        ColorPalette palette = bitmap.Palette;
        palette.Flags.Should().Be(0);
        palette.Entries.Select(c => c.ToArgb()).Should().Equal(colors.Select(c => c.ToArgb()));
        bitmap.GetPixel(0, 0).ToArgb().Should().Be(colors[0].ToArgb());
    }

    // Scenario: Assigning a standard GDI+ palette keeps both its entries and its native flags.
    [Theory]
    [InlineData(PaletteType.FixedBlackAndWhite)]
    [InlineData(PaletteType.FixedHalftone8)]
    [InlineData(PaletteType.FixedHalftone27)]
    [InlineData(PaletteType.FixedHalftone64)]
    [InlineData(PaletteType.FixedHalftone125)]
    [InlineData(PaletteType.FixedHalftone216)]
    [InlineData(PaletteType.FixedHalftone252)]
    [InlineData(PaletteType.FixedHalftone256)]
    public void Palette_Set_StandardPalette_RoundTripsFlagsAndEntries(PaletteType paletteType)
    {
        using Bitmap bitmap = new(1, 1, PixelFormat.Format8bppIndexed);
        ColorPalette palette = new(paletteType);

        bitmap.Palette = palette;

        ColorPalette result = bitmap.Palette;
        result.Flags.Should().Be(palette.Flags);
        result.Entries.Select(c => c.ToArgb()).Should().Equal(palette.Entries.Select(c => c.ToArgb()));
    }

    // Scenario: GDI+ rejects palettes with no entries or more than 256 entries, and the failed assignment leaves
    // the existing palette and pixel colors in place.
    [Theory]
    [InlineData(0)]
    [InlineData(257)]
    public void Palette_Set_InvalidEntryCount_ThrowsArgumentExceptionAndKeepsPalette(int entryCount)
    {
        using Bitmap bitmap = new(1, 1, PixelFormat.Format8bppIndexed);
        ColorPalette palette = bitmap.Palette;
        palette.Flags.Should().NotBe(0);
        palette.Entries[0] = Color.FromArgb(255, 10, 20, 30);
        bitmap.Palette = palette;
        int[] expectedEntries = palette.Entries.Select(c => c.ToArgb()).ToArray();
        ColorPalette invalidPalette = new(CreateDistinctColors(entryCount, seed: 4));

        Action action = () => bitmap.Palette = invalidPalette;

        action.Should().Throw<ArgumentException>();
        bitmap.Palette.Flags.Should().Be(palette.Flags);
        bitmap.Palette.Entries.Select(c => c.ToArgb()).Should().Equal(expectedEntries);
        bitmap.GetPixel(0, 0).ToArgb().Should().Be(Color.FromArgb(255, 10, 20, 30).ToArgb());
    }

    // Scenario: A bitmap that stores colors directly keeps an assigned palette but its pixels are not recolored.
    [Theory]
    [InlineData(PixelFormat.Format24bppRgb)]
    [InlineData(PixelFormat.Format32bppArgb)]
    public void Palette_Set_NonIndexedFormat_StoresPaletteWithoutRecoloringPixels(PixelFormat pixelFormat)
    {
        using Bitmap bitmap = new(1, 1, pixelFormat);
        Color pixel = Color.FromArgb(255, 10, 20, 30);
        bitmap.SetPixel(0, 0, pixel);
        Color[] colors = [Color.FromArgb(255, 200, 150, 100), Color.FromArgb(255, 1, 2, 3)];

        bitmap.Palette = new ColorPalette(colors);

        bitmap.PixelFormat.Should().Be(pixelFormat);
        bitmap.Palette.Entries.Select(c => c.ToArgb()).Should().Equal(colors.Select(c => c.ToArgb()));
        bitmap.GetPixel(0, 0).ToArgb().Should().Be(pixel.ToArgb());
    }

    private static Color[] CreateDistinctColors(int count, int seed)
    {
        Color[] colors = new Color[count];
        for (int i = 0; i < count; i++)
        {
            colors[i] = Color.FromArgb(255, (i * 7 + seed * 31) & 0xFF, (i * 13 + seed * 17) & 0xFF, (255 - i + seed) & 0xFF);
        }

        return colors;
    }

    private static void WritePaletteIndexRow(Bitmap bitmap, byte[] indexRow)
    {
        BitmapData data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, 1), ImageLockMode.WriteOnly, bitmap.PixelFormat);
        try
        {
            Marshal.Copy(indexRow, 0, data.Scan0, indexRow.Length);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    private static byte[] ReadPaletteIndexRow(Bitmap bitmap, int length)
    {
        byte[] indexRow = new byte[length];
        BitmapData data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, 1), ImageLockMode.ReadOnly, bitmap.PixelFormat);
        try
        {
            Marshal.Copy(data.Scan0, indexRow, 0, length);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        return indexRow;
    }

    [Fact]
    public void Palette_SetNull_ThrowsNullReferenceException()
    {
        using Bitmap bitmap = new(1, 1);
        Assert.Throws<NullReferenceException>(() => bitmap.Palette = null);
    }

    [Fact]
    public void Palette_Disposed_ThrowsArgumentException()
    {
        Bitmap bitmap = new(1, 1);
        ColorPalette palette = bitmap.Palette;
        bitmap.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.Palette);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.Palette = palette);
        AssertExtensions.Throws<ArgumentException>(null, () => bitmap.Size);
    }

    [Fact(Skip = "Condition not met", SkipType = typeof(PlatformDetection), SkipUnless = nameof(PlatformDetection.IsNotArm64Process))] // [ActiveIssue("https://github.com/dotnet/winforms/issues/8817")]
    public void LockBits_Marshalling_Success()
    {
        Color red = Color.FromArgb(Color.Red.ToArgb());
        Color blue = Color.FromArgb(Color.Blue.ToArgb());

        using (Bitmap bitmap = new(1, 1, PixelFormat.Format32bppRgb))
        {
            bitmap.SetPixel(0, 0, red);
            Color pixelColor = bitmap.GetPixel(0, 0);
            Assert.Equal(red, pixelColor);

            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int pixelValue = Marshal.ReadByte(data.Scan0, 0);
                pixelValue |= Marshal.ReadByte(data.Scan0, 1) << 8;
                pixelValue |= Marshal.ReadByte(data.Scan0, 2) << 16;
                pixelValue |= Marshal.ReadByte(data.Scan0, 3) << 24;

                pixelColor = Color.FromArgb(pixelValue);
                // Disregard alpha information in the test
                pixelColor = Color.FromArgb(red.A, pixelColor.R, pixelColor.G, pixelColor.B);
                Assert.Equal(red, pixelColor);

                // write blue but we're locked in read-only...
                Marshal.WriteByte(data.Scan0, 0, blue.B);
                Marshal.WriteByte(data.Scan0, 1, blue.G);
                Marshal.WriteByte(data.Scan0, 2, blue.R);
                Marshal.WriteByte(data.Scan0, 3, blue.A);
            }
            finally
            {
                bitmap.UnlockBits(data);
                pixelColor = bitmap.GetPixel(0, 0);
                // Disregard alpha information in the test
                pixelColor = Color.FromArgb(red.A, pixelColor.R, pixelColor.G, pixelColor.B);
                // ...so we still read red after unlocking
                Assert.Equal(red, pixelColor);
            }

            data = bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                // write blue
                Marshal.WriteByte(data.Scan0, 0, blue.B);
                Marshal.WriteByte(data.Scan0, 1, blue.G);
                Marshal.WriteByte(data.Scan0, 2, blue.R);
                Marshal.WriteByte(data.Scan0, 3, blue.A);
            }
            finally
            {
                bitmap.UnlockBits(data);
                pixelColor = bitmap.GetPixel(0, 0);
                // Disregard alpha information in the test
                pixelColor = Color.FromArgb(blue.A, pixelColor.R, pixelColor.G, pixelColor.B);
                // read blue
                Assert.Equal(blue, pixelColor);
            }
        }

        using (Bitmap bitmap = new(1, 1, PixelFormat.Format32bppArgb))
        {
            bitmap.SetPixel(0, 0, red);

            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                byte b = Marshal.ReadByte(data.Scan0, 0);
                byte g = Marshal.ReadByte(data.Scan0, 1);
                byte r = Marshal.ReadByte(data.Scan0, 2);
                Assert.Equal(red, Color.FromArgb(red.A, r, g, b));
                // write blue but we're locked in read-only...
                Marshal.WriteByte(data.Scan0, 0, blue.B);
                Marshal.WriteByte(data.Scan0, 1, blue.G);
                Marshal.WriteByte(data.Scan0, 2, blue.R);
            }
            finally
            {
                bitmap.UnlockBits(data);
                // ...so we still read red after unlocking
                Assert.Equal(red, bitmap.GetPixel(0, 0));
            }

            data = bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
            try
            {
                // write blue
                Marshal.WriteByte(data.Scan0, 0, blue.B);
                Marshal.WriteByte(data.Scan0, 1, blue.G);
                Marshal.WriteByte(data.Scan0, 2, blue.R);
            }
            finally
            {
                bitmap.UnlockBits(data);
                // read blue
                Assert.Equal(blue, bitmap.GetPixel(0, 0));
            }
        }
    }

    [Fact]
    public void FromNonSeekableStream()
    {
        // A non-seekable stream is read to its end and buffered while the bitmap is constructed, so the bitmap has
        // the exact pixels and stays usable after the caller disposes the source stream.
        MemoryStream source = new(CreateTestBmp());
        Bitmap bitmap;
        using (TestStream stream = new(source, canSeek: false))
        {
            bitmap = new(stream);
        }

        using (bitmap)
        {
            Assert.Equal(source.Length, source.Position);
            source.Dispose();

            AssertTestBmp(bitmap);
            using Bitmap clone = (Bitmap)bitmap.Clone();
            AssertTestBmp(clone);
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void SaveToRestrictiveStream(bool canRead, bool canSeek)
    {
        using Stream backingStream = new MemoryStream();
        using Stream restrictiveStream = new TestStream(backingStream, canRead, canSeek);
        using (Bitmap bitmap = new(100, 100))
        {
            bitmap.Save(restrictiveStream, ImageFormat.Png);
        }

        backingStream.Position = 0;

        using (Bitmap bitmap = new(backingStream))
        {
            Assert.Equal(100, bitmap.Height);
            Assert.Equal(100, bitmap.Width);
            Assert.Equal(ImageFormat.Png, bitmap.RawFormat);
        }
    }

#if NET9_0_OR_GREATER
    public static TheoryData<PixelFormat, DitherType, PaletteType> Convert_Valid { get; } = new()
    {
        // PaletteType is ignored for non-indexed formats
        { PixelFormat.Format16bppArgb1555, DitherType.None, PaletteType.FixedHalftone8 },
        { PixelFormat.Format16bppRgb555, DitherType.Spiral8x8, PaletteType.FixedHalftone8 },
        { PixelFormat.Format16bppRgb565, DitherType.Ordered8x8, PaletteType.FixedHalftone8 },
        { PixelFormat.Format24bppRgb, DitherType.Ordered4x4, PaletteType.FixedHalftone8 },
        { PixelFormat.Format32bppArgb, DitherType.DualSpiral4x4, PaletteType.FixedHalftone8 },
        { PixelFormat.Format32bppPArgb, DitherType.ErrorDiffusion, PaletteType.FixedHalftone8 },
        { PixelFormat.Format32bppRgb, DitherType.Solid, PaletteType.FixedHalftone8 },
        { PixelFormat.Format16bppArgb1555, DitherType.None, PaletteType.FixedHalftone256 },
        { PixelFormat.Format16bppRgb555, DitherType.DualSpiral8x8, PaletteType.FixedHalftone256 },
        { PixelFormat.Format16bppRgb565, DitherType.None, PaletteType.FixedHalftone256 },
        { PixelFormat.Format24bppRgb, DitherType.None, PaletteType.FixedHalftone256 },
        { PixelFormat.Format32bppArgb, DitherType.None, PaletteType.FixedHalftone256 },
        { PixelFormat.Format32bppPArgb, DitherType.None, PaletteType.FixedHalftone256 },
        { PixelFormat.Format32bppRgb, DitherType.None, PaletteType.FixedHalftone256 },
        { PixelFormat.Format16bppRgb565, DitherType.None, (PaletteType)(-1) },
        { PixelFormat.Format48bppRgb, DitherType.None, PaletteType.Custom },
        { PixelFormat.Format64bppArgb, DitherType.None, PaletteType.Custom },
        { PixelFormat.Format64bppPArgb, DitherType.None, PaletteType.Custom },
    };

    public static TheoryData<PixelFormat, DitherType, PaletteType> Convert_InvalidArgument { get; } = new()
    {
        // Indexed formats MUST always have a specified ColorPalette
        { PixelFormat.Format1bppIndexed, (DitherType)(-1), PaletteType.FixedHalftone256 },
        { PixelFormat.Format1bppIndexed, DitherType.None, (PaletteType)(-1) },
        { PixelFormat.Format1bppIndexed, (DitherType)(-1), (PaletteType)(-1) },
        { PixelFormat.Format1bppIndexed, DitherType.None, PaletteType.FixedHalftone256 },
        { PixelFormat.Format1bppIndexed, DitherType.ErrorDiffusion, PaletteType.FixedHalftone8 },
        { PixelFormat.Format4bppIndexed, DitherType.Solid, PaletteType.FixedHalftone64 },
        { PixelFormat.Format4bppIndexed, DitherType.None, PaletteType.FixedHalftone8 },
        { PixelFormat.Format4bppIndexed, DitherType.ErrorDiffusion, PaletteType.FixedHalftone8 },
        { PixelFormat.Format8bppIndexed, DitherType.None, PaletteType.FixedHalftone256 },
        { PixelFormat.Format8bppIndexed, DitherType.Solid, PaletteType.FixedHalftone27 },
        // Format16bppGrayScale is not supported for conversion
        { PixelFormat.Format16bppGrayScale, DitherType.None, PaletteType.FixedHalftone256 },
        { PixelFormat.Format16bppGrayScale, DitherType.ErrorDiffusion, PaletteType.FixedHalftone8 },
        { PixelFormat.Format16bppGrayScale, DitherType.None, PaletteType.FixedBlackAndWhite },
        { PixelFormat.Format16bppGrayScale, DitherType.Solid, PaletteType.FixedBlackAndWhite },
        { PixelFormat.Format16bppRgb565, (DitherType)(-1), PaletteType.FixedHalftone256 },
        { PixelFormat.Format16bppRgb565, (DitherType)(-1), (PaletteType)(-1) },
    };

    // Scenario: Explicit non-indexed conversions preserve saturated colors while replacing the pixel format.
    [Theory]
    [MemberData(nameof(Convert_Valid))]
    public void Bitmap_Convert_BasicPixelFormat(PixelFormat format, DitherType dither, PaletteType palette)
    {
        using Bitmap bitmap = new(3, 2);
        Color[] colors = [Color.Black, Color.White, Color.Red, Color.Lime, Color.Blue, Color.Magenta];
        for (int i = 0; i < colors.Length; i++)
        {
            bitmap.SetPixel(i % 3, i / 3, colors[i]);
        }

        bitmap.ConvertFormat(format, dither, palette);

        bitmap.PixelFormat.Should().Be(format);
        bitmap.Size.Should().Be(new Size(3, 2));
        for (int i = 0; i < colors.Length; i++)
        {
            bitmap.GetPixel(i % 3, i / 3).ToArgb().Should().Be(colors[i].ToArgb());
        }
    }

    // Scenario: Rejected conversions leave the original format and pixel data intact.
    [Theory]
    [MemberData(nameof(Convert_InvalidArgument))]
    public void Bitmap_Convert_ArgumentException(PixelFormat format, DitherType dither, PaletteType palette)
    {
        using Bitmap bitmap = new(1, 1);
        bitmap.SetPixel(0, 0, Color.CornflowerBlue);

        bitmap.Invoking(b => b.ConvertFormat(format, dither, palette)).Should().Throw<ArgumentException>();

        bitmap.PixelFormat.Should().Be(PixelFormat.Format32bppArgb);
        bitmap.GetPixel(0, 0).ToArgb().Should().Be(Color.CornflowerBlue.ToArgb());
    }

    // Scenario: Reducing channel precision quantizes a color, and increasing depth preserves that quantized value.
    [Theory]
    [InlineData(PixelFormat.Format16bppRgb555, 0)]
    [InlineData(PixelFormat.Format16bppRgb565, 4)]
    [InlineData(PixelFormat.Format16bppArgb1555, 0)]
    public void Bitmap_Convert_ExplicitDepthRoundTrip(PixelFormat format, int expectedGreen)
    {
        using Bitmap bitmap = new(1, 1);
        Color source = Color.FromArgb(123, 4, 39);
        bitmap.SetPixel(0, 0, source);

        bitmap.ConvertFormat(format, DitherType.None);

        bitmap.PixelFormat.Should().Be(format);
        Color quantized = bitmap.GetPixel(0, 0);
        quantized.A.Should().Be(255);
        quantized.ToArgb().Should().NotBe(source.ToArgb());
        Math.Abs(quantized.R - source.R).Should().BeLessThanOrEqualTo(8);
        quantized.G.Should().Be((byte)expectedGreen);
        Math.Abs(quantized.B - source.B).Should().BeLessThanOrEqualTo(8);

        bitmap.ConvertFormat(PixelFormat.Format32bppArgb, DitherType.None);

        bitmap.PixelFormat.Should().Be(PixelFormat.Format32bppArgb);
        bitmap.GetPixel(0, 0).ToArgb().Should().Be(quantized.ToArgb());
    }

    // Scenario: Each fixed palette maps dark and light pixels to their nearest palette entries.
    [Theory]
    [InlineData(PaletteType.FixedBlackAndWhite, PixelFormat.Format1bppIndexed, DitherType.Solid)]
    [InlineData(PaletteType.FixedBlackAndWhite, PixelFormat.Format1bppIndexed, DitherType.ErrorDiffusion)]
    [InlineData(PaletteType.FixedHalftone8, PixelFormat.Format4bppIndexed, DitherType.Solid)]
    [InlineData(PaletteType.FixedHalftone27, PixelFormat.Format8bppIndexed, DitherType.Solid)]
    [InlineData(PaletteType.FixedHalftone64, PixelFormat.Format8bppIndexed, DitherType.Solid)]
    [InlineData(PaletteType.FixedHalftone125, PixelFormat.Format8bppIndexed, DitherType.Solid)]
    [InlineData(PaletteType.FixedHalftone216, PixelFormat.Format8bppIndexed, DitherType.Solid)]
    [InlineData(PaletteType.FixedHalftone252, PixelFormat.Format8bppIndexed, DitherType.Solid)]
    [InlineData(PaletteType.FixedHalftone256, PixelFormat.Format8bppIndexed, DitherType.Solid)]
    public void Bitmap_Convert_ExplicitFixedPalette(PaletteType paletteType, PixelFormat format, DitherType dither)
    {
        using Bitmap bitmap = new(4, 1);
        ColorPalette palette = new(paletteType);
        Color[] source = [Color.Black, Color.FromArgb(10, 10, 10), Color.FromArgb(245, 245, 245), Color.White];
        for (int x = 0; x < source.Length; x++)
        {
            bitmap.SetPixel(x, 0, source[x]);
        }

        bitmap.ConvertFormat(format, dither, paletteType, palette);

        bitmap.PixelFormat.Should().Be(format);
        bitmap.Palette.Entries.Select(c => c.ToArgb()).Should().Equal(palette.Entries.Select(c => c.ToArgb()));
        for (int x = 0; x < source.Length; x++)
        {
            Color input = source[x];
            // The input is grayscale, but the palette entry nearest to white need not be.
            Color expected = palette.Entries.MinBy(color =>
            {
                int red = color.R - input.R;
                int green = color.G - input.G;
                int blue = color.B - input.B;
                return red * red + green * green + blue * blue;
            });

            bitmap.GetPixel(x, 0).ToArgb().Should().Be(expected.ToArgb(), "source gray level is {0}", input.R);
        }
    }

    // Scenario: Ordered, spiral, and error-diffusion dithers distribute a flat tone across fixed-palette colors.
    [Theory]
    [InlineData(DitherType.None)]
    [InlineData(DitherType.Solid)]
    [InlineData(DitherType.Ordered4x4)]
    [InlineData(DitherType.Ordered8x8)]
    [InlineData(DitherType.Ordered16x16)]
    [InlineData(DitherType.Spiral4x4)]
    [InlineData(DitherType.Spiral8x8)]
    [InlineData(DitherType.DualSpiral4x4)]
    [InlineData(DitherType.DualSpiral8x8)]
    [InlineData(DitherType.ErrorDiffusion)]
    public void Bitmap_Convert_ExplicitDitherPixels(DitherType dither)
    {
        using Bitmap bitmap = new(16, 16);
        Color tone = Color.FromArgb(60, 60, 60);
        ColorPalette palette = new(PaletteType.FixedHalftone8);
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                bitmap.SetPixel(x, y, tone);
            }
        }

        bitmap.ConvertFormat(PixelFormat.Format4bppIndexed, dither, PaletteType.FixedHalftone8, palette);

        bitmap.PixelFormat.Should().Be(PixelFormat.Format4bppIndexed);
        int[] paletteColors = palette.Entries.Select(c => c.ToArgb()).ToArray();
        HashSet<int> interiorColors = [];
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                int actual = bitmap.GetPixel(x, y).ToArgb();
                paletteColors.Should().Contain(actual);
                actual.Should().NotBe(tone.ToArgb());
                interiorColors.Add(actual);
            }
        }

        if (dither is DitherType.None or DitherType.Solid)
        {
            interiorColors.Should().Equal(Color.Black.ToArgb());
        }
        else
        {
            interiorColors.Count.Should().BeGreaterThan(1);
        }
    }

    // Scenario: Fixed-palette dithering remaps its standard colors to a different caller-supplied output palette.
    [Theory]
    [InlineData(DitherType.Ordered4x4)]
    [InlineData(DitherType.Spiral8x8)]
    public void Bitmap_Convert_ExplicitRemappedPalette(DitherType dither)
    {
        using Bitmap bitmap = new(16, 16);
        using Bitmap standard = new(16, 16);
        Color tone = Color.FromArgb(60, 60, 60);
        Color dark = Color.FromArgb(8, 8, 8);
        ColorPalette palette = new(tone, dark, Color.FromArgb(247, 247, 247));
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                bitmap.SetPixel(x, y, tone);
                standard.SetPixel(x, y, tone);
            }
        }

        ColorPalette standardPalette = new(PaletteType.FixedHalftone8);
        standard.ConvertFormat(PixelFormat.Format8bppIndexed, dither, PaletteType.FixedHalftone8, standardPalette);
        bitmap.ConvertFormat(PixelFormat.Format8bppIndexed, dither, PaletteType.FixedHalftone8, palette);

        bitmap.PixelFormat.Should().Be(PixelFormat.Format8bppIndexed);
        bitmap.Palette.Entries.Select(c => c.ToArgb()).Should().Equal(palette.Entries.Select(c => c.ToArgb()));
        HashSet<int> convertedColors = [];
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Color standardColor = standard.GetPixel(x, y);
                int channelSum = standardColor.R + standardColor.G + standardColor.B;
                // The nearest grayscale entry is the one closest to the average of the RGB channels.
                Color expected = palette.Entries.MinBy(c => Math.Abs(3 * c.R - channelSum));
                int actual = bitmap.GetPixel(x, y).ToArgb();
                actual.Should().Be(expected.ToArgb());
                convertedColors.Add(actual);
            }
        }

        convertedColors.Count.Should().BeGreaterThan(1);
        convertedColors.Should().Contain(dark.ToArgb());
    }

    // Scenario: Custom palettes quantize to caller-supplied colors at every indexed depth with either supported dither.
    [Theory]
    [InlineData(PixelFormat.Format1bppIndexed, DitherType.Solid)]
    [InlineData(PixelFormat.Format1bppIndexed, DitherType.ErrorDiffusion)]
    [InlineData(PixelFormat.Format4bppIndexed, DitherType.Solid)]
    [InlineData(PixelFormat.Format4bppIndexed, DitherType.ErrorDiffusion)]
    [InlineData(PixelFormat.Format8bppIndexed, DitherType.Solid)]
    [InlineData(PixelFormat.Format8bppIndexed, DitherType.ErrorDiffusion)]
    public void Bitmap_Convert_ExplicitCustomPalette(PixelFormat format, DitherType dither)
    {
        using Bitmap bitmap = new(2, 1);
        bitmap.SetPixel(0, 0, Color.FromArgb(250, 0, 0));
        bitmap.SetPixel(1, 0, Color.FromArgb(0, 0, 250));
        ColorPalette palette = new(Color.Red, Color.Blue);

        bitmap.ConvertFormat(format, dither, PaletteType.Custom, palette);

        bitmap.PixelFormat.Should().Be(format);
        bitmap.GetPixel(0, 0).ToArgb().Should().Be(Color.Red.ToArgb());
        bitmap.GetPixel(1, 0).ToArgb().Should().Be(Color.Blue.ToArgb());
        bitmap.Palette.Entries.Select(c => c.ToArgb()).Should().Equal(palette.Entries.Select(c => c.ToArgb()));
    }

    // Scenario: An optimal palette supplied explicitly quantizes more source colors than its capacity.
    [Theory]
    [InlineData(DitherType.Solid)]
    [InlineData(DitherType.ErrorDiffusion)]
    public void Bitmap_Convert_ExplicitOptimalPalette(DitherType dither)
    {
        using Bitmap bitmap = new(4, 1);
        Color[] colors = [Color.Red, Color.Blue, Color.FromArgb(250, 0, 0), Color.FromArgb(0, 0, 250)];
        for (int x = 0; x < colors.Length; x++)
        {
            bitmap.SetPixel(x, 0, colors[x]);
        }

        ColorPalette palette = ColorPalette.CreateOptimalPalette(2, useTransparentColor: false, bitmap);
        palette.Entries.Should().HaveCount(2).And.OnlyContain(c => c.A == 255);
        Color red = palette.Entries.Single(c => c.R > c.B);
        Color blue = palette.Entries.Single(c => c.B > c.R);
        bitmap.ConvertFormat(PixelFormat.Format1bppIndexed, dither, PaletteType.Custom, palette);

        bitmap.PixelFormat.Should().Be(PixelFormat.Format1bppIndexed);
        bitmap.Palette.Entries.Select(c => c.ToArgb()).Should().Equal(palette.Entries.Select(c => c.ToArgb()));
        bool changed = false;
        for (int x = 0; x < colors.Length; x++)
        {
            Color actual = bitmap.GetPixel(x, 0);
            actual.ToArgb().Should().Be(x % 2 == 0 ? red.ToArgb() : blue.ToArgb());
            changed |= actual.ToArgb() != colors[x].ToArgb();
        }

        changed.Should().BeTrue();
    }

    public static IEnumerable<TheoryDataRow<float, DitherType, bool>> Convert_ExplicitAlphaThresholdData()
    {
        foreach (float threshold in new float[] { 0, 1.5f, 20, 40, 100 })
        {
            foreach (DitherType dither in new[] { DitherType.Solid, DitherType.ErrorDiffusion })
            {
                yield return new(threshold, dither, false);
                yield return new(threshold, dither, true);
            }
        }
    }

    // Scenario: Alpha thresholds use percentage boundaries, mapping below-threshold pixels to transparent or black.
    [Theory]
    [MemberData(nameof(Convert_ExplicitAlphaThresholdData))]
    public void Bitmap_Convert_ExplicitAlphaThreshold(float threshold, DitherType dither, bool transparentPalette)
    {
        // 20% and 40% are exact byte cutoffs. Alphas 2 and 4 straddle 1.5% without assuming how GDI+ rounds the cutoff.
        int[] alphas = [0, 1, 2, 4, 50, 51, 101, 102, 254, 255];
        using Bitmap bitmap = new(alphas.Length, 1);
        for (int x = 0; x < alphas.Length; x++)
        {
            bitmap.SetPixel(x, 0, Color.FromArgb(alphas[x], Color.Red));
        }

        ColorPalette palette = transparentPalette
            ? new(Color.FromArgb(0, 0, 0, 0), Color.Black, Color.Red)
            : new(Color.Black, Color.Red);

        bitmap.ConvertFormat(PixelFormat.Format8bppIndexed, dither, PaletteType.Custom, palette, threshold);

        bitmap.PixelFormat.Should().Be(PixelFormat.Format8bppIndexed);
        Color thresholdColor = transparentPalette ? Color.FromArgb(0, 0, 0, 0) : Color.Black;
        for (int x = 0; x < alphas.Length; x++)
        {
            Color expected = alphas[x] < threshold * 255 / 100 ? thresholdColor : Color.Red;
            bitmap.GetPixel(x, 0).ToArgb().Should().Be(expected.ToArgb(), "source alpha is {0}", alphas[x]);
        }
    }

    // Scenario: Supplying a custom palette does not make ordered or spiral dithering valid for the custom palette type.
    [Theory]
    [InlineData(DitherType.Ordered4x4)]
    [InlineData(DitherType.Ordered8x8)]
    [InlineData(DitherType.Ordered16x16)]
    [InlineData(DitherType.Spiral4x4)]
    [InlineData(DitherType.Spiral8x8)]
    [InlineData(DitherType.DualSpiral4x4)]
    [InlineData(DitherType.DualSpiral8x8)]
    public void Bitmap_Convert_ExplicitInvalidDither(DitherType dither)
    {
        using Bitmap bitmap = new(1, 1);
        bitmap.SetPixel(0, 0, Color.Red);
        ColorPalette palette = new(Color.Black, Color.White);

        bitmap.Invoking(b => b.ConvertFormat(PixelFormat.Format1bppIndexed, dither, PaletteType.Custom, palette))
            .Should().Throw<ArgumentException>();

        bitmap.PixelFormat.Should().Be(PixelFormat.Format32bppArgb);
        bitmap.GetPixel(0, 0).ToArgb().Should().Be(Color.Red.ToArgb());
    }

    public static TheoryData<PixelFormat> AllValidPixelFormats { get; } = new()
    {
        PixelFormat.Format16bppArgb1555,
        PixelFormat.Format16bppRgb555,
        PixelFormat.Format16bppRgb565,
        PixelFormat.Format24bppRgb,
        PixelFormat.Format32bppArgb,
        PixelFormat.Format32bppPArgb,
        PixelFormat.Format32bppRgb,
        PixelFormat.Format48bppRgb,
        PixelFormat.Format64bppArgb,
        PixelFormat.Format64bppPArgb,
        PixelFormat.Format8bppIndexed,
        PixelFormat.Format1bppIndexed,
        PixelFormat.Format4bppIndexed
    };

    // Scenario: Conversion updates the existing bitmap and preserves representable pixels when repeated.
    [Theory]
    [MemberData(nameof(AllValidPixelFormats))]
    public void Bitmap_Convert_SingleArgument(PixelFormat format)
    {
        using Bitmap bitmap = new(3, 2);
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                bitmap.SetPixel(x, y, (x + y) % 2 == 0 ? Color.Black : Color.White);
            }
        }

        bitmap.ConvertFormat(format);
        bitmap.PixelFormat.Should().Be(format);
        bitmap.Size.Should().Be(new Size(3, 2));
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                bitmap.GetPixel(x, y).ToArgb().Should().Be(((x + y) % 2 == 0 ? Color.Black : Color.White).ToArgb());
            }
        }

        bitmap.ConvertFormat(format);
        bitmap.PixelFormat.Should().Be(format);
        bitmap.Size.Should().Be(new Size(3, 2));
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                bitmap.GetPixel(x, y).ToArgb().Should().Be(((x + y) % 2 == 0 ? Color.Black : Color.White).ToArgb());
            }
        }
    }

    // Scenario: Depth changes and equivalent formats preserve RGB and honor the target's alpha support.
    [Theory]
    [InlineData(PixelFormat.Format24bppRgb, PixelFormat.Format32bppArgb, 255, 255)]
    [InlineData(PixelFormat.Format32bppArgb, PixelFormat.Format24bppRgb, 85, 255)]
    [InlineData(PixelFormat.Format32bppArgb, PixelFormat.Format32bppRgb, 85, 255)]
    [InlineData(PixelFormat.Format32bppArgb, PixelFormat.Format32bppPArgb, 85, 85)]
    [InlineData(PixelFormat.Format32bppArgb, PixelFormat.Format32bppArgb, 85, 85)]
    [InlineData(PixelFormat.Format32bppPArgb, PixelFormat.Format32bppArgb, 85, 85)]
    public void Bitmap_Convert_SingleArgument_NonIndexedPixels(
        PixelFormat sourceFormat,
        PixelFormat targetFormat,
        int sourceAlpha,
        int expectedAlpha)
    {
        using Bitmap bitmap = new(2, 1, sourceFormat);
        bitmap.SetPixel(0, 0, Color.FromArgb(sourceAlpha, 255, 153, 51));
        bitmap.SetPixel(1, 0, Color.FromArgb(sourceAlpha, 51, 153, 255));
        bitmap.GetPixel(0, 0).ToArgb().Should().Be(Color.FromArgb(sourceAlpha, 255, 153, 51).ToArgb());
        bitmap.GetPixel(1, 0).ToArgb().Should().Be(Color.FromArgb(sourceAlpha, 51, 153, 255).ToArgb());

        bitmap.ConvertFormat(targetFormat);

        bitmap.PixelFormat.Should().Be(targetFormat);
        bitmap.Size.Should().Be(new Size(2, 1));
        bitmap.GetPixel(0, 0).ToArgb().Should().Be(Color.FromArgb(expectedAlpha, 255, 153, 51).ToArgb());
        bitmap.GetPixel(1, 0).ToArgb().Should().Be(Color.FromArgb(expectedAlpha, 51, 153, 255).ToArgb());
    }

    // Scenario: Reducing to a 1-bit alpha format keeps transparent pixels transparent and opaque pixels opaque.
    [Fact]
    public void Bitmap_Convert_SingleArgument_OneBitAlpha()
    {
        using Bitmap bitmap = new(2, 1, PixelFormat.Format32bppArgb);
        bitmap.SetPixel(0, 0, Color.FromArgb(0, 255, 255, 255));
        bitmap.SetPixel(1, 0, Color.FromArgb(255, 0, 0, 0));

        bitmap.ConvertFormat(PixelFormat.Format16bppArgb1555);

        bitmap.PixelFormat.Should().Be(PixelFormat.Format16bppArgb1555);
        bitmap.Size.Should().Be(new Size(2, 1));
        bitmap.GetPixel(0, 0).A.Should().Be(0);
        bitmap.GetPixel(1, 0).ToArgb().Should().Be(Color.FromArgb(255, 0, 0, 0).ToArgb());
    }

    // Scenario: Reducing channel precision uses solid quantization rather than a spatial dither pattern.
    [Theory]
    [InlineData(PixelFormat.Format16bppRgb555)]
    [InlineData(PixelFormat.Format16bppRgb565)]
    public void Bitmap_Convert_SingleArgument_SolidQuantization(PixelFormat format)
    {
        using Bitmap bitmap = new(16, 16);
        Color source = Color.FromArgb(100, 150, 200);
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                bitmap.SetPixel(x, y, source);
            }
        }

        bitmap.ConvertFormat(format);

        bitmap.PixelFormat.Should().Be(format);
        Color quantized = bitmap.GetPixel(0, 0);
        quantized.R.Should().BeInRange((byte)92, (byte)108);
        quantized.G.Should().BeInRange((byte)142, (byte)158);
        quantized.B.Should().BeInRange((byte)192, (byte)208);
        quantized.A.Should().Be(255);
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                bitmap.GetPixel(x, y).ToArgb().Should().Be(quantized.ToArgb());
            }
        }
    }

    // Scenario: Adaptive palettes preserve non-default colors up to each indexed format's color capacity.
    [Theory]
    [InlineData(PixelFormat.Format1bppIndexed, 2)]
    [InlineData(PixelFormat.Format4bppIndexed, 16)]
    [InlineData(PixelFormat.Format8bppIndexed, 256)]
    public void Bitmap_Convert_SingleArgument_OptimalPalette(PixelFormat format, int colorCount)
    {
        using Bitmap bitmap = new(colorCount, 2);
        Color[] colors = new Color[colorCount];
        for (int x = 0; x < colorCount; x++)
        {
            colors[x] = Color.FromArgb(16 + 32 * (x % 8), 16 + 32 * ((x / 8) % 8), 32 + 64 * (x / 64));
        }

        for (int x = 0; x < colorCount; x++)
        {
            bitmap.SetPixel(x, 0, colors[x]);
            bitmap.SetPixel(x, 1, colors[colorCount - 1 - x]);
        }

        bitmap.ConvertFormat(format);

        bitmap.PixelFormat.Should().Be(format);
        bitmap.Size.Should().Be(new Size(colorCount, 2));
        bitmap.Palette.Entries.Length.Should().BeInRange(colorCount, 1 << Image.GetPixelFormatSize(format));
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < colorCount; x++)
            {
                Color expected = colors[y == 0 ? x : colorCount - 1 - x];
                Color actual = bitmap.GetPixel(x, y);
                actual.A.Should().Be(255);
                actual.R.Should().BeInRange((byte)(expected.R - 8), (byte)(expected.R + 8));
                actual.G.Should().BeInRange((byte)(expected.G - 8), (byte)(expected.G + 8));
                actual.B.Should().BeInRange((byte)(expected.B - 8), (byte)(expected.B + 8));
            }
        }
    }

    // Scenario: Over-capacity indexed conversion selects an adaptive palette and diffuses error instead of choosing solid palette matches.
    [Theory]
    [InlineData(PixelFormat.Format1bppIndexed)]
    [InlineData(PixelFormat.Format4bppIndexed)]
    [InlineData(PixelFormat.Format8bppIndexed)]
    public void Bitmap_Convert_SingleArgument_ErrorDiffusion(PixelFormat format)
    {
        const int Width = 64;
        const int Height = 64;
        using Bitmap bitmap = new(Width, Height);
        using Bitmap solid = new(Width, Height);
        using Bitmap diffused = new(Width, Height);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                int index = y * Width + x;
                Color color = Color.FromArgb(17 * (index % 16), 17 * ((index / 16) % 16), 17 * (index / 256));
                bitmap.SetPixel(x, y, color);
                solid.SetPixel(x, y, color);
                diffused.SetPixel(x, y, color);
            }
        }

        // Build the expected adaptive palette independently from an untouched copy of the source pixels.
        int paletteSize = format switch
        {
            PixelFormat.Format1bppIndexed => 2,
            PixelFormat.Format4bppIndexed => 16,
            _ => 256
        };

        ColorPalette palette = ColorPalette.CreateOptimalPalette(paletteSize, useTransparentColor: false, diffused);
        bitmap.ConvertFormat(format);
        solid.ConvertFormat(format, DitherType.Solid, PaletteType.Custom, palette);
        diffused.ConvertFormat(format, DitherType.ErrorDiffusion, PaletteType.Custom, palette, .25f);

        bitmap.PixelFormat.Should().Be(format);
        bitmap.Size.Should().Be(new Size(Width, Height));
        int[] paletteColors = palette.Entries.Select(c => c.ToArgb()).ToArray();
        int differentPixels = 0;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                int actual = bitmap.GetPixel(x, y).ToArgb();
                paletteColors.Should().Contain(actual);
                actual.Should().Be(diffused.GetPixel(x, y).ToArgb());
                if (actual != solid.GetPixel(x, y).ToArgb())
                {
                    differentPixels++;
                }
            }
        }

        differentPixels.Should().BeGreaterThan(0);
    }

    // Scenario: Indexed conversion treats only fully transparent pixels as transparent: a lower alpha threshold would keep
    // them as normal colors, and a higher one would also treat partially transparent pixels as transparent.
    [Fact]
    public void Bitmap_Convert_SingleArgument_IndexedAlphaThreshold()
    {
        const int Length = 16;
        const int HalfTransparent = 8;
        const int NearlyTransparent = 4;
        const int FullyTransparent = 12;
        using Bitmap bitmap = new(Length, Length);
        using Bitmap expected = new(Length, Length);
        using Bitmap thresholdControl = new(Length, Length);
        using Bitmap lowThresholdControl = new(Length, Length);
        using Bitmap zeroThresholdControl = new(Length, Length);
        for (int y = 0; y < Length; y++)
        {
            for (int x = 0; x < Length; x++)
            {
                Color color = (x, y) switch
                {
                    (HalfTransparent, HalfTransparent) => Color.FromArgb(128, 255, 255, 255),
                    (NearlyTransparent, NearlyTransparent) => Color.FromArgb(1, 255, 255, 255),
                    (FullyTransparent, FullyTransparent) => Color.FromArgb(0, 255, 255, 255),
                    _ => Color.FromArgb(17 * x, 17 * y, 17 * ((x + y) / 2))
                };
                bitmap.SetPixel(x, y, color);
                expected.SetPixel(x, y, color);
                thresholdControl.SetPixel(x, y, color);
                lowThresholdControl.SetPixel(x, y, color);
                zeroThresholdControl.SetPixel(x, y, color);
            }
        }

        ColorPalette palette = ColorPalette.CreateOptimalPalette(256, useTransparentColor: false, expected);
        bitmap.ConvertFormat(PixelFormat.Format8bppIndexed);
        expected.ConvertFormat(PixelFormat.Format8bppIndexed, DitherType.ErrorDiffusion, PaletteType.Custom, palette, .25f);
        thresholdControl.ConvertFormat(PixelFormat.Format8bppIndexed, DitherType.ErrorDiffusion, PaletteType.Custom, palette, 100f);
        lowThresholdControl.ConvertFormat(PixelFormat.Format8bppIndexed, DitherType.ErrorDiffusion, PaletteType.Custom, palette, 1f);
        zeroThresholdControl.ConvertFormat(PixelFormat.Format8bppIndexed, DitherType.ErrorDiffusion, PaletteType.Custom, palette, 0f);

        bitmap.PixelFormat.Should().Be(PixelFormat.Format8bppIndexed);
        thresholdControl.GetPixel(HalfTransparent, HalfTransparent).ToArgb()
            .Should().NotBe(expected.GetPixel(HalfTransparent, HalfTransparent).ToArgb());
        lowThresholdControl.GetPixel(NearlyTransparent, NearlyTransparent).ToArgb()
            .Should().NotBe(expected.GetPixel(NearlyTransparent, NearlyTransparent).ToArgb());
        zeroThresholdControl.GetPixel(FullyTransparent, FullyTransparent).ToArgb()
            .Should().NotBe(expected.GetPixel(FullyTransparent, FullyTransparent).ToArgb());
        for (int y = 0; y < Length; y++)
        {
            for (int x = 0; x < Length; x++)
            {
                bitmap.GetPixel(x, y).ToArgb().Should().Be(expected.GetPixel(x, y).ToArgb());
            }
        }
    }

    // Scenario: Expanding, reconverting, or changing between indexed formats honors a custom source palette, not the default palette.
    // Higher source indices make sure pixels are remapped through the palette rather than truncated to the target depth.
    [Theory]
    [InlineData(PixelFormat.Format1bppIndexed, 0, 1, PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format4bppIndexed, 2, 4, PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format8bppIndexed, 2, 4, PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format1bppIndexed, 0, 1, PixelFormat.Format1bppIndexed)]
    [InlineData(PixelFormat.Format4bppIndexed, 2, 4, PixelFormat.Format4bppIndexed)]
    [InlineData(PixelFormat.Format8bppIndexed, 2, 4, PixelFormat.Format8bppIndexed)]
    [InlineData(PixelFormat.Format8bppIndexed, 2, 4, PixelFormat.Format1bppIndexed)]
    [InlineData(PixelFormat.Format1bppIndexed, 0, 1, PixelFormat.Format8bppIndexed)]
    public void Bitmap_Convert_SingleArgument_IndexedSource(PixelFormat sourceFormat, int firstIndex, int secondIndex, PixelFormat targetFormat)
    {
        using Bitmap bitmap = new(2, 1, sourceFormat);
        ColorPalette palette = bitmap.Palette;
        palette.Entries[firstIndex] = Color.FromArgb(255, 32, 96, 160);
        palette.Entries[secondIndex] = Color.FromArgb(255, 192, 64, 128);
        bitmap.Palette = palette;
        Color[] expectedColors = [palette.Entries[firstIndex], palette.Entries[secondIndex]];
        BitmapData data = bitmap.LockBits(new Rectangle(0, 0, 2, 1), ImageLockMode.WriteOnly, sourceFormat);
        try
        {
            switch (sourceFormat)
            {
                case PixelFormat.Format1bppIndexed:
                    Marshal.WriteByte(data.Scan0, (byte)((firstIndex << 7) | (secondIndex << 6)));
                    break;
                case PixelFormat.Format4bppIndexed:
                    Marshal.WriteByte(data.Scan0, (byte)((firstIndex << 4) | secondIndex));
                    break;
                default:
                    Marshal.WriteByte(data.Scan0, (byte)firstIndex);
                    Marshal.WriteByte(data.Scan0, 1, (byte)secondIndex);
                    break;
            }
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        bitmap.ConvertFormat(targetFormat);

        bitmap.PixelFormat.Should().Be(targetFormat);
        bitmap.Size.Should().Be(new Size(2, 1));
        int tolerance = targetFormat.HasFlag(PixelFormat.Indexed) ? 8 : 0;
        for (int x = 0; x < bitmap.Width; x++)
        {
            Color actual = bitmap.GetPixel(x, 0);
            Color expected = expectedColors[x];
            actual.A.Should().Be(255);
            actual.R.Should().BeInRange((byte)(expected.R - tolerance), (byte)(expected.R + tolerance));
            actual.G.Should().BeInRange((byte)(expected.G - tolerance), (byte)(expected.G + tolerance));
            actual.B.Should().BeInRange((byte)(expected.B - tolerance), (byte)(expected.B + tolerance));
        }
    }

    // Scenario: Expanding an indexed bitmap to ARGB keeps the alpha of transparent palette entries.
    [Fact]
    public void Bitmap_Convert_SingleArgument_IndexedPaletteAlpha()
    {
        using Bitmap bitmap = new(2, 1, PixelFormat.Format8bppIndexed);
        ColorPalette palette = bitmap.Palette;
        palette.Entries[2] = Color.FromArgb(0, 32, 96, 160);
        palette.Entries[4] = Color.FromArgb(255, 192, 64, 128);
        bitmap.Palette = palette;
        BitmapData data = bitmap.LockBits(new Rectangle(0, 0, 2, 1), ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed);
        try
        {
            Marshal.WriteByte(data.Scan0, 2);
            Marshal.WriteByte(data.Scan0, 1, 4);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        bitmap.GetPixel(0, 0).A.Should().Be(0);

        bitmap.ConvertFormat(PixelFormat.Format32bppArgb);

        bitmap.PixelFormat.Should().Be(PixelFormat.Format32bppArgb);
        bitmap.GetPixel(0, 0).A.Should().Be(0);
        bitmap.GetPixel(1, 0).ToArgb().Should().Be(Color.FromArgb(255, 192, 64, 128).ToArgb());
    }

    // Scenario: Unsupported formats fail without replacing the existing format or pixel data.
    // GDI+ reports the undefined (zero) format as a value overflow rather than an invalid parameter.
    [Theory]
    [InlineData(PixelFormat.Undefined, typeof(OverflowException))]
    [InlineData(PixelFormat.Format16bppGrayScale, typeof(ArgumentException))]
    [InlineData((PixelFormat)(-1), typeof(ArgumentException))]
    public void Bitmap_Convert_SingleArgument_InvalidFormat(PixelFormat format, Type expectedException)
    {
        using Bitmap bitmap = new(1, 1);
        bitmap.SetPixel(0, 0, Color.CornflowerBlue);

        bitmap.Invoking(b => b.ConvertFormat(format)).Should().Throw<Exception>().Which.Should().BeAssignableTo(expectedException);

        bitmap.PixelFormat.Should().Be(PixelFormat.Format32bppArgb);
        bitmap.GetPixel(0, 0).ToArgb().Should().Be(Color.CornflowerBlue.ToArgb());
    }

    // Scenario: Conversion rejects a disposed bitmap rather than producing a replacement.
    [Fact]
    public void Bitmap_Convert_SingleArgument_Disposed()
    {
        using Bitmap bitmap = new(1, 1);
        bitmap.Dispose();

        bitmap.Invoking(b => b.ConvertFormat(PixelFormat.Format8bppIndexed)).Should().Throw<ArgumentException>();
    }
#endif

    // Expected pixels of the image produced by CreateTestBmp, listed from the top row down.
    private static readonly Color[][] s_testBmpRows =
    [
        [Color.FromArgb(255, 0, 0), Color.FromArgb(0, 255, 0), Color.FromArgb(0, 0, 255)],
        [Color.FromArgb(255, 255, 255), Color.FromArgb(0, 0, 0), Color.FromArgb(0x12, 0x34, 0x56)]
    ];

    // Builds a minimal uncompressed 24-bit BMP without a color profile by hand, so that the expected pixels do not
    // depend on an image encoder.
    private static byte[] CreateTestBmp()
    {
        int width = s_testBmpRows[0].Length;
        int height = s_testBmpRows.Length;
        int stride = (width * 3 + 3) & ~3;
        const int PixelDataOffset = 14 + 40;

        using MemoryStream stream = new();
        using (BinaryWriter writer = new(stream, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            // BITMAPFILEHEADER
            writer.Write((byte)'B');
            writer.Write((byte)'M');
            writer.Write(PixelDataOffset + stride * height);
            writer.Write(0);
            writer.Write(PixelDataOffset);

            // BITMAPINFOHEADER: a positive height means rows are stored bottom-up.
            writer.Write(40);
            writer.Write(width);
            writer.Write(height);
            writer.Write((short)1);
            writer.Write((short)24);
            writer.Write(0);
            writer.Write(stride * height);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0);

            for (int y = height - 1; y >= 0; y--)
            {
                foreach (Color color in s_testBmpRows[y])
                {
                    writer.Write(color.B);
                    writer.Write(color.G);
                    writer.Write(color.R);
                }

                for (int padding = width * 3; padding < stride; padding++)
                {
                    writer.Write((byte)0);
                }
            }
        }

        return stream.ToArray();
    }

    private static void AssertTestBmp(Bitmap bitmap)
    {
        Assert.Equal(new Size(s_testBmpRows[0].Length, s_testBmpRows.Length), bitmap.Size);
        Assert.Equal(PixelFormat.Format24bppRgb, bitmap.PixelFormat);
        Assert.Equal(ImageFormat.Bmp, bitmap.RawFormat);
        for (int y = 0; y < s_testBmpRows.Length; y++)
        {
            for (int x = 0; x < s_testBmpRows[y].Length; x++)
            {
                Assert.Equal(s_testBmpRows[y][x], bitmap.GetPixel(x, y));
            }
        }
    }

    private static Bitmap CreateBitmap(string path, bool? useIcm) =>
        useIcm is { } icm ? new Bitmap(path, icm) : new Bitmap(path);

    private static Bitmap CreateBitmap(Stream stream, bool? useIcm) =>
        useIcm is { } icm ? new Bitmap(stream, icm) : new Bitmap(stream);

    private static void AssertSamePixels(Bitmap expected, Bitmap actual)
    {
        Assert.Equal(expected.Size, actual.Size);
        Assert.Equal(GetArgbPixels(expected), GetArgbPixels(actual));
    }

    private static int[] GetArgbPixels(Bitmap bitmap)
    {
        BitmapData data = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int[] pixels = new int[bitmap.Width * bitmap.Height];
            for (int y = 0; y < bitmap.Height; y++)
            {
                Marshal.Copy(data.Scan0 + y * data.Stride, pixels, y * bitmap.Width, bitmap.Width);
            }

            return pixels;
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    private class TestStream : Stream
    {
        private readonly Stream _stream;
        private readonly bool _canRead;
        private readonly bool _canSeek;

        public TestStream(Stream stream, bool canRead = true, bool canSeek = true)
        {
            _stream = stream;
            _canRead = canRead;
            _canSeek = canSeek;
        }

        public override bool CanRead => _canRead && _stream.CanRead;
        public override bool CanSeek => _canSeek && _stream.CanSeek;
        public override bool CanWrite => _stream.CanWrite;
        public override long Length => _stream.Length;
        public override long Position
        {
            get => _stream.Position;
            set => _stream.Position = _canSeek ? value : throw new NotSupportedException();
        }

        public override void Flush() => _stream.Flush();
        public override int Read(byte[] buffer, int offset, int count) => _canRead ? _stream.Read(buffer, offset, count) : throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => _stream.Seek(offset, origin);
        public override void SetLength(long value) => _stream.SetLength(value);
        public override void Write(byte[] buffer, int offset, int count) => _stream.Write(buffer, offset, count);
    }
}
