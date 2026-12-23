// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Encoder = System.Drawing.Imaging.Encoder;

namespace System.Drawing.Tests;

public class ImageTagAndCloneTests
{
    private const int PropertyTagExifUserComment = 0x9286;
    private const int PropertyTagChrominanceTable = 0x5091;

    private static readonly Color s_red = Color.FromArgb(255, 255, 0, 0);
    private static readonly Color s_green = Color.FromArgb(255, 0, 255, 0);
    private static readonly Color s_blue = Color.FromArgb(255, 0, 0, 255);
    private static readonly Color s_marker = Color.FromArgb(255, 200, 30, 60);

    [Theory]
    [InlineData(nameof(Bitmap))]
    [InlineData(nameof(Metafile))]
    public void Tag_SetAnyValue_GetReturnsSameReference(string kind)
    {
        // Tag stores application data by reference without copying or interpreting it, for every image type,
        // and the managed value stays available after the native image is released.
        Image image = kind == nameof(Bitmap) ? new Bitmap(2, 2) : CreateMetafile();
        List<int> data = [1, 2];

        try
        {
            image.Tag.Should().BeNull();

            image.Tag = data;
            image.Tag.Should().BeSameAs(data);

            data.Add(3);
            image.Tag.Should().BeSameAs(data);
            ((List<int>)image.Tag!).Should().Equal(1, 2, 3);

            image.Tag = "label";
            image.Tag.Should().Be("label");

            object boxed = 42;
            image.Tag = boxed;
            image.Tag.Should().BeSameAs(boxed);

            image.Tag = null;
            image.Tag.Should().BeNull();

            image.Tag = data;
        }
        finally
        {
            image.Dispose();
        }

        image.Tag.Should().BeSameAs(data);
    }

