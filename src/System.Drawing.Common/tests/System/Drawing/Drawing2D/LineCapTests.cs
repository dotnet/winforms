// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

/// <summary>
///  Tests the declared values and Pen behavior for line caps.
/// </summary>
public class LineCapTests
{
    [Fact]
    public void Names_MatchDeclaredValues()
    {
        // LineCap names are individual values, not combinable flags.
        string[] expectedNames =
        [
            nameof(LineCap.AnchorMask),
            nameof(LineCap.ArrowAnchor),
            nameof(LineCap.Custom),
            nameof(LineCap.DiamondAnchor),
            nameof(LineCap.Flat),
            nameof(LineCap.NoAnchor),
            nameof(LineCap.Round),
            nameof(LineCap.RoundAnchor),
            nameof(LineCap.Square),
            nameof(LineCap.SquareAnchor),
            nameof(LineCap.Triangle)
        ];

        Assert.Equal(expectedNames, Enum.GetNames<LineCap>().OrderBy(name => name, StringComparer.Ordinal));
        Assert.False(typeof(LineCap).IsDefined(typeof(FlagsAttribute), inherit: false));
    }

    [Theory]
    [InlineData(nameof(LineCap.Flat), 0)]
    [InlineData(nameof(LineCap.Square), 1)]
    [InlineData(nameof(LineCap.Round), 2)]
    [InlineData(nameof(LineCap.Triangle), 3)]
    [InlineData(nameof(LineCap.NoAnchor), 0x10)]
    [InlineData(nameof(LineCap.SquareAnchor), 0x11)]
    [InlineData(nameof(LineCap.RoundAnchor), 0x12)]
    [InlineData(nameof(LineCap.DiamondAnchor), 0x13)]
    [InlineData(nameof(LineCap.ArrowAnchor), 0x14)]
    [InlineData(nameof(LineCap.AnchorMask), 0xf0)]
    [InlineData(nameof(LineCap.Custom), 0xff)]
    public void Values_MatchGdiPlusConstants(string name, int expectedValue)
    {
        // Each declared cap name retains its corresponding GDI+ numeric value.
        Assert.Equal(expectedValue, (int)Enum.Parse<LineCap>(name));
    }

    [Theory]
    [InlineData(LineCap.Flat)]
    [InlineData(LineCap.Square)]
    [InlineData(LineCap.Round)]
    [InlineData(LineCap.Triangle)]
    [InlineData(LineCap.NoAnchor)]
    [InlineData(LineCap.SquareAnchor)]
    [InlineData(LineCap.RoundAnchor)]
    [InlineData(LineCap.DiamondAnchor)]
    [InlineData(LineCap.ArrowAnchor)]
    [InlineData(LineCap.AnchorMask)]
    [InlineData(LineCap.Custom)]
    public void SetLineCap_RoundTripsDefinedValues(LineCap lineCap)
    {
        // SetLineCap accepts every declared value for both line ends.
        using SolidBrush brush = new(Color.Red);
        using Pen pen = new(brush);
        LineCap initialCap = lineCap == LineCap.Flat ? LineCap.Round : LineCap.Flat;
        pen.StartCap = initialCap;
        pen.EndCap = initialCap;

        pen.SetLineCap(lineCap, lineCap, DashCap.Flat);

        Assert.Equal(lineCap, pen.StartCap);
        Assert.Equal(lineCap, pen.EndCap);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(0x15)]
    public void SetLineCap_PassesUndefinedValuesThrough(int value)
    {
        // SetLineCap passes undefined line-cap values to GDI+ instead of validating them.
        LineCap lineCap = (LineCap)value;
        using SolidBrush brush = new(Color.Red);
        using Pen pen = new(brush);
        pen.StartCap = LineCap.Square;
        pen.EndCap = LineCap.Square;

        pen.SetLineCap(lineCap, lineCap, DashCap.Flat);

        Assert.Equal(lineCap, pen.StartCap);
        Assert.Equal(lineCap, pen.EndCap);
    }
}
