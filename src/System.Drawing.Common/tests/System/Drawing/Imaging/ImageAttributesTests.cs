// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// Copyright (C) 2005-2006 Novell, Inc (http://www.novell.com)
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
//
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
//

using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace System.Drawing.Imaging.Tests;

public class ImageAttributesTests
{
    private readonly Rectangle _rectangle = new(0, 0, 64, 64);
    private readonly Color _actualYellow = Color.FromArgb(255, 255, 255, 0);
    private readonly Color _actualGreen = Color.FromArgb(255, 0, 255, 0);
    private readonly Color _expectedRed = Color.FromArgb(255, 255, 0, 0);
    private readonly Color _expectedBlack = Color.FromArgb(255, 0, 0, 0);
    private readonly ColorMatrix _greenComponentToZeroColorMatrix = new(
    [
        [1, 0, 0, 0, 0],
        [0, 0, 0, 0, 0],
        [0, 0, 1, 0, 0],
        [0, 0, 0, 1, 0],
        [0, 0, 0, 0, 0],
    ]);

    private readonly ColorMatrix _grayMatrix = new(
    [
        [1, 0, 0, 0, 0],
        [0, 2, 0, 0, 0],
        [0, 0, 3, 0, 0],
        [0, 0, 0, 1, 0],
        [0, 0, 0, 0, 0],
    ]);

    private readonly ColorMap[] _yellowToRedColorMap =
    [
        new() { OldColor = Color.FromArgb(255, 255, 255, 0), NewColor = Color.FromArgb(255, 255, 0, 0) }
    ];

