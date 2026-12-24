// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Windows.Win32.Foundation;

namespace System.Drawing.Tests;

public partial class ImageTests
{
    private const int PropertyTagThumbnailData = 0x501B;
    private const int PropertyTagThumbnailCompression = 0x5023;
    private const short PropertyTagTypeByte = 1;
    private const ushort ThumbnailCompressionJpeg = 6;

    [Theory]
    [InlineData(1, 1)]
    [InlineData(8, 8)]
    [InlineData(32, 16)]
    [InlineData(16, 40)]
    public void GetThumbnailImage_RequestedSize_ReturnsStretchedMemoryBitmap(int width, int height)
    {
        // A thumbnail is a new in-memory bitmap of exactly the requested size. The whole source is stretched to
        // fill it without preserving the aspect ratio or cropping, so a band on each edge of the source must still
        // appear at the middle of the matching edge of the thumbnail, even for wide and tall thumbnails.
        using Bitmap source = CreateEdgeBandedBitmap();

        using Image thumbnail = source.GetThumbnailImage(width, height, null, 0);

        Bitmap bitmap = thumbnail.Should().BeOfType<Bitmap>().Subject;
        bitmap.Size.Should().Be(new Size(width, height));
        bitmap.RawFormat.Should().Be(ImageFormat.MemoryBmp);
        bitmap.PixelFormat.Should().Be(PixelFormat.Format32bppPArgb);

        if (width > 1)
        {
            bitmap.GetPixel(0, height / 2).Should().Be(Color.FromArgb(255, Color.Red));
            bitmap.GetPixel(width - 1, height / 2).Should().Be(Color.FromArgb(255, Color.Blue));
            bitmap.GetPixel(width / 2, 0).Should().Be(Color.FromArgb(255, Color.Lime));
            bitmap.GetPixel(width / 2, height - 1).Should().Be(Color.FromArgb(255, Color.Yellow));
        }
    }

    [Fact]
    public void GetThumbnailImage_ZeroWidthAndHeight_ReturnsSystemDefinedSizeThumbnail()
    {
        // When both dimensions are zero, GDI+ substitutes a system-defined thumbnail size instead of failing. The
        // exact size is not documented, so only verify that a stretched thumbnail of a non-empty size is returned.
        using Bitmap source = CreateSplitBitmap(8, 8, Color.Red, Color.Blue);

        using Image thumbnail = source.GetThumbnailImage(0, 0, null, 0);

        Bitmap bitmap = thumbnail.Should().BeOfType<Bitmap>().Subject;
        bitmap.Width.Should().BeGreaterThan(1);
        bitmap.Height.Should().BeGreaterThan(0);
        bitmap.GetPixel(0, bitmap.Height / 2).Should().Be(Color.FromArgb(255, Color.Red));
        bitmap.GetPixel(bitmap.Width - 1, bitmap.Height / 2).Should().Be(Color.FromArgb(255, Color.Blue));
    }

    [Theory]
    [InlineData(0, 4)]
    [InlineData(4, 0)]
    [InlineData(-1, 4)]
    [InlineData(4, -1)]
    public void GetThumbnailImage_InvalidDimensions_ThrowsExternalException(int width, int height)
    {
        // A single zero dimension, or a negative dimension (which wraps to a huge unsigned value), cannot produce
        // a thumbnail. GDI+ reports its out-of-memory status, which surfaces as an ExternalException carrying
        // E_UNEXPECTED, and the source image remains usable.
        using Bitmap source = CreateSplitBitmap(8, 8, Color.Red, Color.Blue);

        Action action = () => source.GetThumbnailImage(width, height, null, 0);

        action.Should().ThrowExactly<ExternalException>().Which.ErrorCode.Should().Be((int)HRESULT.E_UNEXPECTED);
        source.GetPixel(0, 0).Should().Be(Color.FromArgb(255, Color.Red));
    }

