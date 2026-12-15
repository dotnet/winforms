// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;

namespace System.Drawing.Imaging.Tests;

public class ColorMapTypeTests
{
    // Each public ColorMapType name must keep the numeric value that matches the GDI+ ColorMapType constants.
    [Theory]
    [InlineData(ColorMapType.Default, 0)]
    [InlineData(ColorMapType.Brush, 1)]
    public void ColorMapType_NamedValue_HasExpectedNumericValue(ColorMapType value, int expected)
    {
        Assert.Equal(expected, (int)value);
        Assert.True(Enum.IsDefined(value));
    }

    // The enum declares exactly Default and Brush, in that order, with no aliases sharing a numeric value.
    [Fact]
    public void ColorMapType_DeclaresOnlyDefaultAndBrushWithoutAliases()
    {
        Assert.Equal(["Default", "Brush"], Enum.GetNames<ColorMapType>());
        Assert.Equal([0, 1], Enum.GetValuesAsUnderlyingType<ColorMapType>().Cast<int>());
        Assert.Equal(ColorMapType.Default, default);
    }

    // ColorMapType is a simple Int32 choice, not a bit field, so values are not meant to be combined.
    [Fact]
    public void ColorMapType_IsInt32AndNotFlags()
    {
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(ColorMapType)));
        Assert.Null(typeof(ColorMapType).GetCustomAttribute<FlagsAttribute>());
    }

    // Numeric values outside the declared set have no hidden aliases and are not defined names.
    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    public void ColorMapType_UndefinedValue_IsNotDefined(int value)
    {
        Assert.False(Enum.IsDefined((ColorMapType)value));
    }
}
