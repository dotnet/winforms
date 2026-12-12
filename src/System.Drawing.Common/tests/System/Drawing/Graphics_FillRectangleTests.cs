// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace System.Drawing.Tests;

public class Graphics_FillRectangleTests
{
    private const int CanvasSize = 24;
    private static readonly int s_red = Color.Red.ToArgb();
    private static readonly Rectangle s_canvas = new(0, 0, CanvasSize, CanvasSize);

    // Every public way of filling a rectangle with integer geometry.
    private static readonly (string Name, Action<Graphics, Brush, Rectangle> Fill)[] s_integerForms =
    [
        ("FillRectangle(Rectangle)", (g, b, r) => g.FillRectangle(b, r)),
        ("FillRectangle(int, int, int, int)", (g, b, r) => g.FillRectangle(b, r.X, r.Y, r.Width, r.Height)),
        ("FillRectangle(RectangleF)", (g, b, r) => g.FillRectangle(b, (RectangleF)r)),
        ("FillRectangle(float, float, float, float)", (g, b, r) => g.FillRectangle(b, (float)r.X, (float)r.Y, (float)r.Width, (float)r.Height)),
        ("FillRectangles(Rectangle[])", (g, b, r) => g.FillRectangles(b, new Rectangle[] { r })),
        ("FillRectangles(RectangleF[])", (g, b, r) => g.FillRectangles(b, new RectangleF[] { r })),
        ("FillRectangles(ReadOnlySpan<Rectangle>)", (g, b, r) => g.FillRectangles(b, new ReadOnlySpan<Rectangle>(in r))),
        ("FillRectangles(ReadOnlySpan<RectangleF>)", (g, b, r) =>
        {
            RectangleF rectF = r;
            g.FillRectangles(b, new ReadOnlySpan<RectangleF>(in rectF));
        }),
    ];

    // Every public way of filling a rectangle with float geometry.
    private static readonly (string Name, Action<Graphics, Brush, RectangleF> Fill)[] s_floatForms =
    [
        ("FillRectangle(RectangleF)", (g, b, r) => g.FillRectangle(b, r)),
        ("FillRectangle(float, float, float, float)", (g, b, r) => g.FillRectangle(b, r.X, r.Y, r.Width, r.Height)),
        ("FillRectangles(RectangleF[])", (g, b, r) => g.FillRectangles(b, new RectangleF[] { r })),
        ("FillRectangles(ReadOnlySpan<RectangleF>)", (g, b, r) => g.FillRectangles(b, new ReadOnlySpan<RectangleF>(in r))),
    ];

    // Scenario: filling a whole-pixel rectangle paints exactly the pixels from its left/top edge up to,
    // but not including, its right/bottom edge, and the drawing surface clips anything outside it.
    // Every single and batch overload, integer or float, must paint exactly that set of pixels.
    [Theory]
    [InlineData(5, 5, 10, 10)]
    [InlineData(0, 0, 1, 1)]
    [InlineData(7, 3, 1, 15)]
    [InlineData(0, 0, CanvasSize, CanvasSize)]
    [InlineData(-3, -4, 8, 9)]
    [InlineData(20, 18, 10, 10)]
    public void FillRectangle_AllOverloads_PaintInteriorAndExcludeRightAndBottomEdges(int x, int y, int width, int height)
    {
        Rectangle rect = new(x, y, width, height);
        using SolidBrush brush = new(Color.Red);
        int[] expected = ExpectedFill(rect);

        foreach ((string name, Action<Graphics, Brush, Rectangle> fill) in s_integerForms)
        {
            int[] pixels = Render(g => fill(g, brush, rect));

            pixels.Should().Equal(expected, name);
        }
    }

