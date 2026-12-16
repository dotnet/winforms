// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing.Imaging;

namespace System.Drawing.Drawing2D.Tests;

/// <summary>
///  Tests how wrap modes, transforms and cloning change the pixels a linear gradient paints.
/// </summary>
public partial class LinearGradientBrushTests
{
    private const int TransformSurfaceSize = 40;

    [Theory]
    [InlineData(WrapMode.Tile, false)]
    [InlineData(WrapMode.TileFlipX, true)]
    [InlineData(WrapMode.TileFlipY, false)]
    [InlineData(WrapMode.TileFlipXY, true)]
    public void WrapMode_Render_HorizontalGradient(WrapMode wrapMode, bool mirrorsAlternateTiles)
    {
        // A 10 pixel wide gradient repeats across a wider fill; modes that flip along the gradient (X) axis
        // mirror every other repetition, while TileFlipY behaves like Tile.
        using LinearGradientBrush brush = CreateHorizontalRedToBlueBrush();
        brush.WrapMode = wrapMode;
        using Bitmap bitmap = RenderTransformSurface(brush);

        AssertRedDominant(bitmap.GetPixel(1, 5));
        AssertBlueDominant(bitmap.GetPixel(8, 5));
        AssertRedDominant(bitmap.GetPixel(21, 5));
        AssertBlueDominant(bitmap.GetPixel(28, 5));

        if (mirrorsAlternateTiles)
        {
            AssertBlueDominant(bitmap.GetPixel(11, 5));
            AssertRedDominant(bitmap.GetPixel(18, 5));
        }
        else
        {
            AssertRedDominant(bitmap.GetPixel(11, 5));
            AssertBlueDominant(bitmap.GetPixel(18, 5));
        }
    }

    [Theory]
    [InlineData(WrapMode.Tile, false)]
    [InlineData(WrapMode.TileFlipX, true)]
    [InlineData(WrapMode.TileFlipY, false)]
    [InlineData(WrapMode.TileFlipXY, true)]
    public void WrapMode_Render_VerticalGradient(WrapMode wrapMode, bool mirrorsAlternateTiles)
    {
        // Wrapping follows the gradient direction, so a vertical gradient repeats down the fill. GDI+ applies
        // the flip axes in the brush's own gradient space, where X is always the gradient direction, so
        // TileFlipX (not TileFlipY) mirrors alternate vertical repetitions.
        using LinearGradientBrush brush = new(new Rectangle(0, 0, 10, 10), Color.Red, Color.Blue, LinearGradientMode.Vertical);
        brush.WrapMode = wrapMode;
        using Bitmap bitmap = RenderTransformSurface(brush);

        AssertRedDominant(bitmap.GetPixel(5, 1));
        AssertBlueDominant(bitmap.GetPixel(5, 8));

        if (mirrorsAlternateTiles)
        {
            AssertBlueDominant(bitmap.GetPixel(5, 11));
            AssertRedDominant(bitmap.GetPixel(5, 18));
        }
        else
        {
            AssertRedDominant(bitmap.GetPixel(5, 11));
            AssertBlueDominant(bitmap.GetPixel(5, 18));
        }
    }

    [Theory]
    [InlineData(WrapMode.Clamp)]
    [InlineData(WrapMode.Tile - 1)]
    [InlineData(WrapMode.Clamp + 1)]
    [InlineData((WrapMode)int.MinValue)]
    [InlineData((WrapMode)int.MaxValue)]
    public void WrapMode_SetRejected_PreservesWrapModeAndRendering(WrapMode wrapMode)
    {
        // GDI+ refuses Clamp; the managed setter rejects out-of-range values, including the integer extremes.
        using LinearGradientBrush brush = CreateHorizontalRedToBlueBrush();
        brush.WrapMode = WrapMode.TileFlipX;

        if (wrapMode == WrapMode.Clamp)
        {
            Exception exception = Assert.Throws<ArgumentException>(() => brush.WrapMode = wrapMode);
            Assert.IsNotType<InvalidEnumArgumentException>(exception);
        }
        else
        {
            InvalidEnumArgumentException exception = Assert.Throws<InvalidEnumArgumentException>(() => brush.WrapMode = wrapMode);
            Assert.Equal("value", exception.ParamName);
        }

        Assert.Equal(WrapMode.TileFlipX, brush.WrapMode);
        using Bitmap bitmap = RenderTransformSurface(brush);
        AssertBlueDominant(bitmap.GetPixel(11, 5));
        AssertRedDominant(bitmap.GetPixel(18, 5));
    }

