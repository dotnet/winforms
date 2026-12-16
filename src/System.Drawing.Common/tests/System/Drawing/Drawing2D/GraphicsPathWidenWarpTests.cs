// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.InteropServices;

namespace System.Drawing.Drawing2D.Tests;

public class GraphicsPathWidenWarpTests
{
    private const float Delta = 0.001f;

    // GDI+ path point type values.
    private const byte Start = 0;
    private const byte Line = 1;
    private const byte Bezier = 3;
    private const byte CloseSubpath = 0x80;

    // 100 x 100 source rectangle matching the square built by CreateSquareWithCenter.
    private static readonly RectangleF s_sourceRect = new(0, 0, 100, 100);

    // Trapezoid: top edge 0..100 at y = 0, bottom edge 20..80 at y = 50. Not a parallelogram, so perspective and
    // bilinear warps disagree for interior points.
    private static readonly PointF[] s_trapezoid = [new(0, 0), new(100, 0), new(20, 50), new(80, 50)];

    public static TheoryData<LineCap, RectangleF, int> Widen_LineCap_TestData() => new()
    {
        { LineCap.Flat, new RectangleF(10, 8, 20, 4), 4 },
        { LineCap.Square, new RectangleF(8, 8, 24, 4), 4 },
        { LineCap.Triangle, new RectangleF(8, 8, 24, 4), 7 },
        { LineCap.Round, new RectangleF(8, 8, 24, 4), 15 },
    };

    [Theory]
    [MemberData(nameof(Widen_LineCap_TestData))]
    public void Widen_LineCap_ExtendsOutlineByHalfPenWidthExceptFlat(LineCap cap, RectangleF expectedBounds, int expectedCount)
    {
        // Widening a horizontal 20 unit line with a 4 unit pen: a flat cap stops at the endpoints, while square,
        // triangle and round caps extend the outline by half the pen width past each endpoint.
        using GraphicsPath path = new();
        path.AddLine(10, 10, 30, 10);
        using Pen pen = new(Color.Black, 4) { StartCap = cap, EndCap = cap };

        path.Widen(pen);

        path.PointCount.Should().Be(expectedCount);
        path.GetBounds().Should().BeApproximately(expectedBounds, Delta);
        path.PathTypes[^1].Should().Be(cap == LineCap.Round ? (byte)(Bezier | CloseSubpath) : (byte)(Line | CloseSubpath));
    }

    [Fact]
    public void Widen_TriangleCap_AddsTipsOnLineAxis()
    {
        // A triangle cap adds a single point half a pen width beyond each endpoint, on the line's axis.
        using GraphicsPath path = new();
        path.AddLine(10, 10, 30, 10);
        using Pen pen = new(Color.Black, 4) { StartCap = LineCap.Triangle, EndCap = LineCap.Triangle };

        path.Widen(pen);

        path.PathPoints.Should().BeApproximatelyEquivalentTo(
            [new(10, 8), new(30, 8), new(32, 10), new(30, 12), new(10, 12), new(8, 10), new(10, 8)],
            Delta);
        path.PathTypes.Should().Equal(Start, Line, Line, Line, Line, Line, Line | CloseSubpath);
    }

    [Theory]
    [InlineData(2f)]
    [InlineData(4f)]
    [InlineData(6f)]
    [InlineData(10f)]
    public void Widen_PenWidth_OutlineThicknessMatchesWidth(float width)
    {
        // With the default flat caps, the widened outline of a horizontal line is a rectangle whose height is the
        // pen width, centered on the line, and whose length is the line length.
        using GraphicsPath path = new();
        path.AddLine(10, 10, 30, 10);
        using Pen pen = new(Color.Black, width);

        path.Widen(pen);

        float half = width / 2;
        path.PathPoints.Should().BeApproximatelyEquivalentTo(
            [new(10, 10 - half), new(30, 10 - half), new(30, 10 + half), new(10, 10 + half)],
            Delta);
        path.PathTypes.Should().Equal(Start, Line, Line, Line | CloseSubpath);
    }

