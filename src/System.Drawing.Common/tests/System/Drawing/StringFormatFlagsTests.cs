// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Tests;

/// <summary>
///  Tests the declared flags and their storage in <see cref="StringFormat"/>.
/// </summary>
public class StringFormatFlagsTests
{
    [Fact]
    public void Declaration_HasExactlyNineInt32Flags()
    {
        // The nine named bits are the entire declaration; there are no aliases or named zero.
        Assert.True(typeof(StringFormatFlags).IsDefined(typeof(FlagsAttribute), inherit: false));
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(StringFormatFlags)));
        Assert.Equal(9, Enum.GetNames<StringFormatFlags>().Length);
    }

    [Theory]
    [InlineData("DirectionRightToLeft", 0x0001)]
    [InlineData("DirectionVertical", 0x0002)]
    [InlineData("FitBlackBox", 0x0004)]
    [InlineData("DisplayFormatControl", 0x0020)]
    [InlineData("NoFontFallback", 0x0400)]
    [InlineData("MeasureTrailingSpaces", 0x0800)]
    [InlineData("NoWrap", 0x1000)]
    [InlineData("LineLimit", 0x2000)]
    [InlineData("NoClip", 0x4000)]
    public void Declaration_NamedFlagHasExpectedValue(string name, int expected)
    {
        // Look up each published name and compare it with its published bit.
        Assert.Equal(expected, (int)Enum.Parse<StringFormatFlags>(name));
    }

    [Theory]
    [InlineData(StringFormatFlags.DirectionVertical | StringFormatFlags.NoWrap, 0x1002)]
    [InlineData(StringFormatFlags.DisplayFormatControl | StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoClip, 0x4820)]
    public void FormatFlags_SetCombinationThenZero_RoundTripsAndClears(StringFormatFlags flags, int expected)
    {
        // Assigning a combination stores every bit, and assigning zero clears the previous mask.
        using StringFormat format = new() { FormatFlags = flags };
        Assert.Equal(expected, (int)format.FormatFlags);

        format.FormatFlags = 0;
        Assert.Equal((StringFormatFlags)0, format.FormatFlags);
    }
}
