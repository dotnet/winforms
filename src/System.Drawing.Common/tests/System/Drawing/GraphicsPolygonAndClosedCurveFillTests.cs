// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;

namespace System.Drawing.Tests;

/// <summary>
///  Tests the geometry and input handling of polygon and closed cardinal spline fills.
/// </summary>
public class GraphicsPolygonAndClosedCurveFillTests
{
    private const int BitmapSize = 160;

    [Theory]
    [InlineData(FillMode.Alternate)]
    [InlineData(FillMode.Winding)]
    public void Graphics_FillPolygon_Integer_SelfIntersection(FillMode fillMode)
    {
        // Both fill rules paint the tip of an integer pentagram; only Winding paints its center.
        Point[] points = CreatePentagram();
        AssertPentagramFill(graphics => graphics.FillPolygon(Brushes.Red, points, fillMode), fillMode);
#if NET9_0_OR_GREATER
        AssertPentagramFill(graphics => graphics.FillPolygon(Brushes.Red, points.AsSpan(), fillMode), fillMode);
#endif

        if (fillMode == FillMode.Alternate)
        {
            AssertPentagramFill(graphics => graphics.FillPolygon(Brushes.Red, points), FillMode.Alternate);
#if NET9_0_OR_GREATER
            AssertPentagramFill(graphics => graphics.FillPolygon(Brushes.Red, points.AsSpan()), FillMode.Alternate);
#endif
        }
    }

    [Theory]
    [InlineData(FillMode.Alternate)]
    [InlineData(FillMode.Winding)]
    public void Graphics_FillPolygon_Float_SelfIntersection(FillMode fillMode)
    {
        // Floating-point polygon overloads also leave the doubly enclosed center open only in Alternate mode.
        PointF[] points = ToPointFs(CreatePentagram());
        AssertPentagramFill(graphics => graphics.FillPolygon(Brushes.Red, points, fillMode), fillMode);
#if NET9_0_OR_GREATER
        AssertPentagramFill(graphics => graphics.FillPolygon(Brushes.Red, points.AsSpan(), fillMode), fillMode);
#endif

        if (fillMode == FillMode.Alternate)
        {
            AssertPentagramFill(graphics => graphics.FillPolygon(Brushes.Red, points), FillMode.Alternate);
#if NET9_0_OR_GREATER
            AssertPentagramFill(graphics => graphics.FillPolygon(Brushes.Red, points.AsSpan()), FillMode.Alternate);
#endif
        }
    }

    [Theory]
    [InlineData(FillMode.Alternate)]
    [InlineData(FillMode.Winding)]
    public void Graphics_FillClosedCurve_Integer_SelfIntersection(FillMode fillMode)
    {
        // An integer spline through the pentagram points retains its center hole only in Alternate mode.
        Point[] points = CreatePentagram();
        AssertPentagramFill(graphics => graphics.FillClosedCurve(Brushes.Red, points, fillMode), fillMode);
#if NET9_0_OR_GREATER
        AssertPentagramFill(graphics => graphics.FillClosedCurve(Brushes.Red, points.AsSpan(), fillMode), fillMode);
#endif

        if (fillMode == FillMode.Alternate)
        {
            AssertPentagramFill(graphics => graphics.FillClosedCurve(Brushes.Red, points), FillMode.Alternate);
#if NET9_0_OR_GREATER
            AssertPentagramFill(graphics => graphics.FillClosedCurve(Brushes.Red, points.AsSpan()), FillMode.Alternate);
#endif
        }
    }

    [Theory]
    [InlineData(FillMode.Alternate)]
    [InlineData(FillMode.Winding)]
    public void Graphics_FillClosedCurve_Float_SelfIntersection(FillMode fillMode)
    {
        // A floating-point spline fills the singly enclosed tip in both modes but the center only in Winding.
        PointF[] points = ToPointFs(CreatePentagram());
        AssertPentagramFill(graphics => graphics.FillClosedCurve(Brushes.Red, points, fillMode), fillMode);
#if NET9_0_OR_GREATER
        AssertPentagramFill(graphics => graphics.FillClosedCurve(Brushes.Red, points.AsSpan(), fillMode), fillMode);
#endif

        if (fillMode == FillMode.Alternate)
        {
            AssertPentagramFill(graphics => graphics.FillClosedCurve(Brushes.Red, points), FillMode.Alternate);
#if NET9_0_OR_GREATER
            AssertPentagramFill(graphics => graphics.FillClosedCurve(Brushes.Red, points.AsSpan()), FillMode.Alternate);
#endif
        }
    }

