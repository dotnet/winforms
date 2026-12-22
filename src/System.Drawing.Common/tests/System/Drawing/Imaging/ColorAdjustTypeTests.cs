// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Tests;

/// <summary>
///  Tests the color-adjustment category values and their use by image attributes.
/// </summary>
public class ColorAdjustTypeTests
{
    // Each declared name retains its numeric value and round-trips through enum metadata.
    [Theory]
    [InlineData(nameof(ColorAdjustType.Default), ColorAdjustType.Default, 0)]
    [InlineData(nameof(ColorAdjustType.Bitmap), ColorAdjustType.Bitmap, 1)]
    [InlineData(nameof(ColorAdjustType.Brush), ColorAdjustType.Brush, 2)]
    [InlineData(nameof(ColorAdjustType.Pen), ColorAdjustType.Pen, 3)]
    [InlineData(nameof(ColorAdjustType.Text), ColorAdjustType.Text, 4)]
    [InlineData(nameof(ColorAdjustType.Count), ColorAdjustType.Count, 5)]
    [InlineData(nameof(ColorAdjustType.Any), ColorAdjustType.Any, 6)]
    public void Values_HaveExpectedNamesAndNumbers(string name, ColorAdjustType value, int number)
    {
        Assert.Equal(number, (int)value);
        Assert.Equal(name, Enum.GetName(value));
    }

    // The declaration contains no additional names or numeric aliases.
    [Fact]
    public void Values_ContainExactlyTheDeclaredNames()
    {
        Assert.Equal(
            ["Default", "Bitmap", "Brush", "Pen", "Text", "Count", "Any"],
            Enum.GetNames<ColorAdjustType>());
    }

    // An override for Bitmap suppresses the default adjustment; other categories leave it in effect.
    [Theory]
    [InlineData(ColorAdjustType.Bitmap, 100)]
    [InlineData(ColorAdjustType.Brush, 33)]
    [InlineData(ColorAdjustType.Pen, 33)]
    [InlineData(ColorAdjustType.Text, 33)]
    public void SetNoOp_CategoryControlsWhetherBitmapInheritsDefault(ColorAdjustType type, int expectedRed)
    {
        using Bitmap source = new(64, 64);
        using Bitmap destination = new(64, 64);
        using Graphics graphics = Graphics.FromImage(destination);
        using ImageAttributes attributes = new();
        attributes.SetGamma(2.2f, ColorAdjustType.Default);
        attributes.SetNoOp(type);
        source.SetPixel(0, 0, Color.FromArgb(255, 100, 255, 0));

        graphics.DrawImage(source, new Rectangle(0, 0, 64, 64), 0, 0, 64, 64, GraphicsUnit.Pixel, attributes);

        Assert.Equal(Color.FromArgb(255, expectedRed, 255, 0), destination.GetPixel(0, 0));
    }

    // Extreme undefined category values are rejected by both native adjustment paths.
    [Theory]
    [InlineData((ColorAdjustType)int.MinValue)]
    [InlineData((ColorAdjustType)int.MaxValue)]
    public void SetGammaAndThreshold_ExtremeUndefinedCategories_ThrowArgumentException(ColorAdjustType type)
    {
        using ImageAttributes attributes = new();

        AssertExtensions.Throws<ArgumentException>(null, () => attributes.SetGamma(2.2f, type));
        AssertExtensions.Throws<ArgumentException>(null, () => attributes.SetThreshold(0.7f, type));
    }
}
