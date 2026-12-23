// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;

namespace System.Drawing.Imaging.Effects.Tests;

public class ColorMatrixEffectTests
{
    // The effect keeps the caller's matrix instance and does not alter any of its elements.
    [Fact]
    public void Ctor_Matrix_RetainsInstanceAndValues()
    {
        float[] values = new float[25];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = i * 0.25f - 3.0f;
        }

        ColorMatrix matrix = new(values);
        using ColorMatrixEffect effect = new(matrix);

        effect.Matrix.Should().BeSameAs(matrix);
        for (int row = 0; row < 5; row++)
        {
            for (int column = 0; column < 5; column++)
            {
                effect.Matrix[row, column].Should().Be(values[row * 5 + column], $"element [{row}, {column}]");
            }
        }
    }

    // Each pixel is treated as a row vector [R G B A 1] of non-premultiplied channels scaled to 0..1 and multiplied
    // by the matrix. Rows cover identity, channel swaps, scaling, cross-channel sums, alpha scaling, color routed into
    // alpha, rounding of fractional results, translation, clamping at both ends, a zero matrix, and the fifth column
    // and [4, 4] element being ignored. Colors of transparent and translucent pixels are transformed directly rather
    // than through premultiplied values.
    [Theory]
    [InlineData("Identity", 255, 200, 100, 50, 255, 200, 100, 50)]
    [InlineData("Identity", 128, 200, 100, 50, 128, 200, 100, 50)]
    [InlineData("Identity", 0, 200, 100, 50, 0, 200, 100, 50)]
    [InlineData("SwapRedBlue", 255, 10, 20, 30, 255, 30, 20, 10)]
    [InlineData("SwapRedBlue", 0, 200, 100, 50, 0, 50, 100, 200)]
    [InlineData("HalveRed", 255, 200, 100, 50, 255, 100, 100, 50)]
    [InlineData("HalveRed", 128, 10, 20, 30, 128, 5, 20, 30)]
    [InlineData("AddGreenToRed", 255, 100, 50, 25, 255, 150, 50, 25)]
    [InlineData("AddGreenToRed", 255, 200, 100, 50, 255, 255, 100, 50)]
    [InlineData("DoubleColor", 255, 200, 100, 50, 255, 255, 200, 100)]
    [InlineData("DoubleColor", 128, 10, 20, 30, 128, 20, 40, 60)]
    [InlineData("ScaleAlpha", 255, 200, 100, 50, 153, 200, 100, 50)]
    [InlineData("ScaleAlpha", 0, 200, 100, 50, 0, 200, 100, 50)]
    [InlineData("AlphaToRed", 255, 0, 0, 0, 255, 255, 0, 0)]
    [InlineData("AlphaToRed", 128, 200, 100, 50, 128, 128, 100, 50)]
    [InlineData("AlphaToRed", 0, 200, 100, 50, 0, 0, 100, 50)]
    [InlineData("RedToAlpha", 0, 200, 100, 50, 200, 200, 100, 50)]
    [InlineData("RedToAlpha", 128, 200, 100, 50, 255, 200, 100, 50)]
    [InlineData("ThreeQuarterColor", 255, 3, 5, 201, 255, 2, 4, 151)]
    [InlineData("Translate", 255, 200, 100, 50, 255, 251, 49, 152)]
    [InlineData("Translate", 255, 10, 20, 30, 255, 61, 0, 132)]
    [InlineData("Translate", 255, 255, 255, 255, 255, 255, 204, 255)]
    [InlineData("TranslateAlpha", 255, 200, 100, 50, 102, 200, 100, 50)]
    [InlineData("TranslateAlpha", 128, 200, 100, 50, 0, 200, 100, 50)]
    [InlineData("Zero", 255, 200, 100, 50, 0, 0, 0, 0)]
    [InlineData("IgnoredColumnAndCorner", 255, 200, 100, 50, 255, 200, 100, 50)]
    [InlineData("IgnoredColumnAndCorner", 128, 10, 20, 30, 128, 10, 20, 30)]
    public void ApplyEffect_TransformsEveryPixel(
        string matrixName,
        int alpha,
        int red,
        int green,
        int blue,
        int expectedAlpha,
        int expectedRed,
        int expectedGreen,
        int expectedBlue)
    {
        Color input = Color.FromArgb(alpha, red, green, blue);
        Color expected = Color.FromArgb(expectedAlpha, expectedRed, expectedGreen, expectedBlue);
        using Bitmap bitmap = new(3, 2);
        Fill(bitmap, input);
        using ColorMatrixEffect effect = new(CreateMatrix(matrixName));

        bitmap.ApplyEffect(effect);

        VerifyAll(bitmap, expected);
    }

    // Bitmaps without an alpha channel are transformed the same way. Routing alpha into red proves that the missing
    // alpha is read as fully opaque.
    [Theory]
    [InlineData("Translate", 255, 61, 0, 132)]
    [InlineData("AlphaToRed", 255, 255, 20, 30)]
    public void ApplyEffect_24bppRgb_TransformsColorChannels(
        string matrixName,
        int expectedAlpha,
        int expectedRed,
        int expectedGreen,
        int expectedBlue)
    {
        using Bitmap bitmap = new(3, 2, PixelFormat.Format24bppRgb);
        Fill(bitmap, Color.FromArgb(255, 10, 20, 30));
        using ColorMatrixEffect effect = new(CreateMatrix(matrixName));

        bitmap.ApplyEffect(effect);

        bitmap.PixelFormat.Should().Be(PixelFormat.Format24bppRgb);
        VerifyAll(bitmap, Color.FromArgb(expectedAlpha, expectedRed, expectedGreen, expectedBlue));
    }

    // For opaque source pixels the effect produces the same result as drawing the bitmap through ImageAttributes with
    // the same color matrix. Alpha must match exactly; color channels may differ by one when the drawing pipeline
    // premultiplies a translucent result.
    [Theory]
    [InlineData("Identity")]
    [InlineData("SwapRedBlue")]
    [InlineData("HalveRed")]
    [InlineData("AddGreenToRed")]
    [InlineData("DoubleColor")]
    [InlineData("ScaleAlpha")]
    [InlineData("AlphaToRed")]
    [InlineData("RedToAlpha")]
    [InlineData("ThreeQuarterColor")]
    [InlineData("Translate")]
    [InlineData("TranslateAlpha")]
    [InlineData("IgnoredColumnAndCorner")]
    public void ApplyEffect_OpaquePixels_MatchesImageAttributesColorMatrix(string matrixName)
    {
        Color[] colors =
        [
            Color.FromArgb(255, 200, 100, 50),
            Color.FromArgb(255, 10, 20, 30),
            Color.FromArgb(255, 0, 0, 0),
            Color.FromArgb(255, 255, 255, 255),
            Color.FromArgb(255, 100, 50, 25),
            Color.FromArgb(255, 1, 254, 128),
        ];

        ColorMatrix matrix = CreateMatrix(matrixName);
        using Bitmap source = new(colors.Length, 1);
        for (int x = 0; x < colors.Length; x++)
        {
            source.SetPixel(x, 0, colors[x]);
        }

        using Bitmap drawn = new(colors.Length, 1);
        using (Graphics graphics = Graphics.FromImage(drawn))
        using (ImageAttributes attributes = new())
        {
            graphics.CompositingMode = CompositingMode.SourceCopy;
            attributes.SetColorMatrix(matrix);
            graphics.DrawImage(
                source,
                new Rectangle(0, 0, colors.Length, 1),
                0, 0, colors.Length, 1,
                GraphicsUnit.Pixel,
                attributes);
        }

        using ColorMatrixEffect effect = new(matrix);
        source.ApplyEffect(effect);

        for (int x = 0; x < colors.Length; x++)
        {
            Color actual = source.GetPixel(x, 0);
            Color oracle = drawn.GetPixel(x, 0);
            string because = $"{matrixName} applied to {colors[x]}";
            actual.A.Should().Be(oracle.A, because);
            ((int)actual.R).Should().BeCloseTo(oracle.R, 1, because);
            ((int)actual.G).Should().BeCloseTo(oracle.G, 1, because);
            ((int)actual.B).Should().BeCloseTo(oracle.B, 1, because);
        }
    }

    // The native effect copies the matrix at construction. Changing the retained matrix afterwards is visible through
    // the Matrix property but does not change what the effect applies.
    [Fact]
    public void ApplyEffect_MatrixChangedAfterConstruction_UsesOriginalValues()
    {
        ColorMatrix matrix = CreateMatrix("HalveRed");
        using ColorMatrixEffect effect = new(matrix);

        matrix.Matrix00 = 0.0f;
        matrix.Matrix40 = 1.0f;

        effect.Matrix.Should().BeSameAs(matrix);
        effect.Matrix.Matrix00.Should().Be(0.0f);

        using Bitmap bitmap = new(3, 2);
        Fill(bitmap, Color.FromArgb(255, 200, 100, 50));
        bitmap.ApplyEffect(effect);

        VerifyAll(bitmap, Color.FromArgb(255, 100, 100, 50));
    }

    // One effect can be applied repeatedly; applying the red-halving matrix twice quarters the red channel.
    [Fact]
    public void ApplyEffect_AppliedTwice_ComposesTransform()
    {
        using Bitmap bitmap = new(3, 2);
        Fill(bitmap, Color.FromArgb(255, 200, 100, 50));
        using ColorMatrixEffect effect = new(CreateMatrix("HalveRed"));

        bitmap.ApplyEffect(effect);
        bitmap.ApplyEffect(effect);

        VerifyAll(bitmap, Color.FromArgb(255, 50, 100, 50));
    }

    // A null matrix is not validated up front; reading its elements fails with a catchable exception.
    [Fact]
    public void Ctor_NullMatrix_ThrowsNullReferenceException()
    {
        Action action = () => _ = new ColorMatrixEffect(null!);

        action.Should().Throw<NullReferenceException>();
    }

    // After disposal the managed matrix stays readable, applying the effect is rejected without touching the bitmap,
    // and disposing again is harmless.
    [Fact]
    public void Dispose_ThenUse_RetainsMatrixAndRejectsApply()
    {
        ColorMatrix matrix = CreateMatrix("Zero");
        ColorMatrixEffect effect = new(matrix);
        effect.Dispose();

        effect.Matrix.Should().BeSameAs(matrix);

        using Bitmap bitmap = new(3, 2);
        Fill(bitmap, Color.FromArgb(255, 200, 100, 50));
        Action apply = () => bitmap.ApplyEffect(effect);
        apply.Should().Throw<ObjectDisposedException>();
        VerifyAll(bitmap, Color.FromArgb(255, 200, 100, 50));

        Action disposeAgain = effect.Dispose;
        disposeAgain.Should().NotThrow();
    }

    private static ColorMatrix CreateMatrix(string name) => name switch
    {
        "Identity" => new ColorMatrix(),
        "SwapRedBlue" => new ColorMatrix(
        [
            0, 0, 1, 0, 0,
            0, 1, 0, 0, 0,
            1, 0, 0, 0, 0,
            0, 0, 0, 1, 0,
            0, 0, 0, 0, 1
        ]),
        "HalveRed" => new ColorMatrix() { Matrix00 = 0.5f },
        "AddGreenToRed" => new ColorMatrix() { Matrix10 = 1.0f },
        "DoubleColor" => new ColorMatrix() { Matrix00 = 2.0f, Matrix11 = 2.0f, Matrix22 = 2.0f },
        "ScaleAlpha" => new ColorMatrix() { Matrix33 = 0.6f },
        "AlphaToRed" => new ColorMatrix() { Matrix00 = 0.0f, Matrix30 = 1.0f },
        "RedToAlpha" => new ColorMatrix() { Matrix03 = 1.0f },
        "ThreeQuarterColor" => new ColorMatrix() { Matrix00 = 0.75f, Matrix11 = 0.75f, Matrix22 = 0.75f },
        "Translate" => new ColorMatrix() { Matrix40 = 0.2f, Matrix41 = -0.2f, Matrix42 = 0.4f },
        "TranslateAlpha" => new ColorMatrix() { Matrix43 = -0.6f },
        "Zero" => new ColorMatrix(new float[25]),
        "IgnoredColumnAndCorner" => new ColorMatrix()
        {
            Matrix04 = 1.0f,
            Matrix14 = -1.0f,
            Matrix24 = 0.5f,
            Matrix34 = 2.0f,
            Matrix44 = 2.0f
        },
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    private static void Fill(Bitmap bitmap, Color color)
    {
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                bitmap.SetPixel(x, y, color);
            }
        }
    }

    private static void VerifyAll(Bitmap bitmap, Color expected)
    {
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                bitmap.GetPixel(x, y).ToArgb().Should().Be(expected.ToArgb(), $"pixel ({x}, {y})");
            }
        }
    }
}
