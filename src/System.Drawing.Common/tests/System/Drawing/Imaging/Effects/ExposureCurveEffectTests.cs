// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Effects.Tests;

public class ExposureCurveEffectTests
{
    // Gray levels covering black, white, the midpoint pair and levels near both ends of the range.
    private static readonly int[] s_rampLevels = [0, 1, 32, 64, 127, 128, 191, 223, 254, 255];

    // Every exposure inside the documented -256..256 range is accepted for every channel, and both properties report
    // the constructor arguments before and after the effect is applied to a bitmap.
    [Theory]
    [InlineData(CurveChannel.All, 0)]
    [InlineData(CurveChannel.All, 1)]
    [InlineData(CurveChannel.All, -1)]
    [InlineData(CurveChannel.All, 128)]
    [InlineData(CurveChannel.All, -255)]
    [InlineData(CurveChannel.All, 255)]
    [InlineData(CurveChannel.All, -256)]
    [InlineData(CurveChannel.All, 256)]
    [InlineData(CurveChannel.Red, -256)]
    [InlineData(CurveChannel.Green, 0)]
    [InlineData(CurveChannel.Blue, 256)]
    public void Constructor_ValidExposure_RetainsExposureAndChannel(CurveChannel channel, int exposure)
    {
        using ExposureCurveEffect effect = new(channel, exposure);

        effect.Exposure.Should().Be(exposure);
        effect.Channel.Should().Be(channel);

        using Bitmap bitmap = new(10, 10);
        bitmap.ApplyEffect(effect);

        effect.Exposure.Should().Be(exposure);
        effect.Channel.Should().Be(channel);
    }

    // An exposure just outside the documented range, or at the extremes of int, is rejected by GDI+ when the effect
    // is created, whichever channel is selected.
    [Theory]
    [InlineData(CurveChannel.All, -257)]
    [InlineData(CurveChannel.All, 257)]
    [InlineData(CurveChannel.All, int.MinValue)]
    [InlineData(CurveChannel.All, int.MaxValue)]
    [InlineData(CurveChannel.Red, 257)]
    [InlineData(CurveChannel.Green, -257)]
    [InlineData(CurveChannel.Blue, 257)]
    public void Constructor_OutOfRangeExposure_ThrowsArgumentException(CurveChannel channel, int exposure)
    {
        Action action = () => _ = new ExposureCurveEffect(channel, exposure);
        action.Should().ThrowExactly<ArgumentException>();
    }

