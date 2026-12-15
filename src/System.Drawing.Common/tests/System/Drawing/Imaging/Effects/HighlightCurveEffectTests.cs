// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Effects.Tests;

public class HighlightCurveEffectTests
{
    // The highest gray level that a highlight curve must never touch.
    private const int HalfIntensity = 128;

    // Bright levels strictly inside the upper half of the range, used to compare adjustment strengths.
    private static readonly int[] s_brightLevels = [160, 192, 224];

    // The constructor arguments must be reported back unchanged by the Channel and Highlight properties,
    // including the accepted -100 and 100 limits and every defined channel.
    [Theory]
    [InlineData(CurveChannel.All, -100)]
    [InlineData(CurveChannel.All, 0)]
    [InlineData(CurveChannel.All, 100)]
    [InlineData(CurveChannel.Red, -1)]
    [InlineData(CurveChannel.Green, 1)]
    [InlineData(CurveChannel.Blue, 57)]
    public void Ctor_ChannelAndHighlight_RoundTrip(CurveChannel channel, int highlight)
    {
        using HighlightCurveEffect effect = new(channel, highlight);

        effect.Channel.Should().Be(channel);
        effect.Highlight.Should().Be(highlight);
    }

    // Values beyond the -100 through 100 range, including the extreme integers, are rejected by GDI+ regardless
    // of the targeted channel.
    [Theory]
    [InlineData(CurveChannel.All, int.MinValue)]
    [InlineData(CurveChannel.All, int.MaxValue)]
    [InlineData(CurveChannel.Red, -101)]
    [InlineData(CurveChannel.Green, 101)]
    [InlineData(CurveChannel.Blue, 101)]
    public void Ctor_HighlightOutOfRange_ThrowsArgumentException(CurveChannel channel, int highlight)
    {
        Action action = () => _ = new HighlightCurveEffect(channel, highlight);

        action.Should().Throw<ArgumentException>();
    }

    // A zero adjustment is the identity curve: every gray level of a full ramp is left unchanged.
    [Fact]
    public void Apply_ZeroHighlight_LeavesRampUnchanged()
    {
        Color[] result = ApplyToGrayRamp(CurveChannel.All, 0);

        for (int level = 0; level < 256; level++)
        {
            result[level].Should().Be(Color.FromArgb(255, level, level, level), $"level {level} should be unchanged");
        }
    }

    // A positive adjustment lightens only the bright half of the ramp. Dark levels and the end points stay put,
    // and no bright sample darkens.
    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    [InlineData(100)]
    public void Apply_PositiveHighlight_LightensOnlyBrightLevels(int highlight)
    {
        Color[] result = ApplyToGrayRamp(CurveChannel.All, highlight);

        VerifyDarkLevelsAndEndsUnchanged(result);
        for (int level = HalfIntensity + 1; level < 255; level++)
        {
            result[level].R.Should().BeGreaterThanOrEqualTo((byte)level, $"level {level} should not darken");
        }

        result[192].R.Should().BeGreaterThan(192);
        VerifyGrayAndOpaque(result);
    }

    // A negative adjustment darkens only the bright half of the ramp. Dark levels and the end points stay put,
    // and no bright sample lightens.
    [Theory]
    [InlineData(-1)]
    [InlineData(-50)]
    [InlineData(-100)]
    public void Apply_NegativeHighlight_DarkensOnlyBrightLevels(int highlight)
    {
        Color[] result = ApplyToGrayRamp(CurveChannel.All, highlight);

        VerifyDarkLevelsAndEndsUnchanged(result);
        for (int level = HalfIntensity + 1; level < 255; level++)
        {
            result[level].R.Should().BeLessThanOrEqualTo((byte)level, $"level {level} should not lighten");
        }

        result[192].R.Should().BeLessThan(192);
        VerifyGrayAndOpaque(result);
    }

