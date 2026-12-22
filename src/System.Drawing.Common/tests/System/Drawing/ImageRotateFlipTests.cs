// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;
using System.Text;

namespace System.Drawing.Tests;

public class ImageRotateFlipTests
{
    // Each letter names a distinct opaque color. The source image is three pixels wide and two pixels high:
    //   A B C
    //   D E F
    private static readonly (char Name, Color Color)[] s_palette =
    [
        ('A', Color.FromArgb(255, 255, 0, 0)),
        ('B', Color.FromArgb(255, 0, 255, 0)),
        ('C', Color.FromArgb(255, 0, 0, 255)),
        ('D', Color.FromArgb(255, 255, 255, 0)),
        ('E', Color.FromArgb(255, 0, 255, 255)),
        ('F', Color.FromArgb(255, 255, 0, 255)),
    ];

    private const string SourceLayout = "ABC/DEF";

    // Rows are separated by '/'. Rotations are clockwise and are applied before the flip.
    public static TheoryData<string, string> RotateFlip_TestData => new()
    {
        { nameof(RotateFlipType.RotateNoneFlipNone), "ABC/DEF" },
        { nameof(RotateFlipType.Rotate90FlipNone), "DA/EB/FC" },
        { nameof(RotateFlipType.Rotate180FlipNone), "FED/CBA" },
        { nameof(RotateFlipType.Rotate270FlipNone), "CF/BE/AD" },
        { nameof(RotateFlipType.RotateNoneFlipX), "CBA/FED" },
        { nameof(RotateFlipType.Rotate90FlipX), "AD/BE/CF" },
        { nameof(RotateFlipType.Rotate180FlipX), "DEF/ABC" },
        { nameof(RotateFlipType.Rotate270FlipX), "FC/EB/DA" },
        { nameof(RotateFlipType.RotateNoneFlipY), "DEF/ABC" },
        { nameof(RotateFlipType.Rotate90FlipY), "FC/EB/DA" },
        { nameof(RotateFlipType.Rotate180FlipY), "CBA/FED" },
        { nameof(RotateFlipType.Rotate270FlipY), "AD/BE/CF" },
        { nameof(RotateFlipType.RotateNoneFlipXY), "FED/CBA" },
        { nameof(RotateFlipType.Rotate90FlipXY), "CF/BE/AD" },
        { nameof(RotateFlipType.Rotate180FlipXY), "ABC/DEF" },
        { nameof(RotateFlipType.Rotate270FlipXY), "DA/EB/FC" },
    };

    [Theory]
    [MemberData(nameof(RotateFlip_TestData))]
    public void RotateFlip_EveryNamedValue_ProducesExpectedSizeAndPixels(string rotateFlipTypeName, string expectedLayout)
    {
        // Every named RotateFlipType value, including the Y and XY names that alias a rotate/flip-X combination,
        // must swap the width and height for quarter turns and move each source pixel to the expected position.
        // The rows are derived from the geometric meaning of each name so the aliases are verified independently.
        RotateFlipType rotateFlipType = Enum.Parse<RotateFlipType>(rotateFlipTypeName);
        using Bitmap bitmap = CreateBitmap(SourceLayout);

        bitmap.RotateFlip(rotateFlipType);

        ReadLayout(bitmap).Should().Be(expectedLayout);
    }

    [Fact]
    public void RotateFlip_RepeatedQuarterTurns_RestoreOriginalImage()
    {
        // Rotating an image a quarter turn four times must bring it back to its original size and pixels, and each
        // intermediate call must operate on the result of the previous one rather than on the original image.
        using Bitmap bitmap = CreateBitmap(SourceLayout);

        bitmap.RotateFlip(RotateFlipType.Rotate90FlipNone);
        ReadLayout(bitmap).Should().Be("DA/EB/FC");
        bitmap.RotateFlip(RotateFlipType.Rotate90FlipNone);
        ReadLayout(bitmap).Should().Be("FED/CBA");
        bitmap.RotateFlip(RotateFlipType.Rotate90FlipNone);
        ReadLayout(bitmap).Should().Be("CF/BE/AD");
        bitmap.RotateFlip(RotateFlipType.Rotate90FlipNone);
        ReadLayout(bitmap).Should().Be(SourceLayout);
    }

    [Fact]
    public void RotateFlip_UnvalidatedImageFromStream_ProducesExpectedPixels()
    {
        // An image loaded from an encoded stream without validation is decoded lazily by GDI+; rotating it before
        // any pixel access must still transform the decoded pixels and report the swapped dimensions.
        using MemoryStream stream = new();
        using (Bitmap source = CreateBitmap(SourceLayout))
        {
            source.Save(stream, ImageFormat.Png);
        }

        stream.Position = 0;
        using Image image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: false);

        image.RotateFlip(RotateFlipType.Rotate270FlipNone);

        image.Size.Should().Be(new Size(2, 3));
        ReadLayout((Bitmap)image).Should().Be("CF/BE/AD");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(8)]
    [InlineData(int.MaxValue)]
    public void RotateFlip_UndefinedValue_ThrowsArgumentExceptionAndLeavesImageUnchanged(int value)
    {
        // Values outside the RotateFlipType range are rejected by GDI+; the failure must surface as an exception and
        // the image must keep its original size and pixels.
        using Bitmap bitmap = CreateBitmap(SourceLayout);

        Action action = () => bitmap.RotateFlip((RotateFlipType)value);

        action.Should().Throw<ArgumentException>();
        ReadLayout(bitmap).Should().Be(SourceLayout);
    }

    [Fact]
    public void RotateFlip_DisposedImage_ThrowsArgumentException()
    {
        // After disposal the native image is released, so rotating must fail with an exception rather than touching
        // freed memory.
        Bitmap bitmap = CreateBitmap(SourceLayout);
        bitmap.Dispose();

        Action action = () => bitmap.RotateFlip(RotateFlipType.Rotate90FlipNone);

        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(RotateFlipType.RotateNoneFlipNone)]
    [InlineData(RotateFlipType.Rotate90FlipNone)]
    public void RotateFlip_Metafile_ThrowsNotImplementedException(RotateFlipType rotateFlipType)
    {
        // GDI+ cannot rotate or flip metafiles in place; the native failure must surface to the caller instead of
        // being silently ignored, and the metafile must keep its original size.
        using Metafile metafile = new(Helpers.GetTestBitmapPath("telescope_01.wmf"));
        Size originalSize = metafile.Size;

        Action action = () => metafile.RotateFlip(rotateFlipType);

        action.Should().Throw<NotImplementedException>();
        metafile.Size.Should().Be(originalSize);
    }

    private static Bitmap CreateBitmap(string layout)
    {
        string[] rows = layout.Split('/');
        Bitmap bitmap = new(rows[0].Length, rows.Length, PixelFormat.Format32bppArgb);
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                bitmap.SetPixel(x, y, s_palette.Single(entry => entry.Name == rows[y][x]).Color);
            }
        }

        return bitmap;
    }

    private static string ReadLayout(Bitmap bitmap)
    {
        StringBuilder builder = new();
        for (int y = 0; y < bitmap.Height; y++)
        {
            if (y > 0)
            {
                builder.Append('/');
            }

            for (int x = 0; x < bitmap.Width; x++)
            {
                int argb = bitmap.GetPixel(x, y).ToArgb();
                builder.Append(s_palette.Single(entry => entry.Color.ToArgb() == argb).Name);
            }
        }

        return builder.ToString();
    }
}