    // Scenario: a rectangle with zero or negative width or height has no interior, so every single and
    // batch overload accepts it without error and leaves the surface untouched.
    [Theory]
    [InlineData(5, 5, 0, 10)]
    [InlineData(5, 5, 10, 0)]
    [InlineData(5, 5, 0, 0)]
    [InlineData(15, 15, -10, -10)]
    [InlineData(15, 5, -10, 10)]
    [InlineData(5, 15, 10, -10)]
    public void FillRectangle_ZeroOrNegativeSize_PaintsNothing(int x, int y, int width, int height)
    {
        Rectangle rect = new(x, y, width, height);
        using SolidBrush brush = new(Color.Red);

        foreach ((string name, Action<Graphics, Brush, Rectangle> fill) in s_integerForms)
        {
            HasPaintedPixel(Render(g => fill(g, brush, rect)), s_canvas).Should().BeFalse(name);
        }
    }

    // Scenario: a batch fill paints the union of its members. Separated members leave the gap between
    // them clear, touching members leave no seam, overlapping members merge, and zero or negative sized
    // members are skipped without stopping the batch. Integer and float, array and span batches must all
    // match filling each member individually.
    [Fact]
    public void FillRectangles_Batch_PaintsUnionOfMembersAndSkipsDegenerateMembers()
    {
        Rectangle[] valid = [new(1, 1, 6, 6), new(8, 1, 6, 6), new(14, 1, 6, 6), new(3, 4, 8, 10), new(16, 16, 8, 8)];

        // The degenerate members point into areas no valid member reaches, so painting them, or painting
        // them after normalizing their negative sizes, would be detected.
        Rectangle[] degenerate = [new(24, 8, -4, 6), new(20, 8, 0, 6), new(20, 14, 4, 0), new(20, 15, 4, -6), new(12, 23, -10, -6)];
        Rectangle[] batch = [degenerate[0], valid[0], degenerate[1], valid[1], degenerate[2], valid[2], valid[3], degenerate[3], valid[4], degenerate[4]];
        using SolidBrush brush = new(Color.Red);

        int[] individual = Render(g =>
        {
            foreach (Rectangle rect in valid)
            {
                g.FillRectangle(brush, rect);
            }
        });

        individual.Should().Equal(ExpectedFill(valid));
        GetPixel(individual, 7, 2).Should().Be(0, "the column between two separated members stays clear");
        GetPixel(individual, 13, 2).Should().Be(s_red, "the last column of a member is painted");
        GetPixel(individual, 14, 2).Should().Be(s_red, "the first column of a touching member is painted");
        GetPixel(individual, 7, 5).Should().Be(s_red, "an overlapping member fills the gap below");

        Render(g => g.FillRectangles(brush, batch)).Should().Equal(individual, "FillRectangles(Rectangle[])");
        Render(g => g.FillRectangles(brush, Array.ConvertAll(batch, r => (RectangleF)r))).Should().Equal(individual, "FillRectangles(RectangleF[])");
        Render(g => g.FillRectangles(brush, (ReadOnlySpan<Rectangle>)batch)).Should().Equal(individual, "FillRectangles(ReadOnlySpan<Rectangle>)");
        Render(g => g.FillRectangles(brush, (ReadOnlySpan<RectangleF>)Array.ConvertAll(batch, r => (RectangleF)r))).Should().Equal(individual, "FillRectangles(ReadOnlySpan<RectangleF>)");
    }

    // Scenario: float overloads keep fractional geometry. With antialiasing and pixels spanning whole
    // coordinates, a pixel fully inside the rectangle is fully painted, a pixel outside it stays clear,
    // and a pixel cut by a fractional edge is only partially painted. Without antialiasing the same
    // rectangle paints whole opaque pixels whose centers fall inside it. Every float overload must agree.
    [Theory]
    [InlineData(5.5f, 5f, 10f, 10f)]
    [InlineData(5f, 5.5f, 10f, 10f)]
    [InlineData(5f, 5f, 10.5f, 10f)]
    [InlineData(5f, 5f, 10f, 10.5f)]
    [InlineData(2.25f, 3.75f, 6.5f, 9.5f)]
    public void FillRectangle_FractionalFloatGeometry_PartiallyCoversEdgePixels(float x, float y, float width, float height)
    {
        RectangleF rect = new(x, y, width, height);
        using SolidBrush brush = new(Color.Red);

        int[] smooth = Render(g => g.FillRectangle(brush, rect), SmoothingMode.AntiAlias);
        AssertCoverage(smooth, [rect]);

        // Without antialiasing, pixel centers lie on whole coordinates, so a pixel is painted exactly when
        // its center is at or after the left/top edge and before the right/bottom edge.
        int[] aliased = Render(g => g.FillRectangle(brush, rect));
        aliased.Should().Equal(ExpectedFill(Rectangle.FromLTRB(
            (int)MathF.Ceiling(rect.Left),
            (int)MathF.Ceiling(rect.Top),
            (int)MathF.Ceiling(rect.Right),
            (int)MathF.Ceiling(rect.Bottom))));

        foreach ((string name, Action<Graphics, Brush, RectangleF> fill) in s_floatForms)
        {
            Render(g => fill(g, brush, rect), SmoothingMode.AntiAlias).Should().Equal(smooth, name);
            Render(g => fill(g, brush, rect)).Should().Equal(aliased, name);
        }
    }