    [Theory]
    [InlineData(0.0f, 62, 50)]
    [InlineData(0.5f, 50, 38)]
    [InlineData(1.0f, 38, 27)]
    [InlineData(1.5f, 27, 14)]
    public void Graphics_FillClosedCurve_Integer_ThreePointsAndTension(float tension, int filledY, int clearY)
    {
        // Three integer points enclose an area; larger tensions bow the top edge further, even above tension 1.
        Point[] points = CreateTriangle();
        AssertTriangleFill(
            graphics => graphics.FillClosedCurve(Brushes.Red, points, FillMode.Alternate, tension),
            filledY, clearY);
#if NET9_0_OR_GREATER
        AssertTriangleFill(
            graphics => graphics.FillClosedCurve(Brushes.Red, points.AsSpan(), FillMode.Alternate, tension),
            filledY, clearY);
#endif

        if (tension == 0.5f)
        {
            AssertTriangleFill(graphics => graphics.FillClosedCurve(Brushes.Red, points), filledY, clearY);
            AssertTriangleFill(graphics => graphics.FillClosedCurve(Brushes.Red, points, FillMode.Alternate), filledY, clearY);
#if NET9_0_OR_GREATER
            AssertTriangleFill(graphics => graphics.FillClosedCurve(Brushes.Red, points.AsSpan()), filledY, clearY);
            AssertTriangleFill(graphics => graphics.FillClosedCurve(Brushes.Red, points.AsSpan(), FillMode.Alternate), filledY, clearY);
#endif
        }
    }

    [Theory]
    [InlineData(0.0f, 62, 50)]
    [InlineData(0.5f, 50, 38)]
    [InlineData(1.0f, 38, 27)]
    [InlineData(1.5f, 27, 14)]
    public void Graphics_FillClosedCurve_Float_ThreePointsAndTension(float tension, int filledY, int clearY)
    {
        // The float overloads distinguish straight, default, and fuller curves without clamping tension to 1.
        PointF[] points = ToPointFs(CreateTriangle());
        AssertTriangleFill(
            graphics => graphics.FillClosedCurve(Brushes.Red, points, FillMode.Alternate, tension),
            filledY, clearY);
#if NET9_0_OR_GREATER
        AssertTriangleFill(
            graphics => graphics.FillClosedCurve(Brushes.Red, points.AsSpan(), FillMode.Alternate, tension),
            filledY, clearY);
#endif

        if (tension == 0.5f)
        {
            AssertTriangleFill(graphics => graphics.FillClosedCurve(Brushes.Red, points), filledY, clearY);
            AssertTriangleFill(graphics => graphics.FillClosedCurve(Brushes.Red, points, FillMode.Alternate), filledY, clearY);
#if NET9_0_OR_GREATER
            AssertTriangleFill(graphics => graphics.FillClosedCurve(Brushes.Red, points.AsSpan()), filledY, clearY);
            AssertTriangleFill(graphics => graphics.FillClosedCurve(Brushes.Red, points.AsSpan(), FillMode.Alternate), filledY, clearY);
#endif
        }
    }

    [Fact]
    public void Graphics_FillPolygon_ThreePoints_FillsTriangle()
    {
        // Three noncollinear points are enough to fill a polygon, with no pixels above its straight top edge.
        Point[] integerPoints = CreateTriangle();
        PointF[] floatPoints = ToPointFs(integerPoints);
        AssertTriangleFill(graphics => graphics.FillPolygon(Brushes.Red, integerPoints), filledY: 62, clearY: 50);
        AssertTriangleFill(graphics => graphics.FillPolygon(Brushes.Red, floatPoints), filledY: 62, clearY: 50);
#if NET9_0_OR_GREATER
        AssertTriangleFill(graphics => graphics.FillPolygon(Brushes.Red, integerPoints.AsSpan()), filledY: 62, clearY: 50);
        AssertTriangleFill(graphics => graphics.FillPolygon(Brushes.Red, floatPoints.AsSpan()), filledY: 62, clearY: 50);
#endif
    }

