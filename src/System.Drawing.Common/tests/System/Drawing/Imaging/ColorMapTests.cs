// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;

namespace System.Drawing.Imaging.Tests;

public class ColorMapTests
{
    [Fact]
    public void Ctor_Default()
    {
        ColorMap cm = new();
        Assert.Equal(default, cm.OldColor);
        Assert.Equal(default, cm.NewColor);
    }

    [Fact]
    public void NewColor_SetValid_ReturnsExpected()
    {
        // Replacing the new color with a transparent color leaves the old color intact.
        ColorMap cm = new()
        {
            OldColor = Color.Red,
            NewColor = Color.AliceBlue
        };
        Assert.Equal(Color.AliceBlue, cm.NewColor);

        cm.NewColor = Color.Transparent;

        Assert.Equal(Color.Transparent, cm.NewColor);
        Assert.Equal(Color.Red, cm.OldColor);
    }

    [Fact]
    public void OldColor_SetValid_ReturnsExpected()
    {
        // Replacing the old color with an explicit ARGB color leaves the new color intact.
        ColorMap cm = new()
        {
            OldColor = Color.AliceBlue,
            NewColor = Color.Blue
        };
        Assert.Equal(Color.AliceBlue, cm.OldColor);

        Color translucent = Color.FromArgb(alpha: 128, red: 12, green: 34, blue: 56);
        cm.OldColor = translucent;

        Assert.Equal(translucent, cm.OldColor);
        Assert.Equal(Color.Blue, cm.NewColor);
    }

    [Fact]
    public void SetRemapTable_TransparentColors_MapsOnlyOldColors()
    {
        // Remapping can change alpha in either direction without matching the same RGB at a different alpha.
        Color transparent = Color.FromArgb(0);
        ColorMap[] maps =
        [
            new() { OldColor = Color.Red, NewColor = transparent },
            new() { OldColor = transparent, NewColor = Color.Blue }
        ];

        AssertRemappedPixels(
            maps,
            sourceColors: [Color.Red, transparent, Color.Blue, Color.Black],
            expectedColors: [transparent, Color.Blue, Color.Blue, Color.Black]);
    }

    [Theory]
    [InlineData(KnownColor.Blue, KnownColor.Green)]
    [InlineData(KnownColor.Green, KnownColor.Blue)]
    public void SetRemapTable_DuplicateOldColors_UsesFirstEntry(KnownColor first, KnownColor second)
    {
        // Conflicting replacements for the same ARGB value use the first entry in the table.
        Color firstColor = Color.FromKnownColor(first);
        Color secondColor = Color.FromKnownColor(second);
        ColorMap[] maps =
        [
            new() { OldColor = Color.Red, NewColor = firstColor },
            new() { OldColor = Color.FromArgb(Color.Red.ToArgb()), NewColor = secondColor }
        ];

        AssertRemappedPixels(
            maps,
            sourceColors: [Color.Red, firstColor, secondColor],
            expectedColors: [firstColor, firstColor, secondColor]);
    }

    private static void AssertRemappedPixels(ColorMap[] maps, Color[] sourceColors, Color[] expectedColors)
    {
        using Bitmap source = new(sourceColors.Length, 1, PixelFormat.Format32bppArgb);
        using Bitmap destination = new(source.Width, source.Height, PixelFormat.Format32bppArgb);
        using ImageAttributes attributes = new();
        attributes.SetRemapTable(maps);

        for (int x = 0; x < sourceColors.Length; x++)
        {
            source.SetPixel(x, 0, sourceColors[x]);
        }

        Rectangle bounds = new(Point.Empty, source.Size);
        using (Graphics graphics = Graphics.FromImage(destination))
        {
            graphics.Clear(Color.Magenta);
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.DrawImage(source, bounds, 0, 0, bounds.Width, bounds.Height, GraphicsUnit.Pixel, attributes);
        }

        for (int x = 0; x < expectedColors.Length; x++)
        {
            Assert.Equal(expectedColors[x].ToArgb(), destination.GetPixel(x, 0).ToArgb());
        }
    }
}