    // Scenario: with antialiasing, the more of an edge pixel a fractional rectangle covers, the more opaque
    // that pixel is. Moving any one edge inward by a quarter pixel at a time must strictly reduce the alpha
    // of the pixel it cuts, on both axes and for every float overload, so edges aren't snapped to coarser steps.
    [Fact]
    public void FillRectangle_FractionalEdge_AlphaGrowsWithCoveredArea()
    {
        using SolidBrush brush = new(Color.Red);

        // Each edge case maps the inward offset to a rectangle and names the pixel that edge cuts. That pixel
        // is covered by 1 - offset of its width or height, while the other three edges stay on whole pixels.
        (string Edge, Func<float, RectangleF> Rect, Point Pixel)[] edges =
        [
            ("left", o => new RectangleF(5f + o, 5f, 6f - o, 10f), new Point(5, 10)),
            ("right", o => new RectangleF(10f, 5f, 6f - o, 10f), new Point(15, 10)),
            ("top", o => new RectangleF(5f, 5f + o, 10f, 6f - o), new Point(10, 5)),
            ("bottom", o => new RectangleF(5f, 10f, 10f, 6f - o), new Point(10, 15)),
        ];

        foreach ((string name, Action<Graphics, Brush, RectangleF> fill) in s_floatForms)
        {
            foreach ((string edge, Func<float, RectangleF> rectFor, Point pixel) in edges)
            {
                int previousAlpha = 256;
                foreach (float offset in (float[])[0.25f, 0.5f, 0.75f])
                {
                    RectangleF rect = rectFor(offset);
                    int[] pixels = Render(g => fill(g, brush, rect), SmoothingMode.AntiAlias);
                    int alpha = (int)((uint)GetPixel(pixels, pixel.X, pixel.Y) >> 24);

                    alpha.Should().BeLessThan(previousAlpha, $"{name} {edge} edge moved {offset} pixel inward");
                    alpha.Should().BeGreaterThan(0, $"{name} {edge} edge moved {offset} pixel inward");
                    previousAlpha = alpha;
                }
            }
        }
    }

    // Scenario: a float batch keeps each member's fractional edges, separated members leave the pixels
    // between them clear, and zero or negative sized members are skipped without stopping the batch.
    [Fact]
    public void FillRectangles_FractionalFloatBatch_MatchesIndividualFillsAndSkipsDegenerateMembers()
    {
        RectangleF[] valid = [new(1.5f, 1.25f, 5f, 6.5f), new(9.25f, 2f, 4.5f, 5.75f), new(2f, 12.5f, 12.75f, 3.5f)];
        RectangleF[] degenerate = [new(22.5f, 18.5f, -4.25f, 3.5f), new(17.5f, 2.5f, 0f, 9.5f), new(16.5f, 20.5f, 6.5f, -3.25f)];
        RectangleF[] batch = [degenerate[0], valid[0], degenerate[1], valid[1], degenerate[2], valid[2]];
        using SolidBrush brush = new(Color.Red);

        int[] individual = Render(
            g =>
            {
                foreach (RectangleF rect in valid)
                {
                    g.FillRectangle(brush, rect);
                }
            },
            SmoothingMode.AntiAlias);

        AssertCoverage(individual, valid);
        GetPixel(individual, 7, 4).Should().Be(0, "the column between the first two members stays clear");

        Render(g => g.FillRectangles(brush, batch), SmoothingMode.AntiAlias).Should().Equal(individual, "FillRectangles(RectangleF[])");
        Render(g => g.FillRectangles(brush, (ReadOnlySpan<RectangleF>)batch), SmoothingMode.AntiAlias).Should().Equal(individual, "FillRectangles(ReadOnlySpan<RectangleF>)");
    }