    [Fact]
    public void Widen_LineJoin_ShapesOuterCorner()
    {
        // A shallow V stroked with a 4 unit pen: miter joins meet at a single sharp outer vertex, bevel joins cut
        // the corner with two points and round joins add Bezier segments. The miter reaches furthest and the bevel
        // the least.
        static GraphicsPath WidenWithJoin(LineJoin join)
        {
            GraphicsPath path = new();
            path.AddLines([new PointF(0, 0), new PointF(20, 4), new PointF(40, 0)]);
            using Pen pen = new(Color.Black, 4) { LineJoin = join };
            path.Widen(pen);
            return path;
        }

        using GraphicsPath miter = WidenWithJoin(LineJoin.Miter);
        using GraphicsPath bevel = WidenWithJoin(LineJoin.Bevel);
        using GraphicsPath round = WidenWithJoin(LineJoin.Round);

        miter.PointCount.Should().Be(7);
        miter.PathPoints[5].Should().BeApproximately(new PointF(20, 6.0396f), Delta);
        miter.PathTypes.Should().NotContain(Bezier);

        bevel.PointCount.Should().Be(8);
        bevel.PathPoints[5].Should().BeApproximately(new PointF(20.3922f, 5.9612f), Delta);
        bevel.PathPoints[6].Should().BeApproximately(new PointF(19.6078f, 5.9612f), Delta);
        bevel.PathTypes.Should().NotContain(Bezier);

        round.PointCount.Should().Be(10);
        round.PathTypes.Should().Contain(Bezier);

        float miterBottom = miter.GetBounds().Bottom;
        float roundBottom = round.GetBounds().Bottom;
        float bevelBottom = bevel.GetBounds().Bottom;
        miterBottom.Should().BeGreaterThan(roundBottom);
        roundBottom.Should().BeGreaterThan(bevelBottom);
    }

    [Fact]
    public void Widen_Matrix_TransformsWidenedOutline()
    {
        // The matrix is applied to the widened outline, so the pen thickness is scaled along with the geometry.
        using GraphicsPath path = new();
        path.AddLine(10, 10, 30, 10);
        using Pen pen = new(Color.Black, 4);
        using Matrix matrix = new(2, 0, 0, 3, 5, 7);

        path.Widen(pen, matrix);

        path.PathPoints.Should().BeApproximatelyEquivalentTo(
            [new(25, 31), new(65, 31), new(65, 43), new(25, 43)],
            Delta);
        path.PathTypes.Should().Equal(Start, Line, Line, Line | CloseSubpath);
    }

    [Fact]
    public void Widen_PenTransform_ScalesOutlineThickness()
    {
        // A pen transform scales the pen's footprint: a 4 unit pen scaled 3x vertically yields a 12 unit thick outline.
        using GraphicsPath path = new();
        path.AddLine(10, 10, 30, 10);
        using Pen pen = new(Color.Black, 4);
        pen.ScaleTransform(1, 3);

        path.Widen(pen);

        path.GetBounds().Should().BeApproximately(new RectangleF(10, 4, 20, 12), Delta);
    }

    [Fact]
    public void Widen_DashedPen_ProducesFigurePerDash()
    {
        // A dashed 2 unit pen over a 20 unit line produces one closed rectangle per dash (dash 3x width, gap 1x width).
        using GraphicsPath path = new();
        path.AddLine(10, 10, 30, 10);
        using Pen pen = new(Color.Black, 2) { DashStyle = DashStyle.Dash };

        path.Widen(pen);

        path.PathPoints.Should().BeApproximatelyEquivalentTo(
            [
                new(10, 9), new(16, 9), new(16, 11), new(10, 11),
                new(18, 9), new(24, 9), new(24, 11), new(18, 11),
                new(26, 9), new(30, 9), new(30, 11), new(26, 11),
            ],
            Delta);
        path.PathTypes.Should().Equal(
            Start, Line, Line, Line | CloseSubpath,
            Start, Line, Line, Line | CloseSubpath,
            Start, Line, Line, Line | CloseSubpath);
    }

