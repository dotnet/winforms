// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Effects.Tests;

public class MidtoneCurveEffectTests
{
    public static TheoryData<CurveChannel, int> ValidChannelAndMidtoneData()
    {
        TheoryData<CurveChannel, int> data = [];
        foreach (CurveChannel channel in Enum.GetValues<CurveChannel>())
        {
            foreach (int midtone in new[] { -100, -99, -1, 0, 1, 99, 100 })
            {
                data.Add(channel, midtone);
            }
        }

        return data;
    }

    // The Midtone and Channel getters must report exactly what was passed to the constructor for every channel,
    // including the accepted boundaries of the -100 through 100 range and the values adjacent to them.
    [Theory]
    [MemberData(nameof(ValidChannelAndMidtoneData))]
    public void Ctor_ValidArguments_GettersReturnConstructorValues(CurveChannel channel, int midtone)
    {
        using MidtoneCurveEffect effect = new(channel, midtone);

        effect.Midtone.Should().Be(midtone);
        effect.Channel.Should().Be(channel);
    }

    // Midtone values just outside -100 through 100, and the extreme integers, are rejected by GDI+. The adjacent
    // values for CurveChannel.All are covered by EffectsTests.MidtoneEffect_Apply_Invalid; these rows extend the
    // check to each single channel and to the extreme integers.
    [Theory]
    [InlineData(CurveChannel.All, int.MinValue)]
    [InlineData(CurveChannel.All, int.MaxValue)]
    [InlineData(CurveChannel.Red, -101)]
    [InlineData(CurveChannel.Red, 101)]
    [InlineData(CurveChannel.Green, -101)]
    [InlineData(CurveChannel.Green, 101)]
    [InlineData(CurveChannel.Blue, -101)]
    [InlineData(CurveChannel.Blue, 101)]
    public void Ctor_MidtoneOutOfRange_ThrowsArgumentException(CurveChannel channel, int midtone)
    {
        Action action = () => _ = new MidtoneCurveEffect(channel, midtone);
        action.Should().Throw<ArgumentException>();
    }

    // GDI+ does not validate the curve channel: values outside the CurveChannel enumeration are accepted, round-trip
    // through the Channel getter and adjust all color channels, exactly like CurveChannel.All.
    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    [InlineData(100)]
    public void Ctor_UndefinedChannel_RoundTripsAndAppliesToAllChannels(int channelValue)
    {
        CurveChannel channel = (CurveChannel)channelValue;
        using MidtoneCurveEffect effect = new(channel, 50);
        effect.Channel.Should().Be(channel);
        effect.Midtone.Should().Be(50);

        using MidtoneCurveEffect allChannels = new(CurveChannel.All, 50);
        Color source = Color.FromArgb(255, 128, 64, 192);

        ApplyToPixel(effect, source).Should().Be(ApplyToPixel(allChannels, source));
    }

    // A midtone of zero means "no change": every gray level of a full 0-255 ramp is preserved on every channel.
    [Theory]
    [InlineData(CurveChannel.All)]
    [InlineData(CurveChannel.Red)]
    [InlineData(CurveChannel.Green)]
    [InlineData(CurveChannel.Blue)]
    public void ApplyEffect_ZeroMidtone_LeavesRampUnchanged(CurveChannel channel)
    {
        using MidtoneCurveEffect effect = new(channel, 0);

        Color[] output = ApplyToGrayRamp(effect);

        for (int level = 0; level < 256; level++)
        {
            output[level].Should().Be(Color.FromArgb(255, level, level, level), $"gray level {level}");
        }
    }

