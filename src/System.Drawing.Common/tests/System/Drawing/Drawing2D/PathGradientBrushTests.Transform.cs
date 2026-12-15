// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;

namespace System.Drawing.Drawing2D.Tests;

public partial class PathGradientBrushTests
{
    private static readonly PointF[] s_transformSquarePoints = [new(0, 0), new(20, 0), new(20, 20), new(0, 20)];

    // A solid red 20x20 square brush, so painted pixels are easy to distinguish from untouched ones.
    private static PathGradientBrush CreateTransformSquareBrush(WrapMode wrapMode = WrapMode.Clamp)
    {
        PathGradientBrush brush = new(s_transformSquarePoints, wrapMode);
        try
        {
            brush.CenterColor = Color.Red;
            brush.SurroundColors = [Color.Red];
            return brush;
        }
        catch
        {
            brush.Dispose();
            throw;
        }
    }

    private static Matrix CreateTransformBaseMatrix() => new(2, 0.5f, -1, 3, 5, 7);

    private static void ApplyTransformOperation(PathGradientBrush brush, string operation, MatrixOrder? order)
    {
        using Matrix operand = new(1, 2, 3, 4, 5, 6);
        switch (operation, order)
        {
            case ("Multiply", null):
                brush.MultiplyTransform(operand);
                break;
            case ("Multiply", MatrixOrder value):
                brush.MultiplyTransform(operand, value);
                break;
            case ("Translate", null):
                brush.TranslateTransform(10, -4);
                break;
            case ("Translate", MatrixOrder value):
                brush.TranslateTransform(10, -4, value);
                break;
            case ("Scale", null):
                brush.ScaleTransform(3, 0.5f);
                break;
            case ("Scale", MatrixOrder value):
                brush.ScaleTransform(3, 0.5f, value);
                break;
            case ("Rotate", null):
                brush.RotateTransform(30);
                break;
            case ("Rotate", MatrixOrder value):
                brush.RotateTransform(30, value);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation));
        }
    }

    private static void ApplyTransformOperation(Matrix matrix, string operation, MatrixOrder order)
    {
        using Matrix operand = new(1, 2, 3, 4, 5, 6);
        switch (operation)
        {
            case "Multiply":
                matrix.Multiply(operand, order);
                break;
            case "Translate":
                matrix.Translate(10, -4, order);
                break;
            case "Scale":
                matrix.Scale(3, 0.5f, order);
                break;
            case "Rotate":
                matrix.Rotate(30, order);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation));
        }
    }

    private static void AssertTransformElements(float[] expected, Matrix actual)
    {
        float[] elements = actual.Elements;
        Assert.Equal(expected.Length, elements.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], elements[i], 0.0001f);
        }
    }

    private static void AssertBrushTransformElements(float[] expected, PathGradientBrush brush)
    {
        using Matrix transform = brush.Transform;
        AssertTransformElements(expected, transform);
    }

    private static float[] GetBrushTransformElements(PathGradientBrush brush)
    {
        using Matrix transform = brush.Transform;
        return transform.Elements;
    }

    private static Bitmap FillWithTransformBrush(PathGradientBrush brush, int width, int height)
    {
        Bitmap bitmap = new(width, height);
        try
        {
            using Graphics graphics = Graphics.FromImage(bitmap);
            graphics.FillRectangle(brush, 0, 0, width, height);
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private static bool IsTransformPixelRed(Bitmap bitmap, int x, int y) =>
        bitmap.GetPixel(x, y).ToArgb() == Color.Red.ToArgb();

    private static bool IsTransformPixelEmpty(Bitmap bitmap, int x, int y) =>
        bitmap.GetPixel(x, y).A == 0;

    public static TheoryData<string, MatrixOrder> TransformOperationOrder_TestData() => new()
    {
        { "Multiply", MatrixOrder.Append },
        { "Multiply", MatrixOrder.Prepend },
        { "Translate", MatrixOrder.Append },
        { "Translate", MatrixOrder.Prepend },
        { "Scale", MatrixOrder.Append },
        { "Scale", MatrixOrder.Prepend },
        { "Rotate", MatrixOrder.Append },
        { "Rotate", MatrixOrder.Prepend }
    };

    public static TheoryData<string> TransformOperation_TestData() => new()
    {
        "Multiply",
        "Translate",
        "Scale",
        "Rotate"
    };

    // Each transform operation applied to an existing non-identity transform must compose in the
    // requested order exactly like the equivalent Matrix operation. Starting from a non-identity
    // transform makes Append and Prepend produce different results, so the order is really observed.
    [Theory]
    [MemberData(nameof(TransformOperationOrder_TestData))]
    public void TransformOperation_NonIdentityTransform_ComposesInRequestedOrder(string operation, MatrixOrder order)
    {
        using PathGradientBrush brush = new(s_transformSquarePoints);
        using Matrix baseMatrix = CreateTransformBaseMatrix();
        brush.Transform = baseMatrix;

        using Matrix expected = CreateTransformBaseMatrix();
        ApplyTransformOperation(expected, operation, order);
        using Matrix opposite = CreateTransformBaseMatrix();
        ApplyTransformOperation(opposite, operation, order == MatrixOrder.Append ? MatrixOrder.Prepend : MatrixOrder.Append);
        Assert.NotEqual(expected.Elements, opposite.Elements);

        ApplyTransformOperation(brush, operation, order);

        using Matrix actual = brush.Transform;
        AssertTransformElements(expected.Elements, actual);
    }

    // The overloads without a MatrixOrder argument must prepend the operation to the current transform.
    [Theory]
    [MemberData(nameof(TransformOperation_TestData))]
    public void TransformOperation_DefaultOrder_Prepends(string operation)
    {
        using PathGradientBrush brush = new(s_transformSquarePoints);
        using Matrix baseMatrix = CreateTransformBaseMatrix();
        brush.Transform = baseMatrix;

        using Matrix expected = CreateTransformBaseMatrix();
        ApplyTransformOperation(expected, operation, MatrixOrder.Prepend);

        ApplyTransformOperation(brush, operation, order: null);

        using Matrix actual = brush.Transform;
        AssertTransformElements(expected.Elements, actual);
    }

    // A chain of mixed-order operations accumulates exactly like the same chain on a Matrix, and
    // ResetTransform afterwards discards the whole chain so later operations start from identity.
    [Fact]
    public void TransformOperations_MixedOrderChainThenReset_MatchesMatrixAndRestartsFromIdentity()
    {
        using PathGradientBrush brush = new(s_transformSquarePoints);
        using Matrix expected = new();
        using Matrix operand = new(1, 0.5f, 0, 1, 3, 2);

        brush.TranslateTransform(5, 6, MatrixOrder.Append);
        expected.Translate(5, 6, MatrixOrder.Append);
        brush.RotateTransform(90, MatrixOrder.Prepend);
        expected.Rotate(90, MatrixOrder.Prepend);
        brush.ScaleTransform(2, 4, MatrixOrder.Append);
        expected.Scale(2, 4, MatrixOrder.Append);
        brush.MultiplyTransform(operand, MatrixOrder.Prepend);
        expected.Multiply(operand, MatrixOrder.Prepend);

        using (Matrix actual = brush.Transform)
        {
            AssertTransformElements(expected.Elements, actual);
        }

        brush.ResetTransform();
        using (Matrix reset = brush.Transform)
        {
            Assert.True(reset.IsIdentity);
        }

        brush.TranslateTransform(7, 8);
        AssertBrushTransformElements([1, 0, 0, 1, 7, 8], brush);
    }

    // The Transform getter returns a new copy each time; changing or disposing that copy must not
    // alter the brush.
    [Fact]
    public void Transform_Get_ReturnsIndependentCopy()
    {
        using PathGradientBrush brush = new(s_transformSquarePoints);
        using Matrix baseMatrix = CreateTransformBaseMatrix();
        brush.Transform = baseMatrix;
        float[] expected = baseMatrix.Elements;

        using Matrix first = brush.Transform;
        using Matrix second = brush.Transform;
        Assert.NotSame(first, second);

        first.Translate(100, 100);
        first.Rotate(45);
        AssertTransformElements(expected, second);
        first.Dispose();

        AssertBrushTransformElements(expected, brush);
    }

    // The Transform setter copies the matrix value; changing or disposing the source matrix after
    // assignment must not alter the brush.
    [Fact]
    public void Transform_Set_CopiesMatrixValue()
    {
        using PathGradientBrush brush = new(s_transformSquarePoints);
        using Matrix source = CreateTransformBaseMatrix();
        float[] expected = source.Elements;
        brush.Transform = source;

        source.Scale(10, 10);
        AssertBrushTransformElements(expected, brush);

        source.Dispose();
        AssertBrushTransformElements(expected, brush);
    }

    // Assigning an already disposed matrix is rejected and leaves the current transform intact.
    [Fact]
    public void Transform_SetDisposedMatrix_ThrowsArgumentExceptionAndPreservesTransform()
    {
        using PathGradientBrush brush = new(s_transformSquarePoints);
        using Matrix baseMatrix = CreateTransformBaseMatrix();
        brush.Transform = baseMatrix;
        Matrix disposed = new(1, 0, 0, 1, 50, 50);
        disposed.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.Transform = disposed);

        AssertBrushTransformElements(baseMatrix.Elements, brush);
    }

    // Every rejected transform request (null, non-invertible, out-of-range order for translate,
    // scale and rotate) must fail without partially applying anything to the existing transform.
    [Fact]
    public void TransformOperations_InvalidArguments_PreserveExistingTransform()
    {
        using PathGradientBrush brush = new(s_transformSquarePoints);
        using Matrix baseMatrix = CreateTransformBaseMatrix();
        using Matrix nonInvertible = new(123, 24, 82, 16, 47, 30);
        brush.Transform = baseMatrix;
        float[] expected = baseMatrix.Elements;

        AssertExtensions.Throws<ArgumentNullException>("value", () => brush.Transform = null);
        AssertBrushTransformElements(expected, brush);

        AssertExtensions.Throws<ArgumentNullException>("matrix", () => brush.MultiplyTransform(null, MatrixOrder.Append));
        AssertBrushTransformElements(expected, brush);

        AssertExtensions.Throws<ArgumentException>(null, () => brush.Transform = nonInvertible);
        AssertBrushTransformElements(expected, brush);

        AssertExtensions.Throws<ArgumentException>(null, () => brush.MultiplyTransform(nonInvertible, MatrixOrder.Prepend));
        AssertBrushTransformElements(expected, brush);

        AssertExtensions.Throws<ArgumentException>(null, () => brush.TranslateTransform(1, 1, (MatrixOrder)(-1)));
        AssertBrushTransformElements(expected, brush);

        AssertExtensions.Throws<ArgumentException>(null, () => brush.ScaleTransform(2, 2, (MatrixOrder)2));
        AssertBrushTransformElements(expected, brush);

        AssertExtensions.Throws<ArgumentException>(null, () => brush.RotateTransform(30, (MatrixOrder)(-1)));
        AssertBrushTransformElements(expected, brush);
    }

    // Unlike translate, scale and rotate, GDI+ does not validate the order passed to
    // MultiplyTransform: any value other than Prepend is applied as Append. This pins the existing
    // behavior so a change in validation is noticed (int.MinValue is covered by
    // MultiplyTransform_InvalidMatrixOrder_AppliedAsAppend).
    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public void MultiplyTransform_OutOfRangeOrder_IsAppliedAsAppend(int order)
    {
        using PathGradientBrush brush = new(s_transformSquarePoints);
        using Matrix baseMatrix = CreateTransformBaseMatrix();
        brush.Transform = baseMatrix;
        using Matrix expected = CreateTransformBaseMatrix();
        ApplyTransformOperation(expected, "Multiply", MatrixOrder.Append);

        ApplyTransformOperation(brush, "Multiply", (MatrixOrder)order);

        AssertBrushTransformElements(expected.Elements, brush);
    }

    // Scaling by zero is accepted even though it produces a non-invertible (all zero) transform that
    // could not be assigned through the Transform setter; ResetTransform recovers the identity.
    [Fact]
    public void ScaleTransform_Zero_ProducesZeroTransformThatResetRecovers()
    {
        using PathGradientBrush brush = new(s_transformSquarePoints);
        using Matrix baseMatrix = CreateTransformBaseMatrix();
        brush.Transform = baseMatrix;

        brush.ScaleTransform(0, 0);

        using (Matrix zero = brush.Transform)
        {
            Assert.False(zero.IsInvertible);
            AssertTransformElements([0, 0, 0, 0, 5, 7], zero);
        }

        brush.ResetTransform();
        using Matrix reset = brush.Transform;
        Assert.True(reset.IsIdentity);
    }

    // Wrap modes outside the defined range are rejected with InvalidEnumArgumentException naming the
    // property value, and the previously assigned wrap mode remains in effect.
    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    [InlineData(int.MaxValue)]
    public void WrapMode_SetOutOfRange_ThrowsInvalidEnumArgumentExceptionAndPreservesMode(int value)
    {
        using PathGradientBrush brush = new(s_transformSquarePoints, WrapMode.TileFlipXY);

        InvalidEnumArgumentException exception = Assert.Throws<InvalidEnumArgumentException>(() => brush.WrapMode = (WrapMode)value);

        Assert.Equal("value", exception.ParamName);
        Assert.Equal(WrapMode.TileFlipXY, brush.WrapMode);
    }

    // Wrap mode and transform are independent pieces of brush state; changing one must not alter
    // the other.
    [Fact]
    public void WrapModeAndTransform_ChangingOne_DoesNotAffectTheOther()
    {
        using PathGradientBrush brush = new(s_transformSquarePoints, WrapMode.TileFlipX);
        using Matrix baseMatrix = CreateTransformBaseMatrix();

        brush.Transform = baseMatrix;
        Assert.Equal(WrapMode.TileFlipX, brush.WrapMode);

        brush.WrapMode = WrapMode.Tile;
        AssertBrushTransformElements(baseMatrix.Elements, brush);

        brush.ResetTransform();
        Assert.Equal(WrapMode.Tile, brush.WrapMode);
    }

    // A clone copies the transform, wrap mode and path geometry/colors of the source brush.
    [Theory]
    [MemberData(nameof(WrapMode_TestData))]
    public void Clone_PreservesTransformWrapModeAndPathState(WrapMode wrapMode)
    {
        using PathGradientBrush source = CreateTransformSquareBrush(wrapMode);
        using Matrix baseMatrix = CreateTransformBaseMatrix();
        source.Transform = baseMatrix;
        source.CenterPoint = new PointF(5, 15);

        using PathGradientBrush clone = Assert.IsType<PathGradientBrush>(source.Clone());

        Assert.NotSame(source, clone);
        Assert.Equal(wrapMode, clone.WrapMode);
        AssertBrushTransformElements(baseMatrix.Elements, clone);
        Assert.Equal(source.Rectangle, clone.Rectangle);
        Assert.Equal(new PointF(5, 15), clone.CenterPoint);
        Assert.Equal(Color.Red.ToArgb(), clone.CenterColor.ToArgb());
        Assert.Equal(source.SurroundColors, clone.SurroundColors);
    }

    // Changing the transform, wrap mode, center point or colors of a clone leaves the source
    // untouched, and vice versa.
    [Fact]
    public void Clone_TransformWrapModeAndPathStateChanges_AreIndependent()
    {
        using PathGradientBrush source = CreateTransformSquareBrush(WrapMode.TileFlipY);
        using Matrix baseMatrix = CreateTransformBaseMatrix();
        source.Transform = baseMatrix;
        float[] baseElements = baseMatrix.Elements;
        PointF sourceCenter = source.CenterPoint;
        using PathGradientBrush clone = (PathGradientBrush)source.Clone();

        clone.RotateTransform(90, MatrixOrder.Append);
        clone.WrapMode = WrapMode.Clamp;
        clone.CenterPoint = new PointF(3, 17);
        clone.CenterColor = Color.Green;
        clone.SurroundColors = [Color.Yellow];
        float[] cloneElements = GetBrushTransformElements(clone);

        AssertBrushTransformElements(baseElements, source);
        Assert.Equal(WrapMode.TileFlipY, source.WrapMode);
        Assert.Equal(sourceCenter, source.CenterPoint);
        Assert.Equal(Color.Red.ToArgb(), source.CenterColor.ToArgb());
        Assert.Equal([Color.Red.ToArgb()], source.SurroundColors.Select(c => c.ToArgb()));

        source.ResetTransform();
        source.WrapMode = WrapMode.Tile;
        source.CenterPoint = new PointF(15, 2);
        source.CenterColor = Color.Blue;
        source.SurroundColors = [Color.Black];

        AssertBrushTransformElements(cloneElements, clone);
        Assert.Equal(WrapMode.Clamp, clone.WrapMode);
        Assert.Equal(new PointF(3, 17), clone.CenterPoint);
        Assert.Equal(Color.Green.ToArgb(), clone.CenterColor.ToArgb());
        Assert.Equal([Color.Yellow.ToArgb()], clone.SurroundColors.Select(c => c.ToArgb()));
        using Matrix cloneTransform = clone.Transform;
        Assert.False(cloneTransform.IsIdentity);
    }

    // Disposing the source does not invalidate a clone, and disposing a clone does not invalidate
    // the source: each owns its own native brush.
    [Fact]
    public void Clone_DisposingEitherBrush_LeavesTheOtherUsable()
    {
        using PathGradientBrush source = CreateTransformSquareBrush();
        source.TranslateTransform(20, 0);
        using PathGradientBrush survivingClone = (PathGradientBrush)source.Clone();
        source.Dispose();

        AssertBrushTransformElements([1, 0, 0, 1, 20, 0], survivingClone);
        Assert.Equal(WrapMode.Clamp, survivingClone.WrapMode);
        using (Bitmap bitmap = FillWithTransformBrush(survivingClone, 60, 20))
        {
            Assert.True(IsTransformPixelEmpty(bitmap, 10, 10));
            Assert.True(IsTransformPixelRed(bitmap, 30, 10));
        }

        using Matrix baseMatrix = CreateTransformBaseMatrix();
        using PathGradientBrush survivingSource = CreateTransformSquareBrush(WrapMode.TileFlipX);
        survivingSource.Transform = baseMatrix;
        using PathGradientBrush disposedClone = (PathGradientBrush)survivingSource.Clone();
        disposedClone.Dispose();

        AssertBrushTransformElements(baseMatrix.Elements, survivingSource);
        Assert.Equal(WrapMode.TileFlipX, survivingSource.WrapMode);
        AssertExtensions.Throws<ArgumentException>(null, () => disposedClone.WrapMode);
    }

    // Disposing twice is harmless, and every transform and wrap mode member of a disposed brush,
    // including setters and the default-order overloads, fails with ArgumentException.
    [Fact]
    public void Dispose_ThenTransformAndWrapModeMembers_ThrowArgumentException()
    {
        using Matrix matrix = new(1, 0, 0, 1, 2, 3);
        PathGradientBrush brush = new(s_transformSquarePoints);
        brush.Dispose();
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.Transform = matrix);
        AssertExtensions.Throws<ArgumentException>(null, () => brush.WrapMode = WrapMode.Tile);
        AssertExtensions.Throws<ArgumentException>(null, () => brush.MultiplyTransform(matrix));
        AssertExtensions.Throws<ArgumentException>(null, () => brush.TranslateTransform(1, 2));
        AssertExtensions.Throws<ArgumentException>(null, () => brush.ScaleTransform(2, 3));
        AssertExtensions.Throws<ArgumentException>(null, () => brush.RotateTransform(45));
        AssertExtensions.Throws<ArgumentException>(null, () => brush.Clone());
    }

    // On a disposed brush, null matrix arguments are still reported as ArgumentNullException because
    // argument validation happens before the native brush is used.
    [Fact]
    public void Dispose_ThenNullMatrix_ThrowsArgumentNullException()
    {
        PathGradientBrush brush = new(s_transformSquarePoints);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentNullException>("value", () => brush.Transform = null);
        AssertExtensions.Throws<ArgumentNullException>("matrix", () => brush.MultiplyTransform(null));
        AssertExtensions.Throws<ArgumentNullException>("matrix", () => brush.MultiplyTransform(null, MatrixOrder.Append));
    }

    // With Clamp the gradient paints only inside the (transformed) path; a translation moves the
    // painted area accordingly.
    [Fact]
    public void FillRectangle_TranslateTransform_MovesPaintedArea()
    {
        using PathGradientBrush brush = CreateTransformSquareBrush();

        using (Bitmap untransformed = FillWithTransformBrush(brush, 60, 20))
        {
            Assert.True(IsTransformPixelRed(untransformed, 10, 10));
            Assert.True(IsTransformPixelEmpty(untransformed, 30, 10));
        }

        brush.TranslateTransform(20, 0);

        using Bitmap translated = FillWithTransformBrush(brush, 60, 20);
        Assert.True(IsTransformPixelEmpty(translated, 10, 10));
        Assert.True(IsTransformPixelRed(translated, 30, 10));
        Assert.True(IsTransformPixelEmpty(translated, 50, 10));
    }

    // Translate then scale renders at different positions depending on the matrix order: appending
    // the scale also scales the translation (square covers x 40..80), prepending does not (x 20..60).
    [Theory]
    [InlineData(MatrixOrder.Append, 70, 30)]
    [InlineData(MatrixOrder.Prepend, 30, 70)]
    public void FillRectangle_TranslateThenScale_RendersAccordingToOrder(MatrixOrder order, int paintedX, int emptyX)
    {
        using PathGradientBrush brush = CreateTransformSquareBrush();
        brush.TranslateTransform(20, 0);
        brush.ScaleTransform(2, 1, order);

        using Bitmap bitmap = FillWithTransformBrush(brush, 100, 20);

        Assert.True(IsTransformPixelRed(bitmap, paintedX, 10));
        Assert.True(IsTransformPixelEmpty(bitmap, emptyX, 10));
        Assert.True(IsTransformPixelRed(bitmap, 50, 10));
    }

    // The wrap mode assigned through the property controls painting outside the 20x20 path: Clamp
    // leaves it unpainted, Tile repeats the gradient, and the flip modes mirror the neighboring tile
    // horizontally and/or vertically. The red center is placed near the top-left corner (4, 4), so a
    // repeated tile is reddest near (24, 4)/(4, 24) while a mirrored tile is reddest near (36, 4)/(4, 36).
    [Theory]
    [InlineData(WrapMode.Clamp, false, false)]
    [InlineData(WrapMode.Tile, false, false)]
    [InlineData(WrapMode.TileFlipX, true, false)]
    [InlineData(WrapMode.TileFlipY, false, true)]
    [InlineData(WrapMode.TileFlipXY, true, true)]
    public void FillRectangle_WrapMode_ControlsPaintingOutsidePath(WrapMode wrapMode, bool flipX, bool flipY)
    {
        using PathGradientBrush brush = new(s_transformSquarePoints);
        brush.CenterColor = Color.Red;
        brush.SurroundColors = [Color.Blue];
        brush.CenterPoint = new PointF(4, 4);
        brush.WrapMode = wrapMode;

        using Bitmap bitmap = FillWithTransformBrush(brush, 60, 60);

        Color center = bitmap.GetPixel(4, 4);
        Assert.Equal(255, center.A);
        Assert.True(center.R > center.B);
        if (wrapMode == WrapMode.Clamp)
        {
            Assert.True(IsTransformPixelEmpty(bitmap, 24, 4));
            Assert.True(IsTransformPixelEmpty(bitmap, 4, 24));
            Assert.True(IsTransformPixelEmpty(bitmap, 36, 36));
            return;
        }

        Color repeatedX = bitmap.GetPixel(24, 4);
        Color mirroredX = bitmap.GetPixel(36, 4);
        Color repeatedY = bitmap.GetPixel(4, 24);
        Color mirroredY = bitmap.GetPixel(4, 36);
        Assert.Equal(255, repeatedX.A);
        Assert.Equal(255, mirroredX.A);
        Assert.Equal(255, repeatedY.A);
        Assert.Equal(255, mirroredY.A);
        Assert.True(flipX ? mirroredX.R > repeatedX.R : repeatedX.R > mirroredX.R);
        Assert.True(flipY ? mirroredY.R > repeatedY.R : repeatedY.R > mirroredY.R);
    }

    // A clone renders with the transform it was cloned with, even after the source transform is
    // reset, proving the cloned native transform is independent.
    [Fact]
    public void FillRectangle_CloneAfterSourceReset_KeepsClonedTransform()
    {
        using PathGradientBrush source = CreateTransformSquareBrush();
        source.TranslateTransform(20, 0);
        using PathGradientBrush clone = (PathGradientBrush)source.Clone();
        source.ResetTransform();

        using Bitmap sourceBitmap = FillWithTransformBrush(source, 60, 20);
        using Bitmap cloneBitmap = FillWithTransformBrush(clone, 60, 20);

        Assert.True(IsTransformPixelRed(sourceBitmap, 10, 10));
        Assert.True(IsTransformPixelEmpty(sourceBitmap, 30, 10));
        Assert.True(IsTransformPixelEmpty(cloneBitmap, 10, 10));
        Assert.True(IsTransformPixelRed(cloneBitmap, 30, 10));
    }
}
