// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Tests;

public class Graphics_DrawArcAndPieTests
{
    // All shapes use an 80x80 circle centered at (50, 50) on a transparent 100x100 bitmap.
    private const int Size = 100;
    private const int Left = 10;
    private const int Top = 10;
    private const int Diameter = 80;
    private const int PenWidth = 3;

    // Points on the circle at the middle of each quadrant. GDI+ angles are clockwise from the
    // positive x-axis, so 45 degrees is bottom-right and 315 degrees is top-right.
    private static readonly Point s_at45 = new(78, 78);
    private static readonly Point s_at135 = new(22, 78);
    private static readonly Point s_at225 = new(22, 22);
    private static readonly Point s_at315 = new(78, 22);

    // A point inside the circle that is 12 pixels away from both axes through the center.
    private static readonly Point s_interior = new(62, 38);

    public static TheoryData<bool, float, float, bool, bool, bool, bool> SweepData()
    {
        TheoryData<bool, float, float, bool, bool, bool, bool> data = new();
        foreach (bool pie in new[] { false, true })
        {
            // start, sweep, then whether the 45, 135, 225 and 315 degree quadrant midpoints are painted.
            data.Add(pie, 0, 90, true, false, false, false);
            data.Add(pie, 0, -90, false, false, false, true);
            data.Add(pie, -90, 90, false, false, false, true);
            data.Add(pie, 450, 90, false, true, false, false);
            data.Add(pie, 90, -180, true, false, false, true);
            data.Add(pie, 0, 270, true, true, true, false);
            data.Add(pie, 0, 360, true, true, true, true);
            data.Add(pie, 0, 450, true, true, true, true);
            data.Add(pie, 0, -450, true, true, true, true);
            data.Add(pie, 180, 720, true, true, true, true);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(SweepData))]
    public void DrawArcAndPie_StartAndSweepAngles_PaintExpectedQuadrants(
        bool pie,
        float startAngle,
        float sweepAngle,
        bool paints45,
        bool paints135,
        bool paints225,
        bool paints315)
    {
        // Scenario: positive sweeps run clockwise, negative sweeps run counterclockwise, start angles
        // outside [0, 360) wrap around, and sweeps beyond a full turn draw the whole outline instead of
        // wrapping back to a partial arc.
        using Bitmap bitmap = Draw(graphics =>
        {
            using Pen pen = new(Color.Red, PenWidth);
            if (pie)
            {
                graphics.DrawPie(pen, (float)Left, Top, Diameter, Diameter, startAngle, sweepAngle);
            }
            else
            {
                graphics.DrawArc(pen, (float)Left, Top, Diameter, Diameter, startAngle, sweepAngle);
            }
        });

        Assert.Equal(paints45, IsPaintedNear(bitmap, s_at45));
        Assert.Equal(paints135, IsPaintedNear(bitmap, s_at135));
        Assert.Equal(paints225, IsPaintedNear(bitmap, s_at225));
        Assert.Equal(paints315, IsPaintedNear(bitmap, s_at315));

        // Outlines never paint the interior, away from the axis-aligned radii of these pies.
        Assert.False(IsPaintedNear(bitmap, s_interior));
        AssertPaintedPixelsWithinShapeBounds(bitmap);
    }

