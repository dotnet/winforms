// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Tests;

/// <summary>
///  Tests the color channel declaration and its use by image attributes.
/// </summary>
public class ImageAttributesOutputChannelTests
{
    [Theory]
    [InlineData(ColorChannelFlag.ColorChannelC, 0)]
    [InlineData(ColorChannelFlag.ColorChannelM, 1)]
    [InlineData(ColorChannelFlag.ColorChannelY, 2)]
    [InlineData(ColorChannelFlag.ColorChannelK, 3)]
    [InlineData(ColorChannelFlag.ColorChannelLast, 4)]
    public void ColorChannelFlag_DeclaredValue(ColorChannelFlag channel, int expected)
    {
        // Each declared channel retains its public numeric value.
        Assert.Equal(expected, (int)channel);
    }

    [Fact]
    public void ColorChannelFlag_NamesAndAttributes()
    {
        // The channel values have no aliases and are not independent flags.
        Assert.Equal(
            ["ColorChannelC", "ColorChannelM", "ColorChannelY", "ColorChannelK", "ColorChannelLast"],
            Enum.GetNames<ColorChannelFlag>());
        Assert.False(Attribute.IsDefined(typeof(ColorChannelFlag), typeof(FlagsAttribute)));
    }

    [Theory]
    [InlineData(ColorChannelFlag.ColorChannelC, false)]
    [InlineData(ColorChannelFlag.ColorChannelM, false)]
    [InlineData(ColorChannelFlag.ColorChannelY, false)]
    [InlineData(ColorChannelFlag.ColorChannelK, false)]
    [InlineData(ColorChannelFlag.ColorChannelC, true)]
    [InlineData(ColorChannelFlag.ColorChannelM, true)]
    [InlineData(ColorChannelFlag.ColorChannelY, true)]
    [InlineData(ColorChannelFlag.ColorChannelK, true)]
    public void OutputChannel_ClearAndReapply(ColorChannelFlag channel, bool explicitType)
    {
        // Clearing each selected channel restores the unadjusted image and permits reapplying it.
        using ImageAttributes attributes = new();
        int baseline = RenderPixel(attributes);
        SetChannel(attributes, channel, explicitType);
        int adjusted = RenderPixel(attributes);
        Assert.NotEqual(baseline, adjusted);

        ClearChannel(attributes, explicitType);
        Assert.Equal(baseline, RenderPixel(attributes));
        ClearChannel(attributes, explicitType);
        Assert.Equal(baseline, RenderPixel(attributes));
        SetChannel(attributes, channel, explicitType);
        Assert.Equal(adjusted, RenderPixel(attributes));
    }

    [Theory]
    [InlineData(int.MinValue, false)]
    [InlineData(-1, false)]
    [InlineData(4, false)]
    [InlineData(5, false)]
    [InlineData(int.MaxValue, false)]
    [InlineData(int.MinValue, true)]
    [InlineData(-1, true)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    [InlineData(int.MaxValue, true)]
    public void SetOutputChannel_RejectedValuePreservesChannel(int invalidValue, bool explicitType)
    {
        // Rejecting an undefined value or the Last sentinel preserves the previously selected channel.
        using ImageAttributes attributes = new();
        using ImageAttributes cyanAttributes = new();
        int baseline = RenderPixel(attributes);
        attributes.SetOutputChannel(ColorChannelFlag.ColorChannelK);
        cyanAttributes.SetOutputChannel(ColorChannelFlag.ColorChannelC);
        int adjusted = RenderPixel(attributes);
        Assert.NotEqual(baseline, adjusted);
        Assert.NotEqual(RenderPixel(cyanAttributes), adjusted);

        Assert.Throws<ArgumentException>(() => SetChannel(attributes, (ColorChannelFlag)invalidValue, explicitType));
        Assert.Equal(adjusted, RenderPixel(attributes));
    }

    private static void SetChannel(ImageAttributes attributes, ColorChannelFlag channel, bool explicitType)
    {
        if (explicitType)
        {
            attributes.SetOutputChannel(channel, ColorAdjustType.Default);
        }
        else
        {
            attributes.SetOutputChannel(channel);
        }
    }

    private static void ClearChannel(ImageAttributes attributes, bool explicitType)
    {
        if (explicitType)
        {
            attributes.ClearOutputChannel(ColorAdjustType.Default);
        }
        else
        {
            attributes.ClearOutputChannel();
        }
    }

    private static int RenderPixel(ImageAttributes attributes)
    {
        using Bitmap source = new(1, 1);
        using Bitmap destination = new(1, 1);
        source.SetPixel(0, 0, Color.FromArgb(255, 100, 100, 100));
        using Graphics graphics = Graphics.FromImage(destination);
        graphics.DrawImage(source, new Rectangle(0, 0, 1, 1), 0, 0, 1, 1, GraphicsUnit.Pixel, attributes);
        return destination.GetPixel(0, 0).ToArgb();
    }
}
