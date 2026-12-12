// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace System.Drawing.Tests;

public class Graphics_DrawEllipseAndPolygonTests
{
    private const int CanvasSize = 40;

    // A 3 pixel aliased pen centered on integer coordinates covers the pixel on the line and its two neighbors,
    // keeping every witness pixel at least a quarter pixel away from a stroke edge.
    private const float PenWidth = 3;

    private static readonly int s_stroke = Color.Red.ToArgb();
    private static readonly int s_background = Color.White.ToArgb();

    private static readonly Rectangle s_circleBounds = new(8, 8, 22, 22);
    private static readonly Point[] s_square = [new(8, 8), new(30, 8), new(30, 30), new(8, 30)];

    // Mid-edge pixels shared by the circle inscribed in s_circleBounds and the s_square outline.
    private static readonly Point[] s_sharedEdgeWitnesses = [new(19, 8), new(30, 19), new(19, 30), new(8, 19)];

    public enum EllipseOverload
    {
        Int32,
        Rectangle,
        Single,
        RectangleF
    }

    public enum PolygonOverload
    {
        PointArray,
        PointFArray,
        PointSpan,
        PointFSpan
    }

    [Theory]
    [InlineData(EllipseOverload.Int32)]
    [InlineData(EllipseOverload.Rectangle)]
    [InlineData(EllipseOverload.Single)]
    [InlineData(EllipseOverload.RectangleF)]
    public void DrawEllipse_Overload_DrawsClosedOutlineOnly(EllipseOverload overload)
    {
        // Every DrawEllipse overload strokes the complete ellipse touching all four sides of its bounds,
        // leaves the interior and the corners of the bounds untouched, and matches the integer overload exactly.
        using Bitmap expected = Render((graphics, pen) => graphics.DrawEllipse(pen, 8, 8, 22, 22));
        using Bitmap actual = Render((graphics, pen) => DrawEllipse(graphics, pen, overload, s_circleBounds));

        AssertStroked(actual, s_sharedEdgeWitnesses);
        AssertStroked(actual, new(11, 11), new(27, 11), new(11, 27), new(27, 27));
        AssertCircleOutlineHasNoGaps(actual, center: new(19, 19), radius: 11);
        AssertUntouched(actual, new(19, 19), new(19, 14), new(9, 9), new(29, 9), new(9, 29), new(29, 29));
        AssertUntouched(actual, new(3, 19), new(36, 19), new(19, 3), new(19, 36));
        AssertSamePixels(expected, actual);
    }

    [Theory]
    [InlineData(EllipseOverload.Single)]
    [InlineData(EllipseOverload.RectangleF)]
    public void DrawEllipse_FractionalFloatBounds_AreNotTruncatedOrRounded(EllipseOverload overload)
    {
        // Floating point bounds keep their fractional position and size. A 4x world scale maps the bounds
        // (2.25, 2.25, 5.5, 5.5) to device bounds (9, 9, 22, 22). Truncating them to (2, 2, 5, 5) or rounding them
        // to (2, 2, 6, 6) would leave every witness below on the opposite side of the stroke.
        using Bitmap bitmap = Render(
            (graphics, pen) =>
            {
                graphics.ScaleTransform(4, 4);
                DrawEllipse(graphics, pen, overload, new RectangleF(2.25f, 2.25f, 5.5f, 5.5f));
            },
            penWidth: PenWidth / 4);

        AssertStroked(bitmap, new(10, 20), new(30, 20), new(20, 10), new(20, 30), new(32, 20), new(20, 32));
        AssertUntouched(bitmap, new(7, 20), new(33, 20), new(20, 7), new(20, 33));
    }

    [Theory]
    [InlineData(19, 8, 0, 22)]
    [InlineData(8, 19, 22, 0)]
    public void DrawEllipse_ZeroWidthOrHeight_StaysWithinCollapsedBounds(int x, int y, int width, int height)
    {
        // An ellipse whose bounds have no width or no height is accepted and can only paint along the
        // collapsed bounds, never the curved outline of a real ellipse or beyond the ends of the bounds.
        // Round joins keep the reversal points at the ends of the collapsed outline from extending past them.
        using Bitmap bitmap = Render(
            (graphics, pen) =>
            {
                graphics.DrawEllipse(pen, x, y, width, height);
                graphics.DrawEllipse(pen, (float)x, y, width, height);
            },
            lineJoin: LineJoin.Round);

        AssertPaintedPixelsWithin(bitmap, Rectangle.FromLTRB(x - 2, y - 2, x + width + 2, y + height + 2));
    }

