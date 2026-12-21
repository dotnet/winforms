// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#if NET9_0_OR_GREATER

using System.Drawing.Drawing2D;

namespace System.Drawing.Imaging.Effects.Tests;

/// <summary>
///  Verifies the pixel output of the vivid color enhancement effect.
/// </summary>
public class VividEffectTests
{
    public static TheoryData<int, int, int, int> Pixels { get; } = new()
    {
        { 255, 180, 0, 0 },
        { 255, 0, 180, 0 },
        { 255, 0, 0, 180 },
        { 255, 160, 100, 60 },
        { 255, 240, 140, 20 },
        { 255, 120, 120, 120 },
        { 128, 160, 100, 60 },
        { 0, 0, 0, 0 }
    };

    // Applying vivid enhancement in place boosts dominant channels, clamps out-of-range values,
    // and preserves neutral gray and alpha.
    [Theory]
    [MemberData(nameof(Pixels))]
    public void Bitmap_ApplyEffect_TransformsPixel(int alpha, int red, int green, int blue)
    {
        using Bitmap bitmap = new(1, 1, PixelFormat.Format32bppArgb);
        bitmap.SetPixel(0, 0, Color.FromArgb(alpha, red, green, blue));
        using VividEffect effect = new();

        bitmap.ApplyEffect(effect);

        AssertVividPixel(bitmap.GetPixel(0, 0), alpha, red, green, blue);
    }

    // Drawing with vivid enhancement transforms the destination pixel without changing the source.
    [Theory]
    [MemberData(nameof(Pixels))]
    public void Graphics_DrawImage_TransformsPixelWithoutChangingSource(int alpha, int red, int green, int blue)
    {
        using Bitmap source = new(1, 1, PixelFormat.Format32bppArgb);
        Color original = Color.FromArgb(alpha, red, green, blue);
        source.SetPixel(0, 0, original);
        using Bitmap destination = new(1, 1, PixelFormat.Format32bppArgb);
        destination.SetPixel(0, 0, Color.Magenta);
        using VividEffect effect = new();

        using (Graphics graphics = Graphics.FromImage(destination))
        {
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.DrawImage(source, effect);
        }

        AssertVividPixel(destination.GetPixel(0, 0), alpha, red, green, blue);
        source.GetPixel(0, 0).ToArgb().Should().Be(original.ToArgb());
    }

    private static void AssertVividPixel(Color actual, int alpha, int red, int green, int blue)
    {
        actual.A.Should().Be((byte)alpha);
        if (alpha == 0)
        {
            // RGB values of a fully transparent pixel are not observable.
            return;
        }

        AssertChannel(actual.R, EnhanceChannel(red, green, blue), "red");
        AssertChannel(actual.G, EnhanceChannel(green, red, blue), "green");
        AssertChannel(actual.B, EnhanceChannel(blue, red, green), "blue");
    }

    // Allow one byte of rounding error when GDI+ converts the matrix output to an ARGB pixel.
    private static void AssertChannel(int actual, int expected, string channel)
        => actual.Should().BeInRange(expected - 1, expected + 1, "of rounding in the {0} channel", channel);

    private static int EnhanceChannel(int channel, int other1, int other2)
        => Math.Clamp((int)Math.Round((12 * channel - other1 - other2) / 10.0), 0, 255);
}
#endif
