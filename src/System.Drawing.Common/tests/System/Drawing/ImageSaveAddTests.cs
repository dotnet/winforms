// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Encoder = System.Drawing.Imaging.Encoder;

namespace System.Drawing.Tests;

public class ImageSaveAddTests : FileCleanupTestBase
{
    private const int ImageSize = 8;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SaveAdd_ImageOverload_TiffPages_ProducesExpectedFrames(bool saveToFile)
    {
        // Starting a multi-frame TIFF, appending two pages with SaveAdd(Image, ...) and flushing should produce
        // a three-page TIFF whose pages keep the size and color of each image in the order they were added.
        using Bitmap first = CreateSolidBitmap(Color.Red, ImageSize, ImageSize);
        using Bitmap second = CreateSolidBitmap(Color.Lime, ImageSize, ImageSize);
        using Bitmap third = CreateSolidBitmap(Color.Blue, ImageSize * 2, ImageSize);
        string path = GetTestFilePath();
        using MemoryStream stream = new();

        if (saveToFile)
        {
            using EncoderParameters multiFrame = CreateSaveFlag(EncoderValue.MultiFrame);
            first.Save(path, GetTiffEncoder(), multiFrame);
        }
        else
        {
            using EncoderParameters multiFrame = CreateSaveFlag(EncoderValue.MultiFrame);
            first.Save(stream, GetTiffEncoder(), multiFrame);
        }

        using (EncoderParameters page = CreateSaveFlag(EncoderValue.FrameDimensionPage))
        {
            first.SaveAdd(second, page);
            first.SaveAdd(third, page);
        }

        using (EncoderParameters flush = CreateSaveFlag(EncoderValue.Flush))
        {
            first.SaveAdd(flush);
        }

        using MemoryStream? decodedStream = saveToFile ? null : new(stream.ToArray());
        using Bitmap decoded = decodedStream is null ? new(path) : new(decodedStream);
        AssertPages(
            decoded,
            (Color.Red, new Size(ImageSize, ImageSize)),
            (Color.Lime, new Size(ImageSize, ImageSize)),
            (Color.Blue, new Size(ImageSize * 2, ImageSize)));
    }

    [Fact]
    public void SaveAdd_ParametersOverload_AppendsCurrentImageContent()
    {
        // SaveAdd(EncoderParameters) with FrameDimensionPage appends the image's own content as a new page,
        // using the pixels it has at the time of the call rather than at the time of the initial save.
        using Bitmap image = CreateSolidBitmap(Color.Red, ImageSize, ImageSize);
        using MemoryStream stream = new();

        using (EncoderParameters multiFrame = CreateSaveFlag(EncoderValue.MultiFrame))
        {
            image.Save(stream, GetTiffEncoder(), multiFrame);
        }

        Fill(image, Color.Blue);
        using (EncoderParameters page = CreateSaveFlag(EncoderValue.FrameDimensionPage))
        {
            image.SaveAdd(page);
        }

        using (EncoderParameters flush = CreateSaveFlag(EncoderValue.Flush))
        {
            image.SaveAdd(flush);
        }

        using MemoryStream decodedStream = new(stream.ToArray());
        using Bitmap decoded = new(decodedStream);
        AssertPages(
            decoded,
            (Color.Red, new Size(ImageSize, ImageSize)),
            (Color.Blue, new Size(ImageSize, ImageSize)));
    }

    [Fact]
    public void SaveAdd_FlushImmediatelyAfterMultiFrameSave_ProducesSinglePage()
    {
        // Flushing a multi-frame session without adding any pages should close it with just the first page.
        using Bitmap image = CreateSolidBitmap(Color.Red, ImageSize, ImageSize);
        using MemoryStream stream = new();

        using (EncoderParameters multiFrame = CreateSaveFlag(EncoderValue.MultiFrame))
        {
            image.Save(stream, GetTiffEncoder(), multiFrame);
        }

        using (EncoderParameters flush = CreateSaveFlag(EncoderValue.Flush))
        {
            image.SaveAdd(flush);
        }

        using MemoryStream decodedStream = new(stream.ToArray());
        using Bitmap decoded = new(decodedStream);
        AssertPages(decoded, (Color.Red, new Size(ImageSize, ImageSize)));
    }