    [Theory]
    [InlineData(nameof(Bitmap))]
    [InlineData(nameof(Metafile))]
    public void Clone_ImageWithTag_DoesNotCopyTag(string kind)
    {
        // Clone copies only the native image. The application data in Tag is neither deep copied nor shared,
        // and setting Tag on the clone must leave the source's Tag and its contents untouched.
        using Image source = kind == nameof(Bitmap) ? new Bitmap(2, 2) : CreateMetafile();
        List<string> data = ["source"];
        source.Tag = data;

        using Image clone = (Image)source.Clone();

        clone.Should().NotBeSameAs(source);
        clone.Should().BeOfType(source.GetType());
        clone.Tag.Should().BeNull();

        clone.Tag = new List<string> { "clone" };

        source.Tag.Should().BeSameAs(data);
        data.Should().Equal("source");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Clone_Bitmap_PixelChangesAreIndependent(bool loadedFromStream, bool writeSourceFirst)
    {
        // A clone starts with exactly the source's pixels, for both in-memory and decoded bitmaps, and from
        // then on per-pixel writes to either image must not be visible in the other, whichever image is
        // written first.
        using MemoryStream stream = new(CreatePatternPng());
        using Bitmap source = loadedFromStream ? new Bitmap(stream) : CreatePatternBitmap();
        Color[,] original = ReadPixels(source);
        original[0, 0].Should().Be(s_red);

        using Bitmap clone = (Bitmap)source.Clone();

        clone.Size.Should().Be(source.Size);
        clone.PixelFormat.Should().Be(source.PixelFormat);
        ReadPixels(clone).Cast<Color>().Should().Equal(original.Cast<Color>());

        Bitmap first = writeSourceFirst ? source : clone;
        Bitmap second = writeSourceFirst ? clone : source;

        first.SetPixel(0, 0, s_marker);
        first.GetPixel(0, 0).Should().Be(s_marker);
        second.GetPixel(0, 0).Should().Be(original[0, 0]);

        second.SetPixel(2, 1, s_marker);
        second.GetPixel(2, 1).Should().Be(s_marker);
        first.GetPixel(2, 1).Should().Be(original[2, 1]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Clone_Bitmap_GraphicsDrawingIsIndependent(bool loadedFromStream)
    {
        // When the first write to an untouched clone goes through Graphics, the drawing must land only in the
        // clone; the source keeps every original pixel.
        using MemoryStream stream = new(CreatePatternPng());
        using Bitmap source = loadedFromStream ? new Bitmap(stream) : CreatePatternBitmap();
        Color[,] original = ReadPixels(source);

        using Bitmap clone = (Bitmap)source.Clone();
        using (Graphics graphics = Graphics.FromImage(clone))
        {
            graphics.Clear(s_marker);
        }

        ReadPixels(clone).Cast<Color>().Should().OnlyContain(color => color == s_marker);
        ReadPixels(source).Cast<Color>().Should().Equal(original.Cast<Color>());
    }

    [Fact]
    public void Clone_IndexedBitmap_PaletteAndIndicesAreIndependent()
    {
        // An indexed clone keeps its own copy of the palette and the pixel indices, so changing either one in
        // the clone must not recolor the source, which must also keep working after the clone is disposed.
        using Bitmap source = new(4, 1, PixelFormat.Format8bppIndexed);
        ColorPalette palette = source.Palette;
        palette.Entries[0] = s_red;
        palette.Entries[1] = s_green;
        palette.Entries[2] = s_blue;
        palette.Entries[3] = s_marker;
        source.Palette = palette;
        WriteIndices(source, [0, 1, 2, 3]);

        Bitmap clone = (Bitmap)source.Clone();

        try
        {
            clone.PixelFormat.Should().Be(PixelFormat.Format8bppIndexed);
            clone.Palette.Entries.Should().Equal(source.Palette.Entries);
            ReadIndices(clone).Should().Equal(0, 1, 2, 3);

            ColorPalette clonePalette = clone.Palette;
            clonePalette.Entries[1] = s_marker;
            clone.Palette = clonePalette;
            clone.GetPixel(1, 0).Should().Be(s_marker);
            source.GetPixel(1, 0).Should().Be(s_green);

            WriteIndices(clone, [3, 3, 3, 3]);
            clone.GetPixel(0, 0).Should().Be(s_marker);
            ReadIndices(source).Should().Equal(0, 1, 2, 3);
        }
        finally
        {
            clone.Dispose();
        }

        source.Palette.Entries[1].Should().Be(s_green);
        ReadIndices(source).Should().Equal(0, 1, 2, 3);
        source.GetPixel(0, 0).Should().Be(s_red);
        source.GetPixel(1, 0).Should().Be(s_green);
        source.GetPixel(2, 0).Should().Be(s_blue);
    }

    [Fact]
    public void Clone_MultiPageTiff_ClonesEveryFrameIndependently()
    {
        // Cloning a multi-page image copies every page, not just the active one. Changing the clone's active
        // page must not move the source's, and the clone's pages must stay readable after the source is disposed.
        using MemoryStream stream = new(CreateTwoPageTiff(s_red, s_blue));
        Bitmap source = new(stream);
        Bitmap? clone = null;

        try
        {
            source.GetFrameCount(FrameDimension.Page).Should().Be(2);
            clone = (Bitmap)source.Clone();

            clone.GetFrameCount(FrameDimension.Page).Should().Be(2);
            clone.GetPixel(0, 0).Should().Be(s_red);

            clone.SelectActiveFrame(FrameDimension.Page, 1);
            clone.GetPixel(0, 0).Should().Be(s_blue);
            source.GetPixel(0, 0).Should().Be(s_red);

            source.Dispose();

            clone.GetPixel(1, 1).Should().Be(s_blue);
            clone.SelectActiveFrame(FrameDimension.Page, 0);
            clone.GetPixel(1, 1).Should().Be(s_red);
            clone.SelectActiveFrame(FrameDimension.Page, 1);
            clone.GetPixel(1, 1).Should().Be(s_blue);
        }
        finally
        {
            source.Dispose();
            clone?.Dispose();
        }
    }

    [Fact]
    public void Clone_ImageWithPropertyItems_CopiesMetadataIndependently()
    {
        // A clone carries the source's property items (ids, types, lengths and values). Removing or replacing
        // items on one image must not change the other, and the clone keeps its metadata after the source is
        // disposed.
        Bitmap source = new(Helpers.GetTestBitmapPath("nature24bits.jpg"));
        Bitmap? clone = null;

        try
        {
            PropertyItem[] expected = source.PropertyItems;
            expected.Should().HaveCount(3);

            clone = (Bitmap)source.Clone();
            AssertPropertyItemsEqual(expected, clone.PropertyItems);

            clone.RemovePropertyItem(PropertyTagExifUserComment);
            source.PropertyIdList.Should().Equal(expected.Select(item => item.Id));

            PropertyItem replacement = source.GetPropertyItem(PropertyTagChrominanceTable)!;
            replacement.Value = new byte[replacement.Len];
            source.SetPropertyItem(replacement);
            source.GetPropertyItem(PropertyTagChrominanceTable)!.Value.Should().Equal(replacement.Value);

            source.Dispose();

            AssertPropertyItemsEqual(expected[1..], clone.PropertyItems);
        }
        finally
        {
            source.Dispose();
            clone?.Dispose();
        }
    }

    [Fact]
    public void Clone_Metafile_DisposeSource_CloneRemainsUsable()
    {
        // A metafile clone owns its own native metafile: it reports the same header as the source and still
        // plays back the recorded drawing after the source is disposed.
        Metafile source = CreateMetafile();
        MetafileHeader sourceHeader = source.GetMetafileHeader();

        using Metafile clone = (Metafile)source.Clone();
        source.Dispose();

        MetafileHeader cloneHeader = clone.GetMetafileHeader();
        cloneHeader.Type.Should().Be(sourceHeader.Type);
        cloneHeader.Bounds.Should().Be(sourceHeader.Bounds);
        cloneHeader.MetafileSize.Should().Be(sourceHeader.MetafileSize);

        using Bitmap target = new(20, 20, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(target))
        {
            graphics.Clear(Color.White);
            graphics.DrawImage(clone, new Rectangle(0, 0, 20, 20));
        }

        target.GetPixel(10, 10).Should().Be(s_red);
    }

    private static Bitmap CreatePatternBitmap()
    {
        Bitmap bitmap = new(3, 2, PixelFormat.Format32bppArgb);
        bitmap.SetPixel(0, 0, s_red);
        bitmap.SetPixel(1, 0, s_green);
        bitmap.SetPixel(2, 0, s_blue);
        bitmap.SetPixel(0, 1, Color.FromArgb(255, 255, 255, 0));
        bitmap.SetPixel(1, 1, Color.FromArgb(255, 0, 0, 0));
        bitmap.SetPixel(2, 1, Color.FromArgb(255, 255, 255, 255));
        return bitmap;
    }

    private static byte[] CreatePatternPng()
    {
        using Bitmap pattern = CreatePatternBitmap();
        return Encode(pattern, ImageFormat.Png);
    }

    private static Color[,] ReadPixels(Bitmap bitmap)
    {
        Color[,] pixels = new Color[bitmap.Width, bitmap.Height];
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                pixels[x, y] = bitmap.GetPixel(x, y);
            }
        }

        return pixels;
    }

    private static byte[] Encode(Image image, ImageFormat format)
    {
        using MemoryStream stream = new();
        image.Save(stream, format);
        return stream.ToArray();
    }

    private static void WriteIndices(Bitmap bitmap, byte[] indices)
    {
        BitmapData data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, 1), ImageLockMode.WriteOnly, bitmap.PixelFormat);
        try
        {
            Marshal.Copy(indices, 0, data.Scan0, indices.Length);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    private static byte[] ReadIndices(Bitmap bitmap)
    {
        byte[] indices = new byte[bitmap.Width];
        BitmapData data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, 1), ImageLockMode.ReadOnly, bitmap.PixelFormat);
        try
        {
            Marshal.Copy(data.Scan0, indices, 0, indices.Length);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        return indices;
    }

