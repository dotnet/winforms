// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

/// <summary>
///  Tests the effect of affine composition on points.
/// </summary>
public partial class MatrixTests
{
    private static PointF[] CompositionPoints => [new(1, 2), new(-2, 1), PointF.Empty];

    // The starting transform maps (x, y) to (2x + 3, 3y - 4).
    private static Matrix CreateCompositionMatrix() => new(2, 0, 0, 3, 3, -4);

    [Theory]
    [InlineData(null, 17, -1, 15, 8, 13, 2)]
    [InlineData(MatrixOrder.Prepend, 17, -1, 15, 8, 13, 2)]
    [InlineData(MatrixOrder.Append, 7, -3, 4, 3, 1, -1)]
    public void Multiply_Composition_TransformsPoints(MatrixOrder? order, int x1, int y1, int x2, int y2, int x3, int y3)
    {
        // Multiplying by (y + 5, -x + 2) maps points differently before and after the starting transform.
        using Matrix matrix = CreateCompositionMatrix();
        using Matrix other = new(0, -1, 1, 0, 5, 2);
        if (order is MatrixOrder explicitOrder)
        {
            matrix.Multiply(other, explicitOrder);
        }
        else
        {
            matrix.Multiply(other);
        }

        AssertCompositionPoints(matrix, CompositionPoints, new(x1, y1), new(x2, y2), new(x3, y3));
        Assert.Equal([0, -1, 1, 0, 5, 2], other.Elements);
    }

    [Theory]
    [InlineData(null, 1, 17, -5, 14, -1, 11)]
    [InlineData(MatrixOrder.Prepend, 1, 17, -5, 14, -1, 11)]
    [InlineData(MatrixOrder.Append, 3, 7, -3, 4, 1, 1)]
    public void Translate_Composition_TransformsPoints(MatrixOrder? order, int x1, int y1, int x2, int y2, int x3, int y3)
    {
        // The starting transform scales a prepended offset but not an appended offset.
        using Matrix matrix = CreateCompositionMatrix();
        if (order is MatrixOrder explicitOrder)
        {
            matrix.Translate(offsetX: -2, offsetY: 5, order: explicitOrder);
        }
        else
        {
            matrix.Translate(offsetX: -2, offsetY: 5);
        }

        AssertCompositionPoints(matrix, CompositionPoints, new(x1, y1), new(x2, y2), new(x3, y3));
    }

    [Theory]
    [InlineData(null, -2f, 3f, -1, 12, 11, 9, 3, -4)]
    [InlineData(MatrixOrder.Prepend, -2f, 3f, -1, 12, 11, 9, 3, -4)]
    [InlineData(MatrixOrder.Append, -2f, 3f, -10, 9, 2, -9, -6, -12)]
    [InlineData(null, 2f, 0f, 7, -2, -5, -8, 3, -4)]
    [InlineData(MatrixOrder.Prepend, 2f, 0f, 7, -2, -5, -8, 3, -4)]
    [InlineData(MatrixOrder.Append, 2f, 0f, 10, 0, -2, 0, 6, 0)]
    [InlineData(null, 0f, 2f, 3, 8, 3, 2, 3, -4)]
    [InlineData(MatrixOrder.Prepend, 0f, 2f, 3, 8, 3, 2, 3, -4)]
    [InlineData(MatrixOrder.Append, 0f, 2f, 0, 6, 0, -6, 0, -8)]
    public void Scale_Composition_TransformsPoints(
        MatrixOrder? order, float scaleX, float scaleY, int x1, int y1, int x2, int y2, int x3, int y3)
    {
        // Reflect one axis or collapse either axis. Mixing X into Y makes the order affect more than the offset.
        using Matrix matrix = new(2, 1, 0, 3, 3, -4);
        if (order is MatrixOrder explicitOrder)
        {
            matrix.Scale(scaleX, scaleY, explicitOrder);
        }
        else
        {
            matrix.Scale(scaleX, scaleY);
        }

        AssertCompositionPoints(matrix, CompositionPoints, new(x1, y1), new(x2, y2), new(x3, y3));
    }