    [Fact]
    public void Graphics_FillPolygon_Float_PreservesFractionalCoordinates()
    {
        // The polygon's fractional top edge has coverage between the edges on the neighboring integer coordinates.
        AssertFractionalTriangleFill(
            static (graphics, points) => graphics.FillPolygon(Brushes.Red, points),
            static (graphics, points) => graphics.FillPolygon(Brushes.Red, points));
#if NET9_0_OR_GREATER
        AssertFractionalTriangleFill(
            static (graphics, points) => graphics.FillPolygon(Brushes.Red, points),
            static (graphics, points) => graphics.FillPolygon(Brushes.Red, points.AsSpan()));
#endif
    }

    [Fact]
    public void Graphics_FillClosedCurve_Float_PreservesFractionalCoordinates()
    {
        // Even when zero tension creates straight edges, the spline must fill at fractional coordinates.
        AssertFractionalTriangleFill(
            static (graphics, points) => graphics.FillClosedCurve(Brushes.Red, points, FillMode.Alternate, 0),
            static (graphics, points) => graphics.FillClosedCurve(Brushes.Red, points, FillMode.Alternate, 0));
#if NET9_0_OR_GREATER
        AssertFractionalTriangleFill(
            static (graphics, points) => graphics.FillClosedCurve(Brushes.Red, points, FillMode.Alternate, 0),
            static (graphics, points) => graphics.FillClosedCurve(Brushes.Red, points.AsSpan(), FillMode.Alternate, 0));
#endif
    }

    [Fact]
    public void Graphics_FillClosedCurve_Float_DefaultTensionPreservesFractionalCoordinates()
    {
        // The default-tension spline also preserves the fractional shift of its curved top edge.
        AssertFractionalTriangleFill(
            static (graphics, points) => graphics.FillClosedCurve(Brushes.Red, points),
            static (graphics, points) => graphics.FillClosedCurve(Brushes.Red, points));
#if NET9_0_OR_GREATER
        AssertFractionalTriangleFill(
            static (graphics, points) => graphics.FillClosedCurve(Brushes.Red, points),
            static (graphics, points) => graphics.FillClosedCurve(Brushes.Red, points.AsSpan()));
#endif
    }

    [Fact]
    public void Graphics_FillPolygon_EmptyPoints_ThrowsArgumentException()
    {
        // An empty sequence is rejected even when the polygon brush and fill mode are valid.
        using Bitmap bitmap = new(BitmapSize, BitmapSize);
        using Graphics graphics = Graphics.FromImage(bitmap);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPolygon(Brushes.Red, Array.Empty<Point>()));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPolygon(Brushes.Red, Array.Empty<PointF>()));
#if NET9_0_OR_GREATER
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPolygon(Brushes.Red, ReadOnlySpan<Point>.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPolygon(Brushes.Red, ReadOnlySpan<PointF>.Empty));
#endif
    }

    [Fact]
    public void Graphics_FillClosedCurve_EmptyPoints_ThrowsArgumentException()
    {
        // Both the default and explicit native spline fill paths reject an empty point sequence.
        using Bitmap bitmap = new(BitmapSize, BitmapSize);
        using Graphics graphics = Graphics.FromImage(bitmap);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillClosedCurve(Brushes.Red, Array.Empty<Point>()));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillClosedCurve(Brushes.Red, Array.Empty<PointF>()));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillClosedCurve(Brushes.Red, Array.Empty<Point>(), FillMode.Winding, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillClosedCurve(Brushes.Red, Array.Empty<PointF>(), FillMode.Winding, 1));
