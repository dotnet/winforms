// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Numerics;

namespace System.Drawing.Drawing2D.Tests;

public partial class MatrixTests
{
    [Theory]
    [InlineData(MatrixOrder.Prepend, 0)]
    [InlineData(MatrixOrder.Append, 1)]
    public void MatrixOrder_NamedValues_HaveExpectedNumericValues(MatrixOrder order, int expected)
    {
        // The public order values match the native values passed to GDI+.
        Assert.Equal(expected, (int)order);
    }

    [Theory]
    [MemberData(nameof(MatrixElements_TestData))]
    public void Ctor_Matrix3x2(float m11, float m12, float m21, float m22, float dx, float dy, bool isIdentity, bool isInvertible)
    {
        Matrix3x2 matrix3X2 = new(m11, m12, m21, m22, dx, dy);
        using Matrix matrix = new(matrix3X2);
        Assert.Equal([m11, m12, m21, m22, dx, dy], matrix.Elements);
        Assert.Equal(matrix3X2, matrix.MatrixElements);
        Assert.Equal(isIdentity, matrix.IsIdentity);
        Assert.Equal(isInvertible, matrix.IsInvertible);
        Assert.Equal(dx, matrix.OffsetX);
        Assert.Equal(dy, matrix.OffsetY);
    }

    [Theory]
    [MemberData(nameof(MatrixElements_TestData))]
    public void MatrixElements_RoundTrip(float m11, float m12, float m21, float m22, float dx, float dy, bool isIdentity, bool isInvertible)
    {
        Matrix3x2 matrix3X2 = new(m11, m12, m21, m22, dx, dy);
        using Matrix matrix = new();
        matrix.MatrixElements = matrix3X2;
        Assert.Equal([m11, m12, m21, m22, dx, dy], matrix.Elements);
        Assert.Equal(matrix3X2, matrix.MatrixElements);
        Assert.Equal(isIdentity, matrix.IsIdentity);
        Assert.Equal(isInvertible, matrix.IsInvertible);
        Assert.Equal(dx, matrix.OffsetX);
        Assert.Equal(dy, matrix.OffsetY);
    }

    // The six-element, Matrix3x2 and unit-square-to-parallelogram constructors all describe the
    // same affine transform when given equivalent inputs.
    [Theory]
    [MemberData(nameof(MatrixElements_TestData))]
    public void Ctor_EquivalentInputs_ProduceEqualMatrices(float m11, float m12, float m21, float m22, float dx, float dy, bool isIdentity, bool isInvertible)
    {
        float[] expected = [m11, m12, m21, m22, dx, dy];
        PointF[] parallelogram = [new(dx, dy), new(m11 + dx, m12 + dy), new(m21 + dx, m22 + dy)];

        using Matrix fromElements = new(m11, m12, m21, m22, dx, dy);
        using Matrix fromMatrix3x2 = new(new Matrix3x2(m11, m12, m21, m22, dx, dy));
        using Matrix fromParallelogram = new(new RectangleF(0, 0, 1, 1), parallelogram);

        foreach (Matrix matrix in new[] { fromElements, fromMatrix3x2, fromParallelogram })
        {
            Assert.Equal(expected, matrix.Elements);
            Assert.Equal(isIdentity, matrix.IsIdentity);
            Assert.Equal(isInvertible, matrix.IsInvertible);
        }

        Assert.True(fromElements.Equals(fromMatrix3x2));
        Assert.True(fromElements.Equals(fromParallelogram));
        Assert.True(fromMatrix3x2.Equals(fromParallelogram));
    }

    public static TheoryData<Rectangle, Point[]> Ctor_Rectangle_Parallelogram_TestData => new()
    {
        { new Rectangle(1, 4, 8, 16), [new(32, 64), new(128, 256), new(512, 1024)] },
        { new Rectangle(-10, -20, 5, 10), [new(0, 0), new(5, 0), new(0, 10)] },
        { new Rectangle(0, 0, 4, 2), [new(10, 10), new(10, 14), new(8, 10)] },
        { new Rectangle(0, 0, -2, 4), [new(0, 0), new(2, 0), new(0, 4)] },
        { new Rectangle(0, 0, 2, -4), [new(0, 0), new(2, 0), new(0, 4)] },
    };

