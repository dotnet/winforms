// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;

namespace System.Drawing.Tests;

public class StringTrimmingTests
{
    // Each published name retains its numeric identity.
    [Theory]
    [InlineData(StringTrimming.None, 0)]
    [InlineData(StringTrimming.Character, 1)]
    [InlineData(StringTrimming.Word, 2)]
    [InlineData(StringTrimming.EllipsisCharacter, 3)]
    [InlineData(StringTrimming.EllipsisWord, 4)]
    [InlineData(StringTrimming.EllipsisPath, 5)]
    public void Values_HaveExpectedNumbers(StringTrimming value, int expected)
    {
        Assert.Equal(expected, (int)value);
    }

    // The complete enum has no additional names, aliases, or flags semantics.
    [Fact]
    public void Enum_HasExpectedShape()
    {
        Assert.Equal(
            ["None", "Character", "Word", "EllipsisCharacter", "EllipsisWord", "EllipsisPath"],
            Enum.GetNames<StringTrimming>());
        Assert.Equal(6, Enum.GetValues<StringTrimming>().Distinct().Count());
        Assert.False(Attribute.IsDefined(typeof(StringTrimming), typeof(FlagsAttribute)));
    }

    // Previously uncovered named values can be assigned and read back.
    [Theory]
    [InlineData(StringTrimming.None)]
    [InlineData(StringTrimming.Character)]
    [InlineData(StringTrimming.EllipsisCharacter)]
    [InlineData(StringTrimming.EllipsisWord)]
    [InlineData(StringTrimming.EllipsisPath)]
    public void Trimming_SetNamedValue_RoundTrips(StringTrimming value)
    {
        using StringFormat format = new() { Trimming = StringTrimming.Word };
        Assert.Equal(StringTrimming.Word, format.Trimming);
        format.Trimming = value;
        Assert.Equal(value, format.Trimming);
    }

    // Out-of-range extreme values are rejected without changing the prior value.
    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void Trimming_SetExtremeValue_ThrowsAndPreservesValue(int value)
    {
        using StringFormat format = new() { Trimming = StringTrimming.Word };
        InvalidEnumArgumentException exception = Assert.Throws<InvalidEnumArgumentException>(
            () => format.Trimming = (StringTrimming)value);
        Assert.Equal("value", exception.ParamName);
        Assert.Equal(StringTrimming.Word, format.Trimming);
    }
}
