// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Effects.Tests;

public class ShadowCurveEffectTests
{
    // Gray levels written to the test strip: dark tones, tones around half intensity, and light tones.
    private static readonly int[] s_levels = [0, 16, 32, 64, 96, 120, 128, 136, 160, 192, 255];

    // The constructor arguments must be reported back unchanged through the Shadow and Channel properties,
    // including the inclusive -100 and 100 limits and the smallest non-zero adjustments.
    [Theory]
    [InlineData(CurveChannel.All, -100)]
    [InlineData(CurveChannel.All, 0)]
    [InlineData(CurveChannel.All, 100)]
    [InlineData(CurveChannel.Red, -1)]
    [InlineData(CurveChannel.Green, 1)]
    [InlineData(CurveChannel.Blue, 50)]
    [InlineData(CurveChannel.Red, 100)]
    [InlineData(CurveChannel.Blue, -100)]
    public void Ctor_ChannelShadow_SetsProperties(CurveChannel channel, int shadow)
    {
        using ShadowCurveEffect effect = new(channel, shadow);

        effect.Channel.Should().Be(channel);
        effect.Shadow.Should().Be(shadow);
    }

    // Values just outside the documented -100 through 100 range, and the extreme integers, are rejected by GDI+.
    [Theory]
    [InlineData(-101)]
    [InlineData(101)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void Ctor_ShadowOutOfRange_ThrowsArgumentException(int shadow)
    {
        Action action = () => _ = new ShadowCurveEffect(CurveChannel.All, shadow);

        action.Should().ThrowExactly<ArgumentException>();
    }

    // Applying the effect to all channels moves dark gray levels: positive values lighten them, negative values
    // darken them and zero leaves them alone. Levels from 160 up never change. Around half intensity the curve
    // blends back to identity, and the strongest darkening nudges 128 and 136 slightly up. The rows cover both
    // limits, the smallest non-zero adjustments and a midpoint on each side.
    [Theory]
    [InlineData(-100, new int[] { 0, 0, 1, 6, 24, 88, 129, 139, 160, 192, 255 })]
    [InlineData(-50, new int[] { 0, 6, 12, 30, 64, 115, 128, 136, 160, 192, 255 })]
    [InlineData(-1, new int[] { 0, 16, 31, 63, 96, 120, 128, 136, 160, 192, 255 })]
    [InlineData(0, new int[] { 0, 16, 32, 64, 96, 120, 128, 136, 160, 192, 255 })]
    [InlineData(1, new int[] { 0, 16, 33, 65, 96, 120, 128, 136, 160, 192, 255 })]
    [InlineData(50, new int[] { 0, 41, 67, 96, 111, 123, 128, 136, 160, 192, 255 })]
    [InlineData(100, new int[] { 0, 91, 104, 116, 120, 125, 128, 136, 160, 192, 255 })]
    public void ApplyEffect_AllChannels_AdjustsGrayRamp(int shadow, int[] expected)
    {
        using Bitmap bitmap = CreateGrayStrip();
        using ShadowCurveEffect effect = new(CurveChannel.All, shadow);

        bitmap.ApplyEffect(effect);

        for (int i = 0; i < s_levels.Length; i++)
        {
            int value = expected[i];
            bitmap.GetPixel(i, 0).Should().Be(Color.FromArgb(255, value, value, value), $"level {s_levels[i]}");
        }
    }

    // A single-channel effect must change only the selected color component of a dark pixel, leaving the other
    // components and every component of a light pixel untouched.
    [Theory]
    [InlineData(CurveChannel.Red, 50, 96)]
    [InlineData(CurveChannel.Green, 50, 96)]
    [InlineData(CurveChannel.Blue, 50, 96)]
    [InlineData(CurveChannel.Red, -50, 30)]
    [InlineData(CurveChannel.Green, -50, 30)]
    [InlineData(CurveChannel.Blue, -50, 30)]
    public void ApplyEffect_SingleChannel_AdjustsOnlyThatChannel(CurveChannel channel, int shadow, int adjusted)
    {
        using Bitmap bitmap = new(2, 1);
        bitmap.SetPixel(0, 0, Color.FromArgb(255, 64, 64, 64));
        bitmap.SetPixel(1, 0, Color.FromArgb(255, 192, 192, 192));
        using ShadowCurveEffect effect = new(channel, shadow);

        bitmap.ApplyEffect(effect);

        bitmap.GetPixel(0, 0).Should().Be(Color.FromArgb(
            255,
            channel == CurveChannel.Red ? adjusted : 64,
            channel == CurveChannel.Green ? adjusted : 64,
            channel == CurveChannel.Blue ? adjusted : 64));
        bitmap.GetPixel(1, 0).Should().Be(Color.FromArgb(255, 192, 192, 192));
    }

    // The curve adjusts color components only; the alpha of translucent and fully transparent pixels is preserved.
    [Theory]
    [InlineData(128)]
    [InlineData(0)]
    public void ApplyEffect_TranslucentPixel_PreservesAlpha(int alpha)
    {
        using Bitmap bitmap = new(1, 1);
        bitmap.SetPixel(0, 0, Color.FromArgb(alpha, 64, 64, 64));
        using ShadowCurveEffect effect = new(CurveChannel.All, 100);

        bitmap.ApplyEffect(effect);

        bitmap.GetPixel(0, 0).Should().Be(Color.FromArgb(alpha, 116, 116, 116));
    }

    // The channel is not validated: an undefined CurveChannel value is accepted, reported back unchanged and
    // applied by GDI+ to every color component, just like CurveChannel.All.
    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void ApplyEffect_UndefinedChannel_AppliesToAllChannels(int channel)
    {
        using Bitmap bitmap = new(1, 1);
        bitmap.SetPixel(0, 0, Color.FromArgb(255, 64, 64, 64));
        using ShadowCurveEffect effect = new((CurveChannel)channel, 50);

        effect.Channel.Should().Be((CurveChannel)channel);
        bitmap.ApplyEffect(effect);

        bitmap.GetPixel(0, 0).Should().Be(Color.FromArgb(255, 96, 96, 96));
    }

    private static Bitmap CreateGrayStrip()
    {
        Bitmap bitmap = new(s_levels.Length, 1);
        for (int i = 0; i < s_levels.Length; i++)
        {
            bitmap.SetPixel(i, 0, Color.FromArgb(255, s_levels[i], s_levels[i], s_levels[i]));
        }

        return bitmap;
    }
}