    [Fact]
    public void DrawEllipse_RotateTransform_RotatesOutline()
    {
        // The world transform applies to the ellipse outline: a wide ellipse rotated a quarter turn about its
        // center is drawn tall, and the original left and right extremes are no longer painted.
        RectangleF wide = new(8, 14, 22, 10);
        using Bitmap untransformed = Render((graphics, pen) => graphics.DrawEllipse(pen, wide));
        using Bitmap rotated = Render((graphics, pen) =>
        {
            graphics.TranslateTransform(19, 19);
            graphics.RotateTransform(90);
            graphics.TranslateTransform(-19, -19);
            graphics.DrawEllipse(pen, wide);
        });

        AssertStroked(untransformed, new(8, 19), new(30, 19), new(19, 14), new(19, 24));
        AssertUntouched(untransformed, new(19, 8), new(19, 30));

        AssertStroked(rotated, new(19, 8), new(19, 30), new(14, 19), new(24, 19));
        AssertUntouched(rotated, new(8, 19), new(30, 19), new(19, 19));
    }

    [Fact]
    public void DrawEllipse_Clip_LimitsOutlineToClipRegion()
    {
        // The clip region restricts the outline: with only the lower part of the canvas clipped in, the lower
        // arc is drawn while its mirror image above the clip edge stays untouched.
        using Bitmap bitmap = Render((graphics, pen) =>
        {
            graphics.SetClip(new Rectangle(0, 20, CanvasSize, CanvasSize - 20));
            graphics.DrawEllipse(pen, s_circleBounds);
        });

        AssertStroked(bitmap, new(19, 30), new(9, 24), new(29, 24));
        AssertUntouched(bitmap, new(19, 8), new(9, 14), new(29, 14), new(8, 19), new(30, 19));
    }

    [Theory]
    [InlineData(PolygonOverload.PointArray)]
    [InlineData(PolygonOverload.PointFArray)]
#if NET9_0_OR_GREATER
    [InlineData(PolygonOverload.PointSpan)]
    [InlineData(PolygonOverload.PointFSpan)]
#endif
    public void DrawPolygon_Overload_DrawsImplicitClosingEdge(PolygonOverload overload)
    {
        // DrawPolygon connects the last vertex back to the first one: the left edge of the square is only the
        // implicit closing edge, which DrawLines with the same points leaves untouched. The interior is not filled
        // and every overload matches the Point array overload exactly.
        using Bitmap expected = Render((graphics, pen) => graphics.DrawPolygon(pen, s_square));
        using Bitmap actual = Render((graphics, pen) => DrawPolygon(graphics, pen, overload, s_square));
        using Bitmap openFigure = Render((graphics, pen) => graphics.DrawLines(pen, s_square));

        AssertStroked(actual, s_sharedEdgeWitnesses);
        AssertStroked(actual, new(9, 9), new(29, 9), new(9, 29), new(29, 29));
        AssertSquareOutlineHasNoGaps(actual);
        AssertUntouched(actual, new(19, 19), new(13, 13), new(25, 25));
        AssertUntouched(actual, new(3, 19), new(36, 19), new(19, 3), new(19, 36));
        AssertSamePixels(expected, actual);

        AssertStroked(openFigure, new Point(19, 30));
        AssertUntouched(openFigure, new Point(8, 19));
    }

    [Theory]
    [InlineData(PolygonOverload.PointFArray)]
#if NET9_0_OR_GREATER
    [InlineData(PolygonOverload.PointFSpan)]
#endif
    public void DrawPolygon_FractionalPointFs_AreNotTruncatedOrRounded(PolygonOverload overload)
    {
        // Floating point vertices keep their fractional part. A 4x world scale maps the square with corners
        // (2.25, 2.25) and (7.75, 7.75) to device edges at 9 and 31. Truncating the vertices to 2 and 7 or rounding
        // them to 2 and 8 would leave every witness below on the opposite side of the stroke.
        PointF[] points = [new(2.25f, 2.25f), new(7.75f, 2.25f), new(7.75f, 7.75f), new(2.25f, 7.75f)];
        using Bitmap bitmap = Render(
            (graphics, pen) =>
            {
                graphics.ScaleTransform(4, 4);
                DrawPolygon(graphics, pen, overload, points);
            },
            penWidth: PenWidth / 4);

        AssertStroked(bitmap, new(10, 20), new(30, 20), new(20, 10), new(20, 30), new(32, 20), new(20, 32));
        AssertUntouched(bitmap, new(7, 20), new(33, 20), new(20, 7), new(20, 33));
    }

