// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Tests;

/// <summary>
///  Tests the declared color component modes without invoking native imaging APIs.
/// </summary>
public class ColorModeTests
{
    [Theory]
    [InlineData(ColorMode.Argb32Mode, "Argb32Mode", 0)]
    [InlineData(ColorMode.Argb64Mode, "Argb64Mode", 1)]
    public void DeclaredMode_HasExpectedNameAndValue(ColorMode mode, string name, int value)
    {
        // Each named mode retains its public name and assigned integer value.
        Assert.Equal(name, Enum.GetName(mode));
        Assert.Equal(value, (int)mode);
        Assert.True(Enum.IsDefined(mode));
    }

    [Fact]
    public void DeclaredModes_AreDistinctNonFlagsIntegers()
    {
        // The declaration contains exactly two distinct modes, not combinable flags.
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(ColorMode)));
        Assert.False(typeof(ColorMode).IsDefined(typeof(FlagsAttribute), inherit: false));
        Assert.Equal(
            ["Argb32Mode", "Argb64Mode"],
            Enum.GetNames<ColorMode>());
        Assert.Equal(
            [ColorMode.Argb32Mode, ColorMode.Argb64Mode],
            Enum.GetValues<ColorMode>());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void UndefinedMode_IsNotDeclared(int value)
    {
        // Adjacent out-of-range values are not named modes in this enum.
        Assert.False(Enum.IsDefined((ColorMode)value));
    }
}
