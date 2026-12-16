// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace System.Drawing.Tests;

public partial class TextureBrushTests
{
    public static IEnumerable<TheoryDataRow<Image, PixelFormat, Size>> Ctor_Bitmap_TestData()
    {
        yield return new(new Bitmap(10, 10), PixelFormat.Format32bppPArgb, new Size(10, 10));
        yield return new(new Metafile(Helpers.GetTestBitmapPath("telescope_01.wmf")), PixelFormat.Format32bppArgb, new Size(490, 654));
    }

    [Theory]
    [MemberData(nameof(Ctor_Bitmap_TestData))]
    public void Ctor_Bitmap(Image bitmap, PixelFormat expectedPixelFormat, Size expectedSize)
    {
        try
        {
            using TextureBrush brush = new(bitmap);
            using Matrix matrix = new();
            Bitmap brushImage = Assert.IsType<Bitmap>(brush.Image);
            Assert.NotSame(bitmap, brushImage);
            Assert.Equal(expectedPixelFormat, brushImage.PixelFormat);
            Assert.Equal(expectedSize, brushImage.Size);
            Assert.Equal(matrix, brush.Transform);
            Assert.Equal(WrapMode.Tile, brush.WrapMode);
        }
        finally
        {
            bitmap.Dispose();
        }
    }

    [Fact]
    public void Ctor_BitmapFromIconHandle_Success()
    {
        using Icon icon = new(Helpers.GetTestBitmapPath("10x16_one_entry_32bit.ico"));
        using var image = Bitmap.FromHicon(icon.Handle);
        Ctor_Bitmap(image, PixelFormat.Format32bppPArgb, new Size(11, 22));
    }

    public static IEnumerable<TheoryDataRow<Image, WrapMode, PixelFormat, Size>> Ctor_Image_WrapMode_TestData()
    {
        foreach (TheoryDataRow<Image, PixelFormat, Size> data in Ctor_Bitmap_TestData())
        {
            var (image, pixelFormat, size) = data.Data;
            yield return new((Image)image.Clone(), WrapMode.Clamp, pixelFormat, size);
            yield return new((Image)image.Clone(), WrapMode.Tile, pixelFormat, size);
            yield return new((Image)image.Clone(), WrapMode.TileFlipX, pixelFormat, size);
            yield return new((Image)image.Clone(), WrapMode.TileFlipXY, pixelFormat, size);
            yield return new((Image)image.Clone(), WrapMode.TileFlipY, pixelFormat, size);
        }
    }

    [Theory]
    [MemberData(nameof(Ctor_Image_WrapMode_TestData))]
    public void Ctor_Image_WrapMode(Image image, WrapMode wrapMode, PixelFormat expectedPixelFormat, Size expectedSize)
    {
        try
        {
            using TextureBrush brush = new(image, wrapMode);
            using Matrix matrix = new();
            Bitmap brushImage = Assert.IsType<Bitmap>(brush.Image);
            Assert.NotSame(image, brushImage);
            Assert.Equal(expectedPixelFormat, brushImage.PixelFormat);
            Assert.Equal(expectedSize, brushImage.Size);
            Assert.Equal(matrix, brush.Transform);
            Assert.Equal(wrapMode, brush.WrapMode);
        }
        finally
        {
            image.Dispose();
        }
    }

    public static IEnumerable<TheoryDataRow<Image, Rectangle>> Ctor_Image_Rectangle_TestData()
    {
        yield return new(new Bitmap(10, 10), new Rectangle(0, 0, 10, 10));
        yield return new(new Bitmap(10, 10), new Rectangle(5, 5, 5, 5));
    }

    [Theory]
    [MemberData(nameof(Ctor_Image_Rectangle_TestData))]
    public void Ctor_Image_Rectangle(Image image, Rectangle rectangle)
    {
        try
        {
            using TextureBrush brush = new(image, rectangle);
            using Matrix matrix = new();
            Bitmap brushImage = Assert.IsType<Bitmap>(brush.Image);
            Assert.NotSame(image, brushImage);
            Assert.Equal(PixelFormat.Format32bppPArgb, brushImage.PixelFormat);
            Assert.Equal(rectangle.Size, brushImage.Size);
            Assert.Equal(matrix, brush.Transform);
            Assert.Equal(WrapMode.Tile, brush.WrapMode);
        }
        finally
        {
            image.Dispose();
        }
    }

    [Theory]
    [MemberData(nameof(Ctor_Image_Rectangle_TestData))]
    public void Ctor_Image_RectangleF(Image image, Rectangle rectangle)
    {
        try
        {
            using TextureBrush brush = new(image, (RectangleF)rectangle);
            using Matrix matrix = new();
            Bitmap brushImage = Assert.IsType<Bitmap>(brush.Image);
            Assert.NotSame(image, brushImage);
            Assert.Equal(PixelFormat.Format32bppPArgb, brushImage.PixelFormat);
            Assert.Equal(rectangle.Size, brushImage.Size);
            Assert.Equal(matrix, brush.Transform);
            Assert.Equal(WrapMode.Tile, brush.WrapMode);
        }
        finally
        {
            image.Dispose();
        }
    }

    public static IEnumerable<TheoryDataRow<Image, WrapMode, Rectangle>> Ctor_Image_WrapMode_Rectangle_TestData()
    {
        foreach (TheoryDataRow<Image, Rectangle> data in Ctor_Image_Rectangle_TestData())
        {
            var (image, rectangle) = data.Data;
            yield return new((Image)image.Clone(), WrapMode.Clamp, rectangle);
            yield return new((Image)image.Clone(), WrapMode.Tile, rectangle);
            yield return new((Image)image.Clone(), WrapMode.TileFlipX, rectangle);
            yield return new((Image)image.Clone(), WrapMode.TileFlipXY, rectangle);
            yield return new((Image)image.Clone(), WrapMode.TileFlipY, rectangle);
        }
    }

