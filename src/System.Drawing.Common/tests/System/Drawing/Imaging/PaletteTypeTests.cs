// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#if NET9_0_OR_GREATER
namespace System.Drawing.Imaging.Tests;

/// <summary>
///  Tests the managed palette type enumeration.
/// </summary>
public class PaletteTypeTests
{
    // Scenario: Each public palette type retains its published native numeric value and name.
    [Theory]
    [InlineData(PaletteType.Custom, 0, "Custom")]
    [InlineData(PaletteType.FixedBlackAndWhite, 2, "FixedBlackAndWhite")]
    [InlineData(PaletteType.FixedHalftone8, 3, "FixedHalftone8")]
    [InlineData(PaletteType.FixedHalftone27, 4, "FixedHalftone27")]
    [InlineData(PaletteType.FixedHalftone64, 5, "FixedHalftone64")]
    [InlineData(PaletteType.FixedHalftone125, 6, "FixedHalftone125")]
    [InlineData(PaletteType.FixedHalftone216, 7, "FixedHalftone216")]
    [InlineData(PaletteType.FixedHalftone252, 8, "FixedHalftone252")]
    [InlineData(PaletteType.FixedHalftone256, 9, "FixedHalftone256")]
    public void Values_HaveExpectedNumbersAndNames(PaletteType value, int expectedNumber, string expectedName)
    {
        ((int)value).Should().Be(expectedNumber);
        Enum.GetName(value).Should().Be(expectedName);
    }

    // Scenario: The enumeration is not a flags bitmask and has no additional names or aliases.
    [Fact]
    public void Declaration_HasExpectedNamesAndIsNotFlags()
    {
        typeof(PaletteType).IsDefined(typeof(FlagsAttribute), inherit: false).Should().BeFalse();
        string[] names =
        [
            "Custom", "FixedBlackAndWhite", "FixedHalftone8", "FixedHalftone27", "FixedHalftone64",
            "FixedHalftone125", "FixedHalftone216", "FixedHalftone252", "FixedHalftone256"
        ];
        Enum.GetNames<PaletteType>().Should().BeEquivalentTo(names);
    }

    // Scenario: Native Optimal is not a managed palette type; optimal palettes use a separate API.
    [Fact]
    public void NativeOptimal_IsNotDefined()
    {
        Enum.IsDefined((PaletteType)1).Should().BeFalse();
    }
}
#endif