    [Fact]
    public void Ctor_Default_Success()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();
    }

    [Fact]
    public void Clone_Success()
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrix(_greenComponentToZeroColorMatrix);

        using ImageAttributes clone = Assert.IsAssignableFrom<ImageAttributes>(imageAttr.Clone());
        bitmap.SetPixel(0, 0, _actualYellow);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, clone);
        Assert.Equal(_expectedRed, bitmap.GetPixel(0, 0));
    }

    [Fact]
    public void Clone_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, imageAttr.Clone);
    }

    [Fact]
    public void SetColorMatrix_ColorMatrix_Success()
    {
        using SolidBrush brush = new(_actualGreen);
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrix(_greenComponentToZeroColorMatrix);
        bitmap.SetPixel(0, 0, _actualYellow);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_expectedRed, bitmap.GetPixel(0, 0));

        graphics.FillRectangle(brush, _rectangle);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_expectedBlack, bitmap.GetPixel(0, 0));
    }

    public static IEnumerable<TheoryDataRow<Color>> ColorMatrix_DropShadowRepaintWhenAreaIsSmallerThanTheFilteredElement_TestData()
    {
        yield return new(Color.FromArgb(100, 255, 0, 0));
        yield return new(Color.FromArgb(255, 255, 155, 155));
    }

    [Theory]
    [MemberData(nameof(ColorMatrix_DropShadowRepaintWhenAreaIsSmallerThanTheFilteredElement_TestData))]
    public void SetColorMatrix_ColorMatrixI_Success(Color color)
    {
        ColorMatrix colorMatrix = new(
        [
            [1, 0, 0, 0, 0],
            [0, 1, 0, 0, 0],
            [0, 0, 1, 0, 0],
            [0, 0, 0, 0.5f, 0],
            [0, 0, 0, 0, 1],
        ]);

        using SolidBrush brush = new(color);
        using Bitmap bitmapBig = new(200, 100);
        using Bitmap bitmapSmall = new(100, 100);
        using var graphicsSmallBitmap = Graphics.FromImage(bitmapSmall);
        using var graphicsBigBitmap = Graphics.FromImage(bitmapBig);
        using ImageAttributes imageAttr = new();
        graphicsSmallBitmap.FillRectangle(Brushes.White, 0, 0, 100, 100);
        graphicsSmallBitmap.FillEllipse(brush, 0, 0, 100, 100);
        graphicsBigBitmap.FillRectangle(Brushes.White, 0, 0, 200, 100);
        imageAttr.SetColorMatrix(colorMatrix);
        graphicsBigBitmap.DrawImage(bitmapSmall, new Rectangle(0, 0, 100, 100), 0, 0, 100, 100, GraphicsUnit.Pixel, null);
        graphicsBigBitmap.DrawImage(bitmapSmall, new Rectangle(100, 0, 100, 100), 0, 0, 100, 100, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(Color.FromArgb(255, 255, 155, 155), bitmapBig.GetPixel(50, 50));
        Assert.Equal(Color.FromArgb(255, 255, 205, 205), bitmapBig.GetPixel(150, 50));
    }

    [Fact]
    public void SetColorMatrix_ColorMatrixFlags_Success()
    {
        var grayShade = Color.FromArgb(255, 100, 100, 100);

        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        bitmap.SetPixel(0, 0, _actualYellow);
        imageAttr.SetColorMatrix(_greenComponentToZeroColorMatrix, ColorMatrixFlag.Default);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_expectedRed, bitmap.GetPixel(0, 0));

        bitmap.SetPixel(0, 0, grayShade);
        imageAttr.SetColorMatrix(_greenComponentToZeroColorMatrix, ColorMatrixFlag.SkipGrays);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(grayShade, bitmap.GetPixel(0, 0));
    }

    public static IEnumerable<TheoryDataRow<ColorAdjustType>> ColorAdjustType_TestData()
    {
        yield return new(ColorAdjustType.Default);
        yield return new(ColorAdjustType.Bitmap);
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_TestData))]
    public void SetColorMatrix_ColorMatrixDefaultFlagType_Success(ColorAdjustType type)
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using SolidBrush brush = new(_actualYellow);
        using Pen pen = new(brush);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrix(_greenComponentToZeroColorMatrix, ColorMatrixFlag.Default, type);

        bitmap.SetPixel(0, 0, _actualGreen);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_expectedBlack, bitmap.GetPixel(0, 0));

        graphics.FillRectangle(brush, _rectangle);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_expectedRed, bitmap.GetPixel(0, 0));

        graphics.DrawRectangle(pen, _rectangle);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_expectedRed, bitmap.GetPixel(0, 0));
    }

    public static IEnumerable<TheoryDataRow<ColorAdjustType>> ColorAdjustTypeI_TestData()
    {
        yield return new(ColorAdjustType.Brush);
        yield return new(ColorAdjustType.Pen);
        yield return new(ColorAdjustType.Text);
    }

    [Theory]
    [MemberData(nameof(ColorAdjustTypeI_TestData))]
    public void SetColorMatrix_ColorMatrixDefaultFlagTypeI_Success(ColorAdjustType type)
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using SolidBrush brush = new(_actualYellow);
        using Pen pen = new(brush);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrix(_greenComponentToZeroColorMatrix, ColorMatrixFlag.Default, type);

        bitmap.SetPixel(0, 0, _actualGreen);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_actualGreen, bitmap.GetPixel(0, 0));
    }

    [Fact]
    public void SetColorMatrix_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetColorMatrix(_greenComponentToZeroColorMatrix));
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetColorMatrix(_greenComponentToZeroColorMatrix, ColorMatrixFlag.Default));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            imageAttr.SetColorMatrix(_greenComponentToZeroColorMatrix, ColorMatrixFlag.Default, ColorAdjustType.Default));
    }

    [Fact]
    public void SetColorMatrix_NullMatrix_ThrowsArgumentException()
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentNullException>("newColorMatrix", () => imageAttr.SetColorMatrix(null));
        AssertExtensions.Throws<ArgumentNullException>("newColorMatrix", () => imageAttr.SetColorMatrix(null, ColorMatrixFlag.Default));
        AssertExtensions.Throws<ArgumentNullException>("newColorMatrix", () =>
            imageAttr.SetColorMatrix(null, ColorMatrixFlag.Default, ColorAdjustType.Default));
    }

    public static IEnumerable<TheoryDataRow<ColorAdjustType>> ColorAdjustType_InvalidTypes_TestData()
    {
        yield return new(ColorAdjustType.Default - 1);
        yield return new(ColorAdjustType.Count);
        yield return new(ColorAdjustType.Any);
        yield return new(ColorAdjustType.Any + 1);
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void SetColorMatrix_InvalidTypes_ThrowsInvalidEnumArgumentException(ColorAdjustType type)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetColorMatrix(_greenComponentToZeroColorMatrix, ColorMatrixFlag.Default, type));
    }

    public static IEnumerable<object[]> ColorMatrixFlag_InvalidFlags_TestData()
    {
        yield return new object[] { (ColorMatrixFlag.Default - 1) };
        yield return new object[] { ColorMatrixFlag.AltGrays };
        yield return new object[] { (ColorMatrixFlag.AltGrays + 1) };
        yield return new object[] { (ColorMatrixFlag)int.MinValue };
        yield return new object[] { (ColorMatrixFlag)int.MaxValue };
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
#pragma warning disable xUnit1039 // Preserve the existing ColorAdjustType rows that xUnit converts to ColorMatrixFlag.
    public void SetColorMatrix_InvalidFlags_ThrowsArgumentException(ColorMatrixFlag flag)
#pragma warning restore xUnit1039
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetColorMatrix(_greenComponentToZeroColorMatrix, flag));
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetColorMatrix(_greenComponentToZeroColorMatrix, flag, ColorAdjustType.Default));
    }

    [Fact]
    public void ClearColorMatrix_Success()
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrix(_greenComponentToZeroColorMatrix);
        imageAttr.SetColorMatrices(_greenComponentToZeroColorMatrix, _grayMatrix);
        imageAttr.ClearColorMatrix();

        bitmap.SetPixel(0, 0, _actualGreen);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_actualGreen, bitmap.GetPixel(0, 0));
    }

    public static IEnumerable<TheoryDataRow<ColorAdjustType>> ColorAdjustType_AllTypesAllowed_TestData()
    {
        yield return new(ColorAdjustType.Default);
        yield return new(ColorAdjustType.Bitmap);
        yield return new(ColorAdjustType.Brush);
        yield return new(ColorAdjustType.Pen);
        yield return new(ColorAdjustType.Text);
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_AllTypesAllowed_TestData))]
    public void ClearColorMatrix_DefaultFlagType_Success(ColorAdjustType type)
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using SolidBrush brush = new(_actualYellow);
        using Pen pen = new(brush);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrix(_greenComponentToZeroColorMatrix, ColorMatrixFlag.Default, type);
        imageAttr.SetColorMatrices(_greenComponentToZeroColorMatrix, _grayMatrix, ColorMatrixFlag.Default, type);
        imageAttr.ClearColorMatrix(type);

        bitmap.SetPixel(0, 0, _actualGreen);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_actualGreen, bitmap.GetPixel(0, 0));

        graphics.FillRectangle(brush, _rectangle);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_actualYellow, bitmap.GetPixel(0, 0));

        graphics.DrawRectangle(pen, _rectangle);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_actualYellow, bitmap.GetPixel(0, 0));
    }

    [Fact]
    public void ClearColorMatrix_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, imageAttr.ClearColorMatrix);
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.ClearColorMatrix(ColorAdjustType.Default));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void ClearColorMatrix_InvalidTypes_ThrowsInvalidEnumArgumentException(ColorAdjustType type)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.ClearColorMatrix(type));
    }

    [Fact]
    public void SetColorMatrices_ColorMatrixGrayMatrix_Success()
    {
        using SolidBrush brush = new(_actualGreen);
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrices(_greenComponentToZeroColorMatrix, _grayMatrix);
        bitmap.SetPixel(0, 0, _actualYellow);
        bitmap.SetPixel(1, 1, Color.FromArgb(255, 100, 100, 100));
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_expectedRed, bitmap.GetPixel(0, 0));
        Assert.Equal(Color.FromArgb(255, 100, 0, 100), bitmap.GetPixel(1, 1));
    }

    public static IEnumerable<TheoryDataRow<ColorMatrixFlag, Color, Color>> SetColorMatrices_Flags_TestData()
    {
        yield return new(ColorMatrixFlag.Default, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 100, 0, 100));
        yield return new(ColorMatrixFlag.SkipGrays, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorMatrixFlag.AltGrays, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 100, 200, 255));
    }

    [Theory]
    [MemberData(nameof(SetColorMatrices_Flags_TestData))]
    public void SetColorMatrices_ColorMatrixGrayMatrixFlags_Success(ColorMatrixFlag flag, Color grayShade, Color expectedGrayShade)
    {
        using SolidBrush brush = new(_actualGreen);
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrices(_greenComponentToZeroColorMatrix, _grayMatrix, flag);
        bitmap.SetPixel(0, 0, _actualYellow);
        bitmap.SetPixel(1, 1, grayShade);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_expectedRed, bitmap.GetPixel(0, 0));
        Assert.Equal(expectedGrayShade, bitmap.GetPixel(1, 1));
    }

    public static IEnumerable<TheoryDataRow<ColorMatrixFlag, ColorAdjustType, Color, Color>> SetColorMatrices_FlagsTypes_TestData()
    {
        yield return new(ColorMatrixFlag.Default, ColorAdjustType.Default, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 100, 0, 100));
        yield return new(ColorMatrixFlag.SkipGrays, ColorAdjustType.Default, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorMatrixFlag.AltGrays, ColorAdjustType.Default, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 100, 200, 255));
        yield return new(ColorMatrixFlag.Default, ColorAdjustType.Bitmap, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 100, 0, 100));
        yield return new(ColorMatrixFlag.SkipGrays, ColorAdjustType.Bitmap, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorMatrixFlag.AltGrays, ColorAdjustType.Bitmap, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 100, 200, 255));
    }

    [Theory]
    [MemberData(nameof(SetColorMatrices_FlagsTypes_TestData))]
    public void SetColorMatrices_ColorMatrixGrayMatrixFlagsTypes_Success
        (ColorMatrixFlag flag, ColorAdjustType type, Color grayShade, Color expectedGrayShade)
    {
        using SolidBrush brush = new(_actualGreen);
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrices(_greenComponentToZeroColorMatrix, _grayMatrix, flag, type);
        bitmap.SetPixel(0, 0, _actualYellow);
        bitmap.SetPixel(1, 1, grayShade);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_expectedRed, bitmap.GetPixel(0, 0));
        Assert.Equal(expectedGrayShade, bitmap.GetPixel(1, 1));
    }

    public static IEnumerable<TheoryDataRow<ColorMatrixFlag, ColorAdjustType, Color>> SetColorMatrices_FlagsTypesI_TestData()
    {
        yield return new(ColorMatrixFlag.Default, ColorAdjustType.Pen, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorMatrixFlag.SkipGrays, ColorAdjustType.Pen, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorMatrixFlag.AltGrays, ColorAdjustType.Pen, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorMatrixFlag.Default, ColorAdjustType.Brush, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorMatrixFlag.SkipGrays, ColorAdjustType.Brush, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorMatrixFlag.AltGrays, ColorAdjustType.Brush, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorMatrixFlag.Default, ColorAdjustType.Text, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorMatrixFlag.SkipGrays, ColorAdjustType.Text, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorMatrixFlag.AltGrays, ColorAdjustType.Text, Color.FromArgb(255, 100, 100, 100));
    }

    [Theory]
    [MemberData(nameof(SetColorMatrices_FlagsTypesI_TestData))]
    public void SetColorMatrices_ColorMatrixGrayMatrixFlagsTypesI_Success(ColorMatrixFlag flag, ColorAdjustType type, Color grayShade)
    {
        using SolidBrush brush = new(_actualGreen);
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrices(_greenComponentToZeroColorMatrix, _grayMatrix, flag, type);
        bitmap.SetPixel(0, 0, _actualYellow);
        bitmap.SetPixel(1, 1, grayShade);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_actualYellow, bitmap.GetPixel(0, 0));
        Assert.Equal(grayShade, bitmap.GetPixel(1, 1));
    }

    [Fact]
    public void SetColorMatrices_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetColorMatrices(_greenComponentToZeroColorMatrix, _grayMatrix));
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetColorMatrices(_greenComponentToZeroColorMatrix, _grayMatrix, ColorMatrixFlag.Default));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            imageAttr.SetColorMatrices(_greenComponentToZeroColorMatrix, _grayMatrix, ColorMatrixFlag.Default, ColorAdjustType.Default));
    }

    [Fact]
    public void SetColorMatrices_NullMatrices_ThrowsArgumentException()
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentNullException>("newColorMatrix", () => imageAttr.SetColorMatrices(null, _grayMatrix));
        AssertExtensions.Throws<ArgumentNullException>("newColorMatrix", () => imageAttr.SetColorMatrices(null, _grayMatrix, ColorMatrixFlag.Default));
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetColorMatrices(_greenComponentToZeroColorMatrix, null, ColorMatrixFlag.AltGrays));
        AssertExtensions.Throws<ArgumentNullException>("newColorMatrix", () =>
            imageAttr.SetColorMatrices(null, _grayMatrix, ColorMatrixFlag.Default, ColorAdjustType.Default));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            imageAttr.SetColorMatrices(_greenComponentToZeroColorMatrix, null, ColorMatrixFlag.AltGrays, ColorAdjustType.Default));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void SetColorMatrices_InvalidTypes_ThrowsInvalidEnumArgumentException(ColorAdjustType type)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () =>
            imageAttr.SetColorMatrices(_greenComponentToZeroColorMatrix, _grayMatrix, ColorMatrixFlag.Default, type));
    }

    [Theory]
    [InlineData(ColorMatrixFlag.Default - 1)]
    [InlineData(ColorMatrixFlag.AltGrays + 1)]
    [InlineData((ColorMatrixFlag)int.MinValue)]
    [InlineData((ColorMatrixFlag)int.MaxValue)]
    public void SetColorMatrices_InvalidFlags_ThrowsArgumentException(ColorMatrixFlag flag)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetColorMatrices(_greenComponentToZeroColorMatrix, _grayMatrix, flag));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            imageAttr.SetColorMatrices(_greenComponentToZeroColorMatrix, _grayMatrix, flag, ColorAdjustType.Default));
    }

    [Fact]
    public void SetThreshold_Threshold_Success()
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetThreshold(0.7f);
        bitmap.SetPixel(0, 0, Color.FromArgb(255, 230, 50, 220));
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(Color.FromArgb(255, 255, 0, 255), bitmap.GetPixel(0, 0));
    }

    [Theory]
    [InlineData(0.0f, KnownColor.White)]
    [InlineData(1.0f, KnownColor.Black)]
    public void SetThreshold_Boundaries_QuantizeMidtones(float threshold, KnownColor expected)
    {
        // Channels one step inside either endpoint distinguish the full range from an inward clamp.
        using ImageAttributes imageAttr = new();
        imageAttr.SetThreshold(threshold);

        AssertAdjustedPixels(imageAttr, [Color.FromArgb(1, 128, 254)], [Color.FromKnownColor(expected)]);
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_TestData))]
    public void SetThreshold_ThresholdType_Success(ColorAdjustType type)
    {
        // A bitmap threshold overrides the default and survives clearing the default.
        Color source = Color.FromArgb(230, 50, 220);
        using ImageAttributes imageAttr = new();
        imageAttr.SetThreshold(1.0f);
        AssertAdjustedPixels(imageAttr, [source], [Color.Black]);

        imageAttr.SetThreshold(0.7f, type);
        AssertAdjustedPixels(imageAttr, [source], [Color.Magenta]);

        imageAttr.ClearThreshold();
        AssertAdjustedPixels(imageAttr, [source], [type is ColorAdjustType.Bitmap ? Color.Magenta : source]);
    }

    [Theory]
    [MemberData(nameof(ColorAdjustTypeI_TestData))]
    public void SetThreshold_ThresholdTypeI_Success(ColorAdjustType type)
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetThreshold(0.7f, type);
        bitmap.SetPixel(0, 0, Color.FromArgb(255, 230, 50, 220));
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(Color.FromArgb(255, 230, 50, 220), bitmap.GetPixel(0, 0));
    }

    [Fact]
    public void SetThreshold_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetThreshold(0.5f));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void SetThreshold_InvalidType_ThrowsArgumentException(ColorAdjustType type)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetThreshold(0.5f, type));
    }

    [Fact]
    public void ClearThreshold_Success()
    {
        // Clearing the threshold stops quantizing channels but keeps gamma correction.
        Color source = Color.FromArgb(100, 255, 0);
        using ImageAttributes imageAttr = new();
        imageAttr.SetGamma(2.2f);
        imageAttr.SetThreshold(0.7f);
        AssertAdjustedPixels(imageAttr, [source], [Color.Lime]);

        imageAttr.ClearThreshold();
        AssertAdjustedPixels(imageAttr, [source], [Color.FromArgb(33, 255, 0)]);
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_AllTypesAllowed_TestData))]
    public void ClearThreshold_ThresholdTypeI_Success(ColorAdjustType type)
    {
        // Clearing a bitmap threshold restores the source without falling back to the default threshold.
        Color source = Color.FromArgb(230, 50, 220);
        Color adjusted = type is ColorAdjustType.Default or ColorAdjustType.Bitmap ? Color.Magenta : source;
        using ImageAttributes imageAttr = new();
        if (type is ColorAdjustType.Bitmap)
        {
            imageAttr.SetThreshold(1.0f);
            AssertAdjustedPixels(imageAttr, [source], [Color.Black]);
        }

        imageAttr.SetThreshold(0.7f, type);
        AssertAdjustedPixels(imageAttr, [source], [adjusted]);

        imageAttr.ClearThreshold(type);
        AssertAdjustedPixels(imageAttr, [source], [source]);
    }

    [Fact]
    public void ClearThreshold_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.ClearThreshold(ColorAdjustType.Default));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void ClearThreshold_InvalidTypes_ThrowsArgumentException(ColorAdjustType type)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.ClearThreshold(type));
    }

    [Fact]
    public void SetGamma_Gamma_Success()
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetGamma(2.2f);
        bitmap.SetPixel(0, 0, Color.FromArgb(255, 100, 255, 0));
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(Color.FromArgb(255, 33, 255, 0), bitmap.GetPixel(0, 0));
    }

    [Theory]
    [InlineData(0.1f, 232)]
    [InlineData(1.0f, 100)]
    [InlineData(5.0f, 2)]
    public void SetGamma_TransformsMidtoneAndPreservesChannelEndpoints(float gamma, int expectedRed)
    {
        // Gamma below and above one changes the midtone in opposite directions; one leaves it alone.
        using ImageAttributes imageAttr = new();
        imageAttr.SetGamma(gamma, ColorAdjustType.Bitmap);

        AssertAdjustedPixels(imageAttr, [Color.FromArgb(100, 255, 0)], [Color.FromArgb(expectedRed, 255, 0)]);
    }

    [Theory]
    [InlineData(0.0f)]
    [InlineData(-1.0f)]
    public void SetGamma_NonPositive_ThrowsArgumentException(float gamma)
    {
        // A nonpositive exponent is rejected by both overloads.
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetGamma(gamma));
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetGamma(gamma, ColorAdjustType.Bitmap));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_TestData))]
    public void SetGamma_GammaType_Success(ColorAdjustType type)
    {
        // A bitmap gamma overrides the default and survives clearing the default.
        Color source = Color.FromArgb(100, 255, 0);
        Color adjusted = Color.FromArgb(33, 255, 0);
        using ImageAttributes imageAttr = new();
        imageAttr.SetGamma(5.0f);
        AssertAdjustedPixels(imageAttr, [source], [Color.FromArgb(2, 255, 0)]);

        imageAttr.SetGamma(2.2f, type);
        AssertAdjustedPixels(imageAttr, [source], [adjusted]);

        imageAttr.ClearGamma();
        AssertAdjustedPixels(imageAttr, [source], [type is ColorAdjustType.Bitmap ? adjusted : source]);
    }

    [Theory]
    [MemberData(nameof(ColorAdjustTypeI_TestData))]
    public void SetGamma_GammaTypeI_Success(ColorAdjustType type)
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetGamma(2.2f, type);
        bitmap.SetPixel(0, 0, Color.FromArgb(255, 100, 255, 0));
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(Color.FromArgb(255, 100, 255, 0), bitmap.GetPixel(0, 0));
    }

    [Fact]
    public void SetGamma_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetGamma(2.2f));
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetGamma(2.2f, ColorAdjustType.Default));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void SetGamma_InvalidTypes_ThrowsArgumentException(ColorAdjustType type)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetGamma(2.2f, type));
    }

    [Fact]
    public void ClearGamma_Default_RestoresOriginalPixel()
    {
        // Clearing gamma restores the original midtone without disabling the color key.
        Color source = Color.FromArgb(100, 255, 0);
        Color keyed = Color.FromArgb(80, 90, 100);
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorKey(keyed, keyed);
        imageAttr.SetGamma(2.2f);
        AssertAdjustedPixels(imageAttr, [source, keyed], [Color.FromArgb(33, 255, 0), Color.Empty]);

        imageAttr.ClearGamma();
        AssertAdjustedPixels(imageAttr, [source, keyed], [source, Color.Empty]);
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_AllTypesAllowed_TestData))]
    public void ClearGamma_Type_Success(ColorAdjustType type)
    {
        // Clearing bitmap gamma restores the source without falling back to default gamma.
        Color source = Color.FromArgb(100, 255, 0);
        Color adjusted = type is ColorAdjustType.Default or ColorAdjustType.Bitmap ? Color.FromArgb(33, 255, 0) : source;
        using ImageAttributes imageAttr = new();
        if (type is ColorAdjustType.Bitmap)
        {
            imageAttr.SetGamma(5.0f);
            AssertAdjustedPixels(imageAttr, [source], [Color.FromArgb(2, 255, 0)]);
        }

        imageAttr.SetGamma(2.2f, type);
        AssertAdjustedPixels(imageAttr, [source], [adjusted]);

        imageAttr.ClearGamma(type);
        AssertAdjustedPixels(imageAttr, [source], [source]);
    }

    [Fact]
    public void ClearGamma_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.ClearGamma(ColorAdjustType.Default));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void ClearGamma_InvalidTypes_ThrowsArgumentException(ColorAdjustType type)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.ClearGamma(type));
    }

    [Fact]
    public void SetNoOp_Success()
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetGamma(2.2f);
        imageAttr.SetColorMatrix(_greenComponentToZeroColorMatrix);
        imageAttr.SetNoOp();
        bitmap.SetPixel(0, 0, _actualGreen);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_actualGreen, bitmap.GetPixel(0, 0));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_AllTypesAllowed_TestData))]
    public void SetNoOp_Type_Success(ColorAdjustType type)
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetGamma(2.2f, type);
        imageAttr.SetColorMatrix(_greenComponentToZeroColorMatrix, ColorMatrixFlag.Default, type);
        imageAttr.SetNoOp(type);

        bitmap.SetPixel(0, 0, Color.FromArgb(255, 100, 255, 0));
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(Color.FromArgb(255, 100, 255, 0), bitmap.GetPixel(0, 0));
    }

    [Fact]
    public void SetNoOp_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, imageAttr.SetNoOp);
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetNoOp(ColorAdjustType.Default));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void SetNoOp_InvalidTypes_ThrowsArgumentException(ColorAdjustType type)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetNoOp(type));
    }

    [Fact]
    public void ClearNoOp_Success()
    {
        // No-op bypasses gamma without disabling color-key transparency.
        Color keyed = Color.FromArgb(80, 90, 100);
        Color midtone = Color.FromArgb(100, 255, 0);
        Color adjusted = Color.FromArgb(33, 255, 0);
        using ImageAttributes imageAttr = new();
        imageAttr.SetGamma(2.2f);
        imageAttr.SetColorKey(keyed, keyed);
        AssertAdjustedPixels(imageAttr, [keyed, midtone], [Color.Empty, adjusted]);

        imageAttr.SetNoOp();
        AssertAdjustedPixels(imageAttr, [keyed, midtone], [Color.Empty, midtone]);

        imageAttr.ClearNoOp();
        AssertAdjustedPixels(imageAttr, [keyed, midtone], [Color.Empty, adjusted]);
    }

    [Fact]
    public void ClearNoOp_Default_LeavesBitmapNoOpActive()
    {
        // Clearing the default no-op does not reactivate gamma while bitmap no-op is still set.
        Color source = Color.FromArgb(100, 255, 0);
        Color adjusted = Color.FromArgb(2, 255, 0);
        using ImageAttributes imageAttr = new();
        imageAttr.SetGamma(2.2f);
        imageAttr.SetNoOp();
        imageAttr.SetGamma(5.0f, ColorAdjustType.Bitmap);
        AssertAdjustedPixels(imageAttr, [source], [adjusted]);

        imageAttr.SetNoOp(ColorAdjustType.Bitmap);
        AssertAdjustedPixels(imageAttr, [source], [source]);

        imageAttr.ClearNoOp();
        AssertAdjustedPixels(imageAttr, [source], [source]);

        imageAttr.ClearNoOp(ColorAdjustType.Bitmap);
        AssertAdjustedPixels(imageAttr, [source], [adjusted]);
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_TestData))]
    public void ClearNoOp_Type_Success(ColorAdjustType type)
    {
        // Clearing a category's no-op reactivates the gamma and matrix it had before the bypass.
        Color source = Color.FromArgb(100, 255, 0);
        Color adjusted = Color.FromArgb(33, 0, 0);
        using ImageAttributes imageAttr = new();
        imageAttr.SetGamma(2.2f, type);
        imageAttr.SetColorMatrix(_greenComponentToZeroColorMatrix, ColorMatrixFlag.Default, type);
        AssertAdjustedPixels(imageAttr, [source], [adjusted]);

        imageAttr.SetNoOp(type);
        AssertAdjustedPixels(imageAttr, [source], [source]);

        imageAttr.ClearNoOp(type);
        AssertAdjustedPixels(imageAttr, [source], [adjusted]);
    }

    [Theory]
    [MemberData(nameof(ColorAdjustTypeI_TestData))]
    public void ClearNoOp_TypeI_Success(ColorAdjustType type)
    {
        // Toggling no-op for a brush, pen, or text does not bypass the bitmap's default gamma.
        Color source = Color.FromArgb(100, 255, 0);
        Color adjusted = Color.FromArgb(33, 255, 0);
        using ImageAttributes imageAttr = new();
        imageAttr.SetGamma(2.2f);
        imageAttr.SetNoOp(type);
        AssertAdjustedPixels(imageAttr, [source], [adjusted]);

        imageAttr.ClearNoOp(type);
        AssertAdjustedPixels(imageAttr, [source], [adjusted]);
    }

    [Fact]
    public void ClearNoOp_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, imageAttr.ClearNoOp);
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.ClearNoOp(ColorAdjustType.Default));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void ClearNoOp_InvalidTypes_ThrowsArgumentException(ColorAdjustType type)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.ClearNoOp(type));
    }

    [Fact]
    public void SetColorKey_Success()
    {
        // The default key makes both endpoints and the interior transparent, but not neighboring colors.
        Color low = Color.FromArgb(50, 60, 70);
        Color high = Color.FromArgb(150, 160, 170);
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorKey(low, high);

        AssertColorKeyRange(imageAttr, low, high);
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_TestData))]
    public void SetColorKey_Type_Success(ColorAdjustType type)
    {
        // A bitmap key overrides the default and survives clearing the default.
        Color low = Color.FromArgb(50, 60, 70);
        Color high = Color.FromArgb(150, 160, 170);
        Color defaultOnly = Color.FromArgb(49, 110, 120);
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorKey(defaultOnly, defaultOnly);
        AssertAdjustedPixels(imageAttr, [defaultOnly, high], [Color.Empty, high]);

        imageAttr.SetColorKey(low, high, type);
        AssertColorKeyRange(imageAttr, low, high);
        AssertAdjustedPixels(imageAttr, [defaultOnly], [defaultOnly]);

        imageAttr.ClearColorKey();
        Color expectedHigh = type is ColorAdjustType.Bitmap ? Color.Empty : high;
        AssertAdjustedPixels(imageAttr, [high], [expectedHigh]);
    }

    [Theory]
    [MemberData(nameof(ColorAdjustTypeI_TestData))]
    public void SetColorKey_TypeI_Success(ColorAdjustType type)
    {
        // Keys on brush, pen, and text categories do not make a matching bitmap pixel transparent.
        Color source = Color.FromArgb(100, 110, 120);
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorKey(Color.FromArgb(50, 60, 70), Color.FromArgb(150, 160, 170), type);

        AssertAdjustedPixels(imageAttr, [source], [source]);
    }

    [Theory]
    [InlineData(151, 60, 70)]
    [InlineData(50, 161, 70)]
    [InlineData(50, 60, 171)]
    public void SetColorKey_InvertedChannelBounds_ThrowsArgumentException(int lowRed, int lowGreen, int lowBlue)
    {
        // Either overload rejects a lower bound above the upper bound in any single RGB channel.
        Color low = Color.FromArgb(lowRed, lowGreen, lowBlue);
        Color high = Color.FromArgb(150, 160, 170);
        using ImageAttributes imageAttr = new();

        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetColorKey(low, high));
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetColorKey(low, high, ColorAdjustType.Bitmap));
    }

    [Fact]
    public void SetColorKey_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetColorKey(Color.FromArgb(50, 50, 50), Color.FromArgb(150, 150, 150)));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            imageAttr.SetColorKey(Color.FromArgb(50, 50, 50), Color.FromArgb(150, 150, 150), ColorAdjustType.Default));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void SetColorKey_InvalidTypes_ThrowsArgumentException(ColorAdjustType type)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () =>
            imageAttr.SetColorKey(Color.FromArgb(50, 50, 50), Color.FromArgb(150, 150, 150), type));
    }

    [Fact]
    public void ClearColorKey_Success()
    {
        // Clearing a key makes the pixel opaque again without removing gamma correction.
        Color source = Color.FromArgb(100, 255, 0);
        using ImageAttributes imageAttr = new();
        imageAttr.SetGamma(2.2f);
        imageAttr.SetColorKey(source, source);
        AssertAdjustedPixels(imageAttr, [source], [Color.Empty]);

        imageAttr.ClearColorKey();
        AssertAdjustedPixels(imageAttr, [source], [Color.FromArgb(33, 255, 0)]);
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_AllTypesAllowed_TestData))]
    public void ClearColorKey_Type_Success(ColorAdjustType type)
    {
        // Clearing a bitmap key restores opacity even when a default key still matches the pixel.
        Color source = Color.FromArgb(100, 110, 120);
        Color adjusted = type is ColorAdjustType.Default or ColorAdjustType.Bitmap ? Color.Empty : source;
        using ImageAttributes imageAttr = new();
        if (type is ColorAdjustType.Bitmap)
        {
            imageAttr.SetColorKey(source, source);
            AssertAdjustedPixels(imageAttr, [source], [Color.Empty]);
        }

        imageAttr.SetColorKey(Color.FromArgb(50, 60, 70), Color.FromArgb(150, 160, 170), type);
        AssertAdjustedPixels(imageAttr, [source], [adjusted]);

        imageAttr.ClearColorKey(type);
        AssertAdjustedPixels(imageAttr, [source], [source]);
    }

    [Fact]
    public void ClearColorKey_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, imageAttr.ClearColorKey);
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.ClearColorKey(ColorAdjustType.Default));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void ClearColorKey_InvalidTypes_ThrowsArgumentException(ColorAdjustType type)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.ClearColorKey(type));
    }

    private static void AssertColorKeyRange(ImageAttributes imageAttr, Color low, Color high)
    {
        Color inside = Color.FromArgb(100, 110, 120);
        Color translucentInside = Color.FromArgb(128, inside);
        Color[] outside =
        [
            Color.FromArgb(low.R - 1, inside.G, inside.B),
            Color.FromArgb(high.R + 1, inside.G, inside.B),
            Color.FromArgb(inside.R, low.G - 1, inside.B),
            Color.FromArgb(inside.R, high.G + 1, inside.B),
            Color.FromArgb(inside.R, inside.G, low.B - 1),
            Color.FromArgb(inside.R, inside.G, high.B + 1),
        ];

        AssertAdjustedPixels(
            imageAttr,
            [low, inside, translucentInside, high, .. outside],
            [Color.Empty, Color.Empty, Color.Empty, Color.Empty, .. outside]);
    }

    private static void AssertAdjustedPixels(
        ImageAttributes imageAttr,
        ReadOnlySpan<Color> sourceColors,
        ReadOnlySpan<Color> expectedColors)
    {
        Rectangle bounds = new(0, 0, sourceColors.Length, 1);
        using Bitmap source = new(bounds.Width, bounds.Height);
        using Bitmap destination = new(bounds.Width, bounds.Height);
        for (int x = 0; x < bounds.Width; x++)
        {
            source.SetPixel(x, 0, sourceColors[x]);
        }

        using var graphics = Graphics.FromImage(destination);
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        graphics.DrawImage(source, bounds, 0, 0, bounds.Width, bounds.Height, GraphicsUnit.Pixel, imageAttr);
        for (int x = 0; x < bounds.Width; x++)
        {
            Assert.Equal(expectedColors[x].ToArgb(), destination.GetPixel(x, 0).ToArgb());
        }
    }

    public static IEnumerable<TheoryDataRow<ColorChannelFlag, Color, Color>> SetOutputChannel_ColorChannelFlag_TestData()
    {
        yield return new(ColorChannelFlag.ColorChannelC, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 198, 198, 198));
        yield return new(ColorChannelFlag.ColorChannelK, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 108, 108, 108));
        yield return new(ColorChannelFlag.ColorChannelM, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 204, 204, 204));
        yield return new(ColorChannelFlag.ColorChannelY, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 207, 207, 207));
    }

    [Theory]
    [MemberData(nameof(SetOutputChannel_ColorChannelFlag_TestData))]
    public void SetOutputChannel_Flag_Success(ColorChannelFlag flag, Color actualColor, Color expectedColor)
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetOutputChannel(flag);

        bitmap.SetPixel(0, 0, actualColor);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(expectedColor, bitmap.GetPixel(0, 0));
    }

    public static IEnumerable<TheoryDataRow<ColorChannelFlag, ColorAdjustType, Color, Color>> SetOutputChannel_ColorChannelFlagType_TestData()
    {
        yield return new(ColorChannelFlag.ColorChannelC, ColorAdjustType.Default, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 198, 198, 198));
        yield return new(ColorChannelFlag.ColorChannelK, ColorAdjustType.Default, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 108, 108, 108));
        yield return new(ColorChannelFlag.ColorChannelM, ColorAdjustType.Default, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 204, 204, 204));
        yield return new(ColorChannelFlag.ColorChannelY, ColorAdjustType.Default, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 207, 207, 207));
        yield return new(ColorChannelFlag.ColorChannelC, ColorAdjustType.Bitmap, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 198, 198, 198));
        yield return new(ColorChannelFlag.ColorChannelK, ColorAdjustType.Bitmap, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 108, 108, 108));
        yield return new(ColorChannelFlag.ColorChannelM, ColorAdjustType.Bitmap, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 204, 204, 204));
        yield return new(ColorChannelFlag.ColorChannelY, ColorAdjustType.Bitmap, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 207, 207, 207));
    }

    [Theory]
    [MemberData(nameof(SetOutputChannel_ColorChannelFlagType_TestData))]
    public void SetOutputChannel_FlagType_Success(ColorChannelFlag flag, ColorAdjustType type, Color actualColor, Color expectedColor)
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetOutputChannel(flag, type);

        bitmap.SetPixel(0, 0, actualColor);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(expectedColor, bitmap.GetPixel(0, 0));
    }

    public static IEnumerable<TheoryDataRow<ColorChannelFlag, ColorAdjustType, Color>> SetOutputChannel_ColorChannelFlagTypeI_TestData()
    {
        yield return new(ColorChannelFlag.ColorChannelC, ColorAdjustType.Brush, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorChannelFlag.ColorChannelK, ColorAdjustType.Brush, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorChannelFlag.ColorChannelM, ColorAdjustType.Brush, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorChannelFlag.ColorChannelY, ColorAdjustType.Brush, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorChannelFlag.ColorChannelC, ColorAdjustType.Pen, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorChannelFlag.ColorChannelK, ColorAdjustType.Pen, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorChannelFlag.ColorChannelM, ColorAdjustType.Pen, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorChannelFlag.ColorChannelY, ColorAdjustType.Pen, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorChannelFlag.ColorChannelC, ColorAdjustType.Text, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorChannelFlag.ColorChannelK, ColorAdjustType.Text, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorChannelFlag.ColorChannelM, ColorAdjustType.Text, Color.FromArgb(255, 100, 100, 100));
        yield return new(ColorChannelFlag.ColorChannelY, ColorAdjustType.Text, Color.FromArgb(255, 100, 100, 100));
    }

    [Theory]
    [MemberData(nameof(SetOutputChannel_ColorChannelFlagTypeI_TestData))]
    public void SetOutputChannel_FlagTypeI_Success(ColorChannelFlag flag, ColorAdjustType type, Color color)
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetOutputChannel(flag, type);

        bitmap.SetPixel(0, 0, color);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(color, bitmap.GetPixel(0, 0));
    }

    [Fact]
    public void SetOutputChannel_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelY));
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelY, ColorAdjustType.Default));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void SetOutputChannel_InvalidTypes_ThrowsArgumentException(ColorAdjustType type)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelY, type));
    }

    public static IEnumerable<TheoryDataRow<ColorChannelFlag>> SetOutputChannel_InvalidColorChannelFlags_TestData()
    {
        yield return new((ColorChannelFlag)int.MinValue);
        yield return new(ColorChannelFlag.ColorChannelC - 1);
        yield return new(ColorChannelFlag.ColorChannelLast);
        yield return new(ColorChannelFlag.ColorChannelLast + 1);
        yield return new((ColorChannelFlag)int.MaxValue);
    }

    [Theory]
    [MemberData(nameof(SetOutputChannel_InvalidColorChannelFlags_TestData))]
    public void SetOutputChannel_InvalidFlags_ThrowsArgumentException(ColorChannelFlag flag)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetOutputChannel(flag));
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetOutputChannel(flag, ColorAdjustType.Default));
    }

    [Fact]
    public void ClearOutputChannel_Success()
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelC);
        imageAttr.ClearOutputChannel();

        bitmap.SetPixel(0, 0, _actualGreen);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_actualGreen, bitmap.GetPixel(0, 0));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_AllTypesAllowed_TestData))]
    public void ClearOutputChannel_Type_Success(ColorAdjustType type)
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelC, type);
        imageAttr.ClearOutputChannel(type);

        bitmap.SetPixel(0, 0, _actualGreen);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_actualGreen, bitmap.GetPixel(0, 0));
    }

    [Fact]
    public void ClearOutputChannel_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, imageAttr.ClearOutputChannel);
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.ClearOutputChannel(ColorAdjustType.Default));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void ClearOutputChannel_InvalidTypes_ThrowsArgumentException(ColorAdjustType type)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.ClearOutputChannel(type));
    }

    [Fact]
    public void SetOutputChannelColorProfile_Name_Success()
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelC);
        imageAttr.SetOutputChannelColorProfile(Helpers.GetTestColorProfilePath("RSWOP.icm"));
        bitmap.SetPixel(0, 0, Color.FromArgb(255, 100, 100, 100));
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(Color.FromArgb(255, 198, 198, 198), bitmap.GetPixel(0, 0));
    }

    [Fact]
    public void SetOutputChannelColorProfile_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () =>
            imageAttr.SetOutputChannelColorProfile(Helpers.GetTestColorProfilePath("RSWOP.icm")));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            imageAttr.SetOutputChannelColorProfile(Helpers.GetTestColorProfilePath("RSWOP.icm"), ColorAdjustType.Default));
    }

    [Fact]
    public void SetOutputChannelColorProfile_Null_ThrowsArgumentNullException()
    {
        using ImageAttributes imageAttr = new();
        Assert.Throws<ArgumentNullException>(() => imageAttr.SetOutputChannelColorProfile(null));
        Assert.Throws<ArgumentNullException>(() => imageAttr.SetOutputChannelColorProfile(null, ColorAdjustType.Default));
    }

    [Fact]
    public void SetOutputChannelColorProfile_InvalidPath_ThrowsArgumentException()
    {
        using ImageAttributes imageAttr = new();
        Assert.Throws<ArgumentException>(() => imageAttr.SetOutputChannelColorProfile(string.Empty));
        Assert.Throws<ArgumentException>(() => imageAttr.SetOutputChannelColorProfile(string.Empty, ColorAdjustType.Default));
    }

    [Fact]
    public void SetOutputChannelColorProfile_InvalidPath_ThrowsExternalException()
    {
        using ImageAttributes imageAttr = new();
        Assert.Throws<ExternalException>(() => imageAttr.SetOutputChannelColorProfile("invalidPath"));
        Assert.Throws<ExternalException>(() => imageAttr.SetOutputChannelColorProfile("invalidPath", ColorAdjustType.Default));
    }

    [Fact]
    public void SetOutputChannelColorProfile_InvalidPath_ThrowsPathTooLongException()
    {
        string fileNameTooLong = new('a', short.MaxValue);
        using ImageAttributes imageAttr = new();
        Assert.Throws<PathTooLongException>(() => imageAttr.SetOutputChannelColorProfile(fileNameTooLong));
        Assert.Throws<PathTooLongException>(() => imageAttr.SetOutputChannelColorProfile(fileNameTooLong, ColorAdjustType.Default));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void SetOutputChannelColorProfile_InvalidTypes_ThrowsArgumentException(ColorAdjustType type)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetOutputChannelColorProfile("path", type));
    }

    [Fact]
    public void ClearOutputChannelColorProfile_Success()
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelC);
        imageAttr.SetOutputChannelColorProfile(Helpers.GetTestColorProfilePath("RSWOP.icm"));
        imageAttr.ClearOutputChannelColorProfile();
        imageAttr.ClearOutputChannel();
        bitmap.SetPixel(0, 0, Color.FromArgb(255, 100, 100, 100));
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(Color.FromArgb(255, 100, 100, 100), bitmap.GetPixel(0, 0));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_AllTypesAllowed_TestData))]
    public void ClearOutputChannelColorProfile_Type_Success(ColorAdjustType type)
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelC, type);
        imageAttr.SetOutputChannelColorProfile(Helpers.GetTestColorProfilePath("RSWOP.icm"), type);
        imageAttr.ClearOutputChannelColorProfile(type);
        imageAttr.ClearOutputChannel(type);
        bitmap.SetPixel(0, 0, Color.FromArgb(255, 100, 100, 100));
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(Color.FromArgb(255, 100, 100, 100), bitmap.GetPixel(0, 0));
    }

    [Fact]
    public void ClearOutputChannelColorProfile_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, imageAttr.ClearOutputChannelColorProfile);
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.ClearOutputChannelColorProfile(ColorAdjustType.Default));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void ClearOutputChannelColorProfile_InvalidTypes_ThrowsArgumentException(ColorAdjustType type)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.ClearOutputChannelColorProfile(type));
    }

    [Fact]
    public void SetRemapTable_Map_Success()
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetRemapTable(_yellowToRedColorMap);
        bitmap.SetPixel(0, 0, _yellowToRedColorMap[0].OldColor);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_yellowToRedColorMap[0].NewColor, bitmap.GetPixel(0, 0));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_TestData))]
    public void SetRemapTable_MapType_Success(ColorAdjustType type)
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetRemapTable(_yellowToRedColorMap, type);
        bitmap.SetPixel(0, 0, _yellowToRedColorMap[0].OldColor);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_yellowToRedColorMap[0].NewColor, bitmap.GetPixel(0, 0));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustTypeI_TestData))]
    public void SetRemapTable_MapTypeI_Success(ColorAdjustType type)
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetRemapTable(_yellowToRedColorMap, type);
        bitmap.SetPixel(0, 0, _yellowToRedColorMap[0].OldColor);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_yellowToRedColorMap[0].OldColor, bitmap.GetPixel(0, 0));
    }

    [Fact]
    public void SetRemapTable_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetRemapTable(_yellowToRedColorMap));
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetRemapTable(_yellowToRedColorMap, ColorAdjustType.Default));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void SetRemapTable_InvalidTypes_ThrowsArgumentException(ColorAdjustType type)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.ThrowsAny<ArgumentNullException, ArgumentException>(() => imageAttr.SetRemapTable(_yellowToRedColorMap, type));
    }

    [Fact]
    public void SetRemapTable_NullMap_ThrowsArgumentNullException()
    {
        using ImageAttributes imageAttr = new();
        Assert.Throws<ArgumentNullException>(() => imageAttr.SetRemapTable(null, ColorAdjustType.Default));
    }

    [Fact]
    public void SetRemapTable_NullMapMeber_ThrowsNullReferenceException()
    {
        using ImageAttributes imageAttr = new();
        Assert.Throws<NullReferenceException>(() => imageAttr.SetRemapTable([null], ColorAdjustType.Default));
    }

    [Fact]
    public void SetRemapTable_EmptyMap_ThrowsArgumentException()
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetRemapTable([], ColorAdjustType.Default));
    }

    [Fact]
    public void ClearRemapTable_Success()
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetRemapTable(_yellowToRedColorMap);
        imageAttr.ClearRemapTable();
        bitmap.SetPixel(0, 0, _yellowToRedColorMap[0].OldColor);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_yellowToRedColorMap[0].OldColor, bitmap.GetPixel(0, 0));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_AllTypesAllowed_TestData))]
    public void ClearRemapTable_Type_Success(ColorAdjustType type)
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using ImageAttributes imageAttr = new();
        imageAttr.SetRemapTable(_yellowToRedColorMap, type);
        imageAttr.ClearRemapTable(type);
        bitmap.SetPixel(0, 0, _yellowToRedColorMap[0].OldColor);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, imageAttr);
        Assert.Equal(_yellowToRedColorMap[0].OldColor, bitmap.GetPixel(0, 0));
    }

    [Fact]
    public void ClearRemapTable_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, imageAttr.ClearRemapTable);
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.ClearRemapTable(ColorAdjustType.Default));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void ClearRemapTable_InvalidTypes_ThrowsArgumentException(ColorAdjustType type)
    {
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.ClearRemapTable(type));
    }

    [Fact]
    public void SetWrapMode_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetWrapMode(WrapMode.Clamp));
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetWrapMode(WrapMode.Clamp, Color.Black));
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetWrapMode(WrapMode.Clamp, Color.Black, true));
    }

    [Fact]
    public void GetAdjustedPalette_Disposed_ThrowsArgumentException()
    {
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.GetAdjustedPalette(bitmap.Palette, ColorAdjustType.Default));
    }

    [Fact]
    public void GetAdjustedPalette_NullPallete_ThrowsNullReferenceException()
    {
        using ImageAttributes imageAttr = new();
        Assert.Throws<NullReferenceException>(() => imageAttr.GetAdjustedPalette(null, ColorAdjustType.Default));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_InvalidTypes_TestData))]
    public void GetAdjustedPalette_InvalidTypes_ThrowsArgumentException(ColorAdjustType type)
    {
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.GetAdjustedPalette(bitmap.Palette, type));
    }
}