    [Theory]
    [MemberData(nameof(Ctor_Image_WrapMode_Rectangle_TestData))]
    public void Ctor_Image_WrapMode_Rectangle(Image image, WrapMode wrapMode, Rectangle rectangle)
    {
        try
        {
            using TextureBrush brush = new(image, wrapMode, rectangle);
            using Matrix matrix = new();
            Bitmap brushImage = Assert.IsType<Bitmap>(brush.Image);
            Assert.NotSame(image, brushImage);
            Assert.Equal(PixelFormat.Format32bppPArgb, brushImage.PixelFormat);
            Assert.Equal(rectangle.Size, brushImage.Size);
            Assert.Equal(matrix, brush.Transform);
            Assert.Equal(wrapMode, brush.WrapMode);
        }
        finally
        {
            image.Dispose();
        }
    }

    [Theory]
    [MemberData(nameof(Ctor_Image_WrapMode_Rectangle_TestData))]
    public void Ctor_Image_WrapMode_RectangleF(Image image, WrapMode wrapMode, Rectangle rectangle)
    {
        try
        {
            using TextureBrush brush = new(image, wrapMode, (RectangleF)rectangle);
            using Matrix matrix = new();
            Bitmap brushImage = Assert.IsType<Bitmap>(brush.Image);
            Assert.NotSame(image, brushImage);
            Assert.Equal(PixelFormat.Format32bppPArgb, brushImage.PixelFormat);
            Assert.Equal(rectangle.Size, brushImage.Size);
            Assert.Equal(matrix, brush.Transform);
            Assert.Equal(wrapMode, brush.WrapMode);
        }
        finally
        {
            image.Dispose();
        }
    }

    public static IEnumerable<TheoryDataRow<Image, Rectangle, ImageAttributes?, WrapMode>> Ctor_Image_Rectangle_ImageAttributes_TestData()
    {
        foreach (TheoryDataRow<Image, Rectangle> data in Ctor_Image_Rectangle_TestData())
        {
            var (image, rectangle) = data.Data;
            yield return new((Image)image.Clone(), rectangle, null, WrapMode.Tile);
            yield return new((Image)image.Clone(), rectangle, new ImageAttributes(), WrapMode.Clamp);

            ImageAttributes customWrapMode = new();
            customWrapMode.SetWrapMode(WrapMode.TileFlipXY);
            yield return new((Image)image.Clone(), rectangle, customWrapMode, WrapMode.TileFlipXY);
        }
    }

    [Theory]
    [MemberData(nameof(Ctor_Image_Rectangle_ImageAttributes_TestData))]
    public void Ctor_Image_Rectangle_ImageAttributes(Image image, Rectangle rectangle, ImageAttributes? attributes, WrapMode expectedWrapMode)
    {
        try
        {
            using TextureBrush brush = new(image, rectangle, attributes);
            using Matrix matrix = new();
            Bitmap brushImage = Assert.IsType<Bitmap>(brush.Image);
            Assert.NotSame(image, brushImage);
            Assert.Equal(PixelFormat.Format32bppPArgb, brushImage.PixelFormat);
            Assert.Equal(rectangle.Size, brushImage.Size);
            Assert.Equal(matrix, brush.Transform);
            Assert.Equal(expectedWrapMode, brush.WrapMode);
        }
        finally
        {
            image.Dispose();
            attributes?.Dispose();
        }
    }

    [Theory]
    [MemberData(nameof(Ctor_Image_Rectangle_ImageAttributes_TestData))]
    public void Ctor_Image_RectangleF_ImageAttributes(Image image, Rectangle rectangle, ImageAttributes? attributes, WrapMode expectedWrapMode)
    {
        try
        {
            using TextureBrush brush = new(image, (RectangleF)rectangle, attributes);
            using Matrix matrix = new();
            Bitmap brushImage = Assert.IsType<Bitmap>(brush.Image);
            Assert.NotSame(image, brushImage);
            Assert.Equal(PixelFormat.Format32bppPArgb, brushImage.PixelFormat);
            Assert.Equal(rectangle.Size, brushImage.Size);
            Assert.Equal(matrix, brush.Transform);
            Assert.Equal(expectedWrapMode, brush.WrapMode);
        }
        finally
        {
            image.Dispose();
            attributes?.Dispose();
        }
    }

