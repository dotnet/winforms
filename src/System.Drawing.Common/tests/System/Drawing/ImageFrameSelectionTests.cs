// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace System.Drawing.Tests;

public class ImageFrameSelectionTests
{
    private const string Gif = "Gif";
    private const string Tiff = "Tiff";
    private const string TimeGuid = "6aedbd6d-3fb5-418a-83a6-7f45229dc872";
    private const string ResolutionGuid = "84236f7b-3bd3-428f-8dab-4ea1439ca315";
    private const string PageGuid = "7462dc86-6180-4c7e-8e3f-ee7333a7a483";
    private const string UnknownGuid = "48749428-316f-496a-ab30-c819a92b3137";

    private const int GenericErrorHResult = unchecked((int)0x80004005);

    private const int GifWidth = 3;
    private const int GifHeight = 2;
    private const int GifFrameCount = 3;

    private static readonly Color[] s_gifPalette =
    [
        Color.FromArgb(255, 0, 0),
        Color.FromArgb(0, 255, 0),
        Color.FromArgb(0, 0, 255),
        Color.FromArgb(255, 255, 255)
    ];

    private const int TiffPageCount = 3;

    private static readonly Size[] s_tiffPageSizes = [new(2, 2), new(3, 1), new(1, 3)];

    [Fact]
    public void FrameDimensionsList_AnimatedGif_ExposesOnlyTimeFrames()
    {
        // An animated GIF groups its frames by time only, and the time dimension reports every encoded frame.
        using MemoryStream stream = new(CreateAnimatedGif());
        using Bitmap bitmap = new(stream);

        bitmap.FrameDimensionsList.Should().Equal(FrameDimension.Time.Guid);
        bitmap.GetFrameCount(FrameDimension.Time).Should().Be(GifFrameCount);
    }

    [Fact]
    public void FrameDimensionsList_MultiPageTiff_ExposesOnlyPageFrames()
    {
        // A multi-page TIFF groups its frames by page only, and the page dimension reports every page.
        using MemoryStream stream = new(CreateMultiPageTiff());
        using Bitmap bitmap = new(stream);

        bitmap.FrameDimensionsList.Should().Equal(FrameDimension.Page.Guid);
        bitmap.GetFrameCount(FrameDimension.Page).Should().Be(s_tiffPageSizes.Length);
    }

    public static TheoryData<string, string> SingleFrameEncodedImageTestData => new()
    {
        { nameof(ImageFormat.Png), PageGuid },
        { nameof(ImageFormat.Bmp), PageGuid },
        { nameof(ImageFormat.Jpeg), PageGuid },
        { nameof(ImageFormat.Tiff), PageGuid },
        { nameof(ImageFormat.Gif), TimeGuid }
    };

    [Theory]
    [MemberData(nameof(SingleFrameEncodedImageTestData))]
    public void FrameDimensionsList_DecodedSingleFrameImage_ExposesOnlyCodecDimension(string format, string expectedDimension)
    {
        // Even with one frame, a decoded image advertises only the dimension its codec uses (time for GIF, page for
        // the others). A consumer that rebuilds a dimension from the advertised GUID gets the matching standard
        // dimension and can count frames along it, while the other standard dimensions and an unrecognized dimension
        // are rejected.
        ImageFormat imageFormat = format switch
        {
            nameof(ImageFormat.Png) => ImageFormat.Png,
            nameof(ImageFormat.Bmp) => ImageFormat.Bmp,
            nameof(ImageFormat.Jpeg) => ImageFormat.Jpeg,
            nameof(ImageFormat.Tiff) => ImageFormat.Tiff,
            nameof(ImageFormat.Gif) => ImageFormat.Gif,
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };

        using MemoryStream stream = new();
        using (Bitmap source = new(3, 2))
        {
            source.Save(stream, imageFormat);
        }

        stream.Position = 0;
        using Bitmap bitmap = new(stream);
        bitmap.RawFormat.Should().Be(imageFormat);

        Guid expectedGuid = new(expectedDimension);
        bitmap.FrameDimensionsList.Should().Equal(expectedGuid);

        FrameDimension advertised = new(bitmap.FrameDimensionsList[0]);
        advertised.Should().Be(expectedGuid == FrameDimension.Time.Guid ? FrameDimension.Time : FrameDimension.Page);
        bitmap.GetFrameCount(advertised).Should().Be(1);

        foreach (FrameDimension other in (FrameDimension[])[FrameDimension.Time, FrameDimension.Resolution, FrameDimension.Page, new(new Guid(UnknownGuid))])
        {
            if (other.Guid == expectedGuid)
            {
                continue;
            }

            Action action = () => bitmap.GetFrameCount(other);
            action.Should().Throw<ExternalException>().Which.ErrorCode.Should().Be(GenericErrorHResult);
        }
    }