    [Fact]
    public void SaveAdd_ReusedAndDisposedParameters_DoNotAffectSavedPages()
    {
        // The image does not hold on to the managed encoder parameters after each call returns: one parameter
        // set can be reused for several pages, and disposing it before the session is flushed leaves the
        // already-added pages and the rest of the session intact.
        using Bitmap first = CreateSolidBitmap(Color.Red, ImageSize, ImageSize);
        using Bitmap second = CreateSolidBitmap(Color.Lime, ImageSize, ImageSize);
        using Bitmap third = CreateSolidBitmap(Color.Blue, ImageSize, ImageSize);
        using MemoryStream stream = new();

        EncoderParameters multiFrame = CreateSaveFlag(EncoderValue.MultiFrame);
        first.Save(stream, GetTiffEncoder(), multiFrame);
        multiFrame.Dispose();

        EncoderParameters page = CreateSaveFlag(EncoderValue.FrameDimensionPage);
        first.SaveAdd(second, page);
        first.SaveAdd(third, page);
        page.Dispose();
        page.Param.Should().BeNull();

        using (EncoderParameters flush = CreateSaveFlag(EncoderValue.Flush))
        {
            first.SaveAdd(flush);
        }

        using MemoryStream decodedStream = new(stream.ToArray());
        using Bitmap decoded = new(decodedStream);
        AssertPages(
            decoded,
            (Color.Red, new Size(ImageSize, ImageSize)),
            (Color.Lime, new Size(ImageSize, ImageSize)),
            (Color.Blue, new Size(ImageSize, ImageSize)));
    }

