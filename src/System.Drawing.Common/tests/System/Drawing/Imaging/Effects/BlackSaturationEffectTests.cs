// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Effects.Tests;

public class BlackSaturationEffectTests
{
    // GDI+ smooths the knee of the curve, so its output may differ slightly from the exact linear mapping.
    private const int RampTolerance = 3;

    public static TheoryData<CurveChannel> Channels =>
    [
        CurveChannel.All,
        CurveChannel.Red,
        CurveChannel.Green,
        CurveChannel.Blue
    ];

    // The channel and black point passed to the constructor are reported back unchanged across the whole valid
    // range, and stay readable after the effect is disposed.
    [Theory]
    [InlineData(CurveChannel.All, 0)]
    [InlineData(CurveChannel.Red, 1)]
    [InlineData(CurveChannel.Green, 127)]
    [InlineData(CurveChannel.Blue, 253)]
    [InlineData(CurveChannel.All, 254)]
    [InlineData(CurveChannel.Red, 254)]
    [InlineData(CurveChannel.Green, 0)]
    [InlineData(CurveChannel.Blue, 0)]
    public void Ctor_ValidArguments_RetainsChannelAndBlackSaturation(CurveChannel channel, int blackSaturation)
    {
        BlackSaturationCurveEffect effect = new(channel, blackSaturation);

        effect.Channel.Should().Be(channel);
        effect.BlackSaturation.Should().Be(blackSaturation);

        effect.Dispose();

        effect.Channel.Should().Be(channel);
        effect.BlackSaturation.Should().Be(blackSaturation);
    }

    // Black points outside [0, 254] are rejected by GDI+ when the effect is created, for every channel.
    [Theory]
    [InlineData(CurveChannel.All, -1)]
    [InlineData(CurveChannel.All, 255)]
    [InlineData(CurveChannel.Red, -1)]
    [InlineData(CurveChannel.Green, 255)]
    [InlineData(CurveChannel.Blue, 255)]
    [InlineData(CurveChannel.All, int.MinValue)]
    [InlineData(CurveChannel.All, int.MaxValue)]
    public void Ctor_OutOfRangeBlackSaturation_ThrowsArgumentException(CurveChannel channel, int blackSaturation)
    {
        Action action = () => _ = new BlackSaturationCurveEffect(channel, blackSaturation);
        action.Should().Throw<ArgumentException>();
    }

    // A black point of 0 maps [0, 255] onto itself, so every channel value of every pixel is left unchanged.
    [Theory]
    [MemberData(nameof(Channels))]
    public void ApplyEffect_ZeroBlackSaturation_LeavesPixelsUnchanged(CurveChannel channel)
    {
        using Bitmap bitmap = CreateChannelRamp();
        using BlackSaturationCurveEffect effect = new(channel, 0);

        bitmap.ApplyEffect(effect);

        for (int i = 0; i < 256; i++)
        {
            bitmap.GetPixel(i, 0).ToArgb().Should().Be(RampColor(i).ToArgb(), $"input value {i}");
        }
    }

