// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace System.Drawing.Imaging.Tests;

public partial class ImageAttributesTests
{
    private const int CategoryCellSize = 40;

    private static readonly Color s_gray = Color.FromArgb(255, 100, 100, 100);
    private static readonly Color s_grayThroughColorMatrix = Color.FromArgb(255, 100, 0, 100);
    private static readonly Color s_grayThroughGrayMatrix = Color.FromArgb(255, 100, 200, 255);
    private static readonly Color s_cyan = Color.FromArgb(255, 0, 255, 255);

    // Keeps red and blue and drops green, so yellow becomes red and gray loses its green channel.
    private static ColorMatrix CreateDropGreenMatrix() => new(
    [
        [1, 0, 0, 0, 0],
        [0, 0, 0, 0, 0],
        [0, 0, 1, 0, 0],
        [0, 0, 0, 1, 0],
        [0, 0, 0, 0, 1],
    ]);

    // Keeps green and blue and drops red, so yellow becomes green.
    private static ColorMatrix CreateDropRedMatrix() => new(
    [
        [0, 0, 0, 0, 0],
        [0, 1, 0, 0, 0],
        [0, 0, 1, 0, 0],
        [0, 0, 0, 1, 0],
        [0, 0, 0, 0, 1],
    ]);

    // Scales green by two and blue by three, so gray 100 becomes (100, 200, 255).
    private static ColorMatrix CreateGrayScaleMatrix() => new(
    [
        [1, 0, 0, 0, 0],
        [0, 2, 0, 0, 0],
        [0, 0, 3, 0, 0],
        [0, 0, 0, 1, 0],
        [0, 0, 0, 0, 1],
    ]);

    // Moves red into blue and keeps green, so yellow becomes cyan.
    private static ColorMatrix CreateRedToBlueMatrix() => new(
    [
        [0, 0, 1, 0, 0],
        [0, 1, 0, 0, 0],
        [0, 0, 0, 0, 0],
        [0, 0, 0, 1, 0],
        [0, 0, 0, 0, 1],
    ]);

    public static TheoryData<ColorAdjustType> ColorMatrix_RecordCategories_TestData =>
    [
        ColorAdjustType.Bitmap,
        ColorAdjustType.Brush,
        ColorAdjustType.Pen,
        ColorAdjustType.Text,
    ];

    [Theory]
    [MemberData(nameof(ColorMatrix_RecordCategories_TestData))]
    public void SetColorMatrix_Type_TransformsOnlyRecordsOfThatType(ColorAdjustType type)
    {
        // A matrix set for one adjustment type changes only the matching metafile records (bitmap,
        // brush fill, pen stroke or GDI text) and leaves the other record types untouched. Strings drawn
        // through GDI+ are recorded as brush fills, so they follow the brush type, not the text type.
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrix(CreateDropGreenMatrix(), ColorMatrixFlag.Default, type);

        AssertCategoryColors(_actualYellow, imageAttr, ExpectedFor(type, _expectedRed, _actualYellow));
    }

    [Fact]
    public void SetColorMatrix_Default_TransformsEveryRecordType()
    {
        // The default matrix applies to bitmaps, brushes, pens and text that have no matrix of their own.
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrix(CreateDropGreenMatrix());

        AssertCategoryColors(_actualYellow, imageAttr, new(_expectedRed, _expectedRed, _expectedRed, _expectedRed));
    }

    [Theory]
    [MemberData(nameof(ColorMatrix_RecordCategories_TestData))]
    public void SetColorMatrix_Type_OverridesDefaultMatrixForThatType(ColorAdjustType type)
    {
        // A type-specific matrix wins over the default matrix for its own records, while every other
        // record type keeps using the default matrix.
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrix(CreateDropGreenMatrix());
        imageAttr.SetColorMatrix(CreateDropRedMatrix(), ColorMatrixFlag.Default, type);

        AssertCategoryColors(_actualYellow, imageAttr, ExpectedFor(type, _actualGreen, _expectedRed));
    }

