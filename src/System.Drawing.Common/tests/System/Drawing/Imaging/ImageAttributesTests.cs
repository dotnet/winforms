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
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace System.Drawing.Imaging.Tests;

public partial class ImageAttributesTests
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
        // A new instance owns a native attributes object until it is disposed.
        ImageAttributes imageAttr = new();
        Assert.NotEqual(nint.Zero, NativeHandle(imageAttr));

        imageAttr.Dispose();
        Assert.Equal(nint.Zero, NativeHandle(imageAttr));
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
    public void Clone_PreservesIndependentPerTypeState()
    {
        // A clone copies the default, bitmap, brush, pen and text adjustments, and later changes to either
        // instance (or disposing the original) never leak into the other one.
        Color blue = Color.FromArgb(255, 0, 0, 255);
        using Metafile metafile = CreatePerTypeMetafile();
        using Metafile textMetafile = CreateTextMetafile();
        using ImageAttributes original = new();
        original.SetRemapTable(_yellowToRedColorMap);
        original.SetBrushRemapTable(new ColorMap { OldColor = _actualYellow, NewColor = blue });
        original.SetNoOp(ColorAdjustType.Pen);
        original.SetRemapTable([new ColorMap { OldColor = _actualYellow, NewColor = _actualGreen }], ColorAdjustType.Text);

        // Brush, pen and text use their own settings; the bitmap falls back to the default remap.
        AssertPerType(metafile, original, blue, _actualYellow, _expectedRed);
        AssertText(textMetafile, original, _actualGreen);

        ImageAttributes clone = Assert.IsAssignableFrom<ImageAttributes>(original.Clone());
        try
        {
            Assert.NotEqual(NativeHandle(original), NativeHandle(clone));
            AssertPerType(metafile, clone, blue, _actualYellow, _expectedRed);
            AssertText(textMetafile, clone, _actualGreen);

            original.ClearRemapTable();
            original.SetBrushRemapTable(new ColorMap { OldColor = _actualYellow, NewColor = _actualGreen });
            original.SetRemapTable([new ColorMap { OldColor = _actualYellow, NewColor = blue }], ColorAdjustType.Text);
            AssertPerType(metafile, original, _actualGreen, _actualYellow, _actualYellow);
            AssertText(textMetafile, original, blue);
            AssertPerType(metafile, clone, blue, _actualYellow, _expectedRed);
            AssertText(textMetafile, clone, _actualGreen);

            // Clearing the text remap leaves text unadjusted even though the default remap still applies to bitmaps.
            clone.ClearRemapTable(ColorAdjustType.Text);
            AssertPerType(metafile, clone, blue, _actualYellow, _expectedRed);
            AssertText(textMetafile, clone, _actualYellow);

            clone.SetRemapTable([new ColorMap { OldColor = _actualYellow, NewColor = _actualGreen }], ColorAdjustType.Bitmap);
            AssertPerType(metafile, clone, blue, _actualYellow, _actualGreen);
            AssertText(textMetafile, clone, _actualYellow);
            AssertPerType(metafile, original, _actualGreen, _actualYellow, _actualYellow);
            AssertText(textMetafile, original, blue);

            original.Dispose();
            AssertPerType(metafile, clone, blue, _actualYellow, _actualGreen);
            AssertText(textMetafile, clone, _actualYellow);

            // An explicit bitmap or text override (not just the default fallback) is copied and stays independent.
            Color magenta = Color.FromArgb(255, 255, 0, 255);
            clone.SetRemapTable([new ColorMap { OldColor = _actualYellow, NewColor = magenta }], ColorAdjustType.Text);
            using ImageAttributes secondClone = Assert.IsAssignableFrom<ImageAttributes>(clone.Clone());
            AssertPerType(metafile, secondClone, blue, _actualYellow, _actualGreen);
            AssertText(textMetafile, secondClone, magenta);

            clone.SetRemapTable([new ColorMap { OldColor = _actualYellow, NewColor = blue }], ColorAdjustType.Bitmap);
            AssertPerType(metafile, clone, blue, _actualYellow, blue);
            AssertText(textMetafile, clone, magenta);

            clone.SetRemapTable(_yellowToRedColorMap, ColorAdjustType.Text);
            AssertPerType(metafile, clone, blue, _actualYellow, blue);
            AssertText(textMetafile, clone, _expectedRed);
            AssertPerType(metafile, secondClone, blue, _actualYellow, _actualGreen);
            AssertText(textMetafile, secondClone, magenta);
        }
        finally
        {
            clone.Dispose();
        }
    }

    [Fact]
    public void Clone_OfDefaultAttributes_IsDefaultAndIndependent()
    {
        // Cloning untouched attributes yields another no-adjustment pipeline, and adjusting the clone
        // leaves the original pipeline untouched.
        using Metafile metafile = CreatePerTypeMetafile();
        using Metafile textMetafile = CreateTextMetafile();
        using ImageAttributes original = new();
        using ImageAttributes clone = Assert.IsAssignableFrom<ImageAttributes>(original.Clone());
        AssertPerType(metafile, clone, _actualYellow, _actualYellow, _actualYellow);
        AssertText(textMetafile, clone, _actualYellow);

        clone.SetRemapTable(_yellowToRedColorMap);
        AssertPerType(metafile, clone, _expectedRed, _expectedRed, _expectedRed);
        AssertText(textMetafile, clone, _expectedRed);
        AssertPerType(metafile, original, _actualYellow, _actualYellow, _actualYellow);
        AssertText(textMetafile, original, _actualYellow);
    }

    [Fact]
    public void Dispose_Repeated_ClearsNativePointerAndIsHarmless()
    {
        // Disposing more than once is harmless and leaves the native pointer cleared, and disposing a
        // clone repeatedly does not release or alter the instance it was cloned from.
        using Bitmap bitmap = new(_rectangle.Width, _rectangle.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using ImageAttributes original = new();
        original.SetColorMatrix(_greenComponentToZeroColorMatrix);
        nint originalHandle = NativeHandle(original);

        ImageAttributes clone = (ImageAttributes)original.Clone();
        Assert.NotEqual(nint.Zero, NativeHandle(clone));

        clone.Dispose();
        Assert.Equal(nint.Zero, NativeHandle(clone));
        clone.Dispose();
        clone.Dispose();
        Assert.Equal(nint.Zero, NativeHandle(clone));
        AssertExtensions.Throws<ArgumentException>(null, clone.Clone);

        Assert.Equal(originalHandle, NativeHandle(original));
        bitmap.SetPixel(0, 0, _actualYellow);
        graphics.DrawImage(bitmap, _rectangle, _rectangle.X, _rectangle.Y, _rectangle.Width, _rectangle.Height, GraphicsUnit.Pixel, original);
        Assert.Equal(_expectedRed, bitmap.GetPixel(0, 0));

        original.Dispose();
        original.Dispose();
        Assert.Equal(nint.Zero, NativeHandle(original));
    }

    [Fact]
    public void DefaultAttributes_DrawImage_LeavesPixelsUnchanged()
    {
        // Untouched attributes apply no color adjustment: bitmaps, brushes, pens and text render exactly
        // as they would without attributes, including translucent and fully transparent pixels.
        Color[] colors =
        [
            _actualYellow,
            _actualGreen,
            Color.FromArgb(255, 12, 34, 56),
            Color.FromArgb(255, 255, 255, 255),
            Color.FromArgb(255, 0, 0, 0),
            Color.FromArgb(128, 200, 100, 50),
            Color.FromArgb(0, 0, 0, 0),
        ];

        using Bitmap source = new(colors.Length, 1, PixelFormat.Format32bppArgb);
        for (int x = 0; x < colors.Length; x++)
        {
            source.SetPixel(x, 0, colors[x]);
        }

        using ImageAttributes imageAttr = new();
        Color[] withAttributes = DrawCopy(source, imageAttr);
        Color[] withoutAttributes = DrawCopy(source, null);

        Assert.Equal(withoutAttributes, withAttributes);
        for (int x = 0; x < colors.Length; x++)
        {
            if (colors[x].A == 255)
            {
                Assert.Equal(colors[x], withAttributes[x]);
            }
        }

        // The destination starts as an opaque sentinel, so these prove the source alpha was copied.
        Assert.Equal(128, withAttributes[5].A);
        Assert.Equal(0, withAttributes[6].A);

        using Metafile metafile = CreatePerTypeMetafile();
        AssertPerType(metafile, imageAttr, _actualYellow, _actualYellow, _actualYellow);

        using Metafile textMetafile = CreateTextMetafile();
        AssertText(textMetafile, imageAttr, _actualYellow);
    }

    private static unsafe nint NativeHandle(ImageAttributes imageAttr) => (nint)imageAttr._nativeImageAttributes;

    private static Color[] DrawCopy(Bitmap source, ImageAttributes imageAttr)
    {
        using Bitmap destination = new(source.Width, source.Height, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(destination))
        {
            graphics.Clear(Color.Magenta);
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.DrawImage(
                source,
                new Rectangle(0, 0, source.Width, source.Height),
                0,
                0,
                source.Width,
                source.Height,
                GraphicsUnit.Pixel,
                imageAttr);
        }

        Color[] pixels = new Color[source.Width];
        for (int x = 0; x < pixels.Length; x++)
        {
            pixels[x] = destination.GetPixel(x, 0);
        }

        return pixels;
    }

    // Records a yellow brush fill, a yellow pen stroke and a yellow bitmap side by side so that playback
    // through ImageAttributes exercises the brush, pen and bitmap adjustment types separately.
    private Metafile CreatePerTypeMetafile()
    {
        using Bitmap reference = new(60, 20);
        using Graphics referenceGraphics = Graphics.FromImage(reference);
        IntPtr hdc = referenceGraphics.GetHdc();
        Metafile metafile;
        try
        {
            metafile = new Metafile(hdc, new Rectangle(0, 0, 60, 20), MetafileFrameUnit.Pixel, EmfType.EmfPlusOnly);
        }
        finally
        {
            referenceGraphics.ReleaseHdc(hdc);
        }

        using (Graphics recording = Graphics.FromImage(metafile))
        using (SolidBrush brush = new(_actualYellow))
        using (Pen pen = new(_actualYellow, 20))
        using (Bitmap image = new(20, 20, PixelFormat.Format32bppArgb))
        {
            using (Graphics imageGraphics = Graphics.FromImage(image))
            {
                imageGraphics.Clear(_actualYellow);
            }

            recording.FillRectangle(brush, 0, 0, 20, 20);
            recording.DrawLine(pen, 20, 10, 40, 10);
            recording.DrawImage(image, new Rectangle(40, 0, 20, 20), 0, 0, 20, 20, GraphicsUnit.Pixel);
        }

        return metafile;
    }

    // Plays the metafile through the attributes and checks the brush, pen and bitmap region centers.
    private static void AssertPerType(Metafile metafile, ImageAttributes imageAttr, Color brush, Color pen, Color bitmap)
    {
        using Bitmap target = new(60, 20, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(target))
        {
            graphics.Clear(Color.White);
            graphics.DrawImage(metafile, new Rectangle(0, 0, 60, 20), 0, 0, 60, 20, GraphicsUnit.Pixel, imageAttr);
        }

        Assert.Equal(brush, target.GetPixel(10, 10));
        Assert.Equal(pen, target.GetPixel(30, 10));
        Assert.Equal(bitmap, target.GetPixel(50, 10));
    }

    // Records yellow aliased text in an EMF-only metafile. GDI+ applies the text adjustment type when it
    // plays back GDI text records (EMF+ text records use the brush adjustment instead), and aliased
    // glyphs make every text pixel the exact text color regardless of the glyph shapes.
    private Metafile CreateTextMetafile()
    {
        using Bitmap reference = new(60, 40);
        using Graphics referenceGraphics = Graphics.FromImage(reference);
        IntPtr hdc = referenceGraphics.GetHdc();
        Metafile metafile;
        try
        {
            metafile = new Metafile(hdc, new Rectangle(0, 0, 60, 40), MetafileFrameUnit.Pixel, EmfType.EmfOnly);
        }
        finally
        {
            referenceGraphics.ReleaseHdc(hdc);
        }

        using (Graphics recording = Graphics.FromImage(metafile))
        using (SolidBrush brush = new(_actualYellow))
        using (Font font = new(FontFamily.GenericSansSerif, 24, FontStyle.Bold, GraphicsUnit.Pixel))
        {
            recording.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
            recording.DrawString("MW", font, brush, 0, 0);
        }

        return metafile;
    }

    // Plays the text metafile with and without the attributes and checks that exactly the glyph pixels of the
    // unadjusted rendering take the expected color while the background stays white.
    private static void AssertText(Metafile metafile, ImageAttributes imageAttr, Color expected)
    {
        using Bitmap baseline = RenderText(metafile, null);
        using Bitmap target = RenderText(metafile, imageAttr);
        int white = Color.White.ToArgb();
        int glyphPixels = 0;
        for (int y = 0; y < target.Height; y++)
        {
            for (int x = 0; x < target.Width; x++)
            {
                int baselineArgb = baseline.GetPixel(x, y).ToArgb();
                if (baselineArgb != white)
                {
                    glyphPixels++;
                }

                Assert.Equal(baselineArgb == white ? white : expected.ToArgb(), target.GetPixel(x, y).ToArgb());
            }
        }

        Assert.True(glyphPixels > 0);
    }

    private static Bitmap RenderText(Metafile metafile, ImageAttributes imageAttr)
    {
        Bitmap target = new(60, 40, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(target);
        graphics.Clear(Color.White);
        graphics.DrawImage(metafile, new Rectangle(0, 0, 60, 40), 0, 0, 60, 40, GraphicsUnit.Pixel, imageAttr);
        return target;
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

    public static TheoryData<ColorMatrixFlag> ColorMatrixFlag_InvalidFlags_TestData =>
    [
        ColorMatrixFlag.Default - 1,
        ColorMatrixFlag.AltGrays,
        ColorMatrixFlag.AltGrays + 1,
        (ColorMatrixFlag)int.MinValue,
        (ColorMatrixFlag)int.MaxValue,
    ];

    [Theory]
    [MemberData(nameof(ColorMatrixFlag_InvalidFlags_TestData))]
    public void SetColorMatrix_InvalidFlags_ThrowsArgumentException(ColorMatrixFlag flag)
    {
        // Out-of-range flags fail, and so does AltGrays because the single-matrix overloads cannot
        // supply the gray matrix it requires.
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

    [Theory]
    [InlineData(WrapMode.Tile)]
    [InlineData(WrapMode.TileFlipX)]
    [InlineData(WrapMode.TileFlipY)]
    [InlineData(WrapMode.TileFlipXY)]
    [InlineData(WrapMode.Clamp)]
    public void SetWrapMode_NamedModes_AreConsumedByTextureBrush(WrapMode mode)
    {
        // Each overload transfers the requested mode to a brush using these attributes.
        using Bitmap bitmap = new(2, 2);
        using ImageAttributes defaultColor = new();
        using ImageAttributes explicitColor = new();
        using ImageAttributes clampFalse = new();
        using ImageAttributes clampTrue = new();
        WrapMode initialMode = mode == WrapMode.TileFlipX ? WrapMode.TileFlipY : WrapMode.TileFlipX;
        defaultColor.SetWrapMode(initialMode);
        explicitColor.SetWrapMode(initialMode);
        clampFalse.SetWrapMode(initialMode);
        clampTrue.SetWrapMode(initialMode);
        defaultColor.SetWrapMode(mode);
        explicitColor.SetWrapMode(mode, Color.Red);
        clampFalse.SetWrapMode(mode, Color.Red, false);
        clampTrue.SetWrapMode(mode, Color.Red, true);
        using TextureBrush brushDefault = new(bitmap, new Rectangle(0, 0, 2, 2), defaultColor);
        using TextureBrush brushColor = new(bitmap, new Rectangle(0, 0, 2, 2), explicitColor);
        using TextureBrush brushFalse = new(bitmap, new Rectangle(0, 0, 2, 2), clampFalse);
        using TextureBrush brushTrue = new(bitmap, new Rectangle(0, 0, 2, 2), clampTrue);
        Assert.Equal(mode, brushDefault.WrapMode);
        Assert.Equal(mode, brushColor.WrapMode);
        Assert.Equal(mode, brushFalse.WrapMode);
        Assert.Equal(mode, brushTrue.WrapMode);
    }

    [Theory]
    [InlineData((WrapMode)(-1))]
    [InlineData((WrapMode)5)]
    [InlineData((WrapMode)int.MinValue)]
    [InlineData((WrapMode)int.MaxValue)]
    public void SetWrapMode_UndefinedMode_IsAccepted(WrapMode mode)
    {
        // Unlike the brush setters, GDI+ accepts undefined modes in these overloads.
        using ImageAttributes attributes = new();
        attributes.SetWrapMode(mode);
        attributes.SetWrapMode(mode, Color.Red);
        attributes.SetWrapMode(mode, Color.Red, true);
        attributes.SetWrapMode(mode, Color.Red, false);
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
