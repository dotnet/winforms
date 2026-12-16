// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class InterpolationModeTests
{
    // Each public constant must keep the numeric value of its GDI+ counterpart because
    // Graphics passes the value straight through to GdipSetInterpolationMode.
    [Theory]
    [InlineData(InterpolationMode.Invalid, -1)]
    [InlineData(InterpolationMode.Default, 0)]
    [InlineData(InterpolationMode.Low, 1)]
    [InlineData(InterpolationMode.High, 2)]
    [InlineData(InterpolationMode.Bilinear, 3)]
    [InlineData(InterpolationMode.Bicubic, 4)]
    [InlineData(InterpolationMode.NearestNeighbor, 5)]
    [InlineData(InterpolationMode.HighQualityBilinear, 6)]
    [InlineData(InterpolationMode.HighQualityBicubic, 7)]
    public void InterpolationMode_NamedConstant_HasExpectedValue(InterpolationMode mode, int expected)
    {
        Assert.Equal(expected, (int)mode);
    }

    // The enum exposes exactly these names, has no aliases sharing a value, and is not a flags enum.
    [Fact]
    public void InterpolationMode_Declaration_HasExactNamesAndIsNotFlags()
    {
        Assert.Equal(
            new[]
            {
                "Invalid",
                "Default",
                "Low",
                "High",
                "Bilinear",
                "Bicubic",
                "NearestNeighbor",
                "HighQualityBilinear",
                "HighQualityBicubic"
            }.Order(),
            Enum.GetNames<InterpolationMode>().Order());

        Assert.Equal(9, Enum.GetValues<InterpolationMode>().Distinct().Count());
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(InterpolationMode)));
        Assert.False(typeof(InterpolationMode).IsDefined(typeof(FlagsAttribute), inherit: false));
    }
}
