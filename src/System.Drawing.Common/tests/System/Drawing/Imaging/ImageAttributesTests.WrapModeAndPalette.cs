// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;

namespace System.Drawing.Imaging.Tests;

public partial class ImageAttributesTests
{
    private static readonly Color s_wrapTopLeft = Color.FromArgb(255, 255, 0, 0);
    private static readonly Color s_wrapTopRight = Color.FromArgb(255, 0, 255, 0);
    private static readonly Color s_wrapBottomLeft = Color.FromArgb(255, 0, 0, 255);
    private static readonly Color s_wrapBottomRight = Color.FromArgb(255, 255, 255, 0);
    private static readonly Color s_wrapBackground = Color.FromArgb(255, 128, 128, 128);
    private static readonly Color s_wrapBorder = Color.FromArgb(255, 255, 0, 255);

    // Expected 4x4 renderings of the 2x2 source image sampled over a 4x4 source rectangle.
    // Each letter is one source pixel: R(top-left), G(top-right), B(bottom-left), Y(bottom-right),
    // '.' is the untouched destination background and 'M' is the clamp border color.
    public static TheoryData<WrapMode, string[]> SetWrapMode_RendersExpectedSamples_TestData() => new()
    {
        { WrapMode.Tile, ["RGRG", "BYBY", "RGRG", "BYBY"] },
        { WrapMode.TileFlipX, ["RGGR", "BYYB", "RGGR", "BYYB"] },
        { WrapMode.TileFlipY, ["RGRG", "BYBY", "BYBY", "RGRG"] },
        { WrapMode.TileFlipXY, ["RGGR", "BYYB", "BYYB", "RGGR"] },
        { WrapMode.Clamp, ["RG..", "BY..", "....", "...."] },
    };

