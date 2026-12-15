// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class CoordinateSpaceTests
{
    // The enum is a plain int-backed enum, not a flags enum, and declares exactly World, Page and Device, in
    // ascending value order, with no extra names or aliases.
    [Fact]
    public void CoordinateSpace_Declaration_HasExactlyWorldPageAndDevice()
    {
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(CoordinateSpace)));
        Assert.False(typeof(CoordinateSpace).IsDefined(typeof(FlagsAttribute), inherit: false));
        Assert.Equal(["World", "Page", "Device"], Enum.GetNames<CoordinateSpace>());
        Assert.Equal([CoordinateSpace.World, CoordinateSpace.Page, CoordinateSpace.Device], Enum.GetValues<CoordinateSpace>());
    }

    // Each named value keeps the numeric value of the matching GDI+ coordinate space, which is passed straight to
    // GDI+ when transforming points, and has the expected name.
    [Theory]
    [InlineData(CoordinateSpace.World, 0, "World")]
    [InlineData(CoordinateSpace.Page, 1, "Page")]
    [InlineData(CoordinateSpace.Device, 2, "Device")]
    public void CoordinateSpace_Value_MatchesGdiPlusCoordinateSpace(CoordinateSpace value, int expectedValue, string expectedName)
    {
        Assert.Equal(expectedValue, (int)value);
        Assert.Equal(expectedName, value.ToString());
        Assert.True(Enum.IsDefined(value));
    }
}