    // An integer rectangle-to-parallelogram matrix maps the rectangle's top-left, top-right and
    // bottom-left corners onto the three supplied parallelogram points. A negative width or height
    // is accepted and produces a mirrored transform.
    [Theory]
    [MemberData(nameof(Ctor_Rectangle_Parallelogram_TestData))]
    public void Ctor_Rectangle_Points_MapsCornersToParallelogram(Rectangle rect, Point[] plgpnts)
    {
        using Matrix matrix = new(rect, plgpnts);
        Point[] corners = [new(rect.Left, rect.Top), new(rect.Right, rect.Top), new(rect.Left, rect.Bottom)];
        matrix.TransformPoints(corners);
        Assert.Equal(plgpnts, corners);
    }

    // A floating-point rectangle with fractional bounds is mapped onto a parallelogram with fractional
    // vertices; the resulting elements are exact binary fractions so they can be compared precisely.
    [Fact]
    public void Ctor_RectangleF_FractionalPoints_MapsCornersToParallelogram()
    {
        RectangleF rect = new(0.5f, 0.25f, 2, 4);
        PointF[] parallelogram = [new(1, 2), new(2, 2.5f), new(0, 6)];

        using Matrix matrix = new(rect, parallelogram);
        Assert.Equal([0.5f, 0.25f, -0.25f, 1, 0.8125f, 1.625f], matrix.Elements);
        Assert.Equal(0.8125f, matrix.OffsetX);
        Assert.Equal(1.625f, matrix.OffsetY);
        Assert.False(matrix.IsIdentity);
        Assert.True(matrix.IsInvertible);

        PointF[] corners = [new(rect.Left, rect.Top), new(rect.Right, rect.Top), new(rect.Left, rect.Bottom)];
        matrix.TransformPoints(corners);
        Assert.Equal(parallelogram, corners);
    }

    // The integer rectangle overload keeps fractional scale factors when the parallelogram is smaller
    // than the source rectangle, rather than truncating them to whole numbers.
    [Fact]
    public void Ctor_Rectangle_Points_FractionalScale_ReturnsExpected()
    {
        using Matrix matrix = new(new Rectangle(0, 0, 4, 4), [new(0, 0), new(2, 0), new(0, 1)]);
        Assert.Equal([0.5f, 0, 0, 0.25f, 0, 0], matrix.Elements);
        Assert.True(matrix.IsInvertible);
    }

    // The parallelogram points array is only read by the constructor; later changes to it don't affect the matrix.
    [Fact]
    public void Ctor_RectangleF_Points_DoesNotRetainPointsArray()
    {
        PointF[] parallelogram = [new(0, 0), new(1, 0), new(0, 1)];
        using Matrix matrix = new(new RectangleF(0, 0, 1, 1), parallelogram);

        parallelogram[0] = new(10, 20);
        parallelogram[1] = new(30, 40);

        Assert.Equal([1, 0, 0, 1, 0, 0], matrix.Elements);
        Assert.True(matrix.IsIdentity);
    }

