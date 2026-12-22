// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace System.Drawing.Tests;

public partial class GraphicsTests
{
    private static readonly Color[] s_interpolationQuadrantColors =
    [
        Color.FromArgb(255, 255, 0, 0),
        Color.FromArgb(255, 0, 255, 0),
        Color.FromArgb(255, 0, 0, 255),
        Color.FromArgb(255, 255, 255, 0)
    ];

    // A rejected InterpolationMode value, whether caught by the managed range check or by GDI+,
    // must leave the previously applied mode in place.
    [Theory]
    [InlineData(int.MinValue, typeof(InvalidEnumArgumentException))]
    [InlineData(-2, typeof(InvalidEnumArgumentException))]
    [InlineData(-1, typeof(ArgumentException))]
    [InlineData(8, typeof(InvalidEnumArgumentException))]
    [InlineData(int.MaxValue, typeof(InvalidEnumArgumentException))]
    public void InterpolationMode_SetRejectedValue_KeepsPreviousMode(int value, Type expectedException)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;

        Exception exception = Assert.ThrowsAny<ArgumentException>(() => graphics.InterpolationMode = (InterpolationMode)value);

        Assert.IsType(expectedException, exception);
        Assert.Equal(InterpolationMode.NearestNeighbor, graphics.InterpolationMode);
    }

    // Upscaling a 2x2 four-color image 20x with NearestNeighbor replicates each source pixel into a
    // hard-edged 20x20 block: every destination pixel has the exact color of its source quadrant.
    [Fact]
    public void InterpolationMode_NearestNeighborUpscale_ProducesHardQuadrantBlocks()
    {
        using Bitmap result = DrawUpscaledQuadrants(InterpolationMode.NearestNeighbor);

        for (int y = 0; y < result.Height; y++)
        {
            for (int x = 0; x < result.Width; x++)
            {
                Color expected = s_interpolationQuadrantColors[(y / 20 * 2) + (x / 20)];
                Assert.Equal(expected.ToArgb(), result.GetPixel(x, y).ToArgb());
            }
        }
    }

    // Bilinear upscaling of the same image blends neighboring source pixels: across the boundary
    // between the red and green quadrants it produces opaque pixels that mix both channels.
    // This shows the mode set on Graphics is consumed by DrawImage.
    [Fact]
    public void InterpolationMode_BilinearUpscale_BlendsAcrossQuadrantBoundary()
    {
        using Bitmap result = DrawUpscaledQuadrants(InterpolationMode.Bilinear);

        bool foundBlendedColor = false;
        for (int x = 0; x < result.Width; x++)
        {
            Color color = result.GetPixel(x, 10);
            if (color.A == 255 && color.R is > 0 and < 255 && color.G is > 0 and < 255 && color.B == 0)
            {
                foundBlendedColor = true;
                break;
            }
        }

        Assert.True(foundBlendedColor);
    }

    // Default, Low and High are aliases that GDI+ resolves to concrete modes, so drawing with an
    // alias produces exactly the same non-empty pixels as drawing with the mode it resolves to.
    // The resolved mode must also render differently from the other resolution target, so each
    // comparison distinguishes Bilinear from HighQualityBicubic.
    [Theory]
    [InlineData(InterpolationMode.Default, InterpolationMode.Bilinear, InterpolationMode.HighQualityBicubic)]
    [InlineData(InterpolationMode.Low, InterpolationMode.Bilinear, InterpolationMode.HighQualityBicubic)]
    [InlineData(InterpolationMode.High, InterpolationMode.HighQualityBicubic, InterpolationMode.Bilinear)]
    public void InterpolationMode_AliasUpscale_MatchesResolvedMode(
        InterpolationMode alias,
        InterpolationMode resolved,
        InterpolationMode otherMode)
    {
        using Bitmap aliasResult = DrawUpscaledQuadrants(alias);
        using Bitmap resolvedResult = DrawUpscaledQuadrants(resolved);
        using Bitmap otherResult = DrawUpscaledQuadrants(otherMode);

        VerifyBitmapNotEmpty(resolvedResult);
        Assert.Equal(0, CountDifferentPixels(resolvedResult, aliasResult));
        Assert.NotEqual(0, CountDifferentPixels(resolvedResult, otherResult));
    }

    // At the image edges bilinear sampling reaches outside the source. Without image attributes, and
    // with an explicit Clamp wrap mode, GDI+ samples a transparent border there, so every corner of the
    // upscaled result is partially transparent while the interior of each quadrant stays opaque.
    // Mirroring the edges with TileFlipXY through the same DrawImage overload makes the outside samples
    // repeat the edge pixels, so each corner becomes the opaque color of its quadrant.
    [Fact]
    public void InterpolationMode_BilinearUpscale_EdgeSamplingDependsOnWrapMode()
    {
        (int X, int Y, Color Expected)[] corners =
        [
            (0, 0, s_interpolationQuadrantColors[0]),
            (39, 0, s_interpolationQuadrantColors[1]),
            (0, 39, s_interpolationQuadrantColors[2]),
            (39, 39, s_interpolationQuadrantColors[3])
        ];

        using ImageAttributes clampAttributes = new();
        clampAttributes.SetWrapMode(WrapMode.Clamp);
        using Bitmap noAttributes = DrawUpscaledQuadrants(InterpolationMode.Bilinear);
        using Bitmap clamped = DrawUpscaledQuadrants(InterpolationMode.Bilinear, PixelOffsetMode.Half, clampAttributes);
        foreach (Bitmap transparentBorder in new[] { noAttributes, clamped })
        {
            foreach ((int x, int y, _) in corners)
            {
                Assert.InRange(transparentBorder.GetPixel(x, y).A, 1, 254);
            }

            Assert.Equal(255, transparentBorder.GetPixel(10, 10).A);
            Assert.Equal(255, transparentBorder.GetPixel(29, 29).A);
        }

        using ImageAttributes mirrorAttributes = new();
        mirrorAttributes.SetWrapMode(WrapMode.TileFlipXY);
        using Bitmap mirrored = DrawUpscaledQuadrants(InterpolationMode.Bilinear, PixelOffsetMode.Half, mirrorAttributes);
        foreach ((int x, int y, Color expected) in corners)
        {
            Color actual = mirrored.GetPixel(x, y);
            Assert.Equal(255, actual.A);
            Assert.InRange(actual.R, Math.Max(expected.R - 1, 0), Math.Min(expected.R + 1, 255));
            Assert.InRange(actual.G, Math.Max(expected.G - 1, 0), Math.Min(expected.G + 1, 255));
            Assert.InRange(actual.B, Math.Max(expected.B - 1, 0), Math.Min(expected.B + 1, 255));
        }
    }

    // PixelOffsetMode decides where pixel centers sit when an image is sampled. With a half-pixel
    // offset (Half and HighQuality) each 2x2 source pixel maps to an aligned 20x20 block. Without it
    // (Default, HighSpeed and None) nearest-neighbor sampling is shifted by half a source pixel, so
    // the red block ends at column 10 and column 15 already samples the green source pixel; the same
    // vertical shift makes row 15 sample the blue source pixel. Modes in the same group render
    // identical pixels.
    [Theory]
    [InlineData(PixelOffsetMode.Default, false)]
    [InlineData(PixelOffsetMode.HighSpeed, false)]
    [InlineData(PixelOffsetMode.None, false)]
    [InlineData(PixelOffsetMode.HighQuality, true)]
    [InlineData(PixelOffsetMode.Half, true)]
    public void PixelOffsetMode_NearestNeighborUpscale_PlacesSourcePixelCenters(PixelOffsetMode pixelOffsetMode, bool halfOffset)
    {
        using Bitmap result = DrawUpscaledQuadrants(InterpolationMode.NearestNeighbor, pixelOffsetMode);
        using Bitmap reference = DrawUpscaledQuadrants(
            InterpolationMode.NearestNeighbor,
            halfOffset ? PixelOffsetMode.Half : PixelOffsetMode.None);
        using Bitmap otherGroup = DrawUpscaledQuadrants(
            InterpolationMode.NearestNeighbor,
            halfOffset ? PixelOffsetMode.None : PixelOffsetMode.Half);

        Assert.Equal(0, CountDifferentPixels(reference, result));
        Assert.NotEqual(0, CountDifferentPixels(otherGroup, result));

        Assert.Equal(s_interpolationQuadrantColors[0].ToArgb(), result.GetPixel(5, 5).ToArgb());
        Assert.Equal(
            (halfOffset ? s_interpolationQuadrantColors[0] : s_interpolationQuadrantColors[1]).ToArgb(),
            result.GetPixel(15, 5).ToArgb());
        Assert.Equal(
            (halfOffset ? s_interpolationQuadrantColors[0] : s_interpolationQuadrantColors[2]).ToArgb(),
            result.GetPixel(5, 15).ToArgb());
    }

    private static int CountDifferentPixels(Bitmap expected, Bitmap actual)
    {
        int count = 0;
        for (int y = 0; y < expected.Height; y++)
        {
            for (int x = 0; x < expected.Width; x++)
            {
                if (expected.GetPixel(x, y).ToArgb() != actual.GetPixel(x, y).ToArgb())
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static Bitmap DrawUpscaledQuadrants(
        InterpolationMode mode,
        PixelOffsetMode pixelOffsetMode = PixelOffsetMode.Half,
        ImageAttributes? attributes = null)
    {
        using Bitmap source = new(2, 2);
        source.SetPixel(0, 0, s_interpolationQuadrantColors[0]);
        source.SetPixel(1, 0, s_interpolationQuadrantColors[1]);
        source.SetPixel(0, 1, s_interpolationQuadrantColors[2]);
        source.SetPixel(1, 1, s_interpolationQuadrantColors[3]);

        Bitmap result = new(40, 40);
        using Graphics graphics = Graphics.FromImage(result);
        graphics.InterpolationMode = mode;
        graphics.PixelOffsetMode = pixelOffsetMode;
        if (attributes is null)
        {
            graphics.DrawImage(source, new Rectangle(0, 0, 40, 40));
        }
        else
        {
            graphics.DrawImage(source, new Rectangle(0, 0, 40, 40), 0, 0, 2, 2, GraphicsUnit.Pixel, attributes);
        }

        return result;
    }
}