    [Fact]
    public void DrawPie_ClosesWithRadii_WhileDrawArcStaysOpen()
    {
        // Scenario: a pie outline adds the two radii from the center to the arc ends, while an arc
        // with the same angles only paints the curved edge.
        using Bitmap arc = Draw(graphics =>
        {
            using Pen pen = new(Color.Red, PenWidth);
            graphics.DrawArc(pen, Left, Top, Diameter, Diameter, 0, 90);
        });

        using Bitmap pie = Draw(graphics =>
        {
            using Pen pen = new(Color.Red, PenWidth);
            graphics.DrawPie(pen, Left, Top, Diameter, Diameter, 0, 90);
        });

        Point center = new(50, 50);
        Point onStartRadius = new(70, 50);
        Point onEndRadius = new(50, 70);
        Point onOppositeRadius = new(30, 50);
        Point insideSector = new(62, 62);

        Assert.True(IsPaintedNear(arc, s_at45));
        Assert.False(IsPaintedNear(arc, center));
        Assert.False(IsPaintedNear(arc, onStartRadius));
        Assert.False(IsPaintedNear(arc, onEndRadius));
        Assert.False(IsPaintedNear(arc, insideSector));

        Assert.True(IsPaintedNear(pie, s_at45));
        Assert.True(IsPaintedNear(pie, center));
        Assert.True(IsPaintedNear(pie, onStartRadius));
        Assert.True(IsPaintedNear(pie, onEndRadius));
        Assert.False(IsPaintedNear(pie, onOppositeRadius));

        // An outline leaves the inside of the sector unpainted.
        Assert.False(IsPaintedNear(pie, insideSector));
    }

    [Fact]
    public void DrawPie_NegativeSweep_DrawsRadiiCounterclockwise()
    {
        // Scenario: with a negative sweep the closing radius follows the counterclockwise end angle
        // (straight up), not the clockwise one (straight down).
        using Bitmap pie = Draw(graphics =>
        {
            using Pen pen = new(Color.Red, PenWidth);
            graphics.DrawPie(pen, Left, Top, Diameter, Diameter, 0, -90);
        });

        Assert.True(IsPaintedNear(pie, new Point(70, 50)));
        Assert.True(IsPaintedNear(pie, new Point(50, 30)));
        Assert.False(IsPaintedNear(pie, new Point(50, 70)));
    }

    [Theory]
    [InlineData(false, 0, 90)]
    [InlineData(false, -45, -180)]
    [InlineData(false, 30, 450)]
    [InlineData(true, 0, 90)]
    [InlineData(true, -45, -180)]
    [InlineData(true, 30, 450)]
    public void DrawArcAndPie_IntegerAndFloatOverloads_RenderIdentically(bool pie, int startAngle, int sweepAngle)
    {
        // Scenario: every overload (int coordinates, Rectangle, float coordinates and RectangleF)
        // produces the same pixels for the same integral geometry, and that output is not empty.
        // Distinct x/y and width/height values make swapped arguments in any overload visible.
        const int X = 12;
        const int Y = 20;
        const int Width = 70;
        const int Height = 50;
        Rectangle rect = new(X, Y, Width, Height);
        RectangleF rectF = rect;

        using Bitmap fromInts = DrawWithPen(pie
            ? (g, p) => g.DrawPie(p, X, Y, Width, Height, startAngle, sweepAngle)
            : (g, p) => g.DrawArc(p, X, Y, Width, Height, startAngle, sweepAngle));
        using Bitmap fromRectangle = DrawWithPen(pie
            ? (g, p) => g.DrawPie(p, rect, startAngle, sweepAngle)
            : (g, p) => g.DrawArc(p, rect, startAngle, sweepAngle));
        using Bitmap fromFloats = DrawWithPen(pie
            ? (g, p) => g.DrawPie(p, (float)X, Y, Width, Height, startAngle, sweepAngle)
            : (g, p) => g.DrawArc(p, (float)X, Y, Width, Height, startAngle, sweepAngle));
        using Bitmap fromRectangleF = DrawWithPen(pie
            ? (g, p) => g.DrawPie(p, rectF, startAngle, sweepAngle)
            : (g, p) => g.DrawArc(p, rectF, startAngle, sweepAngle));

        Assert.True(CountPaintedPixels(fromInts) > 0);
        AssertSamePixels(fromInts, fromRectangle);
        AssertSamePixels(fromInts, fromFloats);
        AssertSamePixels(fromInts, fromRectangleF);
    }

