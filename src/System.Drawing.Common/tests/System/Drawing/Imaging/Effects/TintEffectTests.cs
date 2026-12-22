// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Effects.Tests;

public class TintEffectTests
{
    // Pixel comparisons against recorded GDI+ output allow a small per-channel difference so they don't depend on
    // exact rounding. The expected tints move channels by tens or hundreds of levels, far beyond this tolerance.
    private const int ChannelTolerance = 2;

    // The hue and amount passed to the constructor are returned by the getters. Hues above 180 are stored as negative
    // angles internally and must round-trip, while 360 is the same angle as 0 and is reported as 0.
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(0, -100, 0)]
    [InlineData(1, 100, 1)]
    [InlineData(180, 50, 180)]
    [InlineData(181, -50, 181)]
    [InlineData(240, 100, 240)]
    [InlineData(359, -1, 359)]
    [InlineData(360, 100, 0)]
    public void Ctor_HueAmount_GettersReturnValues(int hue, int amount, int expectedHue)
    {
        using TintEffect effect = new(hue, amount);

        effect.Hue.Should().Be(expectedHue);
        effect.Amount.Should().Be(amount);
    }

    // Hues just outside 0 through 360, and the integer extremes, are rejected by the hue parameter check.
    [Theory]
    [InlineData(-1)]
    [InlineData(361)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void Ctor_HueOutOfRange_ThrowsArgumentOutOfRangeException(int hue)
    {
        Action action = () => _ = new TintEffect(hue, 0);

        action.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("hue");
    }

    // Amounts just outside -100 through 100, and the integer extremes, are rejected by GDI+ as invalid parameters.
    [Theory]
    [InlineData(-101)]
    [InlineData(101)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void Ctor_AmountOutOfRange_ThrowsArgumentException(int amount)
    {
        Action action = () => _ = new TintEffect(0, amount);

        action.Should().ThrowExactly<ArgumentException>();
    }

    public static TheoryData<Color, int, int, int> ColorCtorData => new()
    {
        { Color.Red, 100, 0, 100 },
        { Color.Yellow, -100, 60, -100 },
        { Color.Lime, 50, 120, 50 },
        { Color.Cyan, -50, 180, -50 },
        { Color.Blue, 1, 240, 1 },
        { Color.Magenta, -1, 300, -1 },
        // The 38.8 degree hue of orange is truncated, not rounded.
        { Color.Orange, 100, 38, 100 },
        // Colors without saturation other than white report hue 0 and keep the amount. White built from ARGB values
        // is not the named white color, so it is treated as a red hue rather than "no tint".
        { Color.Black, 100, 0, 100 },
        { Color.Gray, -100, 0, -100 },
        { Color.FromArgb(255, 255, 255, 255), 100, 0, 100 },
        // Empty and the named white color mean "no tint", so the amount is forced to 0.
        { Color.Empty, 100, 0, 0 },
        { Color.White, -100, 0, 0 },
    };

    // The color constructor takes its hue from the color (truncated to whole degrees) and keeps the amount, except
    // for empty and the named white color, which produce no tint.
    [Theory]
    [MemberData(nameof(ColorCtorData))]
    public void Ctor_ColorAmount_GettersReturnColorHueAndAmount(Color color, int amount, int expectedHue, int expectedAmount)
    {
        using TintEffect effect = new(color, amount);

        effect.Hue.Should().Be(expectedHue);
        effect.Amount.Should().Be(expectedAmount);
    }

    // Because empty and the named white color force the amount to 0, an otherwise invalid amount is accepted for
    // them, but is still rejected for any other color, including white built from ARGB values.
    [Theory]
    [InlineData(-101)]
    [InlineData(101)]
    public void Ctor_ColorAmountOutOfRange_ThrowsUnlessNoTintColor(int amount)
    {
        using TintEffect empty = new(Color.Empty, amount);
        using TintEffect white = new(Color.White, amount);
        empty.Amount.Should().Be(0);
        white.Amount.Should().Be(0);

        Action red = () => _ = new TintEffect(Color.Red, amount);
        Action black = () => _ = new TintEffect(Color.Black, amount);
        Action argbWhite = () => _ = new TintEffect(Color.FromArgb(255, 255, 255, 255), amount);
        red.Should().ThrowExactly<ArgumentException>();
        black.Should().ThrowExactly<ArgumentException>();
        argbWhite.Should().ThrowExactly<ArgumentException>();
    }

    private static readonly Color[] s_neutralInputs =
    [
        Color.FromArgb(255, 0, 0, 0),
        Color.FromArgb(255, 64, 64, 64),
        Color.FromArgb(255, 128, 128, 128),
        Color.FromArgb(255, 192, 192, 192),
        Color.FromArgb(255, 255, 255, 255),
        Color.FromArgb(128, 128, 128, 128),
        Color.FromArgb(0, 0, 0, 0),
    ];

    // A zero amount, either explicitly or through the white "no tint" color, leaves gray, black, white and
    // transparent pixels unchanged for any hue.
    [Theory]
    [InlineData(0)]
    [InlineData(120)]
    [InlineData(240)]
    [InlineData(360)]
    public void ApplyEffect_ZeroAmount_LeavesNeutralPixelsUnchanged(int hue)
    {
        using TintEffect zeroAmount = new(hue, 0);
        using TintEffect white = new(Color.White, 100);

        using Bitmap first = CreateBitmap(s_neutralInputs);
        using Bitmap second = CreateBitmap(s_neutralInputs);
        first.ApplyEffect(zeroAmount);
        second.ApplyEffect(white);

        VerifyPixels(first, s_neutralInputs, tolerance: 0);
        VerifyPixels(second, s_neutralInputs, tolerance: 0);
    }

    // Tinting a mid gray moves it toward the requested hue for positive amounts and toward the complementary hue for
    // negative amounts, scaled by the amount. Black and fully transparent pixels are unaffected and alpha is preserved.
    [Theory]
    [InlineData(0, 100, 227, 101, 101)]
    [InlineData(0, 50, 177, 114, 114)]
    [InlineData(0, 37, 165, 118, 118)]
    [InlineData(0, 25, 153, 121, 121)]
    [InlineData(30, 100, 183, 119, 57)]
    [InlineData(90, 100, 86, 151, 25)]
    [InlineData(0, -50, 78, 141, 141)]
    [InlineData(0, -100, 27, 154, 154)]
    [InlineData(60, 100, 137, 137, 11)]
    [InlineData(120, 100, 37, 163, 37)]
    [InlineData(180, 100, 28, 154, 154)]
    [InlineData(240, 100, 120, 118, 244)]
    [InlineData(300, 100, 218, 92, 212)]
    public void ApplyEffect_GrayInputs_TintsTowardHue(int hue, int amount, int red, int green, int blue)
    {
        Color[] inputs =
        [
            Color.FromArgb(255, 128, 128, 128),
            Color.FromArgb(128, 128, 128, 128),
            Color.FromArgb(255, 0, 0, 0),
            Color.FromArgb(0, 0, 0, 0),
        ];

        using Bitmap bitmap = CreateBitmap(inputs);
        using TintEffect effect = new(hue, amount);
        bitmap.ApplyEffect(effect);

        VerifyPixels(
            bitmap,
            [
                Color.FromArgb(255, red, green, blue),
                Color.FromArgb(128, red, green, blue),
                Color.FromArgb(255, 0, 0, 0),
                Color.FromArgb(0, 0, 0, 0),
            ],
            ChannelTolerance);
    }

    // Saturated color-wheel inputs are pulled toward the tint hue: green and yellow become reddish under a red tint,
    // red becomes green under a green tint, green becomes blue under a blue tint, and a negative red tint strips red
    // from yellow.
    [Theory]
    [InlineData(0, 100, 0, 255, 0, 255, 129, 129)]
    [InlineData(0, 100, 255, 255, 0, 255, 182, 182)]
    [InlineData(120, 100, 255, 0, 0, 0, 125, 0)]
    [InlineData(240, 100, 0, 255, 0, 167, 162, 255)]
    [InlineData(0, -100, 255, 255, 0, 74, 255, 0)]
    public void ApplyEffect_ColorWheelInputs_TintsTowardHue(
        int hue,
        int amount,
        int inputRed,
        int inputGreen,
        int inputBlue,
        int red,
        int green,
        int blue)
    {
        using Bitmap bitmap = CreateBitmap([Color.FromArgb(255, inputRed, inputGreen, inputBlue)]);
        using TintEffect effect = new(hue, amount);
        bitmap.ApplyEffect(effect);

        VerifyPixels(bitmap, [Color.FromArgb(255, red, green, blue)], ChannelTolerance);
    }

    private static readonly Color[] s_mixedInputs =
    [
        Color.FromArgb(255, 255, 0, 0),
        Color.FromArgb(255, 255, 255, 0),
        Color.FromArgb(255, 0, 255, 0),
        Color.FromArgb(255, 0, 255, 255),
        Color.FromArgb(255, 0, 0, 255),
        Color.FromArgb(255, 255, 0, 255),
        Color.FromArgb(255, 128, 128, 128),
        Color.FromArgb(128, 192, 192, 192),
        Color.FromArgb(255, 200, 100, 50),
    ];

    public static TheoryData<Color, int> EquivalentColorData => new()
    {
        { Color.Red, 0 },
        { Color.Lime, 120 },
        { Color.Blue, 240 },
        { Color.Magenta, 300 },
    };

    // A tint built from a color renders exactly like a tint built from that color's hue, and hue 360 renders exactly
    // like hue 0.
    [Theory]
    [MemberData(nameof(EquivalentColorData))]
    public void ApplyEffect_ColorCtor_MatchesHueCtor(Color color, int hue)
    {
        using TintEffect fromColor = new(color, 75);
        using TintEffect fromHue = new(hue, 75);
        using TintEffect fromWrappedHue = new(hue == 0 ? 360 : hue, 75);

        using Bitmap expected = CreateBitmap(s_mixedInputs);
        using Bitmap actual = CreateBitmap(s_mixedInputs);
        using Bitmap wrapped = CreateBitmap(s_mixedInputs);
        expected.ApplyEffect(fromHue);
        actual.ApplyEffect(fromColor);
        wrapped.ApplyEffect(fromWrappedHue);

        Color[] expectedPixels = ReadPixels(expected);
        expectedPixels.Should().NotEqual(s_mixedInputs);
        VerifyPixels(actual, expectedPixels, tolerance: 0);
        VerifyPixels(wrapped, expectedPixels, tolerance: 0);
    }

    private static Bitmap CreateBitmap(Color[] pixels)
    {
        Bitmap bitmap = new(pixels.Length, 1);
        for (int x = 0; x < pixels.Length; x++)
        {
            bitmap.SetPixel(x, 0, pixels[x]);
        }

        return bitmap;
    }

    private static Color[] ReadPixels(Bitmap bitmap)
    {
        Color[] pixels = new Color[bitmap.Width];
        for (int x = 0; x < pixels.Length; x++)
        {
            pixels[x] = Color.FromArgb(bitmap.GetPixel(x, 0).ToArgb());
        }

        return pixels;
    }

    private static void VerifyPixels(Bitmap bitmap, Color[] expected, int tolerance)
    {
        bitmap.Size.Should().Be(new Size(expected.Length, 1));

        for (int x = 0; x < expected.Length; x++)
        {
            Color actual = bitmap.GetPixel(x, 0);
            string because = $"pixel {x} should be {expected[x]} but was {actual}";
            actual.A.Should().Be(expected[x].A, because);
            ((int)actual.R).Should().BeInRange(expected[x].R - tolerance, expected[x].R + tolerance, because);
            ((int)actual.G).Should().BeInRange(expected[x].G - tolerance, expected[x].G + tolerance, because);
            ((int)actual.B).Should().BeInRange(expected[x].B - tolerance, expected[x].B + tolerance, because);
        }
    }
}