    // A clone owns its own native matrix: changing or disposing either the source or the clone leaves the other intact.
    [Fact]
    public void Clone_ChangesAndDisposal_AreIndependent()
    {
        Matrix3x2 original = new(1, 2, 3, 4, 5, 6);
        Matrix3x2 changed = new(7, 8, 9, 10, 11, 12);

        Matrix source = new(original);
        using Matrix clone = source.Clone();

        clone.MatrixElements = changed;
        Assert.Equal(original, source.MatrixElements);
        Assert.Equal(changed, clone.MatrixElements);
        Assert.False(source.Equals(clone));

        source.Reset();
        Assert.True(source.IsIdentity);
        Assert.Equal(changed, clone.MatrixElements);

        source.Dispose();
        Assert.Equal([7, 8, 9, 10, 11, 12], clone.Elements);
        Assert.Equal(11, clone.OffsetX);
        Assert.Equal(12, clone.OffsetY);
        Assert.False(clone.IsIdentity);

        // Disposing a clone first must not release the native matrix of its still-live source.
        using Matrix liveSource = new(original);
        Matrix disposedClone = liveSource.Clone();
        disposedClone.Dispose();
        Assert.Equal(original, liveSource.MatrixElements);
        Assert.Equal(5, liveSource.OffsetX);
        Assert.Equal(6, liveSource.OffsetY);
    }

    // Each Elements read returns a new snapshot array, so modifying it never changes the matrix.
    [Fact]
    public void Elements_ReturnsIndependentArray()
    {
        using Matrix matrix = new(1, 2, 3, 4, 5, 6);
        float[] first = matrix.Elements;
        float[] second = matrix.Elements;
        Assert.NotSame(first, second);

        first[0] = 100;
        first[4] = 200;

        Assert.Equal([1, 2, 3, 4, 5, 6], matrix.Elements);
        Assert.Equal(new Matrix3x2(1, 2, 3, 4, 5, 6), matrix.MatrixElements);
        Assert.Equal(5, matrix.OffsetX);
        Assert.Equal([1, 2, 3, 4, 5, 6], second);
    }

    // Reset restores the identity transform even from singular or non-finite matrices.
    [Theory]
    [InlineData(0, 0, 0, 0, 0, 0)]
    [InlineData(float.NaN, 0, 0, 1, 0, 0)]
    [InlineData(1, 0, 0, 1, float.PositiveInfinity, float.NegativeInfinity)]
    [InlineData(float.MaxValue, float.MinValue, float.Epsilon, -float.Epsilon, float.MaxValue, float.MinValue)]
    public void Reset_DegenerateMatrix_RestoresIdentity(float m11, float m12, float m21, float m22, float dx, float dy)
    {
        using Matrix matrix = new(m11, m12, m21, m22, dx, dy);
        Assert.False(matrix.IsIdentity);

        matrix.Reset();

        Assert.Equal(Matrix3x2.Identity, matrix.MatrixElements);
        Assert.Equal([1, 0, 0, 1, 0, 0], matrix.Elements);
        Assert.True(matrix.IsIdentity);
        Assert.True(matrix.IsInvertible);
        Assert.Equal(0, matrix.OffsetX);
        Assert.Equal(0, matrix.OffsetY);
    }

    // Dispose can be called repeatedly without throwing.
    [Fact]
    public void Dispose_MultipleTimes_Succeeds()
    {
        Matrix matrix = new(1, 2, 3, 4, 5, 6);
        matrix.Dispose();
        matrix.Dispose();
        AssertExtensions.Throws<ArgumentException>(null, () => matrix.Elements);
    }

    // After disposal, reading or writing MatrixElements fails instead of touching a released native matrix.
    [Fact]
    public void MatrixElements_Disposed_ThrowsArgumentException()
    {
        Matrix disposedMatrix = CreateDisposedMatrix();
        AssertExtensions.Throws<ArgumentException>(null, () => disposedMatrix.MatrixElements);
        AssertExtensions.Throws<ArgumentException>(null, () => disposedMatrix.MatrixElements = Matrix3x2.Identity);
    }

    // After disposal, the offset getters fail instead of touching a released native matrix.
    [Fact]
    public void Offset_Disposed_ThrowsArgumentException()
    {
        Matrix disposedMatrix = CreateDisposedMatrix();
        AssertExtensions.Throws<ArgumentException>(null, () => disposedMatrix.OffsetX);
        AssertExtensions.Throws<ArgumentException>(null, () => disposedMatrix.OffsetY);
    }
}
