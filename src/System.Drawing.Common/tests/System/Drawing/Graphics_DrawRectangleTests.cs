// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace System.Drawing.Tests;

public class Graphics_DrawRectangleTests
{
    private const int CanvasSize = 24;
    private static readonly int s_red = Color.Red.ToArgb();

    // Every public way of stroking a rectangle with integer geometry.
    private static readonly (string Name, Action<Graphics, Pen, Rectangle> Draw)[] s_integerForms =
    [
        ("DrawRectangle(Rectangle)", (g, p, r) => g.DrawRectangle(p, r)),
        ("DrawRectangle(int, int, int, int)", (g, p, r) => g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height)),
        ("DrawRectangle(RectangleF)", (g, p, r) => g.DrawRectangle(p, (RectangleF)r)),
        ("DrawRectangle(float, float, float, float)", (g, p, r) => g.DrawRectangle(p, (float)r.X, (float)r.Y, (float)r.Width, (float)r.Height)),
        ("DrawRectangles(Rectangle[])", (g, p, r) => g.DrawRectangles(p, new Rectangle[] { r })),
        ("DrawRectangles(RectangleF[])", (g, p, r) => g.DrawRectangles(p, new RectangleF[] { r })),
#if NET9_0_OR_GREATER
        ("DrawRectangles(ReadOnlySpan<Rectangle>)", (g, p, r) => g.DrawRectangles(p, new ReadOnlySpan<Rectangle>(in r))),
        ("DrawRectangles(ReadOnlySpan<RectangleF>)", (g, p, r) =>
        {
            RectangleF rectF = r;
            g.DrawRectangles(p, new ReadOnlySpan<RectangleF>(in rectF));
        }),
#endif
    ];

    // Every public way of stroking a rectangle with float geometry.
    private static readonly (string Name, Action<Graphics, Pen, RectangleF> Draw)[] s_floatForms =
    [
        ("DrawRectangle(RectangleF)", (g, p, r) => g.DrawRectangle(p, r)),
        ("DrawRectangle(float, float, float, float)", (g, p, r) => g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height)),
        ("DrawRectangles(RectangleF[])", (g, p, r) => g.DrawRectangles(p, new RectangleF[] { r })),
#if NET9_0_OR_GREATER
        ("DrawRectangles(ReadOnlySpan<RectangleF>)", (g, p, r) => g.DrawRectangles(p, new ReadOnlySpan<RectangleF>(in r))),
