// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Effects.Tests;

public class ContrastCurveEffectTests
{
    private static readonly int[] s_ramp = [0, 1, 16, 32, 64, 96, 127, 128, 160, 192, 224, 239, 254, 255];

    // The constructor must store the requested channel and contrast exactly, including both accepted endpoints.
    [Theory]
    [InlineData(CurveChannel.All, -100)]
    [InlineData(CurveChannel.All, 0)]
    [InlineData(CurveChannel.All, 100)]
    [InlineData(CurveChannel.Red, -1)]
    [InlineData(CurveChannel.Red, 100)]
    [InlineData(CurveChannel.Green, 1)]
    [InlineData(CurveChannel.Green, -100)]
    [InlineData(CurveChannel.Blue, 50)]
    [InlineData(CurveChannel.Blue, -50)]
    public void Ctor_Channel_Contrast_ReadsBackValues(CurveChannel channel, int contrast)
    {
        using ContrastCurveEffect effect = new(channel, contrast);

        effect.Channel.Should().Be(channel);
        effect.Contrast.Should().Be(contrast);
    }

    // Contrast values just outside [-100, 100], and the extreme integers, are rejected by native parameter
    // validation for every channel.
    [Theory]
    [InlineData(CurveChannel.All, -101)]
    [InlineData(CurveChannel.Red, 101)]
    [InlineData(CurveChannel.Green, -101)]
    [InlineData(CurveChannel.Blue, 101)]
    [InlineData(CurveChannel.All, int.MinValue)]
    [InlineData(CurveChannel.All, int.MaxValue)]
    public void Ctor_ContrastOutOfRange_ThrowsArgumentException(CurveChannel channel, int contrast)
    {
        Action action = () => _ = new ContrastCurveEffect(channel, contrast);

        action.Should().ThrowExactly<ArgumentException>();
    }

    // Applying the effect to a gray ramp maps every level through the contrast curve. Zero is the identity,
    // black and white stay fixed, positive values push levels away from the midpoint and negative values pull
    // them toward it, with larger magnitudes having a stronger effect.
    [Theory]
    [InlineData(-100, new int[] { 0, 9, 101, 111, 124, 127, 128, 128, 128, 131, 145, 154, 246, 255 })]
    [InlineData(-50, new int[] { 0, 3, 43, 71, 101, 117, 127, 128, 139, 155, 185, 212, 252, 255 })]
    [InlineData(-1, new int[] { 0, 1, 16, 33, 65, 97, 127, 128, 159, 191, 223, 239, 254, 255 })]
    [InlineData(0, new int[] { 0, 1, 16, 32, 64, 96, 127, 128, 160, 192, 224, 239, 254, 255 })]
    [InlineData(1, new int[] { 0, 1, 16, 31, 63, 95, 127, 128, 161, 193, 225, 239, 254, 255 })]
    [InlineData(50, new int[] { 0, 0, 5, 11, 27, 57, 126, 129, 199, 228, 244, 250, 255, 255 })]
    [InlineData(100, new int[] { 0, 0, 0, 0, 4, 17, 123, 132, 239, 252, 255, 255, 255, 255 })]
    public void ApplyEffect_AllChannels_MapsGrayRampThroughCurve(int contrast, int[] expected)
    {
        using Bitmap bitmap = CreateGrayRamp();
        using ContrastCurveEffect effect = new(CurveChannel.All, contrast);

        bitmap.ApplyEffect(effect);

        for (int i = 0; i < s_ramp.Length; i++)
        {
            bitmap.GetPixel(i, 0).Should().Be(
                Color.FromArgb(255, expected[i], expected[i], expected[i]),
                $"input level {s_ramp[i]} with contrast {contrast}");
        }
    }

    // A single-channel effect must apply the same curve as the all-channel effect, but only to the selected
    // channel, leaving the other two channels of every pixel untouched. The red, green and blue inputs of each
    // pixel differ, so reading the wrong source component would be detected.
    [Theory]
    [InlineData(CurveChannel.Red, -100)]
    [InlineData(CurveChannel.Red, 100)]
    [InlineData(CurveChannel.Green, -100)]
    [InlineData(CurveChannel.Green, 100)]
    [InlineData(CurveChannel.Blue, -100)]
    [InlineData(CurveChannel.Blue, 100)]
    public void ApplyEffect_SingleChannel_AdjustsOnlyThatChannel(CurveChannel channel, int contrast)
    {
        using Bitmap reference = CreateMixedRamp();
        using (ContrastCurveEffect allChannels = new(CurveChannel.All, contrast))
        {
            reference.ApplyEffect(allChannels);
        }

        using Bitmap original = CreateMixedRamp();
        using Bitmap bitmap = CreateMixedRamp();
        using ContrastCurveEffect effect = new(channel, contrast);

        bitmap.ApplyEffect(effect);

        bool anyChanged = false;
        for (int i = 0; i < s_ramp.Length; i++)
        {
            Color input = original.GetPixel(i, 0);
            Color curved = reference.GetPixel(i, 0);

            Color expected = channel switch
            {
                CurveChannel.Red => Color.FromArgb(255, curved.R, input.G, input.B),
                CurveChannel.Green => Color.FromArgb(255, input.R, curved.G, input.B),
                _ => Color.FromArgb(255, input.R, input.G, curved.B),
            };

            anyChanged |= expected != input;
            bitmap.GetPixel(i, 0).Should().Be(expected, $"input {input} on channel {channel}");
        }

        anyChanged.Should().BeTrue();
    }

