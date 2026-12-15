// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Effects.Tests;

public class LevelsEffectTests
{
    // Every accepted combination, including the inclusive range ends and crossed shadow/highlight thresholds,
    // must be retained exactly by the getters.
    [Theory]
    [InlineData(0, -100, 100)]
    [InlineData(100, 100, 100)]
    [InlineData(0, 100, 100)]
    [InlineData(100, -100, 0)]
    [InlineData(1, 99, 99)]
    [InlineData(99, -99, 1)]
    [InlineData(50, 0, 50)]
    [InlineData(40, -7, 60)]
    public void Constructor_ValidArguments_GettersMatchArguments(int highlight, int midtone, int shadow)
    {
        using LevelsEffect effect = new(highlight, midtone, shadow);

        effect.Highlight.Should().Be(highlight);
        effect.Midtone.Should().Be(midtone);
        effect.Shadow.Should().Be(shadow);
    }

    // A single out-of-range field must be rejected even when every other field sits on its own accepted boundary.
    [Theory]
    [InlineData(-1, 100, 100)]
    [InlineData(101, -100, 0)]
    [InlineData(100, -101, 100)]
    [InlineData(0, 101, 0)]
    [InlineData(0, -100, -1)]
    [InlineData(100, 100, 101)]
    [InlineData(int.MinValue, 0, 0)]
    [InlineData(int.MaxValue, 0, 0)]
    [InlineData(100, int.MinValue, 0)]
    [InlineData(100, int.MaxValue, 0)]
    [InlineData(100, 0, int.MinValue)]
    [InlineData(100, 0, int.MaxValue)]
    public void Constructor_OneFieldOutOfRange_ThrowsArgumentException(int highlight, int midtone, int shadow)
    {
        Action action = () => _ = new LevelsEffect(highlight, midtone, shadow);
        action.Should().Throw<ArgumentException>().Which.Should().BeOfType<ArgumentException>();
    }

    // The documented "no change" values (highlight 100, midtone 0, shadow 0) must leave every channel value as is.
    [Fact]
    public void ApplyEffect_NoChangeLevels_LeavesRampUnchanged()
    {
        using Bitmap bitmap = CreateRamp();
        using LevelsEffect effect = new(highlight: 100, midtone: 0, shadow: 0);

        bitmap.ApplyEffect(effect);

        AssertEachChannel(bitmap, input => input, tolerance: 0);
    }

    // Shadow and highlight percentages define a linear stretch: channel values at or below the shadow threshold
    // become 0, values at or above the highlight threshold become 255, and values between are scaled linearly.
    // Crossed thresholds are accepted and invert the stretch. Each color channel is adjusted from its own value.
    [Theory]
    [InlineData(50, 0)]
    [InlineData(90, 0)]
    [InlineData(1, 0)]
    [InlineData(100, 50)]
    [InlineData(100, 10)]
    [InlineData(100, 99)]
    [InlineData(80, 20)]
    [InlineData(60, 40)]
    [InlineData(40, 60)]
    public void ApplyEffect_ShadowAndHighlight_StretchesRampLinearly(int highlight, int shadow)
    {
        using Bitmap bitmap = CreateRamp();
        using LevelsEffect effect = new(highlight, midtone: 0, shadow);

        bitmap.ApplyEffect(effect);

        AssertEachChannel(bitmap, input => Stretch(input, highlight, shadow), tolerance: 1);
    }

    // When shadow and highlight thresholds coincide there is no ramp left between them: 0 for both saturates
    // every value to white and 100 for both forces every value to black, including the extremes.
    [Theory]
    [InlineData(0, 255)]
    [InlineData(100, 0)]
    public void ApplyEffect_EqualExtremeThresholds_SaturatesEveryValue(int threshold, int expected)
    {
        using Bitmap bitmap = CreateRamp();
        using LevelsEffect effect = new(highlight: threshold, midtone: 0, shadow: threshold);

        bitmap.ApplyEffect(effect);

        AssertEachChannel(bitmap, input => expected, tolerance: 0);
    }

    // Equal mid-range thresholds turn the ramp into a hard step: values below the threshold become 0, values
    // above it become 255, and the value sitting exactly on the threshold is left unchanged.
    [Fact]
    public void ApplyEffect_EqualMidThresholds_ProducesHardStep()
    {
        using Bitmap bitmap = CreateRamp();
        using LevelsEffect effect = new(highlight: 50, midtone: 0, shadow: 50);

        bitmap.ApplyEffect(effect);

        for (int x = 0; x <= 255; x++)
        {
            Color pixel = bitmap.GetPixel(x, 0);
            AssertStep(pixel.R, RedInput(x));
            AssertStep(pixel.G, GreenInput(x));
            AssertStep(pixel.B, BlueInput(x));
        }

        static void AssertStep(byte actual, int input)
        {
            byte expected = input switch
            {
                < 128 => 0,
                128 => 128,
                _ => 255
            };

            actual.Should().Be(expected, $"input {input}");
        }
    }