#endif
    ];

    // Scenario: a rectangle stroke is centered on the rectangle edges, so a wider pen grows evenly
    // inward and outward. Every single and batch overload, integer or float, must paint exactly the
    // same pixels: the edge columns/rows listed below, and nothing in between or outside them.
    [Theory]
    [InlineData(1f, new int[] { 5, 15 })]
    [InlineData(2f, new int[] { 4, 5, 14, 15 })]
    [InlineData(3f, new int[] { 4, 5, 6, 14, 15, 16 })]
    public void DrawRectangle_AllOverloads_PaintSamePixelsForPenWidth(float penWidth, int[] paintedLines)
    {
        Rectangle rect = new(5, 5, 10, 10);
        using Pen pen = new(Color.Red, penWidth);
        int[] reference = Render(g => g.DrawRectangle(pen, rect));

        foreach ((string name, Action<Graphics, Pen, Rectangle> draw) in s_integerForms)
        {
            int[] pixels = Render(g => draw(g, pen, rect));

            for (int i = 0; i < CanvasSize; i++)
            {
                bool expected = Array.IndexOf(paintedLines, i) >= 0;
                GetPixel(pixels, i, 10).Should().Be(expected ? s_red : 0, $"{name} column {i} on the middle row");
                GetPixel(pixels, 10, i).Should().Be(expected ? s_red : 0, $"{name} row {i} on the middle column");
            }

            pixels.Should().Equal(reference, name);
        }
    }

    // Scenario: drawing a batch must look exactly like drawing each rectangle individually. Zero and
    // negative sized members are skipped without failing the call or affecting the other members.
    [Theory]
    [InlineData(1f)]
    [InlineData(3f)]
    public void DrawRectangles_IntegerBatch_MatchesIndividualDrawsAndSkipsDegenerateMembers(float penWidth)
    {
        Rectangle[] valid = [new(2, 2, 6, 6), new(12, 3, 7, 4), new(3, 11, 12, 5)];
        Rectangle[] degenerate = [new(20, 10, -3, 6), new(2, 21, 15, 0), new(18, 19, 4, -6), new(21, 2, 0, 12), new(23, 23, -4, -4)];

        // Negative width and negative height members come before valid members, so a batch that stopped at them would be detected.
        Rectangle[] batch = [degenerate[0], valid[0], degenerate[1], degenerate[2], valid[1], degenerate[3], valid[2], degenerate[4]];
        using Pen pen = new(Color.Red, penWidth);

        int[] individual = Render(g =>
        {
            foreach (Rectangle rect in valid)
            {
                g.DrawRectangle(pen, rect);
            }
        });

        // Each valid rectangle contributes its top left corner.
        foreach (Rectangle rect in valid)
        {
            GetPixel(individual, rect.X, rect.Y).Should().Be(s_red);
        }

        // These pixels lie on the outline each degenerate member would get if it were drawn (or normalized),
        // and the valid members leave them clear, so the batch comparison below detects a stray stroke.
        GetPixel(individual, 20, 13).Should().Be(0);
        GetPixel(individual, 9, 21).Should().Be(0);
        GetPixel(individual, 22, 16).Should().Be(0);
        GetPixel(individual, 21, 8).Should().Be(0);
        GetPixel(individual, 19, 23).Should().Be(0);

        Render(g => g.DrawRectangles(pen, batch)).Should().Equal(individual, "DrawRectangles(Rectangle[])");
        Render(g => g.DrawRectangles(pen, Array.ConvertAll(batch, r => (RectangleF)r))).Should().Equal(individual, "DrawRectangles(RectangleF[])");
#if NET9_0_OR_GREATER
        Render(g => g.DrawRectangles(pen, (ReadOnlySpan<Rectangle>)batch)).Should().Equal(individual, "DrawRectangles(ReadOnlySpan<Rectangle>)");
#endif
    }

    // Scenario: a float batch with fractional coordinates renders exactly like drawing each fractional
    // rectangle individually, and zero or negative sized members are skipped.
    [Theory]
    [InlineData(1f)]
    [InlineData(2.5f)]
    public void DrawRectangles_FractionalFloatBatch_MatchesIndividualDrawsAndSkipsDegenerateMembers(float penWidth)
    {
        RectangleF[] valid = [new(2.25f, 2.5f, 6.5f, 5.75f), new(12.75f, 3.25f, 5.5f, 4.5f), new(3.5f, 11.25f, 11.75f, 5.5f)];
        RectangleF[] degenerate =
        [
            new(20.5f, 10.5f, -3.5f, 6.25f), new(2.5f, 21.5f, 15.25f, 0f), new(18.25f, 19.5f, 3.5f, -6.5f),
            new(21.5f, 2.5f, 0f, 12.25f), new(23.5f, 23.5f, -4.5f, -4.5f)
        ];

        // Negative width and negative height members come before valid members, so a batch that stopped at them would be detected.
        RectangleF[] batch = [degenerate[0], valid[0], degenerate[1], degenerate[2], valid[1], degenerate[3], valid[2], degenerate[4]];
        using Pen pen = new(Color.Red, penWidth);

        int[] individual = Render(g =>
        {
            foreach (RectangleF rect in valid)
            {
                g.DrawRectangle(pen, rect);
            }
        });

        for (int i = 0; i < valid.Length; i++)
        {
            HasPaintedPixel(individual, Rectangle.Truncate(valid[i])).Should().BeTrue($"valid member {i} should be stroked");
        }

        HasPaintedPixel(individual, new Rectangle(0, 20, CanvasSize, CanvasSize - 20)).Should().BeFalse("no member reaches the bottom rows");
        HasPaintedPixel(individual, new Rectangle(21, 0, CanvasSize - 21, CanvasSize)).Should().BeFalse("no member reaches the right columns");
        HasPaintedPixel(individual, new Rectangle(19, 10, 3, 8)).Should().BeFalse("no member reaches the negative width member's outline");

        Render(g => g.DrawRectangles(pen, batch)).Should().Equal(individual, "DrawRectangles(RectangleF[])");
#if NET9_0_OR_GREATER
        Render(g => g.DrawRectangles(pen, (ReadOnlySpan<RectangleF>)batch)).Should().Equal(individual, "DrawRectangles(ReadOnlySpan<RectangleF>)");
#endif
    }

    // Scenario: float overloads keep fractional geometry instead of snapping it to whole pixels. With
    // antialiasing, a half-pixel origin, width or height must each render differently from both
    // neighboring whole-pixel rectangles.
    [Theory]
    [InlineData(5.5f, 5f, 10f, 10f, 6, 5, 10, 10)]
    [InlineData(5f, 5.5f, 10f, 10f, 5, 6, 10, 10)]
    [InlineData(5f, 5f, 10.5f, 10f, 5, 5, 11, 10)]
    [InlineData(5f, 5f, 10f, 10.5f, 5, 5, 10, 11)]
    public void DrawRectangle_FractionalFloatGeometry_IsNotSnappedToWholePixels(
        float x, float y, float width, float height,
        int ceilingX, int ceilingY, int ceilingWidth, int ceilingHeight)
    {
        RectangleF rect = new(x, y, width, height);
        using Pen pen = new(Color.Red);
        int[] floorRendering = Render(g => g.DrawRectangle(pen, Rectangle.Truncate(rect)), SmoothingMode.AntiAlias);
        int[] ceilingRendering = Render(
            g => g.DrawRectangle(pen, new Rectangle(ceilingX, ceilingY, ceilingWidth, ceilingHeight)),
            SmoothingMode.AntiAlias);
        int[] reference = Render(g => g.DrawRectangle(pen, rect), SmoothingMode.AntiAlias);

        HasPaintedPixel(reference, new Rectangle(0, 0, CanvasSize, CanvasSize)).Should().BeTrue();
        reference.Should().NotEqual(floorRendering);
        reference.Should().NotEqual(ceilingRendering);

        foreach ((string name, Action<Graphics, Pen, RectangleF> draw) in s_floatForms)
        {
            Render(g => draw(g, pen, rect), SmoothingMode.AntiAlias).Should().Equal(reference, name);
        }
    }

    // Scenario: a rectangle with zero or negative width or height has no outline to stroke, so every
    // single and batch overload leaves the surface untouched, even with a wide pen.
    [Theory]
    [InlineData(5, 5, 0, 10)]
    [InlineData(5, 5, 10, 0)]
    [InlineData(5, 5, 0, 0)]
    [InlineData(15, 15, -10, -10)]
    [InlineData(15, 5, -10, 10)]
    [InlineData(5, 15, 10, -10)]
    public void DrawRectangle_ZeroOrNegativeSize_DrawsNothing(int x, int y, int width, int height)
    {
        Rectangle rect = new(x, y, width, height);
        using Pen pen = new(Color.Red, 3f);

        foreach ((string name, Action<Graphics, Pen, Rectangle> draw) in s_integerForms)
        {
            HasPaintedPixel(Render(g => draw(g, pen, rect)), new Rectangle(0, 0, CanvasSize, CanvasSize)).Should().BeFalse(name);
        }
    }

