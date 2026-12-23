// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Tests;

public class Graphics_DrawBezierTests : DrawingTest
{
    [Fact]
    public void DrawBezier_Point()
    {
        using Bitmap bitmap = new(100, 100);
        using Pen pen = new(Color.White);
        using Graphics graphics = Graphics.FromImage(bitmap);

        graphics.DrawBezier(pen, new(10, 10), new(20, 1), new(35, 5), new(50, 10));
        ValidateBitmapContent(
            bitmap,
            0x0E, 0x97, 0x36, 0x25, 0x8B, 0x2E, 0x3C, 0x21, 0xAE, 0x8C, 0xEB, 0x80, 0x0B, 0xA1, 0xCD, 0x05,
            0xD2, 0x34, 0xCE, 0xE5, 0x70, 0x35, 0xC6, 0x57, 0xBA, 0x16, 0xF2, 0xA3, 0xFD, 0x87, 0x0F, 0xB5);
    }

    [Fact]
    public void DrawBezier_Points()
    {
        using Bitmap bitmap = new(100, 100);
        using Pen pen = new(Color.Red);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Point[] points =
        [
            new(10, 10), new(20, 1), new(35, 5), new(50, 10),
            new(60, 15), new(65, 25), new(50, 30)
        ];

        graphics.DrawBeziers(pen, points);
        ValidateBitmapContent(
            bitmap,
            0xDC, 0xDB, 0xFF, 0x36, 0x7F, 0x0D, 0x84, 0xA3, 0x74, 0x35, 0x0A, 0x1E, 0x78, 0xCA, 0x76, 0x25,
            0xDB, 0x28, 0xED, 0x6A, 0x32, 0x3D, 0xB8, 0xD4, 0xBF, 0x19, 0xA0, 0x0F, 0x12, 0xB3, 0x35, 0xA6);
    }

    [Fact]
    public void DrawBezier_PointFs()
    {
        using Bitmap bitmap = new(100, 100);
        using Pen pen = new(Color.Red);
        using Graphics graphics = Graphics.FromImage(bitmap);
        PointF[] points =
        [
            new(10.0f, 10.0f), new(20.0f, 1.0f), new(35.0f, 5.0f), new(50.0f, 10.0f),
            new(60.0f, 15.0f), new(65.0f, 25.0f), new(50.0f, 30.0f)
        ];

        graphics.DrawBeziers(pen, points);
        ValidateBitmapContent(
            bitmap,
            0xDC, 0xDB, 0xFF, 0x36, 0x7F, 0x0D, 0x84, 0xA3, 0x74, 0x35, 0x0A, 0x1E, 0x78, 0xCA, 0x76, 0x25,
            0xDB, 0x28, 0xED, 0x6A, 0x32, 0x3D, 0xB8, 0xD4, 0xBF, 0x19, 0xA0, 0x0F, 0x12, 0xB3, 0x35, 0xA6);
    }

    [Fact]
    public void DrawBezier_NullPen_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawBezier(null, 1, 2, 3, 4, 5, 6, 7, 8));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawBezier(null, Point.Empty, Point.Empty, Point.Empty, Point.Empty));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawBezier(null, PointF.Empty, PointF.Empty, PointF.Empty, PointF.Empty));
    }

    [Fact]
    public void DrawBezier_DisposedPen_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Pen pen = new(Color.Red);
        pen.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBezier(pen, 1, 2, 3, 4, 5, 6, 7, 8));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBezier(pen, Point.Empty, Point.Empty, Point.Empty, Point.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBezier(pen, PointF.Empty, PointF.Empty, PointF.Empty, PointF.Empty));
    }

    [Fact]
    public void DrawBezier_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.DrawBezier(pen, 1, 2, 3, 4, 5, 6, 7, 8));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawBezier(pen, Point.Empty, Point.Empty, Point.Empty, Point.Empty));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawBezier(pen, PointF.Empty, PointF.Empty, PointF.Empty, PointF.Empty));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void DrawBezier_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Pen pen = new(Color.Red);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        // Every single-curve overload must reject a disposed Graphics instead of drawing.
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBezier(pen, 1, 2, 3, 4, 5, 6, 7, 8));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBezier(pen, new Point(1, 2), new Point(3, 4), new Point(5, 6), new Point(7, 8)));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBezier(pen, new PointF(1, 2), new PointF(3, 4), new PointF(5, 6), new PointF(7, 8)));
    }

    [Fact]
    public void DrawBeziers_NullPen_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawBeziers(null, new Point[2]));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawBeziers(null, new PointF[2]));