    [Fact]
    public void GetThumbnailImage_DisposedImage_ThrowsArgumentException()
    {
        // Requesting a thumbnail from a disposed image fails instead of reading a released native image.
        Bitmap source = CreateSplitBitmap(8, 8, Color.Red, Color.Blue);
        source.Dispose();

        Action action = () => source.GetThumbnailImage(4, 4, null, 0);

        action.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void GetThumbnailImage_ModifyEitherImage_OtherIsUnchanged()
    {
        // The thumbnail does not share pixels with its source: changing either image afterwards must not be
        // visible in the other one.
        using Bitmap source = CreateSplitBitmap(8, 8, Color.Red, Color.Blue);
        using Image thumbnail = source.GetThumbnailImage(8, 8, null, 0);
        Bitmap thumbnailBitmap = (Bitmap)thumbnail;
        thumbnail.Should().NotBeSameAs(source);

        source.SetPixel(0, 0, Color.Lime);
        thumbnailBitmap.GetPixel(0, 0).Should().Be(Color.FromArgb(255, Color.Red));

        thumbnailBitmap.SetPixel(7, 7, Color.Yellow);
        source.GetPixel(7, 7).Should().Be(Color.FromArgb(255, Color.Blue));
        source.GetPixel(0, 0).Should().Be(Color.FromArgb(255, Color.Lime));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(true, 1234)]
    public void GetThumbnailImage_CallbackAndCallbackData_DoNotChangeResult(bool provideCallback, int callbackData)
    {
        // The abort callback and its data are optional and not required to be invoked. Supplying a callback that
        // would request an abort, with or without callback data, still produces the same thumbnail as passing null.
        using Bitmap source = CreateSplitBitmap(16, 16, Color.Red, Color.Blue);
        Image.GetThumbnailImageAbort? callback = provideCallback ? () => true : null;

        using Bitmap expected = (Bitmap)source.GetThumbnailImage(6, 5, null, 0);
        using Bitmap actual = (Bitmap)source.GetThumbnailImage(6, 5, callback, callbackData);

        actual.Size.Should().Be(expected.Size);
        GetArgbPixels(actual).Should().Equal(GetArgbPixels(expected));
    }

    [Fact]
    public void GetThumbnailImage_Metafile_ReturnsBitmapWithRenderedContent()
    {
        // A vector image is rasterized into a bitmap thumbnail of the requested size. The thumbnail must contain
        // the drawing, not a single uniform color such as an empty transparent, black or white surface.
        using Metafile source = new(Helpers.GetTestBitmapPath("milkmateya01.emf"));

        using Image thumbnail = source.GetThumbnailImage(24, 16, null, 0);

        Bitmap bitmap = thumbnail.Should().BeOfType<Bitmap>().Subject;
        bitmap.Size.Should().Be(new Size(24, 16));
        byte[] pixels = GetArgbPixels(bitmap);
        HashSet<int> distinctColors = [];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            distinctColors.Add(BitConverter.ToInt32(pixels, i));
        }

        distinctColors.Count.Should().BeGreaterThan(1);
    }

    [Theory]
    [InlineData(16, 8)]
    [InlineData(8, 4)]
    [InlineData(64, 32)]
    [InlineData(100, 50)]
    public void GetThumbnailImage_JpegWithEmbeddedThumbnail_UsesEmbeddedThumbnail(int width, int height)
    {
        // When a JPEG carries an EXIF thumbnail, GDI+ builds the result from that embedded thumbnail rather than
        // from the full image, even when a larger size than the embedded thumbnail is requested. The fixture's
        // main image is red while its embedded thumbnail is blue, so the result's color shows which one was used.
        using MemoryStream jpegStream = new(CreateJpegWithEmbeddedThumbnail());
        using Image jpeg = Image.FromStream(jpegStream);
        jpeg.PropertyIdList.Should().Contain(PropertyTagThumbnailData);
        AssertMostlyRed(((Bitmap)jpeg).GetPixel(32, 16));

        using Image thumbnail = jpeg.GetThumbnailImage(width, height, null, 0);

        thumbnail.Size.Should().Be(new Size(width, height));
        AssertMostlyBlue(((Bitmap)thumbnail).GetPixel(width / 2, height / 2));
    }