    [Fact]
    public void Widen_CompoundPen_ProducesFigurePerStrip()
    {
        // A compound array splits the 4 unit stroke into an outer quarter strip on each side with a gap between.
        using GraphicsPath path = new();
        path.AddLine(10, 10, 30, 10);
        using Pen pen = new(Color.Black, 4) { CompoundArray = [0f, 0.25f, 0.75f, 1f] };

        path.Widen(pen);

        path.PathPoints.Should().BeApproximatelyEquivalentTo(
            [new(10, 8), new(30, 8), new(30, 9), new(10, 9), new(10, 11), new(30, 11), new(30, 12), new(10, 12)],
            Delta);
        path.PathTypes.Should().Equal(Start, Line, Line, Line | CloseSubpath, Start, Line, Line, Line | CloseSubpath);
    }

    [Fact]
    public void Widen_MultipleFigures_WidensEachFigureSeparately()
    {
        // Two open figures (separated by a marker and a new figure) are widened into two independent closed outlines.
        using GraphicsPath path = new();
        path.AddLine(0, 0, 10, 0);
        path.SetMarkers();
        path.StartFigure();
        path.AddLine(0, 10, 10, 10);
        using Pen pen = new(Color.Black, 2);

        path.Widen(pen);

        path.PathPoints.Should().BeApproximatelyEquivalentTo(
            [new(0, -1), new(10, -1), new(10, 1), new(0, 1), new(0, 9), new(10, 9), new(10, 11), new(0, 11)],
            Delta);
        path.PathTypes.Should().Equal(Start, Line, Line, Line | CloseSubpath, Start, Line, Line, Line | CloseSubpath);
    }

    [Fact]
    public void Widen_Flatness_SmallerValueProducesFinerOutline()
    {
        // Widening a curve flattens it: a smaller flatness yields more points and an outline closer to the ideal
        // circle of radius 50 +/- half the pen width. The result is a ring, so the center stays outside the outline.
        static GraphicsPath WidenEllipse(float flatness)
        {
            GraphicsPath path = new();
            path.AddEllipse(0, 0, 100, 100);
            using Pen pen = new(Color.Black, 2);
            path.Widen(pen, null, flatness);
            return path;
        }

        using GraphicsPath fine = WidenEllipse(0.01f);
        using GraphicsPath standard = WidenEllipse(0.25f);
        using GraphicsPath coarse = WidenEllipse(1f);
        using GraphicsPath veryCoarse = WidenEllipse(10f);

        fine.PointCount.Should().BeGreaterThan(standard.PointCount);
        standard.PointCount.Should().BeGreaterThan(coarse.PointCount);
        coarse.PointCount.Should().BeGreaterThan(veryCoarse.PointCount);

        fine.PathTypes.Should().NotContain(Bezier);
        fine.GetBounds().Should().BeApproximately(new RectangleF(-1, -1, 102, 102), 0.01f);
        AssertPointsWithinRadii(fine.PathPoints, new PointF(50, 50), 48.98f, 51.02f);
        fine.IsVisible(100, 50).Should().BeTrue();
        fine.IsVisible(50, 50).Should().BeFalse();
        veryCoarse.GetBounds().Width.Should().BeGreaterThan(fine.GetBounds().Width);
    }

    [Fact]
    public void Widen_DefaultFlatness_MatchesTwoThirds()
    {
        // The overloads without a flatness argument use a flatness of 2/3, not the 0.25 default used by Flatten.
        using GraphicsPath implicitFlatness = new();
        using GraphicsPath implicitFlatnessWithMatrix = new();
        using GraphicsPath twoThirds = new();
        using GraphicsPath quarter = new();
        foreach (GraphicsPath path in new[] { implicitFlatness, implicitFlatnessWithMatrix, twoThirds, quarter })
        {
            path.AddEllipse(0, 0, 100, 100);
        }

        using Pen pen = new(Color.Black, 2);
        using Matrix matrix = new();
        implicitFlatness.Widen(pen);
        implicitFlatnessWithMatrix.Widen(pen, matrix);
        twoThirds.Widen(pen, null, 2f / 3f);
        quarter.Widen(pen, null, 0.25f);

        implicitFlatness.PathPoints.Should().Equal(twoThirds.PathPoints);
        implicitFlatnessWithMatrix.PathPoints.Should().Equal(twoThirds.PathPoints);
        implicitFlatness.PathTypes.Should().Equal(twoThirds.PathTypes);
        quarter.PointCount.Should().NotBe(twoThirds.PointCount);
    }