#if NET9_0_OR_GREATER
        // The span overloads validate the pen before touching the points, just like the array overloads.
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawBeziers(null, (ReadOnlySpan<Point>)new Point[4]));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawBeziers(null, (ReadOnlySpan<PointF>)new PointF[4]));
#endif
    }

    [Fact]
    public void DrawBeziers_DisposedPen_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Pen pen = new(Color.Red);
        pen.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBeziers(pen, new Point[2]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBeziers(pen, new PointF[2]));
#if NET9_0_OR_GREATER
        // A disposed pen is rejected by the span overloads even when the point count is valid.
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBeziers(pen, (ReadOnlySpan<Point>)new Point[4]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBeziers(pen, (ReadOnlySpan<PointF>)new PointF[4]));
#endif
    }

    [Fact]
    public void DrawBeziers_NullPoints_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.DrawBeziers(pen, (Point[])null));
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.DrawBeziers(pen, (PointF[])null));
    }

    [Fact]
    public void DrawBeziers_EmptyPoints_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBeziers(pen, Array.Empty<Point>()));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBeziers(pen, Array.Empty<PointF>()));
#if NET9_0_OR_GREATER
        // An empty span has no segment to draw and is rejected the same way as an empty array.
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBeziers(pen, ReadOnlySpan<Point>.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBeziers(pen, ReadOnlySpan<PointF>.Empty));
#endif
    }

    [Fact]
    public void DrawBeziers_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.DrawBeziers(pen, new Point[2]));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawBeziers(pen, new PointF[2]));
#if NET9_0_OR_GREATER
            // The span overloads also refuse to draw while the HDC is checked out.
            Assert.Throws<InvalidOperationException>(() => graphics.DrawBeziers(pen, (ReadOnlySpan<Point>)new Point[4]));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawBeziers(pen, (ReadOnlySpan<PointF>)new PointF[4]));