    // The all-channel effect adjusts each color component independently, and leaves alpha unchanged on a
    // translucent pixel.
    [Fact]
    public void ApplyEffect_AllChannels_AdjustsComponentsIndependentlyAndPreservesAlpha()
    {
        using Bitmap bitmap = new(2, 1, PixelFormat.Format32bppArgb);
        bitmap.SetPixel(0, 0, Color.FromArgb(255, 64, 128, 192));
        bitmap.SetPixel(1, 0, Color.FromArgb(128, 64, 64, 64));
        using ContrastCurveEffect effect = new(CurveChannel.All, 100);

        bitmap.ApplyEffect(effect);

        bitmap.GetPixel(0, 0).Should().Be(Color.FromArgb(255, 4, 132, 252));
        bitmap.GetPixel(1, 0).Should().Be(Color.FromArgb(128, 4, 4, 4));
    }

    // The curve is applied the same way to bitmaps whose pixel formats have no alpha or premultiplied alpha.
    [Theory]
    [InlineData(PixelFormat.Format24bppRgb)]
    [InlineData(PixelFormat.Format32bppRgb)]
    [InlineData(PixelFormat.Format32bppPArgb)]
    public void ApplyEffect_OtherPixelFormats_AppliesCurve(PixelFormat format)
    {
        using Bitmap bitmap = new(1, 1, format);
        bitmap.SetPixel(0, 0, Color.FromArgb(255, 64, 128, 192));
        using ContrastCurveEffect effect = new(CurveChannel.All, 100);

        bitmap.ApplyEffect(effect);

        bitmap.PixelFormat.Should().Be(format);
        bitmap.GetPixel(0, 0).Should().Be(Color.FromArgb(255, 4, 132, 252));
    }

    // On a premultiplied bitmap, the curve is applied to the un-premultiplied color of a translucent pixel and alpha
    // is kept. Applying it to the stored premultiplied values would produce much darker colors. A small tolerance
    // covers premultiplication rounding.
    [Fact]
    public void ApplyEffect_PremultipliedTranslucentPixel_AppliesCurveToUnpremultipliedColor()
    {
        using Bitmap bitmap = new(1, 1, PixelFormat.Format32bppPArgb);
        bitmap.SetPixel(0, 0, Color.FromArgb(128, 64, 128, 192));
        Color input = bitmap.GetPixel(0, 0);

        using Bitmap reference = new(1, 1, PixelFormat.Format32bppArgb);
        reference.SetPixel(0, 0, Color.FromArgb(255, input.R, input.G, input.B));

        using ContrastCurveEffect effect = new(CurveChannel.All, 100);
        reference.ApplyEffect(effect);
        bitmap.ApplyEffect(effect);

        Color expected = reference.GetPixel(0, 0);
        Color actual = bitmap.GetPixel(0, 0);
        actual.A.Should().Be(128);
        ((int)actual.R).Should().BeCloseTo(expected.R, 2);
        ((int)actual.G).Should().BeCloseTo(expected.G, 2);
        ((int)actual.B).Should().BeCloseTo(expected.B, 2);
    }

    // Channel values outside the defined enumeration are not validated: they are reported back unchanged and the
    // native effect treats them like CurveChannel.All.
    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void ApplyEffect_UndefinedChannel_BehavesLikeAllChannels(int channelValue)
    {
        CurveChannel channel = (CurveChannel)channelValue;
        using Bitmap bitmap = new(1, 1, PixelFormat.Format32bppArgb);
        bitmap.SetPixel(0, 0, Color.FromArgb(255, 64, 128, 192));
        using ContrastCurveEffect effect = new(channel, 100);

        effect.Channel.Should().Be(channel);
        effect.Contrast.Should().Be(100);

        bitmap.ApplyEffect(effect);

        bitmap.GetPixel(0, 0).Should().Be(Color.FromArgb(255, 4, 132, 252));
    }

    private static Bitmap CreateGrayRamp()
    {
        Bitmap bitmap = new(s_ramp.Length, 1, PixelFormat.Format32bppArgb);
        for (int i = 0; i < s_ramp.Length; i++)
        {
            bitmap.SetPixel(i, 0, Color.FromArgb(255, s_ramp[i], s_ramp[i], s_ramp[i]));
        }

        return bitmap;
    }

    private static Bitmap CreateMixedRamp()
    {
        Bitmap bitmap = new(s_ramp.Length, 1, PixelFormat.Format32bppArgb);
        for (int i = 0; i < s_ramp.Length; i++)
        {
            bitmap.SetPixel(
                i,
                0,
                Color.FromArgb(
                    255,
                    s_ramp[i],
                    s_ramp[(i + 5) % s_ramp.Length],
                    s_ramp[(i + 9) % s_ramp.Length]));
        }

        return bitmap;
    }
}