    // Positive midtones lighten and negative midtones darken: every level of the ramp moves in the requested
    // direction (or stays put), black and white are never moved, and the middle gray lands on a known value.
    [Theory]
    [InlineData(-100, 0)]
    [InlineData(-50, 64)]
    [InlineData(-1, 126)]
    [InlineData(1, 130)]
    [InlineData(50, 181)]
    [InlineData(100, 238)]
    public void ApplyEffect_Midtone_MovesRampInRequestedDirection(int midtone, int expectedMiddleGray)
    {
        using MidtoneCurveEffect effect = new(CurveChannel.All, midtone);

        Color[] output = ApplyToGrayRamp(effect);

        output[0].Should().Be(Color.FromArgb(255, 0, 0, 0));
        output[255].Should().Be(Color.FromArgb(255, 255, 255, 255));
        output[128].Should().Be(Color.FromArgb(255, expectedMiddleGray, expectedMiddleGray, expectedMiddleGray));

        for (int level = 0; level < 256; level++)
        {
            Color color = output[level];
            color.A.Should().Be(255, $"gray level {level}");
            color.G.Should().Be(color.R, $"gray level {level}");
            color.B.Should().Be(color.R, $"gray level {level}");

            if (midtone > 0)
            {
                ((int)color.R).Should().BeGreaterThanOrEqualTo(level, $"gray level {level}");
            }
            else
            {
                ((int)color.R).Should().BeLessThanOrEqualTo(level, $"gray level {level}");
            }
        }
    }

    // A stronger adjustment moves the middle of the ramp further: the mid-gray output is strictly ordered by midtone.
    [Fact]
    public void ApplyEffect_LargerMidtone_MovesMiddleGrayFurther()
    {
        int[] midtones = [-100, -99, -50, -1, 0, 1, 50, 99, 100];
        int previous = -1;

        foreach (int midtone in midtones)
        {
            using MidtoneCurveEffect effect = new(CurveChannel.All, midtone);
            int middleGray = ApplyToGrayRamp(effect)[128].R;

            middleGray.Should().BeGreaterThan(previous, $"midtone {midtone}");
            previous = middleGray;
        }
    }

    // A single-channel effect adjusts only that channel, using the same curve as CurveChannel.All, while the other
    // color channels and a partial alpha value are left untouched.
    [Theory]
    [InlineData(CurveChannel.All, 100)]
    [InlineData(CurveChannel.Red, 100)]
    [InlineData(CurveChannel.Green, 100)]
    [InlineData(CurveChannel.Blue, 100)]
    [InlineData(CurveChannel.All, -50)]
    [InlineData(CurveChannel.Red, -50)]
    [InlineData(CurveChannel.Green, -50)]
    [InlineData(CurveChannel.Blue, -50)]
    public void ApplyEffect_Channel_AdjustsOnlySelectedChannels(CurveChannel channel, int midtone)
    {
        using MidtoneCurveEffect allChannels = new(CurveChannel.All, midtone);
        Color[] curve = ApplyToGrayRamp(allChannels);

        using MidtoneCurveEffect effect = new(channel, midtone);
        Color source = Color.FromArgb(128, 128, 64, 192);

        Color result = ApplyToPixel(effect, source);

        bool red = channel is CurveChannel.All or CurveChannel.Red;
        bool green = channel is CurveChannel.All or CurveChannel.Green;
        bool blue = channel is CurveChannel.All or CurveChannel.Blue;

        result.Should().Be(Color.FromArgb(
            source.A,
            red ? curve[source.R].R : source.R,
            green ? curve[source.G].R : source.G,
            blue ? curve[source.B].R : source.B));
    }

    private static Color[] ApplyToGrayRamp(MidtoneCurveEffect effect)
    {
        using Bitmap bitmap = new(256, 1);
        for (int level = 0; level < 256; level++)
        {
            bitmap.SetPixel(level, 0, Color.FromArgb(255, level, level, level));
        }

        bitmap.ApplyEffect(effect);

        Color[] output = new Color[256];
        for (int level = 0; level < 256; level++)
        {
            output[level] = bitmap.GetPixel(level, 0);
        }

        return output;
    }

    private static Color ApplyToPixel(MidtoneCurveEffect effect, Color color)
    {
        using Bitmap bitmap = new(1, 1);
        bitmap.SetPixel(0, 0, color);
        bitmap.ApplyEffect(effect);
        return bitmap.GetPixel(0, 0);
    }
}
