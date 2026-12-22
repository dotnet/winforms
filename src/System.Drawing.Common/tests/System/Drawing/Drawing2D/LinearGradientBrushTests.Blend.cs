// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

/// <summary>
///  Tests how blends, interpolation colors and blend shapes change a linear gradient.
/// </summary>
public partial class LinearGradientBrushTests
{
    private const int StripWidth = 40;
    private const int ColorTolerance = 6;

    [Theory]
    [InlineData(new float[] { 0, 1, 0 }, new float[] { 0, 0.5f, 1 }, 20, 0)]
    [InlineData(new float[] { 0, 1, 0 }, new float[] { 0, 0.5f, 1 }, 4, 204)]
    [InlineData(new float[] { 0, 1, 0 }, new float[] { 0, 0.25f, 1 }, 10, 0)]
    [InlineData(new float[] { 0, 1, 0 }, new float[] { 0, 0.25f, 1 }, 24, 119)]
    [InlineData(new float[] { 1, 0 }, new float[] { 0, 1 }, 4, 26)]
    [InlineData(new float[] { 0.5f, 0.5f }, new float[] { 0, 1 }, 36, 128)]
    public void Blend_Render_FactorsAndPositionsControlSampledColor(float[] factors, float[] positions, int x, int expectedRed)
    {
        // A factor is the share of the end color at its position, so red falls as the factor rises.
        using LinearGradientBrush brush = CreateRedToBlueStrip();
        brush.Blend = new Blend { Factors = factors, Positions = positions };
        using Bitmap bitmap = RenderStrip(brush);

        AssertColorNear(bitmap.GetPixel(x, 2), expectedRed, 0, 255 - expectedRed);
    }

    [Theory]
    [InlineData(new float[] { 0, 0.6f, 0.4f, 1 })]
    [InlineData(new float[] { 0, 1.5f, 1 })]
    [InlineData(new float[] { 0, -0.5f, 1 })]
    [InlineData(new float[] { 0, 0.5f, 0.5f, 1 })]
    public void Blend_InterpolationColors_SetUnvalidatedInteriorPositions_GetReturnsExpected(float[] positions)
    {
        // Only the first and last positions are validated; interior order and range are stored as given.
        using LinearGradientBrush blendBrush = CreateRedToBlueStrip();
        blendBrush.Blend = new Blend { Factors = new float[positions.Length], Positions = positions };
        Assert.Equal(positions, blendBrush.Blend.Positions);

        using LinearGradientBrush colorBrush = CreateRedToBlueStrip();
        colorBrush.InterpolationColors = new ColorBlend
        {
            Colors = Enumerable.Repeat(Color.Red, positions.Length).ToArray(),
            Positions = positions
        };
        Assert.Equal(positions, colorBrush.InterpolationColors.Positions);
    }

    [Fact]
    public void Blend_SetInvalid_KeepsPreviousBlend()
    {
        // A rejected blend must not replace or partially change the blend that is already in use.
        using LinearGradientBrush brush = CreateRedToBlueStrip();
        brush.Blend = new Blend { Factors = [0, 1, 0], Positions = [0, 0.5f, 1] };

        AssertExtensions.Throws<ArgumentException>(null, () => brush.Blend = new Blend { Factors = [0, 1], Positions = [0.1f, 1] });

        Assert.Equal([0, 1, 0], brush.Blend.Factors);
        Assert.Equal([0, 0.5f, 1], brush.Blend.Positions);
        using Bitmap bitmap = RenderStrip(brush);
        AssertColorNear(bitmap.GetPixel(20, 2), 0, 0, 255);
    }