    [Theory]
    [InlineData(PolygonOverload.PointArray)]
    [InlineData(PolygonOverload.PointFArray)]
#if NET9_0_OR_GREATER
    [InlineData(PolygonOverload.PointSpan)]
    [InlineData(PolygonOverload.PointFSpan)]
#endif
    public void DrawPolygon_TwoPoints_DrawsSegment(PolygonOverload overload)
    {
        // Two vertices are the minimum accepted polygon; the figure closes back on itself and is drawn as the
        // segment between the vertices without painting anything beside it or past its ends. Round joins keep
        // the reversal points at the vertices from extending past them.
        Point[] points = [new(8, 19), new(30, 19)];
        using Bitmap bitmap = Render((graphics, pen) => DrawPolygon(graphics, pen, overload, points), lineJoin: LineJoin.Round);

        AssertHorizontalSegmentHasNoGaps(bitmap, y: 19, fromX: 8, toX: 30);
        AssertStroked(bitmap, new(19, 18), new(19, 20));
        AssertPaintedPixelsWithin(bitmap, Rectangle.FromLTRB(6, 17, 32, 21));
    }

    [Fact]
    public void DrawPolygon_CollinearPoints_DrawsSegmentWithoutFill()
    {
        // A polygon whose vertices all lie on one line encloses no area, so only the line between the outer
        // vertices is painted. Round joins keep the reversal points at the outer vertices from extending past them.
        Point[] points = [new(8, 19), new(19, 19), new(30, 19)];
        using Bitmap bitmap = Render((graphics, pen) => graphics.DrawPolygon(pen, points), lineJoin: LineJoin.Round);

        AssertHorizontalSegmentHasNoGaps(bitmap, y: 19, fromX: 8, toX: 30);
        AssertPaintedPixelsWithin(bitmap, Rectangle.FromLTRB(6, 17, 32, 21));
    }

    [Fact]
    public void DrawPolygon_TranslateTransform_MovesOutline()
    {
        // The world transform applies to the polygon outline, including the implicit closing edge.
        using Bitmap bitmap = Render((graphics, pen) =>
        {
            graphics.TranslateTransform(5, 3);
            graphics.DrawPolygon(pen, s_square);
        });

        AssertStroked(bitmap, new(24, 11), new(35, 22), new(24, 33), new(13, 22));
        AssertUntouched(bitmap, new(8, 19), new(19, 8), new(24, 22));
    }

    [Fact]
    public void DrawPolygon_Clip_LimitsOutlineToClipRegion()
    {
        // The clip region restricts the outline: with only the left part of the canvas clipped in, the closing
        // edge and the left halves of the horizontal edges are drawn while the right edge stays untouched.
        using Bitmap bitmap = Render((graphics, pen) =>
        {
            graphics.SetClip(new Rectangle(0, 0, 19, CanvasSize));
            graphics.DrawPolygon(pen, s_square);
        });

        AssertStroked(bitmap, new(8, 19), new(12, 8), new(12, 30));
        AssertUntouched(bitmap, new(30, 19), new(26, 8), new(26, 30), new(13, 19));
    }

    private static Bitmap Render(Action<Graphics, Pen> draw, float penWidth = PenWidth, LineJoin lineJoin = LineJoin.Miter)
    {
        Bitmap bitmap = new(CanvasSize, CanvasSize, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.White);
            graphics.SmoothingMode = SmoothingMode.None;
            graphics.PixelOffsetMode = PixelOffsetMode.None;
            using Pen pen = new(Color.Red, penWidth) { LineJoin = lineJoin };
            draw(graphics, pen);
        }