    // For a black point t, the selected channels map [t, 255] linearly onto [0, 255] and values below t become
    // black, while unselected channels and alpha are left untouched.
    [Theory]
    [InlineData(CurveChannel.All, 1)]
    [InlineData(CurveChannel.All, 15)]
    [InlineData(CurveChannel.All, 100)]
    [InlineData(CurveChannel.All, 128)]
    [InlineData(CurveChannel.Red, 15)]
    [InlineData(CurveChannel.Red, 100)]
    [InlineData(CurveChannel.Green, 15)]
    [InlineData(CurveChannel.Green, 100)]
    [InlineData(CurveChannel.Blue, 15)]
    [InlineData(CurveChannel.Blue, 100)]
    public void ApplyEffect_BlackSaturation_MapsSelectedChannelsToRamp(CurveChannel channel, int blackSaturation)
    {
        using Bitmap bitmap = CreateChannelRamp();
        using BlackSaturationCurveEffect effect = new(channel, blackSaturation);

        bitmap.ApplyEffect(effect);

        VerifyChannels(bitmap, channel, (input, output) => VerifyLinearRamp(input, output, blackSaturation));

        // The tolerance alone would accept an unchanged channel at small black points, so require every selected
        // channel to change somewhere along the ramp.
        bool[] changed = new bool[3];
        for (int i = 0; i < 256; i++)
        {
            Color input = RampColor(i);
            Color output = bitmap.GetPixel(i, 0);
            changed[0] |= input.R != output.R;
            changed[1] |= input.G != output.G;
            changed[2] |= input.B != output.B;
        }

        CurveChannel[] components = [CurveChannel.Red, CurveChannel.Green, CurveChannel.Blue];
        for (int c = 0; c < 3; c++)
        {
            if (channel == CurveChannel.All || channel == components[c])
            {
                changed[c].Should().BeTrue($"{components[c]} is selected and the black point is not zero");
            }
        }
    }

    // At the top of the range GDI+ limits the steepness of the curve, so it does not exactly follow the linear
    // mapping. Everything except the brightest values must still be crushed to black, white must stay white, and
    // a black point of 253 must not produce a darker result than 254.
    [Theory]
    [MemberData(nameof(Channels))]
    public void ApplyEffect_HighBlackSaturation_CrushesAllButBrightestValues(CurveChannel channel)
    {
        using Bitmap at253 = CreateChannelRamp();
        using Bitmap at254 = CreateChannelRamp();
        using BlackSaturationCurveEffect effect253 = new(channel, 253);
        using BlackSaturationCurveEffect effect254 = new(channel, 254);

        at253.ApplyEffect(effect253);
        at254.ApplyEffect(effect254);

        foreach (Bitmap bitmap in new[] { at253, at254 })
        {
            VerifyChannels(bitmap, channel, (input, output) =>
            {
                if (input <= 200)
                {
                    output.Should().Be(0, $"input value {input} is far below the black point");
                }
                else if (input == 255)
                {
                    output.Should().Be(255);
                }
                else
                {
                    output.Should().BeLessThan(input, $"input value {input} must be darkened");
                    if (input >= 250)
                    {
                        output.Should().BePositive($"input value {input} must keep some highlight detail");
                    }
                }
            });
        }

        for (int i = 0; i < 256; i++)
        {
            Color color253 = at253.GetPixel(i, 0);
            Color color254 = at254.GetPixel(i, 0);
            ((int)color253.R).Should().BeGreaterThanOrEqualTo(color254.R, $"input value {i}");
            ((int)color253.G).Should().BeGreaterThanOrEqualTo(color254.G, $"input value {i}");
            ((int)color253.B).Should().BeGreaterThanOrEqualTo(color254.B, $"input value {i}");
        }
    }

    // The ramp is applied to the color channels of semi-transparent pixels without premultiplying them by alpha,
    // and the alpha value and unselected channels are preserved.
    [Theory]
    [MemberData(nameof(Channels))]
    public void ApplyEffect_SemiTransparentPixel_PreservesAlphaAndMapsColors(CurveChannel channel)
    {
        using Bitmap bitmap = new(1, 1, PixelFormat.Format32bppArgb);
        bitmap.SetPixel(0, 0, Color.FromArgb(128, 10, 100, 200));
        using BlackSaturationCurveEffect effect = new(channel, 50);

        bitmap.ApplyEffect(effect);

        Color result = bitmap.GetPixel(0, 0);
        result.A.Should().Be(128);
        VerifyComponent(CurveChannel.Red, 10, result.R);
        VerifyComponent(CurveChannel.Green, 100, result.G);
        VerifyComponent(CurveChannel.Blue, 200, result.B);

        void VerifyComponent(CurveChannel component, int input, int output)
        {
            if (channel == CurveChannel.All || channel == component)
            {
                VerifyLinearRamp(input, output, 50);
            }
            else
            {
                output.Should().Be(input, $"{component} is not selected");
            }
        }
    }

