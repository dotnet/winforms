// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class GraphicsPathTransformTests
{
    private const byte Start = (byte)PathPointType.Start;
    private const byte Line = (byte)PathPointType.Line;
    private const byte Close = (byte)PathPointType.CloseSubpath;
    private const byte TypeMask = (byte)PathPointType.PathTypeMask;

    private const float CircleRadius = 100f;
    private static readonly PointF s_circleCenter = new(150f, 150f);

    // GDI+ approximates an ellipse with four Bezier arcs (radial error about 0.03% of the radius) and
    // flattens in 1/16 unit fixed point; this allowance absorbs both on top of the requested flatness.
    private const float FlattenAllowance = 0.1f;

    [Fact]
    public void Transform_Translation_MovesEveryPointAndKeepsTypesAndMarkers()
    {
        // Scenario: translating a path with lines, a Bezier, a marker and a closed figure moves every
        // point by the offset and leaves the point types (including marker and close flags) untouched.
        using GraphicsPath path = CreateMixedPath();
        PointF[] originalPoints = path.PathPoints;
        byte[] originalTypes = path.PathTypes;
        using Matrix matrix = new();
        matrix.Translate(5f, -3f);

        path.Transform(matrix);

        path.PathPoints.Should().Equal(originalPoints.Select(p => new PointF(p.X + 5f, p.Y - 3f)));
        path.PathTypes.Should().Equal(originalTypes);
    }

    [Fact]
    public void Transform_Rotation_RotatesPointsAboutOrigin()
    {
        // Scenario: a 90 degree rotation maps (x, y) to (-y, x) for every point of the path.
        using GraphicsPath path = new();
        path.AddLines([new PointF(10f, 0f), new PointF(10f, 20f), new PointF(30f, 20f)]);
        using Matrix matrix = new();
        matrix.Rotate(90f);

        path.Transform(matrix);

        PointF[] points = path.PathPoints;
        PointF[] expected = [new(0f, 10f), new(-20f, 10f), new(-20f, 30f)];
        points.Length.Should().Be(expected.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            points[i].X.Should().BeApproximately(expected[i].X, 0.001f);
            points[i].Y.Should().BeApproximately(expected[i].Y, 0.001f);
        }
    }

    [Fact]
    public void Transform_IdentityMatrix_LeavesPathUnchanged()
    {
        // Scenario: transforming by the identity matrix is a no-op for points and types.
        using GraphicsPath path = CreateMixedPath();
        PointF[] originalPoints = path.PathPoints;
        byte[] originalTypes = path.PathTypes;
        using Matrix matrix = new();

        path.Transform(matrix);

        path.PathPoints.Should().Equal(originalPoints);
        path.PathTypes.Should().Equal(originalTypes);
    }

    [Fact]
    public void Transform_SingularMatrix_CollapsesAllPointsToTranslation()
    {
        // Scenario: a non-invertible matrix is accepted by the native transform, which collapses every
        // point onto the matrix offset while keeping the point count and types.
        using GraphicsPath path = CreateMixedPath();
        byte[] originalTypes = path.PathTypes;
        using Matrix matrix = new(0f, 0f, 0f, 0f, 7f, 9f);

        path.Transform(matrix);

        path.PathPoints.Should().AllBeEquivalentTo(new PointF(7f, 9f));
        path.PathTypes.Should().Equal(originalTypes);
    }

    [Fact]
    public void Transform_DisposedMatrix_LeavesPathUnchanged()
    {
        // Scenario: a disposed matrix has no native handle, which the native transform treats as no transform.
        using GraphicsPath path = CreateMixedPath();
        PointF[] originalPoints = path.PathPoints;
        Matrix matrix = new(2f, 0f, 0f, 2f, 10f, 10f);
        matrix.Dispose();

        path.Transform(matrix);

        path.PathPoints.Should().Equal(originalPoints);
    }

    [Fact]
    public void Transform_DisposedPath_ThrowsArgumentException()
    {
        // Scenario: transforming a disposed path is rejected by the native layer.
        GraphicsPath path = new();
        path.AddLine(0, 0, 10, 10);
        path.Dispose();
        using Matrix matrix = new();

        Action action = () => path.Transform(matrix);

        action.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void GetBounds_Matrix_ReturnsTransformedBoundsWithoutChangingPath()
    {
        // Scenario: GetBounds(Matrix) reports the bounds the path would have after the transform,
        // but the path itself keeps its original points.
        using GraphicsPath path = new();
        path.AddRectangle(new RectangleF(10f, 20f, 30f, 40f));
        PointF[] originalPoints = path.PathPoints;
        using Matrix matrix = new();
        matrix.Translate(5f, 6f);
        matrix.Scale(2f, 3f);

        RectangleF bounds = path.GetBounds(matrix);

        Assert.Equal(new RectangleF(25f, 66f, 60f, 120f), bounds);
        path.PathPoints.Should().Equal(originalPoints);
        Assert.Equal(new RectangleF(10f, 20f, 30f, 40f), path.GetBounds());
    }

    [Fact]
    public void GetBounds_RotationMatrix_ReturnsAxisAlignedBoundsOfRotatedPath()
    {
        // Scenario: rotating a square by 45 degrees produces an axis-aligned bounding box enclosing the diamond.
        using GraphicsPath path = new();
        path.AddRectangle(new RectangleF(0f, 0f, 10f, 10f));
        using Matrix matrix = new();
        matrix.Rotate(45f);
        float diagonal = 10f * MathF.Sqrt(2f);

        RectangleF bounds = path.GetBounds(matrix);

        bounds.X.Should().BeApproximately(-diagonal / 2, 0.001f);
        bounds.Y.Should().BeApproximately(0f, 0.001f);
        bounds.Width.Should().BeApproximately(diagonal, 0.001f);
        bounds.Height.Should().BeApproximately(diagonal, 0.001f);
    }

    [Theory]
    [InlineData(2f)]
    [InlineData(6f)]
    [InlineData(20f)]
    public void GetBounds_Pen_InflatesBoundsByPenExtent(float penWidth)
    {
        // Scenario: passing a pen widens the reported bounds to include the stroke, so the result contains the
        // geometric bounds and grows on every side by at least half the pen width.
        using GraphicsPath path = new();
        path.AddLine(10f, 50f, 110f, 50f);
        using Pen pen = new(Color.Black, penWidth);

        RectangleF geometric = path.GetBounds();
        RectangleF stroked = path.GetBounds(null, pen);

        stroked.Left.Should().BeLessThanOrEqualTo(geometric.Left - penWidth / 2);
        stroked.Top.Should().BeLessThanOrEqualTo(geometric.Top - penWidth / 2);
        stroked.Right.Should().BeGreaterThanOrEqualTo(geometric.Right + penWidth / 2);
        stroked.Bottom.Should().BeGreaterThanOrEqualTo(geometric.Bottom + penWidth / 2);
    }

    [Fact]
    public void GetBounds_WiderPen_ReturnsLargerBounds()
    {
        // Scenario: a wider pen never produces smaller bounds than a narrower pen for the same path.
        using GraphicsPath path = new();
        path.AddRectangle(new RectangleF(10f, 10f, 50f, 30f));
        using Pen narrow = new(Color.Black, 1f);
        using Pen wide = new(Color.Black, 10f);

        RectangleF narrowBounds = path.GetBounds(null, narrow);
        RectangleF wideBounds = path.GetBounds(null, wide);

        Assert.Equal(wideBounds, RectangleF.Union(narrowBounds, wideBounds));
        wideBounds.Width.Should().BeGreaterThan(narrowBounds.Width);
        wideBounds.Height.Should().BeGreaterThan(narrowBounds.Height);
    }

    [Fact]
    public void GetBounds_MatrixAndPen_AppliesBoth()
    {
        // Scenario: with both a matrix and a pen, the bounds are those of the transformed path widened by the pen.
        using GraphicsPath path = new();
        path.AddRectangle(new RectangleF(10f, 10f, 50f, 30f));
        using Matrix matrix = new();
        matrix.Translate(100f, 200f);
        using Pen pen = new(Color.Black, 4f);

        RectangleF transformedOnly = path.GetBounds(matrix);
        RectangleF penOnly = path.GetBounds(null, pen);
        RectangleF both = path.GetBounds(matrix, pen);

        Assert.Equal(new RectangleF(110f, 210f, 50f, 30f), transformedOnly);
        both.X.Should().BeApproximately(penOnly.X + 100f, 0.001f);
        both.Y.Should().BeApproximately(penOnly.Y + 200f, 0.001f);
        both.Width.Should().BeApproximately(penOnly.Width, 0.001f);
        both.Height.Should().BeApproximately(penOnly.Height, 0.001f);
        Assert.Equal(both, RectangleF.Union(transformedOnly, both));
    }

    [Fact]
    public void GetBounds_EmptyPathWithMatrixAndPen_ReturnsEmpty()
    {
        // Scenario: an empty path has empty bounds regardless of the transform or pen supplied.
        using GraphicsPath path = new();
        using Matrix matrix = new();
        matrix.Translate(10f, 20f);
        using Pen pen = new(Color.Black, 5f);

        Assert.Equal(RectangleF.Empty, path.GetBounds(matrix));
        Assert.Equal(RectangleF.Empty, path.GetBounds(matrix, pen));
    }

    [Fact]
    public void GetBounds_DisposedMatrixOrPen_IsIgnored()
    {
        // Scenario: disposed matrix and pen objects have no native handle and are treated as if null.
        using GraphicsPath path = new();
        path.AddRectangle(new RectangleF(10f, 20f, 30f, 40f));
        Matrix matrix = new(2f, 0f, 0f, 2f, 10f, 10f);
        matrix.Dispose();
        Pen pen = new(Color.Black, 10f);
        pen.Dispose();

        Assert.Equal(path.GetBounds(), path.GetBounds(matrix));
        Assert.Equal(path.GetBounds(), path.GetBounds(null, pen));
        Assert.Equal(path.GetBounds(), path.GetBounds(matrix, pen));
    }

    [Fact]
    public void GetBounds_DisposedPath_ThrowsArgumentException()
    {
        // Scenario: every GetBounds overload rejects a disposed path.
        GraphicsPath path = new();
        path.AddLine(0, 0, 10, 10);
        path.Dispose();
        using Matrix matrix = new();
        using Pen pen = new(Color.Black);

        ((Action)(() => path.GetBounds())).Should().Throw<ArgumentException>();
        ((Action)(() => path.GetBounds(matrix))).Should().Throw<ArgumentException>();
        ((Action)(() => path.GetBounds(matrix, pen))).Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0.1f)]
    [InlineData(0.25f)]
    [InlineData(1f)]
    [InlineData(5f)]
    public void Flatten_Circle_ProducesLinesWithinFlatnessOfCurve(float flatness)
    {
        // Scenario: flattening a circle replaces every Bezier with line segments whose vertices lie on the
        // circle and whose chords never stray from the circle by more than the requested flatness.
        using GraphicsPath path = CreateCircle();

        path.Flatten(null, flatness);

        AssertFlattenedCircle(path, flatness);
    }

    [Fact]
    public void Flatten_SmallerFlatness_ProducesMorePoints()
    {
        // Scenario: a tighter flatness tolerance needs more line segments to approximate the same curve.
        int[] counts = [.. new[] { 5f, 1f, 0.25f, 0.05f }.Select(flatness =>
        {
            using GraphicsPath path = CreateCircle();
            path.Flatten(null, flatness);
            return path.PointCount;
        })];

        counts.Should().BeInAscendingOrder();
        counts[^1].Should().BeGreaterThan(counts[0]);
    }

    [Fact]
    public void Flatten_DefaultOverloads_UseQuarterPixelFlatness()
    {
        // Scenario: Flatten() and Flatten(Matrix) use the default flatness of 0.25.
        using GraphicsPath noArgs = CreateCircle();
        using GraphicsPath nullMatrix = CreateCircle();
        using GraphicsPath explicitFlatness = CreateCircle();

        noArgs.Flatten();
        nullMatrix.Flatten(null);
        explicitFlatness.Flatten(null, 0.25f);

        noArgs.PathPoints.Should().Equal(explicitFlatness.PathPoints);
        noArgs.PathTypes.Should().Equal(explicitFlatness.PathTypes);
        nullMatrix.PathPoints.Should().Equal(explicitFlatness.PathPoints);
        nullMatrix.PathTypes.Should().Equal(explicitFlatness.PathTypes);
    }

    [Fact]
    public void Flatten_MatrixOnlyOverload_AppliesMatrixWithDefaultFlatness()
    {
        // Scenario: Flatten(Matrix) forwards a non-identity matrix together with the default flatness of 0.25.
        using Matrix matrix = new();
        matrix.Translate(30f, -40f);
        matrix.Scale(1.5f, 2f);
        using GraphicsPath matrixOnly = CreateCircle();
        using GraphicsPath explicitFlatness = CreateCircle();

        matrixOnly.Flatten(matrix);
        explicitFlatness.Flatten(matrix, 0.25f);

        matrixOnly.PathPoints.Should().Equal(explicitFlatness.PathPoints);
        matrixOnly.PathTypes.Should().Equal(explicitFlatness.PathTypes);
        RectangleF bounds = matrixOnly.GetBounds();
        bounds.X.Should().BeApproximately(105f, 0.5f);
        bounds.Y.Should().BeApproximately(60f, 0.5f);
        bounds.Width.Should().BeApproximately(300f, 0.5f);
        bounds.Height.Should().BeApproximately(400f, 0.5f);
    }

    [Fact]
    public void Flatten_Matrix_TransformsPathBeforeFlattening()
    {
        // Scenario: Flatten(Matrix) leaves the path transformed and flattened, matching an explicit
        // Transform followed by Flatten.
        using Matrix matrix = new();
        matrix.Translate(-50f, 20f);
        matrix.Scale(2f, 0.5f);
        using GraphicsPath flattenedWithMatrix = CreateCircle();
        using GraphicsPath transformedThenFlattened = CreateCircle();

        flattenedWithMatrix.Flatten(matrix, 0.5f);
        transformedThenFlattened.Transform(matrix);
        transformedThenFlattened.Flatten(null, 0.5f);

        flattenedWithMatrix.PathTypes.Should().Equal(transformedThenFlattened.PathTypes);
        PointF[] actual = flattenedWithMatrix.PathPoints;
        PointF[] expected = transformedThenFlattened.PathPoints;
        for (int i = 0; i < expected.Length; i++)
        {
            actual[i].X.Should().BeApproximately(expected[i].X, 0.001f);
            actual[i].Y.Should().BeApproximately(expected[i].Y, 0.001f);
        }

        AssertOnlyLines(flattenedWithMatrix);
    }

    [Fact]
    public void Flatten_Bezier_KeepsEndpointsAndStaysWithinFlatness()
    {
        // Scenario: a flattened open Bezier keeps its start and end points, every vertex lies on the curve, and
        // every point of the curve stays within the flatness tolerance of the resulting polyline.
        PointF p0 = new(0f, 0f), p1 = new(40f, 120f), p2 = new(160f, -60f), p3 = new(200f, 80f);
        const float Flatness = 0.1f;
        using GraphicsPath path = new();
        path.AddBezier(p0, p1, p2, p3);

        path.Flatten(null, Flatness);

        PointF[] points = path.PathPoints;
        AssertOnlyLines(path);
        points.Length.Should().BeGreaterThan(4);
        Assert.Equal(p0, points[0]);
        points[^1].X.Should().BeApproximately(p3.X, 0.001f);
        points[^1].Y.Should().BeApproximately(p3.Y, 0.001f);

        PointF[] samples = [.. Enumerable.Range(0, 4001).Select(i => EvaluateBezier(p0, p1, p2, p3, i / 4000f))];
        foreach (PointF point in points)
        {
            samples.Min(sample => Distance(sample, point)).Should().BeLessThan(FlattenAllowance);
        }

        foreach (PointF sample in samples)
        {
            float nearest = Enumerable.Range(0, points.Length - 1)
                .Min(i => DistanceToSegment(sample, points[i], points[i + 1]));
            nearest.Should().BeLessThanOrEqualTo(Flatness + FlattenAllowance);
        }
    }

    [Fact]
    public void Flatten_LinesOnly_KeepsPointsTypesAndMarkers()
    {
        // Scenario: a path without curves already is flat, so flattening keeps its points, close flags and markers.
        using GraphicsPath path = new();
        path.AddLines([new PointF(0f, 0f), new PointF(10f, 0f), new PointF(10f, 10f)]);
        path.SetMarkers();
        path.CloseFigure();
        path.StartFigure();
        path.AddLine(20f, 20f, 30f, 25f);
        PointF[] originalPoints = path.PathPoints;
        byte[] originalTypes = path.PathTypes;

        path.Flatten();

        path.PathPoints.Should().Equal(originalPoints);
        path.PathTypes.Should().Equal(originalTypes);
    }

    [Fact]
    public void Flatten_MixedPath_KeepsFigureStructure()
    {
        // Scenario: flattening a path containing a Bezier only replaces curve points; each figure still starts
        // with a start point and closed figures keep their close flag.
        using GraphicsPath path = CreateMixedPath();
        int originalFigures = CountFigures(path.PathTypes);
        int originalClosed = path.PathTypes.Count(t => (t & Close) != 0);

        path.Flatten();

        AssertOnlyLines(path);
        CountFigures(path.PathTypes).Should().Be(originalFigures);
        path.PathTypes.Count(t => (t & Close) != 0).Should().Be(originalClosed);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(5f)]
    public void Flatten_NegativeFlatness_UsesMagnitudeOfTolerance(float flatness)
    {
        // Scenario: GDI+ does not reject a negative flatness; it flattens with the magnitude of the tolerance,
        // producing as many segments as the positive value and staying within that tolerance of the curve.
        using GraphicsPath negative = CreateCircle();
        using GraphicsPath positive = CreateCircle();

        negative.Flatten(null, -flatness);
        positive.Flatten(null, flatness);

        negative.PointCount.Should().Be(positive.PointCount);
        negative.PathTypes.Should().Equal(positive.PathTypes);
        AssertFlattenedCircle(negative, flatness);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(float.NaN, float.NaN)]
    [InlineData(float.PositiveInfinity, float.NaN)]
    [InlineData(float.NegativeInfinity, float.NaN)]
    public void Flatten_ZeroOrNonFiniteFlatness_CollapsesCurvesWithoutThrowing(float flatness, float expectedCoordinate)
    {
        // Scenario: GDI+ does not validate a zero or non-finite flatness. Instead of throwing, it replaces each
        // of the circle's four Bezier arcs with a single degenerate line and loses the original coordinates.
        using GraphicsPath path = CreateCircle();

        path.Flatten(null, flatness);

        path.PathTypes.Should().Equal(Start, Line, Line, Line, (byte)(Line | Close));
        foreach (PointF point in path.PathPoints)
        {
            Assert.Equal(expectedCoordinate, point.X);
            Assert.Equal(expectedCoordinate, point.Y);
        }
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Flatten_LinesOnlyWithUnusualFlatness_LeavesPathUnchanged(float flatness)
    {
        // Scenario: the flatness tolerance only applies to curves, so a line-only path is unchanged even when
        // the tolerance is zero, negative or not finite.
        using GraphicsPath path = new();
        path.AddLines([new PointF(0f, 0f), new PointF(10f, 0f), new PointF(5f, 5f)]);
        path.CloseFigure();
        PointF[] originalPoints = path.PathPoints;
        byte[] originalTypes = path.PathTypes;

        path.Flatten(null, flatness);

        path.PathPoints.Should().Equal(originalPoints);
        path.PathTypes.Should().Equal(originalTypes);
    }

    [Fact]
    public void Flatten_DisposedMatrix_IsIgnored()
    {
        // Scenario: a disposed matrix has no native handle and is treated as if no matrix was supplied.
        using GraphicsPath withDisposedMatrix = CreateCircle();
        using GraphicsPath withoutMatrix = CreateCircle();
        Matrix matrix = new(3f, 0f, 0f, 3f, 10f, 10f);
        matrix.Dispose();

        withDisposedMatrix.Flatten(matrix, 0.5f);
        withoutMatrix.Flatten(null, 0.5f);

        withDisposedMatrix.PathPoints.Should().Equal(withoutMatrix.PathPoints);
        withDisposedMatrix.PathTypes.Should().Equal(withoutMatrix.PathTypes);
    }

    [Fact]
    public void Flatten_DisposedPath_ThrowsArgumentException()
    {
        // Scenario: every Flatten overload rejects a disposed path.
        GraphicsPath path = CreateCircle();
        path.Dispose();
        using Matrix matrix = new();

        ((Action)(() => path.Flatten())).Should().Throw<ArgumentException>();
        ((Action)(() => path.Flatten(matrix))).Should().Throw<ArgumentException>();
        ((Action)(() => path.Flatten(matrix, 1f))).Should().Throw<ArgumentException>();
    }

    private static GraphicsPath CreateCircle()
    {
        GraphicsPath path = new();
        path.AddEllipse(
            s_circleCenter.X - CircleRadius,
            s_circleCenter.Y - CircleRadius,
            CircleRadius * 2,
            CircleRadius * 2);
        return path;
    }

    private static GraphicsPath CreateMixedPath()
    {
        GraphicsPath path = new();
        path.AddLine(0f, 0f, 20f, 0f);
        path.AddBezier(20f, 0f, 30f, 10f, 40f, -10f, 50f, 0f);
        path.SetMarkers();
        path.CloseFigure();
        path.StartFigure();
        path.AddLines([new PointF(60f, 60f), new PointF(80f, 70f), new PointF(70f, 90f)]);
        return path;
    }

    private static void AssertOnlyLines(GraphicsPath path)
    {
        foreach (byte type in path.PathTypes)
        {
            (type & TypeMask).Should().BeOneOf(Start, Line);
        }
    }

    private static void AssertFlattenedCircle(GraphicsPath path, float flatness)
    {
        AssertOnlyLines(path);
        byte[] types = path.PathTypes;
        types[0].Should().Be(Start);
        (types[^1] & Close).Should().Be(Close);
        CountFigures(types).Should().Be(1);

        // The flattened figure must still go all the way around the circle.
        RectangleF bounds = path.GetBounds();
        float boundsTolerance = flatness + FlattenAllowance;
        bounds.Left.Should().BeApproximately(s_circleCenter.X - CircleRadius, boundsTolerance);
        bounds.Top.Should().BeApproximately(s_circleCenter.Y - CircleRadius, boundsTolerance);
        bounds.Right.Should().BeApproximately(s_circleCenter.X + CircleRadius, boundsTolerance);
        bounds.Bottom.Should().BeApproximately(s_circleCenter.Y + CircleRadius, boundsTolerance);

        // Vertices and the chord midpoints (where a chord strays furthest from the arc) must stay within the
        // flatness tolerance of the circle.
        PointF[] points = path.PathPoints;
        for (int i = 0; i < points.Length; i++)
        {
            PointF a = points[i];
            PointF b = points[(i + 1) % points.Length];
            PointF midpoint = new((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            Distance(a, s_circleCenter).Should().BeApproximately(CircleRadius, flatness + FlattenAllowance);
            Distance(midpoint, s_circleCenter).Should().BeApproximately(CircleRadius, flatness + FlattenAllowance);
        }
    }

    private static int CountFigures(byte[] types) => types.Count(t => (t & TypeMask) == Start);

    private static float Distance(PointF a, PointF b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static float DistanceToSegment(PointF point, PointF start, PointF end)
    {
        float dx = end.X - start.X;
        float dy = end.Y - start.Y;
        float lengthSquared = dx * dx + dy * dy;
        float t = lengthSquared == 0 ? 0 : Math.Clamp(((point.X - start.X) * dx + (point.Y - start.Y) * dy) / lengthSquared, 0f, 1f);
        return Distance(point, new PointF(start.X + t * dx, start.Y + t * dy));
    }

    private static PointF EvaluateBezier(PointF p0, PointF p1, PointF p2, PointF p3, float t)
    {
        float u = 1 - t;
        float a = u * u * u;
        float b = 3 * u * u * t;
        float c = 3 * u * t * t;
        float d = t * t * t;
        return new PointF(
            a * p0.X + b * p1.X + c * p2.X + d * p3.X,
            a * p0.Y + b * p1.Y + c * p2.Y + d * p3.Y);
    }
}