#if NET9_0_OR_GREATER
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillClosedCurve(Brushes.Red, ReadOnlySpan<Point>.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillClosedCurve(Brushes.Red, ReadOnlySpan<PointF>.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillClosedCurve(Brushes.Red, ReadOnlySpan<Point>.Empty, FillMode.Winding, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillClosedCurve(Brushes.Red, ReadOnlySpan<PointF>.Empty, FillMode.Winding, 1));
#endif
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Graphics_PolygonAndClosedCurve_DegeneratePoints_LeaveBitmapEmpty(int count)
    {
        // One and two vertices are accepted but enclose no area, for either straight or curved fills.
        Point[] integerPoints = CreateTriangle()[..count];
        PointF[] floatPoints = ToPointFs(integerPoints);
        AssertEmptyFill(graphics => graphics.FillPolygon(Brushes.Red, integerPoints));
        AssertEmptyFill(graphics => graphics.FillPolygon(Brushes.Red, floatPoints));
        AssertEmptyFill(graphics => graphics.FillClosedCurve(Brushes.Red, integerPoints));
        AssertEmptyFill(graphics => graphics.FillClosedCurve(Brushes.Red, floatPoints));
        AssertEmptyFill(graphics => graphics.FillClosedCurve(Brushes.Red, integerPoints, FillMode.Winding, 1));
        AssertEmptyFill(graphics => graphics.FillClosedCurve(Brushes.Red, floatPoints, FillMode.Winding, 1));
#if NET9_0_OR_GREATER
        AssertEmptyFill(graphics => graphics.FillPolygon(Brushes.Red, integerPoints.AsSpan()));
        AssertEmptyFill(graphics => graphics.FillPolygon(Brushes.Red, floatPoints.AsSpan()));
        AssertEmptyFill(graphics => graphics.FillClosedCurve(Brushes.Red, integerPoints.AsSpan()));
        AssertEmptyFill(graphics => graphics.FillClosedCurve(Brushes.Red, floatPoints.AsSpan()));
        AssertEmptyFill(graphics => graphics.FillClosedCurve(Brushes.Red, integerPoints.AsSpan(), FillMode.Winding, 1));
        AssertEmptyFill(graphics => graphics.FillClosedCurve(Brushes.Red, floatPoints.AsSpan(), FillMode.Winding, 1));
#endif
    }

    [Theory]
    [InlineData((FillMode)(-1))]
    [InlineData((FillMode)2)]
    public void Graphics_PolygonAndClosedCurve_UndefinedFillMode_ThrowsArgumentException(FillMode fillMode)
    {
        // Undefined fill rules on either side of the valid range must not be used to paint a valid figure.
        using Bitmap bitmap = new(BitmapSize, BitmapSize);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Point[] integerPoints = CreatePentagram();
        PointF[] floatPoints = ToPointFs(integerPoints);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPolygon(Brushes.Red, integerPoints, fillMode));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPolygon(Brushes.Red, floatPoints, fillMode));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillClosedCurve(Brushes.Red, integerPoints, fillMode));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillClosedCurve(Brushes.Red, floatPoints, fillMode));