    [Fact]
    public void FrameDimensionsList_NewBitmap_ExposesOnlyPageAndReturnsCopy()
    {
        // An in-memory bitmap advertises a single page dimension, and each read returns a fresh array so changing the
        // returned identifiers does not change what the image reports.
        using Bitmap bitmap = new(3, 2);

        Guid[] dimensions = bitmap.FrameDimensionsList;
        dimensions.Should().Equal(FrameDimension.Page.Guid);

        dimensions[0] = FrameDimension.Time.Guid;

        bitmap.FrameDimensionsList.Should().NotBeSameAs(dimensions).And.Equal(FrameDimension.Page.Guid);
    }

    [Fact]
    public void SelectActiveFrame_AnimatedGif_ShowsSelectedFramePixels()
    {
        // Selecting a GIF frame, including going back to an earlier frame, must expose exactly that frame's pixels.
        using MemoryStream stream = new(CreateAnimatedGif());
        using Bitmap bitmap = new(stream);

        foreach (int frame in (int[])[2, 0, 1])
        {
            bitmap.SelectActiveFrame(FrameDimension.Time, frame).Should().Be(0);

            bitmap.Size.Should().Be(new Size(GifWidth, GifHeight));
            for (int y = 0; y < GifHeight; y++)
            {
                for (int x = 0; x < GifWidth; x++)
                {
                    bitmap.GetPixel(x, y).ToArgb().Should().Be(
                        s_gifPalette[GifPaletteIndex(frame, x, y)].ToArgb(),
                        $"frame {frame} pixel ({x}, {y}) should come from the selected frame");
                }
            }
        }
    }

    [Fact]
    public void SelectActiveFrame_MultiPageTiff_ShowsSelectedPageSizeAndPixels()
    {
        // Selecting a TIFF page, including going back to an earlier page, must expose that page's own size and
        // pixels rather than those of a previously selected page.
        using MemoryStream stream = new(CreateMultiPageTiff());
        using Bitmap bitmap = new(stream);

        foreach (int page in (int[])[2, 0, 1])
        {
            bitmap.SelectActiveFrame(FrameDimension.Page, page).Should().Be(0);

            Size size = s_tiffPageSizes[page];
            bitmap.Size.Should().Be(size);
            for (int y = 0; y < size.Height; y++)
            {
                for (int x = 0; x < size.Width; x++)
                {
                    int gray = TiffGrayValue(page, x, y);
                    bitmap.GetPixel(x, y).ToArgb().Should().Be(
                        Color.FromArgb(gray, gray, gray).ToArgb(),
                        $"page {page} pixel ({x}, {y}) should come from the selected page");
                }
            }
        }
    }

    [Theory]
    [InlineData(Gif, PageGuid)]
    [InlineData(Gif, ResolutionGuid)]
    [InlineData(Gif, UnknownGuid)]
    [InlineData(Tiff, TimeGuid)]
    [InlineData(Tiff, ResolutionGuid)]
    [InlineData(Tiff, UnknownGuid)]
    public void GetFrameCount_DimensionNotExposedByDecodedImage_ThrowsExternalException(string format, string dimension)
    {
        // A decoded image rejects counting frames along a dimension its format does not expose, including the
        // resolution grouping and an unrecognized dimension identifier; GDI+ reports this as a generic error.
        using MemoryStream stream = new(CreateImage(format));
        using Bitmap bitmap = new(stream);

        Action action = () => bitmap.GetFrameCount(new FrameDimension(new Guid(dimension)));

        action.Should().Throw<ExternalException>().Which.ErrorCode.Should().Be(GenericErrorHResult);
    }