    // Midtone adjustments keep black and white fixed, keep the ramp ordered, and lighten (positive) or darken
    // (negative) the interior more strongly as the magnitude grows. Each channel follows the same curve.
    [Fact]
    public void ApplyEffect_Midtone_LightensOrDarkensInteriorByMagnitude()
    {
        int[] midtones = [-100, -50, 0, 50, 100];
        int[][] curves = new int[midtones.Length][];

        for (int i = 0; i < midtones.Length; i++)
        {
            using Bitmap bitmap = CreateRamp();
            using LevelsEffect effect = new(highlight: 100, midtones[i], shadow: 0);
            bitmap.ApplyEffect(effect);

            curves[i] = new int[256];
            for (int x = 0; x <= 255; x++)
            {
                curves[i][RedInput(x)] = bitmap.GetPixel(x, 0).R;
            }

            int[] curve = curves[i];
            AssertEachChannel(bitmap, input => curve[input], tolerance: 0);

            curve[0].Should().Be(0, $"midtone {midtones[i]} must keep black");
            curve[255].Should().Be(255, $"midtone {midtones[i]} must keep white");
            for (int input = 1; input <= 255; input++)
            {
                curve[input].Should().BeGreaterThanOrEqualTo(curve[input - 1], $"midtone {midtones[i]} input {input}");
            }
        }

        for (int i = 1; i < midtones.Length; i++)
        {
            for (int input = 0; input <= 255; input++)
            {
                curves[i][input].Should().BeGreaterThanOrEqualTo(curves[i - 1][input], $"midtone {midtones[i]} input {input}");
            }

            curves[i][128].Should().BeGreaterThan(curves[i - 1][128], $"midtone {midtones[i]} must change the middle value");
        }
    }

    // A midtone of +50 or -50 applies a gamma curve of 0.5 or 2 respectively, so mid-grey 64 lifts to 128 and
    // mid-grey 128 drops to 64.
    [Theory]
    [InlineData(50, 0.5)]
    [InlineData(-50, 2.0)]
    public void ApplyEffect_HalfMidtone_AppliesGammaCurve(int midtone, double gamma)
    {
        using Bitmap bitmap = CreateRamp();
        using LevelsEffect effect = new(highlight: 100, midtone, shadow: 0);

        bitmap.ApplyEffect(effect);

        AssertEachChannel(bitmap, input => Gamma(input, gamma), tolerance: 1);
    }

    // Shadow, highlight and midtone combine: the shadow/highlight stretch is applied first and the midtone gamma
    // curve is then applied to the stretched value, leaving alpha untouched.
    [Fact]
    public void ApplyEffect_AllLevels_CombinesStretchAndGamma()
    {
        using Bitmap bitmap = CreateRamp(alpha: 128);
        using LevelsEffect effect = new(highlight: 60, midtone: 50, shadow: 20);

        bitmap.ApplyEffect(effect);

        AssertEachChannel(bitmap, input => Gamma(Stretch(input, 60, 20), 0.5), tolerance: 2, alpha: 128);
    }

    // Red rises, green falls and blue is a scrambled permutation, so each channel has a distinct input at every x.
    private static int RedInput(int x) => x;

    private static int GreenInput(int x) => 255 - x;

    private static int BlueInput(int x) => (x * 7 + 13) & 0xFF;

    private static Bitmap CreateRamp(int alpha = 255)
    {
        Bitmap bitmap = new(256, 1, PixelFormat.Format32bppArgb);
        for (int x = 0; x <= 255; x++)
        {
            bitmap.SetPixel(x, 0, Color.FromArgb(alpha, RedInput(x), GreenInput(x), BlueInput(x)));
        }

        return bitmap;
    }

    private static void AssertEachChannel(Bitmap bitmap, Func<int, int> expected, uint tolerance, int alpha = 255)
    {
        for (int x = 0; x <= 255; x++)
        {
            Color pixel = bitmap.GetPixel(x, 0);
            pixel.A.Should().Be((byte)alpha, $"alpha at x {x}");
            ((int)pixel.R).Should().BeCloseTo(expected(RedInput(x)), tolerance, $"red input {RedInput(x)}");
            ((int)pixel.G).Should().BeCloseTo(expected(GreenInput(x)), tolerance, $"green input {GreenInput(x)}");
            ((int)pixel.B).Should().BeCloseTo(expected(BlueInput(x)), tolerance, $"blue input {BlueInput(x)}");
        }
    }

    private static int Stretch(int value, int highlight, int shadow)
    {
        double low = shadow * 2.55;
        double high = highlight * 2.55;
        double result = (value - low) * 255 / (high - low);
        return (int)Math.Round(Math.Clamp(result, 0, 255));
    }

    private static int Gamma(int value, double gamma) =>
        (int)Math.Round(255 * Math.Pow(value / 255.0, gamma));
}
