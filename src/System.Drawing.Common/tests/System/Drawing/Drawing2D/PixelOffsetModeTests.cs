// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class PixelOffsetModeTests
{
    [Fact]
    public void PixelOffsetMode_Declaration_HasExactlySixDistinctMembers()
    {
        // PixelOffsetMode is a plain int enumeration (not a set of flags) with six named members and no
        // aliases sharing a value. Enum ordering is by unsigned value, so Invalid (-1) is listed last.
        Type type = typeof(PixelOffsetMode);
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(type));
        Assert.False(type.IsDefined(typeof(FlagsAttribute), inherit: false));
        Assert.Equal(["Default", "HighSpeed", "HighQuality", "None", "Half", "Invalid"], Enum.GetNames<PixelOffsetMode>());
        Assert.Equal(
            [
                PixelOffsetMode.Default,
                PixelOffsetMode.HighSpeed,
                PixelOffsetMode.HighQuality,
                PixelOffsetMode.None,
                PixelOffsetMode.Half,
                PixelOffsetMode.Invalid
            ],
            Enum.GetValues<PixelOffsetMode>());
    }

    [Theory]
    [InlineData(PixelOffsetMode.Invalid, -1, "Invalid")]
    [InlineData(PixelOffsetMode.Default, 0, "Default")]
    [InlineData(PixelOffsetMode.HighSpeed, 1, "HighSpeed")]
    [InlineData(PixelOffsetMode.HighQuality, 2, "HighQuality")]
    [InlineData(PixelOffsetMode.None, 3, "None")]
    [InlineData(PixelOffsetMode.Half, 4, "Half")]
    public void PixelOffsetMode_Value_MatchesGdiPlusPixelOffsetMode(PixelOffsetMode mode, int expectedValue, string expectedName)
    {
        // Each member keeps the numeric value of the native GDI+ PixelOffsetMode it is passed through as,
        // and formats as its own name.
        Assert.Equal(expectedValue, (int)mode);
        Assert.Equal(expectedName, mode.ToString());
        Assert.True(Enum.IsDefined(mode));
    }

    [Theory]
    [InlineData(-2)]
    [InlineData(5)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void PixelOffsetMode_UndefinedValue_IsNotDefinedAndFormatsAsNumber(int value)
    {
        // Values outside the declared members are not defined and format as their numeric value rather
        // than as a member name (formatted the same way as the underlying int in the current culture).
        PixelOffsetMode mode = (PixelOffsetMode)value;
        Assert.False(Enum.IsDefined(mode));
        Assert.Equal(value.ToString(), mode.ToString());
    }
}