    [Fact]
    public void Ctor_NullImage_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException>("image", () => new TextureBrush((Image)null));
        AssertExtensions.Throws<ArgumentNullException>("image", () => new TextureBrush(null, WrapMode.Tile));
        AssertExtensions.Throws<ArgumentNullException>("image", () => new TextureBrush(null, RectangleF.Empty));
        AssertExtensions.Throws<ArgumentNullException>("image", () => new TextureBrush(null, Rectangle.Empty));
        AssertExtensions.Throws<ArgumentNullException>("image", () => new TextureBrush(null, RectangleF.Empty, null));
        AssertExtensions.Throws<ArgumentNullException>("image", () => new TextureBrush(null, Rectangle.Empty, null));
        AssertExtensions.Throws<ArgumentNullException>("image", () => new TextureBrush(null, WrapMode.Tile, RectangleF.Empty));
        AssertExtensions.Throws<ArgumentNullException>("image", () => new TextureBrush(null, WrapMode.Tile, Rectangle.Empty));
    }

    [Fact]
    public void Ctor_DisposedImage_ThrowsArgumentException()
    {
        Bitmap image = new(10, 10);
        image.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => new TextureBrush(image));
        AssertExtensions.Throws<ArgumentException>(null, () => new TextureBrush(image, WrapMode.Tile));
        AssertExtensions.Throws<ArgumentException>(null, () => new TextureBrush(image, RectangleF.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => new TextureBrush(image, Rectangle.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => new TextureBrush(image, RectangleF.Empty, null));
        AssertExtensions.Throws<ArgumentException>(null, () => new TextureBrush(image, Rectangle.Empty, null));
        AssertExtensions.Throws<ArgumentException>(null, () => new TextureBrush(image, WrapMode.Tile, RectangleF.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => new TextureBrush(image, WrapMode.Tile, Rectangle.Empty));
    }

    [Theory]
    [InlineData(WrapMode.Tile - 1)]
    [InlineData(WrapMode.Clamp + 1)]
    [InlineData((WrapMode)int.MinValue)]
    [InlineData((WrapMode)int.MaxValue)]
    public void Ctor_InvalidWrapMode_ThrowsInvalidEnumArgumentException(WrapMode wrapMode)
    {
        // Out-of-range wrap modes are rejected by the managed argument check before GDI+ is called,
        // and the exception names the wrapMode parameter.
        using Bitmap image = new(10, 10);
        AssertExtensions.Throws<InvalidEnumArgumentException>("wrapMode", () => new TextureBrush(image, wrapMode));
        AssertExtensions.Throws<InvalidEnumArgumentException>("wrapMode", () => new TextureBrush(image, wrapMode, RectangleF.Empty));
        AssertExtensions.Throws<InvalidEnumArgumentException>("wrapMode", () => new TextureBrush(image, wrapMode, Rectangle.Empty));
    }

    [Theory]
    [InlineData(-1, 0, 1, 1)]
    [InlineData(10, 0, 1, 1)]
    [InlineData(5, 0, 6, 1)]
    [InlineData(0, -1, 1, 1)]
    [InlineData(0, 10, 1, 1)]
    [InlineData(0, 5, 1, 6)]
    [InlineData(0, 0, 1, 0)]
    [InlineData(0, 0, 0, 1)]
    [InlineData(0, 0, -1, 1)]
    [InlineData(0, 0, 1, -1)]
    public void Ctor_InvalidRectangle_ThrowsExternalException(int x, int y, int width, int height)
    {
        // A crop rectangle that is empty, negative, or extends outside the source image is rejected by GDI+
        // for every rectangle overload, including when image attributes are supplied.
        Rectangle rectangle = new(x, y, width, height);
        using Bitmap image = new(10, 10);
        using ImageAttributes attributes = new();
        Assert.Throws<ExternalException>(() => new TextureBrush(image, rectangle));
        Assert.Throws<ExternalException>(() => new TextureBrush(image, (RectangleF)rectangle));
        Assert.Throws<ExternalException>(() => new TextureBrush(image, WrapMode.Tile, rectangle));
        Assert.Throws<ExternalException>(() => new TextureBrush(image, WrapMode.Tile, (RectangleF)rectangle));
        Assert.Throws<ExternalException>(() => new TextureBrush(image, rectangle, null));
        Assert.Throws<ExternalException>(() => new TextureBrush(image, (RectangleF)rectangle, null));
        Assert.Throws<ExternalException>(() => new TextureBrush(image, rectangle, attributes));
        Assert.Throws<ExternalException>(() => new TextureBrush(image, (RectangleF)rectangle, attributes));
    }

    [Fact]
    public void Clone_Invoke_PreservesIndependentTextureSampling()
    {
        // A transformed clone starts with the same sampling and remains usable after the original is gone.
        using Bitmap image = CreateTransformTexture();
        using TextureBrush brush = new(image, WrapMode.TileFlipX);
        brush.TranslateTransform(4, 0);

        using TextureBrush clone = Assert.IsType<TextureBrush>(brush.Clone());
        Assert.NotSame(brush, clone);
        Assert.Equal(WrapMode.TileFlipX, clone.WrapMode);
        VerifyTextureSamples(clone, (6, 2, Color.Red), (10, 2, Color.Green), (14, 2, Color.Green));

        clone.ResetTransform();
        Assert.Equal(WrapMode.TileFlipX, clone.WrapMode);
        VerifyTextureSamples(clone, (6, 2, Color.Green), (10, 2, Color.Green));

        clone.WrapMode = WrapMode.Tile;
        VerifyTextureSamples(clone, (6, 2, Color.Green), (10, 2, Color.Red));
        Assert.Equal(WrapMode.TileFlipX, brush.WrapMode);
        VerifyTextureSamples(brush, (6, 2, Color.Red), (10, 2, Color.Green), (14, 2, Color.Green));

        brush.TranslateTransform(0, 4);
        brush.WrapMode = WrapMode.Clamp;
        VerifyTextureSamples(clone, (6, 2, Color.Green), (10, 2, Color.Red));

        brush.Dispose();
        image.Dispose();
        Assert.Equal(WrapMode.Tile, clone.WrapMode);
        VerifyTextureSamples(clone, (6, 6, Color.Yellow), (10, 6, Color.Blue));
    }

    [Fact]
    public void Clone_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        TextureBrush brush = new(image);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, brush.Clone);
    }

    [Fact]
    public void Image_GetWhenDisposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        TextureBrush brush = new(image);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.Image);
    }

    public static IEnumerable<TheoryDataRow<Matrix, Matrix, MatrixOrder>> MultiplyTransform_TestData()
    {
        yield return new(new Matrix(), new Matrix(1, 2, 3, 4, 5, 6), MatrixOrder.Prepend);
        yield return new(new Matrix(), new Matrix(1, 2, 3, 4, 5, 6), MatrixOrder.Append);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), new Matrix(2, 3, 4, 5, 6, 7), MatrixOrder.Prepend);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), new Matrix(2, 3, 4, 5, 6, 7), MatrixOrder.Append);
    }

    [Theory]
    [MemberData(nameof(MultiplyTransform_TestData))]
    public void MultiplyTransform_Matrix_SetsTransformToExpected(Matrix originalTransform, Matrix matrix, MatrixOrder matrixOrder)
    {
        try
        {
            using Bitmap image = new(10, 10);
            using TextureBrush brush = new(image);
            using var expected = originalTransform.Clone();
            expected.Multiply(matrix, matrixOrder);
            brush.Transform = originalTransform;

            if (matrixOrder == MatrixOrder.Prepend)
            {
                TextureBrush clone = (TextureBrush)brush.Clone();
                clone.MultiplyTransform(matrix);
                Assert.Equal(expected, clone.Transform);
            }

            brush.MultiplyTransform(matrix, matrixOrder);
            Assert.Equal(expected, brush.Transform);
        }
        finally
        {
            originalTransform.Dispose();
            matrix.Dispose();
        }
    }

    [Fact]
    public void MultiplyTransform_NullMatrix_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using TextureBrush brush = new(image);
        AssertExtensions.Throws<ArgumentNullException>("matrix", () => brush.MultiplyTransform(null));
        AssertExtensions.Throws<ArgumentNullException>("matrix", () => brush.MultiplyTransform(null, MatrixOrder.Prepend));
    }

    [Fact]
    public void MultiplyTransform_NotInvertibleMatrix_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using TextureBrush brush = new(image);
        using Matrix matrix = new(123, 24, 82, 16, 47, 30);
        AssertExtensions.Throws<ArgumentException>(null, () => brush.MultiplyTransform(matrix));
        AssertExtensions.Throws<ArgumentException>(null, () => brush.MultiplyTransform(matrix, MatrixOrder.Prepend));
    }

    [Fact]
    public void MultiplyTransform_DisposedMatrix_Nop()
    {
        using Bitmap image = new(10, 10);
        using TextureBrush brush = new(image);
        using Matrix transform = new(1, 2, 3, 4, 5, 6);
        brush.Transform = transform;

        Matrix matrix = new();
        matrix.Dispose();

        brush.MultiplyTransform(matrix);
        brush.MultiplyTransform(matrix, MatrixOrder.Append);

        Assert.Equal(transform, brush.Transform);
    }

    [Theory]
    [InlineData(MatrixOrder.Prepend - 1)]
    [InlineData(MatrixOrder.Append + 1)]
    public void MultiplyTransform_InvalidOrder_Appends(MatrixOrder matrixOrder)
    {
        // GDI+ treats an out-of-range order as Append for a texture brush multiply.
        using Bitmap image = new(10, 10);
        using TextureBrush brush = new(image);
        using Matrix transform = new(1, 2, 3, 4, 5, 6);
        using Matrix matrix = new(2, 0, 0, 3, 0, 0);
        brush.Transform = transform;

        brush.MultiplyTransform(matrix, matrixOrder);
        using Matrix actual = brush.Transform;
        Assert.Equal(new float[] { 2, 6, 6, 12, 10, 18 }, actual.Elements);
    }

    [Fact]
    public void MultiplyTransform_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Matrix matrix = new();
        TextureBrush brush = new(image);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.MultiplyTransform(matrix));
        AssertExtensions.Throws<ArgumentException>(null, () => brush.MultiplyTransform(matrix, MatrixOrder.Prepend));
    }

    [Fact]
    public void ResetTransform_Invoke_SetsTransformToZero()
    {
        using Bitmap image = new(10, 10);
        using TextureBrush brush = new(image);
        using Matrix transform = new(1, 2, 3, 4, 5, 6);
        using Matrix matrix = new();
        brush.Transform = transform;
        brush.ResetTransform();
        Assert.Equal(matrix, brush.Transform);

        brush.ResetTransform();
        Assert.Equal(matrix, brush.Transform);
    }

    [Fact]
    public void ResetTransform_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        TextureBrush brush = new(image);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, brush.ResetTransform);
    }

    public static IEnumerable<TheoryDataRow<Matrix, int, MatrixOrder>> RotateTransform_TestData()
    {
        yield return new(new Matrix(), 90, MatrixOrder.Prepend);
        yield return new(new Matrix(), 90, MatrixOrder.Append);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), 0, MatrixOrder.Prepend);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), 0, MatrixOrder.Append);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), 360, MatrixOrder.Prepend);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), 360, MatrixOrder.Append);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), -45, MatrixOrder.Prepend);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), -45, MatrixOrder.Append);
    }

    [Theory]
    [MemberData(nameof(RotateTransform_TestData))]
    public void RotateTransform_Invoke_SetsTransformToExpected(Matrix originalTransform,
#pragma warning disable xUnit1039 // Preserve boxed integer angles; xUnit converts them to float.
        float angle,
#pragma warning restore xUnit1039
        MatrixOrder matrixOrder)
    {
        try
        {
            using Bitmap image = new(10, 10);
            using TextureBrush brush = new(image);
            using Matrix expected = originalTransform.Clone();
            expected.Rotate(angle, matrixOrder);
            brush.Transform = originalTransform;

            if (matrixOrder == MatrixOrder.Prepend)
            {
                TextureBrush clone = (TextureBrush)brush.Clone();
                clone.RotateTransform(angle);
                Assert.Equal(expected, clone.Transform);
            }

            brush.RotateTransform(angle, matrixOrder);
            Assert.Equal(expected, brush.Transform);
        }
        finally
        {
            originalTransform.Dispose();
        }
    }

    [Theory]
    [InlineData(MatrixOrder.Prepend - 1)]
    [InlineData(MatrixOrder.Append + 1)]
    public void RotateTransform_InvalidOrder_ThrowsArgumentException(MatrixOrder matrixOrder)
    {
        using Bitmap image = new(10, 10);
        using TextureBrush brush = new(image);
        AssertExtensions.Throws<ArgumentException>(null, () => brush.RotateTransform(10, matrixOrder));
    }

    [Fact]
    public void RotateTransform_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Matrix matrix = new();
        TextureBrush brush = new(image);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.RotateTransform(1));
        AssertExtensions.Throws<ArgumentException>(null, () => brush.RotateTransform(1, MatrixOrder.Prepend));
    }

    public static IEnumerable<TheoryDataRow<Matrix, object, object, MatrixOrder>> ScaleTransform_TestData()
    {
        yield return new(new Matrix(), 2, 3, MatrixOrder.Prepend);
        yield return new(new Matrix(), 2, 3, MatrixOrder.Append);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), 0, 0, MatrixOrder.Prepend);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), 0, 0, MatrixOrder.Append);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), 1, 1, MatrixOrder.Prepend);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), 1, 1, MatrixOrder.Append);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), -2, -3, MatrixOrder.Prepend);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), -2, -3, MatrixOrder.Append);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), 0.5, 0.75, MatrixOrder.Prepend);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), 0.5, 0.75, MatrixOrder.Append);
    }

    [Theory]
    [MemberData(nameof(ScaleTransform_TestData))]
    public void ScaleTransform_Invoke_SetsTransformToExpected(Matrix originalTransform,
#pragma warning disable xUnit1039 // Preserve boxed integers and doubles; xUnit converts them to float.
        float scaleX, float scaleY,
#pragma warning restore xUnit1039
        MatrixOrder matrixOrder)
    {
        try
        {
            using Bitmap image = new(10, 10);
            using TextureBrush brush = new(image);
            using Matrix expected = originalTransform.Clone();
            expected.Scale(scaleX, scaleY, matrixOrder);
            brush.Transform = originalTransform;

            if (matrixOrder == MatrixOrder.Prepend)
            {
                TextureBrush clone = (TextureBrush)brush.Clone();
                clone.ScaleTransform(scaleX, scaleY);
                Assert.Equal(expected, clone.Transform);
            }

            brush.ScaleTransform(scaleX, scaleY, matrixOrder);
            Assert.Equal(expected, brush.Transform);
        }
        finally
        {
            originalTransform.Dispose();
        }
    }

    [Theory]
    [InlineData(MatrixOrder.Prepend - 1)]
    [InlineData(MatrixOrder.Append + 1)]
    public void ScaleTransform_InvalidOrder_ThrowsArgumentException(MatrixOrder matrixOrder)
    {
        using Bitmap image = new(10, 10);
        using TextureBrush brush = new(image);
        AssertExtensions.Throws<ArgumentException>(null, () => brush.ScaleTransform(1, 2, matrixOrder));
    }

    [Fact]
    public void ScaleTransform_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Matrix matrix = new();
        TextureBrush brush = new(image);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.ScaleTransform(1, 2));
        AssertExtensions.Throws<ArgumentException>(null, () => brush.ScaleTransform(1, 2, MatrixOrder.Prepend));
    }

    [Fact]
    public void Transform_SetValid_GetReturnsExpected()
    {
        using Bitmap image = new(10, 10);
        using TextureBrush brush = new(image);
        using Matrix matrix = new(1, 2, 3, 4, 5, 6);
        brush.Transform = matrix;
        Assert.Equal(matrix, brush.Transform);
    }

    [Fact]
    public void Transform_SetNull_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using TextureBrush brush = new(image);
        AssertExtensions.Throws<ArgumentNullException>("value", () => brush.Transform = null);
    }

    [Fact]
    public void Transform_SetDisposedMatrix_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using TextureBrush brush = new(image);
        Matrix matrix = new();
        matrix.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.Transform = matrix);
    }

    [Fact]
    public void Transform_GetSetWhenDisposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Matrix matrix = new();
        TextureBrush brush = new(image);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.Transform);
        AssertExtensions.Throws<ArgumentException>(null, () => brush.Transform = matrix);
    }

    public static IEnumerable<TheoryDataRow<Matrix, object, object, MatrixOrder>> TranslateTransform_TestData()
    {
        yield return new(new Matrix(), 2, 3, MatrixOrder.Prepend);
        yield return new(new Matrix(), 2, 3, MatrixOrder.Append);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), 0, 0, MatrixOrder.Prepend);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), 0, 0, MatrixOrder.Append);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), 1, 1, MatrixOrder.Prepend);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), 1, 1, MatrixOrder.Append);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), -2, -3, MatrixOrder.Prepend);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), -2, -3, MatrixOrder.Append);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), 0.5, 0.75, MatrixOrder.Prepend);
        yield return new(new Matrix(1, 2, 3, 4, 5, 6), 0.5, 0.75, MatrixOrder.Append);
    }

    [Theory]
    [MemberData(nameof(TranslateTransform_TestData))]
    public void TranslateTransform_Invoke_SetsTransformToExpected(Matrix originalTransform,
#pragma warning disable xUnit1039 // Preserve boxed integers and doubles; xUnit converts them to float.
        float dX, float dY,
#pragma warning restore xUnit1039
        MatrixOrder matrixOrder)
    {
        try
        {
            using Bitmap image = new(10, 10);
            using TextureBrush brush = new(image);
            using Matrix expected = originalTransform.Clone();
            expected.Translate(dX, dY, matrixOrder);
            brush.Transform = originalTransform;

            if (matrixOrder == MatrixOrder.Prepend)
            {
                TextureBrush clone = (TextureBrush)brush.Clone();
                clone.TranslateTransform(dX, dY);
                Assert.Equal(expected, clone.Transform);
            }

            brush.TranslateTransform(dX, dY, matrixOrder);
            Assert.Equal(expected, brush.Transform);
        }
        finally
        {
            originalTransform.Dispose();
        }
    }

    [Theory]
    [InlineData(MatrixOrder.Prepend - 1)]
    [InlineData(MatrixOrder.Append + 1)]
    public void TranslateTransform_InvalidOrder_ThrowsArgumentException(MatrixOrder matrixOrder)
    {
        using Bitmap image = new(10, 10);
        using TextureBrush brush = new(image);
        AssertExtensions.Throws<ArgumentException>(null, () => brush.TranslateTransform(1, 2, matrixOrder));
    }

    [Fact]
    public void TranslateTransform_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Matrix matrix = new();
        TextureBrush brush = new(image);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.TranslateTransform(1, 2));
        AssertExtensions.Throws<ArgumentException>(null, () => brush.TranslateTransform(1, 2, MatrixOrder.Prepend));
    }

    [Theory]
    [InlineData(WrapMode.Clamp)]
    [InlineData(WrapMode.Tile)]
    [InlineData(WrapMode.TileFlipX)]
    [InlineData(WrapMode.TileFlipXY)]
    [InlineData(WrapMode.TileFlipY)]
    public void WrapMode_SetValid_GetReturnsExpected(WrapMode wrapMode)
    {
        using Bitmap image = new(10, 10);
        using TextureBrush brush = new(image);
        brush.WrapMode = wrapMode;
        Assert.Equal(wrapMode, brush.WrapMode);
    }

    [Theory]
    [InlineData(WrapMode.Tile - 1)]
    [InlineData(WrapMode.Clamp + 1)]
    [InlineData((WrapMode)int.MinValue)]
    [InlineData((WrapMode)int.MaxValue)]
    public void WrapMode_SetInvalid_ThrowsInvalidEnumArgumentException(WrapMode wrapMode)
    {
        // Setting an out-of-range wrap mode throws for the value parameter and leaves the current mode unchanged.
        using Bitmap image = new(10, 10);
        using TextureBrush brush = new(image, WrapMode.TileFlipY);
        AssertExtensions.Throws<InvalidEnumArgumentException>("value", () => brush.WrapMode = wrapMode);
        Assert.Equal(WrapMode.TileFlipY, brush.WrapMode);
    }

    [Fact]
    public void WrapMode_GetSetWhenDisposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        TextureBrush brush = new(image);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.WrapMode);
        AssertExtensions.Throws<ArgumentException>(null, () => brush.WrapMode = WrapMode.Tile);
    }

    [Fact]
    public void WrapMode_Clamp_ReturnsExpected()
    {
        // R|G|_|_
        // B|Y|_|_
        // _|_|_|_
        // _|_|_|_
        Color empty = Color.FromArgb(0, 0, 0, 0);
        VerifyFillRect(WrapMode.Clamp,
        [
            [Color.Red,    Color.Green,    empty,  empty],
            [Color.Blue,   Color.Yellow,   empty,  empty],
            [empty,        empty,          empty,  empty],
            [empty,        empty,          empty,  empty]
        ]);
    }

    [Fact]
    public void WrapMode_Tile_ReturnsExpected()
    {
        // R|G|R|G
        // B|Y|B|Y
        // R|G|R|G
        // B|Y|B|Y
        VerifyFillRect(WrapMode.Tile,
        [
            [Color.Red,  Color.Green,  Color.Red,  Color.Green],
            [Color.Blue, Color.Yellow, Color.Blue, Color.Yellow],
            [Color.Red,  Color.Green,  Color.Red,  Color.Green],
            [Color.Blue, Color.Yellow, Color.Blue, Color.Yellow]
        ]);
    }

    [Fact]
    public void WrapMode_TileFlipX_ReturnsExpected()
    {
        // R|G|G|R
        // B|Y|Y|B
        // R|G|G|R
        // B|Y|Y|B
        VerifyFillRect(WrapMode.TileFlipX,
        [
            [Color.Red,    Color.Green,    Color.Green,    Color.Red],
            [Color.Blue,   Color.Yellow,   Color.Yellow,   Color.Blue],
            [Color.Red,    Color.Green,    Color.Green,    Color.Red],
            [Color.Blue,   Color.Yellow,   Color.Yellow,   Color.Blue]
        ]);
    }

    [Fact]
    public void WrapMode_TileFlipY_ReturnsExpected()
    {
        // R|G|R|G
        // B|Y|B|Y
        // B|Y|B|Y
        // R|G|R|G
        VerifyFillRect(WrapMode.TileFlipY,
        [
            [Color.Red,    Color.Green,    Color.Red,    Color.Green],
            [Color.Blue,   Color.Yellow,   Color.Blue,   Color.Yellow],
            [Color.Blue,   Color.Yellow,   Color.Blue,   Color.Yellow],
            [Color.Red,    Color.Green,    Color.Red,    Color.Green]
        ]);
    }

    [Fact]
    public void WrapMode_TileFlipXY_ReturnsExpected()
    {
        // R|G|G|R
        // B|Y|Y|B
        // B|Y|Y|B
        // R|G|G|R
        VerifyFillRect(WrapMode.TileFlipXY,
        [
            [Color.Red,    Color.Green,    Color.Green,    Color.Red],
            [Color.Blue,   Color.Yellow,   Color.Yellow,   Color.Blue],
            [Color.Blue,   Color.Yellow,   Color.Yellow,   Color.Blue],
            [Color.Red,    Color.Green,    Color.Green,    Color.Red]
        ]);
    }

    private static void VerifyFillRect(WrapMode wrapMode, Color[][] expectedColors)
    {
        using Bitmap brushBitmap = new(2, 2);
        brushBitmap.SetPixel(0, 0, Color.Red);
        brushBitmap.SetPixel(1, 0, Color.Green);
        brushBitmap.SetPixel(0, 1, Color.Blue);
        brushBitmap.SetPixel(1, 1, Color.Yellow);

        using TextureBrush brush = new(brushBitmap, wrapMode);
        using Bitmap targetImage = new(4, 4);
        using Graphics targetGraphics = Graphics.FromImage(targetImage);
        targetGraphics.FillRectangle(brush, new Rectangle(0, 0, 4, 4));

        Helpers.VerifyBitmap(targetImage, expectedColors);
    }

    // The 3x2 region at (1, 1) of the crop source. The surrounding pixels are black so that any
    // pixel leaking from outside the crop rectangle is visible in the fill.
    private static readonly Rectangle s_cropRectangle = new(1, 1, 3, 2);

    private static readonly Color[][] s_cropColors =
    [
        [Color.Red,    Color.Green, Color.Blue],
        [Color.Yellow, Color.Cyan,  Color.Magenta]
    ];

    private static Bitmap CreateCropSource()
    {
        Bitmap source = new(5, 4);
        for (int y = 0; y < source.Height; y++)
        {
            for (int x = 0; x < source.Width; x++)
            {
                source.SetPixel(x, y, Color.Black);
            }
        }

        for (int y = 0; y < s_cropRectangle.Height; y++)
        {
            for (int x = 0; x < s_cropRectangle.Width; x++)
            {
                source.SetPixel(s_cropRectangle.X + x, s_cropRectangle.Y + y, s_cropColors[y][x]);
            }
        }

        return source;
    }

    // Builds the expected fill of a two-by-two tile area by applying the wrap mode to the given tile.
    private static Color[][] GetExpectedWrappedFill(Color[][] tile, WrapMode wrapMode)
    {
        int tileWidth = tile[0].Length;
        int tileHeight = tile.Length;
        Color empty = Color.FromArgb(0, 0, 0, 0);
        bool flipX = wrapMode is WrapMode.TileFlipX or WrapMode.TileFlipXY;
        bool flipY = wrapMode is WrapMode.TileFlipY or WrapMode.TileFlipXY;

        Color[][] expected = new Color[tileHeight * 2][];
        for (int y = 0; y < expected.Length; y++)
        {
            expected[y] = new Color[tileWidth * 2];
            for (int x = 0; x < expected[y].Length; x++)
            {
                if (wrapMode == WrapMode.Clamp && (x >= tileWidth || y >= tileHeight))
                {
                    expected[y][x] = empty;
                    continue;
                }

                int tileX = x % tileWidth;
                int tileY = y % tileHeight;
                if (flipX && x / tileWidth % 2 == 1)
                {
                    tileX = tileWidth - 1 - tileX;
                }

                if (flipY && y / tileHeight % 2 == 1)
                {
                    tileY = tileHeight - 1 - tileY;
                }

                expected[y][x] = tile[tileY][tileX];
            }
        }

        return expected;
    }

    private static Color[][] Remap(Color[][] colors, Color oldColor, Color newColor) =>
        [.. colors.Select(row => row.Select(c => c.ToArgb() == oldColor.ToArgb() ? newColor : c).ToArray())];

    private static void VerifyFill(TextureBrush brush, Color[][] expectedColors)
    {
        using Bitmap targetImage = new(expectedColors[0].Length, expectedColors.Length);
        using (Graphics targetGraphics = Graphics.FromImage(targetImage))
        {
            targetGraphics.FillRectangle(brush, new Rectangle(0, 0, targetImage.Width, targetImage.Height));
        }

        Helpers.VerifyBitmap(targetImage, expectedColors);
    }

    [Theory]
    [InlineData(WrapMode.Tile)]
    [InlineData(WrapMode.TileFlipX)]
    [InlineData(WrapMode.TileFlipY)]
    [InlineData(WrapMode.TileFlipXY)]
    [InlineData(WrapMode.Clamp)]
    public void Ctor_Image_WrapMode_Rectangle_FillUsesCroppedRegion(WrapMode wrapMode)
    {
        // Creating a brush from a sub-rectangle of an image uses only that region as the texture,
        // and the requested wrap mode controls how the cropped tile repeats across the fill.
        using Bitmap source = CreateCropSource();
        Color[][] expected = GetExpectedWrappedFill(s_cropColors, wrapMode);

        using (TextureBrush brush = new(source, wrapMode, s_cropRectangle))
        {
            VerifyFill(brush, expected);
        }

        using (TextureBrush brush = new(source, wrapMode, (RectangleF)s_cropRectangle))
        {
            VerifyFill(brush, expected);
        }
    }

    [Fact]
    public void Ctor_Image_Rectangle_FillTilesCroppedRegion()
    {
        // The rectangle-only overloads crop the image and tile the cropped region by default.
        using Bitmap source = CreateCropSource();
        Color[][] expected = GetExpectedWrappedFill(s_cropColors, WrapMode.Tile);

        using (TextureBrush brush = new(source, s_cropRectangle))
        {
            VerifyFill(brush, expected);
        }

        using (TextureBrush brush = new(source, (RectangleF)s_cropRectangle))
        {
            VerifyFill(brush, expected);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(WrapMode.TileFlipXY)]
    public void Ctor_Image_Rectangle_ImageAttributes_FillAppliesAttributes(WrapMode? attributesWrapMode)
    {
        // Image attributes passed to the constructor recolor the cropped texture. A brush built with attributes
        // takes its wrap mode from them: clamp when none is set, otherwise the wrap mode set on the attributes.
        using Bitmap source = CreateCropSource();
        using ImageAttributes attributes = new();
        attributes.SetRemapTable([new ColorMap { OldColor = Color.Red, NewColor = Color.White }]);
        if (attributesWrapMode is { } mode)
        {
            attributes.SetWrapMode(mode);
        }

        WrapMode expectedWrapMode = attributesWrapMode ?? WrapMode.Clamp;
        Color[][] expected = GetExpectedWrappedFill(Remap(s_cropColors, Color.Red, Color.White), expectedWrapMode);

        using (TextureBrush brush = new(source, s_cropRectangle, attributes))
        {
            Assert.Equal(expectedWrapMode, brush.WrapMode);
            VerifyFill(brush, expected);
        }

        using (TextureBrush brush = new(source, (RectangleF)s_cropRectangle, attributes))
        {
            Assert.Equal(expectedWrapMode, brush.WrapMode);
            VerifyFill(brush, expected);
        }
    }

    [Fact]
    public void Ctor_Image_Rectangle_NullImageAttributes_FillTilesUnchangedColors()
    {
        // Passing null image attributes is the same as passing none: the cropped colors are unchanged and tiled.
        using Bitmap source = CreateCropSource();
        Color[][] expected = GetExpectedWrappedFill(s_cropColors, WrapMode.Tile);

        using (TextureBrush brush = new(source, s_cropRectangle, null))
        {
            VerifyFill(brush, expected);
        }

        using (TextureBrush brush = new(source, (RectangleF)s_cropRectangle, null))
        {
            VerifyFill(brush, expected);
        }
    }

    [Fact]
    public void WrapMode_SetAfterConstruction_ChangesFill()
    {
        // Changing the wrap mode of an existing cropped brush changes how the texture repeats on the next fill.
        using Bitmap source = CreateCropSource();
        using TextureBrush brush = new(source, WrapMode.Clamp, s_cropRectangle);
        VerifyFill(brush, GetExpectedWrappedFill(s_cropColors, WrapMode.Clamp));

        brush.WrapMode = WrapMode.TileFlipX;
        VerifyFill(brush, GetExpectedWrappedFill(s_cropColors, WrapMode.TileFlipX));
    }

    [Fact]
    public void Ctor_SourceImageChangedOrDisposedAfterConstruction_BrushKeepsOriginalTexture()
    {
        // The brush copies the source pixels when it is created, so later changes to the source image
        // and disposing it do not affect what the brush paints.
        Color[][] expected = GetExpectedWrappedFill(s_cropColors, WrapMode.Tile);
        using Bitmap source = CreateCropSource();
        using TextureBrush brush = new(source, WrapMode.Tile, s_cropRectangle);

        source.SetPixel(s_cropRectangle.X, s_cropRectangle.Y, Color.Black);
        VerifyFill(brush, expected);

        source.Dispose();
        VerifyFill(brush, expected);
    }

    [Fact]
    public void Image_Get_ReturnsIndependentCopyOfTexture()
    {
        // Each call to Image returns a new copy of the brush texture. Changing or disposing a returned
        // image does not affect other copies or what the brush paints, and a returned copy remains
        // usable after the brush is disposed.
        using Bitmap source = CreateCropSource();
        using TextureBrush brush = new(source, WrapMode.Tile, s_cropRectangle);

        using Bitmap first = Assert.IsType<Bitmap>(brush.Image);
        using Bitmap second = Assert.IsType<Bitmap>(brush.Image);
        Assert.NotSame(first, second);
        Assert.Equal(s_cropRectangle.Size, first.Size);
        Helpers.VerifyBitmap(first, s_cropColors);

        first.SetPixel(0, 0, Color.Black);
        Helpers.VerifyBitmap(second, s_cropColors);
        VerifyFill(brush, GetExpectedWrappedFill(s_cropColors, WrapMode.Tile));

        first.Dispose();
        using Bitmap third = Assert.IsType<Bitmap>(brush.Image);
        Helpers.VerifyBitmap(third, s_cropColors);
        VerifyFill(brush, GetExpectedWrappedFill(s_cropColors, WrapMode.Tile));

        brush.Dispose();
        Helpers.VerifyBitmap(third, s_cropColors);
    }

    [Fact]
    public void Ctor_Image_FractionalRectangleF_RoundsCropRectangle()
    {
        // Fractional crop rectangles are passed to GDI+ unchanged rather than truncated by the managed overloads.
        // GDI+ rounds (1.75, 1.75, 2.75, 1.75) to the 3x2 region at (2, 2), which differs from the truncated
        // 2x1 region at (1, 1).
        RectangleF rectangle = new(1.75f, 1.75f, 2.75f, 1.75f);
        Color[][] expected =
        [
            [Color.Cyan,  Color.Magenta, Color.Black],
            [Color.Black, Color.Black,   Color.Black]
        ];

        using Bitmap source = CreateCropSource();
        using TextureBrush brush1 = new(source, rectangle);
        using TextureBrush brush2 = new(source, WrapMode.Tile, rectangle);
        using TextureBrush brush3 = new(source, rectangle, null);

        foreach (TextureBrush brush in (TextureBrush[])[brush1, brush2, brush3])
        {
            using Bitmap image = Assert.IsType<Bitmap>(brush.Image);
            Assert.Equal(new Size(3, 2), image.Size);
            Helpers.VerifyBitmap(image, expected);
        }
    }
}