#if NET9_0_OR_GREATER
    // Scenario: the span batch overloads validate the pen and reject an empty batch the same way the
    // array overloads do, and a rejected call leaves the surface untouched.
    [Fact]
    public void DrawRectangles_SpanOverloads_RejectInvalidPenAndEmptyBatch()
    {
        using Bitmap bitmap = new(CanvasSize, CanvasSize, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Pen pen = new(Color.Red);
        Pen disposedPen = new(Color.Red);
        disposedPen.Dispose();

        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawRectangles(null, new ReadOnlySpan<Rectangle>([new(1, 1, 5, 5)])));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawRectangles(null, new ReadOnlySpan<RectangleF>([new(1, 1, 5, 5)])));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawRectangles(disposedPen, new ReadOnlySpan<Rectangle>([new(1, 1, 5, 5)])));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawRectangles(disposedPen, new ReadOnlySpan<RectangleF>([new(1, 1, 5, 5)])));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawRectangles(pen, ReadOnlySpan<Rectangle>.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawRectangles(pen, ReadOnlySpan<RectangleF>.Empty));

        graphics.Flush();
        HasPaintedPixel(ReadPixels(bitmap), new Rectangle(0, 0, CanvasSize, CanvasSize)).Should().BeFalse();
    }
#endif

    private static int[] Render(Action<Graphics> draw, SmoothingMode smoothingMode = SmoothingMode.None)
    {
        using Bitmap bitmap = new(CanvasSize, CanvasSize, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = smoothingMode;
            draw(graphics);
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

    private static int GetPixel(int[] pixels, int x, int y) => pixels[(y * CanvasSize) + x];

    private static bool HasPaintedPixel(int[] pixels, Rectangle region)
    {
        region.Intersect(new Rectangle(0, 0, CanvasSize, CanvasSize));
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
