// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Runtime.InteropServices;

namespace System.Drawing.Drawing2D.Tests;

public partial class PathGradientBrushTests
{
    private static readonly Point[] s_squareIntPoints = [new(0, 0), new(40, 0), new(40, 40), new(0, 40)];
    private static readonly PointF[] s_squareFloatPoints = [new(0, 0), new(40, 0), new(40, 40), new(0, 40)];

    public static IEnumerable<TheoryDataRow<string>> SquareConstructor_TestData()
    {
        yield return new("PointArray");
        yield return new("PointArrayWrapMode");
        yield return new("PointFArray");
        yield return new("PointFArrayWrapMode");
        yield return new("PointSpan");
        yield return new("PointSpanWrapMode");
        yield return new("PointFSpan");
        yield return new("PointFSpanWrapMode");
        yield return new("Path");
    }

    private static PathGradientBrush CreateSquareBrush(string constructor)
    {
        switch (constructor)
        {
            case "PointArray":
                return new(s_squareIntPoints);
            case "PointArrayWrapMode":
                return new(s_squareIntPoints, WrapMode.Clamp);
            case "PointFArray":
                return new(s_squareFloatPoints);
            case "PointFArrayWrapMode":
                return new(s_squareFloatPoints, WrapMode.Clamp);
            case "PointSpan":
                return new((ReadOnlySpan<Point>)s_squareIntPoints);
            case "PointSpanWrapMode":
                return new(WrapMode.Clamp, (ReadOnlySpan<Point>)s_squareIntPoints);
            case "PointFSpan":
                return new((ReadOnlySpan<PointF>)s_squareFloatPoints);
            case "PointFSpanWrapMode":
                return new(WrapMode.Clamp, (ReadOnlySpan<PointF>)s_squareFloatPoints);
            case "Path":
                using (GraphicsPath path = new())
                {
                    path.AddPolygon(s_squareFloatPoints);
                    return new(path);
                }

            default:
                throw new ArgumentOutOfRangeException(nameof(constructor));
        }
    }

    // The span constructors without a wrap mode create the same default brush as the array
    // constructors, clamped to the bounds of the points.
    [Fact]
    public void Ctor_ReadOnlySpanPoints_ReturnsExpected()
    {
        using PathGradientBrush brushInt = new((ReadOnlySpan<Point>)_defaultIntPoints);
        using PathGradientBrush brushFloat = new((ReadOnlySpan<PointF>)_defaultFloatPoints);
        AssertDefaults(brushInt);
        Assert.Equal(WrapMode.Clamp, brushInt.WrapMode);
        AssertDefaults(brushFloat);
        Assert.Equal(WrapMode.Clamp, brushFloat.WrapMode);
    }

    // The span constructors that take a wrap mode store every valid wrap mode as given.
    [Theory]
    [MemberData(nameof(WrapMode_TestData))]
    public void Ctor_WrapModeReadOnlySpanPoints_ReturnsExpected(WrapMode wrapMode)
    {
        using PathGradientBrush brushInt = new(wrapMode, (ReadOnlySpan<Point>)_defaultIntPoints);
        using PathGradientBrush brushFloat = new(wrapMode, (ReadOnlySpan<PointF>)_defaultFloatPoints);
        AssertDefaults(brushInt);
        Assert.Equal(wrapMode, brushInt.WrapMode);
        AssertDefaults(brushFloat);
        Assert.Equal(wrapMode, brushFloat.WrapMode);
    }

    // Spans with fewer than two points are rejected before any native brush is created.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Ctor_ReadOnlySpanPointsLengthLessThanTwo_ThrowsArgumentException(int pointsLength)
    {
        AssertExtensions.Throws<ArgumentException>("points", () => new PathGradientBrush((ReadOnlySpan<Point>)new Point[pointsLength]));
        AssertExtensions.Throws<ArgumentException>("points", () => new PathGradientBrush(WrapMode.Clamp, (ReadOnlySpan<Point>)new Point[pointsLength]));
        AssertExtensions.Throws<ArgumentException>("points", () => new PathGradientBrush((ReadOnlySpan<PointF>)new PointF[pointsLength]));
        AssertExtensions.Throws<ArgumentException>("points", () => new PathGradientBrush(WrapMode.Clamp, (ReadOnlySpan<PointF>)new PointF[pointsLength]));
    }