    public static TheoryData<int, int[]> RampMapping_TestData => new()
    {
        // Zero exposure leaves every level unchanged.
        { 0, [0, 1, 32, 64, 127, 128, 191, 223, 254, 255] },

        // Positive exposure brightens the ramp, saturating more of the upper levels as exposure grows.
        { 1, [1, 2, 33, 65, 128, 128, 192, 224, 254, 255] },
        { 32, [32, 33, 64, 96, 159, 159, 223, 253, 255, 255] },
        { 64, [64, 65, 96, 128, 191, 191, 253, 255, 255, 255] },
        { 128, [128, 129, 160, 192, 255, 255, 255, 255, 255, 255] },

        // Negative exposure darkens the ramp, crushing more of the lower levels to black as exposure falls.
        { -1, [0, 1, 31, 63, 126, 126, 190, 222, 253, 254] },
        { -32, [0, 0, 2, 32, 95, 95, 159, 191, 222, 223] },
        { -64, [0, 0, 0, 2, 63, 63, 127, 159, 190, 191] },
        { -128, [0, 0, 0, 0, 0, 0, 63, 95, 126, 127] },

        // Near and at the range limits the whole ramp is driven to white or black.
        { 255, [255, 255, 255, 255, 255, 255, 255, 255, 255, 255] },
        { 256, [255, 255, 255, 255, 255, 255, 255, 255, 255, 255] },
        { -255, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0] },
        { -256, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0] },
    };

    // Applying the effect to all channels of an opaque black-to-white gray ramp maps each level to the expected value
    // (the 127/128 midpoint may round one level higher on some architectures); the output stays gray, opaque and
    // ordered.
    [Theory]
    [MemberData(nameof(RampMapping_TestData))]
    public void ApplyEffect_GrayRamp_MapsEachLevel(int exposure, int[] expectedLevels)
    {
        using Bitmap bitmap = new(s_rampLevels.Length, 1);
        for (int i = 0; i < s_rampLevels.Length; i++)
        {
            int level = s_rampLevels[i];
            bitmap.SetPixel(i, 0, Color.FromArgb(255, level, level, level));
        }

        using ExposureCurveEffect effect = new(CurveChannel.All, exposure);
        bitmap.ApplyEffect(effect);

        int[] actualLevels = new int[s_rampLevels.Length];
        for (int i = 0; i < s_rampLevels.Length; i++)
        {
            Color pixel = bitmap.GetPixel(i, 0);
            pixel.A.Should().Be(255, $"gray level {s_rampLevels[i]}");
            pixel.G.Should().Be(pixel.R, $"gray level {s_rampLevels[i]}");
            pixel.B.Should().Be(pixel.R, $"gray level {s_rampLevels[i]}");
            actualLevels[i] = pixel.R;
        }

        // GDI+ rounds the 127/128 midpoint differently by architecture: for some nonzero exposures x86 maps it one
        // level higher than x64 and arm64. Every other level, and every level at zero exposure, must match exactly.
        for (int i = 0; i < s_rampLevels.Length; i++)
        {
            int expected = expectedLevels[i];
            if (exposure != 0 && s_rampLevels[i] is 127 or 128 && expected is not (0 or 255))
            {
                actualLevels[i].Should().BeInRange(expected, expected + 1, $"gray level {s_rampLevels[i]}");
            }
            else
            {
                actualLevels[i].Should().Be(expected, $"gray level {s_rampLevels[i]}");
            }
        }

        actualLevels.Should().BeInAscendingOrder();
    }

    // Selecting a single channel adjusts only that channel and leaves the other two untouched, while All adjusts every
    // color channel of the same pixel.
    [Theory]
    [InlineData(CurveChannel.Red, 128, 192, 128, 191)]
    [InlineData(CurveChannel.Green, 128, 64, 255, 191)]
    [InlineData(CurveChannel.Blue, 128, 64, 128, 255)]
    [InlineData(CurveChannel.All, 128, 192, 255, 255)]
    [InlineData(CurveChannel.Red, -128, 0, 128, 191)]
    [InlineData(CurveChannel.Green, -128, 64, 0, 191)]
    [InlineData(CurveChannel.Blue, -128, 64, 128, 63)]
    [InlineData(CurveChannel.All, -128, 0, 0, 63)]
    public void ApplyEffect_Channel_AdjustsOnlySelectedChannels(
        CurveChannel channel,
        int exposure,
        int expectedRed,
        int expectedGreen,
        int expectedBlue)
    {
        using Bitmap bitmap = new(1, 1);
        bitmap.SetPixel(0, 0, Color.FromArgb(255, 64, 128, 191));
        using ExposureCurveEffect effect = new(channel, exposure);

        bitmap.ApplyEffect(effect);

        bitmap.GetPixel(0, 0).ToArgb().Should().Be(
            Color.FromArgb(255, expectedRed, expectedGreen, expectedBlue).ToArgb());
    }

    // Exposure only changes color channels: the alpha of translucent and fully transparent pixels is preserved, and
    // the color channels are adjusted as straight (not premultiplied) values.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(128)]
    [InlineData(254)]
    public void ApplyEffect_TranslucentPixel_PreservesAlpha(int alpha)
    {
        (CurveChannel Channel, int Exposure, Color Expected)[] cases =
        [
            (CurveChannel.All, 128, Color.FromArgb(alpha, 192, 255, 255)),
            (CurveChannel.All, -128, Color.FromArgb(alpha, 0, 0, 63)),
            (CurveChannel.Red, 128, Color.FromArgb(alpha, 192, 128, 191)),
            (CurveChannel.Blue, -128, Color.FromArgb(alpha, 64, 128, 63)),
        ];

        foreach ((CurveChannel channel, int exposure, Color expected) in cases)
        {
            using Bitmap bitmap = new(1, 1);
            bitmap.SetPixel(0, 0, Color.FromArgb(alpha, 64, 128, 191));
            using ExposureCurveEffect effect = new(channel, exposure);

            bitmap.ApplyEffect(effect);

            bitmap.GetPixel(0, 0).ToArgb().Should().Be(
                expected.ToArgb(),
                $"channel {channel}, exposure {exposure}");
        }
    }
}
