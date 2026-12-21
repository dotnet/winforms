// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Effects.Tests;

public class DensityCurveEffectTests
{
    public static TheoryData<CurveChannel, int> ValidChannelDensityData()
    {
        TheoryData<CurveChannel, int> data = [];
        foreach (CurveChannel channel in new[] { CurveChannel.All, CurveChannel.Red, CurveChannel.Green, CurveChannel.Blue })
        {
            foreach (int density in new[] { -256, -255, -1, 0, 1, 255, 256 })
            {
                data.Add(channel, density);
            }
        }

        return data;
    }

    // The requested channel and density, including both ends of the documented -256 through 256 range and the values
    // just inside them, must be accepted and read back unchanged.
    [Theory]
    [MemberData(nameof(ValidChannelDensityData))]
    public void Constructor_ValidDensity_ReadsBackChannelAndDensity(CurveChannel channel, int density)
    {
        using DensityCurveEffect effect = new(channel, density);

        effect.Density.Should().Be(density);
        effect.Channel.Should().Be(channel);
    }

    // Densities just outside the documented range, and the extreme integer values, must be rejected for every channel.
    [Theory]
    [InlineData(CurveChannel.All, int.MinValue)]
    [InlineData(CurveChannel.All, int.MaxValue)]
    [InlineData(CurveChannel.Red, -257)]
    [InlineData(CurveChannel.Red, 257)]
    [InlineData(CurveChannel.Green, -257)]
    [InlineData(CurveChannel.Green, 257)]
    [InlineData(CurveChannel.Blue, -257)]
    [InlineData(CurveChannel.Blue, 257)]
    public void Constructor_DensityOutOfRange_ThrowsArgumentException(CurveChannel channel, int density)
    {
        Action action = () => new DensityCurveEffect(channel, density).Dispose();

        action.Should().Throw<ArgumentException>();
    }

    // Applying the effect to all channels of an opaque grayscale ramp shifts every gray level by the density, clamped
    // to 0 and 255: positive values lighten, negative values darken, zero leaves the image unchanged, and the range
    // endpoints saturate the whole ramp to white or black. The ramp stays gray, ordered and opaque.
    [Theory]
    [InlineData(-256)]
    [InlineData(-255)]
    [InlineData(-128)]
    [InlineData(-64)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(64)]
    [InlineData(128)]
    [InlineData(255)]
    [InlineData(256)]
    public void ApplyEffect_AllChannels_ShiftsGrayscaleRamp(int density)
    {
        using Bitmap bitmap = CreateGrayscaleRamp();
        using DensityCurveEffect effect = new(CurveChannel.All, density);

        bitmap.ApplyEffect(effect);

        int previous = 0;
        for (int level = 0; level < 256; level++)
        {
            Color actual = bitmap.GetPixel(level, 0);
            actual.A.Should().Be(255);
            actual.G.Should().Be(actual.R, because: $"gray level {level} must stay gray");
            actual.B.Should().Be(actual.R, because: $"gray level {level} must stay gray");
            VerifyShiftedLevel(level, density, actual.R);
            ((int)actual.R).Should().BeGreaterThanOrEqualTo(previous, because: $"gray level {level} must keep ramp order");
            previous = actual.R;
        }
    }

    // Applying the effect to a single channel adjusts only that channel of a grayscale ramp; the other two color
    // channels and alpha keep their original values.
    [Theory]
    [InlineData(CurveChannel.Red, -128)]
    [InlineData(CurveChannel.Red, 128)]
    [InlineData(CurveChannel.Green, -128)]
    [InlineData(CurveChannel.Green, 128)]
    [InlineData(CurveChannel.Blue, -128)]
    [InlineData(CurveChannel.Blue, 128)]
    public void ApplyEffect_SingleChannel_AdjustsOnlyThatChannel(CurveChannel channel, int density)
    {
        using Bitmap bitmap = CreateGrayscaleRamp();
        using DensityCurveEffect effect = new(channel, density);

        bitmap.ApplyEffect(effect);

        for (int level = 0; level < 256; level++)
        {
            Color actual = bitmap.GetPixel(level, 0);
            actual.A.Should().Be(255);
            VerifyChannel(CurveChannel.Red, actual.R);
            VerifyChannel(CurveChannel.Green, actual.G);
            VerifyChannel(CurveChannel.Blue, actual.B);

            void VerifyChannel(CurveChannel current, byte value)
            {
                if (current == channel)
                {
                    VerifyShiftedLevel(level, density, value);
                }
                else
                {
                    ((int)value).Should().Be(level, because: $"the {current} channel is not adjusted");
                }
            }
        }
    }

    // Translucent pixels keep their alpha while their straight (non-premultiplied) color values are shifted by the
    // density, so the curve is applied to the color and not to the opacity.
    [Theory]
    [InlineData(-64)]
    [InlineData(64)]
    public void ApplyEffect_TranslucentPixels_PreservesAlpha(int density)
    {
        using Bitmap bitmap = new(4, 1, PixelFormat.Format32bppArgb);
        Color[] source =
        [
            Color.FromArgb(255, 200, 100, 30),
            Color.FromArgb(192, 200, 100, 30),
            Color.FromArgb(128, 200, 100, 30),
            Color.FromArgb(64, 200, 100, 30)
        ];

        for (int x = 0; x < source.Length; x++)
        {
            bitmap.SetPixel(x, 0, source[x]);
        }

        using DensityCurveEffect effect = new(CurveChannel.All, density);
        bitmap.ApplyEffect(effect);

        for (int x = 0; x < source.Length; x++)
        {
            Color original = source[x];
            Color expected = Color.FromArgb(
                original.A,
                Math.Clamp(original.R + density, 0, 255),
                Math.Clamp(original.G + density, 0, 255),
                Math.Clamp(original.B + density, 0, 255));

            bitmap.GetPixel(x, 0).Should().Be(expected, because: $"alpha {original.A}");
        }
    }

    // GDI+ rounds off the corners of the clamped density curve, so levels within a few steps of the 0 and 255 clamp
    // corners may differ from the straight clamped line by up to two levels. Everywhere else the shift must be exact,
    // as must the identity at a density of zero and the full black or white saturation at the -256 and 256 endpoints.
    private static void VerifyShiftedLevel(int level, int density, int actual)
    {
        const int CornerWidth = 8;
        const uint CornerTolerance = 2;

        int shifted = level + density;
        int expected = Math.Clamp(shifted, 0, 255);
        bool nearCorner = Math.Abs(shifted) <= CornerWidth || Math.Abs(shifted - 255) <= CornerWidth;

        if (nearCorner && density != 0 && Math.Abs(density) != 256)
        {
            actual.Should().BeCloseTo(expected, CornerTolerance, because: $"gray level {level} with density {density}");
        }
        else
        {
            actual.Should().Be(expected, because: $"gray level {level} with density {density}");
        }
    }

    private static Bitmap CreateGrayscaleRamp()
    {
        Bitmap bitmap = new(256, 1, PixelFormat.Format32bppArgb);
        for (int level = 0; level < 256; level++)
        {
            bitmap.SetPixel(level, 0, Color.FromArgb(255, level, level, level));
        }

        return bitmap;
    }
}