        return bitmap;
    }

    private static void DrawEllipse(Graphics graphics, Pen pen, EllipseOverload overload, Rectangle bounds)
    {
        switch (overload)
        {
            case EllipseOverload.Int32:
                graphics.DrawEllipse(pen, bounds.X, bounds.Y, bounds.Width, bounds.Height);
                break;
            case EllipseOverload.Rectangle:
                graphics.DrawEllipse(pen, bounds);
                break;
            default:
                DrawEllipse(graphics, pen, overload, (RectangleF)bounds);
                break;
        }
    }

    private static void DrawEllipse(Graphics graphics, Pen pen, EllipseOverload overload, RectangleF bounds)
    {
        switch (overload)
        {
            case EllipseOverload.Single:
                graphics.DrawEllipse(pen, bounds.X, bounds.Y, bounds.Width, bounds.Height);
                break;
            case EllipseOverload.RectangleF:
                graphics.DrawEllipse(pen, bounds);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(overload));
        }
    }

    private static void DrawPolygon(Graphics graphics, Pen pen, PolygonOverload overload, Point[] points)
    {
        switch (overload)
        {
            case PolygonOverload.PointArray:
                graphics.DrawPolygon(pen, points);
                break;
#if NET9_0_OR_GREATER
            case PolygonOverload.PointSpan:
                graphics.DrawPolygon(pen, (ReadOnlySpan<Point>)points);
                break;
#endif
            default:
                DrawPolygon(graphics, pen, overload, Array.ConvertAll(points, p => (PointF)p));
                break;
        }
    }

    private static void DrawPolygon(Graphics graphics, Pen pen, PolygonOverload overload, PointF[] points)
    {
        switch (overload)
        {
            case PolygonOverload.PointFArray:
                graphics.DrawPolygon(pen, points);
                break;
#if NET9_0_OR_GREATER
            case PolygonOverload.PointFSpan:
                graphics.DrawPolygon(pen, (ReadOnlySpan<PointF>)points);
                break;
#endif
            default:
                throw new ArgumentOutOfRangeException(nameof(overload));
        }
    }

    private static void AssertStroked(Bitmap bitmap, params Point[] pixels)
    {
        foreach (Point pixel in pixels)
        {
            bitmap.GetPixel(pixel.X, pixel.Y).ToArgb().Should().Be(s_stroke, $"pixel {pixel} should be on the outline");
        }
    }

    private static void AssertUntouched(Bitmap bitmap, params Point[] pixels)
    {
        foreach (Point pixel in pixels)
        {
            bitmap.GetPixel(pixel.X, pixel.Y).ToArgb().Should().Be(s_background, $"pixel {pixel} should not be painted");
        }
    }

    private static void AssertCircleOutlineHasNoGaps(Bitmap bitmap, Point center, int radius)
    {
        // The pixel nearest to any point of the ideal circle is at most half a pixel diagonal away from it,
        // which stays well inside the 3 pixel stroke.
        for (int degrees = 0; degrees < 360; degrees += 5)
        {
            double radians = degrees * Math.PI / 180;
            AssertStroked(
                bitmap,
                new Point(
                    (int)Math.Round(center.X + radius * Math.Cos(radians)),
                    (int)Math.Round(center.Y + radius * Math.Sin(radians))));
        }
    }

    private static void AssertSquareOutlineHasNoGaps(Bitmap bitmap)
    {
        for (int i = 8; i <= 30; i++)
        {
            AssertStroked(bitmap, new(i, 8), new(30, i), new(i, 30), new(8, i));
        }
    }

    private static void AssertHorizontalSegmentHasNoGaps(Bitmap bitmap, int y, int fromX, int toX)
    {
        for (int x = fromX; x <= toX; x++)
        {
            AssertStroked(bitmap, new Point(x, y));
        }
    }

    private static void AssertPaintedPixelsWithin(Bitmap bitmap, Rectangle inclusiveBounds)
    {
        for (int y = 0; y < CanvasSize; y++)
        {
            for (int x = 0; x < CanvasSize; x++)
            {
                if (bitmap.GetPixel(x, y).ToArgb() == s_background)
                {
                    continue;
                }

                Point pixel = new(x, y);
                x.Should().BeInRange(inclusiveBounds.Left, inclusiveBounds.Right, $"pixel {pixel} is painted outside {inclusiveBounds}");
                y.Should().BeInRange(inclusiveBounds.Top, inclusiveBounds.Bottom, $"pixel {pixel} is painted outside {inclusiveBounds}");
            }
        }
    }

    private static void AssertSamePixels(Bitmap expected, Bitmap actual)
    {
        for (int y = 0; y < CanvasSize; y++)
        {
            for (int x = 0; x < CanvasSize; x++)
            {
                actual.GetPixel(x, y).ToArgb().Should().Be(expected.GetPixel(x, y).ToArgb(), $"pixel ({x}, {y}) should match");
            }
        }
    }
}