    [Theory]
    [InlineData(null, -1, -1, 1, -10, 3, -4)]
    [InlineData(MatrixOrder.Prepend, -1, -1, 1, -10, 3, -4)]
    [InlineData(MatrixOrder.Append, -2, 5, 1, -1, 4, 3)]
    public void Rotate_Composition_TransformsPoints(MatrixOrder? order, int x1, int y1, int x2, int y2, int x3, int y3)
    {
        // A quarter turn maps (x, y) to (-y, x); order determines whether the existing offset also turns.
        using Matrix matrix = CreateCompositionMatrix();
        if (order is MatrixOrder explicitOrder)
        {
            matrix.Rotate(angle: 90, order: explicitOrder);
        }
        else
        {
            matrix.Rotate(angle: 90);
        }

        AssertCompositionPoints(matrix, CompositionPoints, new(x1, y1), new(x2, y2), new(x3, y3));
    }

    [Theory]
    [InlineData(null, -3, 8, -5, 2)]
    [InlineData(MatrixOrder.Prepend, -3, 8, -5, 2)]
    [InlineData(MatrixOrder.Append, -3, 6, -6, 2)]
    public void RotateAt_Composition_KeepsCenterFixed(MatrixOrder? order, int x1, int y1, int x2, int y2)
    {
        // The starting transform fixes the center but stretches each axis differently.
        // Rotating before or after that stretch keeps the center fixed while moving nearby points differently.
        PointF center = new(-3, 2);
        PointF[] points = [center, new(-1, 2), new(-3, 3)];
        using Matrix matrix = CreateCompositionMatrix();
        if (order is MatrixOrder explicitOrder)
        {
            matrix.RotateAt(angle: 90, point: center, order: explicitOrder);
        }
        else
        {
            matrix.RotateAt(angle: 90, point: center);
        }

        AssertCompositionPoints(matrix, points, center, new(x1, y1), new(x2, y2));
    }

    [Theory]
    [InlineData(null, -2f, 1f, -3, 5, -5, -7, 3, -4)]
    [InlineData(MatrixOrder.Prepend, -2f, 1f, -3, 5, -5, -7, 3, -4)]
    [InlineData(MatrixOrder.Append, -2f, 1f, 1, 7, 1, -2, 11, -1)]
    [InlineData(null, -2f, 0f, -3, 2, -5, -1, 3, -4)]
    [InlineData(MatrixOrder.Prepend, -2f, 0f, -3, 2, -5, -1, 3, -4)]
    [InlineData(MatrixOrder.Append, -2f, 0f, 1, 2, 1, -1, 11, -4)]
    [InlineData(null, 0f, 1f, 5, 5, -1, -7, 3, -4)]
    [InlineData(MatrixOrder.Prepend, 0f, 1f, 5, 5, -1, -7, 3, -4)]
    [InlineData(MatrixOrder.Append, 0f, 1f, 5, 7, -1, -2, 3, -1)]
    public void Shear_Composition_TransformsPoints(
        MatrixOrder? order, float shearX, float shearY, int x1, int y1, int x2, int y2, int x3, int y3)
    {
        // Each shear factor changes only its own coordinate; exercise the two factors together and independently.
        using Matrix matrix = CreateCompositionMatrix();
        if (order is MatrixOrder explicitOrder)
        {
            matrix.Shear(shearX, shearY, explicitOrder);
        }
        else
        {
            matrix.Shear(shearX, shearY);
        }

        AssertCompositionPoints(matrix, CompositionPoints, new(x1, y1), new(x2, y2), new(x3, y3));
    }

    private static void AssertCompositionPoints(Matrix matrix, PointF[] points, params PointF[] expected)
    {
        matrix.TransformPoints(points);
        points.Should().BeApproximatelyEquivalentTo(expected, precision: 0.00001f);
    }
}