    [Theory]
    [InlineData(Gif, PageGuid)]
    [InlineData(Gif, ResolutionGuid)]
    [InlineData(Gif, UnknownGuid)]
    [InlineData(Tiff, TimeGuid)]
    [InlineData(Tiff, ResolutionGuid)]
    [InlineData(Tiff, UnknownGuid)]
    public void SelectActiveFrame_DimensionNotExposedByDecodedImage_ThrowsExternalException(string format, string dimension)
    {
        // A decoded image rejects switching to another frame along a dimension its format does not expose, including
        // the resolution grouping and an unrecognized dimension identifier. Frame 1 is requested because GDI+ accepts
        // reselecting the already active frame 0 for any dimension.
        using MemoryStream stream = new(CreateImage(format));
        using Bitmap bitmap = new(stream);

        Action action = () => bitmap.SelectActiveFrame(new FrameDimension(new Guid(dimension)), 1);

        action.Should().Throw<ExternalException>().Which.ErrorCode.Should().Be(GenericErrorHResult);
    }

    [Theory]
    [InlineData(Gif, TimeGuid, -1)]
    [InlineData(Gif, TimeGuid, GifFrameCount)]
    [InlineData(Gif, TimeGuid, int.MaxValue)]
    [InlineData(Tiff, PageGuid, -1)]
    [InlineData(Tiff, PageGuid, TiffPageCount)]
    [InlineData(Tiff, PageGuid, int.MaxValue)]
    public void SelectActiveFrame_FrameIndexOutOfRange_ThrowsExternalException(string format, string dimension, int frameIndex)
    {
        // Selecting a frame before the first or at/after the frame count of a real multi-frame image is rejected;
        // GDI+ reports this as a generic error.
        using MemoryStream stream = new(CreateImage(format));
        using Bitmap bitmap = new(stream);

        Action action = () => bitmap.SelectActiveFrame(new FrameDimension(new Guid(dimension)), frameIndex);

        action.Should().Throw<ExternalException>().Which.ErrorCode.Should().Be(GenericErrorHResult);
    }

    [Fact]
    public void SelectActiveFrame_StockAnimatedGif_SelectsDistinctFramesRepeatably()
    {
        // A real animated GIF from the shared test data exposes several time frames whose selected content changes
        // between the first and last frame and is reproduced when a frame is selected again.
        using Bitmap bitmap = new(Helpers.GetTestBitmapPath("animated-timer-1fps-repeat-2.gif"));

        bitmap.FrameDimensionsList.Should().Equal(FrameDimension.Time.Guid);
        int frameCount = bitmap.GetFrameCount(FrameDimension.Time);
        frameCount.Should().BeGreaterThan(1);

        bitmap.SelectActiveFrame(FrameDimension.Time, 0);
        int[] first = ReadPixels(bitmap);
        bitmap.SelectActiveFrame(FrameDimension.Time, frameCount - 1);
        int[] last = ReadPixels(bitmap);
        bitmap.SelectActiveFrame(FrameDimension.Time, 0);
        int[] firstAgain = ReadPixels(bitmap);

        last.Should().NotEqual(first);
        firstAgain.Should().Equal(first);
    }

    private static byte[] CreateImage(string format) => format switch
    {
        Gif => CreateAnimatedGif(),
        Tiff => CreateMultiPageTiff(),
        _ => throw new ArgumentOutOfRangeException(nameof(format))
    };

    private static int GifPaletteIndex(int frame, int x, int y) => (frame + x + (2 * y)) % s_gifPalette.Length;

    private static int TiffGrayValue(int page, int x, int y) => 40 + (page * 80) + (y * s_tiffPageSizes[page].Width) + x;

