// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Effects.Tests;

public class BrightnessContrastEffectTests
{
    // Gray levels covering black, white, the midpoint pair and their mirrored values (x and 255 - x are both present).
    private static readonly int[] s_rampLevels = [0, 1, 32, 64, 127, 128, 191, 223, 254, 255];
    private const int FixedBlueLevelIndex = 3;

    // Every level inside the documented ranges (brightness -255..255, contrast -100..100) is accepted, reported back
    // unchanged by the properties, and can be applied to a bitmap without altering those reported values.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(-255, 0)]
    [InlineData(255, 0)]
    [InlineData(0, -100)]
    [InlineData(0, 100)]
    [InlineData(255, 100)]
    [InlineData(-255, -100)]
    [InlineData(-255, 100)]
    [InlineData(255, -100)]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    [InlineData(64, 50)]
    public void Constructor_ValidLevels_RetainsLevels(int brightnessLevel, int contrastLevel)
    {
        using BrightnessContrastEffect effect = new(brightnessLevel, contrastLevel);

        effect.BrightnessLevel.Should().Be(brightnessLevel);
        effect.ContrastLevel.Should().Be(contrastLevel);

        using Bitmap bitmap = new(10, 10);
        bitmap.ApplyEffect(effect);

        effect.BrightnessLevel.Should().Be(brightnessLevel);
        effect.ContrastLevel.Should().Be(contrastLevel);
    }

    // A level just outside either documented range, or far outside it, is rejected by GDI+ when the effect is created,
    // even when the other level sits at its valid extreme.
    [Theory]
    [InlineData(-256, 0)]
    [InlineData(256, 0)]
    [InlineData(0, -101)]
    [InlineData(0, 101)]
    [InlineData(-256, -100)]
    [InlineData(256, 100)]
    [InlineData(-255, -101)]
    [InlineData(255, 101)]
    [InlineData(256, 101)]
    [InlineData(int.MinValue, 0)]
    [InlineData(int.MaxValue, 0)]
    [InlineData(0, int.MinValue)]
    [InlineData(0, int.MaxValue)]
    public void Constructor_OutOfRangeLevels_ThrowsArgumentException(int brightnessLevel, int contrastLevel)
    {
        Action action = () => _ = new BrightnessContrastEffect(brightnessLevel, contrastLevel);
        action.Should().ThrowExactly<ArgumentException>();
    }

    public static TheoryData<int, int, int[]> RampMapping_TestData => new()
    {
        // Zero brightness and contrast leaves every level unchanged.
        { 0, 0, [0, 1, 32, 64, 127, 128, 191, 223, 254, 255] },

        // Brightness shifts every level by the brightness amount, clamping at black and white.
        { 1, 0, [1, 2, 33, 65, 128, 129, 192, 224, 255, 255] },
        { -1, 0, [0, 0, 31, 63, 126, 127, 190, 222, 253, 254] },
        { 64, 0, [64, 65, 96, 128, 191, 192, 255, 255, 255, 255] },
        { -64, 0, [0, 0, 0, 0, 63, 64, 127, 159, 190, 191] },
        { 128, 0, [128, 129, 160, 192, 255, 255, 255, 255, 255, 255] },
        { 255, 0, [255, 255, 255, 255, 255, 255, 255, 255, 255, 255] },
        { -255, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0] },

        // Positive contrast pushes levels away from the midpoint; at 100 the ramp becomes a black/white threshold.
        { 0, 1, [0, 0, 31, 63, 127, 128, 192, 224, 255, 255] },
        { 0, 50, [0, 0, 0, 1, 127, 129, 255, 255, 255, 255] },
        { 0, 100, [0, 0, 0, 0, 0, 255, 255, 255, 255, 255] },

        // Negative contrast pulls levels toward the midpoint; at -100 every level becomes mid gray.
        { 0, -1, [1, 2, 33, 65, 127, 128, 190, 222, 253, 254] },
        { 0, -50, [64, 64, 80, 96, 127, 128, 159, 175, 191, 191] },
        { 0, -100, [128, 128, 128, 128, 128, 128, 128, 128, 128, 128] },

        // Extreme brightness dominates extreme contrast in either direction.
        { 255, 100, [255, 255, 255, 255, 255, 255, 255, 255, 255, 255] },
        { 255, -100, [255, 255, 255, 255, 255, 255, 255, 255, 255, 255] },
        { -255, 100, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0] },
        { -255, -100, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0] },

        // Brightness and contrast combine into a single mapping. These combinations produce identical results with x86
        // and x64 GDI+; others (for example 64 and 50) round differently between them.
        { 32, 50, [0, 0, 0, 49, 175, 177, 255, 255, 255, 255] },
        { -64, -50, [16, 16, 32, 48, 79, 80, 111, 127, 143, 143] },
    };

    // Applying the effect to a black-to-white gray ramp maps each level to the expected value. A second row with
    // different red, green and blue levels proves each channel goes through the same mapping independently while
    // opaque alpha is untouched.
    [Theory]
    [MemberData(nameof(RampMapping_TestData))]
    public void ApplyEffect_Ramp_MapsEachLevel(int brightnessLevel, int contrastLevel, int[] expectedLevels)
    {
        using Bitmap bitmap = new(s_rampLevels.Length, 2);
        for (int i = 0; i < s_rampLevels.Length; i++)
        {
            int level = s_rampLevels[i];
            bitmap.SetPixel(i, 0, Color.FromArgb(255, level, level, level));
            bitmap.SetPixel(i, 1, Color.FromArgb(255, level, 255 - level, s_rampLevels[FixedBlueLevelIndex]));
        }

        using BrightnessContrastEffect effect = new(brightnessLevel, contrastLevel);
        bitmap.ApplyEffect(effect);

        for (int i = 0; i < s_rampLevels.Length; i++)
        {
            int expected = expectedLevels[i];
            bitmap.GetPixel(i, 0).ToArgb().Should().Be(
                Color.FromArgb(255, expected, expected, expected).ToArgb(),
                $"gray level {s_rampLevels[i]}");

            int mirrored = expectedLevels[s_rampLevels.Length - 1 - i];
            bitmap.GetPixel(i, 1).ToArgb().Should().Be(
                Color.FromArgb(255, expected, mirrored, expectedLevels[FixedBlueLevelIndex]).ToArgb(),
                $"mixed pixel with red level {s_rampLevels[i]}");
        }
    }

    // Brightness and contrast only change color channels: the alpha of translucent and fully transparent pixels is
    // preserved, and the color channels are adjusted as straight (not premultiplied) values.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(128)]
    [InlineData(254)]
    public void ApplyEffect_TranslucentPixel_PreservesAlpha(int alpha)
    {
        (int Brightness, int Contrast, Color Expected)[] cases =
        [
            (100, 0, Color.FromArgb(alpha, 200, 250, 255)),
            (-100, 0, Color.FromArgb(alpha, 0, 50, 100)),
            (0, 100, Color.FromArgb(alpha, 0, 255, 255)),
            (0, -100, Color.FromArgb(alpha, 128, 128, 128)),
        ];

        foreach ((int brightness, int contrast, Color expected) in cases)
        {
            using Bitmap bitmap = new(1, 1);
            bitmap.SetPixel(0, 0, Color.FromArgb(alpha, 100, 150, 200));
            using BrightnessContrastEffect effect = new(brightness, contrast);

            bitmap.ApplyEffect(effect);

            bitmap.GetPixel(0, 0).ToArgb().Should().Be(
                expected.ToArgb(),
                $"brightness {brightness}, contrast {contrast}");
        }
    }
}