    [Theory]
    [MemberData(nameof(SetWrapMode_RendersExpectedSamples_TestData))]
    public void SetWrapMode_Mode_RendersExpectedSamples(WrapMode mode, string[] expected)
    {
        // Sampling outside a 2x2 image either tiles it, mirrors it on the flipped axes,
        // or (for Clamp with the default transparent border) leaves the destination untouched.
        using ImageAttributes imageAttr = new();
        imageAttr.SetWrapMode(mode);

        AssertWrapRendering(expected, imageAttr);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SetWrapMode_ClampWithColor_RendersBorderColorOutsideImage(bool clamp)
    {
        // Clamp fills every sample outside the image with the border color; the clamp flag does not change that.
        using ImageAttributes imageAttr = new();
        imageAttr.SetWrapMode(WrapMode.Clamp, s_wrapBorder, clamp);

        AssertWrapRendering(["RGMM", "BYMM", "MMMM", "MMMM"], imageAttr);
    }

    [Fact]
    public void SetWrapMode_ClampWithColor_TwoArgumentOverloadMatchesThreeArgumentOverload()
    {
        // The two-argument overload is the three-argument overload with clamp turned off.
        using ImageAttributes imageAttr = new();
        imageAttr.SetWrapMode(WrapMode.Clamp, s_wrapBorder);

        AssertWrapRendering(["RGMM", "BYMM", "MMMM", "MMMM"], imageAttr);
    }

    [Theory]
    [InlineData(WrapMode.Tile)]
    [InlineData(WrapMode.TileFlipXY)]
    public void SetWrapMode_TileWithColor_IgnoresBorderColor(WrapMode mode)
    {
        // Tiling modes never sample outside the image, so the border color is never visible.
        using ImageAttributes withColor = new();
        withColor.SetWrapMode(mode, s_wrapBorder, clamp: true);
        using ImageAttributes withoutColor = new();
        withoutColor.SetWrapMode(mode);

        Assert.Equal(RenderWrap(withoutColor), RenderWrap(withColor));
        Assert.DoesNotContain(s_wrapBorder, RenderWrap(withColor));
    }

    [Fact]
    public void SetWrapMode_CalledAgain_LastModeWins()
    {
        // A later call replaces both the previous wrap mode and the previous border color.
        using ImageAttributes imageAttr = new();
        imageAttr.SetWrapMode(WrapMode.Clamp, s_wrapBorder);
        imageAttr.SetWrapMode(WrapMode.Tile);
        AssertWrapRendering(["RGRG", "BYBY", "RGRG", "BYBY"], imageAttr);

        imageAttr.SetWrapMode(WrapMode.Clamp, s_wrapBorder);
        AssertWrapRendering(["RGMM", "BYMM", "MMMM", "MMMM"], imageAttr);

        // The mode-only overload resets the border color to transparent instead of keeping the previous one.
        imageAttr.SetWrapMode(WrapMode.Clamp);
        AssertWrapRendering(["RG..", "BY..", "....", "...."], imageAttr);
    }

    [Fact]
    public void SetWrapMode_Clone_PreservesWrapModeAndBorderColor()
    {
        // A clone keeps the wrap configuration, and changing the original afterward does not affect the clone.
        using ImageAttributes imageAttr = new();
        imageAttr.SetWrapMode(WrapMode.Clamp, s_wrapBorder);

        using ImageAttributes clone = Assert.IsAssignableFrom<ImageAttributes>(imageAttr.Clone());
        imageAttr.SetWrapMode(WrapMode.TileFlipX);

        AssertWrapRendering(["RGMM", "BYMM", "MMMM", "MMMM"], clone);
        AssertWrapRendering(["RGGR", "BYYB", "RGGR", "BYYB"], imageAttr);
    }

    [Fact]
    public void SetWrapMode_NegativeSourceOrigin_TilesBeforeImage()
    {
        // Samples left of and above the image origin wrap around to the opposite edge.
        using ImageAttributes imageAttr = new();
        imageAttr.SetWrapMode(WrapMode.Tile);

        AssertWrapRendering(["YBYB", "GRGR", "YBYB", "GRGR"], imageAttr, sourceX: -1, sourceY: -1);
    }

    [Theory]
    [InlineData((WrapMode)(-1))]
    [InlineData((WrapMode)5)]
    public void SetWrapMode_UndefinedMode_IsAcceptedAndDrawingSucceeds(WrapMode mode)
    {
        // Neither the managed wrapper nor GDI+ validates the wrap mode value, so undefined values are accepted
        // by every overload and drawing with them still completes.
        using ImageAttributes imageAttr = new();
        imageAttr.SetWrapMode(mode);
        imageAttr.SetWrapMode(mode, s_wrapBorder);
        imageAttr.SetWrapMode(mode, s_wrapBorder, clamp: true);

        Assert.Equal(16, RenderWrap(imageAttr).Length);
    }

    [Fact]
    public void GetAdjustedPalette_NoAdjustments_LeavesPaletteUnchanged()
    {
        // Without any color adjustment the palette entries, flags and count stay as they were.
        using Bitmap bitmap = new(2, 2, PixelFormat.Format4bppIndexed);
        ColorPalette palette = bitmap.Palette;
        int[] original = ToArgbArray(palette);
        int flags = palette.Flags;

        using ImageAttributes imageAttr = new();
        imageAttr.GetAdjustedPalette(palette, ColorAdjustType.Bitmap);

        Assert.Equal(original, ToArgbArray(palette));
        Assert.Equal(flags, palette.Flags);
    }

    [Theory]
    [InlineData(PixelFormat.Format1bppIndexed)]
    [InlineData(PixelFormat.Format4bppIndexed)]
    [InlineData(PixelFormat.Format8bppIndexed)]
    public void GetAdjustedPalette_ColorMatrix_UpdatesEntriesAndKeepsFlagsAndCount(PixelFormat format)
    {
        // A color matrix that halves alpha and removes red is written back to every palette entry,
        // including unused transparent entries, while the palette keeps its flags and number of entries.
        using Bitmap bitmap = new(2, 2, format);
        ColorPalette palette = bitmap.Palette;
        Color[] original = (Color[])palette.Entries.Clone();
        int flags = palette.Flags;

        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrix(new ColorMatrix(
        [
            [0, 0, 0, 0, 0],
            [0, 1, 0, 0, 0],
            [0, 0, 1, 0, 0],
            [0, 0, 0, 0.5f, 0],
            [0, 0, 0, 0, 1],
        ]));

        imageAttr.GetAdjustedPalette(palette, ColorAdjustType.Bitmap);

        Assert.Equal(flags, palette.Flags);
        Assert.Equal(original.Length, palette.Entries.Length);
        for (int i = 0; i < original.Length; i++)
        {
            Assert.True(original[i].A is 0 or 255);
            int expectedAlpha = original[i].A == 255 ? 128 : 0;
            Assert.Equal(Color.FromArgb(expectedAlpha, 0, original[i].G, original[i].B), palette.Entries[i]);
        }
    }

    [Fact]
    public void GetAdjustedPalette_CustomPalette_KeepsFlagsAndCount()
    {
        // A small custom palette is adjusted without growing, shrinking or changing its flags.
        ColorPalette palette = new(Color.FromArgb(255, 10, 20, 30), Color.FromArgb(255, 40, 50, 60), Color.FromArgb(100, 70, 80, 90));
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrix(new ColorMatrix(
        [
            [1, 0, 0, 0, 0],
            [0, 1, 0, 0, 0],
            [0, 0, 1, 0, 0],
            [0, 0, 0, 1, 0],
            [0, 0, 1, 0, 1],
        ]));

        imageAttr.GetAdjustedPalette(palette, ColorAdjustType.Brush);

        Assert.Equal(0, palette.Flags);
        Assert.Equal(
            new[] { Color.FromArgb(255, 10, 20, 255), Color.FromArgb(255, 40, 50, 255), Color.FromArgb(100, 70, 80, 255) },
            palette.Entries);
    }

    [Fact]
    public void GetAdjustedPalette_CategorySettings_FollowCategoryFallback()
    {
        // Settings made for the default category apply to every category that has no settings of its own,
        // a category-specific setting only applies to that category, and NoOp disables adjustment for its category.
        ColorMatrix removeRed = new() { Matrix00 = 0 };

        using ImageAttributes defaultOnly = new();
        defaultOnly.SetColorMatrix(removeRed);
        Assert.Equal(0, AdjustedEntry(defaultOnly, ColorAdjustType.Bitmap, 1).R);
        Assert.Equal(0, AdjustedEntry(defaultOnly, ColorAdjustType.Brush, 1).R);
        Assert.Equal(0, AdjustedEntry(defaultOnly, ColorAdjustType.Pen, 1).R);
        Assert.Equal(0, AdjustedEntry(defaultOnly, ColorAdjustType.Text, 1).R);

        using ImageAttributes bitmapOnly = new();
        bitmapOnly.SetColorMatrix(removeRed, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
        Assert.Equal(0, AdjustedEntry(bitmapOnly, ColorAdjustType.Bitmap, 1).R);
        Assert.Equal(128, AdjustedEntry(bitmapOnly, ColorAdjustType.Brush, 1).R);

        using ImageAttributes noOp = new();
        noOp.SetColorMatrix(removeRed);
        noOp.SetNoOp(ColorAdjustType.Bitmap);
        Assert.Equal(128, AdjustedEntry(noOp, ColorAdjustType.Bitmap, 1).R);
        Assert.Equal(0, AdjustedEntry(noOp, ColorAdjustType.Pen, 1).R);

        // Clearing NoOp does not restore the fallback: the bitmap category keeps its own, now empty, settings.
        noOp.ClearNoOp(ColorAdjustType.Bitmap);
        Assert.Equal(128, AdjustedEntry(noOp, ColorAdjustType.Bitmap, 1).R);
        Assert.Equal(0, AdjustedEntry(noOp, ColorAdjustType.Pen, 1).R);

        noOp.ClearColorMatrix();
        Assert.Equal(128, AdjustedEntry(noOp, ColorAdjustType.Pen, 1).R);
    }

    [Fact]
    public void GetAdjustedPalette_ColorKeyRemapThresholdAndGamma_ReflectCurrentSettings()
    {
        // Each non-matrix adjustment is visible in the adjusted palette:
        // the 4bpp palette starts with black, dark red (128, 0, 0), dark green and olive.
        using ImageAttributes colorKey = new();
        colorKey.SetColorKey(Color.Black, Color.Black);
        Assert.Equal(new[] { 0x00000000, unchecked((int)0xFF800000) }, AdjustedEntries(colorKey, 2));

        using ImageAttributes remap = new();
        remap.SetRemapTable([new ColorMap { OldColor = Color.FromArgb(128, 0, 0), NewColor = Color.FromArgb(1, 2, 3) }]);
        Assert.Equal(new[] { unchecked((int)0xFF000000), unchecked((int)0xFF010203), unchecked((int)0xFF008000) }, AdjustedEntries(remap, 3));

        using ImageAttributes threshold = new();
        threshold.SetThreshold(0.5f);
        Assert.Equal(new[] { unchecked((int)0xFF000000), unchecked((int)0xFFFF0000), unchecked((int)0xFF00FF00), unchecked((int)0xFFFFFF00) }, AdjustedEntries(threshold, 4));

        using ImageAttributes gamma = new();
        gamma.SetGamma(2.0f);
        Assert.Equal(new[] { unchecked((int)0xFF000000), unchecked((int)0xFF400000), unchecked((int)0xFF004000), unchecked((int)0xFF404000) }, AdjustedEntries(gamma, 4));
    }

    [Fact]
    public void GetAdjustedPalette_CalledTwice_AppliesAdjustmentToCurrentEntries()
    {
        // Each call adjusts the palette's current entries, so applying an additive matrix twice accumulates.
        ColorPalette palette = new(Color.FromArgb(255, 0, 0, 0));
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrix(new ColorMatrix(
        [
            [1, 0, 0, 0, 0],
            [0, 1, 0, 0, 0],
            [0, 0, 1, 0, 0],
            [0, 0, 0, 1, 0],
            [0.25f, 0, 0, 0, 1],
        ]));

        imageAttr.GetAdjustedPalette(palette, ColorAdjustType.Bitmap);
        byte first = palette.Entries[0].R;
        imageAttr.GetAdjustedPalette(palette, ColorAdjustType.Bitmap);

        Assert.InRange(first, 63, 64);
        Assert.InRange(palette.Entries[0].R, 127, 128);
    }

    [Fact]
    public void GetAdjustedPalette_SharedEntriesArray_IsNotModified()
    {
        // The adjusted colors replace the palette's entries array, so a previously captured array and
        // another palette created from the same array keep their original colors.
        Color[] colors = [Color.FromArgb(255, 128, 0, 0)];
        ColorPalette palette = new(colors);
        ColorPalette sharingPalette = new(colors);
        Color[] captured = palette.Entries;
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrix(new ColorMatrix { Matrix00 = 0 });

        imageAttr.GetAdjustedPalette(palette, ColorAdjustType.Bitmap);

        Assert.Equal(Color.FromArgb(255, 0, 0, 0), palette.Entries[0]);
        Assert.NotSame(captured, palette.Entries);
        Assert.Equal(Color.FromArgb(255, 128, 0, 0), captured[0]);
        Assert.Equal(Color.FromArgb(255, 128, 0, 0), sharingPalette.Entries[0]);
    }

    [Fact]
    public void GetAdjustedPalette_DefaultType_ThrowsArgumentException()
    {
        // The default category is not a valid target for palette adjustment; the palette stays unchanged.
        using Bitmap bitmap = new(2, 2, PixelFormat.Format4bppIndexed);
        ColorPalette palette = bitmap.Palette;
        int[] original = ToArgbArray(palette);
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrix(new ColorMatrix { Matrix00 = 0 });

        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.GetAdjustedPalette(palette, ColorAdjustType.Default));
        Assert.Equal(original, ToArgbArray(palette));
    }

    private static Color AdjustedEntry(ImageAttributes imageAttr, ColorAdjustType type, int index)
    {
        using Bitmap bitmap = new(2, 2, PixelFormat.Format4bppIndexed);
        ColorPalette palette = bitmap.Palette;
        imageAttr.GetAdjustedPalette(palette, type);
        return palette.Entries[index];
    }

    private static int[] AdjustedEntries(ImageAttributes imageAttr, int count)
    {
        using Bitmap bitmap = new(2, 2, PixelFormat.Format4bppIndexed);
        ColorPalette palette = bitmap.Palette;
        Assert.Equal(16, palette.Entries.Length);
        imageAttr.GetAdjustedPalette(palette, ColorAdjustType.Bitmap);
        Assert.Equal(16, palette.Entries.Length);
        return ToArgbArray(palette)[..count];
    }

    private static int[] ToArgbArray(ColorPalette palette) => Array.ConvertAll(palette.Entries, c => c.ToArgb());

    private static void AssertWrapRendering(string[] expected, ImageAttributes imageAttr, int sourceX = 0, int sourceY = 0)
    {
        Color[] actual = RenderWrap(imageAttr, sourceX, sourceY);
        Color[] expectedColors = new Color[16];
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 4; x++)
            {
                expectedColors[y * 4 + x] = expected[y][x] switch
                {
                    'R' => s_wrapTopLeft,
                    'G' => s_wrapTopRight,
                    'B' => s_wrapBottomLeft,
                    'Y' => s_wrapBottomRight,
                    'M' => s_wrapBorder,
                    _ => s_wrapBackground,
                };
            }
        }

        Assert.Equal(expectedColors, actual);
    }

    private static Color[] RenderWrap(ImageAttributes imageAttr, int sourceX = 0, int sourceY = 0)
    {
        using Bitmap source = new(2, 2, PixelFormat.Format32bppArgb);
        source.SetPixel(0, 0, s_wrapTopLeft);
        source.SetPixel(1, 0, s_wrapTopRight);
        source.SetPixel(0, 1, s_wrapBottomLeft);
        source.SetPixel(1, 1, s_wrapBottomRight);

        using Bitmap destination = new(4, 4, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(destination))
        {
            graphics.Clear(s_wrapBackground);
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.DrawImage(source, new Rectangle(0, 0, 4, 4), sourceX, sourceY, 4, 4, GraphicsUnit.Pixel, imageAttr);
        }

        Color[] pixels = new Color[16];
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 4; x++)
            {
                pixels[y * 4 + x] = Color.FromArgb(destination.GetPixel(x, y).ToArgb());
            }
        }

        return pixels;
    }
}