    // Scenario: the single rectangle overloads and the span batch overloads reject a null brush by name.
    // The array batch overloads check the array before the brush, while the span overloads check the
    // brush before rejecting an empty batch.
    [Fact]
    public void FillRectangle_NullBrush_ThrowsArgumentNullException()
    {
        using Bitmap bitmap = new(CanvasSize, CanvasSize, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);

        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillRectangle(null, new Rectangle(1, 1, 5, 5)));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillRectangle(null, 1, 1, 5, 5));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillRectangle(null, new RectangleF(1, 1, 5, 5)));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillRectangle(null, 1f, 1f, 5f, 5f));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillRectangles(null, new ReadOnlySpan<Rectangle>([new(1, 1, 5, 5)])));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillRectangles(null, new ReadOnlySpan<RectangleF>([new(1, 1, 5, 5)])));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillRectangles(null, ReadOnlySpan<Rectangle>.Empty));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillRectangles(null, ReadOnlySpan<RectangleF>.Empty));
        AssertExtensions.Throws<ArgumentNullException>("rects", () => graphics.FillRectangles(null, (Rectangle[])null));
        AssertExtensions.Throws<ArgumentNullException>("rects", () => graphics.FillRectangles(null, (RectangleF[])null));
    }

    // Scenario: a disposed brush no longer has a native brush, so every overload rejects it and the
    // surface is left untouched.
    [Fact]
    public void FillRectangle_DisposedBrush_ThrowsArgumentExceptionAndPaintsNothing()
    {
        using Bitmap bitmap = new(CanvasSize, CanvasSize, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        SolidBrush brush = new(Color.Red);
        brush.Dispose();

        foreach ((string _, Action<Graphics, Brush, Rectangle> fill) in s_integerForms)
        {
            AssertExtensions.Throws<ArgumentException>(null, () => fill(graphics, brush, new Rectangle(1, 1, 5, 5)));
        }

        graphics.Flush();
        HasPaintedPixel(ReadPixels(bitmap), s_canvas).Should().BeFalse();
    }

    // Scenario: the span batch overloads reject an empty batch the same way the array overloads do,
    // and the rejected call leaves the surface untouched.
    [Fact]
    public void FillRectangles_EmptySpan_ThrowsArgumentExceptionAndPaintsNothing()
    {
        using Bitmap bitmap = new(CanvasSize, CanvasSize, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using SolidBrush brush = new(Color.Red);

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillRectangles(brush, ReadOnlySpan<Rectangle>.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillRectangles(brush, ReadOnlySpan<RectangleF>.Empty));

        graphics.Flush();
        HasPaintedPixel(ReadPixels(bitmap), s_canvas).Should().BeFalse();
    }

    // Scenario: while the graphics device context is held through GetHdc, every overload reports the
    // graphics object as busy, and filling works again once the context is released.
    [Fact]
    public void FillRectangle_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap bitmap = new(CanvasSize, CanvasSize, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using SolidBrush brush = new(Color.Red);
        graphics.GetHdc();
        try
        {
            foreach ((string _, Action<Graphics, Brush, Rectangle> fill) in s_integerForms)
            {
                Assert.Throws<InvalidOperationException>(() => fill(graphics, brush, new Rectangle(1, 1, 5, 5)));
            }
        }
        finally
        {
            graphics.ReleaseHdc();
        }

        graphics.FillRectangle(brush, new Rectangle(1, 1, 5, 5));
        graphics.Flush();

        // Releasing the device context may rewrite untouched pixels, so only the new fill is checked.
        int[] pixels = ReadPixels(bitmap);
        for (int y = 1; y < 6; y++)
        {
            for (int x = 1; x < 6; x++)
            {
                GetPixel(pixels, x, y).Should().Be(s_red, $"pixel ({x}, {y}) is filled after the context is released");
            }
        }
    }

    // Scenario: every overload rejects filling through a disposed graphics object.
    [Fact]
    public void FillRectangle_DisposedGraphics_ThrowsArgumentException()
    {
        using Bitmap bitmap = new(CanvasSize, CanvasSize, PixelFormat.Format32bppArgb);
        using SolidBrush brush = new(Color.Red);
        Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Dispose();

        foreach ((string _, Action<Graphics, Brush, Rectangle> fill) in s_integerForms)
        {
            AssertExtensions.Throws<ArgumentException>(null, () => fill(graphics, brush, new Rectangle(1, 1, 5, 5)));
        }
    }

    private static int[] Render(Action<Graphics> fill, SmoothingMode smoothingMode = SmoothingMode.None)
    {
        using Bitmap bitmap = new(CanvasSize, CanvasSize, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = smoothingMode;

            // Make pixel (i, j) span coordinates [i, i + 1) x [j, j + 1), so whole-pixel edges stay crisp
            // under antialiasing and only fractional edges produce partial coverage.
            graphics.PixelOffsetMode = smoothingMode == SmoothingMode.AntiAlias ? PixelOffsetMode.Half : PixelOffsetMode.Default;
            fill(graphics);
        }

        return ReadPixels(bitmap);
    }

    private static int[] ReadPixels(Bitmap bitmap)
    {
        BitmapData data = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int[] pixels = new int[bitmap.Width * bitmap.Height];
            for (int row = 0; row < bitmap.Height; row++)
            {
                Marshal.Copy(data.Scan0 + (row * data.Stride), pixels, row * bitmap.Width, bitmap.Width);
            }

            return pixels;
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    private static int[] ExpectedFill(params Rectangle[] rects)
    {
        int[] pixels = new int[CanvasSize * CanvasSize];
        foreach (Rectangle rect in rects)
        {
            Rectangle visible = Rectangle.Intersect(rect, s_canvas);
            for (int y = visible.Top; y < visible.Bottom; y++)
            {
                for (int x = visible.Left; x < visible.Right; x++)
                {
                    pixels[(y * CanvasSize) + x] = s_red;
                }
            }
        }

        return pixels;
    }

    // Checks antialiased output against the exact area each pixel shares with the given non-overlapping
    // rectangles: full coverage is opaque, no coverage is clear, and partial coverage is translucent.
    private static void AssertCoverage(int[] pixels, RectangleF[] rects)
    {
        for (int y = 0; y < CanvasSize; y++)
        {
            for (int x = 0; x < CanvasSize; x++)
            {
                double coverage = 0;
                foreach (RectangleF rect in rects)
                {
                    coverage += Overlap(x, rect.Left, rect.Right) * Overlap(y, rect.Top, rect.Bottom);
                }

                int alpha = (int)((uint)GetPixel(pixels, x, y) >> 24);
                if (coverage >= 1)
                {
                    GetPixel(pixels, x, y).Should().Be(s_red, $"pixel ({x}, {y}) is fully covered");
                }
                else if (coverage <= 0)
                {
                    GetPixel(pixels, x, y).Should().Be(0, $"pixel ({x}, {y}) is not covered");
                }
                else
                {
                    alpha.Should().BeInRange(1, 254, $"pixel ({x}, {y}) is {coverage:P0} covered");
                }
            }
        }

        static double Overlap(int pixel, float start, float end) => Math.Clamp(Math.Min(pixel + 1, end) - Math.Max(pixel, start), 0, 1);
    }

    private static int GetPixel(int[] pixels, int x, int y) => pixels[(y * CanvasSize) + x];

    private static bool HasPaintedPixel(int[] pixels, Rectangle region)
    {
        region.Intersect(s_canvas);
        for (int y = region.Top; y < region.Bottom; y++)
        {
            for (int x = region.Left; x < region.Right; x++)
            {
                if (GetPixel(pixels, x, y) != 0)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
