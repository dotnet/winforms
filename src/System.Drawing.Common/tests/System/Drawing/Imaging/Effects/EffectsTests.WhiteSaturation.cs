// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#if NET9_0_OR_GREATER
namespace System.Drawing.Imaging.Effects.Tests;

public partial class EffectsTests
{
    // The effect retains its settings and scales or clips only the selected channels of an opaque ramp.
    [Theory]
    [InlineData(CurveChannel.All, 1)]
    [InlineData(CurveChannel.Red, 1)]
    [InlineData(CurveChannel.Green, 1)]
    [InlineData(CurveChannel.Blue, 1)]
    [InlineData(CurveChannel.All, 128)]
    [InlineData(CurveChannel.Red, 128)]
    [InlineData(CurveChannel.Green, 128)]
    [InlineData(CurveChannel.Blue, 128)]
    [InlineData(CurveChannel.All, 255)]
    [InlineData(CurveChannel.Red, 255)]
    [InlineData(CurveChannel.Green, 255)]
    [InlineData(CurveChannel.Blue, 255)]
    public void WhiteSaturationEffect_Apply(CurveChannel channel, int whitePoint)
    {
        using Bitmap bitmap = new(byte.MaxValue + 1, 1, PixelFormat.Format32bppArgb);

        for (int x = 0; x < bitmap.Width; x++)
        {
            bitmap.SetPixel(x, 0, WhiteSaturationRampColor(x));
        }

        using WhiteSaturationCurveEffect effect = new(channel, whitePoint);
        effect.Channel.Should().Be(channel);
        effect.WhiteSaturation.Should().Be(whitePoint);

        bitmap.ApplyEffect(effect);

        for (int x = 0; x < bitmap.Width; x++)
        {
            Color original = WhiteSaturationRampColor(x);
            Color actual = bitmap.GetPixel(x, 0);

            actual.A.Should().Be(byte.MaxValue, $"alpha at pixel {x} should be unchanged");
            Color previous = bitmap.GetPixel((x + byte.MaxValue) % bitmap.Width, 0);
            VerifyWhiteSaturationComponent(original.R, actual.R, previous.R, CurveChannel.Red, channel, whitePoint);
            VerifyWhiteSaturationComponent(original.G, actual.G, previous.G, CurveChannel.Green, channel, whitePoint);
            VerifyWhiteSaturationComponent(original.B, actual.B, previous.B, CurveChannel.Blue, channel, whitePoint);
        }
    }

    // The constructor rejects white points below and above the valid interval.
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(256)]
    public void WhiteSaturationEffect_Apply_Invalid(int whitePoint)
    {
        Action action = () =>
        {
            using WhiteSaturationCurveEffect effect = new(CurveChannel.All, whitePoint);
        };

        action.Should().Throw<ArgumentException>();
    }

    // Offset the ramps so their input values differ at each pixel.
    private static Color WhiteSaturationRampColor(int x)
        => Color.FromArgb(x, (x + 64) & byte.MaxValue, (x + 128) & byte.MaxValue);

    private static void VerifyWhiteSaturationComponent(
        byte original, byte actual, byte previous, CurveChannel component, CurveChannel channel, int whitePoint)
    {
        if ((channel != CurveChannel.All && channel != component) || whitePoint == byte.MaxValue || original == 0)
        {
            actual.Should().Be(original, $"{component} input {original} should be unchanged");
            return;
        }

        actual.Should().BeGreaterThanOrEqualTo(original, $"{component} input {original} should not darken");
        actual.Should().BeGreaterThanOrEqualTo(previous, $"{component} should not decrease at input {original}");

        // GDI+ smooths the knee of the curve, so check values only away from the white point.
        if (whitePoint == 1)
        {
            if (original == 64)
            {
                actual.Should().BeGreaterThan((byte)192, $"{component} midtones should brighten more at the minimum white point");
            }
            else if (original == 224)
            {
                actual.Should().Be(byte.MaxValue, $"{component} highlights well above the white point should clip");
            }

            return;
        }

        if (original <= whitePoint / 2)
        {
            // Well below the white point, values follow the linear [0, whitePoint] to [0, 255] mapping.
            int expected = original * byte.MaxValue / whitePoint;
            ((int)actual).Should().BeInRange(
                expected - 8,
                expected + 8,
                $"{component} input {original} should scale linearly toward white point {whitePoint}");
        }
        else if (original >= whitePoint + 32)
        {
            actual.Should().Be(byte.MaxValue, $"{component} input {original} is well above white point {whitePoint}");
        }
    }
}
#endif
