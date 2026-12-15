// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class GraphicsPathSegmentTests
{
    private const float Precision = 0.001f;

    // 50 * 4 / 3 * (sqrt(2) - 1): the control point offset GDI+ uses for a quarter arc of radius 50.
    private const float Kappa50 = 27.614237f;

    private const byte Start = (byte)PathPointType.Start;
    private const byte Line = (byte)PathPointType.Line;
    private const byte Bezier = (byte)PathPointType.Bezier3;
    private const byte ClosedBezier = (byte)(PathPointType.Bezier3 | PathPointType.CloseSubpath);

    [Fact]
    public void AddLine_AfterSegmentEndingElsewhere_ConnectsWithLine()
    {
        // A line that does not start at the current end point is joined to the figure by an
        // implicit connecting line, for both the integer and float overloads.
        using GraphicsPath integerPath = new();
        integerPath.AddLine(0, 0, 10, 0);
        integerPath.AddLine(new Point(20, 5), new Point(30, 5));

        using GraphicsPath floatPath = new();
        floatPath.AddLine(0f, 0f, 10f, 0f);
        floatPath.AddLine(new PointF(20f, 5f), new PointF(30f, 5f));

        PointF[] expectedPoints = [new(0, 0), new(10, 0), new(20, 5), new(30, 5)];
        AssertPath(integerPath, expectedPoints, [Start, Line, Line, Line], new(0, 0, 30, 5));
        AssertPath(floatPath, expectedPoints, [Start, Line, Line, Line], new(0, 0, 30, 5));
    }

    [Fact]
    public void AddLines_ReadOnlySpan_UsesOnlySpanPoints()
    {
        // Span overloads must consume exactly the sliced points, not the backing array.
        PointF[] floatPoints = [new(0, 0), new(1, 1), new(2, 4), new(3, 9), new(99, 99)];
        Point[] integerPoints = [new(0, 0), new(1, 1), new(2, 4), new(3, 9), new(99, 99)];

        using GraphicsPath floatPath = new();
        floatPath.AddLines(floatPoints.AsSpan(1, 3));

        using GraphicsPath integerPath = new();
        integerPath.AddLines((ReadOnlySpan<Point>)integerPoints.AsSpan(1, 3));

        PointF[] expectedPoints = [new(1, 1), new(2, 4), new(3, 9)];
        AssertPath(floatPath, expectedPoints, [Start, Line, Line], new(1, 1, 2, 8));
        AssertPath(integerPath, expectedPoints, [Start, Line, Line], new(1, 1, 2, 8));
    }

    [Fact]
    public void AddLines_EmptyReadOnlySpan_ThrowsArgumentException()
    {
        // An empty span is rejected before reaching GDI+, matching the empty-array overloads.
        using GraphicsPath path = new();
        AssertExtensions.Throws<ArgumentException>("points", null, () => path.AddLines(ReadOnlySpan<PointF>.Empty));
        AssertExtensions.Throws<ArgumentException>("points", null, () => path.AddLines(ReadOnlySpan<Point>.Empty));
        path.PointCount.Should().Be(0);
    }

    public static TheoryData<Rectangle, float, float, PointF[], RectangleF> AddArc_QuarterEllipse_TestData() => new()
    {
        {
            new(0, 0, 100, 100), 0f, 90f,
            [new(100, 50), new(100, 50 + Kappa50), new(50 + Kappa50, 100), new(50, 100)],
            new(50, 50, 50, 50)
        },
        {
            new(0, 0, 100, 100), 90f, -90f,
            [new(50, 100), new(50 + Kappa50, 100), new(100, 50 + Kappa50), new(100, 50)],
            new(50, 50, 50, 50)
        },
        {
            new(0, 0, 100, 100), 180f, 90f,
            [new(0, 50), new(0, 50 - Kappa50), new(50 - Kappa50, 0), new(50, 0)],
            new(0, 0, 50, 50)
        },
        {
            // Unequal origin and radii (center 110, 70; radii 100 and 50) expose swapped coordinates.
            new(10, 20, 200, 100), 0f, 90f,
            [new(210, 70), new(210, 70 + Kappa50), new(110 + 2 * Kappa50, 120), new(110, 120)],
            new(110, 70, 100, 50)
        },
        {
            new(10, 20, 200, 100), 90f, -90f,
            [new(110, 120), new(110 + 2 * Kappa50, 120), new(210, 70 + Kappa50), new(210, 70)],
            new(110, 70, 100, 50)
        },
    };

    [Theory]
    [MemberData(nameof(AddArc_QuarterEllipse_TestData))]
    public void AddArc_QuarterEllipse_AllOverloadsProduceExpectedBezier(
        Rectangle bounds,
        float startAngle,
        float sweepAngle,
        PointF[] expectedPoints,
        RectangleF expectedBounds)
    {
        // A 90 degree arc of an ellipse is a single cubic Bezier. Clockwise and counterclockwise
        // sweeps and every overload must produce the same end points, control points and bounds.
        using GraphicsPath integerPath = new();
        integerPath.AddArc(bounds.X, bounds.Y, bounds.Width, bounds.Height, startAngle, sweepAngle);
        using GraphicsPath floatPath = new();
        floatPath.AddArc((float)bounds.X, bounds.Y, bounds.Width, bounds.Height, startAngle, sweepAngle);
        using GraphicsPath rectanglePath = new();
        rectanglePath.AddArc(bounds, startAngle, sweepAngle);
        using GraphicsPath rectangleFPath = new();
        rectangleFPath.AddArc((RectangleF)bounds, startAngle, sweepAngle);

        foreach (GraphicsPath path in (ReadOnlySpan<GraphicsPath>)[integerPath, floatPath, rectanglePath, rectangleFPath])
        {
            AssertPath(path, expectedPoints, [Start, Bezier, Bezier, Bezier], expectedBounds);
        }
    }

    [Theory]
    [InlineData(360f)]
    [InlineData(-360f)]
    [InlineData(720f)]
    public void AddArc_FullOrLargerSweep_ProducesClosedFullEllipse(float sweepAngle)
    {
        // Sweeps of a full turn or more, in either direction, produce four Bezier segments covering
        // the whole ellipse that start and end at the start angle, and GDI+ closes the figure.
        using GraphicsPath path = new();
        path.AddArc(0f, 0f, 100f, 100f, 0f, sweepAngle);

        path.PointCount.Should().Be(13);
        path.PathTypes.Should().Equal([Start, .. Enumerable.Repeat(Bezier, 11), ClosedBezier]);
        path.PathPoints[0].Should().BeApproximately(new PointF(100, 50), Precision);
        path.PathPoints[^1].Should().BeApproximately(new PointF(100, 50), Precision);
        path.GetBounds().Should().BeApproximately(new RectangleF(0, 0, 100, 100), Precision);
    }

    [Fact]
    public void AddArc_ZeroSweep_AddsNoPoints()
    {
        // An arc with no sweep has no extent, so GDI+ adds nothing and does not fail.
        using GraphicsPath path = new();
        path.AddArc(0, 0, 100, 100, 45f, 0f);
        path.AddArc(new RectangleF(0, 0, 100, 100), 45f, 0f);
        path.PointCount.Should().Be(0);
    }

    [Fact]
    public void AddArc_AfterSegmentEndingElsewhere_ConnectsWithLine()
    {
        // The arc start point is joined to the existing figure with a line segment.
        using GraphicsPath path = new();
        path.AddLine(0, 0, 10, 0);
        path.AddArc(new Rectangle(0, 0, 100, 100), 0f, 90f);

        AssertPath(
            path,
            [new(0, 0), new(10, 0), new(100, 50), new(100, 50 + Kappa50), new(50 + Kappa50, 100), new(50, 100)],
            [Start, Line, Line, Bezier, Bezier, Bezier],
            new(0, 0, 100, 100));
    }

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(10, -1)]
    public void AddArc_NegativeWidthOrHeight_ThrowsArgumentException(int width, int height)
    {
        // Negative bounding rectangle sizes are rejected like zero sizes, without changing the path.
        using GraphicsPath path = new();
        AssertExtensions.Throws<ArgumentException>(null, () => path.AddArc(0, 0, width, height, 0f, 90f));
        AssertExtensions.Throws<ArgumentException>(null, () => path.AddArc(new RectangleF(0, 0, width, height), 0f, 90f));
        path.PointCount.Should().Be(0);
    }

    [Fact]
    public void AddBezier_AfterSegmentEndingElsewhere_ConnectsWithLine()
    {
        // A Bezier that does not start at the current end point is joined with a line segment.
        using GraphicsPath integerPath = new();
        integerPath.AddLine(0, 0, 10, 0);
        integerPath.AddBezier(20, 0, 30, 10, 40, 10, 50, 0);

        using GraphicsPath floatPath = new();
        floatPath.AddLine(0f, 0f, 10f, 0f);
        floatPath.AddBezier(new PointF(20, 0), new PointF(30, 10), new PointF(40, 10), new PointF(50, 0));

        PointF[] expectedPoints = [new(0, 0), new(10, 0), new(20, 0), new(30, 10), new(40, 10), new(50, 0)];
        byte[] expectedTypes = [Start, Line, Line, Bezier, Bezier, Bezier];
        AssertPath(integerPath, expectedPoints, expectedTypes, new(0, 0, 50, 10));
        AssertPath(floatPath, expectedPoints, expectedTypes, new(0, 0, 50, 10));
    }

    [Fact]
    public void AddBeziers_MultipleSegments_AllOverloadsProduceConnectedBeziers()
    {
        // Seven points describe two cubic Beziers sharing the middle end point. The array and span
        // overloads for integer and float points must keep every point and mark each as a Bezier.
        Point[] integerPoints = [new(0, 0), new(10, 0), new(20, 10), new(30, 10), new(40, 10), new(50, 20), new(60, 20)];
        PointF[] floatPoints = [new(0, 0), new(10, 0), new(20, 10), new(30, 10), new(40, 10), new(50, 20), new(60, 20)];

        using GraphicsPath integerArrayPath = new();
        integerArrayPath.AddBeziers(integerPoints);
        using GraphicsPath floatArrayPath = new();
        floatArrayPath.AddBeziers(floatPoints);
        using GraphicsPath integerSpanPath = new();
        integerSpanPath.AddBeziers((ReadOnlySpan<Point>)integerPoints);
        using GraphicsPath floatSpanPath = new();
        floatSpanPath.AddBeziers((ReadOnlySpan<PointF>)floatPoints);

        byte[] expectedTypes = [Start, Bezier, Bezier, Bezier, Bezier, Bezier, Bezier];
        foreach (GraphicsPath path in (ReadOnlySpan<GraphicsPath>)[integerArrayPath, floatArrayPath, integerSpanPath, floatSpanPath])
        {
            AssertPath(path, floatPoints, expectedTypes, new(0, 0, 60, 20));
        }
    }

    [Fact]
    public void AddBeziers_ReadOnlySpan_UsesOnlySpanPoints()
    {
        // Span overloads must consume exactly the sliced points, not the backing array.
        PointF[] floatPoints = [new(99, 99), new(0, 0), new(1, 2), new(3, 2), new(4, 0), new(99, 99)];
        Point[] integerPoints = [new(99, 99), new(0, 0), new(1, 2), new(3, 2), new(4, 0), new(99, 99)];

        using GraphicsPath floatPath = new();
        floatPath.AddBeziers(floatPoints.AsSpan(1, 4));
        using GraphicsPath integerPath = new();
        integerPath.AddBeziers((ReadOnlySpan<Point>)integerPoints.AsSpan(1, 4));

        PointF[] expectedPoints = [new(0, 0), new(1, 2), new(3, 2), new(4, 0)];
        AssertPath(floatPath, expectedPoints, [Start, Bezier, Bezier, Bezier], new(0, 0, 4, 2));
        AssertPath(integerPath, expectedPoints, [Start, Bezier, Bezier, Bezier], new(0, 0, 4, 2));
    }

    public static TheoryData<Point[]> AddBeziers_InvalidIntegerPointsLength_TestData() => new()
    {
        new Point[] { new(1, 1) },
        new Point[] { new(1, 1), new(2, 2) },
        new Point[] { new(1, 1), new(2, 2), new(3, 3) },
        new Point[] { new(1, 1), new(2, 2), new(3, 3), new(4, 4), new(5, 5) },
    };

    [Theory]
    [MemberData(nameof(AddBeziers_InvalidIntegerPointsLength_TestData))]
    public void AddBeziers_InvalidIntegerPointsLength_ThrowsArgumentException(Point[] points)
    {
        // Integer Bezier point lists must contain 3n + 1 points; other non-empty lengths are rejected
        // and leave the path unchanged.
        using GraphicsPath path = new();
        AssertExtensions.Throws<ArgumentException>(null, () => path.AddBeziers(points));
        AssertExtensions.Throws<ArgumentException>(null, () => path.AddBeziers((ReadOnlySpan<Point>)points));
        path.PointCount.Should().Be(0);
    }

    [Fact]
    public void AddBeziers_EmptyPoints_IntegerIgnoredFloatRejected()
    {
        // The integer overloads return early for an empty list, while the float overloads pass it to
        // GDI+, which rejects it. Neither changes the path.
        using GraphicsPath path = new();
        path.AddBeziers(Array.Empty<Point>());
        path.AddBeziers(ReadOnlySpan<Point>.Empty);
        path.PointCount.Should().Be(0);

        AssertExtensions.Throws<ArgumentException>(null, () => path.AddBeziers(Array.Empty<PointF>()));
        AssertExtensions.Throws<ArgumentException>(null, () => path.AddBeziers(ReadOnlySpan<PointF>.Empty));
        path.PointCount.Should().Be(0);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(3, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    [InlineData(0, 4)]
    public void AddCurve_OffsetAndSegments_MatchesSliceOfFullCurve(int offset, int numberOfSegments)
    {
        // A partial cardinal spline uses the neighbouring points outside the range for its tangents,
        // so it must equal the corresponding Bezier segments of the curve through all points.
        PointF[] floatPoints = [new(0, 0), new(10, 20), new(20, 0), new(30, 20), new(40, 0)];
        Point[] integerPoints = [new(0, 0), new(10, 20), new(20, 0), new(30, 20), new(40, 0)];

        using GraphicsPath fullCurve = new();
        fullCurve.AddCurve(floatPoints, 0.5f);
        PointF[] expectedPoints = fullCurve.PathPoints[(offset * 3)..((offset + numberOfSegments) * 3 + 1)];
        byte[] expectedTypes = [Start, .. Enumerable.Repeat(Bezier, numberOfSegments * 3)];

        using GraphicsPath floatPath = new();
        floatPath.AddCurve(floatPoints, offset, numberOfSegments, 0.5f);
        using GraphicsPath integerPath = new();
        integerPath.AddCurve(integerPoints, offset, numberOfSegments, 0.5f);

        floatPath.PathPoints.Should().BeApproximatelyEquivalentTo(expectedPoints, Precision);
        floatPath.PathTypes.Should().Equal(expectedTypes);
        integerPath.PathPoints.Should().BeApproximatelyEquivalentTo(expectedPoints, Precision);
        integerPath.PathTypes.Should().Equal(expectedTypes);
        Assert.Equal(floatPoints[offset], floatPath.PathPoints[0]);
        Assert.Equal(floatPoints[offset + numberOfSegments], floatPath.PathPoints[^1]);
    }

    public static TheoryData<float, PointF[]> AddCurve_Tension_TestData() => new()
    {
        // Zero tension degenerates to straight segments: each control point coincides with its vertex.
        { 0f, [new(0, 0), new(0, 0), new(10, 10), new(10, 10), new(10, 10), new(20, 0), new(20, 0)] },

        // Control points are offset from each vertex by tension / 3 of the chord between its neighbours.
        { 1f, [new(0, 0), new(10f / 3, 10f / 3), new(10f / 3, 10), new(10, 10), new(50f / 3, 10), new(50f / 3, 10f / 3), new(20, 0)] },
    };

    [Theory]
    [MemberData(nameof(AddCurve_Tension_TestData))]
    public void AddCurve_Tension_AllOverloadsProduceCardinalControlPoints(float tension, PointF[] expectedPoints)
    {
        // Every overload accepting a tension must honour it and produce the same cardinal spline
        // control points, path types and bounds.
        Point[] integerPoints = [new(0, 0), new(10, 10), new(20, 0)];
        PointF[] floatPoints = [new(0, 0), new(10, 10), new(20, 0)];

        using GraphicsPath floatArrayPath = new();
        floatArrayPath.AddCurve(floatPoints, tension);
        using GraphicsPath integerArrayPath = new();
        integerArrayPath.AddCurve(integerPoints, tension);
        using GraphicsPath floatOffsetPath = new();
        floatOffsetPath.AddCurve(floatPoints, 0, 2, tension);
        using GraphicsPath integerOffsetPath = new();
        integerOffsetPath.AddCurve(integerPoints, 0, 2, tension);
        using GraphicsPath floatSpanPath = new();
        floatSpanPath.AddCurve((ReadOnlySpan<PointF>)floatPoints, tension);
        using GraphicsPath integerSpanPath = new();
        integerSpanPath.AddCurve((ReadOnlySpan<Point>)integerPoints, tension);

        byte[] expectedTypes = [Start, Bezier, Bezier, Bezier, Bezier, Bezier, Bezier];
        foreach (GraphicsPath path in (ReadOnlySpan<GraphicsPath>)
            [floatArrayPath, integerArrayPath, floatOffsetPath, integerOffsetPath, floatSpanPath, integerSpanPath])
        {
            AssertPath(path, expectedPoints, expectedTypes, new(0, 0, 20, 10));
        }
    }

    [Fact]
    public void AddCurve_ReadOnlySpan_MatchesArrayOverloadsAndUsesOnlySpanPoints()
    {
        // The default-tension and explicit-tension span overloads must match the array overloads for
        // the same sliced points.
        PointF[] floatPoints = [new(99, 99), new(0, 0), new(10, 20), new(20, 0), new(99, 99)];
        Point[] integerPoints = [new(99, 99), new(0, 0), new(10, 20), new(20, 0), new(99, 99)];

        using GraphicsPath expected = new();
        expected.AddCurve(floatPoints[1..4]);
        PointF[] expectedPoints = expected.PathPoints;
        expectedPoints.Should().HaveCount(7);

        using GraphicsPath floatDefault = new();
        floatDefault.AddCurve(floatPoints.AsSpan(1, 3));
        using GraphicsPath floatTension = new();
        floatTension.AddCurve(floatPoints.AsSpan(1, 3), 0.5f);
        using GraphicsPath integerDefault = new();
        integerDefault.AddCurve((ReadOnlySpan<Point>)integerPoints.AsSpan(1, 3));
        using GraphicsPath integerTension = new();
        integerTension.AddCurve((ReadOnlySpan<Point>)integerPoints.AsSpan(1, 3), 0.5f);
        using GraphicsPath integerArray = new();
        integerArray.AddCurve(integerPoints[1..4]);

        foreach (GraphicsPath path in (ReadOnlySpan<GraphicsPath>)[floatDefault, floatTension, integerDefault, integerTension, integerArray])
        {
            path.PathPoints.Should().BeApproximatelyEquivalentTo(expectedPoints, Precision);
            path.PathTypes.Should().Equal(expected.PathTypes);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AddCurve_ReadOnlySpanTooFewPoints_ThrowsArgumentException(int length)
    {
        // A curve needs at least two points; shorter spans are rejected without changing the path.
        PointF[] floatPoints = [new(1, 1)];
        Point[] integerPoints = [new(1, 1)];

        using GraphicsPath path = new();
        AssertExtensions.Throws<ArgumentException>(null, () => path.AddCurve(floatPoints.AsSpan(0, length)));
        AssertExtensions.Throws<ArgumentException>(null, () => path.AddCurve(floatPoints.AsSpan(0, length), 0.5f));
        AssertExtensions.Throws<ArgumentException>(null, () => path.AddCurve((ReadOnlySpan<Point>)integerPoints.AsSpan(0, length)));
        AssertExtensions.Throws<ArgumentException>(null, () => path.AddCurve((ReadOnlySpan<Point>)integerPoints.AsSpan(0, length), 0.5f));
        path.PointCount.Should().Be(0);
    }

    [Fact]
    public void AddCurve_NegativeOffset_ThrowsArgumentException()
    {
        // Offsets before the start of the point array are rejected without changing the path.
        using GraphicsPath path = new();
        AssertExtensions.Throws<ArgumentException>(null, () => path.AddCurve([new PointF(0, 0), new PointF(1, 1), new PointF(2, 0)], -1, 1, 0.5f));
        AssertExtensions.Throws<ArgumentException>(null, () => path.AddCurve([new Point(0, 0), new Point(1, 1), new Point(2, 0)], -1, 1, 0.5f));
        path.PointCount.Should().Be(0);
    }

    [Fact]
    public void AddCurve_NullPointsWithOffset_ThrowsNullReferenceException()
    {
        // The offset overloads have no explicit null check; they fail reading the array length
        // before calling GDI+, unlike the other overloads that report an argument exception.
        using GraphicsPath path = new();
        Assert.Throws<NullReferenceException>(() => path.AddCurve((PointF[])null, 0, 1, 0.5f));
        Assert.Throws<NullReferenceException>(() => path.AddCurve((Point[])null, 0, 1, 0.5f));
        path.PointCount.Should().Be(0);
    }

    [Fact]
    public void AddCurve_AfterSegmentEndingElsewhere_ConnectsWithLine()
    {
        // A curve that does not start at the current end point is joined with a line segment.
        using GraphicsPath path = new();
        path.AddLine(0, 0, 10, 0);
        path.AddCurve([new Point(20, 0), new Point(30, 10), new Point(40, 0)], 0f);

        AssertPath(
            path,
            [new(0, 0), new(10, 0), new(20, 0), new(20, 0), new(30, 10), new(30, 10), new(30, 10), new(40, 0), new(40, 0)],
            [Start, Line, Line, Bezier, Bezier, Bezier, Bezier, Bezier, Bezier],
            new(0, 0, 40, 10));
    }

    public static TheoryData<float, PointF[], RectangleF> AddClosedCurve_Tension_TestData() => new()
    {
        // Zero tension runs straight through each vertex and back to the first.
        {
            0f,
            [
                new(0, 0), new(0, 0), new(10, 0), new(10, 0), new(10, 0), new(10, 10),
                new(10, 10), new(10, 10), new(0, 0), new(0, 0)
            ],
            new(0, 0, 10, 10)
        },

        // Control points are offset from each vertex by tension / 3 of the chord between its
        // neighbours, wrapping around the closed figure; bounds include the control points.
        {
            1f,
            [
                new(0, 0), new(0, -10f / 3), new(20f / 3, -10f / 3), new(10, 0), new(40f / 3, 10f / 3), new(40f / 3, 10),
                new(10, 10), new(20f / 3, 10), new(0, 10f / 3), new(0, 0)
            ],
            new(0, -10f / 3, 40f / 3, 40f / 3)
        },
    };

    [Theory]
    [MemberData(nameof(AddClosedCurve_Tension_TestData))]
    public void AddClosedCurve_Tension_AllOverloadsProduceClosedFigure(float tension, PointF[] expectedPoints, RectangleF expectedBounds)
    {
        // The closed spline returns to the first vertex and its last point is flagged as closing the
        // figure. Every overload accepting a tension must honour it and agree.
        Point[] integerPoints = [new(0, 0), new(10, 0), new(10, 10)];
        PointF[] floatPoints = [new(0, 0), new(10, 0), new(10, 10)];

        using GraphicsPath floatArrayPath = new();
        floatArrayPath.AddClosedCurve(floatPoints, tension);
        using GraphicsPath integerArrayPath = new();
        integerArrayPath.AddClosedCurve(integerPoints, tension);
        using GraphicsPath floatSpanPath = new();
        floatSpanPath.AddClosedCurve((ReadOnlySpan<PointF>)floatPoints, tension);
        using GraphicsPath integerSpanPath = new();
        integerSpanPath.AddClosedCurve((ReadOnlySpan<Point>)integerPoints, tension);

        byte[] expectedTypes = [Start, Bezier, Bezier, Bezier, Bezier, Bezier, Bezier, Bezier, Bezier, ClosedBezier];
        foreach (GraphicsPath path in (ReadOnlySpan<GraphicsPath>)[floatArrayPath, integerArrayPath, floatSpanPath, integerSpanPath])
        {
            AssertPath(path, expectedPoints, expectedTypes, expectedBounds);
        }
    }

    [Fact]
    public void AddClosedCurve_ReadOnlySpan_MatchesArrayOverloadsAndUsesOnlySpanPoints()
    {
        // The default-tension and explicit-tension span overloads must match the array overload for
        // the same sliced points.
        PointF[] floatPoints = [new(99, 99), new(0, 0), new(10, 0), new(10, 10), new(99, 99)];
        Point[] integerPoints = [new(99, 99), new(0, 0), new(10, 0), new(10, 10), new(99, 99)];

        using GraphicsPath expected = new();
        expected.AddClosedCurve(floatPoints[1..4]);
        expected.PointCount.Should().Be(10);

        using GraphicsPath floatDefault = new();
        floatDefault.AddClosedCurve(floatPoints.AsSpan(1, 3));
        using GraphicsPath floatTension = new();
        floatTension.AddClosedCurve(floatPoints.AsSpan(1, 3), 0.5f);
        using GraphicsPath integerDefault = new();
        integerDefault.AddClosedCurve((ReadOnlySpan<Point>)integerPoints.AsSpan(1, 3));
        using GraphicsPath integerTension = new();
        integerTension.AddClosedCurve((ReadOnlySpan<Point>)integerPoints.AsSpan(1, 3), 0.5f);

        foreach (GraphicsPath path in (ReadOnlySpan<GraphicsPath>)[floatDefault, floatTension, integerDefault, integerTension])
        {
            path.PathPoints.Should().BeApproximatelyEquivalentTo(expected.PathPoints, Precision);
            path.PathTypes.Should().Equal(expected.PathTypes);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void AddClosedCurve_ReadOnlySpanTooFewPoints_ThrowsArgumentException(int length)
    {
        // A closed curve needs at least three points; shorter spans are rejected without changing the path.
        PointF[] floatPoints = [new(1, 1), new(2, 2)];
        Point[] integerPoints = [new(1, 1), new(2, 2)];

        using GraphicsPath path = new();
        AssertExtensions.Throws<ArgumentException>(null, () => path.AddClosedCurve(floatPoints.AsSpan(0, length)));
        AssertExtensions.Throws<ArgumentException>(null, () => path.AddClosedCurve(floatPoints.AsSpan(0, length), 0.5f));
        AssertExtensions.Throws<ArgumentException>(null, () => path.AddClosedCurve((ReadOnlySpan<Point>)integerPoints.AsSpan(0, length)));
        AssertExtensions.Throws<ArgumentException>(null, () => path.AddClosedCurve((ReadOnlySpan<Point>)integerPoints.AsSpan(0, length), 0.5f));
        path.PointCount.Should().Be(0);
    }

    [Fact]
    public void AddClosedCurve_AfterOpenFigure_StartsNewFigure()
    {
        // A closed curve is always its own figure: it is not joined to the open figure before it.
        using GraphicsPath path = new();
        path.AddLine(0, 0, 10, 0);
        path.AddClosedCurve([new Point(20, 0), new Point(30, 0), new Point(30, 10)], 0f);

        path.PointCount.Should().Be(12);
        path.PathTypes.Should().Equal(
            [Start, Line, Start, Bezier, Bezier, Bezier, Bezier, Bezier, Bezier, Bezier, Bezier, ClosedBezier]);
        Assert.Equal(new PointF(10, 0), path.PathPoints[1]);
        Assert.Equal(new PointF(20, 0), path.PathPoints[2]);
        Assert.Equal(new PointF(20, 0), path.PathPoints[^1]);
    }

    private static void AssertPath(GraphicsPath path, PointF[] expectedPoints, byte[] expectedTypes, RectangleF expectedBounds)
    {
        path.PointCount.Should().Be(expectedPoints.Length);
        path.PathPoints.Should().BeApproximatelyEquivalentTo(expectedPoints, Precision);
        path.PathTypes.Should().Equal(expectedTypes);
        path.GetBounds().Should().BeApproximately(expectedBounds, Precision);
    }
}