    private static byte[] CreateTwoPageTiff(Color first, Color second)
    {
        ImageCodecInfo tiffEncoder = ImageCodecInfo.GetImageEncoders().Single(codec => codec.FormatID == ImageFormat.Tiff.Guid);

        using Bitmap firstPage = CreateSolidBitmap(first);
        using Bitmap secondPage = CreateSolidBitmap(second);
        using MemoryStream stream = new();

        using (EncoderParameters parameters = CreateSaveFlag(EncoderValue.MultiFrame))
        {
            firstPage.Save(stream, tiffEncoder, parameters);
        }

        using (EncoderParameters parameters = CreateSaveFlag(EncoderValue.FrameDimensionPage))
        {
            firstPage.SaveAdd(secondPage, parameters);
        }

        using (EncoderParameters parameters = CreateSaveFlag(EncoderValue.Flush))
        {
            firstPage.SaveAdd(parameters);
        }

        return stream.ToArray();
    }

    private static EncoderParameters CreateSaveFlag(EncoderValue value)
    {
        EncoderParameters parameters = new(1);
        parameters.Param[0] = new EncoderParameter(Encoder.SaveFlag, (long)value);
        return parameters;
    }

    private static Bitmap CreateSolidBitmap(Color color)
    {
        Bitmap bitmap = new(2, 2, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Clear(color);
        return bitmap;
    }

    private static Metafile CreateMetafile()
    {
        using MemoryStream stream = new();
        using (Bitmap reference = new(1, 1))
        using (Graphics referenceGraphics = Graphics.FromImage(reference))
        {
            nint hdc = referenceGraphics.GetHdc();
            try
            {
                using Metafile recording = new(stream, hdc, EmfType.EmfPlusOnly);
                using Graphics graphics = Graphics.FromImage(recording);
                using SolidBrush brush = new(s_red);
                graphics.FillRectangle(brush, 0, 0, 10, 10);
            }
            finally
            {
                referenceGraphics.ReleaseHdc(hdc);
            }
        }

        return new Metafile(new MemoryStream(stream.ToArray()));
    }

    private static void AssertPropertyItemsEqual(PropertyItem[] expected, PropertyItem[] actual)
    {
        actual.Select(item => item.Id).Should().Equal(expected.Select(item => item.Id));
        for (int i = 0; i < expected.Length; i++)
        {
            actual[i].Type.Should().Be(expected[i].Type);
            actual[i].Len.Should().Be(expected[i].Len);
            actual[i].Value.Should().Equal(expected[i].Value);
        }
    }
}
