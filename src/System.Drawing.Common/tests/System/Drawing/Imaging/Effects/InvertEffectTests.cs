// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Effects.Tests;

public class InvertEffectTests
{
    private const int RampWidth = 256;
    private const int RampHeight = 2;

    // The documented invert matrix: each color channel is negated and then offset by 1 (so c' = 1 - c), alpha is
    // kept and also offset by 1, which always saturates it to fully opaque.
    private static readonly float[,] s_invertMatrix =
    {
        { -1, 0, 0, 0, 0 },
        { 0, -1, 0, 0, 0 },
        { 0, 0, -1, 0, 0 },
        { 0, 0, 0, 1, 0 },
        { 1, 1, 1, 1, 1 }
    };

    // The effect exposes exactly the documented invert matrix.
    [Fact]
    public void Matrix_IsDocumentedInvertMatrix()
    {
        using InvertEffect effect = new();

        ColorMatrix matrix = effect.Matrix;

        for (int row = 0; row < 5; row++)
        {
            for (int column = 0; column < 5; column++)
            {
                matrix[row, column].Should().Be(s_invertMatrix[row, column], $"element [{row}, {column}]");
            }
        }
    }

    // Applying the effect to a whole opaque image replaces every red, green and blue value with its complement
    // (255 - value) and keeps the pixel opaque. The ramp covers all 256 values in each channel, and the formats
    // with and without an alpha channel must all produce the same result.
    [Theory]
    [InlineData(PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format32bppPArgb)]
    [InlineData(PixelFormat.Format32bppRgb)]
    [InlineData(PixelFormat.Format24bppRgb)]
    public void ApplyEffect_WholeImage_ComplementsOpaqueRamp(PixelFormat format)
    {
        using Bitmap bitmap = CreateRamp(format);
        using InvertEffect effect = new();

        bitmap.ApplyEffect(effect);

        VerifyRamp(bitmap, inverted: new Rectangle(0, 0, RampWidth, RampHeight));
    }