    [Theory]
    [InlineData(false, 0.5f, 0f, 0f, 0f)]
    [InlineData(false, 0f, 0.5f, 0f, 0f)]
    [InlineData(false, 0f, 0f, 0.5f, 0f)]
    [InlineData(false, 0f, 0f, 0f, 0.75f)]
    [InlineData(true, 0.5f, 0f, 0f, 0f)]
    [InlineData(true, 0f, 0.5f, 0f, 0f)]
    [InlineData(true, 0f, 0f, 0.5f, 0f)]
    [InlineData(true, 0f, 0f, 0f, 0.75f)]
    public void DrawArcAndPie_FractionalFloatBounds_AreNotTruncated(
        bool pie,
        float xFraction,
        float yFraction,
        float widthFraction,
        float heightFraction)
    {
        // Scenario: non-integral bounds are honored by the float overloads. Each case makes exactly
        // one component fractional, and a 4x world scale magnifies that fraction so that dropping it
        // would visibly move or resize the outline.
        const float Scale = 4;
        Rectangle truncated = new(2, 5, 15, 10);
        RectangleF rectF = new(
            truncated.X + xFraction,
            truncated.Y + yFraction,
            truncated.Width + widthFraction,
            truncated.Height + heightFraction);

        using Bitmap fromFloats = DrawScaled(Scale, pie
            ? (g, p) => g.DrawPie(p, rectF.X, rectF.Y, rectF.Width, rectF.Height, 30, 300)
            : (g, p) => g.DrawArc(p, rectF.X, rectF.Y, rectF.Width, rectF.Height, 30, 300));
        using Bitmap fromRectangleF = DrawScaled(Scale, pie
            ? (g, p) => g.DrawPie(p, rectF, 30, 300)
            : (g, p) => g.DrawArc(p, rectF, 30, 300));
        using Bitmap fromTruncated = DrawScaled(Scale, pie
            ? (g, p) => g.DrawPie(p, truncated, 30, 300)
            : (g, p) => g.DrawArc(p, truncated, 30, 300));

        Assert.True(CountPaintedPixels(fromFloats) > 0);
        AssertSamePixels(fromFloats, fromRectangleF);
        Assert.True(CountDifferentPixels(fromFloats, fromTruncated) > 0);

        RectangleF device = new(rectF.X * Scale, rectF.Y * Scale, rectF.Width * Scale, rectF.Height * Scale);
        RectangleF allowed = RectangleF.Inflate(device, PenWidth, PenWidth);
        AssertPaintedPixelsWithin(
            fromFloats,
            Rectangle.FromLTRB(
                (int)MathF.Floor(allowed.Left),
                (int)MathF.Floor(allowed.Top),
                (int)MathF.Ceiling(allowed.Right),
                (int)MathF.Ceiling(allowed.Bottom)));
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    [InlineData(-1, -1)]
    public void DrawArc_NegativeSize_ThrowsArgumentException(int width, int height)
    {
        // Scenario: like a zero size, a negative width or height is rejected by every overload.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, new Rectangle(5, 5, width, height), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, 5, 5, width, height, 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, new RectangleF(5, 5, width, height), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, 5f, 5f, width, height, 0, 90));
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    [InlineData(-1, -1)]
    public void DrawPie_NegativeSize_ThrowsArgumentException(int width, int height)
    {
        // Scenario: like a zero size, a negative width or height is rejected by every overload.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, new Rectangle(5, 5, width, height), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, 5, 5, width, height, 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, new RectangleF(5, 5, width, height), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, 5f, 5f, width, height, 0, 90));
    }

    [Fact]
    public void DrawArc_Clip_LimitsOutputToClipRegion()
    {
        // Scenario: a full arc drawn through a left-half clip only paints the left half of the circle.
        Rectangle clip = new(0, 0, Size / 2, Size);
        using Bitmap bitmap = Draw(graphics =>
        {
            using Pen pen = new(Color.Red, PenWidth);
            graphics.SetClip(clip);
            graphics.DrawArc(pen, Left, Top, Diameter, Diameter, 0, 360);
        });

        Assert.True(IsPaintedNear(bitmap, s_at135));
        Assert.True(IsPaintedNear(bitmap, s_at225));
        Assert.False(IsPaintedNear(bitmap, s_at45));
        Assert.False(IsPaintedNear(bitmap, s_at315));
        AssertPaintedPixelsWithin(bitmap, clip);
    }

    [Fact]
    public void DrawPie_Clip_LimitsOutputToClipRegion()
    {
        // Scenario: a clip around the center keeps the pie's radii but removes its curved edge.
        Rectangle clip = new(40, 40, 20, 20);
        using Bitmap bitmap = Draw(graphics =>
        {
            using Pen pen = new(Color.Red, PenWidth);
            graphics.SetClip(clip);
            graphics.DrawPie(pen, Left, Top, Diameter, Diameter, 0, 90);
        });

        Assert.True(IsPaintedNear(bitmap, new Point(50, 50)));
        Assert.True(IsPaintedNear(bitmap, new Point(57, 50)));
        Assert.True(IsPaintedNear(bitmap, new Point(50, 57)));
        Assert.False(IsPaintedNear(bitmap, s_at45));
        AssertPaintedPixelsWithin(bitmap, clip);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DrawArcAndPie_ClipOutsideShape_PaintsNothing(bool pie)
    {
        // Scenario: when the clip region does not intersect the outline, drawing succeeds and leaves
        // every pixel untouched.
        using Bitmap bitmap = Draw(graphics =>
        {
            using Pen pen = new(Color.Red, PenWidth);
            graphics.SetClip(new Rectangle(0, 0, 5, 5));
            if (pie)
            {
                graphics.DrawPie(pen, Left, Top, Diameter, Diameter, 0, 360);
            }
            else
            {
                graphics.DrawArc(pen, Left, Top, Diameter, Diameter, 0, 360);
            }
        });

        Assert.Equal(0, CountPaintedPixels(bitmap));
    }

    private static Bitmap Draw(Action<Graphics> draw)
    {
        Bitmap bitmap = new(Size, Size);
        try
        {
            using Graphics graphics = Graphics.FromImage(bitmap);
            draw(graphics);
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private static Bitmap DrawWithPen(Action<Graphics, Pen> draw) => Draw(graphics =>
    {
        using Pen pen = new(Color.Red, PenWidth);
        draw(graphics, pen);
    });

    private static Bitmap DrawScaled(float scale, Action<Graphics, Pen> draw) => Draw(graphics =>
    {
        graphics.ScaleTransform(scale, scale);

        // Keep the device pen width the same as the unscaled tests.
        using Pen pen = new(Color.Red, PenWidth / scale);
        draw(graphics, pen);
    });

    private static int CountDifferentPixels(Bitmap first, Bitmap second)
    {
        int count = 0;
        for (int y = 0; y < first.Height; y++)
        {
            for (int x = 0; x < first.Width; x++)
            {
                if (first.GetPixel(x, y) != second.GetPixel(x, y))
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static bool IsPaintedNear(Bitmap bitmap, Point point)
    {
        // Allow for rasterization differences of a couple of pixels around the exact geometric point.
        const int Tolerance = 2;
        for (int y = point.Y - Tolerance; y <= point.Y + Tolerance; y++)
        {
            for (int x = point.X - Tolerance; x <= point.X + Tolerance; x++)
            {
                if (bitmap.GetPixel(x, y).A != 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static int CountPaintedPixels(Bitmap bitmap)
    {
        int count = 0;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).A != 0)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static void AssertPaintedPixelsWithinShapeBounds(Bitmap bitmap) =>
        AssertPaintedPixelsWithin(bitmap, Rectangle.Inflate(new Rectangle(Left, Top, Diameter, Diameter), PenWidth, PenWidth));

    private static void AssertPaintedPixelsWithin(Bitmap bitmap, Rectangle bounds)
    {
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).A != 0)
                {
                    Assert.True(bounds.Contains(x, y), $"Pixel ({x}, {y}) is painted outside {bounds}.");
                }
            }
        }
    }

    private static void AssertSamePixels(Bitmap expected, Bitmap actual)
    {
        for (int y = 0; y < expected.Height; y++)
        {
            for (int x = 0; x < expected.Width; x++)
            {
                Assert.Equal(expected.GetPixel(x, y), actual.GetPixel(x, y));
            }
        }
    }
}