    [Fact]
    public void Blend_GetSet_CopiesArrays()
    {
        // The brush keeps its own copy of the arrays, and each get returns a new copy.
        using LinearGradientBrush brush = CreateRedToBlueStrip();
        Blend source = new() { Factors = [0, 1, 0], Positions = [0, 0.5f, 1] };
        brush.Blend = source;
        source.Factors[1] = 0.25f;
        source.Positions[1] = 0.75f;

        Blend first = brush.Blend;
        first.Factors[1] = 0.5f;
        first.Positions[1] = 0.25f;
        Blend second = brush.Blend;

        Assert.NotSame(first, second);
        Assert.Equal([0, 1, 0], second.Factors);
        Assert.Equal([0, 0.5f, 1], second.Positions);
    }

    [Fact]
    public void InterpolationColors_Render_ReplacesLinearColors()
    {
        // Three interpolation colors replace the two linear colors without changing the LinearColors property.
        using LinearGradientBrush brush = CreateRedToBlueStrip();
        brush.InterpolationColors = new ColorBlend
        {
            Colors = [Color.Red, Color.Lime, Color.Blue],
            Positions = [0, 0.5f, 1]
        };
        using Bitmap bitmap = RenderStrip(brush);

        Assert.Equal([Color.FromArgb(Color.Red.ToArgb()), Color.FromArgb(Color.Blue.ToArgb())], brush.LinearColors);
        AssertColorNear(bitmap.GetPixel(0, 2), 255, 0, 0);
        AssertColorNear(bitmap.GetPixel(4, 2), 204, 51, 0);
        AssertColorNear(bitmap.GetPixel(20, 2), 0, 255, 0);
        AssertColorNear(bitmap.GetPixel(36, 2), 0, 51, 204);
    }

    [Fact]
    public void InterpolationColors_Render_StopPositionMovesTransition()
    {
        // Repeating a color up to an interior stop keeps it solid until that position.
        using LinearGradientBrush brush = CreateRedToBlueStrip();
        brush.InterpolationColors = new ColorBlend
        {
            Colors = [Color.Lime, Color.Lime, Color.Yellow],
            Positions = [0, 0.75f, 1]
        };
        using Bitmap bitmap = RenderStrip(brush);

        AssertColorNear(bitmap.GetPixel(0, 2), 0, 255, 0);
        AssertColorNear(bitmap.GetPixel(28, 2), 0, 255, 0);
        AssertColorNear(bitmap.GetPixel(36, 2), 153, 255, 0);
    }

    [Fact]
    public void InterpolationColors_SetInvalid_KeepsPreviousBlend()
    {
        // Rejected interpolation colors must leave the existing blend visible through the Blend property.
        using LinearGradientBrush brush = CreateRedToBlueStrip();
        brush.Blend = new Blend { Factors = [0, 1, 0], Positions = [0, 0.5f, 1] };

        AssertExtensions.Throws<ArgumentException>(null, () => brush.InterpolationColors = new ColorBlend
        {
            Colors = [Color.Lime, Color.Yellow],
            Positions = [0, 0.9f]
        });

        Assert.Equal([0, 1, 0], brush.Blend.Factors);
        Assert.Equal([0, 0.5f, 1], brush.Blend.Positions);
        using Bitmap bitmap = RenderStrip(brush);
        AssertColorNear(bitmap.GetPixel(20, 2), 0, 0, 255);
    }

    [Fact]
    public void InterpolationColors_SetInvalidBlend_KeepsInterpolationColors()
    {
        // A rejected blend must not clear interpolation colors that GDI+ is still using.
        using LinearGradientBrush brush = CreateRedToBlueStrip();
        brush.InterpolationColors = new ColorBlend
        {
            Colors = [Color.Red, Color.Lime, Color.Blue],
            Positions = [0, 0.5f, 1]
        };

        AssertExtensions.Throws<ArgumentException>(null, () => brush.Blend = new Blend { Factors = [0, 1], Positions = [0.1f, 1] });

        Assert.Null(brush.Blend);
        Assert.Equal([0, 0.5f, 1], brush.InterpolationColors.Positions);
        using Bitmap bitmap = RenderStrip(brush);
        AssertColorNear(bitmap.GetPixel(20, 2), 0, 255, 0);
    }