    [Fact]
    public void Widen_ZeroFlatness_ThrowsExternalException()
    {
        // A flatness of zero would require infinitely many segments; GDI+ rejects it.
        using GraphicsPath path = new();
        path.AddEllipse(0, 0, 100, 100);
        using Pen pen = new(Color.Black, 2);

        Action action = () => path.Widen(pen, null, 0f);

        action.Should().Throw<ExternalException>();
    }

    [Fact]
    public void Widen_ZeroLengthLine_ThrowsExternalException()
    {
        // A degenerate figure whose points coincide has no direction to widen along; GDI+ reports a failure.
        using GraphicsPath path = new();
        path.AddLine(5, 5, 5, 5);
        using Pen pen = new(Color.Black, 4);

        Action action = () => path.Widen(pen);

        action.Should().Throw<ExternalException>();
    }

    [Fact]
    public void Widen_DisposedPen_ThrowsArgumentException()
    {
        // A disposed pen has no native handle, which GDI+ reports as an invalid parameter.
        using GraphicsPath path = new();
        path.AddLine(10, 10, 30, 10);
        Pen pen = new(Color.Black, 4);
        pen.Dispose();

        Action action = () => path.Widen(pen);

        action.Should().Throw<ArgumentException>();
        path.PathPoints.Should().Equal(new PointF(10, 10), new PointF(30, 10));
    }

    [Fact]
    public void Warp_Perspective_MapsSourceRectangleOntoTrapezoid()
    {
        // Perspective warp maps the source corners onto the destination corners; the source center lands on the
        // intersection of the trapezoid's diagonals (50, 31.25), not the average of its corners.
        using GraphicsPath path = CreateSquareWithCenter();

        path.Warp(s_trapezoid, s_sourceRect, null, WarpMode.Perspective);

        path.PathPoints.Should().BeApproximatelyEquivalentTo(
            [new(0, 0), new(100, 0), new(80, 50), new(20, 50), new(50, 31.25f)],
            Delta);
        path.PathTypes.Should().Equal(Start, Line, Line, Line, Line | CloseSubpath);
    }

    [Fact]
    public void Warp_Perspective_KeepsStraightLinesStraight()
    {
        // A perspective transform maps a straight line to a straight line, so the diagonal keeps just its endpoints.
        using GraphicsPath path = new();
        path.AddLine(0, 0, 100, 100);

        path.Warp(s_trapezoid, s_sourceRect, null, WarpMode.Perspective);

        path.PathPoints.Should().BeApproximatelyEquivalentTo([new(0, 0), new(80, 50)], Delta);
        path.PathTypes.Should().Equal(Start, Line);
    }

    [Fact]
    public void Warp_Bilinear_InterpolatesInteriorPoints()
    {
        // Bilinear warp interpolates between the four destination corners, so a straight diagonal becomes a curve
        // that is subdivided; each point equals the bilinear blend of the corners (the midpoint maps to (50, 25)).
        using GraphicsPath path = new();
        path.AddLine(0, 0, 100, 100);

        path.Warp(s_trapezoid, s_sourceRect, null, WarpMode.Bilinear);

        PointF[] expected = [.. new[] { 0f, 0.25f, 0.5f, 0.75f, 1f }.Select(t => Bilinear(s_trapezoid, t, t))];
        expected.Should().BeApproximatelyEquivalentTo(
            [new(0, 0), new(27.5f, 12.5f), new(50, 25), new(67.5f, 37.5f), new(80, 50)],
            Delta);
        path.PathPoints.Should().BeApproximatelyEquivalentTo(expected, Delta);
        path.PathTypes.Should().Equal(Start, Line, Line, Line, Line);
    }

