// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

/// <summary>
///  Tests the geometry and colors produced by linear gradient construction.
/// </summary>
public partial class LinearGradientBrushTests
{
    private const float ObliqueAngle = 45.875f;

    [Fact]
    public void Ctor_Point_Render_ReversedEndpoints()
    {
        // The first point is on the right, so the first color must render there too.
        using LinearGradientBrush brush = new(new Point(34, 10), new Point(2, 10), Color.Red, Color.Blue);
        using Bitmap bitmap = RenderGradient(brush);

        AssertGradientEndpoints(bitmap, new Point(32, 10), new Point(4, 10));
    }

    [Fact]
    public void Ctor_PointF_Render_FractionalEndpoints()
    {
        // Fractional points define a vertical gradient whose first color is at the top.
        using LinearGradientBrush brush = new(new PointF(10.25f, 2.25f), new PointF(10.25f, 34.25f), Color.Red, Color.Blue);
        using Bitmap bitmap = RenderGradient(brush);

        Assert.Equal(new RectangleF(-5.75f, 2.25f, 32, 32), brush.Rectangle);
        AssertGradientEndpoints(bitmap, new Point(10, 4), new Point(10, 32));
    }

    [Theory]
    [InlineData(LinearGradientMode.Horizontal, 4, 18, 32, 18)]
    [InlineData(LinearGradientMode.Vertical, 18, 4, 18, 32)]
    [InlineData(LinearGradientMode.ForwardDiagonal, 4, 4, 32, 32)]
    [InlineData(LinearGradientMode.BackwardDiagonal, 32, 4, 4, 32)]
    public void Ctor_Rectangle_Mode_Render(LinearGradientMode mode, int startX, int startY, int endX, int endY)
    {
        // Each mode orders the endpoint colors along its documented axis.
        using LinearGradientBrush brush = new(new Rectangle(2, 2, 32, 32), Color.Red, Color.Blue, mode);
        using Bitmap bitmap = RenderGradient(brush);

        AssertModeGradient(bitmap, mode, new Point(startX, startY), new Point(endX, endY));
    }

    [Theory]
    [InlineData(LinearGradientMode.Horizontal, 4, 18, 32, 18)]
    [InlineData(LinearGradientMode.Vertical, 18, 4, 18, 32)]
    [InlineData(LinearGradientMode.ForwardDiagonal, 4, 4, 32, 32)]
    [InlineData(LinearGradientMode.BackwardDiagonal, 32, 4, 4, 32)]
    public void Ctor_RectangleF_Mode_Render(LinearGradientMode mode, int startX, int startY, int endX, int endY)
    {
        // A fractional rectangle preserves its bounds and the same directional ordering.
        RectangleF rectangle = new(2.25f, 2.25f, 32, 32);
        using LinearGradientBrush brush = new(rectangle, Color.Red, Color.Blue, mode);
        using Bitmap bitmap = RenderGradient(brush);

        Assert.Equal(rectangle, brush.Rectangle);
        AssertModeGradient(bitmap, mode, new Point(startX, startY), new Point(endX, endY));
    }

    [Theory]
    [InlineData(0f, 4, 18, 32, 18)]
    [InlineData(450f, 18, 4, 18, 32)]
    [InlineData(-90f, 18, 32, 18, 4)]
    [InlineData(ObliqueAngle, 4, 4, 32, 32)]
    public void Ctor_Rectangle_Angle_Render(float angle, int startX, int startY, int endX, int endY)
    {
        // Check a horizontal start, signed and wrapped quarter turns, and a fractional diagonal.
        using LinearGradientBrush brush = new(new Rectangle(2, 2, 32, 32), Color.Red, Color.Blue, angle);
        using Bitmap bitmap = RenderGradient(brush);

        AssertAngleGradient(bitmap, angle, new Point(startX, startY), new Point(endX, endY));
    }

    [Theory]
    [InlineData(0f, 4, 18, 32, 18)]
    [InlineData(450f, 18, 4, 18, 32)]
    [InlineData(-90f, 18, 32, 18, 4)]
    [InlineData(ObliqueAngle, 4, 4, 32, 32)]
    public void Ctor_RectangleF_Angle_Render(float angle, int startX, int startY, int endX, int endY)
    {
        // With fractional bounds, the signed angle still controls which edge gets each color.
        using LinearGradientBrush brush = new(new RectangleF(2.25f, 2.25f, 32, 32), Color.Red, Color.Blue, angle);
        using Bitmap bitmap = RenderGradient(brush);

        AssertAngleGradient(bitmap, angle, new Point(startX, startY), new Point(endX, endY));
    }

