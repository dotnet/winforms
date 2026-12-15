// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;

namespace System.Drawing.Tests;

/// <summary>
///  Tests the effect of texture-brush transforms on rendered pixels.
/// </summary>
public partial class TextureBrushTests
{
    [Theory]
    [InlineData(null, KnownColor.Red, KnownColor.Green)]
    [InlineData(MatrixOrder.Prepend, KnownColor.Red, KnownColor.Green)]
    [InlineData(MatrixOrder.Append, KnownColor.Green, KnownColor.Red)]
    public void MultiplyTransform_Order_ChangesSamplingWithoutRetainingArgument(
        MatrixOrder? order, KnownColor first, KnownColor second)
    {
        // Scaling before translation keeps the four-pixel shift; scaling afterward doubles it.
        using Bitmap image = CreateTransformTexture();
        using TextureBrush brush = new(image);
        brush.TranslateTransform(4, 0);
        using Matrix scale = new(2, 0, 0, 1, 0, 0);

        if (order is { } explicitOrder)
        {
            brush.MultiplyTransform(scale, explicitOrder);
        }
        else
        {
            brush.MultiplyTransform(scale);
        }

        Assert.Equal(new float[] { 2, 0, 0, 1, 0, 0 }, scale.Elements);
        scale.Reset();
        scale.Dispose();
        VerifyTextureSamples(brush, (6, 2, Color.FromKnownColor(first)), (10, 2, Color.Red), (14, 2, Color.FromKnownColor(second)));
    }

    [Theory]
    [InlineData(null, KnownColor.Green, KnownColor.Red)]
    [InlineData(MatrixOrder.Prepend, KnownColor.Green, KnownColor.Red)]
    [InlineData(MatrixOrder.Append, KnownColor.Red, KnownColor.Green)]
    public void TranslateTransform_Order_ChangesSampling(MatrixOrder? order, KnownColor first, KnownColor second)
    {
        // Translating before a horizontal scale doubles the shift; translating afterward does not.
        using Bitmap image = CreateTransformTexture();
        using TextureBrush brush = new(image);
        brush.ScaleTransform(2, 1);

        if (order is { } explicitOrder)
        {
            brush.TranslateTransform(4, 0, explicitOrder);
        }
        else
        {
            brush.TranslateTransform(4, 0);
        }

        VerifyTextureSamples(brush, (6, 2, Color.FromKnownColor(first)), (10, 2, Color.Red), (14, 2, Color.FromKnownColor(second)));
    }

    [Theory]
    [InlineData(null, KnownColor.Red, KnownColor.Blue)]
    [InlineData(MatrixOrder.Prepend, KnownColor.Red, KnownColor.Blue)]
    [InlineData(MatrixOrder.Append, KnownColor.Blue, KnownColor.Red)]
    public void ScaleTransform_Order_ChangesSampling(MatrixOrder? order, KnownColor first, KnownColor second)
    {
        // Scaling vertically before translation keeps the original shift; scaling afterward doubles it.
        using Bitmap image = CreateTransformTexture();
        using TextureBrush brush = new(image);
        brush.TranslateTransform(0, 4);

        if (order is { } explicitOrder)
        {
            brush.ScaleTransform(1, 2, explicitOrder);
        }
        else
        {
            brush.ScaleTransform(1, 2);
        }

        VerifyTextureSamples(brush, (2, 6, Color.FromKnownColor(first)), (2, 10, Color.Red), (2, 14, Color.FromKnownColor(second)));
    }

    [Theory]
    [InlineData(null, KnownColor.Red, KnownColor.Blue)]
    [InlineData(MatrixOrder.Prepend, KnownColor.Red, KnownColor.Blue)]
    [InlineData(MatrixOrder.Append, KnownColor.Green, KnownColor.Yellow)]
    public void RotateTransform_Order_ChangesSampling(MatrixOrder? order, KnownColor first, KnownColor second)
    {
        // Appending a quarter turn rotates the existing translation from (5, 2) to (-2, 5).
        using Bitmap image = CreateTransformTexture();
        using TextureBrush brush = new(image);
        brush.TranslateTransform(5, 2);

        if (order is { } explicitOrder)
        {
            brush.RotateTransform(90, explicitOrder);
        }
        else
        {
            brush.RotateTransform(90);
        }

        VerifyTextureSamples(brush, (3, 2, Color.FromKnownColor(first)), (7, 3, Color.FromKnownColor(second)));
    }

    [Fact]
    public void Transform_GetSetAndReset_KeepMatricesIndependent()
    {
        // The setter copies its argument, the getter returns a snapshot, and reset restores untransformed sampling.
        using Bitmap image = CreateTransformTexture();
        using TextureBrush brush = new(image);
        using Matrix input = new(1, 0, 0, 1, 4, 4);
        brush.Transform = input;
        input.Reset();
        input.Dispose();

        using Matrix returned = brush.Transform;
        using Matrix snapshot = brush.Transform;
        returned.Reset();
        returned.Dispose();
        Assert.Equal(new float[] { 1, 0, 0, 1, 4, 4 }, snapshot.Elements);
        VerifyTextureSamples(brush, (2, 2, Color.Yellow), (6, 6, Color.Red));

        brush.ResetTransform();
        using Matrix reset = brush.Transform;
        Assert.True(reset.IsIdentity);
        Assert.Equal(new float[] { 1, 0, 0, 1, 4, 4 }, snapshot.Elements);
        VerifyTextureSamples(brush, (2, 2, Color.Red), (6, 6, Color.Yellow));
    }

    [Fact]
    public void Transform_SetNonInvertibleMatrix_LeavesTransformUnchanged()
    {
        // A matrix that collapses the image onto a line is rejected without replacing the current transform.
        using Bitmap image = CreateTransformTexture();
        using TextureBrush brush = new(image);
        using Matrix original = new(1, 0, 0, 1, 4, 4);
        using Matrix singular = new(1, 2, 2, 4, 0, 0);
        brush.Transform = original;

        AssertExtensions.Throws<ArgumentException>(null, () => brush.Transform = singular);
        using Matrix actual = brush.Transform;
        Assert.Equal(original, actual);
    }

    private static Bitmap CreateTransformTexture()
    {
        const int BlockSize = 4;
        Bitmap image = new(BlockSize * 2, BlockSize * 2);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.FillRectangle(Brushes.Red, 0, 0, BlockSize, BlockSize);
        graphics.FillRectangle(Brushes.Green, BlockSize, 0, BlockSize, BlockSize);
        graphics.FillRectangle(Brushes.Blue, 0, BlockSize, BlockSize, BlockSize);
        graphics.FillRectangle(Brushes.Yellow, BlockSize, BlockSize, BlockSize, BlockSize);

        return image;
    }

    private static void VerifyTextureSamples(TextureBrush brush, params (int X, int Y, Color Expected)[] samples)
    {
        using Bitmap target = new(16, 16);
        using Graphics graphics = Graphics.FromImage(target);
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        graphics.FillRectangle(brush, 0, 0, target.Width, target.Height);

        foreach (var (x, y, expected) in samples)
        {
            Color actual = target.GetPixel(x, y);
            Assert.True(expected.ToArgb() == actual.ToArgb(), $"Pixel ({x}, {y}): expected {expected}, got {actual}.");
        }
    }
}