    // Alpha is not inverted: the matrix keeps the source alpha and adds 1, so every pixel, including fully
    // transparent ones, becomes fully opaque while its stored (non-premultiplied) color is complemented.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(64)]
    [InlineData(128)]
    [InlineData(254)]
    [InlineData(255)]
    public void ApplyEffect_TranslucentPixels_BecomeOpaqueComplement(int alpha)
    {
        using Bitmap bitmap = new(4, 3, PixelFormat.Format32bppArgb);
        Fill(bitmap, Color.FromArgb(alpha, 200, 100, 30));
        using InvertEffect effect = new();

        bitmap.ApplyEffect(effect);

        Color expected = Color.FromArgb(255, 55, 155, 225);
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                bitmap.GetPixel(x, y).ToArgb().Should().Be(expected.ToArgb(), $"pixel ({x}, {y})");
            }
        }
    }

    // Applying the effect to an area complements the ramp only inside that area and leaves every other pixel with
    // its original value. Areas touching the left, right, top and bottom edges, a single pixel and the full image
    // are covered.
    [Theory]
    [InlineData(0, 0, 1, 1)]
    [InlineData(10, 1, 100, 1)]
    [InlineData(0, 0, 128, 2)]
    [InlineData(128, 0, 128, 2)]
    [InlineData(255, 1, 1, 1)]
    [InlineData(0, 0, RampWidth, RampHeight)]
    public void ApplyEffect_Area_ComplementsRampOnlyInsideArea(int x, int y, int width, int height)
    {
        using Bitmap bitmap = CreateRamp(PixelFormat.Format32bppArgb);
        using InvertEffect effect = new();
        Rectangle area = new(x, y, width, height);

        bitmap.ApplyEffect(effect, area);

        VerifyRamp(bitmap, inverted: area);
    }

    // Applying the effect to an area of a translucent image makes only the pixels inside that area opaque with
    // complemented colors. Pixels outside keep their original alpha and color, so the alpha offset is clipped to
    // the area just like the color inversion.
    [Fact]
    public void ApplyEffect_AreaOfTranslucentImage_ChangesAlphaOnlyInsideArea()
    {
        using Bitmap bitmap = new(8, 6, PixelFormat.Format32bppArgb);
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                bitmap.SetPixel(x, y, TranslucentColor(x, y));
            }
        }

        using InvertEffect effect = new();
        Rectangle area = new(2, 1, 3, 4);

        bitmap.ApplyEffect(effect, area);

        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Color original = TranslucentColor(x, y);
                Color expected = area.Contains(x, y) ? Complement(original) : original;
                bitmap.GetPixel(x, y).ToArgb().Should().Be(expected.ToArgb(), $"pixel ({x}, {y})");
            }
        }

        static Color TranslucentColor(int x, int y) => Color.FromArgb((x * 8 + y) * 4, 200 - x * 10, 40 + y * 30, 90);
    }

    // Inverting an opaque image twice restores every original value exactly, because 255 - (255 - value) is the
    // value itself with no rounding loss.
    [Fact]
    public void ApplyEffect_Twice_RestoresOpaqueRamp()
    {
        using Bitmap bitmap = CreateRamp(PixelFormat.Format32bppArgb);
        using InvertEffect effect = new();

        bitmap.ApplyEffect(effect);
        bitmap.ApplyEffect(effect);

        VerifyRamp(bitmap, inverted: Rectangle.Empty);
    }

    // Drawing an image through the effect renders the complemented ramp onto the destination, fully replacing the
    // destination background because the output is opaque, while the source bitmap is left unchanged.
    [Fact]
    public void DrawImage_Effect_DrawsComplementWithoutChangingSource()
    {
        using Bitmap source = CreateRamp(PixelFormat.Format32bppArgb);
        Color[] original = GetPixels(source);
        using Bitmap target = new(RampWidth + 4, RampHeight + 2, PixelFormat.Format32bppArgb);
        Fill(target, Color.Green);

        using (Graphics graphics = Graphics.FromImage(target))
        using (InvertEffect effect = new())
        {
            graphics.DrawImage(source, effect);
        }

        for (int y = 0; y < target.Height; y++)
        {
            for (int x = 0; x < target.Width; x++)
            {
                Color expected = x < RampWidth && y < RampHeight
                    ? Complement(RampColor(x, y))
                    : Color.Green;
                target.GetPixel(x, y).ToArgb().Should().Be(expected.ToArgb(), $"pixel ({x}, {y})");
            }
        }

        GetPixels(source).Should().Equal(original);
    }

    // Drawing translucent and transparent source pixels through the effect still produces opaque complemented
    // colors that do not blend with the destination background.
    [Fact]
    public void DrawImage_EffectTranslucentSource_DrawsOpaqueComplement()
    {
        using Bitmap source = new(4, 1, PixelFormat.Format32bppArgb);
        Color[] colors =
        [
            Color.FromArgb(0, 200, 100, 30),
            Color.FromArgb(64, 200, 100, 30),
            Color.FromArgb(128, 10, 20, 250),
            Color.FromArgb(255, 10, 20, 250)
        ];

        for (int x = 0; x < colors.Length; x++)
        {
            source.SetPixel(x, 0, colors[x]);
        }

        Color[] original = GetPixels(source);
        using Bitmap target = new(4, 1, PixelFormat.Format32bppArgb);
        Fill(target, Color.Green);

        using (Graphics graphics = Graphics.FromImage(target))
        using (InvertEffect effect = new())
        {
            graphics.DrawImage(source, effect);
        }

        for (int x = 0; x < colors.Length; x++)
        {
            target.GetPixel(x, 0).ToArgb().Should().Be(Complement(colors[x]).ToArgb(), $"pixel ({x}, 0)");
        }

        GetPixels(source).Should().Equal(original);
    }

    // Drawing only a source rectangle through the effect renders the complement of just that portion, in place,
    // leaving the rest of the destination untouched and the source unchanged.
    [Fact]
    public void DrawImage_EffectSourceRectangle_DrawsComplementOfPortionOnly()
    {
        using Bitmap source = CreateRamp(PixelFormat.Format32bppArgb);
        Color[] original = GetPixels(source);
        using Bitmap target = new(RampWidth, RampHeight, PixelFormat.Format32bppArgb);
        Fill(target, Color.Green);
        Rectangle portion = new(40, 1, 150, 1);

        using (Graphics graphics = Graphics.FromImage(target))
        using (InvertEffect effect = new())
        {
            graphics.DrawImage(source, effect, portion, transform: null, GraphicsUnit.Pixel, imageAttr: null);
        }

        for (int y = 0; y < target.Height; y++)
        {
            for (int x = 0; x < target.Width; x++)
            {
                Color expected = portion.Contains(x, y) ? Complement(RampColor(x, y)) : Color.Green;
                target.GetPixel(x, y).ToArgb().Should().Be(expected.ToArgb(), $"pixel ({x}, {y})");
            }
        }

        GetPixels(source).Should().Equal(original);
    }

    // Each row covers every value 0..255 in each channel, offset between channels and reversed on the second row,
    // so neighboring channels never share a value and a channel swap would be detected.
    private static Color RampColor(int x, int y)
    {
        int value = y == 0 ? x : 255 - x;
        return Color.FromArgb(255, value, (value + 85) & 0xFF, (value + 170) & 0xFF);
    }

    private static Color Complement(Color color) => Color.FromArgb(255, 255 - color.R, 255 - color.G, 255 - color.B);

    private static Bitmap CreateRamp(PixelFormat format)
    {
        Bitmap bitmap = new(RampWidth, RampHeight, format);
        for (int y = 0; y < RampHeight; y++)
        {
            for (int x = 0; x < RampWidth; x++)
            {
                bitmap.SetPixel(x, y, RampColor(x, y));
            }
        }

        return bitmap;
    }

    // Verifies that pixels inside the inverted rectangle hold the complemented ramp and all others hold the original.
    private static void VerifyRamp(Bitmap bitmap, Rectangle inverted)
    {
        bitmap.Size.Should().Be(new Size(RampWidth, RampHeight));

        for (int y = 0; y < RampHeight; y++)
        {
            for (int x = 0; x < RampWidth; x++)
            {
                Color original = RampColor(x, y);
                Color expected = inverted.Contains(x, y) ? Complement(original) : original;
                bitmap.GetPixel(x, y).ToArgb().Should().Be(expected.ToArgb(), $"pixel ({x}, {y}) with inverted area {inverted}");
            }
        }
    }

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

    private static Color[] GetPixels(Bitmap bitmap)
    {
        Color[] pixels = new Color[bitmap.Width * bitmap.Height];
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                pixels[y * bitmap.Width + x] = bitmap.GetPixel(x, y);
            }
        }

        return pixels;
    }
}