    [Fact]
    public void Warp_Bilinear_DoesNotPreserveFigureClosure()
    {
        // Unlike perspective mode, GDI+ bilinear warping drops the close-subpath flag of a closed figure.
        using GraphicsPath perspective = new();
        using GraphicsPath bilinear = new();
        perspective.AddPolygon([new PointF(0, 0), new PointF(100, 0), new PointF(100, 100)]);
        bilinear.AddPolygon([new PointF(0, 0), new PointF(100, 0), new PointF(100, 100)]);

        perspective.Warp(s_trapezoid, s_sourceRect, null, WarpMode.Perspective);
        bilinear.Warp(s_trapezoid, s_sourceRect, null, WarpMode.Bilinear);

        PointF[] expected = [new(0, 0), new(100, 0), new(80, 50)];
        perspective.PathPoints.Should().BeApproximatelyEquivalentTo(expected, Delta);
        bilinear.PathPoints.Should().BeApproximatelyEquivalentTo(expected, Delta);
        perspective.PathTypes.Should().Equal(Start, Line, Line | CloseSubpath);
        bilinear.PathTypes.Should().Equal(Start, Line, Line);
    }

    [Theory]
    [InlineData(WarpMode.Perspective)]
    [InlineData(WarpMode.Bilinear)]
    public void Warp_ThreeDestinationPoints_ImpliesParallelogramCorner(WarpMode mode)
    {
        // With three destination points, the fourth corner is implied (p1 + p2 - p0), giving an affine warp that
        // maps the source center to the parallelogram center in either mode.
        using GraphicsPath path = new();
        path.AddLines([new PointF(0, 0), new PointF(100, 0), new PointF(100, 100), new PointF(0, 100), new PointF(50, 50)]);

        path.Warp([new(0, 0), new(20, 0), new(10, 30)], s_sourceRect, null, mode);

        path.PathPoints.Should().BeApproximatelyEquivalentTo(
            [new(0, 0), new(20, 0), new(30, 30), new(10, 30), new(15, 15)],
            Delta);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void Warp_MoreThanFourDestinationPoints_UsesFirstThree(int count)
    {
        // Destination arrays longer than four points are not rejected; GDI+ treats them as a three point
        // parallelogram and ignores the extra points.
        PointF[] parallelogram = [new(0, 0), new(20, 0), new(10, 30)];
        PointF[] destination = [.. parallelogram, .. Enumerable.Range(0, count - 3).Select(i => new PointF(99 - i, 7 * i))];
        using GraphicsPath expected = CreateSquareWithCenter();
        using GraphicsPath path = CreateSquareWithCenter();

        expected.Warp(parallelogram, s_sourceRect);
        path.Warp(destination, s_sourceRect);

        path.PathPoints.Should().BeApproximatelyEquivalentTo(expected.PathPoints, Delta);
        path.PathTypes.Should().Equal(expected.PathTypes);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public void Warp_InvalidWarpMode_ClearsPath(int mode)
    {
        // An undefined warp mode is not rejected with an exception; GDI+ produces an empty path instead.
        using GraphicsPath path = CreateSquareWithCenter();

        path.Warp(s_trapezoid, s_sourceRect, null, (WarpMode)mode);

        path.PointCount.Should().Be(0);
    }

    [Fact]
    public void Warp_Matrix_AppliedAfterWarp()
    {
        // The matrix transforms the warped result: a translation offsets the destination quad rather than moving
        // the path relative to the source rectangle.
        using GraphicsPath path = CreateSquareWithCenter();
        using Matrix matrix = new(1, 0, 0, 1, 1000, 2000);

        path.Warp([new(0, 0), new(20, 0), new(0, 20), new(20, 20)], s_sourceRect, matrix);

        path.PathPoints.Should().BeApproximatelyEquivalentTo(
            [new(1000, 2000), new(1020, 2000), new(1020, 2020), new(1000, 2020), new(1010, 2010)],
            Delta);
        path.PathTypes.Should().Equal(Start, Line, Line, Line, Line | CloseSubpath);
    }

    [Fact]
    public void Warp_OffsetSourceRectangle_MapsRectangleOriginToFirstPoint()
    {
        // The source rectangle origin, not the coordinate origin, maps to the first destination point.
        using GraphicsPath path = CreateSquareWithCenter();

        path.Warp([new(0, 0), new(100, 0), new(0, 100), new(100, 100)], new RectangleF(50, 50, 100, 100));

        path.PathPoints.Should().BeApproximatelyEquivalentTo(
            [new(-50, -50), new(50, -50), new(50, 50), new(-50, 50), new(0, 0)],
            Delta);
    }

    [Theory]
    [InlineData(0.01f)]
    [InlineData(0.25f)]
    [InlineData(1f)]
    [InlineData(0f)]
    [InlineData(-1f)]
    public void Warp_Flatness_FlattensCurvesOntoWarpedShape(float flatness)
    {
        // Warping flattens curves to line segments. Scaling a 10 unit circle by 10 keeps every flattened point on the
        // warped circle of radius 50 (within the Bezier circle approximation error) for any flatness value, and the
        // result does not vary with flatness.
        using GraphicsPath reference = new();
        using GraphicsPath path = new();
        reference.AddEllipse(0, 0, 10, 10);
        path.AddEllipse(0, 0, 10, 10);
        PointF[] destination = [new(0, 0), new(100, 0), new(0, 100), new(100, 100)];
        RectangleF source = new(0, 0, 10, 10);

        reference.Warp(destination, source, null, WarpMode.Perspective, 0.25f);
        path.Warp(destination, source, null, WarpMode.Perspective, flatness);

        path.PathTypes.Should().NotContain(Bezier);
        path.PathTypes[0].Should().Be(Start);
        path.PathTypes[^1].Should().Be(Line | CloseSubpath);
        AssertPointsWithinRadii(path.PathPoints, new PointF(50, 50), 49.98f, 50.02f);
        AssertSegmentMidpointsWithinRadii(path.PathPoints, new PointF(50, 50), 49.5f, 50.02f);
        path.GetBounds().Should().BeApproximately(new RectangleF(0, 0, 100, 100), Delta);
        path.PathPoints.Should().Equal(reference.PathPoints);
    }

    [Fact]
    public void Warp_Bezier_FlattenedToLines()
    {
        // A Bezier segment becomes line segments after warping; its endpoints and apex are mapped exactly.
        using GraphicsPath path = new();
        path.AddBezier(0, 0, 3, 10, 7, 10, 10, 0);

        path.Warp([new(0, 0), new(20, 0), new(0, 20), new(20, 20)], new RectangleF(0, 0, 10, 10));

        path.PathPoints.Should().BeApproximatelyEquivalentTo(
            [new(0, 0), new(4.8125f, 11.25f), new(10, 15), new(15.1875f, 11.25f), new(20, 0)],
            Delta);
        path.PathTypes.Should().Equal(Start, Line, Line, Line, Line);
    }

    [Fact]
    public void Warp_MultipleFigures_PreservesFigureBoundaries()
    {
        // Each figure keeps its own start point (and the closed figure its closure) after warping.
        using GraphicsPath path = new();
        path.AddLine(0, 0, 10, 0);
        path.StartFigure();
        path.AddLine(0, 10, 10, 10);
        path.CloseFigure();

        path.Warp([new(0, 0), new(20, 0), new(0, 20), new(20, 20)], new RectangleF(0, 0, 10, 10));

        path.PathPoints.Should().BeApproximatelyEquivalentTo([new(0, 0), new(20, 0), new(0, 20), new(20, 20)], Delta);
        path.PathTypes.Should().Equal(Start, Line, Start, Line | CloseSubpath);
    }

    [Fact]
    public void Warp_ZeroLengthFigure_MapsToSinglePoint()
    {
        // A degenerate figure whose points coincide is still warped; both points land on the same destination point.
        using GraphicsPath path = new();
        path.AddLine(50, 50, 50, 50);

        path.Warp(s_trapezoid, s_sourceRect);

        path.PathPoints.Should().BeApproximatelyEquivalentTo([new(50, 31.25f), new(50, 31.25f)], Delta);
    }

    [Fact]
    public void Warp_ShorterOverloads_MatchPerspectiveWithDefaultFlatness()
    {
        // The shorter overloads and the span overload default to no matrix, perspective mode and 0.25 flatness.
        using GraphicsPath full = CreateSquareWithCenter();
        using GraphicsPath noMatrix = CreateSquareWithCenter();
        using GraphicsPath nullMatrix = CreateSquareWithCenter();
        using GraphicsPath noFlatness = CreateSquareWithCenter();
        using GraphicsPath span = CreateSquareWithCenter();

        full.Warp(s_trapezoid, s_sourceRect, null, WarpMode.Perspective, 0.25f);
        noMatrix.Warp(s_trapezoid, s_sourceRect);
        nullMatrix.Warp(s_trapezoid, s_sourceRect, null);
        noFlatness.Warp(s_trapezoid, s_sourceRect, null, WarpMode.Perspective);
        span.Warp(s_trapezoid.AsSpan(), s_sourceRect);

        foreach (GraphicsPath path in new[] { noMatrix, nullMatrix, noFlatness, span })
        {
            path.PathPoints.Should().Equal(full.PathPoints);
            path.PathTypes.Should().Equal(full.PathTypes);
        }
    }

    [Fact]
    public void Warp_SpanSlice_UsesOnlySlicedPoints()
    {
        // The span overload uses exactly the sliced destination points; padding outside the slice must not be read.
        PointF[] buffer = [new(-500, -500), .. s_trapezoid, new(900, 900), new(-700, 300)];
        using GraphicsPath path = CreateSquareWithCenter();

        path.Warp(buffer.AsSpan(1, 4), s_sourceRect);

        path.PathPoints.Should().BeApproximatelyEquivalentTo(
            [new(0, 0), new(100, 0), new(80, 50), new(20, 50), new(50, 31.25f)],
            Delta);
        path.PathTypes.Should().Equal(Start, Line, Line, Line, Line | CloseSubpath);
    }

    private static GraphicsPath CreateSquareWithCenter()
    {
        GraphicsPath path = new();
        path.AddPolygon([new PointF(0, 0), new PointF(100, 0), new PointF(100, 100), new PointF(0, 100), new PointF(50, 50)]);
        return path;
    }

    private static PointF Bilinear(PointF[] corners, float u, float v) => new(
        ((1 - u) * (1 - v) * corners[0].X) + (u * (1 - v) * corners[1].X) + ((1 - u) * v * corners[2].X) + (u * v * corners[3].X),
        ((1 - u) * (1 - v) * corners[0].Y) + (u * (1 - v) * corners[1].Y) + ((1 - u) * v * corners[2].Y) + (u * v * corners[3].Y));

    private static void AssertSegmentMidpointsWithinRadii(PointF[] points, PointF center, float minRadius, float maxRadius)
    {
        // Includes the closing segment from the last point back to the first.
        for (int i = 0; i < points.Length; i++)
        {
            PointF a = points[i];
            PointF b = points[(i + 1) % points.Length];
            AssertPointsWithinRadii([new((a.X + b.X) / 2, (a.Y + b.Y) / 2)], center, minRadius, maxRadius);
        }
    }

    private static void AssertPointsWithinRadii(PointF[] points, PointF center, float minRadius, float maxRadius)
    {
        foreach (PointF point in points)
        {
            float distance = MathF.Sqrt(((point.X - center.X) * (point.X - center.X)) + ((point.Y - center.Y) * (point.Y - center.Y)));
            distance.Should().BeInRange(minRadius, maxRadius, $"point {point} should lie on the expected outline");
        }
    }
}
