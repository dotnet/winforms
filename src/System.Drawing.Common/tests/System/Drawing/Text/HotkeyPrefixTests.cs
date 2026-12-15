// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;

namespace System.Drawing.Text.Tests;

/// <summary>
///  Tests the public HotkeyPrefix enum contract and its use by StringFormat.
/// </summary>
public class HotkeyPrefixTests
{
    // Keep the published numeric value of each named member stable.
    [Theory]
    [InlineData(HotkeyPrefix.None, 0)]
    [InlineData(HotkeyPrefix.Show, 1)]
    [InlineData(HotkeyPrefix.Hide, 2)]
    public void HotkeyPrefix_NamedValue_MatchesPublishedValue(HotkeyPrefix prefix, int expected)
    {
        Assert.Equal(expected, (int)prefix);
    }

    // The enum has exactly three names, with no aliases or flags semantics.
    [Fact]
    public void HotkeyPrefix_EnumShape_MatchesPublicContract()
    {
        Type enumType = typeof(HotkeyPrefix);
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(enumType));
        Assert.False(enumType.IsDefined(typeof(FlagsAttribute), inherit: false));
        Assert.Equal<string>(["None", "Show", "Hide"], Enum.GetNames<HotkeyPrefix>());
    }

    // Undefined values report the setter parameter and leave an existing non-default setting intact.
    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void StringFormat_HotkeyPrefixSetInvalid_ThrowsAndPreservesValue(int value)
    {
        using StringFormat format = new() { HotkeyPrefix = HotkeyPrefix.Show };

        Assert.Throws<InvalidEnumArgumentException>(
            nameof(value),
            () => format.HotkeyPrefix = (HotkeyPrefix)value);
        Assert.Equal(HotkeyPrefix.Show, format.HotkeyPrefix);
    }
}