    [Theory]
    [InlineData("Translate", null, 12, 5, 6, 5)]
    [InlineData("Translate", MatrixOrder.Prepend, 12, 5, 6, 5)]
    [InlineData("Translate", MatrixOrder.Append, 9, 5, 22, 5)]
    [InlineData("Multiply", null, 12, 5, 6, 5)]
    [InlineData("Multiply", MatrixOrder.Prepend, 12, 5, 6, 5)]
    [InlineData("Multiply", MatrixOrder.Append, 9, 5, 22, 5)]
    [InlineData("Scale", null, 9, 5, 22, 5)]
    [InlineData("Scale", MatrixOrder.Prepend, 9, 5, 22, 5)]
    [InlineData("Scale", MatrixOrder.Append, 12, 5, 6, 5)]
    [InlineData("Rotate", null, 20, 4, 20, 10)]
    [InlineData("Rotate", MatrixOrder.Prepend, 20, 4, 20, 10)]
    [InlineData("Rotate", MatrixOrder.Append, 20, 6, 20, 3)]
    public void TransformOperations_Render_FollowMatrixOrder(string operation, MatrixOrder? order, int redX, int redY, int blueX, int blueY)
    {
        // The second operation runs before the first one for Prepend (the default) and after it for Append,
        // which moves where the repeating 10 pixel gradient starts.
        using LinearGradientBrush brush = CreateHorizontalRedToBlueBrush();
        using (Matrix initial = brush.Transform)
        {
            Assert.True(initial.IsIdentity);
        }

        switch (operation)
        {
            case "Translate":
                brush.ScaleTransform(2, 1);
                if (order is { } translateOrder)
                {
                    brush.TranslateTransform(5, 0, translateOrder);
                }
                else
                {
                    brush.TranslateTransform(5, 0);
                }

                break;
            case "Multiply":
                brush.ScaleTransform(2, 1);
                using (Matrix translation = new(1, 0, 0, 1, 5, 0))
                {
                    if (order is { } multiplyOrder)
                    {
                        brush.MultiplyTransform(translation, multiplyOrder);
                    }
                    else
                    {
                        brush.MultiplyTransform(translation);
                    }
                }

                break;
            case "Scale":
                brush.TranslateTransform(5, 0);
                if (order is { } scaleOrder)
                {
                    brush.ScaleTransform(2, 1, scaleOrder);
                }
                else
                {
                    brush.ScaleTransform(2, 1);
                }

                break;
            case "Rotate":
                brush.TranslateTransform(5, 2);
                if (order is { } rotateOrder)
                {
                    brush.RotateTransform(90, rotateOrder);
                }
                else
                {
                    brush.RotateTransform(90);
                }

                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation));
        }

        using Bitmap bitmap = RenderTransformSurface(brush);
        AssertRedDominant(bitmap.GetPixel(redX, redY));
        AssertBlueDominant(bitmap.GetPixel(blueX, blueY));
    }

    [Fact]
    public void ResetTransform_Render_RestoresUnrotatedGradient()
    {
        // An angled brush stores its rotation in the transform; resetting it paints the gradient left to right.
        using LinearGradientBrush brush = new(new Rectangle(0, 0, 10, 10), Color.Red, Color.Blue, 90f);
        using (Bitmap rotated = RenderTransformSurface(brush))
        {
            AssertRedDominant(rotated.GetPixel(8, 1));
            AssertBlueDominant(rotated.GetPixel(1, 8));
        }

        brush.ResetTransform();

        using Matrix transform = brush.Transform;
        Assert.True(transform.IsIdentity);
        using Bitmap reset = RenderTransformSurface(brush);
        AssertRedDominant(reset.GetPixel(1, 8));
        AssertBlueDominant(reset.GetPixel(8, 1));
    }

    [Fact]
    public void Transform_Get_ReturnsIndependentCopy()
    {
        // Each read returns a new matrix; changing or disposing it does not change the brush.
        using LinearGradientBrush brush = CreateHorizontalRedToBlueBrush();
        brush.TranslateTransform(5, 0);
        using Matrix first = brush.Transform;
        Matrix second = brush.Transform;

        Assert.NotSame(first, second);
        second.Rotate(90);
        second.Dispose();
        first.Scale(3, 3);

        using Matrix current = brush.Transform;
        AssertElementsNear([1f, 0f, 0f, 1f, 5f, 0f], current.Elements);
        using Bitmap bitmap = RenderTransformSurface(brush);
        AssertRedDominant(bitmap.GetPixel(6, 5));
        AssertBlueDominant(bitmap.GetPixel(4, 5));
    }

    [Fact]
    public void Transform_Set_CopiesMatrix()
    {
        // The brush copies the assigned matrix, so later edits to or disposal of the source have no effect.
        using LinearGradientBrush brush = CreateHorizontalRedToBlueBrush();
        Matrix source = new(1, 0, 0, 1, 5, 0);
        brush.Transform = source;

        source.Rotate(90);
        source.Dispose();

        using Matrix current = brush.Transform;
        AssertElementsNear([1f, 0f, 0f, 1f, 5f, 0f], current.Elements);
        using Bitmap bitmap = RenderTransformSurface(brush);
        AssertRedDominant(bitmap.GetPixel(6, 5));
        AssertBlueDominant(bitmap.GetPixel(4, 5));
    }

    [Fact]
    public void Transform_Get_RemainsUsableAfterBrushDisposed()
    {
        // The returned matrix owns its native handle, so it outlives the brush it was read from.
        LinearGradientBrush brush = CreateHorizontalRedToBlueBrush();
        brush.TranslateTransform(5, 7);
        using Matrix transform = brush.Transform;
        brush.Dispose();

        transform.Scale(2, 2, MatrixOrder.Append);
        AssertElementsNear([2f, 0f, 0f, 2f, 10f, 14f], transform.Elements);
    }

    [Fact]
    public void Transform_SetDisposedMatrix_ThrowsArgumentExceptionAndPreservesTransform()
    {
        // A disposed matrix has no native handle, so the assignment is rejected and the brush keeps its transform.
        using LinearGradientBrush brush = CreateHorizontalRedToBlueBrush();
        brush.TranslateTransform(5, 0);
        Matrix disposed = new();
        disposed.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.Transform = disposed);

        using Matrix current = brush.Transform;
        AssertElementsNear([1f, 0f, 0f, 1f, 5f, 0f], current.Elements);
    }

    [Fact]
    public void Transform_SetNonInvertibleMatrix_ThrowsArgumentExceptionAndPreservesTransform()
    {
        // A singular matrix cannot map device points back into the gradient, so GDI+ rejects it.
        using LinearGradientBrush brush = CreateHorizontalRedToBlueBrush();
        brush.TranslateTransform(5, 0);
        using Matrix singular = new(123, 24, 82, 16, 47, 30);

        AssertExtensions.Throws<ArgumentException>(null, () => brush.Transform = singular);

        using Matrix current = brush.Transform;
        AssertElementsNear([1f, 0f, 0f, 1f, 5f, 0f], current.Elements);
    }

    [Fact]
    public void Clone_CopiesWrapModeTransformAndGammaCorrection()
    {
        // A clone carries the wrap mode, transform and gamma setting, so it paints the same pixels.
        using LinearGradientBrush brush = CreateHorizontalRedToBlueBrush();
        brush.WrapMode = WrapMode.TileFlipX;
        brush.ScaleTransform(2, 1);
        brush.TranslateTransform(3, 0, MatrixOrder.Append);
        brush.GammaCorrection = true;

        using LinearGradientBrush clone = Assert.IsType<LinearGradientBrush>(brush.Clone());

        Assert.Equal(WrapMode.TileFlipX, clone.WrapMode);
        Assert.True(clone.GammaCorrection);
        using Matrix expected = brush.Transform;
        using Matrix actual = clone.Transform;
        Assert.Equal(expected.Elements, actual.Elements);
        Assert.Equal(brush.Rectangle, clone.Rectangle);
        Assert.Equal(brush.LinearColors, clone.LinearColors);

        using Bitmap original = RenderTransformSurface(brush);
        using Bitmap cloned = RenderTransformSurface(clone);
        AssertSamePixels(original, cloned);
    }

    [Fact]
    public void Clone_ChangesAreIndependent()
    {
        // The clone owns a separate native brush, so changing either brush leaves the other untouched.
        using LinearGradientBrush brush = CreateHorizontalRedToBlueBrush();
        brush.TranslateTransform(5, 0);
        using LinearGradientBrush clone = (LinearGradientBrush)brush.Clone();

        clone.WrapMode = WrapMode.TileFlipXY;
        clone.RotateTransform(90);
        brush.ScaleTransform(2, 1, MatrixOrder.Append);

        Assert.Equal(WrapMode.Tile, brush.WrapMode);
        Assert.Equal(WrapMode.TileFlipXY, clone.WrapMode);
        using Matrix brushTransform = brush.Transform;
        using Matrix cloneTransform = clone.Transform;
        AssertElementsNear([2f, 0f, 0f, 1f, 10f, 0f], brushTransform.Elements);
        AssertElementsNear([0f, 1f, -1f, 0f, 5f, 0f], cloneTransform.Elements);

        // The brush now repeats every 20 pixels starting at x = 10; the clone runs top to bottom.
        using Bitmap brushBitmap = RenderTransformSurface(brush);
        AssertRedDominant(brushBitmap.GetPixel(12, 5));
        AssertBlueDominant(brushBitmap.GetPixel(6, 5));
        using Bitmap cloneBitmap = RenderTransformSurface(clone);
        AssertRedDominant(cloneBitmap.GetPixel(20, 1));
        AssertBlueDominant(cloneBitmap.GetPixel(20, 8));
    }

    [Fact]
    public void Clone_RemainsUsableAfterOriginalDisposed()
    {
        // Disposing the source brush releases only its own native handle; the clone keeps painting.
        LinearGradientBrush brush = CreateHorizontalRedToBlueBrush();
        brush.WrapMode = WrapMode.TileFlipX;
        using LinearGradientBrush clone = (LinearGradientBrush)brush.Clone();
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.WrapMode);
        Assert.Equal(WrapMode.TileFlipX, clone.WrapMode);
        clone.TranslateTransform(1, 0);

        using Bitmap bitmap = RenderTransformSurface(clone);
        AssertRedDominant(bitmap.GetPixel(2, 5));
        AssertBlueDominant(bitmap.GetPixel(12, 5));
    }

    private static LinearGradientBrush CreateHorizontalRedToBlueBrush() =>
        new(new Point(0, 0), new Point(10, 0), Color.Red, Color.Blue);

    private static Bitmap RenderTransformSurface(LinearGradientBrush brush)
    {
        Bitmap bitmap = new(TransformSurfaceSize, TransformSurfaceSize, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.FillRectangle(brush, 0, 0, TransformSurfaceSize, TransformSurfaceSize);
        return bitmap;
    }

    private static void AssertRedDominant(Color color) =>
        Assert.True(color.R - color.B >= 100, $"Expected a mostly red pixel but got {color}.");

    private static void AssertBlueDominant(Color color) =>
        Assert.True(color.B - color.R >= 100, $"Expected a mostly blue pixel but got {color}.");

    private static void AssertElementsNear(float[] expected, float[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], actual[i], 0.0001f);
        }
    }

    private static void AssertSamePixels(Bitmap expected, Bitmap actual)
    {
        for (int y = 0; y < expected.Height; y++)
        {
            for (int x = 0; x < expected.Width; x++)
            {
                Assert.Equal(expected.GetPixel(x, y), actual.GetPixel(x, y));
            }
        }
    }
}
