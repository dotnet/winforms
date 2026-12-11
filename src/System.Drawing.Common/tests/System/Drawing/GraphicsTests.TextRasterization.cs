// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace System.Drawing.Tests;

public partial class GraphicsTests
{
    private const int TextRasterizationWidth = 80;
    private const int TextRasterizationHeight = 32;
    private static readonly int s_opaqueWhite = Color.White.ToArgb();
    private static readonly int s_opaqueBlack = Color.Black.ToArgb();

    // The hint and the contrast are separate settings: changing either one never alters the other.
    [Fact]
    public void TextRenderingHint_TextContrast_SetIndependently()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);

        foreach (TextRenderingHint hint in Enum.GetValues<TextRenderingHint>())
        {
            foreach (int contrast in (ReadOnlySpan<int>)[0, 12])
            {
                graphics.TextContrast = contrast;
                graphics.TextRenderingHint = hint;
                graphics.TextContrast.Should().Be(contrast);

                graphics.TextContrast = 12 - contrast;
                graphics.TextRenderingHint.Should().Be(hint);
                graphics.TextContrast.Should().Be(12 - contrast);
            }
        }
    }

    // Save captures both text rasterization settings; nested restores bring back each saved pair in turn.
    [Fact]
    public void TextRenderingHint_TextContrast_SaveRestore_RestoresNestedStates()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);

        graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
        graphics.TextContrast = 2;
        GraphicsState outer = graphics.Save();

        graphics.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
        graphics.TextContrast = 10;
        GraphicsState inner = graphics.Save();

        graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        graphics.TextContrast = 0;

        graphics.Restore(inner);
        graphics.TextRenderingHint.Should().Be(TextRenderingHint.SingleBitPerPixelGridFit);
        graphics.TextContrast.Should().Be(10);

        graphics.Restore(outer);
        graphics.TextRenderingHint.Should().Be(TextRenderingHint.AntiAlias);
        graphics.TextContrast.Should().Be(2);
    }

    // Single-bit-per-pixel hints rasterize glyphs without any smoothing: black text over an opaque
    // white background leaves only pure black and pure white pixels.
    [Theory]
    [InlineData(TextRenderingHint.SingleBitPerPixel)]
    [InlineData(TextRenderingHint.SingleBitPerPixelGridFit)]
    public void TextRenderingHint_SingleBitPerPixel_RendersOnlyForegroundAndBackground(TextRenderingHint hint)
    {
        int[] pixels = RenderTextRasterizationSample(hint, textContrast: 4);

        pixels.Should().OnlyContain(argb => argb == s_opaqueWhite || argb == s_opaqueBlack);
        pixels.Should().Contain(s_opaqueBlack);
    }

    // Grayscale anti-aliasing blends glyph edges into the background: every pixel stays opaque and
    // neutral (equal red, green and blue), and some edge pixels are intermediate grays.
    [Theory]
    [InlineData(TextRenderingHint.AntiAlias)]
    [InlineData(TextRenderingHint.AntiAliasGridFit)]
    public void TextRenderingHint_AntiAlias_RendersNeutralIntermediateGrays(TextRenderingHint hint)
    {
        int[] pixels = RenderTextRasterizationSample(hint, textContrast: 4);

        pixels.Should().OnlyContain(argb => IsOpaqueNeutral(Color.FromArgb(argb)));
        pixels.Should().Contain(argb => Color.FromArgb(argb).R > 0 && Color.FromArgb(argb).R < 255);
    }

    // ClearType smooths glyph edges per color channel when drawn with source-over composition onto an
    // opaque background, so some opaque pixels have unequal red, green and blue components. Only the
    // presence of such pixels is checked, not the subpixel order or exact colors.
    [Fact]
    public void TextRenderingHint_ClearTypeGridFit_RendersChromaticEdgePixels()
    {
        int[] pixels = RenderTextRasterizationSample(TextRenderingHint.ClearTypeGridFit, textContrast: 4);

        pixels.Should().OnlyContain(argb => Color.FromArgb(argb).A == 255);
        pixels.Should().Contain(argb => !IsOpaqueNeutral(Color.FromArgb(argb)));
    }

    // Contrast only adjusts how partially covered pixels are blended, so it changes grayscale
    // anti-aliased output but has no effect on unsmoothed single-bit-per-pixel output.
    [Theory]
    [InlineData(TextRenderingHint.SingleBitPerPixel, false)]
    [InlineData(TextRenderingHint.SingleBitPerPixelGridFit, false)]
    [InlineData(TextRenderingHint.AntiAlias, true)]
    public void TextContrast_MinimumAndMaximum_AffectSmoothedTextOnly(TextRenderingHint hint, bool expectDifference)
    {
        int[] minimumContrast = RenderTextRasterizationSample(hint, textContrast: 0);
        int[] maximumContrast = RenderTextRasterizationSample(hint, textContrast: 12);

        if (expectDifference)
        {
            minimumContrast.Should().Contain(argb => argb != s_opaqueWhite);
            maximumContrast.Should().Contain(argb => argb != s_opaqueWhite);
            maximumContrast.Should().NotEqual(minimumContrast);
        }
        else
        {
            minimumContrast.Should().OnlyContain(argb => argb == s_opaqueWhite || argb == s_opaqueBlack);
            minimumContrast.Should().Contain(s_opaqueBlack);
            maximumContrast.Should().Equal(minimumContrast);
        }
    }

    private static bool IsOpaqueNeutral(Color color) => color.A == 255 && color.R == color.G && color.G == color.B;

    // Draws black text in a fixed pixel-unit font onto an opaque white offscreen bitmap using the default
    // source-over composition, then returns the ARGB value of every pixel.
    private static int[] RenderTextRasterizationSample(TextRenderingHint hint, int textContrast)
    {
        using Bitmap bitmap = new(TextRasterizationWidth, TextRasterizationHeight, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.White);
            graphics.TextRenderingHint = hint;
            graphics.TextContrast = textContrast;
            using Font font = new("Arial", 20, GraphicsUnit.Pixel);
            graphics.DrawString("Wg@", font, Brushes.Black, 2, 2);
        }

        int[] pixels = new int[TextRasterizationWidth * TextRasterizationHeight];
        for (int y = 0; y < TextRasterizationHeight; y++)
        {
            for (int x = 0; x < TextRasterizationWidth; x++)
            {
                pixels[(y * TextRasterizationWidth) + x] = bitmap.GetPixel(x, y).ToArgb();
            }
        }

        return pixels;
    }
}
