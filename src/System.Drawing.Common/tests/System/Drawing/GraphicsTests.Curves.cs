// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace System.Drawing.Tests;

public partial class GraphicsTests
{
    private const int CurveCanvasSize = 60;

    // A zig-zag whose cardinal spline segments are easy to tell apart by their horizontal extent.
    private static readonly Point[] s_curvePoints = [new(5, 50), new(20, 10), new(40, 50), new(55, 10)];
    private static readonly PointF[] s_curvePointsF = Array.ConvertAll(s_curvePoints, point => (PointF)point);

    private static readonly Point[] s_triangle = [new(5, 50), new(20, 10), new(40, 50)];
    private static readonly PointF[] s_triangleF = Array.ConvertAll(s_triangle, point => (PointF)point);

    [Fact]
    public void DrawCurve_TwoPoints_AllOverloadsDrawStraightSegment()
    {
        // Two points are the minimum for an open curve. With no neighbors to bend toward, every
        // overload must render exactly the straight line between them, whatever the tension.
        Point[] points = [new(5, 5), new(50, 50)];
        PointF[] pointsF = [new(5, 5), new(50, 50)];

        int[] line = RenderCurve((graphics, pen) => graphics.DrawLine(pen, points[0], points[1]));
        CountDrawnPixels(line).Should().BeGreaterThan(0);

        RenderCurve((graphics, pen) => graphics.DrawCurve(pen, points)).Should().Equal(line);
        RenderCurve((graphics, pen) => graphics.DrawCurve(pen, pointsF)).Should().Equal(line);
        RenderCurve((graphics, pen) => graphics.DrawCurve(pen, points, 1.0f)).Should().Equal(line);
        RenderCurve((graphics, pen) => graphics.DrawCurve(pen, pointsF, 0.0f)).Should().Equal(line);
        RenderCurve((graphics, pen) => graphics.DrawCurve(pen, pointsF, 0, 1)).Should().Equal(line);
        RenderCurve((graphics, pen) => graphics.DrawCurve(pen, points, 0, 1, 0.5f)).Should().Equal(line);
        RenderCurve((graphics, pen) => graphics.DrawCurve(pen, pointsF, 0, 1, 2.0f)).Should().Equal(line);
    }

    [Fact]
    public void DrawCurve_Tension_ChangesCurveShape()
    {
        // Tension controls how far the spline bends away from the straight segments. Each distinct
        // tension (including negative and above one) must produce a different outline, and the
        // overloads without a tension argument must use the documented default of 0.5.
        float[] tensions = [-1.0f, 0.0f, 0.5f, 1.0f, 2.0f];
        int[][] renders = Array.ConvertAll(tensions, tension => RenderCurve((graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF, tension)));

        for (int i = 0; i < renders.Length; i++)
        {
            CountDrawnPixels(renders[i]).Should().BeGreaterThan(0, $"tension {tensions[i]} should draw");
            for (int j = i + 1; j < renders.Length; j++)
            {
                renders[i].Should().NotEqual(renders[j], $"tension {tensions[i]} and {tensions[j]} should differ");
            }
        }

        int[] defaultTension = renders[Array.IndexOf(tensions, 0.5f)];
        RenderCurve((graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF)).Should().Equal(defaultTension);
        RenderCurve((graphics, pen) => graphics.DrawCurve(pen, s_curvePoints)).Should().Equal(defaultTension);
        RenderCurve((graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF, 0, 3)).Should().Equal(defaultTension);
    }

