// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class HatchBrushTests
{
    // Each distinct style has a stable value and can be consumed by either constructor.
    [Theory]
    [InlineData(HatchStyle.Horizontal, 0)]
    [InlineData(HatchStyle.Vertical, 1)]
    [InlineData(HatchStyle.ForwardDiagonal, 2)]
    [InlineData(HatchStyle.BackwardDiagonal, 3)]
    [InlineData(HatchStyle.Cross, 4)]
    [InlineData(HatchStyle.DiagonalCross, 5)]
    [InlineData(HatchStyle.Percent05, 6)]
    [InlineData(HatchStyle.Percent10, 7)]
    [InlineData(HatchStyle.Percent20, 8)]
    [InlineData(HatchStyle.Percent25, 9)]
    [InlineData(HatchStyle.Percent30, 10)]
    [InlineData(HatchStyle.Percent40, 11)]
    [InlineData(HatchStyle.Percent50, 12)]
    [InlineData(HatchStyle.Percent60, 13)]
    [InlineData(HatchStyle.Percent70, 14)]
    [InlineData(HatchStyle.Percent75, 15)]
    [InlineData(HatchStyle.Percent80, 16)]
    [InlineData(HatchStyle.Percent90, 17)]
    [InlineData(HatchStyle.LightDownwardDiagonal, 18)]
    [InlineData(HatchStyle.LightUpwardDiagonal, 19)]
    [InlineData(HatchStyle.DarkDownwardDiagonal, 20)]
    [InlineData(HatchStyle.DarkUpwardDiagonal, 21)]
    [InlineData(HatchStyle.WideDownwardDiagonal, 22)]
    [InlineData(HatchStyle.WideUpwardDiagonal, 23)]
    [InlineData(HatchStyle.LightVertical, 24)]
    [InlineData(HatchStyle.LightHorizontal, 25)]
    [InlineData(HatchStyle.NarrowVertical, 26)]
    [InlineData(HatchStyle.NarrowHorizontal, 27)]
    [InlineData(HatchStyle.DarkVertical, 28)]
    [InlineData(HatchStyle.DarkHorizontal, 29)]
    [InlineData(HatchStyle.DashedDownwardDiagonal, 30)]
    [InlineData(HatchStyle.DashedUpwardDiagonal, 31)]
    [InlineData(HatchStyle.DashedHorizontal, 32)]
    [InlineData(HatchStyle.DashedVertical, 33)]
    [InlineData(HatchStyle.SmallConfetti, 34)]
    [InlineData(HatchStyle.LargeConfetti, 35)]
    [InlineData(HatchStyle.ZigZag, 36)]
    [InlineData(HatchStyle.Wave, 37)]
    [InlineData(HatchStyle.DiagonalBrick, 38)]
    [InlineData(HatchStyle.HorizontalBrick, 39)]
    [InlineData(HatchStyle.Weave, 40)]
    [InlineData(HatchStyle.Plaid, 41)]
    [InlineData(HatchStyle.Divot, 42)]
    [InlineData(HatchStyle.DottedGrid, 43)]
    [InlineData(HatchStyle.DottedDiamond, 44)]
    [InlineData(HatchStyle.Shingle, 45)]
    [InlineData(HatchStyle.Trellis, 46)]
    [InlineData(HatchStyle.Sphere, 47)]
    [InlineData(HatchStyle.SmallGrid, 48)]
    [InlineData(HatchStyle.SmallCheckerBoard, 49)]
    [InlineData(HatchStyle.LargeCheckerBoard, 50)]
    [InlineData(HatchStyle.OutlinedDiamond, 51)]
    [InlineData(HatchStyle.SolidDiamond, 52)]
    public void Ctor_DefinedHatchStyle_RoundTrips(HatchStyle hatchStyle, int expectedValue)
    {
        Assert.Equal(expectedValue, (int)hatchStyle);

        using HatchBrush defaultBackground = new(hatchStyle, Color.Red);
        using HatchBrush explicitBackground = new(hatchStyle, Color.Red, Color.Blue);

        Assert.Equal(hatchStyle, defaultBackground.HatchStyle);
        Assert.Equal(hatchStyle, explicitBackground.HatchStyle);
    }

    // The aliases retain their declared values, including Max which is not the largest style.
    [Fact]
    public void HatchStyle_Aliases_HaveDeclaredValues()
    {
        Assert.Equal(4, (int)HatchStyle.LargeGrid);
        Assert.Equal(0, (int)HatchStyle.Min);
        Assert.Equal(4, (int)HatchStyle.Max);
    }

    // HatchStyle is a selection of patterns, not a set of combinable flags.
    [Fact]
    public void HatchStyle_IsNotFlags()
    {
        Assert.False(Attribute.IsDefined(typeof(HatchStyle), typeof(FlagsAttribute)));
    }

    public static IEnumerable<TheoryDataRow<HatchStyle, Color>> Ctor_HatchStyle_ForeColor_TestData()
    {
        yield return new(HatchStyle.Horizontal, default);
        yield return new(HatchStyle.SolidDiamond, Color.PapayaWhip);
    }

    [Theory]
    [MemberData(nameof(Ctor_HatchStyle_ForeColor_TestData))]
    public void Ctor_HatchStyle_ForeColor(HatchStyle hatchStyle, Color foreColor)
    {
        using HatchBrush brush = new(hatchStyle, foreColor);
        Assert.Equal(hatchStyle, brush.HatchStyle);

        Assert.NotEqual(foreColor, brush.ForegroundColor);
        Assert.Equal(foreColor.ToArgb(), brush.ForegroundColor.ToArgb());

        Assert.Equal(Color.FromArgb(255, 0, 0, 0), brush.BackgroundColor);
    }

    public static IEnumerable<TheoryDataRow<HatchStyle, Color, Color>> Ctor_HatchStyle_ForeColor_BackColor_TestData()
    {
        yield return new(HatchStyle.Horizontal, default, default);
        yield return new(HatchStyle.SolidDiamond, Color.PapayaWhip, Color.Plum);
    }

    [Theory]
    [MemberData(nameof(Ctor_HatchStyle_ForeColor_BackColor_TestData))]
    public void Ctor_HatchStyle_ForeColor_BackColor(HatchStyle hatchStyle, Color foreColor, Color backColor)
    {
        using HatchBrush brush = new(hatchStyle, foreColor, backColor);
        Assert.Equal(hatchStyle, brush.HatchStyle);

        Assert.NotEqual(foreColor, brush.ForegroundColor);
        Assert.Equal(foreColor.ToArgb(), brush.ForegroundColor.ToArgb());

        Assert.NotEqual(backColor, brush.BackgroundColor);
        Assert.Equal(backColor.ToArgb(), brush.BackgroundColor.ToArgb());
    }

    [Theory]
    [InlineData(HatchStyle.Horizontal - 1)]
    [InlineData(HatchStyle.SolidDiamond + 1)]
    public void Ctor_InvalidHatchStyle_ThrowsArgumentException(HatchStyle hatchStyle)
    {
        AssertExtensions.Throws<ArgumentException>("hatchstyle", null, () => new HatchBrush(hatchStyle, Color.Empty));
        AssertExtensions.Throws<ArgumentException>("hatchstyle", null, () => new HatchBrush(hatchStyle, Color.Empty, Color.Empty));
    }

    [Fact]
    public void Clone_Brush_ReturnsClone()
    {
        using HatchBrush brush = new(HatchStyle.DarkDownwardDiagonal, Color.Magenta, Color.Peru);
        HatchBrush clone = Assert.IsType<HatchBrush>(brush.Clone());

        Assert.NotSame(clone, brush);
        Assert.Equal(brush.HatchStyle, clone.HatchStyle);
        Assert.Equal(brush.ForegroundColor, clone.ForegroundColor);
        Assert.Equal(brush.BackgroundColor, clone.BackgroundColor);
    }

    [Fact]
    public void Clone_ImmutableColor_ReturnsMutableClone()
    {
        SolidBrush brush = Assert.IsType<SolidBrush>(Brushes.Bisque);
        SolidBrush clone = Assert.IsType<SolidBrush>(brush.Clone());

        clone.Color = SystemColors.AppWorkspace;
        Assert.Equal(SystemColors.AppWorkspace, clone.Color);
        Assert.Equal(Color.Bisque, brush.Color);
    }

    [Fact]
    public void Clone_Disposed_ThrowsArgumentException()
    {
        HatchBrush brush = new(HatchStyle.DarkHorizontal, Color.PeachPuff, Color.Purple);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, brush.Clone);
    }

    [Fact]
    public void HatchStyle_EmptyAndGetDisposed_ThrowsArgumentException()
    {
        HatchBrush brush = new(HatchStyle.DarkHorizontal, Color.PeachPuff, Color.Purple);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.HatchStyle);
    }

    [Fact]
    public void ForegroundColor_EmptyAndGetDisposed_ThrowsArgumentException()
    {
        HatchBrush brush = new(HatchStyle.DarkHorizontal, Color.PeachPuff, Color.Purple);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.ForegroundColor);
    }

    [Fact]
    public void BackgroundColor_EmptyAndGetDisposed_ThrowsArgumentException()
    {
        HatchBrush brush = new(HatchStyle.DarkHorizontal, Color.PeachPuff, Color.Purple);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.BackgroundColor);
    }

    [Fact]
    public void Dispose_MultipleTimes_Success()
    {
        HatchBrush brush = new(HatchStyle.DarkHorizontal, Color.PeachPuff, Color.Purple);
        brush.Dispose();
        brush.Dispose();
    }
}