    [Fact]
    public void InterpolationColors_GetSet_CopiesArrays()
    {
        // Changing the source or returned arrays must not change the colors stored by the brush.
        using LinearGradientBrush brush = CreateRedToBlueStrip();
        ColorBlend source = new() { Colors = [Color.Red, Color.Lime, Color.Blue], Positions = [0, 0.5f, 1] };
        brush.InterpolationColors = source;
        source.Colors[1] = Color.Yellow;
        source.Positions[1] = 0.75f;

        ColorBlend first = brush.InterpolationColors;
        first.Colors[1] = Color.Black;
        first.Positions[1] = 0.25f;
        ColorBlend second = brush.InterpolationColors;

        Assert.NotSame(first, second);
        Assert.Equal([Color.Red.ToArgb(), Color.Lime.ToArgb(), Color.Blue.ToArgb()], second.Colors.Select(c => c.ToArgb()));
        Assert.Equal([0, 0.5f, 1], second.Positions);
    }

    [Fact]
    public void InterpolationColors_SetSigmaBellShape_ReturnsBlendAndEmptyInterpolationColors()
    {
        // A bell shape replaces interpolation colors, so Blend must report the new shape instead of null.
        using LinearGradientBrush brush = CreateRedToBlueStrip();
        brush.InterpolationColors = new ColorBlend
        {
            Colors = [Color.Red, Color.Lime, Color.Blue],
            Positions = [0, 0.5f, 1]
        };

        brush.SetSigmaBellShape(0.5f);

        Blend blend = brush.Blend;
        Assert.NotNull(blend);
        AssertSigmaBell(blend, expectedPeakPosition: 0.5f, expectedPeakFactor: 1);
        brush.InterpolationColors.Colors.Should().ContainSingle().Which.IsEmpty.Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InterpolationColors_SetInvalidBlendShape_KeepsInterpolationColors(bool triangular)
    {
        // A rejected blend shape must leave the interpolation colors in use, so Blend still reports null.
        using LinearGradientBrush brush = CreateRedToBlueStrip();
        brush.InterpolationColors = new ColorBlend
        {
            Colors = [Color.Red, Color.Lime, Color.Blue],
            Positions = [0, 0.5f, 1]
        };

        AssertExtensions.Throws<ArgumentException>(null, () =>
        {
            if (triangular)
            {
                brush.SetBlendTriangularShape(1.1f);
            }
            else
            {
                brush.SetSigmaBellShape(1.1f);
            }
        });

        Assert.Null(brush.Blend);
        Assert.Equal([0, 0.5f, 1], brush.InterpolationColors.Positions);
        using Bitmap bitmap = RenderStrip(brush);
        AssertColorNear(bitmap.GetPixel(20, 2), 0, 255, 0);
    }

    [Theory]
    [InlineData(0.25f, 1f, 10, 0)]
    [InlineData(0.25f, 0.5f, 10, 128)]
    [InlineData(0.5f, 1f, 20, 0)]
    [InlineData(1f, 1f, 4, 230)]
    public void SetBlendTriangularShape_Render_PeakAtFocusScaledByScale(float focus, float scale, int x, int expectedRed)
    {
        // The end color peaks at the focus, and the scale limits how much of it is used there.
        using LinearGradientBrush brush = CreateRedToBlueStrip();
        brush.SetBlendTriangularShape(focus, scale);
        using Bitmap bitmap = RenderStrip(brush);

        AssertColorNear(bitmap.GetPixel(x, 2), expectedRed, 0, 255 - expectedRed);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    [InlineData(1f)]
    public void SetSigmaBellShape_Scale_PeakFactorMatchesScale(float scale)
    {
        // The scale is the largest factor in the bell, and a zero scale keeps the start color everywhere.
        using LinearGradientBrush brush = CreateRedToBlueStrip();
        brush.SetSigmaBellShape(0.5f, scale);

        Blend blend = brush.Blend;
        if (scale == 0)
        {
            Assert.All(blend.Factors, factor => Assert.Equal(0, factor));
        }
        else
        {
            AssertSigmaBell(blend, expectedPeakPosition: 0.5f, expectedPeakFactor: scale);
        }
    }

    [Theory]
    [InlineData(0.25f, 0.5f, 10, 128)]
    [InlineData(0.25f, 0.5f, 36, 248)]
    [InlineData(0.75f, 1f, 30, 0)]
    [InlineData(0.75f, 1f, 4, 241)]
    public void SetSigmaBellShape_Render_PeakAtFocusScaledByScale(float focus, float scale, int x, int expectedRed)
    {
        // An off-center bell peaks at its focus, is limited by its scale, and fades to the start color away from it.
        using LinearGradientBrush brush = CreateRedToBlueStrip();
        brush.SetSigmaBellShape(focus, scale);
        using Bitmap bitmap = RenderStrip(brush);

        AssertColorNear(bitmap.GetPixel(x, 2), expectedRed, 0, 255 - expectedRed);
    }

    [Fact]
    public void SetSigmaBellShape_Render_IsSymmetricAndSofterThanTriangle()
    {
        // A centered bell is symmetric like a triangle but changes more slowly near the edges.
        using LinearGradientBrush bellBrush = CreateRedToBlueStrip();
        bellBrush.SetSigmaBellShape(0.5f);
        using LinearGradientBrush triangleBrush = CreateRedToBlueStrip();
        triangleBrush.SetBlendTriangularShape(0.5f);
        using Bitmap bell = RenderStrip(bellBrush);
        using Bitmap triangle = RenderStrip(triangleBrush);

        AssertColorNear(bell.GetPixel(0, 2), 255, 0, 0);
        AssertColorNear(bell.GetPixel(20, 2), 0, 0, 255);
        Assert.InRange(Math.Abs(bell.GetPixel(8, 2).R - bell.GetPixel(32, 2).R), 0, 2);
        Assert.InRange(bell.GetPixel(4, 2).R - triangle.GetPixel(4, 2).R, 15, 40);
    }

    [Fact]
    public void Clone_WithBlend_IsIndependent()
    {
        // A clone keeps the blend that existed when it was made, even after the original changes.
        using LinearGradientBrush brush = CreateRedToBlueStrip();
        brush.Blend = new Blend { Factors = [0, 1, 0], Positions = [0, 0.25f, 1] };
        using LinearGradientBrush clone = Assert.IsType<LinearGradientBrush>(brush.Clone());

        brush.Blend = new Blend { Factors = [1, 0], Positions = [0, 1] };

        Assert.Equal([0, 1, 0], clone.Blend.Factors);
        Assert.Equal([0, 0.25f, 1], clone.Blend.Positions);
        Assert.Equal([1, 0], brush.Blend.Factors);
        using Bitmap cloneBitmap = RenderStrip(clone);
        using Bitmap brushBitmap = RenderStrip(brush);
        AssertColorNear(cloneBitmap.GetPixel(10, 2), 0, 0, 255);
        AssertColorNear(brushBitmap.GetPixel(0, 2), 0, 0, 255);
    }

    [Fact]
    public void Clone_WithInterpolationColors_IsIndependent()
    {
        // A clone keeps interpolation colors, and reading its Blend is safe because it has no factor blend.
        using LinearGradientBrush brush = CreateRedToBlueStrip();
        brush.InterpolationColors = new ColorBlend
        {
            Colors = [Color.Red, Color.Lime, Color.Blue],
            Positions = [0, 0.5f, 1]
        };
        using LinearGradientBrush clone = Assert.IsType<LinearGradientBrush>(brush.Clone());

        brush.InterpolationColors = new ColorBlend { Colors = [Color.Black, Color.White], Positions = [0, 1] };

        Assert.Null(clone.Blend);
        Assert.Equal(
            [Color.Red.ToArgb(), Color.Lime.ToArgb(), Color.Blue.ToArgb()],
            clone.InterpolationColors.Colors.Select(c => c.ToArgb()));
        Assert.Equal([0, 0.5f, 1], clone.InterpolationColors.Positions);
        Assert.Equal([Color.Black.ToArgb(), Color.White.ToArgb()], brush.InterpolationColors.Colors.Select(c => c.ToArgb()));
        using Bitmap bitmap = RenderStrip(clone);
        AssertColorNear(bitmap.GetPixel(20, 2), 0, 255, 0);
    }

    [Fact]
    public void PenBrush_WithInterpolationColors_ReturnsBrushWithSafeBlend()
    {
        // The brush returned by a pen copies the interpolation colors, so reading Blend must not reach GDI+.
        using LinearGradientBrush brush = CreateRedToBlueStrip();
        brush.InterpolationColors = new ColorBlend
        {
            Colors = [Color.Red, Color.Lime, Color.Blue],
            Positions = [0, 0.5f, 1]
        };
        using Pen pen = new(brush);
        using LinearGradientBrush penBrush = Assert.IsType<LinearGradientBrush>(pen.Brush);

        Assert.Null(penBrush.Blend);
        Assert.Equal(
            [Color.Red.ToArgb(), Color.Lime.ToArgb(), Color.Blue.ToArgb()],
            penBrush.InterpolationColors.Colors.Select(c => c.ToArgb()));
        Assert.Equal([0, 0.5f, 1], penBrush.InterpolationColors.Positions);
    }

    [Fact]
    public void PenBrush_WithBlend_ReturnsBrushWithBlend()
    {
        // The brush returned by a pen with a factor blend still reports that blend.
        using LinearGradientBrush brush = CreateRedToBlueStrip();
        brush.Blend = new Blend { Factors = [0, 1, 0], Positions = [0, 0.25f, 1] };
        using Pen pen = new(brush);
        using LinearGradientBrush penBrush = Assert.IsType<LinearGradientBrush>(pen.Brush);

        Assert.Equal([0, 1, 0], penBrush.Blend.Factors);
        Assert.Equal([0, 0.25f, 1], penBrush.Blend.Positions);
    }

    private static LinearGradientBrush CreateRedToBlueStrip() =>
        new(new Rectangle(0, 0, StripWidth, 4), Color.Red, Color.Blue, LinearGradientMode.Horizontal);

    private static Bitmap RenderStrip(LinearGradientBrush brush)
    {
        Bitmap bitmap = new(StripWidth, 4);
        try
        {
            using Graphics graphics = Graphics.FromImage(bitmap);
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.FillRectangle(brush, 0, 0, bitmap.Width, bitmap.Height);

            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private static void AssertColorNear(Color actual, int red, int green, int blue)
    {
        Assert.Equal(255, actual.A);
        Assert.InRange(actual.R, red - ColorTolerance, red + ColorTolerance);
        Assert.InRange(actual.G, green - ColorTolerance, green + ColorTolerance);
        Assert.InRange(actual.B, blue - ColorTolerance, blue + ColorTolerance);
    }

    private static void AssertSigmaBell(Blend blend, float expectedPeakPosition, float expectedPeakFactor)
    {
        Assert.True(blend.Factors.Length > 3);
        Assert.Equal(blend.Factors.Length, blend.Positions.Length);
        Assert.Equal(0, blend.Positions[0]);
        Assert.Equal(1, blend.Positions[^1]);
        for (int i = 1; i < blend.Positions.Length; i++)
        {
            Assert.True(blend.Positions[i] >= blend.Positions[i - 1]);
        }

        int peak = Array.IndexOf(blend.Factors, blend.Factors.Max());
        Assert.Equal(expectedPeakFactor, blend.Factors[peak], 0.001f);
        Assert.Equal(expectedPeakPosition, blend.Positions[peak], 0.01f);
    }
}
