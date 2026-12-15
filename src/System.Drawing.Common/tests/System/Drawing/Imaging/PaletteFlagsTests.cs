// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using NativePaletteFlags = Windows.Win32.Graphics.GdiPlus.PaletteFlags;

namespace System.Drawing.Imaging.Tests;

/// <summary>
///  Tests the palette flag values and how managed palettes expose them.
/// </summary>
public class PaletteFlagsTests
{
    [Fact]
    public void PaletteFlags_DeclaresThreeNamedInt32Flags()
    {
        // The public enum declares three individual bits and no named zero or composite.
        Assert.True(typeof(PaletteFlags).IsDefined(typeof(FlagsAttribute), inherit: false));
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(PaletteFlags)));
        Assert.Equal(
            [nameof(PaletteFlags.HasAlpha), nameof(PaletteFlags.GrayScale), nameof(PaletteFlags.Halftone)],
            Enum.GetNames<PaletteFlags>());
    }

    [Theory]
    [InlineData(PaletteFlags.HasAlpha, (int)NativePaletteFlags.PaletteFlagsHasAlpha, 0x01)]
    [InlineData(PaletteFlags.GrayScale, (int)NativePaletteFlags.PaletteFlagsGrayScale, 0x02)]
    [InlineData(PaletteFlags.Halftone, (int)NativePaletteFlags.PaletteFlagsHalftone, 0x04)]
    public void PaletteFlags_NamedValue_MatchesGdiPlusBit(PaletteFlags flag, int nativeValue, int expected)
    {
        // Pin the numeric value as well as the corresponding GDI+ constant.
        Assert.Equal(expected, (int)flag);
        Assert.Equal(expected, nativeValue);
    }

    [Fact]
    public void ColorPalette_Flags_IsInt32WithNoPublicSetter()
    {
        // Callers can read the entire flags word but cannot set it through the public property.
        PropertyInfo? property = typeof(ColorPalette).GetProperty(nameof(ColorPalette.Flags));
        Assert.NotNull(property);
        Assert.Equal(typeof(int), property.PropertyType);
        Assert.NotNull(property.GetGetMethod());
        Assert.Null(property.GetSetMethod());
    }

    [Theory]
    [InlineData((PaletteFlags)0, 0x00u)]
    [InlineData(PaletteFlags.HasAlpha, 0x01u)]
    [InlineData(PaletteFlags.GrayScale, 0x02u)]
    [InlineData(PaletteFlags.HasAlpha | PaletteFlags.GrayScale, 0x03u)]
    [InlineData(PaletteFlags.Halftone, 0x04u)]
    [InlineData(PaletteFlags.HasAlpha | PaletteFlags.Halftone, 0x05u)]
    [InlineData(PaletteFlags.GrayScale | PaletteFlags.Halftone, 0x06u)]
    [InlineData(PaletteFlags.HasAlpha | PaletteFlags.GrayScale | PaletteFlags.Halftone, 0x07u)]
    [InlineData((PaletteFlags)0x08, 0x08u)]
    [InlineData(PaletteFlags.Halftone | (PaletteFlags)0x0100, 0x0104u)]
    [InlineData(PaletteFlags.HasAlpha | (PaletteFlags)int.MinValue, 0x80000001u)]
    public void ColorPalette_ManagedBuffer_PreservesFlagWord(PaletteFlags flags, uint expected)
    {
        // Managed projection preserves both combined and unnamed bits without testing native acceptance.
        uint flagsWord = unchecked((uint)flags);
        Assert.Equal(expected, flagsWord);

        ReadOnlySpan<uint> source = [flagsWord, 1, 0xFF123456]; // Flags, count, one ARGB entry.
        ColorPalette palette = ColorPalette.ConvertFromBuffer(source);
        Assert.Equal(unchecked((int)expected), palette.Flags);

        using BufferScope<uint> output = palette.ConvertToBuffer();
        Assert.Equal(expected, output[0]);
    }

    [Fact]
    public void ColorPalette_ManagedBufferWithNoEntries_PreservesFlagWord()
    {
        // A palette header with no color entries still carries its flags word.
        const uint FlagsWord = 0x0104;
        ReadOnlySpan<uint> source = [FlagsWord, 0];
        ColorPalette palette = ColorPalette.ConvertFromBuffer(source);
        Assert.Empty(palette.Entries);
        Assert.Equal((int)FlagsWord, palette.Flags);

        using BufferScope<uint> output = palette.ConvertToBuffer();
        Assert.Equal(FlagsWord, output[0]);
    }
}
