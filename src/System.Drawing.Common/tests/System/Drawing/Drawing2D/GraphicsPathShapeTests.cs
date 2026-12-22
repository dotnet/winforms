// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

/// <summary>
///  Verifies geometry and figure boundaries when adding shapes to a graphics path.
/// </summary>
public class GraphicsPathShapeTests
{
    private const float Precision = 0.001f;
    private const float Kappa = 0.55228475f;
    private const byte Start = (byte)PathPointType.Start;
    private const byte Line = (byte)PathPointType.Line;
    private const byte Bezier = (byte)PathPointType.Bezier;
    private const byte Close = (byte)PathPointType.CloseSubpath;

    // Scenario: A single fractional rectangle retains its corners and starts a closed figure after an open line.
    [Fact]
    public void AddRectangle_Float_PreservesFractionalCorners()
    {
        using GraphicsPath path = new();
        path.AddLine(0, 0, 1, 1);
        path.AddRectangle(new RectangleF(-2.5f, -1.25f, 5.25f, 3.75f));

        PointF[] expected =
        [
            new(0, 0), new(1, 1), new(-2.5f, -1.25f), new(2.75f, -1.25f), new(2.75f, 2.5f), new(-2.5f, 2.5f)
        ];
        AssertShape(path, expected, [Start, Line, Start, Line, Line, Line | Close], new(-2.5f, -1.25f, 5.25f, 3.75f));
    }

    // Scenario: The integer batch skips rectangles with nonpositive dimensions and closes the remaining figures in order.
    [Theory]
    [InlineData(false)]
#if NET9_0_OR_GREATER
    [InlineData(true)]
#endif
    public void AddRectangles_Integer_ClosesValidRectangles(bool useSpan)
    {
        Rectangle[] rectangles =
        [
            new(-8, -5, 3, 2),
            new(-200, -200, 0, 200),
            new(-200, -200, 200, 0),
            new(-200, -200, -1, 200),
            new(-200, -200, 200, -1),
            new(10, 4, 131072, 9)
        ];

        using GraphicsPath path = new();
#if NET9_0_OR_GREATER
        if (useSpan)
        {
            Rectangle[] padded = [new(-300, -300, 10, 10), .. rectangles, new(200000, 200000, 10, 10)];
            path.AddRectangles(padded.AsSpan(1, rectangles.Length));
        }
        else
#endif
        {
            path.AddRectangles(rectangles);
        }

        PointF[] expected =
        [
            new(-8, -5), new(-5, -5), new(-5, -3), new(-8, -3),
            new(10, 4), new(131082, 4), new(131082, 13), new(10, 13)
        ];
        AssertShape(path, expected, [Start, Line, Line, Line | Close, Start, Line, Line, Line | Close], new(-8, -5, 131090, 18));
    }

    // Scenario: The float batch retains fractional corners while omitting rectangles with nonpositive dimensions.
    [Theory]
    [InlineData(false)]
#if NET9_0_OR_GREATER
    [InlineData(true)]
#endif
    public void AddRectangles_Float_ClosesValidRectangles(bool useSpan)
    {
        RectangleF[] rectangles =
        [
            new(-8.5f, -5.25f, 3.25f, 2.5f),
            new(-200, -200, 0, 200),
            new(-200, -200, 200, 0),
            new(-200, -200, -0.5f, 200),
            new(-200, -200, 200, -0.5f),
            new(10.25f, 4.5f, 131072, 9.25f)
        ];

        using GraphicsPath path = new();
#if NET9_0_OR_GREATER
        if (useSpan)
        {
            RectangleF[] padded = [new(-300, -300, 10, 10), .. rectangles, new(200000, 200000, 10, 10)];
            path.AddRectangles(padded.AsSpan(1, rectangles.Length));
        }
        else
#endif
        {
            path.AddRectangles(rectangles);
        }

        PointF[] expected =
        [
            new(-8.5f, -5.25f), new(-5.25f, -5.25f), new(-5.25f, -2.75f), new(-8.5f, -2.75f),
            new(10.25f, 4.5f), new(131082.25f, 4.5f), new(131082.25f, 13.75f), new(10.25f, 13.75f)
        ];
        AssertShape(path, expected, [Start, Line, Line, Line | Close, Start, Line, Line, Line | Close], new(-8.5f, -5.25f, 131090.75f, 19));
    }

    // Scenario: An empty rectangle batch is rejected without disturbing the existing figure.
    [Theory]
    [InlineData(false)]
#if NET9_0_OR_GREATER
    [InlineData(true)]
#endif
    public void AddRectangles_Empty_ThrowsWithoutChangingPath(bool useSpan)
    {
        using GraphicsPath path = new();
        path.AddLine(0, 0, 1, 1);

#if NET9_0_OR_GREATER
        if (useSpan)
        {
            AssertExtensions.Throws<ArgumentException>(null, () => path.AddRectangles(ReadOnlySpan<Rectangle>.Empty));
            AssertExtensions.Throws<ArgumentException>(null, () => path.AddRectangles(ReadOnlySpan<RectangleF>.Empty));
        }
        else
#endif
        {
            AssertExtensions.Throws<ArgumentException>(null, () => path.AddRectangles(Array.Empty<Rectangle>()));
            AssertExtensions.Throws<ArgumentException>(null, () => path.AddRectangles(Array.Empty<RectangleF>()));
        }

        AssertShape(path, [new(0, 0), new(1, 1)], [Start, Line], new(0, 0, 1, 1));
    }

