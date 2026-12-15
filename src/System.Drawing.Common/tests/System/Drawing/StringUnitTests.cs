// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Tests;

/// <summary>
///  Tests the StringUnit enumeration contract.
/// </summary>
public class StringUnitTests
{
    // Each named unit retains its independently documented numeric value.
    [Theory]
    [InlineData(StringUnit.World, 0)]
    [InlineData(StringUnit.Display, 1)]
    [InlineData(StringUnit.Pixel, 2)]
    [InlineData(StringUnit.Point, 3)]
    [InlineData(StringUnit.Inch, 4)]
    [InlineData(StringUnit.Document, 5)]
    [InlineData(StringUnit.Millimeter, 6)]
    [InlineData(StringUnit.Em, 32)]
    public void Value_HasExpectedNumber(StringUnit unit, int expected)
    {
        Assert.Equal(expected, (int)unit);
    }

    // The shared units have the same values as their GraphicsUnit counterparts.
    [Theory]
    [InlineData(StringUnit.World, GraphicsUnit.World)]
    [InlineData(StringUnit.Display, GraphicsUnit.Display)]
    [InlineData(StringUnit.Pixel, GraphicsUnit.Pixel)]
    [InlineData(StringUnit.Point, GraphicsUnit.Point)]
    [InlineData(StringUnit.Inch, GraphicsUnit.Inch)]
    [InlineData(StringUnit.Document, GraphicsUnit.Document)]
    [InlineData(StringUnit.Millimeter, GraphicsUnit.Millimeter)]
    public void Value_MatchesGraphicsUnit(StringUnit unit, GraphicsUnit graphicsUnit)
    {
        Assert.Equal((int)graphicsUnit, (int)unit);
    }

    // The complete set of names has no numeric aliases.
    [Fact]
    public void Members_HaveExpectedNamesAndDistinctValues()
    {
        string[] expectedNames =
        [
            nameof(StringUnit.World),
            nameof(StringUnit.Display),
            nameof(StringUnit.Pixel),
            nameof(StringUnit.Point),
            nameof(StringUnit.Inch),
            nameof(StringUnit.Document),
            nameof(StringUnit.Millimeter),
            nameof(StringUnit.Em)
        ];

        Assert.Equal(expectedNames, Enum.GetNames<StringUnit>());
        Assert.Equal(expectedNames.Length, Enum.GetValues<StringUnit>().Distinct().Count());
    }

    // StringUnit is int-backed, not a flags enum, and Em is not a GraphicsUnit value.
    [Fact]
    public void Type_IsNotFlagsAndEmIsDistinct()
    {
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(StringUnit)));
        Assert.False(typeof(StringUnit).IsDefined(typeof(FlagsAttribute), inherit: false));
        Assert.False(Enum.IsDefined((GraphicsUnit)StringUnit.Em));
    }
}