#if NET9_0_OR_GREATER
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPolygon(Brushes.Red, integerPoints.AsSpan(), fillMode));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPolygon(Brushes.Red, floatPoints.AsSpan(), fillMode));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillClosedCurve(Brushes.Red, integerPoints.AsSpan(), fillMode));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillClosedCurve(Brushes.Red, floatPoints.AsSpan(), fillMode));
#endif
    }

    [Fact]
    public void Graphics_PolygonAndClosedCurve_NullPointArrays_ThrowArgumentNullException()
    {
        // Array overloads report a null points argument rather than forwarding it as an empty span.
        using Bitmap bitmap = new(BitmapSize, BitmapSize);
        using Graphics graphics = Graphics.FromImage(bitmap);
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.FillPolygon(Brushes.Red, (Point[])null));
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.FillPolygon(Brushes.Red, (PointF[])null, FillMode.Winding));
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.FillClosedCurve(Brushes.Red, (Point[])null));
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.FillClosedCurve(Brushes.Red, (PointF[])null));
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.FillClosedCurve(Brushes.Red, (Point[])null, FillMode.Winding));
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.FillClosedCurve(Brushes.Red, (PointF[])null, FillMode.Winding, 1));
    }

    [Fact]
    public void Graphics_PolygonAndClosedCurve_NullBrush_ThrowsArgumentNullException()
    {
        // Valid vertices still require a nonnull brush on each native fill path.
        using Bitmap bitmap = new(BitmapSize, BitmapSize);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Point[] integerPoints = CreateTriangle();
        PointF[] floatPoints = ToPointFs(integerPoints);
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillPolygon(null, integerPoints));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillPolygon(null, floatPoints));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillClosedCurve(null, integerPoints));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillClosedCurve(null, floatPoints));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillClosedCurve(null, integerPoints, FillMode.Winding, 1));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillClosedCurve(null, floatPoints, FillMode.Winding, 1));
#if NET9_0_OR_GREATER
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillPolygon(null, integerPoints.AsSpan(), FillMode.Winding));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillPolygon(null, floatPoints.AsSpan(), FillMode.Winding));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillClosedCurve(null, integerPoints.AsSpan()));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillClosedCurve(null, floatPoints.AsSpan()));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillClosedCurve(null, integerPoints.AsSpan(), FillMode.Winding, 1));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillClosedCurve(null, floatPoints.AsSpan(), FillMode.Winding, 1));
#endif
    }

    private static Point[] CreatePentagram() => [new(64, 12), new(98, 102), new(11, 46), new(117, 46), new(30, 102)];

    private static Point[] CreateTriangle() => [new(24, 56), new(120, 56), new(72, 152)];

    private static PointF[] ToPointFs(Point[] points)
        => Array.ConvertAll(points, static point => (PointF)point);

    private static void AssertPentagramFill(Action<Graphics> fill, FillMode fillMode)
    {
        using Bitmap bitmap = new(BitmapSize, BitmapSize);
        RenderFill(bitmap, fill);
        Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(64, 26).ToArgb());
        Assert.Equal(fillMode == FillMode.Winding ? Color.Red.ToArgb() : 0, bitmap.GetPixel(64, 64).ToArgb());
        Assert.Equal(0, bitmap.GetPixel(2, 2).ToArgb());
    }

    private static void AssertTriangleFill(Action<Graphics> fill, int filledY, int clearY)
    {
        using Bitmap bitmap = new(BitmapSize, BitmapSize);
        RenderFill(bitmap, fill);
        Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(72, 84).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(72, filledY).ToArgb());
        Assert.Equal(0, bitmap.GetPixel(72, clearY).ToArgb());
        Assert.Equal(0, bitmap.GetPixel(2, 2).ToArgb());
    }

    private static void AssertFractionalTriangleFill(
        Action<Graphics, Point[]> fillInteger, Action<Graphics, PointF[]> fillFloat)
    {
        Point[] integerPoints = CreateTriangle();
        Point[] shiftedIntegerPoints = Array.ConvertAll(integerPoints, static point => new Point(point.X, point.Y + 1));
        PointF[] fractionalPoints = Array.ConvertAll(integerPoints, static point => new PointF(point.X, point.Y + 0.5f));

        int upperCoverage = GetTriangleTopEdgeCoverage(graphics => fillInteger(graphics, integerPoints));
        int lowerCoverage = GetTriangleTopEdgeCoverage(graphics => fillInteger(graphics, shiftedIntegerPoints));
        int fractionalCoverage = GetTriangleTopEdgeCoverage(graphics => fillFloat(graphics, fractionalPoints));
        Assert.InRange(fractionalCoverage, lowerCoverage + 1, upperCoverage - 1);
    }

    private static int GetTriangleTopEdgeCoverage(Action<Graphics> fill)
    {
        using Bitmap bitmap = new(BitmapSize, BitmapSize);
        RenderFill(bitmap, fill, SmoothingMode.AntiAlias);
        Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(72, 84).ToArgb());

        // This band contains the triangle's straight and default-tension top edges, with room for the shift.
        int coverage = 0;
        for (int y = 36; y <= 64; y++)
        {
            coverage += bitmap.GetPixel(72, y).A;
        }

        return coverage;
    }

    private static void AssertEmptyFill(Action<Graphics> fill)
    {
        using Bitmap bitmap = new(BitmapSize, BitmapSize);
        RenderFill(bitmap, fill);
        GraphicsTests.VerifyBitmapEmpty(bitmap);
    }

    private static void RenderFill(Bitmap bitmap, Action<Graphics> fill, SmoothingMode smoothingMode = SmoothingMode.None)
    {
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;
        graphics.SmoothingMode = smoothingMode;
        fill(graphics);
    }
}