    // The span constructors reject out-of-range wrap modes, even when the span is also too short.
    [Theory]
    [InlineData((int)WrapMode.Tile - 1)]
    [InlineData((int)WrapMode.Clamp + 1)]
    public void Ctor_WrapModeReadOnlySpanPoints_InvalidWrapMode_ThrowsInvalidEnumArgumentException(int wrapMode)
    {
        WrapMode invalid = (WrapMode)wrapMode;

        AssertExtensions.Throws<InvalidEnumArgumentException>("wrapMode", () => new PathGradientBrush(invalid, (ReadOnlySpan<Point>)_defaultIntPoints));
        AssertExtensions.Throws<InvalidEnumArgumentException>("wrapMode", () => new PathGradientBrush(invalid, (ReadOnlySpan<PointF>)_defaultFloatPoints));
        AssertExtensions.Throws<InvalidEnumArgumentException>("wrapMode", () => new PathGradientBrush(invalid, ReadOnlySpan<Point>.Empty));
        AssertExtensions.Throws<InvalidEnumArgumentException>("wrapMode", () => new PathGradientBrush(invalid, ReadOnlySpan<PointF>.Empty));
    }

    // A null points array is reported before the wrap mode is validated.
    [Fact]
    public void Ctor_NullPointsInvalidWrapMode_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException>("points", () => new PathGradientBrush((Point[])null, (WrapMode)int.MaxValue));
        AssertExtensions.Throws<ArgumentNullException>("points", () => new PathGradientBrush((PointF[])null, (WrapMode)int.MaxValue));
    }

    // Fractional floating point coordinates are kept exactly: the bounds and the default center
    // point (the average of the points) are not rounded to whole pixels.
    [Fact]
    public void Ctor_FractionalPointFs_KeepsFractionalBoundsAndCenter()
    {
        PointF[] points = [new(0.5f, 0.25f), new(10.75f, 20.5f)];
        using PathGradientBrush arrayBrush = new(points);
        using PathGradientBrush spanBrush = new((ReadOnlySpan<PointF>)points);

        foreach (PathGradientBrush brush in new[] { arrayBrush, spanBrush })
        {
            Assert.Equal(new RectangleF(0.5f, 0.25f, 10.25f, 20.25f), brush.Rectangle);
            Assert.Equal(new PointF(5.625f, 10.375f), brush.CenterPoint);
        }
    }

    // Every constructor builds a brush for a four point polygon whose bounds and center match the
    // polygon, starts with a single white surround color, and accepts any number of surround colors
    // up to one per point but no more. Native GDI+ starts point-based brushes with a black center and path-based brushes
    // with a white center.
    [Theory]
    [MemberData(nameof(SquareConstructor_TestData))]
    public void Ctor_Polygon_SurroundColorsMatchPointCount(string constructor)
    {
        Color[] fourColors = [Color.Red, Color.Lime, Color.Blue, Color.Yellow];
        Color expectedCenterColor = constructor == "Path" ? Color.White : Color.Black;

        using PathGradientBrush brush = CreateSquareBrush(constructor);
        Assert.Equal(new RectangleF(0, 0, 40, 40), brush.Rectangle);
        Assert.Equal(new PointF(20, 20), brush.CenterPoint);
        Assert.Equal(expectedCenterColor.ToArgb(), brush.CenterColor.ToArgb());
        Assert.Equal([Color.FromArgb(255, 255, 255, 255)], brush.SurroundColors);
        Assert.Equal(WrapMode.Clamp, brush.WrapMode);

        brush.SurroundColors = fourColors;
        Assert.Equal(fourColors.Select(c => c.ToArgb()), brush.SurroundColors.Select(c => c.ToArgb()));

        Color[] twoColors = [Color.Red, Color.Lime];
        brush.SurroundColors = twoColors;
        Assert.Equal(twoColors.Select(c => c.ToArgb()), brush.SurroundColors.Select(c => c.ToArgb()));

        brush.SurroundColors = fourColors;
        AssertExtensions.Throws<ArgumentException>(null, () => brush.SurroundColors = [.. fourColors, Color.White]);
        Assert.Equal(fourColors.Select(c => c.ToArgb()), brush.SurroundColors.Select(c => c.ToArgb()));
    }

    // A non-symmetric polygon uses the average of its points as the default center point.
    [Fact]
    public void Ctor_Triangle_CenterPointIsAverageOfPoints()
    {
        Point[] points = [new(0, 0), new(30, 0), new(0, 30)];
        using PathGradientBrush brush = new(points);
        using GraphicsPath path = new();
        path.AddPolygon(points);
        using PathGradientBrush pathBrush = new(path);

        Assert.Equal(new PointF(10, 10), brush.CenterPoint);
        Assert.Equal(new RectangleF(0, 0, 30, 30), brush.Rectangle);
        Assert.Equal(new PointF(10, 10), pathBrush.CenterPoint);
        Assert.Equal(new RectangleF(0, 0, 30, 30), pathBrush.Rectangle);
    }

    // Filling the square with a red center and a blue surround produces a gradient that is red at
    // the center, blue at the edge and changes steadily in between.
    [Theory]
    [MemberData(nameof(SquareConstructor_TestData))]
    public void Ctor_Polygon_FillRendersCenterToEdgeGradient(string constructor)
    {
        using PathGradientBrush brush = CreateSquareBrush(constructor);
        brush.CenterColor = Color.Red;
        brush.SurroundColors = [Color.Blue];

        using Bitmap bitmap = new(40, 40);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.FillRectangle(brush, 0, 0, 40, 40);
        }

        Color center = bitmap.GetPixel(20, 20);
        Assert.True(center.R > 220 && center.B < 35, $"Center pixel {center}");

        Color edge = bitmap.GetPixel(0, 20);
        Assert.True(edge.B > 220 && edge.R < 35, $"Edge pixel {edge}");

        Color halfway = bitmap.GetPixel(10, 20);
        Assert.InRange(halfway.R, 90, 165);
        Assert.InRange(halfway.B, 90, 165);

        Color previous = center;
        for (int x = 19; x >= 0; x--)
        {
            Color current = bitmap.GetPixel(x, 20);
            Assert.True(current.R <= previous.R && current.B >= previous.B, $"Pixel {x}: {current} after {previous}");
            Assert.Equal(255, current.A);
            previous = current;
        }
    }

    // Each surround color is assigned to its own point, so the area near every corner of the
    // square takes that corner's color.
    [Theory]
    [MemberData(nameof(SquareConstructor_TestData))]
    public void Ctor_Polygon_FillRendersSurroundColorPerPoint(string constructor)
    {
        using PathGradientBrush brush = CreateSquareBrush(constructor);
        brush.CenterColor = Color.Black;
        brush.SurroundColors = [Color.Red, Color.Lime, Color.Blue, Color.Yellow];

        using Bitmap bitmap = new(40, 40);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.FillRectangle(brush, 0, 0, 40, 40);
        }

        AssertDominant(bitmap.GetPixel(1, 1), expectRed: true, expectGreen: false, expectBlue: false);
        AssertDominant(bitmap.GetPixel(38, 1), expectRed: false, expectGreen: true, expectBlue: false);
        AssertDominant(bitmap.GetPixel(38, 38), expectRed: false, expectGreen: false, expectBlue: true);
        AssertDominant(bitmap.GetPixel(1, 38), expectRed: true, expectGreen: true, expectBlue: false);

        static void AssertDominant(Color color, bool expectRed, bool expectGreen, bool expectBlue)
        {
            Assert.True(expectRed ? color.R > 180 : color.R < 60, $"Red channel of {color}");
            Assert.True(expectGreen ? color.G > 180 : color.G < 60, $"Green channel of {color}");
            Assert.True(expectBlue ? color.B > 180 : color.B < 60, $"Blue channel of {color}");
        }
    }

    // The brush copies the input points, so changing the array afterwards does not move the gradient.
    [Fact]
    public void Ctor_PointsArrayChangedAfterConstruction_BrushUnchanged()
    {
        Point[] intPoints = [.. s_squareIntPoints];
        PointF[] floatPoints = [.. s_squareFloatPoints];
        using PathGradientBrush intBrush = new(intPoints);
        using PathGradientBrush floatBrush = new(floatPoints);

        intPoints[2] = new(100, 100);
        floatPoints[2] = new(100, 100);

        Assert.Equal(new RectangleF(0, 0, 40, 40), intBrush.Rectangle);
        Assert.Equal(new RectangleF(0, 0, 40, 40), floatBrush.Rectangle);
    }

    // The brush copies the path, so later changes to the path and disposing it do not affect the brush,
    // which can still be used to fill.
    [Fact]
    public void Ctor_PathChangedOrDisposedAfterConstruction_BrushStillUsable()
    {
        GraphicsPath path = new();
        path.AddPolygon(s_squareFloatPoints);
        using PathGradientBrush brush = new(path);

        path.AddLine(0, 0, 100, 100);
        Assert.Equal(new RectangleF(0, 0, 40, 40), brush.Rectangle);

        path.Dispose();
        Assert.Equal(new RectangleF(0, 0, 40, 40), brush.Rectangle);
        Assert.Equal(new PointF(20, 20), brush.CenterPoint);

        brush.CenterColor = Color.Red;
        using Bitmap bitmap = new(40, 40);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.FillRectangle(brush, 0, 0, 40, 40);
        }

        Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(20, 20).ToArgb());
    }

    // A path that has already been disposed is rejected by native GDI+, which reports the missing
    // path as a failure to create the brush.
    [Fact]
    public void Ctor_DisposedPath_ThrowsExternalException()
    {
        GraphicsPath path = new();
        path.AddPolygon(s_squareFloatPoints);
        path.Dispose();

        Assert.Throws<ExternalException>(() => new PathGradientBrush(path));
    }

    // A curved path produces a brush bounded by the path's bounds, with one surround color slot per
    // path point, and it paints the curved outline rather than straight lines between the points.
    [Fact]
    public void Ctor_EllipsePath_UsesPathBoundsPointsAndCurves()
    {
        using GraphicsPath path = new();
        path.AddEllipse(0, 0, 40, 20);
        using PathGradientBrush brush = new(path);

        Assert.Equal(path.GetBounds(), brush.Rectangle);
        Assert.Equal(WrapMode.Clamp, brush.WrapMode);

        Color[] colors = Enumerable.Repeat(Color.Blue, path.PointCount - 1).Append(Color.Red).ToArray();
        brush.SurroundColors = colors;
        Assert.Equal(path.PointCount, brush.SurroundColors.Length);

        AssertExtensions.Throws<ArgumentException>(null, () => brush.SurroundColors = [.. colors, Color.Red]);

        using Bitmap bitmap = new(40, 20);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.FillRectangle(brush, 0, 0, 40, 20);
        }

        // The center is inside the ellipse; (6, 4) is inside the curve but outside a diamond through
        // the on-curve points; (2, 5) lies between the curve and the straight lines joining its
        // control points, and the corner lies outside both.
        Assert.Equal(255, bitmap.GetPixel(20, 10).A);
        Assert.Equal(255, bitmap.GetPixel(6, 4).A);
        Assert.Equal(0, bitmap.GetPixel(2, 5).A);
        Assert.Equal(0, bitmap.GetPixel(0, 0).A);
    }
}
