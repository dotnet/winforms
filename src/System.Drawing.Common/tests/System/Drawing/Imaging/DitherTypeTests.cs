// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#if NET9_0_OR_GREATER

namespace System.Drawing.Imaging.Tests;

/// <summary>
///  Tests the dither algorithms exposed by System.Drawing and accepted by bitmap conversion.
/// </summary>
public class DitherTypeTests
{
    // Scenario: Each named algorithm retains its Windows GDI+ numeric assignment.
    [Theory]
    [InlineData(DitherType.None, 0)]
    [InlineData(DitherType.Solid, 1)]
    [InlineData(DitherType.Ordered4x4, 2)]
    [InlineData(DitherType.Ordered8x8, 3)]
    [InlineData(DitherType.Ordered16x16, 4)]
    [InlineData(DitherType.Spiral4x4, 5)]
    [InlineData(DitherType.Spiral8x8, 6)]
    [InlineData(DitherType.DualSpiral4x4, 7)]
    [InlineData(DitherType.DualSpiral8x8, 8)]
    [InlineData(DitherType.ErrorDiffusion, 9)]
    public void DitherType_Value_MatchesGdiPlus(DitherType ditherType, int expected)
        => Assert.Equal(expected, (int)ditherType);

    // Scenario: The public enum exposes ten signed 32-bit choices, with no aliases or flag combinations.
    [Fact]
    public void DitherType_Declaration()
    {
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(DitherType)));
        Assert.False(typeof(DitherType).IsDefined(typeof(FlagsAttribute), inherit: false));
        Assert.Equal(10, Enum.GetNames<DitherType>().Length);
    }

    // Scenario: An undefined dither mode is rejected even with a valid indexed target and palette.
    [Theory]
    [InlineData(-1)]
    [InlineData(10)] // The GDI+ DitherTypeMax sentinel is not an algorithm.
    public void Bitmap_ConvertFormat_UndefinedDitherType_ThrowsArgumentException(int ditherType)
    {
        using Bitmap bitmap = new(1, 1, PixelFormat.Format32bppArgb);
        bitmap.SetPixel(0, 0, Color.CornflowerBlue);
        ColorPalette palette = new(PaletteType.FixedHalftone8);

        Assert.Throws<ArgumentException>(() => bitmap.ConvertFormat(
            PixelFormat.Format4bppIndexed, (DitherType)ditherType, PaletteType.FixedHalftone8, palette));

        Assert.Equal(PixelFormat.Format32bppArgb, bitmap.PixelFormat);
        Assert.Equal(Color.CornflowerBlue.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());
    }
}

#endif