    [Fact]
    public void DrawCurve_IntegerAndFloatPoints_RenderIdentically()
    {
        // Integer and float point overloads go through separate native entry points; for integral
        // coordinates they must rasterize the same pixels.
        AssertSameNonEmptyDrawing((graphics, pen) => graphics.DrawCurve(pen, s_curvePoints), (graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF));
        AssertSameNonEmptyDrawing((graphics, pen) => graphics.DrawCurve(pen, s_curvePoints, 1.5f), (graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF, 1.5f));
        AssertSameNonEmptyDrawing((graphics, pen) => graphics.DrawCurve(pen, s_curvePoints, 1, 2, 0.8f), (graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF, 1, 2, 0.8f));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(0, 3)]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    public void DrawCurve_OffsetAndSegments_ValidRanges_Draw(int offset, int numberOfSegments)
    {
        // Valid ranges include the single-segment minimum and every range whose last segment ends
        // on the final point (offset + segments == length - 1). All offset/segment overloads must
        // draw them, and identically.
        int[] expected = RenderCurve((graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF, offset, numberOfSegments));
        CountDrawnPixels(expected).Should().BeGreaterThan(0);

        RenderCurve((graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF, offset, numberOfSegments, 0.5f)).Should().Equal(expected);
        RenderCurve((graphics, pen) => graphics.DrawCurve(pen, s_curvePoints, offset, numberOfSegments, 0.5f)).Should().Equal(expected);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void DrawCurve_SegmentCount_DrawsOnlyLeadingSegments(int numberOfSegments)
    {
        // Fewer segments draw a prefix of the full curve: fewer pixels, reaching past the previous
        // point but never beyond the last requested point. The points sit at x == 5, 20, 40 and 55.
        int lastX = s_curvePoints[numberOfSegments].X;
        int previousX = s_curvePoints[numberOfSegments - 1].X;
        int[] full = RenderCurve((graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF, 0, 3));
        int[] partial = RenderCurve((graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF, 0, numberOfSegments));

        CountDrawnPixels(partial).Should().BeLessThan(CountDrawnPixels(full));
        CountDrawnPixels(partial, (x, y) => x > previousX + 1).Should().BeGreaterThan(0);
        CountDrawnPixels(partial, (x, y) => x > lastX + 1).Should().Be(0);
        CountDrawnPixels(full, (x, y) => x > lastX + 1).Should().BeGreaterThan(0);
    }

    [Fact]
    public void DrawCurve_Offset_UsesNeighborPointsForTangents()
    {
        // Drawing only the middle segment still bends it using the points outside the range, so
        // it is not the straight line a two-point curve between the same points would produce,
        // yet it stays between its own end points.
        int[] middle = RenderCurve((graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF, 1, 1));
        int[] straight = RenderCurve((graphics, pen) => graphics.DrawCurve(pen, new PointF[] { s_curvePointsF[1], s_curvePointsF[2] }));

        CountDrawnPixels(middle).Should().BeGreaterThan(0);
        middle.Should().NotEqual(straight);
        CountDrawnPixels(middle, (x, y) => x is < 19 or > 41).Should().Be(0);
    }

    [Fact]
    public void DrawCurve_OffsetAndSegments_HonorTension()
    {
        // The ranged overloads must pass the requested tension through rather than falling back to
        // the default: the same middle segment drawn at different tensions bends differently, and
        // integer, float and default-tension calls agree for each tension.
        int[] loose = RenderCurve((graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF, 1, 1, 0.0f));
        int[] tight = RenderCurve((graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF, 1, 1, 1.5f));
        int[] defaultTension = RenderCurve((graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF, 1, 1));

        CountDrawnPixels(loose).Should().BeGreaterThan(0);
        CountDrawnPixels(tight).Should().BeGreaterThan(0);
        loose.Should().NotEqual(tight);
        defaultTension.Should().NotEqual(loose);
        defaultTension.Should().NotEqual(tight);

        RenderCurve((graphics, pen) => graphics.DrawCurve(pen, s_curvePoints, 1, 1, 0.0f)).Should().Equal(loose);
        RenderCurve((graphics, pen) => graphics.DrawCurve(pen, s_curvePoints, 1, 1, 1.5f)).Should().Equal(tight);
        RenderCurve((graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF, 1, 1, 0.5f)).Should().Equal(defaultTension);
#if NET9_0_OR_GREATER
        RenderCurve((graphics, pen) => graphics.DrawCurve(pen, (ReadOnlySpan<PointF>)s_curvePointsF, 1, 1, 0.0f)).Should().Equal(loose);
        RenderCurve((graphics, pen) => graphics.DrawCurve(pen, (ReadOnlySpan<Point>)s_curvePoints, 1, 1, 1.5f)).Should().Equal(tight);
#endif
    }

    [Fact]
    public void DrawClosedCurve_ThreePoints_DrawsClosedLoop()
    {
        // Three points are the minimum for a closed curve. All overloads must draw the same loop,
        // which adds a closing segment from the last point back to the first. That segment bulges
        // below the bottom edge of the triangle (y == 50), where the open curve never reaches.
        int[] closed = RenderCurve((graphics, pen) => graphics.DrawClosedCurve(pen, s_triangleF));
        int[] open = RenderCurve((graphics, pen) => graphics.DrawCurve(pen, s_triangleF));

        CountDrawnPixels(closed).Should().BeGreaterThan(CountDrawnPixels(open));
        CountDrawnPixels(closed, (x, y) => y >= 53).Should().BeGreaterThan(0);
        CountDrawnPixels(open, (x, y) => y >= 53).Should().Be(0);

        RenderCurve((graphics, pen) => graphics.DrawClosedCurve(pen, s_triangle)).Should().Equal(closed);
        RenderCurve((graphics, pen) => graphics.DrawClosedCurve(pen, s_triangleF, 0.5f, FillMode.Alternate)).Should().Equal(closed);
        RenderCurve((graphics, pen) => graphics.DrawClosedCurve(pen, s_triangle, 0.5f, FillMode.Alternate)).Should().Equal(closed);
    }

    [Fact]
    public void DrawClosedCurve_Tension_ChangesCurveShape()
    {
        // Tension bends the closed loop just as it does the open curve; integer and float points
        // must agree for each tension.
        float[] tensions = [-1.0f, 0.0f, 0.5f, 1.0f];
        int[][] renders = Array.ConvertAll(
            tensions,
            tension => RenderCurve((graphics, pen) => graphics.DrawClosedCurve(pen, s_curvePointsF, tension, FillMode.Alternate)));

        for (int i = 0; i < renders.Length; i++)
        {
            CountDrawnPixels(renders[i]).Should().BeGreaterThan(0, $"tension {tensions[i]} should draw");
            RenderCurve((graphics, pen) => graphics.DrawClosedCurve(pen, s_curvePoints, tensions[i], FillMode.Alternate))
                .Should().Equal(renders[i]);
            for (int j = i + 1; j < renders.Length; j++)
            {
                renders[i].Should().NotEqual(renders[j], $"tension {tensions[i]} and {tensions[j]} should differ");
            }
        }
    }

    [Theory]
    [InlineData(FillMode.Alternate)]
    [InlineData(FillMode.Winding)]
    [InlineData((FillMode)(-1))]
    [InlineData((FillMode)2)]
    public void DrawClosedCurve_FillMode_DoesNotAffectOutline(FillMode fillMode)
    {
        // The fill mode only matters for filling; drawing the outline ignores it, including values
        // outside the enumeration.
        int[] expected = RenderCurve((graphics, pen) => graphics.DrawClosedCurve(pen, s_curvePointsF));

        RenderCurve((graphics, pen) => graphics.DrawClosedCurve(pen, s_curvePointsF, 0.5f, fillMode)).Should().Equal(expected);
        RenderCurve((graphics, pen) => graphics.DrawClosedCurve(pen, s_curvePoints, 0.5f, fillMode)).Should().Equal(expected);
    }

#if NET9_0_OR_GREATER
    [Fact]
    public void DrawCurve_SpanOverloads_MatchArrayOverloads()
    {
        // The span overloads must render exactly what the corresponding array overloads render.
        AssertSameNonEmptyDrawing((graphics, pen) => graphics.DrawCurve(pen, (ReadOnlySpan<Point>)s_curvePoints), (graphics, pen) => graphics.DrawCurve(pen, s_curvePoints));
        AssertSameNonEmptyDrawing((graphics, pen) => graphics.DrawCurve(pen, (ReadOnlySpan<PointF>)s_curvePointsF), (graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF));
        AssertSameNonEmptyDrawing((graphics, pen) => graphics.DrawCurve(pen, (ReadOnlySpan<Point>)s_curvePoints, 1.5f), (graphics, pen) => graphics.DrawCurve(pen, s_curvePoints, 1.5f));
        AssertSameNonEmptyDrawing((graphics, pen) => graphics.DrawCurve(pen, (ReadOnlySpan<PointF>)s_curvePointsF, 1.5f), (graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF, 1.5f));
        AssertSameNonEmptyDrawing((graphics, pen) => graphics.DrawCurve(pen, (ReadOnlySpan<PointF>)s_curvePointsF, 1, 2), (graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF, 1, 2));
        AssertSameNonEmptyDrawing((graphics, pen) => graphics.DrawCurve(pen, (ReadOnlySpan<Point>)s_curvePoints, 1, 2, 0.8f), (graphics, pen) => graphics.DrawCurve(pen, s_curvePoints, 1, 2, 0.8f));
        AssertSameNonEmptyDrawing((graphics, pen) => graphics.DrawCurve(pen, (ReadOnlySpan<PointF>)s_curvePointsF, 1, 2, 0.8f), (graphics, pen) => graphics.DrawCurve(pen, s_curvePointsF, 1, 2, 0.8f));
    }

    [Fact]
    public void DrawClosedCurve_SpanOverloads_MatchArrayOverloads()
    {
        // The closed curve span overloads must render exactly what the array overloads render.
        AssertSameNonEmptyDrawing((graphics, pen) => graphics.DrawClosedCurve(pen, (ReadOnlySpan<Point>)s_curvePoints), (graphics, pen) => graphics.DrawClosedCurve(pen, s_curvePoints));
        AssertSameNonEmptyDrawing((graphics, pen) => graphics.DrawClosedCurve(pen, (ReadOnlySpan<PointF>)s_curvePointsF), (graphics, pen) => graphics.DrawClosedCurve(pen, s_curvePointsF));
        AssertSameNonEmptyDrawing((graphics, pen) => graphics.DrawClosedCurve(pen, (ReadOnlySpan<Point>)s_curvePoints, 1.5f, FillMode.Winding), (graphics, pen) => graphics.DrawClosedCurve(pen, s_curvePoints, 1.5f, FillMode.Winding));
        AssertSameNonEmptyDrawing((graphics, pen) => graphics.DrawClosedCurve(pen, (ReadOnlySpan<PointF>)s_curvePointsF, 1.5f, FillMode.Winding), (graphics, pen) => graphics.DrawClosedCurve(pen, s_curvePointsF, 1.5f, FillMode.Winding));
    }
#endif

    private static void AssertSameNonEmptyDrawing(Action<Graphics, Pen> actual, Action<Graphics, Pen> expected)
    {
        int[] expectedPixels = RenderCurve(expected);
        CountDrawnPixels(expectedPixels).Should().BeGreaterThan(0);
        RenderCurve(actual).Should().Equal(expectedPixels);
    }

    private static int[] RenderCurve(Action<Graphics, Pen> draw)
    {
        using Bitmap bitmap = new(CurveCanvasSize, CurveCanvasSize, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        using (Pen pen = new(Color.Black))
        {
            draw(graphics, pen);
        }

        BitmapData data = bitmap.LockBits(
            new Rectangle(0, 0, CurveCanvasSize, CurveCanvasSize),
            ImageLockMode.ReadOnly,
            PixelFormat.Format32bppArgb);
        try
        {
            int[] pixels = new int[CurveCanvasSize * CurveCanvasSize];
            for (int y = 0; y < CurveCanvasSize; y++)
            {
                Marshal.Copy(data.Scan0 + (y * data.Stride), pixels, y * CurveCanvasSize, CurveCanvasSize);
            }

            return pixels;
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    private static int CountDrawnPixels(int[] pixels, Func<int, int, bool>? predicate = null)
    {
        int count = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i] != 0 && (predicate is null || predicate(i % CurveCanvasSize, i / CurveCanvasSize)))
            {
                count++;
            }
        }

        return count;
    }
}
