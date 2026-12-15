// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;

namespace System.Drawing.Imaging.Effects.Tests;

public class GrayScaleEffectTests
{
    // Translucent pixels drawn through Graphics are premultiplied and then unpremultiplied, which loses precision in
    // the color channels. All other paths must match the rounded luminance exactly.
    private const int PremultipliedTolerance = 1;

    private static readonly Color[] s_sourceColors =
    [
        Color.FromArgb(255, 255, 0, 0),
        Color.FromArgb(255, 0, 255, 0),
        Color.FromArgb(255, 0, 0, 255),
        Color.FromArgb(255, 10, 200, 90),
        Color.FromArgb(255, 255, 255, 255),
        Color.FromArgb(255, 0, 0, 0),
        Color.FromArgb(128, 255, 0, 0),
        Color.FromArgb(64, 10, 200, 90),
        Color.FromArgb(255, 200, 100, 50),
        Color.FromArgb(0, 10, 200, 90)
    ];

    // The effect is a color matrix whose red, green and blue output columns are all the same weighted sum of the
    // input channels, while alpha passes through unchanged and no translation is added.
    [Fact]
    public void Matrix_UsesLuminanceWeightsForEveryColorChannelAndPreservesAlpha()
    {
        using GrayScaleEffect effect = new();
        ColorMatrix matrix = effect.Matrix;

        float[] inputWeights = [0.299f, 0.587f, 0.114f];
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                matrix[row, column].Should().Be(inputWeights[row], $"row {row}, column {column}");
            }