    [Fact]
    public void GetThumbnailImage_JpegWithoutEmbeddedThumbnail_ScalesMainImage()
    {
        // Without an embedded thumbnail, the thumbnail of a JPEG is scaled from the main image.
        using MemoryStream jpegStream = new(CreateJpegWithEmbeddedThumbnail());
        using Image jpeg = Image.FromStream(jpegStream);
        jpeg.RemovePropertyItem(PropertyTagThumbnailData);
        using MemoryStream stream = new();
        jpeg.Save(stream, ImageFormat.Jpeg);
        stream.Position = 0;
        using Image reloaded = Image.FromStream(stream);
        reloaded.PropertyIdList.Should().NotContain(PropertyTagThumbnailData);

        using Image thumbnail = reloaded.GetThumbnailImage(16, 8, null, 0);

        thumbnail.Size.Should().Be(new Size(16, 8));
        AssertMostlyRed(((Bitmap)thumbnail).GetPixel(8, 4));
    }

    private static Bitmap CreateSplitBitmap(int width, int height, Color left, Color right)
    {
        Bitmap bitmap = new(width, height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using SolidBrush leftBrush = new(left);
        using SolidBrush rightBrush = new(right);
        graphics.FillRectangle(leftBrush, 0, 0, width / 2, height);
        graphics.FillRectangle(rightBrush, width / 2, 0, width - (width / 2), height);
        return bitmap;
    }

    // A 16x16 bitmap with a 4 pixel band on each edge: lime on top, yellow on the bottom, and red on the left and
    // blue on the right between them. The middle is gray.
    private static Bitmap CreateEdgeBandedBitmap()
    {
        Bitmap bitmap = new(16, 16);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.Gray);
        graphics.FillRectangle(Brushes.Lime, 0, 0, 16, 4);
        graphics.FillRectangle(Brushes.Yellow, 0, 12, 16, 4);
        graphics.FillRectangle(Brushes.Red, 0, 4, 4, 8);
        graphics.FillRectangle(Brushes.Blue, 12, 4, 4, 8);
        return bitmap;
    }

    private static byte[] CreateJpegWithEmbeddedThumbnail()
    {
        byte[] embeddedThumbnail;
        using (Bitmap blue = new(16, 8))
        using (MemoryStream thumbnailStream = new())
        {
            using (Graphics graphics = Graphics.FromImage(blue))
            {
                graphics.Clear(Color.Blue);
            }

            blue.Save(thumbnailStream, ImageFormat.Jpeg);
            embeddedThumbnail = thumbnailStream.ToArray();
        }

        using Bitmap main = new(64, 32);
        using (Graphics graphics = Graphics.FromImage(main))
        {
            graphics.Clear(Color.Red);
        }

        // PropertyItem has no public constructor; reuse one read from an existing image as a template.
        using Bitmap template = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));
        PropertyItem item = template.PropertyItems[0];

        item.Id = PropertyTagThumbnailData;
        item.Type = PropertyTagTypeByte;
        item.Value = embeddedThumbnail;
        item.Len = embeddedThumbnail.Length;
        main.SetPropertyItem(item);

        item.Id = PropertyTagThumbnailCompression;
        item.Type = PropertyTagTypeShort;
        item.Value = BitConverter.GetBytes(ThumbnailCompressionJpeg);
        item.Len = item.Value.Length;
        main.SetPropertyItem(item);

        using MemoryStream stream = new();
        main.Save(stream, ImageFormat.Jpeg);
        return stream.ToArray();
    }

    // JPEG compression shifts colors slightly, so compare against the dominant channel instead of an exact value.
    private static void AssertMostlyRed(Color color)
    {
        color.R.Should().BeGreaterThan(200);
        color.G.Should().BeLessThan(50);
        color.B.Should().BeLessThan(50);
    }

    private static void AssertMostlyBlue(Color color)
    {
        color.R.Should().BeLessThan(50);
        color.G.Should().BeLessThan(50);
        color.B.Should().BeGreaterThan(200);
    }
}