    [Theory]
    [MemberData(nameof(ColorMatrix_RecordCategories_TestData))]
    public void ClearColorMatrix_Type_DoesNotFallBackToDefaultMatrix(ColorAdjustType type)
    {
        // Clearing a type-specific matrix leaves that type with no matrix at all: it does not start
        // using the default matrix again. Another type's own matrix and the default matrix used by the
        // remaining types are not affected.
        ColorAdjustType otherType = type == ColorAdjustType.Brush ? ColorAdjustType.Pen : ColorAdjustType.Brush;
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrix(CreateDropGreenMatrix());
        imageAttr.SetColorMatrix(CreateDropRedMatrix(), ColorMatrixFlag.Default, type);
        imageAttr.SetColorMatrix(CreateRedToBlueMatrix(), ColorMatrixFlag.Default, otherType);
        imageAttr.ClearColorMatrix(type);

        AssertCategoryColors(_actualYellow, imageAttr, ExpectedFor(type, _actualYellow, _expectedRed, otherType, s_cyan));
    }

    [Theory]
    [MemberData(nameof(ColorMatrix_RecordCategories_TestData))]
    public void ClearColorMatrix_Default_KeepsTypeSpecificMatrix(ColorAdjustType type)
    {
        // Clearing the default matrix removes it from every record type that relied on it but keeps
        // the matrix that was set for a specific type.
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrix(CreateDropGreenMatrix());
        imageAttr.SetColorMatrix(CreateDropRedMatrix(), ColorMatrixFlag.Default, type);
        imageAttr.ClearColorMatrix();

        AssertCategoryColors(_actualYellow, imageAttr, ExpectedFor(type, _actualGreen, _actualYellow));
    }

    public static TheoryData<ColorMatrixFlag, ColorAdjustType> ColorMatrix_FlagsRecordCategories_TestData()
    {
        TheoryData<ColorMatrixFlag, ColorAdjustType> data = [];
        foreach (ColorMatrixFlag flag in new[] { ColorMatrixFlag.Default, ColorMatrixFlag.SkipGrays, ColorMatrixFlag.AltGrays })
        {
            foreach (ColorAdjustType type in new[] { ColorAdjustType.Brush, ColorAdjustType.Pen, ColorAdjustType.Text })
            {
                data.Add(flag, type);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ColorMatrix_FlagsRecordCategories_TestData))]
    public void SetColorMatrices_FlagAndType_HandlesGrayRecordsOfThatType(ColorMatrixFlag flag, ColorAdjustType type)
    {
        // For brush, pen and text records the flag decides what happens to gray colors: the color
        // matrix is applied (Default), the gray is left alone (SkipGrays) or the separate gray matrix
        // is applied (AltGrays). Records of other types stay gray.
        Color expected = flag switch
        {
            ColorMatrixFlag.Default => s_grayThroughColorMatrix,
            ColorMatrixFlag.SkipGrays => s_gray,
            _ => s_grayThroughGrayMatrix,
        };

        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrices(CreateDropGreenMatrix(), CreateGrayScaleMatrix(), flag, type);

        AssertCategoryColors(s_gray, imageAttr, ExpectedFor(type, expected, s_gray));

        // Non-gray records of the same type still go through the color matrix under every flag.
        AssertCategoryColors(_actualYellow, imageAttr, ExpectedFor(type, _expectedRed, _actualYellow));
    }

