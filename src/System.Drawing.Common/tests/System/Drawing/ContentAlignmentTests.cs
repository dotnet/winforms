// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;

namespace System.Drawing.Tests;

public class ContentAlignmentTests
{
    // Each named alignment keeps its documented numeric value, and that value formats back to the same name.
    [Theory]
    [InlineData("TopLeft", 0x001)]
    [InlineData("TopCenter", 0x002)]
    [InlineData("TopRight", 0x004)]
    [InlineData("MiddleLeft", 0x010)]
    [InlineData("MiddleCenter", 0x020)]
    [InlineData("MiddleRight", 0x040)]
    [InlineData("BottomLeft", 0x100)]
    [InlineData("BottomCenter", 0x200)]
    [InlineData("BottomRight", 0x400)]
    public void ContentAlignment_NamedMember_HasDeclaredValue(string name, int expectedValue)
    {
        ContentAlignment value = Enum.Parse<ContentAlignment>(name);

        Assert.Equal(expectedValue, (int)value);
        Assert.Equal(name, ((ContentAlignment)expectedValue).ToString());
        Assert.True(Enum.IsDefined(value));
    }

    // The enum declares exactly nine int-based single-bit members with no aliases, and isn't a [Flags] enum,
    // so combining members doesn't produce another declared alignment.
    [Fact]
    public void ContentAlignment_Declaration_HasExactlyNineDistinctNonFlagsMembers()
    {
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(ContentAlignment)));
        Assert.Null(typeof(ContentAlignment).GetCustomAttribute<FlagsAttribute>());

        Assert.Equal(
            [
                ContentAlignment.TopLeft,
                ContentAlignment.TopCenter,
                ContentAlignment.TopRight,
                ContentAlignment.MiddleLeft,
                ContentAlignment.MiddleCenter,
                ContentAlignment.MiddleRight,
                ContentAlignment.BottomLeft,
                ContentAlignment.BottomCenter,
                ContentAlignment.BottomRight
            ],
            Enum.GetValues<ContentAlignment>());

        Assert.Equal(
            [
                "TopLeft",
                "TopCenter",
                "TopRight",
                "MiddleLeft",
                "MiddleCenter",
                "MiddleRight",
                "BottomLeft",
                "BottomCenter",
                "BottomRight"
            ],
            Enum.GetNames<ContentAlignment>());

        foreach (ContentAlignment value in Enum.GetValues<ContentAlignment>())
        {
            Assert.True(int.IsPow2((int)value), $"{value} should be a single bit.");
        }
    }

    // Zero (the default value), unused bits and combinations of declared members aren't defined alignments.
    [Theory]
    [InlineData(0x000)]
    [InlineData(0x003)]
    [InlineData(0x005)]
    [InlineData(0x008)]
    [InlineData(0x011)]
    [InlineData(0x080)]
    [InlineData(0x777)]
    [InlineData(0x800)]
    [InlineData(-1)]
    public void ContentAlignment_UndefinedValue_IsNotDefined(int value)
    {
        Assert.False(Enum.IsDefined((ContentAlignment)value));
    }
}