    // Scenario: Both float ellipse overloads preserve fractional extrema and close one cubic figure.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AddEllipse_Float_PreservesFractionalExtrema(bool useRectangle)
    {
        using GraphicsPath path = new();
        RectangleF bounds = new(-5.5f, 2.25f, 8.5f, 3.5f);
        if (useRectangle)
        {
            path.AddEllipse(bounds);
        }
        else
        {
            path.AddEllipse(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        }

        byte[] expectedTypes =
            [Start, Bezier, Bezier, Bezier, Bezier, Bezier, Bezier, Bezier, Bezier, Bezier, Bezier, Bezier, Bezier | Close];
        Assert.Equal(expectedTypes, path.PathTypes);
        PointF[] points = path.PathPoints;
        const float ControlX = 4.25f * Kappa;
        const float ControlY = 1.75f * Kappa;
        PointF[] expected =
        [
            new(3, 4), new(3, 4 + ControlY), new(-1.25f + ControlX, 5.75f), new(-1.25f, 5.75f),
            new(-1.25f - ControlX, 5.75f), new(-5.5f, 4 + ControlY), new(-5.5f, 4),
            new(-5.5f, 4 - ControlY), new(-1.25f - ControlX, 2.25f), new(-1.25f, 2.25f),
            new(-1.25f + ControlX, 2.25f), new(3, 4 - ControlY), new(3, 4)
        ];
        points.Should().BeApproximatelyEquivalentTo(expected, Precision);
        path.GetBounds().Should().BeApproximately(bounds, Precision);
    }

    // Scenario: A negative sweep traces the upper-right quadrant and closes back to the center.
    [Fact]
    public void AddPie_Float_NegativeSweep()
    {
        using GraphicsPath path = new();
        path.AddPie(-4.5f, -1.25f, 8, 4, startAngle: 0, sweepAngle: -90);

        PointF[] expected =
        [
            new(-0.5f, 0.75f), new(3.5f, 0.75f), new(3.5f, 0.75f - (2 * Kappa)),
            new(-0.5f + (4 * Kappa), -1.25f), new(-0.5f, -1.25f)
        ];
        PointF[] points = path.PathPoints;
        byte[] types = path.PathTypes;
        Assert.Equal(new byte[] { Start, Line }, types[..2]);
        points[..expected.Length].Should().BeApproximatelyEquivalentTo(expected, Precision);
        AssertArcSequence(points, types, firstControl: 2, expectedArcs: 1, expectedLines: 0);
        path.GetBounds().Should().BeApproximately(new(-0.5f, -1.25f, 4, 2), Precision);
    }

#if NET9_0_OR_GREATER
    // Scenario: A sliced integer polygon span excludes surrounding points and closes the supplied triangle.
    [Fact]
    public void AddPolygon_IntegerSpan_UsesOnlySlice()
    {
        Point[] points = [new(-100, -100), new(-3, 2), new(7, 4), new(1, 9), new(100, 100)];
        using GraphicsPath path = new();
        path.AddPolygon(points.AsSpan(1, 3));

        AssertShape(path, [new(-3, 2), new(7, 4), new(1, 9)], [Start, Line, Line | Close], new(-3, 2, 10, 7));
    }

    // Scenario: A sliced float polygon span preserves fractional vertices and closes the supplied triangle.
    [Fact]
    public void AddPolygon_FloatSpan_UsesOnlySlice()
    {
        PointF[] points = [new(-100, -100), new(-3.5f, 2.25f), new(7.5f, 4), new(1, 9.75f), new(100, 100)];
        using GraphicsPath path = new();
        path.AddPolygon(points.AsSpan(1, 3));

        AssertShape(path, [new(-3.5f, 2.25f), new(7.5f, 4), new(1, 9.75f)], [Start, Line, Line | Close], new(-3.5f, 2.25f, 11, 7.5f));
    }

    // Scenario: A polygon span with fewer than three vertices is rejected based on slice length, not array length.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void AddPolygon_ShortSpan_ThrowsWithoutChangingPath(int length)
    {
        Point[] points = [new(0, 0), new(1, 0), new(1, 1)];
        PointF[] floatPoints = [new(0, 0), new(1, 0), new(1, 1)];
        using GraphicsPath path = new();
        path.AddLine(0, 0, 1, 1);

        AssertExtensions.Throws<ArgumentException>(null, () => path.AddPolygon(points.AsSpan(1, length)));
        AssertExtensions.Throws<ArgumentException>(null, () => path.AddPolygon(floatPoints.AsSpan(1, length)));
        AssertShape(path, [new(0, 0), new(1, 1)], [Start, Line], new(0, 0, 1, 1));
    }

    // Scenario: Integer rounded corners form four cubic arcs in a new closed figure without closing the preceding line.
    [Fact]
    public void AddRoundedRectangle_Integer_StartsAndClosesSeparateFigure()
    {
        using GraphicsPath path = new();
        path.AddLine(1, 2, 3, 4);
        path.AddRoundedRectangle(new Rectangle(-8, -6, 14, 10), new Size(6, 4));

        AssertRoundedFigure(path, new(-8, -6, 14, 10), precedingLine: true);
        PointF[] points = path.PathPoints;
        PointF[] firstCornerEndpoints = [points[2], points[5]];
        PointF[] expectedEndpoints = [new(3, -6), new(6, -4)];
        firstCornerEndpoints.Should().BeApproximatelyEquivalentTo(expectedEndpoints, Precision);
    }

    // Scenario: Oversized fractional corner arcs retain their supplied dimensions instead of being clamped.
    [Fact]
    public void AddRoundedRectangle_Float_OversizedRadius()
    {
        using GraphicsPath path = new();
        path.AddRoundedRectangle(new RectangleF(10.5f, 20.25f, 12, 8), new SizeF(32.5f, 24.5f));

        AssertRoundedFigure(path, new(6.25f, 16, 20.5f, 16.5f));
        PointF[] points = path.PathPoints;
        PointF[] endpoints = [points[0], points[^1]];
        PointF[] expectedEndpoints = [new(6.25f, 20.25f), new(26.75f, 20.25f)];
        endpoints.Should().BeApproximatelyEquivalentTo(expectedEndpoints, Precision);
    }

    // Scenario: Zero or negative width or height on a corner is rejected without adding any geometry.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 4)]
    [InlineData(6, 0)]
    [InlineData(-1, 4)]
    [InlineData(6, -1)]
    public void AddRoundedRectangle_NonpositiveRadius_ThrowsWithoutAddingGeometry(int width, int height)
    {
        using GraphicsPath integerPath = new();
        using GraphicsPath floatPath = new();
        AssertExtensions.Throws<ArgumentException>(
            null, () => integerPath.AddRoundedRectangle(new Rectangle(2, 3, 14, 10), new Size(width, height)));
        AssertExtensions.Throws<ArgumentException>(
            null, () => floatPath.AddRoundedRectangle(new RectangleF(2.5f, 3.25f, 14, 10), new SizeF(width, height)));

        Assert.Equal(0, integerPath.PointCount);
        Assert.Equal(0, floatPath.PointCount);
    }

    private static void AssertRoundedFigure(GraphicsPath path, RectangleF expectedBounds, bool precedingLine = false)
    {
        byte[] types = path.PathTypes;
        int start = precedingLine ? 2 : 0;
        if (precedingLine)
        {
            Assert.Equal(new byte[] { Start, Line }, types[..start]);
        }

        Assert.Equal(Start, types[start]);
        AssertArcSequence(path.PathPoints, types, firstControl: start + 1, expectedArcs: 4, expectedLines: 3);
        path.GetBounds().Should().BeApproximately(expectedBounds, Precision);
    }
#endif

    private static void AssertArcSequence(
        PointF[] points, byte[] types, int firstControl, int expectedArcs, int expectedLines)
    {
        Assert.Equal(points.Length, types.Length);
        Assert.Equal((byte)(Bezier | Close), types[^1]);
        int arcs = 0;
        int lines = 0;
        for (int i = firstControl; i < types.Length;)
        {
            if (types[i] == Line)
            {
                lines++;
                i++;
                continue;
            }

            Assert.True(i <= types.Length - 3, "A cubic curve needs two control points and an endpoint.");
            Assert.Equal(Bezier, types[i]);
            Assert.Equal(Bezier, types[i + 1]);
            Assert.Equal(i + 2 == types.Length - 1 ? (byte)(Bezier | Close) : Bezier, types[i + 2]);

            // GDI+ can append a zero-length cubic at a quadrant boundary.
            PointF start = points[i - 1];
            if (!Near(start, points[i]) || !Near(start, points[i + 1]) || !Near(start, points[i + 2]))
            {
                arcs++;
            }

            i += 3;
        }

        Assert.Equal(expectedArcs, arcs);
        Assert.Equal(expectedLines, lines);

        static bool Near(PointF first, PointF second)
            => MathF.Abs(first.X - second.X) <= Precision && MathF.Abs(first.Y - second.Y) <= Precision;
    }

    private static void AssertShape(GraphicsPath path, PointF[] points, byte[] types, RectangleF bounds)
    {
        Assert.Equal(types, path.PathTypes);
        path.PathPoints.Should().BeApproximatelyEquivalentTo(points, Precision);
        path.GetBounds().Should().BeApproximately(bounds, Precision);
    }
}
