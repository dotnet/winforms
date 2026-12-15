// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class GraphicsPathVisibilityTests
{
    // A horizontal line from (10, 20) to (30, 20) used for outline hit testing.
    private static GraphicsPath CreateHorizontalLine()
    {
        GraphicsPath path = new();
        path.AddLine(10, 20, 30, 20);
        return path;
    }

    // A 20x20 square at (10, 10); its fill covers device pixels 10 through 29.
    private static GraphicsPath CreateSquare()
    {
        GraphicsPath path = new();
        path.AddRectangle(new Rectangle(10, 10, 20, 20));
        return path;
    }

    [Theory]
    [InlineData(9, 9, false)]
    [InlineData(10, 10, true)]
    [InlineData(20, 20, true)]
    [InlineData(29, 29, true)]
    [InlineData(30, 29, false)]
    [InlineData(29, 30, false)]
    [InlineData(30, 30, false)]
    public void IsVisible_IntegerOverloadsWithoutGraphics_ReturnExpected(int x, int y, bool expected)
    {
        // Scenario: the integer and Point overloads that take no Graphics hit-test the square's fill,
        // including the inclusive left/top and exclusive right/bottom edges.
        using GraphicsPath path = CreateSquare();

        path.IsVisible(x, y).Should().Be(expected);
        path.IsVisible(new Point(x, y)).Should().Be(expected);
    }

    [Theory]
    [InlineData(9.4f, 9.4f, false)]
    [InlineData(9.5f, 9.5f, true)]
    [InlineData(20.0f, 20.0f, true)]
    [InlineData(29.4f, 29.4f, true)]
    [InlineData(29.5f, 29.5f, false)]
    [InlineData(29.4f, 29.5f, false)]
    public void IsVisible_FloatOverloadsWithoutGraphics_ReturnExpected(float x, float y, bool expected)
    {
        // Scenario: the float and PointF overloads that take no Graphics round fractional points to
        // device pixels, so the half-pixel boundaries decide inclusion.
        using GraphicsPath path = CreateSquare();

        path.IsVisible(x, y).Should().Be(expected);
        path.IsVisible(new PointF(x, y)).Should().Be(expected);
    }

    [Theory]
    [InlineData(1.0f, 20, true)]
    [InlineData(1.0f, 21, false)]
    [InlineData(4.0f, 21, true)]
    [InlineData(4.0f, 23, false)]
    [InlineData(10.0f, 23, true)]
    [InlineData(10.0f, 26, false)]
    public void IsOutlineVisible_OverloadsWithoutGraphics_DependOnPenWidth(float penWidth, int y, bool expected)
    {
        // Scenario: a wider pen widens the outline, so points further from the line become visible
        // through every overload that takes no Graphics.
        using GraphicsPath path = CreateHorizontalLine();
        using Pen pen = new(Color.Red, penWidth);

        path.IsOutlineVisible(20, y, pen).Should().Be(expected);
        path.IsOutlineVisible(new Point(20, y), pen).Should().Be(expected);
        path.IsOutlineVisible(20.0f, y, pen).Should().Be(expected);
        path.IsOutlineVisible(new PointF(20.0f, y), pen).Should().Be(expected);
    }

    [Theory]
    [InlineData(20.4f, true)]
    [InlineData(20.6f, false)]
    public void IsOutlineVisible_FractionalPointWithoutGraphics_RoundsToDevicePixel(float y, bool expected)
    {
        // Scenario: the float and PointF overloads keep the fractional coordinate, so a point within
        // half a pixel of a one-pixel line is on the outline while a point just beyond it is not.
        using GraphicsPath path = CreateHorizontalLine();
        using Pen pen = new(Color.Red, 1.0f);

        path.IsOutlineVisible(20.0f, y, pen).Should().Be(expected);
        path.IsOutlineVisible(new PointF(20.0f, y), pen).Should().Be(expected);
    }

    [Theory]
    [InlineData(LineCap.Flat, false)]
    [InlineData(LineCap.Square, true)]
    [InlineData(LineCap.Round, true)]
    public void IsOutlineVisible_PointPastLineEnd_DependsOnPenCap(LineCap cap, bool expected)
    {
        // Scenario: a point just past the end of the line is only on the outline when the pen's
        // cap extends the stroke beyond the end point.
        using GraphicsPath path = CreateHorizontalLine();
        using Pen pen = new(Color.Red, 10.0f) { StartCap = cap, EndCap = cap };

        path.IsOutlineVisible(33, 20, pen).Should().Be(expected);
        path.IsOutlineVisible(7, 20, pen).Should().Be(expected);
    }

    [Theory]
    [InlineData(FillMode.Alternate, 15, 15, false)]
    [InlineData(FillMode.Winding, 15, 15, true)]
    [InlineData(FillMode.Alternate, 5, 5, true)]
    [InlineData(FillMode.Winding, 5, 5, true)]
    [InlineData(FillMode.Alternate, 25, 25, true)]
    [InlineData(FillMode.Winding, 25, 25, true)]
    [InlineData(FillMode.Alternate, 35, 35, false)]
    [InlineData(FillMode.Winding, 35, 35, false)]
    public void IsVisible_OverlappingSameDirectionFigures_DependsOnFillMode(FillMode fillMode, int x, int y, bool expected)
    {
        // Scenario: two overlapping squares drawn in the same direction leave the overlap unfilled
        // with Alternate (even-odd) but filled with Winding (non-zero).
        using GraphicsPath path = new(fillMode);
        path.AddRectangle(new Rectangle(0, 0, 20, 20));
        path.AddRectangle(new Rectangle(10, 10, 20, 20));

        path.IsVisible(x, y).Should().Be(expected);
        path.IsVisible(new PointF(x, y), null).Should().Be(expected);
    }

    [Fact]
    public void IsVisible_OverlappingOppositeDirectionFigures_WindingLeavesOverlapUnfilled()
    {
        // Scenario: with Winding, an overlap between figures drawn in opposite directions has a
        // winding number of zero and is therefore not filled.
        using GraphicsPath path = new(FillMode.Winding);
        path.AddPolygon([new(0, 0), new(20, 0), new(20, 20), new(0, 20)]);
        path.AddPolygon([new(10, 10), new(10, 30), new(30, 30), new(30, 10)]);

        path.IsVisible(15, 15).Should().BeFalse();
        path.IsVisible(5, 5).Should().BeTrue();
        path.IsVisible(25, 25).Should().BeTrue();
    }

    [Fact]
    public void IsVisible_SelfIntersectingStar_ChangingFillModeUpdatesCenter()
    {
        // Scenario: changing FillMode on an existing path changes how its self-intersecting star is
        // hit-tested: the central pentagon is a hole for Alternate and filled for Winding.
        using GraphicsPath path = new();
        path.AddPolygon([new(50, 0), new(79, 90), new(2, 35), new(98, 35), new(21, 90)]);

        path.IsVisible(50, 45).Should().BeFalse();
        path.IsVisible(50, 10).Should().BeTrue();

        path.FillMode = FillMode.Winding;
        path.IsVisible(50, 45).Should().BeTrue();
        path.IsVisible(50, 10).Should().BeTrue();

        path.FillMode = FillMode.Alternate;
        path.IsVisible(50, 45).Should().BeFalse();
    }

    [Fact]
    public void IsVisible_OpenFigure_IsImplicitlyClosedForFill()
    {
        // Scenario: an open figure is filled as if it were closed, so points inside the triangle
        // formed by the open polyline are visible.
        using GraphicsPath path = new();
        path.AddLines([new Point(0, 0), new Point(20, 0), new Point(0, 20)]);

        path.IsVisible(5, 5).Should().BeTrue();
        path.IsVisible(15, 15).Should().BeFalse();
    }

    [Fact]
    public void IsVisible_EmptyOrZeroAreaPath_ReturnsFalse()
    {
        // Scenario: paths without any area have nothing to fill, and an empty path has no outline.
        using GraphicsPath empty = new();
        using GraphicsPath line = CreateHorizontalLine();

        empty.IsVisible(0, 0).Should().BeFalse();
        empty.IsOutlineVisible(0, 0, Pens.Red).Should().BeFalse();
        line.IsVisible(20, 20).Should().BeFalse();
        line.IsOutlineVisible(20, 20, Pens.Red).Should().BeTrue();
    }

    [Fact]
    public void IsVisible_GraphicsScaleTransform_ChangesDeviceRoundingBoundaries()
    {
        // Scenario: a Graphics scale transform maps the point and path to device space before
        // rounding, so fractional points near the edges are classified differently than without a Graphics.
        using GraphicsPath path = CreateSquare();
        using Bitmap bitmap = new(80, 80);
        using Graphics graphics = Graphics.FromImage(bitmap);

        path.IsVisible(9.6f, 9.6f).Should().BeTrue();
        path.IsVisible(29.6f, 29.6f).Should().BeFalse();
        path.IsVisible(9.2f, 9.2f).Should().BeFalse();
        path.IsVisible(29.2f, 29.2f).Should().BeTrue();

        graphics.ScaleTransform(2.0f, 2.0f);
        path.IsVisible(9.6f, 9.6f, graphics).Should().BeFalse();
        path.IsVisible(new PointF(29.6f, 29.6f), graphics).Should().BeTrue();
        path.IsVisible(10, 10, graphics).Should().BeTrue();
        path.IsVisible(new Point(30, 30), graphics).Should().BeFalse();

        graphics.ResetTransform();
        graphics.ScaleTransform(0.5f, 0.5f);
        path.IsVisible(9.2f, 9.2f, graphics).Should().BeTrue();
        path.IsVisible(new PointF(29.2f, 29.2f), graphics).Should().BeFalse();
        path.IsVisible(9, 9, graphics).Should().BeTrue();
        path.IsVisible(new Point(29, 29), graphics).Should().BeFalse();
    }

    [Fact]
    public void IsVisible_GraphicsTranslateTransform_DoesNotChangeResult()
    {
        // Scenario: a translation moves the point and the path together, so inclusion matches the
        // results without a Graphics, even when the translated point lies outside the bitmap.
        using GraphicsPath path = CreateSquare();
        using Bitmap bitmap = new(40, 40);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.TranslateTransform(100, 100);

        path.IsVisible(9.4f, 9.4f, graphics).Should().BeFalse();
        path.IsVisible(9.5f, 9.5f, graphics).Should().BeTrue();
        path.IsVisible(29.4f, 29.4f, graphics).Should().BeTrue();
        path.IsVisible(29.5f, 29.5f, graphics).Should().BeFalse();
    }

    [Fact]
    public void IsVisibleAndIsOutlineVisible_GraphicsClip_IsIgnored()
    {
        // Scenario: the Graphics clip region does not restrict path hit testing; points outside the
        // clip are still reported as visible when they are on the path.
        using GraphicsPath square = CreateSquare();
        using GraphicsPath line = CreateHorizontalLine();
        using Bitmap bitmap = new(40, 40);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SetClip(new Rectangle(0, 0, 5, 5));

        square.IsVisible(20, 20, graphics).Should().BeTrue();
        square.IsVisible(new Point(29, 29), graphics).Should().BeTrue();
        square.IsVisible(35, 35, graphics).Should().BeFalse();
        line.IsOutlineVisible(20, 20, Pens.Red, graphics).Should().BeTrue();
        line.IsOutlineVisible(new PointF(20, 22), Pens.Red, graphics).Should().BeFalse();
    }

    [Fact]
    public void IsOutlineVisible_GraphicsScaleTransform_ChangesDeviceRoundingBoundaries()
    {
        // Scenario: a Graphics scale transform scales the pen together with the path, so whole-unit
        // distances keep their results, but a fractional point near the outline edge resolves to a
        // finer device pixel and becomes visible only when the Graphics is used.
        using GraphicsPath path = CreateHorizontalLine();
        using Pen pen = new(Color.Red, 4.0f);
        using Bitmap bitmap = new(80, 80);
        using Graphics graphics = Graphics.FromImage(bitmap);

        path.IsOutlineVisible(20.0f, 21.6f, pen).Should().BeFalse();
        path.IsOutlineVisible(new PointF(20.0f, 21.6f), pen).Should().BeFalse();

        graphics.ScaleTransform(2.0f, 2.0f);

        path.IsOutlineVisible(20.0f, 21.6f, pen, graphics).Should().BeTrue();
        path.IsOutlineVisible(new PointF(20.0f, 21.6f), pen, graphics).Should().BeTrue();
        path.IsOutlineVisible(20, 21, pen, graphics).Should().BeTrue();
        path.IsOutlineVisible(new Point(20, 23), pen, graphics).Should().BeFalse();
        path.IsOutlineVisible(20.0f, 21.0f, pen, graphics).Should().BeTrue();
        path.IsOutlineVisible(new PointF(20.0f, 23.0f), pen, graphics).Should().BeFalse();
    }

    [Fact]
    public void IsOutlineVisible_NullPenWithGraphics_ThrowsArgumentNullException()
    {
        // Scenario: the overloads that take a Graphics also reject a null pen.
        using GraphicsPath path = CreateHorizontalLine();
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);

        ((Action)(() => path.IsOutlineVisible(1, 1, null!, graphics))).Should().Throw<ArgumentNullException>().WithParameterName("pen");
        ((Action)(() => path.IsOutlineVisible(new Point(1, 1), null!, graphics))).Should().Throw<ArgumentNullException>().WithParameterName("pen");
        ((Action)(() => path.IsOutlineVisible(1.0f, 1.0f, null!, graphics))).Should().Throw<ArgumentNullException>().WithParameterName("pen");
        ((Action)(() => path.IsOutlineVisible(new PointF(1, 1), null!, graphics))).Should().Throw<ArgumentNullException>().WithParameterName("pen");
    }

    [Fact]
    public void IsVisibleAndIsOutlineVisible_DisposedPath_ThrowsArgumentException()
    {
        // Scenario: once the path is disposed its native handle is released and GDI+ rejects the call.
        GraphicsPath path = CreateSquare();
        path.Dispose();
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);

        ((Action)(() => path.IsVisible(15, 15))).Should().Throw<ArgumentException>();
        ((Action)(() => path.IsVisible(new PointF(15, 15), graphics))).Should().Throw<ArgumentException>();
        ((Action)(() => path.IsOutlineVisible(10, 10, Pens.Red))).Should().Throw<ArgumentException>();
        ((Action)(() => path.IsOutlineVisible(new PointF(10, 10), Pens.Red, graphics))).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void IsOutlineVisible_DisposedPen_ThrowsArgumentException()
    {
        // Scenario: a disposed pen has no native pen, which GDI+ rejects as an invalid parameter.
        using GraphicsPath path = CreateHorizontalLine();
        Pen pen = new(Color.Red, 1.0f);
        pen.Dispose();

        ((Action)(() => path.IsOutlineVisible(20, 20, pen))).Should().Throw<ArgumentException>();
        ((Action)(() => path.IsOutlineVisible(new PointF(20, 20), pen))).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void IsVisibleAndIsOutlineVisible_DisposedGraphics_BehavesAsIfNoGraphics()
    {
        // Scenario: a disposed Graphics no longer has a native handle, so the call falls back to the
        // behavior without a Graphics and its transform no longer affects the result.
        using GraphicsPath square = CreateSquare();
        using GraphicsPath line = CreateHorizontalLine();
        using Bitmap bitmap = new(80, 80);
        Graphics graphics = Graphics.FromImage(bitmap);
        graphics.ScaleTransform(2.0f, 2.0f);

        square.IsVisible(9.6f, 9.6f, graphics).Should().BeFalse();

        graphics.Dispose();

        square.IsVisible(9.6f, 9.6f, graphics).Should().BeTrue();
        square.IsVisible(new Point(5, 5), graphics).Should().BeFalse();
        line.IsOutlineVisible(20, 20, Pens.Red, graphics).Should().BeTrue();
        line.IsOutlineVisible(new PointF(20, 22), Pens.Red, graphics).Should().BeFalse();
    }
}
