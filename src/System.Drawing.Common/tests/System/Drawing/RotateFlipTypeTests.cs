// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Tests;

/// <summary>
///  Verifies the public selector values and metadata of <see cref="RotateFlipType"/>.
/// </summary>
public class RotateFlipTypeTests
{
    [Theory]
    [InlineData(nameof(RotateFlipType.RotateNoneFlipNone), 0)]
    [InlineData(nameof(RotateFlipType.Rotate90FlipNone), 1)]
    [InlineData(nameof(RotateFlipType.Rotate180FlipNone), 2)]
    [InlineData(nameof(RotateFlipType.Rotate270FlipNone), 3)]
    [InlineData(nameof(RotateFlipType.RotateNoneFlipX), 4)]
    [InlineData(nameof(RotateFlipType.Rotate90FlipX), 5)]
    [InlineData(nameof(RotateFlipType.Rotate180FlipX), 6)]
    [InlineData(nameof(RotateFlipType.Rotate270FlipX), 7)]
    [InlineData(nameof(RotateFlipType.RotateNoneFlipY), 6)]
    [InlineData(nameof(RotateFlipType.Rotate90FlipY), 7)]
    [InlineData(nameof(RotateFlipType.Rotate180FlipY), 4)]
    [InlineData(nameof(RotateFlipType.Rotate270FlipY), 5)]
    [InlineData(nameof(RotateFlipType.RotateNoneFlipXY), 2)]
    [InlineData(nameof(RotateFlipType.Rotate90FlipXY), 3)]
    [InlineData(nameof(RotateFlipType.Rotate180FlipXY), 0)]
    [InlineData(nameof(RotateFlipType.Rotate270FlipXY), 1)]
    public void RotateFlipType_NamedValue_MatchesExpectedSelector(string name, int expected)
    {
        // Check each name separately so aliases stay covered even when they share a selector.
        Assert.Equal(expected, (int)Enum.Parse<RotateFlipType>(name));
    }

    [Fact]
    public void RotateFlipType_HasExpectedDeclaration()
    {
        // The 16 names represent Int32 selectors, not a set of combinable flags.
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(RotateFlipType)));
        Assert.False(typeof(RotateFlipType).IsDefined(typeof(FlagsAttribute), inherit: false));
        Enum.GetNames<RotateFlipType>().Should().HaveCount(16);
    }
}
