// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Effects.Tests;

/// <summary>
///  Tests the values and native consumer contract of curve channels.
/// </summary>
public class CurveChannelTests
{
    // Each named channel must retain its native numeric value and survive the shared curve-effect constructor.
    [Theory]
    [InlineData(CurveChannel.All, 0)]
    [InlineData(CurveChannel.Red, 1)]
    [InlineData(CurveChannel.Green, 2)]
    [InlineData(CurveChannel.Blue, 3)]
    public void CurveChannel_ValidValue_IsAccepted(CurveChannel channel, int expectedValue)
    {
        ((int)channel).Should().Be(expectedValue);

        using ContrastCurveEffect effect = new(channel, 25);
        effect.Channel.Should().Be(channel);
    }

    // Native setup and application accept undefined channels, without defining their rendering semantics.
    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    [InlineData(int.MaxValue)]
    public void CurveChannel_UndefinedValue_IsAccepted(int value)
    {
        CurveChannel channel = (CurveChannel)value;
        using ContrastCurveEffect effect = new(channel, 25);
        effect.Channel.Should().Be(channel);
        using Bitmap bitmap = new(1, 1);
        bitmap.ApplyEffect(effect);
    }
}