    [Fact]
    public void SaveAdd_NullImage_ThrowsArgumentNullException()
    {
        // The image overload rejects a null frame before calling into GDI+.
        using Bitmap image = CreateSolidBitmap(Color.Red, ImageSize, ImageSize);
        using EncoderParameters page = CreateSaveFlag(EncoderValue.FrameDimensionPage);

        Action action = () => image.SaveAdd(null!, page);

        action.Should().Throw<ArgumentNullException>().WithParameterName("image");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SaveAdd_NullParameters_ThrowsArgumentException(bool addImage)
    {
        // GDI+ requires encoder parameters for every SaveAdd call, even inside an active multi-frame session.
        using Bitmap image = CreateSolidBitmap(Color.Red, ImageSize, ImageSize);
        using Bitmap other = CreateSolidBitmap(Color.Blue, ImageSize, ImageSize);
        using MemoryStream stream = new();
        using (EncoderParameters multiFrame = CreateSaveFlag(EncoderValue.MultiFrame))
        {
            image.Save(stream, GetTiffEncoder(), multiFrame);
        }

        Action action = addImage ? () => image.SaveAdd(other, null) : () => image.SaveAdd(null);

        action.Should().ThrowExactly<ArgumentException>();
    }

    public enum InvalidSequence
    {
        NoPriorSave,
        SingleFrameSave,
        AfterFlush
    }

    public static TheoryData<InvalidSequence, bool> InvalidSequenceData
    {
        get
        {
            TheoryData<InvalidSequence, bool> data = [];
            foreach (InvalidSequence sequence in Enum.GetValues<InvalidSequence>())
            {
                data.Add(sequence, true);
                data.Add(sequence, false);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(InvalidSequenceData))]
    public void SaveAdd_WithoutActiveMultiFrameSession_ThrowsExternalException(InvalidSequence sequence, bool addImage)
    {
        // Adding a page is only valid between a multi-frame Save and its Flush. Without an active session, both
        // overloads surface the native GDI+ failure instead of silently writing anything.
        using Bitmap image = CreateSolidBitmap(Color.Red, ImageSize, ImageSize);
        using Bitmap other = CreateSolidBitmap(Color.Blue, ImageSize, ImageSize);
        using MemoryStream stream = new();

        if (sequence == InvalidSequence.SingleFrameSave)
        {
            image.Save(stream, GetTiffEncoder(), null);
        }
        else if (sequence == InvalidSequence.AfterFlush)
        {
            using (EncoderParameters multiFrame = CreateSaveFlag(EncoderValue.MultiFrame))
            {
                image.Save(stream, GetTiffEncoder(), multiFrame);
            }

            using EncoderParameters flush = CreateSaveFlag(EncoderValue.Flush);
            image.SaveAdd(flush);
        }

        byte[] before = stream.ToArray();
        using EncoderParameters page = CreateSaveFlag(EncoderValue.FrameDimensionPage);

        Action action = addImage ? () => image.SaveAdd(other, page) : () => image.SaveAdd(page);

        action.Should().Throw<ExternalException>();
        stream.ToArray().Should().Equal(before);
    }

    public static TheoryData<string, bool> SingleFrameEncoderFormats
    {
        get
        {
            TheoryData<string, bool> data = [];
            foreach (string format in (string[])["Bmp", "Gif", "Jpeg", "Png"])
            {
                data.Add(format, true);
                data.Add(format, false);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(SingleFrameEncoderFormats))]
    public void SaveAdd_SingleFrameEncoder_ThrowsExternalException(string formatName, bool addImage)
    {
        // Only the TIFF encoder supports multi-frame sessions. Asking another encoder for one still saves the
        // first image, but appending a page afterwards fails in GDI+ and leaves the saved image untouched.
        ImageFormat format = formatName switch
        {
            "Bmp" => ImageFormat.Bmp,
            "Gif" => ImageFormat.Gif,
            "Jpeg" => ImageFormat.Jpeg,
            _ => ImageFormat.Png
        };

        using Bitmap image = CreateSolidBitmap(Color.Red, ImageSize, ImageSize);
        using Bitmap other = CreateSolidBitmap(Color.Blue, ImageSize, ImageSize);
        using MemoryStream stream = new();
        using (EncoderParameters multiFrame = CreateSaveFlag(EncoderValue.MultiFrame))
        {
            image.Save(stream, GetEncoder(format), multiFrame);
        }

        byte[] before = stream.ToArray();
        using EncoderParameters page = CreateSaveFlag(EncoderValue.FrameDimensionPage);
        Action action = addImage ? () => image.SaveAdd(other, page) : () => image.SaveAdd(page);

        action.Should().Throw<ExternalException>();
        stream.ToArray().Should().Equal(before);
        using MemoryStream decodedStream = new(before);
        using Bitmap decoded = new(decodedStream);
        decoded.RawFormat.Should().Be(format);
        decoded.Size.Should().Be(new Size(ImageSize, ImageSize));
    }

    protected override void Dispose(bool disposing)
    {
        try
        {
            Directory.Delete(TestDirectory, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        base.Dispose(disposing);
    }

    private static EncoderParameters CreateSaveFlag(EncoderValue value)
    {
        EncoderParameters parameters = new(1);
        parameters.Param[0] = new EncoderParameter(Encoder.SaveFlag, (long)value);
        return parameters;
    }

    private static ImageCodecInfo GetTiffEncoder() => GetEncoder(ImageFormat.Tiff);

    private static ImageCodecInfo GetEncoder(ImageFormat format) =>
        ImageCodecInfo.GetImageEncoders().Single(codec => codec.FormatID == format.Guid);

    private static Bitmap CreateSolidBitmap(Color color, int width, int height)
    {
        Bitmap bitmap = new(width, height, PixelFormat.Format32bppArgb);
        Fill(bitmap, color);
        return bitmap;
    }

    private static void Fill(Bitmap bitmap, Color color)
    {
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Clear(color);
    }

    private static void AssertPages(Bitmap decoded, params (Color Color, Size Size)[] expectedPages)
    {
        decoded.RawFormat.Should().Be(ImageFormat.Tiff);
        decoded.GetFrameCount(FrameDimension.Page).Should().Be(expectedPages.Length);

        for (int i = 0; i < expectedPages.Length; i++)
        {
            decoded.SelectActiveFrame(FrameDimension.Page, i);
            decoded.Size.Should().Be(expectedPages[i].Size);
            decoded.GetPixel(0, 0).ToArgb().Should().Be(expectedPages[i].Color.ToArgb());
            decoded.GetPixel(decoded.Width - 1, decoded.Height - 1).ToArgb()
                .Should().Be(expectedPages[i].Color.ToArgb());
        }
    }
}
