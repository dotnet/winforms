// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class WrapModeTests
{
    [Theory]
    [InlineData(WrapMode.Tile, 0)]
    [InlineData(WrapMode.TileFlipX, 1)]
    [InlineData(WrapMode.TileFlipY, 2)]
    [InlineData(WrapMode.TileFlipXY, 3)]
    [InlineData(WrapMode.Clamp, 4)]
    public void NamedValues_HaveExpectedNumbers(WrapMode mode, int expected)
    {
        // The public values preserve the native GDI+ numeric contract.
        Assert.Equal(expected, (int)mode);
    }

    [Fact]
    public void Declaration_HasFiveNonFlagsMembers()
    {
        // The modes are choices, not a flags enum.
        Assert.False(typeof(WrapMode).IsDefined(typeof(FlagsAttribute), inherit: false));
        Assert.Equal(5, Enum.GetValues<WrapMode>().Length);
    }
}