    [Fact]
    public void Ctor_Rectangle_AngleScalable_Render()
    {
        // Scaling an oblique angle changes the direction on a rectangle that is twice as wide as it is tall.
        Rectangle rectangle = new(2, 2, 32, 16);
        using LinearGradientBrush defaultBrush = new(rectangle, Color.Red, Color.Blue, 45f);
        using LinearGradientBrush unscaledBrush = new(rectangle, Color.Red, Color.Blue, 45f, isAngleScaleable: false);
        using LinearGradientBrush scaledBrush = new(rectangle, Color.Red, Color.Blue, 45f, isAngleScaleable: true);

        AssertAngleScaling(defaultBrush, unscaledBrush, scaledBrush);
    }

    [Fact]
    public void Ctor_RectangleF_AngleScalable_Render()
    {
        // Fractional bounds also distinguish explicit scaling from the default, unscaled angle.
        RectangleF rectangle = new(2.25f, 2.25f, 32, 16);
        using LinearGradientBrush defaultBrush = new(rectangle, Color.Red, Color.Blue, 45f);
        using LinearGradientBrush unscaledBrush = new(rectangle, Color.Red, Color.Blue, 45f, isAngleScaleable: false);
        using LinearGradientBrush scaledBrush = new(rectangle, Color.Red, Color.Blue, 45f, isAngleScaleable: true);

        AssertAngleScaling(defaultBrush, unscaledBrush, scaledBrush);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void Ctor_Angle_NonFinite_PreservesBoundsAndColors(float angle)
    {
        // GDI+ accepts non-finite angles at construction; this does not imply they can be rendered.
        Rectangle rectangle = new(2, 2, 32, 16);
        RectangleF fractionalRectangle = new(2.25f, 2.25f, 32, 16);
        Color start = Color.FromArgb(Color.Red.ToArgb());
        Color end = Color.FromArgb(Color.Blue.ToArgb());
        using LinearGradientBrush integerDefault = new(rectangle, start, end, angle);
        using LinearGradientBrush integerScaled = new(rectangle, start, end, angle, isAngleScaleable: true);
        using LinearGradientBrush fractionalDefault = new(fractionalRectangle, start, end, angle);
        using LinearGradientBrush fractionalScaled = new(fractionalRectangle, start, end, angle, isAngleScaleable: true);

        Assert.Equal(rectangle, integerDefault.Rectangle);
        Assert.Equal(rectangle, integerScaled.Rectangle);
        Assert.Equal(fractionalRectangle, fractionalDefault.Rectangle);
        Assert.Equal(fractionalRectangle, fractionalScaled.Rectangle);
        Assert.Equal([start, end], integerDefault.LinearColors);
        Assert.Equal([start, end], integerScaled.LinearColors);
        Assert.Equal([start, end], fractionalDefault.LinearColors);
        Assert.Equal([start, end], fractionalScaled.LinearColors);
    }

    [Fact]
    public void Ctor_TranslucentColors_RenderInterpolatedAlpha()
    {
        // Source-copy drawing preserves the gradient's own alpha rather than blending it with a background.
        Color start = Color.FromArgb(32, Color.Red);
        Color end = Color.FromArgb(224, Color.Red);
        using LinearGradientBrush brush = new(new Rectangle(2, 2, 32, 32), start, end, LinearGradientMode.Horizontal);
        using Bitmap bitmap = RenderGradient(brush);

        Assert.Equal([start, end], brush.LinearColors);
        Assert.InRange(bitmap.GetPixel(4, 18).A, 32, 56);
        Assert.InRange(bitmap.GetPixel(18, 18).A, 120, 136);
        Assert.InRange(bitmap.GetPixel(32, 18).A, 200, 224);
    }

    [Fact]
    public void GammaCorrection_Render_BrightensMidpoint()
    {
        // Gamma correction changes the midpoint brightness without changing the configured endpoints.
        using LinearGradientBrush brush = new(new Rectangle(2, 2, 32, 32), Color.Black, Color.White, LinearGradientMode.Horizontal);
        using Bitmap uncorrected = RenderGradient(brush);
        brush.GammaCorrection = true;
        using Bitmap corrected = RenderGradient(brush);

        Assert.Equal([Color.FromArgb(Color.Black.ToArgb()), Color.FromArgb(Color.White.ToArgb())], brush.LinearColors);
        Color uncorrectedMidpoint = uncorrected.GetPixel(18, 18);
        Color correctedMidpoint = corrected.GetPixel(18, 18);
        Assert.InRange(uncorrectedMidpoint.R, 120, 140);
        Assert.InRange(correctedMidpoint.R, 175, 200);
        Assert.Equal(correctedMidpoint.R, correctedMidpoint.G);
        Assert.Equal(correctedMidpoint.R, correctedMidpoint.B);
        Assert.Equal(255, correctedMidpoint.A);
    }

    private static Bitmap RenderGradient(LinearGradientBrush brush)
    {
        Bitmap bitmap = new(36, 36);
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

    private static void AssertGradientEndpoints(Bitmap bitmap, Point start, Point end)
    {
        // Sample just inside the gradient to avoid the tile seam and pixel-center rounding.
        Color first = bitmap.GetPixel(start.X, start.Y);
        Color last = bitmap.GetPixel(end.X, end.Y);
        Assert.Equal(255, first.A);
        Assert.Equal(255, last.A);
        Assert.InRange(first.R, 220, 255);
        Assert.InRange(first.B, 0, 35);
        Assert.InRange(last.R, 0, 35);
        Assert.InRange(last.B, 220, 255);
    }

    private static void AssertModeGradient(Bitmap bitmap, LinearGradientMode mode, Point start, Point end)
    {
        AssertGradientEndpoints(bitmap, start, end);

        Point firstMidpoint = mode switch
        {
            LinearGradientMode.Horizontal => new Point(18, 4),
            LinearGradientMode.Vertical => new Point(4, 18),
            LinearGradientMode.ForwardDiagonal => new Point(32, 4),
            _ => new Point(4, 4)
        };
        Point secondMidpoint = mode switch
        {
            LinearGradientMode.Horizontal => new Point(18, 32),
            LinearGradientMode.Vertical => new Point(32, 18),
            LinearGradientMode.ForwardDiagonal => new Point(4, 32),
            _ => new Point(32, 32)
        };

        // Across the gradient's perpendicular axis, even opposite edges should render the midpoint color.
        Assert.InRange(bitmap.GetPixel(firstMidpoint.X, firstMidpoint.Y).B, 115, 140);
        Assert.InRange(bitmap.GetPixel(secondMidpoint.X, secondMidpoint.Y).B, 115, 140);
    }

    private static void AssertAngleGradient(Bitmap bitmap, float angle, Point start, Point end)
    {
        AssertGradientEndpoints(bitmap, start, end);

        if (angle == ObliqueAngle)
        {
            // These corners would match at 45 degrees; the slightly steeper gradient is bluer below.
            byte upperRight = bitmap.GetPixel(32, 4).B;
            byte lowerLeft = bitmap.GetPixel(4, 32).B;
            Assert.InRange(upperRight, 115, 140);
            Assert.InRange(lowerLeft, 115, 140);
            Assert.InRange(lowerLeft - upperRight, 2, 8);
        }
    }

    private static void AssertAngleScaling(
        LinearGradientBrush defaultBrush, LinearGradientBrush unscaledBrush, LinearGradientBrush scaledBrush)
    {
        using Bitmap defaultBitmap = RenderGradient(defaultBrush);
        using Bitmap unscaled = RenderGradient(unscaledBrush);
        using Bitmap scaled = RenderGradient(scaledBrush);

        AssertGradientEndpoints(unscaled, new Point(4, 4), new Point(32, 16));
        AssertGradientEndpoints(scaled, new Point(4, 4), new Point(32, 16));

        // Equal x+y means equal projection at an unscaled 45 degrees.
        Color unscaledFirst = unscaled.GetPixel(5, 12);
        Color unscaledSecond = unscaled.GetPixel(14, 3);
        Assert.Equal(unscaledFirst, defaultBitmap.GetPixel(5, 12));
        Assert.Equal(unscaledSecond, defaultBitmap.GetPixel(14, 3));
        Assert.InRange(Math.Abs(unscaledFirst.B - unscaledSecond.B), 0, 2);
        Assert.InRange(scaled.GetPixel(5, 12).B - scaled.GetPixel(14, 3).B, 15, 55);
    }
}
