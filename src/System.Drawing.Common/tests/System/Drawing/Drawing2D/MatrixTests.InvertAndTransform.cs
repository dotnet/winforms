// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public partial class MatrixTests
{
    public static TheoryData<float, float, float, float, float, float> SingularMatrix_TestData => new()
    {
        { 0, 0, 0, 0, 0, 0 },
        { 0, 0, 0, 0, 5, 6 },
        { 1, 2, 2, 4, 5, 6 },
        { 123, 24, 82, 16, 47, 30 },
        { 156, 46, 0, 0, 106, 19 },
        { 0, 3, 0, 7, -1, 2 }
    };

    // A matrix with a zero determinant reports that it is not invertible, and inverting it fails
    // without modifying the existing transform.
    [Theory]
    [MemberData(nameof(SingularMatrix_TestData))]
    public void Invert_SingularMatrix_ThrowsArgumentExceptionAndLeavesMatrixUnchanged(float m11, float m12, float m21, float m22, float dx, float dy)
    {
        using Matrix matrix = new(m11, m12, m21, m22, dx, dy);
        Assert.False(matrix.IsInvertible);

        AssertExtensions.Throws<ArgumentException>(null, matrix.Invert);

        Assert.Equal([m11, m12, m21, m22, dx, dy], matrix.Elements);
        Assert.False(matrix.IsInvertible);
    }

    // A singular matrix can still transform points and vectors; it collapses them onto a line or a point.
    [Fact]
    public void TransformPoints_SingularMatrix_CollapsesPoints()
    {
        using Matrix matrix = new(1, 2, 2, 4, 5, 6);
        Point[] points = [new(1, 0), new(-2, 1), new(3, -1)];
        Point[] vectors = [.. points];

        matrix.TransformPoints(points);
        matrix.TransformVectors(vectors);

        // (x, y) maps to (x + 2y + 5, 2x + 4y + 6): every input with x + 2y == 1 lands on (6, 8).
        Assert.Equal([new(6, 8), new(5, 6), new(6, 8)], points);
        Assert.Equal([new(1, 2), new(0, 0), new(1, 2)], vectors);
    }

    public static TheoryData<float, float, float, float, float, float> InvertibleMatrix_TestData => new()
    {
        { 1, 0, 0, 1, 8, -3 },
        { 2, 0, 0, 4, 10, 20 },
        { -1, 0, 0, 1, 0, 0 },
        { 0.8660254f, 0.5f, -0.5f, 0.8660254f, 12.5f, -7.25f },
        { 1, 0.5f, 0.25f, 1, -3, 4 },
        { 1, 2, 3, 4, 5, 6 },
        { 146, 66, 158, 104, 42, 150 }
    };

    // Inverting an invertible matrix produces a transform that undoes the original: composing them
    // yields the identity, transformed points map back to their source, and inverting twice restores
    // the original elements.
    [Theory]
    [MemberData(nameof(InvertibleMatrix_TestData))]
    public void Invert_InvertibleMatrix_RoundTrips(float m11, float m12, float m21, float m22, float dx, float dy)
    {
        using Matrix original = new(m11, m12, m21, m22, dx, dy);
        using Matrix inverse = original.Clone();
        Assert.True(inverse.IsInvertible);

        inverse.Invert();

        Assert.True(inverse.IsInvertible);

        using Matrix product = original.Clone();
        product.Multiply(inverse, MatrixOrder.Append);
        AssertEqualFloatArray([1, 0, 0, 1, 0, 0], product.Elements);

        PointF[] source = [new(0, 0), new(1, 0), new(0, 1), new(-3.5f, 2.25f), new(10, -20)];
        PointF[] points = [.. source];
        original.TransformPoints(points);
        inverse.TransformPoints(points);
        PointF[] vectors = [.. source];
        original.TransformVectors(vectors);
        inverse.TransformVectors(vectors);
        for (int i = 0; i < source.Length; i++)
        {
            Assert.Equal(source[i].X, points[i].X, 0.01f);
            Assert.Equal(source[i].Y, points[i].Y, 0.01f);
            Assert.Equal(source[i].X, vectors[i].X, 0.01f);
            Assert.Equal(source[i].Y, vectors[i].Y, 0.01f);
        }

        inverse.Invert();
        AssertEqualFloatArray([m11, m12, m21, m22, dx, dy], inverse.Elements);
    }

    // Matrices whose inverse is exactly representable return to an equal matrix after a double inversion.
    [Theory]
    [InlineData(1, 0, 0, 1, 8, -3)]
    [InlineData(2, 0, 0, 4, 10, 20)]
    [InlineData(0, 1, -1, 0, 5, 7)]
    public void Invert_Twice_ExactlyInvertibleMatrix_EqualsOriginal(float m11, float m12, float m21, float m22, float dx, float dy)
    {
        using Matrix original = new(m11, m12, m21, m22, dx, dy);
        using Matrix matrix = original.Clone();

        matrix.Invert();
        Assert.False(matrix.Equals(original));

        matrix.Invert();
        Assert.True(matrix.Equals(original));
        Assert.True(original.Equals(matrix));
    }

    // Equality compares the transform elements, is symmetric, and does not treat a matching
    // Matrix3x2 value as an equal Matrix.
    [Fact]
    public void Equals_ElementComparison_IsSymmetricAndTypeSpecific()
    {
        using Matrix first = new(1, 2, 3, 4, 5, 6);
        using Matrix second = new(1, 2, 3, 4, 5, 6);
        using Matrix different = new(1, 2, 3, 4, 5, 6.5f);

        Assert.True(first.Equals(first));
        Assert.True(first.Equals(second));
        Assert.True(second.Equals(first));
        Assert.False(first.Equals(different));
        Assert.False(different.Equals(first));
        Assert.False(first.Equals(first.MatrixElements));

        different.Translate(0, -0.5f, MatrixOrder.Append);
        Assert.True(first.Equals(different));
        Assert.True(different.Equals(first));
    }

    // The hash code is identity based, so it stays stable when the matrix elements change.
    [Fact]
    public void GetHashCode_ElementsChange_ReturnsSameValue()
    {
        using Matrix matrix = new(1, 2, 3, 4, 5, 6);
        int hashCode = matrix.GetHashCode();

        matrix.Invert();
        Assert.Equal(hashCode, matrix.GetHashCode());

        matrix.Reset();
        Assert.Equal(hashCode, matrix.GetHashCode());
    }

    public static TheoryData<float, float, float, float, float, float> TransformPointsAndVectors_TestData => new()
    {
        { 1, 0, 0, 1, 0, 0 },
        { 1, 0, 0, 1, 8, -3 },
        { 2, 4, 6, 8, 10, 12 },
        { 0.4f, -1.2f, 2.2f, 0.7f, -4.3f, 3.1f },
        { 1, 2, 2, 4, 5, 6 }
    };

    // Transforming points applies the translation, while transforming vectors ignores it, so for the
    // same input the two results always differ by exactly the matrix offset.
    [Theory]
    [MemberData(nameof(TransformPointsAndVectors_TestData))]
    public void TransformPoints_IncludesOffset_TransformVectors_ExcludesOffset(float m11, float m12, float m21, float m22, float dx, float dy)
    {
        using Matrix matrix = new(m11, m12, m21, m22, dx, dy);
        PointF[] source = [new(0, 0), new(1, 0), new(0, 1), new(-2, 4), new(3, -6)];
        PointF[] points = [.. source];
        PointF[] vectors = [.. source];

        matrix.TransformPoints(points);
        matrix.TransformVectors(vectors);

        for (int i = 0; i < source.Length; i++)
        {
            PointF expectedVector = new(source[i].X * m11 + source[i].Y * m21, source[i].X * m12 + source[i].Y * m22);
            Assert.Equal(expectedVector.X, vectors[i].X, 0.0001f);
            Assert.Equal(expectedVector.Y, vectors[i].Y, 0.0001f);
            Assert.Equal(expectedVector.X + dx, points[i].X, 0.0001f);
            Assert.Equal(expectedVector.Y + dy, points[i].Y, 0.0001f);
        }
    }

    // The integer overloads round each transformed coordinate to the nearest integer, matching the
    // rounded result of the floating-point overloads.
    [Fact]
    public void TransformPoints_Point_RoundsToNearestInteger()
    {
        using Matrix matrix = new(0.4f, 0, 0, 0.4f, 0.25f, -0.15f);
        Point[] points = [new(1, 3), new(2, 4), new(-2, -4), new(7, -7)];
        Point[] vectors = [.. points];

        matrix.TransformPoints(points);
        matrix.TransformVectors(vectors);

        // Points: (0.65, 1.05), (1.05, 1.45), (-0.55, -1.75), (3.05, -2.95).
        Assert.Equal([new(1, 1), new(1, 1), new(-1, -2), new(3, -3)], points);
        // Vectors: (0.4, 1.2), (0.8, 1.6), (-0.8, -1.6), (2.8, -2.8).
        Assert.Equal([new(0, 1), new(1, 2), new(-1, -2), new(3, -3)], vectors);
    }

    // The Point, PointF, array and span overloads all produce the same transformed coordinates.
    [Theory]
    [MemberData(nameof(TransformPointsAndVectors_TestData))]
    public void TransformPointsAndVectors_AllOverloads_ProduceEquivalentResults(float m11, float m12, float m21, float m22, float dx, float dy)
    {
        using Matrix matrix = new(m11, m12, m21, m22, dx, dy);
        Point[] source = [new(0, 0), new(1, 0), new(0, 1), new(-2, 4), new(3, -6)];

        PointF[] floatPoints = [.. source.Select(p => (PointF)p)];
        PointF[] floatVectors = [.. floatPoints];
        matrix.TransformPoints(floatPoints);
        matrix.TransformVectors(floatVectors);
        Point[] expectedPoints = [.. floatPoints.Select(Point.Round)];
        Point[] expectedVectors = [.. floatVectors.Select(Point.Round)];

        PointF[] floatSpanPoints = [.. source.Select(p => (PointF)p)];
        matrix.TransformPoints((ReadOnlySpan<PointF>)floatSpanPoints);
        Assert.Equal(floatPoints, floatSpanPoints);

        PointF[] floatSpanVectors = [.. source.Select(p => (PointF)p)];
        matrix.TransformVectors((ReadOnlySpan<PointF>)floatSpanVectors);
        Assert.Equal(floatVectors, floatSpanVectors);

        Point[] intPoints = [.. source];
        matrix.TransformPoints(intPoints);
        Assert.Equal(expectedPoints, intPoints);

        Point[] intSpanPoints = [.. source];
        matrix.TransformPoints((ReadOnlySpan<Point>)intSpanPoints);
        Assert.Equal(expectedPoints, intSpanPoints);

        Point[] intVectors = [.. source];
        matrix.TransformVectors(intVectors);
        Assert.Equal(expectedVectors, intVectors);

        Point[] intSpanVectors = [.. source];
        matrix.TransformVectors((ReadOnlySpan<Point>)intSpanVectors);
        Assert.Equal(expectedVectors, intSpanVectors);

        Point[] legacyVectors = [.. source];
        matrix.VectorTransformPoints(legacyVectors);
        Assert.Equal(expectedVectors, legacyVectors);

        Point[] legacySpanVectors = [.. source];
        matrix.VectorTransformPoints((ReadOnlySpan<Point>)legacySpanVectors);
        Assert.Equal(expectedVectors, legacySpanVectors);
    }

    // Transforming a slice of an array updates only the elements inside that slice.
    [Fact]
    public void TransformPointsAndVectors_SpanSlice_OnlyTransformsSlice()
    {
        using Matrix matrix = new(2, 0, 0, 3, 10, 20);

        Point[] points = [new(1, 1), new(2, 2), new(3, 3), new(4, 4)];
        matrix.TransformPoints(new ReadOnlySpan<Point>(points, 1, 2));
        Assert.Equal([new(1, 1), new(14, 26), new(16, 29), new(4, 4)], points);

        PointF[] pointFs = [new(1, 1), new(2, 2), new(3, 3), new(4, 4)];
        matrix.TransformPoints(new ReadOnlySpan<PointF>(pointFs, 1, 2));
        Assert.Equal([new(1, 1), new(14, 26), new(16, 29), new(4, 4)], pointFs);

        Point[] vectors = [new(1, 1), new(2, 2), new(3, 3), new(4, 4)];
        matrix.TransformVectors(new ReadOnlySpan<Point>(vectors, 1, 2));
        Assert.Equal([new(1, 1), new(4, 6), new(6, 9), new(4, 4)], vectors);

        PointF[] vectorFs = [new(1, 1), new(2, 2), new(3, 3), new(4, 4)];
        matrix.TransformVectors(new ReadOnlySpan<PointF>(vectorFs, 1, 2));
        Assert.Equal([new(1, 1), new(4, 6), new(6, 9), new(4, 4)], vectorFs);

        Point[] legacyVectors = [new(1, 1), new(2, 2), new(3, 3), new(4, 4)];
        matrix.VectorTransformPoints(new ReadOnlySpan<Point>(legacyVectors, 2, 1));
        Assert.Equal([new(1, 1), new(2, 2), new(6, 9), new(4, 4)], legacyVectors);
    }

    // Empty spans are rejected just like empty arrays, including the legacy VectorTransformPoints array overload.
    [Fact]
    public void TransformPointsAndVectors_EmptySpan_ThrowsArgumentException()
    {
        using Matrix matrix = new();
        AssertExtensions.Throws<ArgumentException>(null, () => matrix.TransformPoints(ReadOnlySpan<Point>.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => matrix.TransformPoints(ReadOnlySpan<PointF>.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => matrix.TransformVectors(ReadOnlySpan<Point>.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => matrix.TransformVectors(ReadOnlySpan<PointF>.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => matrix.VectorTransformPoints(ReadOnlySpan<Point>.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => matrix.VectorTransformPoints(Array.Empty<Point>()));
    }

    // The span overloads and the Point array TransformVectors overload reject a disposed matrix.
    [Fact]
    public void TransformPointsAndVectors_Disposed_ThrowsArgumentException()
    {
        Matrix disposedMatrix = CreateDisposedMatrix();
        Point[] points = new Point[1];
        PointF[] pointFs = new PointF[1];

        AssertExtensions.Throws<ArgumentException>(null, () => disposedMatrix.TransformPoints((ReadOnlySpan<Point>)points));
        AssertExtensions.Throws<ArgumentException>(null, () => disposedMatrix.TransformPoints((ReadOnlySpan<PointF>)pointFs));
        AssertExtensions.Throws<ArgumentException>(null, () => disposedMatrix.TransformVectors(points));
        AssertExtensions.Throws<ArgumentException>(null, () => disposedMatrix.TransformVectors((ReadOnlySpan<Point>)points));
        AssertExtensions.Throws<ArgumentException>(null, () => disposedMatrix.TransformVectors((ReadOnlySpan<PointF>)pointFs));
        AssertExtensions.Throws<ArgumentException>(null, () => disposedMatrix.VectorTransformPoints((ReadOnlySpan<Point>)points));
    }
}
