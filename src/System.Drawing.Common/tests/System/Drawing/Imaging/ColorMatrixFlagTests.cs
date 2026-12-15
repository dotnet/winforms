// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Tests;

/// <summary>
///  Tests the values and consumption of color matrix modes.
/// </summary>
public class ColorMatrixFlagTests
{
    [Fact]
    public void ColorMatrixFlag_EnumShape()
    {
        // The modes are distinct choices, not a flags enum.
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(ColorMatrixFlag)));
        Assert.False(Attribute.IsDefined(typeof(ColorMatrixFlag), typeof(FlagsAttribute)));
        Assert.Equal(["Default", "SkipGrays", "AltGrays"], Enum.GetNames<ColorMatrixFlag>());
    }

    [Theory]
    [InlineData(ColorMatrixFlag.Default, 0, "Default")]
    [InlineData(ColorMatrixFlag.SkipGrays, 1, "SkipGrays")]
    [InlineData(ColorMatrixFlag.AltGrays, 2, "AltGrays")]
    public void ColorMatrixFlag_NamedValues(ColorMatrixFlag flag, int value, string name)
    {
        // Each public name retains its native GDI+ numeric value.
        Assert.Equal(value, (int)flag);
        Assert.Equal(name, Enum.GetName(flag));
    }

    [Theory]
    [InlineData(ColorMatrixFlag.Default, false)]
    [InlineData(ColorMatrixFlag.SkipGrays, false)]
    [InlineData(ColorMatrixFlag.AltGrays, true)]
    public void SetColorMatrices_NamedMode_RequiresGrayMatrixOnlyForAltGrays(ColorMatrixFlag flag, bool requiresGray)
    {
        // AltGrays is a valid mode when a separate gray matrix is supplied.
        using ImageAttributes attributes = new();
        ColorMatrix color = new();
        ColorMatrix gray = new();

        attributes.SetColorMatrices(color, gray, flag);
        attributes.SetColorMatrices(color, gray, flag, ColorAdjustType.Default);

        if (requiresGray)
        {
            Assert.Throws<ArgumentException>(() => attributes.SetColorMatrix(color, flag));
            Assert.Throws<ArgumentException>(() => attributes.SetColorMatrix(color, flag, ColorAdjustType.Default));
            Assert.Throws<ArgumentException>(() => attributes.SetColorMatrices(color, null, flag));
            Assert.Throws<ArgumentException>(() => attributes.SetColorMatrices(color, null, flag, ColorAdjustType.Default));
        }
        else
        {
            attributes.SetColorMatrix(color, flag);
            attributes.SetColorMatrix(color, flag, ColorAdjustType.Default);
            attributes.SetColorMatrices(color, null, flag);
            attributes.SetColorMatrices(color, null, flag, ColorAdjustType.Default);
        }
    }

    [Theory]
    [InlineData(ColorMatrixFlag.Default, false, 0)]
    [InlineData(ColorMatrixFlag.Default, true, 0)]
    [InlineData(ColorMatrixFlag.SkipGrays, false, 100)]
    [InlineData(ColorMatrixFlag.SkipGrays, true, 100)]
    public void SetColorMatrices_NullGrayMatrix_AppliesMode(ColorMatrixFlag flag, bool explicitType, int expectedGrayGreen)
    {
        // With no gray matrix, Default adjusts gray pixels while SkipGrays leaves them unchanged.
        ColorMatrix color = new() { Matrix11 = 0 };
        using ImageAttributes attributes = new();
        if (explicitType)
        {
            attributes.SetColorMatrices(color, null, flag, ColorAdjustType.Default);
        }
        else
        {
            attributes.SetColorMatrices(color, null, flag);
        }

        using Bitmap source = new(2, 1);
        source.SetPixel(0, 0, Color.FromArgb(255, 100, 100, 100));
        source.SetPixel(1, 0, Color.FromArgb(255, 255, 255, 0));
        using Bitmap destination = new(2, 1);
        using Graphics graphics = Graphics.FromImage(destination);
        graphics.DrawImage(source, new Rectangle(0, 0, 2, 1), 0, 0, 2, 1, GraphicsUnit.Pixel, attributes);

        Assert.Equal(Color.FromArgb(255, 100, expectedGrayGreen, 100), destination.GetPixel(0, 0));
        Assert.Equal(Color.FromArgb(255, 255, 0, 0), destination.GetPixel(1, 0));
    }

    [Theory]
    [InlineData((ColorMatrixFlag)(-1))]
    [InlineData((ColorMatrixFlag)3)]
    [InlineData((ColorMatrixFlag)int.MinValue)]
    [InlineData((ColorMatrixFlag)int.MaxValue)]
    public void SetColorMatrix_UndefinedMode_Throws(ColorMatrixFlag flag)
    {
        // Undefined modes are rejected even when a gray matrix is present.
        using ImageAttributes attributes = new();
        ColorMatrix color = new();
        ColorMatrix gray = new();

        Assert.Throws<ArgumentException>(() => attributes.SetColorMatrix(color, flag));
        Assert.Throws<ArgumentException>(() => attributes.SetColorMatrix(color, flag, ColorAdjustType.Default));
        Assert.Throws<ArgumentException>(() => attributes.SetColorMatrices(color, gray, flag));
        Assert.Throws<ArgumentException>(() => attributes.SetColorMatrices(color, gray, flag, ColorAdjustType.Default));
    }
}