#endif
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void DrawBeziers_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Pen pen = new(Color.Red);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBeziers(pen, new Point[2]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBeziers(pen, new PointF[2]));
#if NET9_0_OR_GREATER
        // The span overloads reject a disposed Graphics instead of drawing.
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBeziers(pen, (ReadOnlySpan<Point>)new Point[4]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBeziers(pen, (ReadOnlySpan<PointF>)new PointF[4]));
#endif
    }

    [Fact]
    public void DrawBezier_AllSingleCurveOverloads_RenderSamePixels()
    {
        // The scalar float, Point and PointF overloads, plus a one-segment DrawBeziers call, all
        // describe the same curve and must rasterize to identical, non-empty pixels.
        using Bitmap expected = Render((g, pen) => g.DrawBezier(pen, 10f, 50f, 30f, 10f, 70f, 10f, 90f, 50f));
        using Bitmap fromPoint = Render((g, pen) => g.DrawBezier(pen, new Point(10, 50), new Point(30, 10), new Point(70, 10), new Point(90, 50)));
        using Bitmap fromPointF = Render((g, pen) => g.DrawBezier(pen, new PointF(10, 50), new PointF(30, 10), new PointF(70, 10), new PointF(90, 50)));
        using Bitmap fromPoints = Render((g, pen) => g.DrawBeziers(pen, new Point[] { new(10, 50), new(30, 10), new(70, 10), new(90, 50) }));
        using Bitmap fromPointFs = Render((g, pen) => g.DrawBeziers(pen, new PointF[] { new(10, 50), new(30, 10), new(70, 10), new(90, 50) }));

        Assert.True(IsLitNear(expected, 50, 20));
        AssertSamePixels(expected, fromPoint);
        AssertSamePixels(expected, fromPointF);
        AssertSamePixels(expected, fromPoints);
        AssertSamePixels(expected, fromPointFs);
    }

    [Theory]
    [InlineData(10, 20, false)]
    [InlineData(10, 20, true)]
    [InlineData(90, 80, false)]
    [InlineData(90, 80, true)]
    public void DrawBezier_ControlPoints_BendCurveBetweenEndpoints(int controlY, int apexY, bool useFloat)
    {
        // A curve from (10, 50) to (90, 50) with both control points on one side of the chord must
        // start and end at the endpoints, bulge toward the control points to the cubic midpoint
        // (0.125 * 50 + 0.75 * controlY + 0.125 * 50), and not pass through the chord midpoint or the
        // control points themselves.
        using Bitmap bitmap = Render((g, pen) =>
        {
            if (useFloat)
            {
                g.DrawBezier(pen, new PointF(10, 50), new PointF(30, controlY), new PointF(70, controlY), new PointF(90, 50));
            }
            else
            {
                g.DrawBezier(pen, new Point(10, 50), new Point(30, controlY), new Point(70, controlY), new Point(90, 50));
            }
        });

        Assert.True(IsLitNear(bitmap, 10, 50));
        Assert.True(IsLitNear(bitmap, 90, 50));
        Assert.True(IsLitNear(bitmap, 50, apexY));
        Assert.False(IsLitNear(bitmap, 50, 50, radius: 3));
        Assert.False(IsLitNear(bitmap, 30, controlY, radius: 3));
        Assert.False(IsLitNear(bitmap, 70, controlY, radius: 3));
        Assert.False(IsLitNear(bitmap, 5, 50, radius: 3));
        Assert.False(IsLitNear(bitmap, 95, 50, radius: 3));
    }

    [Fact]
    public void DrawBeziers_ThreeSegments_PassesThroughEverySegmentEndpoint()
    {
        // Ten points (3n + 1 with n = 3) describe three connected segments. Each shared endpoint is on
        // the stroke, and the integer and float arrays produce the same pixels.
        Point[] points =
        [
            new(10, 50), new(15, 20), new(25, 20), new(30, 50),
            new(35, 80), new(45, 80), new(50, 50),
            new(55, 20), new(85, 20), new(90, 50)
        ];
        PointF[] pointFs = Array.ConvertAll(points, p => (PointF)p);

        using Bitmap bitmap = Render((g, pen) => g.DrawBeziers(pen, points));
        using Bitmap floatBitmap = Render((g, pen) => g.DrawBeziers(pen, pointFs));

        foreach (int index in new[] { 0, 3, 6, 9 })
        {
            Assert.True(IsLitNear(bitmap, points[index].X, points[index].Y), $"Segment endpoint {index} is not drawn.");
        }

        // Each segment reaches its own cubic midpoint, so no segment is dropped or replaced by a chord.
        Assert.True(IsLitNear(bitmap, 20, 28));
        Assert.True(IsLitNear(bitmap, 40, 72));
        Assert.True(IsLitNear(bitmap, 70, 28));
        Assert.False(IsLitNear(bitmap, 20, 50, radius: 2));
        Assert.False(IsLitNear(bitmap, 40, 50, radius: 2));
        Assert.False(IsLitNear(bitmap, 70, 50, radius: 2));
        Assert.False(IsLitNear(bitmap, 20, 20, radius: 2));
        Assert.False(IsLitNear(bitmap, 40, 80, radius: 2));
        Assert.False(IsLitNear(bitmap, 70, 20, radius: 2));
        AssertSamePixels(bitmap, floatBitmap);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(8)]
    [InlineData(9)]
    public void DrawBeziers_PartialTrailingSegment_ThrowsArgumentException(int count)
    {
        // GDI+ needs 3n + 1 points (4, 7, 10, ...). A count that leaves a partial segment after a
        // complete one is rejected by every array and span overload, and nothing is drawn.
        (Point[] points, PointF[] pointFs) = CreateZigZag(count);
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Pen pen = new(Color.Red);

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBeziers(pen, points));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBeziers(pen, pointFs));
#if NET9_0_OR_GREATER
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBeziers(pen, (ReadOnlySpan<Point>)points));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawBeziers(pen, (ReadOnlySpan<PointF>)pointFs));
#endif
        Assert.Equal(-1, FindLitPixel(bitmap));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void DrawBeziers_FewerThanFourPoints_DrawsNothing(int count)
    {
        // With one to three points there is no complete segment. Unlike an empty or partial-trailing
        // array, GDI+ accepts these counts without an error, and every overload leaves the bitmap untouched.
        (Point[] points, PointF[] pointFs) = CreateZigZag(count);
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Pen pen = new(Color.Red);

        graphics.DrawBeziers(pen, points);
        graphics.DrawBeziers(pen, pointFs);
#if NET9_0_OR_GREATER
        graphics.DrawBeziers(pen, (ReadOnlySpan<Point>)points);
        graphics.DrawBeziers(pen, (ReadOnlySpan<PointF>)pointFs);
#endif
        Assert.Equal(-1, FindLitPixel(bitmap));
    }

    [Fact]
    public void DrawBezier_CollinearControlPoints_DrawsStraightLine()
    {
        // When every control point lies on the chord, the curve degenerates to the straight segment
        // between the endpoints: exactly the pixels from x = 10 through x = 90 on row 50 are drawn by
        // the single-curve overloads and by the array and span forms of DrawBeziers.
        Point[] points = [new(10, 50), new(30, 50), new(70, 50), new(90, 50)];
        PointF[] pointFs = Array.ConvertAll(points, p => (PointF)p);

        foreach (Bitmap bitmap in RenderSingleSegmentForms(points, pointFs))
        {
            using (bitmap)
            {
                for (int y = 0; y < bitmap.Height; y++)
                {
                    for (int x = 0; x < bitmap.Width; x++)
                    {
                        bool onChord = y == 50 && x is >= 10 and <= 90;
                        Assert.True(onChord == (bitmap.GetPixel(x, y).A != 0), $"Unexpected pixel state at ({x}, {y}).");
                    }
                }
            }
        }
    }

    [Fact]
    public void DrawBezier_AllPointsCoincide_DrawsNothing()
    {
        // A curve whose four points coincide has zero length. GDI+ accepts it without throwing and
        // renders no pixels for the single-curve overloads or the array and span forms of DrawBeziers.
        Point[] points = [new(40, 40), new(40, 40), new(40, 40), new(40, 40)];
        PointF[] pointFs = Array.ConvertAll(points, p => (PointF)p);

        foreach (Bitmap bitmap in RenderSingleSegmentForms(points, pointFs))
        {
            using (bitmap)
            {
                Assert.Equal(-1, FindLitPixel(bitmap));
            }
        }
    }

    [Fact]
    public void DrawBezier_FractionalFloatCoordinates_ArePreserved()
    {
        // The float overloads keep fractional coordinates. Under a 10x scale, a straight curve on
        // y = 5.5 from x = 1.5 to x = 8.5 lands on row 55 from x = 15 to x = 85. Truncating to integers
        // would move it to row 50 starting at x = 10, which every float form must avoid.
        PointF[] pointFs = [new(1.5f, 5.5f), new(3.5f, 5.5f), new(6.5f, 5.5f), new(8.5f, 5.5f)];
        List<Bitmap> bitmaps =
        [
            RenderScaled((g, pen) => g.DrawBezier(pen, 1.5f, 5.5f, 3.5f, 5.5f, 6.5f, 5.5f, 8.5f, 5.5f)),
            RenderScaled((g, pen) => g.DrawBezier(pen, pointFs[0], pointFs[1], pointFs[2], pointFs[3])),
            RenderScaled((g, pen) => g.DrawBeziers(pen, pointFs)),
#if NET9_0_OR_GREATER
            RenderScaled((g, pen) => g.DrawBeziers(pen, (ReadOnlySpan<PointF>)pointFs)),
#endif
        ];

        foreach (Bitmap bitmap in bitmaps)
        {
            using (bitmap)
            {
                Assert.True(IsLitNear(bitmap, 15, 55));
                Assert.True(IsLitNear(bitmap, 50, 55));
                Assert.True(IsLitNear(bitmap, 85, 55));
                Assert.False(IsLitNear(bitmap, 50, 50, radius: 2));
                Assert.False(IsLitNear(bitmap, 11, 55, radius: 1));
                Assert.False(IsLitNear(bitmap, 89, 55, radius: 1));
            }
        }

        static Bitmap RenderScaled(Action<Graphics, Pen> draw)
        {
            Bitmap bitmap = new(100, 100);
            using Graphics graphics = Graphics.FromImage(bitmap);
            graphics.ScaleTransform(10, 10);

            // A zero-width pen stays one device pixel wide under the transform.
            using Pen pen = new(Color.Red, 0);
            draw(graphics, pen);
            return bitmap;
        }
    }