    private static int[] ReadPixels(Bitmap bitmap)
    {
        int[] pixels = new int[bitmap.Width * bitmap.Height];
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                pixels[(y * bitmap.Width) + x] = bitmap.GetPixel(x, y).ToArgb();
            }
        }

        return pixels;
    }

    // Builds a GIF89a with a four-color global palette and fully opaque full-size frames whose pixels differ per frame.
    private static byte[] CreateAnimatedGif()
    {
        using MemoryStream stream = new();
        using BinaryWriter writer = new(stream);

        writer.Write("GIF89a"u8);
        writer.Write((ushort)GifWidth);
        writer.Write((ushort)GifHeight);

        // Global color table present, 2 bits of color resolution, 4 entries.
        writer.Write((byte)0x91);
        writer.Write((byte)0);
        writer.Write((byte)0);
        foreach (Color color in s_gifPalette)
        {
            writer.Write(color.R);
            writer.Write(color.G);
            writer.Write(color.B);
        }

        for (int frame = 0; frame < GifFrameCount; frame++)
        {
            // Graphic control extension: leave the frame in place, 100 ms delay, no transparency.
            writer.Write((byte[])[0x21, 0xF9, 0x04, 0x04]);
            writer.Write((ushort)10);
            writer.Write((byte[])[0x00, 0x00]);

            writer.Write((byte)0x2C);
            writer.Write((ushort)0);
            writer.Write((ushort)0);
            writer.Write((ushort)GifWidth);
            writer.Write((ushort)GifHeight);
            writer.Write((byte)0);

            byte[] indices = new byte[GifWidth * GifHeight];
            for (int y = 0; y < GifHeight; y++)
            {
                for (int x = 0; x < GifWidth; x++)
                {
                    indices[(y * GifWidth) + x] = (byte)GifPaletteIndex(frame, x, y);
                }
            }

            writer.Write((byte)2);
            byte[] data = EncodeGifLzw(indices);
            for (int offset = 0; offset < data.Length; offset += 255)
            {
                int length = Math.Min(255, data.Length - offset);
                writer.Write((byte)length);
                writer.Write(data, offset, length);
            }

            writer.Write((byte)0);
        }

        writer.Write((byte)0x3B);
        writer.Flush();
        return stream.ToArray();
    }

    // Emits a clear code before every pair of 2-bit literals so the code width stays at 3 bits and the
    // decoder's string table never grows beyond its initial codes.
    private static byte[] EncodeGifLzw(byte[] indices)
    {
        const int ClearCode = 4;
        const int EndCode = 5;
        const int CodeWidth = 3;

        List<byte> output = [];
        int buffer = 0;
        int bitCount = 0;

        void Emit(int code)
        {
            buffer |= code << bitCount;
            bitCount += CodeWidth;
            while (bitCount >= 8)
            {
                output.Add((byte)buffer);
                buffer >>= 8;
                bitCount -= 8;
            }
        }

        for (int i = 0; i < indices.Length; i++)
        {
            if (i % 2 == 0)
            {
                Emit(ClearCode);
            }

            Emit(indices[i]);
        }

        Emit(EndCode);
        if (bitCount > 0)
        {
            output.Add((byte)buffer);
        }

        return [.. output];
    }

    // Builds a little-endian, uncompressed, 8-bit grayscale TIFF with one page per entry in the page size table.
    private static byte[] CreateMultiPageTiff()
    {
        const ushort TagCount = 9;
        const int IfdSize = 2 + (TagCount * 12) + 4;

        using MemoryStream stream = new();
        using BinaryWriter writer = new(stream);

        writer.Write("II"u8);
        writer.Write((ushort)42);
        writer.Write(8u);

        for (int page = 0; page < s_tiffPageSizes.Length; page++)
        {
            Size size = s_tiffPageSizes[page];
            byte[] pixels = new byte[size.Width * size.Height];
            for (int y = 0; y < size.Height; y++)
            {
                for (int x = 0; x < size.Width; x++)
                {
                    pixels[(y * size.Width) + x] = (byte)TiffGrayValue(page, x, y);
                }
            }

            uint dataOffset = (uint)(stream.Position + IfdSize);
            uint paddedLength = (uint)((pixels.Length + 1) & ~1);
            uint nextIfdOffset = page == s_tiffPageSizes.Length - 1 ? 0 : dataOffset + paddedLength;

            writer.Write(TagCount);
            WriteShortEntry(writer, 256, (ushort)size.Width);
            WriteShortEntry(writer, 257, (ushort)size.Height);
            WriteShortEntry(writer, 258, 8);
            WriteShortEntry(writer, 259, 1);
            WriteShortEntry(writer, 262, 1);
            WriteLongEntry(writer, 273, dataOffset);
            WriteShortEntry(writer, 277, 1);
            WriteShortEntry(writer, 278, (ushort)size.Height);
            WriteLongEntry(writer, 279, (uint)pixels.Length);
            writer.Write(nextIfdOffset);

            writer.Write(pixels);
            if (pixels.Length % 2 != 0)
            {
                writer.Write((byte)0);
            }
        }

        writer.Flush();
        return stream.ToArray();

        static void WriteShortEntry(BinaryWriter writer, ushort tag, ushort value)
        {
            writer.Write(tag);
            writer.Write((ushort)3);
            writer.Write(1u);
            writer.Write(value);
            writer.Write((ushort)0);
        }

        static void WriteLongEntry(BinaryWriter writer, ushort tag, uint value)
        {
            writer.Write(tag);
            writer.Write((ushort)4);
            writer.Write(1u);
            writer.Write(value);
        }
    }
}