    public static TheoryData<ColorMatrixFlag, Color, Color> ColorMatrix_GrayDetection_TestData => new()
    {
        // Only colors whose red, green and blue channels are all equal count as grays.
        { ColorMatrixFlag.SkipGrays, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 100, 100, 100) },
        { ColorMatrixFlag.SkipGrays, Color.FromArgb(255, 100, 100, 101), Color.FromArgb(255, 100, 0, 101) },
        { ColorMatrixFlag.SkipGrays, Color.FromArgb(255, 101, 100, 100), Color.FromArgb(255, 101, 0, 100) },
        { ColorMatrixFlag.SkipGrays, Color.FromArgb(255, 100, 101, 100), Color.FromArgb(255, 100, 0, 100) },
        { ColorMatrixFlag.AltGrays, Color.FromArgb(255, 100, 100, 100), Color.FromArgb(255, 100, 200, 255) },
        { ColorMatrixFlag.AltGrays, Color.FromArgb(255, 100, 100, 101), Color.FromArgb(255, 100, 0, 101) },
        { ColorMatrixFlag.AltGrays, Color.FromArgb(255, 101, 100, 100), Color.FromArgb(255, 101, 0, 100) },
        { ColorMatrixFlag.AltGrays, Color.FromArgb(255, 100, 101, 100), Color.FromArgb(255, 100, 0, 100) },
    };

    [Theory]
    [MemberData(nameof(ColorMatrix_GrayDetection_TestData))]
    public void SetColorMatrices_GrayFlags_TreatOnlyEqualChannelsAsGray(ColorMatrixFlag flag, Color source, Color expected)
    {
        // A pixel that differs from gray in a single channel by one level is a color, so the color
        // matrix applies to it instead of being skipped or routed through the gray matrix.
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrices(CreateDropGreenMatrix(), CreateGrayScaleMatrix(), flag);

        Assert.Equal(new Color[] { expected }, RenderPixelsThroughAttributes([source], imageAttr));
    }

    [Fact]
    public void SetColorMatrix_CalledAgain_ReplacesPreviousMatrix()
    {
        // Setting a second matrix replaces the first one instead of combining with it.
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrix(CreateDropGreenMatrix());
        imageAttr.SetColorMatrix(CreateDropRedMatrix());

        Assert.Equal(new Color[] { _actualGreen }, RenderPixelsThroughAttributes([_actualYellow], imageAttr));
    }

    [Fact]
    public void SetColorMatrix_AfterSetColorMatrices_DiscardsGrayMatrix()
    {
        // Replacing the matrices with a single color matrix also drops the earlier gray matrix and its
        // gray handling, so grays go through the new color matrix.
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrices(CreateDropRedMatrix(), CreateGrayScaleMatrix(), ColorMatrixFlag.AltGrays);
        Assert.Equal(
            new Color[] { _actualGreen, s_grayThroughGrayMatrix },
            RenderPixelsThroughAttributes([_actualYellow, s_gray], imageAttr));

        imageAttr.SetColorMatrix(CreateDropGreenMatrix());
        Assert.Equal(
            new Color[] { _expectedRed, s_grayThroughColorMatrix },
            RenderPixelsThroughAttributes([_actualYellow, s_gray], imageAttr));
    }

    [Fact]
    public void ClearColorMatrix_RemovesColorAndGrayMatrices_AndCanBeSetAgain()
    {
        // Clearing removes both the color matrix and the gray matrix, and the matrices can be set
        // again afterwards.
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrices(CreateDropGreenMatrix(), CreateGrayScaleMatrix(), ColorMatrixFlag.AltGrays);
        imageAttr.ClearColorMatrix();
        Assert.Equal(new Color[] { _actualYellow, s_gray }, RenderPixelsThroughAttributes([_actualYellow, s_gray], imageAttr));

        imageAttr.ClearColorMatrix();
        Assert.Equal(new Color[] { _actualYellow, s_gray }, RenderPixelsThroughAttributes([_actualYellow, s_gray], imageAttr));

        imageAttr.SetColorMatrices(CreateDropGreenMatrix(), CreateGrayScaleMatrix(), ColorMatrixFlag.AltGrays);
        Assert.Equal(
            new Color[] { _expectedRed, s_grayThroughGrayMatrix },
            RenderPixelsThroughAttributes([_actualYellow, s_gray], imageAttr));
    }

    [Fact]
    public void SetColorMatrices_CopiesMatrixValues()
    {
        // The attributes keep a copy of both matrices, so changing the ColorMatrix objects afterwards
        // does not change rendering.
        ColorMatrix colorMatrix = CreateDropGreenMatrix();
        ColorMatrix grayMatrix = CreateGrayScaleMatrix();
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrices(colorMatrix, grayMatrix, ColorMatrixFlag.AltGrays);

        colorMatrix.Matrix00 = 0;
        colorMatrix.Matrix11 = 1;
        grayMatrix.Matrix11 = 1;
        grayMatrix.Matrix22 = 1;

        Assert.Equal(
            new Color[] { _expectedRed, s_grayThroughGrayMatrix },
            RenderPixelsThroughAttributes([_actualYellow, s_gray], imageAttr));
    }

    public static TheoryData<ColorMatrixFlag> ColorMatrix_FlagsWithoutAltGrays_TestData =>
    [
        ColorMatrixFlag.Default,
        ColorMatrixFlag.SkipGrays,
    ];

    [Theory]
    [MemberData(nameof(ColorMatrix_FlagsWithoutAltGrays_TestData))]
    public void SetColorMatrices_NullGrayMatrix_BehavesLikeSetColorMatrix(ColorMatrixFlag flag)
    {
        // Without a gray matrix, Default sends grays through the color matrix and SkipGrays leaves
        // them unchanged, exactly like the single-matrix overload.
        Color expectedGray = flag == ColorMatrixFlag.Default ? s_grayThroughColorMatrix : s_gray;

        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrices(CreateDropGreenMatrix(), null, flag);
        Assert.Equal(
            new Color[] { _expectedRed, expectedGray },
            RenderPixelsThroughAttributes([_actualYellow, s_gray], imageAttr));

        using ImageAttributes singleMatrixAttr = new();
        singleMatrixAttr.SetColorMatrix(CreateDropGreenMatrix(), flag);
        Assert.Equal(
            new Color[] { _expectedRed, expectedGray },
            RenderPixelsThroughAttributes([_actualYellow, s_gray], singleMatrixAttr));
    }

    [Fact]
    public void SetColorMatrix_AltGraysWithoutGrayMatrix_KeepsPreviousMatrices()
    {
        // AltGrays needs a gray matrix, so every overload that cannot supply one fails, and the
        // failed call leaves the previously set matrices in effect.
        using ImageAttributes imageAttr = new();
        imageAttr.SetColorMatrices(CreateDropGreenMatrix(), CreateGrayScaleMatrix(), ColorMatrixFlag.AltGrays);

        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetColorMatrix(CreateDropRedMatrix(), ColorMatrixFlag.AltGrays));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            imageAttr.SetColorMatrix(CreateDropRedMatrix(), ColorMatrixFlag.AltGrays, ColorAdjustType.Default));
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetColorMatrices(CreateDropRedMatrix(), null, ColorMatrixFlag.AltGrays));

        Assert.Equal(
            new Color[] { _expectedRed, s_grayThroughGrayMatrix },
            RenderPixelsThroughAttributes([_actualYellow, s_gray], imageAttr));
    }

    private readonly record struct CategoryColors(Color Brush, Color Pen, Color Bitmap, Color Text);

    private static CategoryColors ExpectedFor(
        ColorAdjustType type,
        Color matching,
        Color others,
        ColorAdjustType? secondType = null,
        Color secondColor = default)
    {
        Color For(ColorAdjustType category) =>
            category == type ? matching : category == secondType ? secondColor : others;

        return new(For(ColorAdjustType.Brush), For(ColorAdjustType.Pen), For(ColorAdjustType.Bitmap), For(ColorAdjustType.Text));
    }

    // Draws a row of source pixels through the attributes 1:1 and returns the resulting pixels.
    private static Color[] RenderPixelsThroughAttributes(Color[] colors, ImageAttributes imageAttr)
    {
        using Bitmap source = new(colors.Length, 1, PixelFormat.Format32bppArgb);
        for (int x = 0; x < colors.Length; x++)
        {
            source.SetPixel(x, 0, colors[x]);
        }

        using Bitmap destination = new(colors.Length, 1, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(destination))
        {
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.DrawImage(source, new Rectangle(0, 0, colors.Length, 1), 0, 0, colors.Length, 1, GraphicsUnit.Pixel, imageAttr);
        }

        Color[] result = new Color[colors.Length];
        for (int x = 0; x < colors.Length; x++)
        {
            result[x] = destination.GetPixel(x, 0);
        }

        return result;
    }

    // Records a brush fill, a pen stroke, a bitmap and a GDI+ string of the same color in separate cells
    // of an EMF+ metafile, so that playback through ImageAttributes exercises each adjustment type.
    private static Metafile CreateCategoryMetafile(Color color)
    {
        Metafile metafile = CreateMetafile(CategoryCellSize * 4, EmfType.EmfPlusOnly);
        using (Graphics recording = Graphics.FromImage(metafile))
        using (SolidBrush brush = new(color))
        using (Pen pen = new(color, CategoryCellSize))
        using (Bitmap image = new(CategoryCellSize, CategoryCellSize, PixelFormat.Format32bppArgb))
        {
            using (Graphics imageGraphics = Graphics.FromImage(image))
            {
                imageGraphics.Clear(color);
            }

            recording.FillRectangle(brush, 0, 0, CategoryCellSize, CategoryCellSize);
            recording.DrawLine(pen, CategoryCellSize, CategoryCellSize / 2, CategoryCellSize * 2, CategoryCellSize / 2);
            recording.DrawImage(
                image,
                new Rectangle(CategoryCellSize * 2, 0, CategoryCellSize, CategoryCellSize),
                0,
                0,
                CategoryCellSize,
                CategoryCellSize,
                GraphicsUnit.Pixel);
            DrawAliasedText(recording, brush, CategoryCellSize * 3);
        }

        return metafile;
    }

    // Records aliased text in a GDI-only metafile, where it is stored as a GDI text record that is
    // adjusted by the text adjustment type.
    private static Metafile CreateGdiTextMetafile(Color color)
    {
        Metafile metafile = CreateMetafile(CategoryCellSize, EmfType.EmfOnly);
        using (Graphics recording = Graphics.FromImage(metafile))
        using (SolidBrush brush = new(color))
        {
            DrawAliasedText(recording, brush, 0);
        }

        return metafile;
    }

    private static Metafile CreateMetafile(int width, EmfType emfType)
    {
        using Bitmap reference = new(width, CategoryCellSize);
        using Graphics referenceGraphics = Graphics.FromImage(reference);
        IntPtr hdc = referenceGraphics.GetHdc();
        try
        {
            return new Metafile(hdc, new Rectangle(0, 0, width, CategoryCellSize), MetafileFrameUnit.Pixel, emfType);
        }
        finally
        {
            referenceGraphics.ReleaseHdc(hdc);
        }
    }

    // Aliased text keeps every glyph pixel at the exact brush color, so the result can be compared exactly.
    private static void DrawAliasedText(Graphics graphics, Brush brush, int x)
    {
        using Font font = new(FontFamily.GenericSansSerif, 32, FontStyle.Bold, GraphicsUnit.Pixel);
        graphics.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
        graphics.DrawString("H", font, brush, x, 0);
    }

    // Plays both metafiles through the attributes onto white and checks every cell. The EMF+ string is
    // expected to follow the brush type and the GDI text record the text type.
    private static void AssertCategoryColors(Color source, ImageAttributes imageAttr, CategoryColors expected)
    {
        using Metafile categoryMetafile = CreateCategoryMetafile(source);
        using Bitmap categories = PlayMetafile(categoryMetafile, CategoryCellSize * 4, imageAttr);
        int center = CategoryCellSize / 2;
        Assert.Equal(expected.Brush, categories.GetPixel(center, center));
        Assert.Equal(expected.Pen, categories.GetPixel(CategoryCellSize + center, center));
        Assert.Equal(expected.Bitmap, categories.GetPixel(CategoryCellSize * 2 + center, center));
        Assert.Equal(expected.Brush, SingleGlyphColor(categories, CategoryCellSize * 3));

        using Metafile textMetafile = CreateGdiTextMetafile(source);
        using Bitmap text = PlayMetafile(textMetafile, CategoryCellSize, imageAttr);
        Assert.Equal(expected.Text, SingleGlyphColor(text, 0));
    }

    private static Bitmap PlayMetafile(Metafile metafile, int width, ImageAttributes imageAttr)
    {
        Bitmap target = new(width, CategoryCellSize, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(target);
        graphics.Clear(Color.White);
        graphics.DrawImage(metafile, new Rectangle(0, 0, width, CategoryCellSize), 0, 0, width, CategoryCellSize, GraphicsUnit.Pixel, imageAttr);
        return target;
    }

    // Returns the only non-white color in the text cell, failing if the glyph is missing or not uniform.
    private static Color SingleGlyphColor(Bitmap bitmap, int left)
    {
        HashSet<Color> colors = [];
        for (int y = 0; y < CategoryCellSize; y++)
        {
            for (int x = left; x < left + CategoryCellSize; x++)
            {
                Color pixel = bitmap.GetPixel(x, y);
                if (pixel.ToArgb() != Color.White.ToArgb())
                {
                    colors.Add(pixel);
                }
            }
        }

        return Assert.Single(colors);
    }
}