#if NET9_0_OR_GREATER
    [Fact]
    public void DrawBeziers_ReadOnlySpan_MatchesArrayOverloads()
    {
        // The span overloads draw exactly what the array overloads draw for the same 7 points,
        // including fractional float coordinates that the integer overload cannot express.
        Point[] points =
        [
            new(10, 10), new(20, 1), new(35, 5), new(50, 10),
            new(60, 15), new(65, 25), new(50, 30)
        ];
        PointF[] pointFs =
        [
            new(10.5f, 60.25f), new(20.75f, 95.5f), new(35.25f, 40.5f), new(50.5f, 70.75f),
            new(60.25f, 85.5f), new(80.5f, 99.25f), new(95.75f, 55.5f)
        ];

        using Bitmap pointArray = Render((g, pen) => g.DrawBeziers(pen, points));
        using Bitmap pointSpan = Render((g, pen) => g.DrawBeziers(pen, (ReadOnlySpan<Point>)points));
        using Bitmap pointFArray = Render((g, pen) => g.DrawBeziers(pen, pointFs));
        using Bitmap pointFSpan = Render((g, pen) => g.DrawBeziers(pen, (ReadOnlySpan<PointF>)pointFs));

        Assert.True(IsLitNear(pointArray, 50, 30));
        Assert.True(IsLitNear(pointFArray, 96, 56));
        AssertSamePixels(pointArray, pointSpan);
        AssertSamePixels(pointFArray, pointFSpan);
    }
