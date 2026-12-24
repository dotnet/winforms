// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#if NET9_0_OR_GREATER

namespace System.Drawing.Imaging.Effects.Tests;

/// <summary>
///  Tests the color balance effect on in-memory bitmaps.
/// </summary>
public partial class EffectsTests
{
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(-100, 0, 0)]
    [InlineData(100, 0, 0)]
    [InlineData(0, -100, 0)]
    [InlineData(0, 100, 0)]
    [InlineData(0, 0, -100)]
    [InlineData(0, 0, 100)]
    public void ColorBalanceEffect_Apply(int cyanRed, int magentaGreen, int yellowBlue)
    {
        // The effect retains each offset and adjusts only the corresponding RGB channel in the requested direction.
        Color original = Color.FromArgb(red: 96, green: 128, blue: 160);
        Color result = ApplyBalance(original, cyanRed, magentaGreen, yellowBlue);

        Math.Sign(result.R - original.R).Should().Be(Math.Sign(cyanRed));
        Math.Sign(result.G - original.G).Should().Be(Math.Sign(magentaGreen));
        Math.Sign(result.B - original.B).Should().Be(Math.Sign(yellowBlue));
        result.A.Should().Be(original.A);
    }

    [Fact]
    public void ColorBalanceEffect_Apply_MixedOffsets()
    {
        // Swapping two positive offsets changes their own channels without changing the negatively adjusted channel.
        Color original = Color.FromArgb(red: 96, green: 128, blue: 160);
        Color moreGreen = ApplyBalance(original, cyanRed: -35, magentaGreen: 55, yellowBlue: 20);
        Color moreBlue = ApplyBalance(original, cyanRed: -35, magentaGreen: 20, yellowBlue: 55);

        moreGreen.R.Should().BeLessThan(original.R);
        moreBlue.R.Should().Be(moreGreen.R);
        moreBlue.G.Should().BeGreaterThan(original.G);
        moreGreen.G.Should().BeGreaterThan(moreBlue.G);
        moreGreen.B.Should().BeGreaterThan(original.B);
        moreBlue.B.Should().BeGreaterThan(moreGreen.B);
    }

    [Theory]
    [InlineData(-101, 0, 0)]
    [InlineData(101, 0, 0)]
    [InlineData(0, -101, 0)]
    [InlineData(0, 101, 0)]
    [InlineData(0, 0, -101)]
    [InlineData(0, 0, 101)]
    public void ColorBalanceEffect_Apply_Invalid(int cyanRed, int magentaGreen, int yellowBlue)
    {
        // Each channel rejects the first integer below and above its supported range.
        Action action = () =>
        {
            using ColorBalanceEffect effect = new(cyanRed, magentaGreen, yellowBlue);
        };

        action.Should().ThrowExactly<ArgumentException>();
    }

    private static Color ApplyBalance(Color original, int cyanRed, int magentaGreen, int yellowBlue)
    {
        using Bitmap bitmap = new(1, 1);
        bitmap.SetPixel(0, 0, original);
        using ColorBalanceEffect effect = new(cyanRed, magentaGreen, yellowBlue);

        effect.CyanRed.Should().Be(cyanRed);
        effect.MagentaGreen.Should().Be(magentaGreen);
        effect.YellowBlue.Should().Be(yellowBlue);
        bitmap.ApplyEffect(effect);

        return bitmap.GetPixel(0, 0);
    }
}

#endif