    // Larger magnitudes move bright levels further in the same direction, so the limits produce the strongest
    // change.
    [Fact]
    public void Apply_HighlightMagnitude_ScalesBrightAdjustment()
    {
        Color[] plus50 = ApplyToGrayRamp(CurveChannel.All, 50);
        Color[] plus100 = ApplyToGrayRamp(CurveChannel.All, 100);
        Color[] minus50 = ApplyToGrayRamp(CurveChannel.All, -50);
        Color[] minus100 = ApplyToGrayRamp(CurveChannel.All, -100);

        foreach (int level in s_brightLevels)
        {
            plus100[level].R.Should().BeGreaterThanOrEqualTo(plus50[level].R, $"level {level}");
            plus50[level].R.Should().BeGreaterThan((byte)level, $"level {level}");
            minus100[level].R.Should().BeLessThanOrEqualTo(minus50[level].R, $"level {level}");
            minus50[level].R.Should().BeLessThan((byte)level, $"level {level}");
        }

        plus100[192].R.Should().BeGreaterThan(plus50[192].R);
        minus100[192].R.Should().BeLessThan(minus50[192].R);
    }

    // Targeting a single channel must apply exactly the all-channel curve to that channel and leave the other
    // color channels and alpha untouched.
    [Theory]
    [InlineData(CurveChannel.Red, 100)]
    [InlineData(CurveChannel.Green, 100)]
    [InlineData(CurveChannel.Blue, 100)]
    [InlineData(CurveChannel.Red, -100)]
    [InlineData(CurveChannel.Green, -100)]
    [InlineData(CurveChannel.Blue, -100)]
    public void Apply_SingleChannel_AdjustsOnlyThatChannel(CurveChannel channel, int highlight)
    {
        Color[] allChannels = ApplyToGrayRamp(CurveChannel.All, highlight);
        Color[] result = ApplyToGrayRamp(channel, highlight);

        // The curve must actually change the bright half, otherwise the comparison below proves nothing.
        allChannels[192].R.Should().NotBe(192);

        for (int level = 0; level < 256; level++)
        {
            byte expected = allChannels[level].R;
            Color actual = result[level];

            actual.A.Should().Be(255, $"alpha at level {level}");
            actual.R.Should().Be(channel == CurveChannel.Red ? expected : (byte)level, $"red at level {level}");
            actual.G.Should().Be(channel == CurveChannel.Green ? expected : (byte)level, $"green at level {level}");
            actual.B.Should().Be(channel == CurveChannel.Blue ? expected : (byte)level, $"blue at level {level}");
        }
    }

    // The curve adjusts color channels only: translucent pixels must keep their original alpha while the
    // targeted channel of a bright pixel still moves in the requested direction.
    [Theory]
    [InlineData(CurveChannel.All, 100)]
    [InlineData(CurveChannel.All, -100)]
    [InlineData(CurveChannel.Red, 100)]
    [InlineData(CurveChannel.Blue, -100)]
    public void Apply_TranslucentPixels_PreservesAlpha(CurveChannel channel, int highlight)
    {
        const int Alpha = 128;
        Color[] result = ApplyToGrayRamp(channel, highlight, Alpha);

        for (int level = 0; level < 256; level++)
        {
            result[level].A.Should().Be(Alpha, $"alpha at level {level}");
        }

        byte adjusted = channel == CurveChannel.Blue ? result[192].B : result[192].R;
        if (highlight > 0)
        {
            adjusted.Should().BeGreaterThan(192);
        }
        else
        {
            adjusted.Should().BeLessThan(192);
        }
    }

    private static Color[] ApplyToGrayRamp(CurveChannel channel, int highlight, int alpha = 255)
    {
        using Bitmap bitmap = new(256, 1);
        for (int level = 0; level < 256; level++)
        {
            bitmap.SetPixel(level, 0, Color.FromArgb(alpha, level, level, level));
        }

        using HighlightCurveEffect effect = new(channel, highlight);
        bitmap.ApplyEffect(effect);

        Color[] result = new Color[256];
        for (int level = 0; level < 256; level++)
        {
            result[level] = bitmap.GetPixel(level, 0);
        }

        return result;
    }

    private static void VerifyDarkLevelsAndEndsUnchanged(Color[] result)
    {
        for (int level = 0; level <= HalfIntensity; level++)
        {
            result[level].R.Should().Be((byte)level, $"dark level {level} should be unchanged");
        }

        result[255].R.Should().Be(255, "full intensity should be unchanged");
    }

    private static void VerifyGrayAndOpaque(Color[] result)
    {
        for (int level = 0; level < 256; level++)
        {
            Color color = result[level];
            color.A.Should().Be(255, $"alpha at level {level}");
            color.G.Should().Be(color.R, $"green at level {level}");
            color.B.Should().Be(color.R, $"blue at level {level}");
        }
    }
}