#endif

    private static List<Bitmap> RenderSingleSegmentForms(Point[] points, PointF[] pointFs)
    {
        PointF p = pointFs[0], q = pointFs[1], r = pointFs[2], s = pointFs[3];
        return
        [
            Render((g, pen) => g.DrawBezier(pen, p.X, p.Y, q.X, q.Y, r.X, r.Y, s.X, s.Y)),
            Render((g, pen) => g.DrawBezier(pen, points[0], points[1], points[2], points[3])),
            Render((g, pen) => g.DrawBezier(pen, p, q, r, s)),
            Render((g, pen) => g.DrawBeziers(pen, points)),
            Render((g, pen) => g.DrawBeziers(pen, pointFs)),
#if NET9_0_OR_GREATER
            Render((g, pen) => g.DrawBeziers(pen, (ReadOnlySpan<Point>)points)),
            Render((g, pen) => g.DrawBeziers(pen, (ReadOnlySpan<PointF>)pointFs)),
#endif
        ];
    }

    private static (Point[] Points, PointF[] PointFs) CreateZigZag(int count)
    {
        Point[] points = new Point[count];
        PointF[] pointFs = new PointF[count];
        for (int i = 0; i < count; i++)
        {
            points[i] = new(10 + i * 10, i % 2 == 0 ? 20 : 80);
            pointFs[i] = points[i];
        }

        return (points, pointFs);
    }

    private static Bitmap Render(Action<Graphics, Pen> draw)
    {
        Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Pen pen = new(Color.Red);
        draw(graphics, pen);
        return bitmap;
    }

    private static bool IsLitNear(Bitmap bitmap, int x, int y, int radius = 1)
    {
        for (int py = Math.Max(0, y - radius); py <= Math.Min(bitmap.Height - 1, y + radius); py++)
        {
            for (int px = Math.Max(0, x - radius); px <= Math.Min(bitmap.Width - 1, x + radius); px++)
            {
                if (bitmap.GetPixel(px, py).A != 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static int FindLitPixel(Bitmap bitmap)
    {
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).A != 0)
                {
                    return y * bitmap.Width + x;
                }
            }
        }

        return -1;
    }

    private static void AssertSamePixels(Bitmap expected, Bitmap actual)
    {
        Assert.Equal(expected.Size, actual.Size);
        for (int y = 0; y < expected.Height; y++)
        {
            for (int x = 0; x < expected.Width; x++)
            {
                Assert.Equal(expected.GetPixel(x, y), actual.GetPixel(x, y));
            }
        }
    }
}
