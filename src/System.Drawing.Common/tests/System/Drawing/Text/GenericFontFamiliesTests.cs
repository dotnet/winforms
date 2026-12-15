// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Text.Tests;

/// <summary>
///  Tests the managed GenericFontFamilies enum contract.
/// </summary>
public class GenericFontFamiliesTests
{
    // Each named family retains its public numeric value.
    [Theory]
    [InlineData(GenericFontFamilies.Serif, 0)]
    [InlineData(GenericFontFamilies.SansSerif, 1)]
    [InlineData(GenericFontFamilies.Monospace, 2)]
    public void Values_HaveExpectedNumbers(GenericFontFamilies value, int expected)
    {
        Assert.Equal(expected, (int)value);
    }

    // The enum has exactly these names, no aliases, and is not a flags enum.
    [Fact]
    public void Declaration_HasExpectedShape()
    {
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(GenericFontFamilies)));
        Assert.False(Attribute.IsDefined(typeof(GenericFontFamilies), typeof(FlagsAttribute)));
        string[] names = Enum.GetNames<GenericFontFamilies>();
        Array.Sort(names, StringComparer.Ordinal);
        Assert.Equal(["Monospace", "SansSerif", "Serif"], names);
        Assert.Equal(3, Enum.GetValues<GenericFontFamilies>().Distinct().Count());
    }
}