    // The ramp is applied consistently to bitmaps with and without an alpha channel, including premultiplied
    // alpha.
    [Theory]
    [InlineData(PixelFormat.Format24bppRgb)]
    [InlineData(PixelFormat.Format32bppRgb)]
    [InlineData(PixelFormat.Format32bppPArgb)]
    public void ApplyEffect_OpaquePixelFormats_MapsGrayRamp(PixelFormat format)
    {
        using Bitmap bitmap = new(256, 1, format);
        for (int i = 0; i < 256; i++)
        {
            bitmap.SetPixel(i, 0, Color.FromArgb(i, i, i));
        }

        using BlackSaturationCurveEffect effect = new(CurveChannel.All, 100);

        bitmap.ApplyEffect(effect);

        for (int i = 0; i < 256; i++)
        {
            Color color = bitmap.GetPixel(i, 0);
            color.A.Should().Be(255);
            VerifyLinearRamp(i, color.R, 100);
            ((int)color.G).Should().Be(color.R, $"input value {i}");
            ((int)color.B).Should().Be(color.R, $"input value {i}");
        }
    }

    // Each pixel x holds a distinct value in every channel (red = x, green = x + 85, blue = x + 170, wrapping),
    // so each channel covers the full [0, 255] range and the channels can be told apart.
    private static Bitmap CreateChannelRamp()
    {
        Bitmap bitmap = new(256, 1, PixelFormat.Format32bppArgb);
        for (int i = 0; i < 256; i++)
        {
            bitmap.SetPixel(i, 0, RampColor(i));
        }

        return bitmap;
    }

    private static Color RampColor(int x) => Color.FromArgb(255, x, (x + 85) % 256, (x + 170) % 256);

    // Verifies that the selected channels satisfy the given mapping check, that the curve is monotonic, and that
    // unselected channels and alpha are unchanged.
    private static void VerifyChannels(Bitmap bitmap, CurveChannel channel, Action<int, int> verifyMapped)
    {
        int[][] outputs = [new int[256], new int[256], new int[256]];

        for (int x = 0; x < 256; x++)
        {
            Color input = RampColor(x);
            Color output = bitmap.GetPixel(x, 0);
            output.A.Should().Be(255);

            int[] inputValues = [input.R, input.G, input.B];
            int[] outputValues = [output.R, output.G, output.B];
            CurveChannel[] channels = [CurveChannel.Red, CurveChannel.Green, CurveChannel.Blue];

            for (int c = 0; c < 3; c++)
            {
                outputs[c][inputValues[c]] = outputValues[c];
                if (channel == CurveChannel.All || channel == channels[c])
                {
                    verifyMapped(inputValues[c], outputValues[c]);
                }
                else
                {
                    outputValues[c].Should().Be(inputValues[c], $"{channels[c]} is not selected (pixel {x})");
                }
            }
        }

        foreach (int[] curve in outputs)
        {
            for (int i = 1; i < 256; i++)
            {
                curve[i].Should().BeGreaterThanOrEqualTo(curve[i - 1], $"the curve must not decrease at {i}");
            }
        }
    }

    private static void VerifyLinearRamp(int input, int output, int blackSaturation)
    {
        int expected = input <= blackSaturation
            ? 0
            : (int)Math.Round((input - blackSaturation) * 255.0 / (255 - blackSaturation));

        output.Should().BeInRange(
            expected - RampTolerance,
            expected + RampTolerance,
            $"input value {input} with black point {blackSaturation}");

        if (input <= blackSaturation / 2 || input == 0)
        {
            output.Should().Be(0, $"input value {input} is well below black point {blackSaturation}");
        }

        if (input == 255)
        {
            output.Should().Be(255);
        }
    }
}