            matrix[row, 3].Should().Be(0, $"color row {row} must not feed alpha");
            matrix[row, 4].Should().Be(0);
        }

        for (int column = 0; column < 3; column++)
        {
            (matrix[0, column] + matrix[1, column] + matrix[2, column]).Should().BeApproximately(
                1.0f, 0.0001f, $"output column {column} must keep white at full intensity");
        }

        for (int column = 0; column < 5; column++)
        {
            matrix[3, column].Should().Be(column == 3 ? 1 : 0, $"alpha row, column {column}");
            matrix[4, column].Should().Be(column == 4 ? 1 : 0, $"translation row, column {column}");
        }
    }

    public static TheoryData<PixelFormat, int, int, int> OpaqueColorData()
    {
        TheoryData<PixelFormat, int, int, int> data = [];
        (int R, int G, int B)[] colors =
        [
            (255, 0, 0),
            (0, 255, 0),
            (0, 0, 255),
            (255, 255, 255),
            (0, 0, 0),
            (128, 128, 128),
            (10, 200, 90),
            (1, 0, 0),
            (2, 0, 0),
            (0, 1, 0),
            (0, 0, 5)
        ];

        foreach (PixelFormat format in new[] { PixelFormat.Format32bppArgb, PixelFormat.Format32bppPArgb, PixelFormat.Format24bppRgb })
        {
            foreach ((int r, int g, int b) in colors)
            {
                data.Add(format, r, g, b);
            }
        }

        return data;
    }

    // Applying the effect to an opaque pixel must produce a neutral gray whose level is the weighted luminance of the
    // original red, green and blue values. Primaries prove each weight is applied to the right channel, white and
    // black prove the extremes, gray proves neutral colors are kept, and near-black values prove the result is rounded
    // to the nearest byte rather than truncated.
    [Theory]
    [MemberData(nameof(OpaqueColorData))]
    public void ApplyEffect_OpaquePixel_ProducesNeutralGrayWithExpectedLuminance(PixelFormat format, int r, int g, int b)
    {
        using Bitmap bitmap = new(3, 2, format);
        Color source = Color.FromArgb(r, g, b);
        Fill(bitmap, source);
        using GrayScaleEffect effect = new();

        bitmap.ApplyEffect(effect);

        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                VerifyGray(bitmap.GetPixel(x, y), source, tolerance: 0, $"pixel ({x}, {y})");
            }
        }
    }

    // Translucent and fully transparent pixels must keep their exact alpha value while their straight color values
    // are converted to gray.
    [Theory]
    [InlineData(128, 255, 0, 0)]
    [InlineData(128, 10, 200, 90)]
    [InlineData(254, 0, 255, 0)]
    [InlineData(1, 255, 255, 255)]
    [InlineData(0, 10, 200, 90)]
    public void ApplyEffect_TranslucentPixel_PreservesAlpha(int a, int r, int g, int b)
    {
        using Bitmap bitmap = new(3, 2, PixelFormat.Format32bppArgb);
        Color source = Color.FromArgb(a, r, g, b);
        Fill(bitmap, source);
        using GrayScaleEffect effect = new();

        bitmap.ApplyEffect(effect);

        VerifyGray(bitmap.GetPixel(1, 1), source, tolerance: 0, "translucent pixel");
    }

    // Only pixels inside the requested area are converted; every pixel outside it keeps its original color.
    [Fact]
    public void ApplyEffect_Area_ConvertsOnlyPixelsInsideArea()
    {
        using Bitmap bitmap = CreatePatternBitmap(6, 5);
        using Bitmap original = CreatePatternBitmap(6, 5);
        using GrayScaleEffect effect = new();
        Rectangle area = new(1, 2, 3, 2);

        bitmap.ApplyEffect(effect, area);

        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Color source = original.GetPixel(x, y);
                Color actual = bitmap.GetPixel(x, y);
                if (area.Contains(x, y))
                {
                    VerifyGray(actual, source, tolerance: 0, $"pixel ({x}, {y}) inside {area}");
                }
                else
                {
                    actual.ToArgb().Should().Be(source.ToArgb(), $"pixel ({x}, {y}) outside {area}");
                }
            }
        }
    }

    // Because the weights sum to one, gray input is a fixed point: applying the effect a second time must not change
    // an image that is already grayscale.
    [Fact]
    public void ApplyEffect_AppliedTwice_SecondApplicationChangesNothing()
    {
        using Bitmap bitmap = CreatePatternBitmap(6, 5);
        using GrayScaleEffect effect = new();

        bitmap.ApplyEffect(effect);
        int[] once = GetArgbValues(bitmap);

        bitmap.ApplyEffect(effect);

        GetArgbValues(bitmap).Should().Equal(once);
    }

    // Drawing an image with the effect must write grayscale pixels with preserved alpha to the destination, while
    // the source image itself is left exactly as it was. The destination starts an opaque color that no expected
    // output can match, so every pixel, including a fully transparent one, proves it was actually written.
    [Fact]
    public void DrawImage_WithEffect_DrawsGrayscaleAndLeavesSourceUnchanged()
    {
        using Bitmap source = CreatePatternBitmap(6, 5);
        int[] sourceBefore = GetArgbValues(source);
        using Bitmap destination = new(6, 5, PixelFormat.Format32bppArgb);
        Fill(destination, Color.Magenta);
        using GrayScaleEffect effect = new();

        using (Graphics graphics = Graphics.FromImage(destination))
        {
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.DrawImage(source, effect);
        }

        GetArgbValues(source).Should().Equal(sourceBefore, "the source image must not be modified");

        for (int y = 0; y < destination.Height; y++)
        {
            for (int x = 0; x < destination.Width; x++)
            {
                Color expectedSource = source.GetPixel(x, y);
                Color actual = destination.GetPixel(x, y);
                if (expectedSource.A == 0)
                {
                    // Fully transparent pixels are stored premultiplied while drawing, so their color becomes zero.
                    actual.ToArgb().Should().Be(0, $"pixel ({x}, {y}) is fully transparent");
                }
                else
                {
                    int tolerance = expectedSource.A == 255 ? 0 : PremultipliedTolerance;
                    VerifyGray(actual, expectedSource, tolerance, $"pixel ({x}, {y})");
                }
            }
        }
    }

    private static Bitmap CreatePatternBitmap(int width, int height)
    {
        Bitmap bitmap = new(width, height, PixelFormat.Format32bppArgb);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bitmap.SetPixel(x, y, s_sourceColors[(y * width + x) % s_sourceColors.Length]);
            }
        }

        return bitmap;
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

    private static int[] GetArgbValues(Bitmap bitmap)
    {
        int[] values = new int[bitmap.Width * bitmap.Height];
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                values[y * bitmap.Width + x] = bitmap.GetPixel(x, y).ToArgb();
            }
        }

        return values;
    }

    private static void VerifyGray(Color actual, Color source, int tolerance, string because)
    {
        int expectedLuminance = (int)Math.Round(0.299 * source.R + 0.587 * source.G + 0.114 * source.B);

        actual.A.Should().Be(source.A, $"{because}: alpha must be preserved");
        actual.G.Should().Be(actual.R, $"{because}: green must equal red");
        actual.B.Should().Be(actual.R, $"{because}: blue must equal red");

        ((int)actual.R).Should().BeCloseTo(expectedLuminance, (uint)tolerance, $"{because}: luminance of {source}");
    }
}
