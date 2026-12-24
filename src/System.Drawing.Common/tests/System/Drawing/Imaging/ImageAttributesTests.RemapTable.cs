// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;

namespace System.Drawing.Imaging.Tests;

public partial class ImageAttributesTests
{
    public enum RemapTableOverload
    {
        Array,
        ArrayWithType,
        Span,
        TupleSpan,
        SpanWithType,
        TupleSpanWithType,
        BrushArray,
        BrushSpan,
        BrushTupleSpan
    }

    private static readonly Color s_remapYellow = Color.FromArgb(255, 255, 255, 0);
    private static readonly Color s_remapRed = Color.FromArgb(255, 255, 0, 0);
    private static readonly Color s_remapBlue = Color.FromArgb(255, 0, 0, 255);
    private static readonly Color s_remapGreen = Color.FromArgb(255, 0, 255, 0);
    private static readonly Color s_remapTransparent = Color.FromArgb(0, 0, 0, 0);

    private static ColorMap[] CreateRemapTable(params ReadOnlySpan<(Color OldColor, Color NewColor)> pairs)
    {
        ColorMap[] map = new ColorMap[pairs.Length];
        for (int i = 0; i < pairs.Length; i++)
        {
            map[i] = new() { OldColor = pairs[i].OldColor, NewColor = pairs[i].NewColor };
        }

        return map;
    }

    private static void ApplyRemapTable(ImageAttributes imageAttr, RemapTableOverload overload, ColorAdjustType type, ColorMap[] map)
    {
        switch (overload)
        {
            case RemapTableOverload.Array:
                imageAttr.SetRemapTable(map);
                break;
            case RemapTableOverload.ArrayWithType:
                imageAttr.SetRemapTable(map, type);
                break;
            case RemapTableOverload.Span:
                imageAttr.SetRemapTable((ReadOnlySpan<ColorMap>)map);
                break;
            case RemapTableOverload.TupleSpan:
                imageAttr.SetRemapTable(ToPairs(map));
                break;
            case RemapTableOverload.SpanWithType:
                imageAttr.SetRemapTable(type, (ReadOnlySpan<ColorMap>)map);
                break;
            case RemapTableOverload.TupleSpanWithType:
                imageAttr.SetRemapTable(type, ToPairs(map));
                break;
            case RemapTableOverload.BrushArray:
                imageAttr.SetBrushRemapTable(map);
                break;
            case RemapTableOverload.BrushSpan:
                imageAttr.SetBrushRemapTable((ReadOnlySpan<ColorMap>)map);
                break;
            case RemapTableOverload.BrushTupleSpan:
                imageAttr.SetBrushRemapTable(ToPairs(map));
                break;
        }

        static ReadOnlySpan<(Color OldColor, Color NewColor)> ToPairs(ColorMap[] map) =>
            Array.ConvertAll(map, entry => (entry.OldColor, entry.NewColor));
    }

    private static Color DrawRemappedImagePixel(Color source, ImageAttributes imageAttr)
    {
        using Bitmap sourceBitmap = new(4, 4);
        for (int y = 0; y < sourceBitmap.Height; y++)
        {
            for (int x = 0; x < sourceBitmap.Width; x++)
            {
                sourceBitmap.SetPixel(x, y, source);
            }
        }

        using Bitmap destinationBitmap = new(4, 4);
        using Graphics graphics = Graphics.FromImage(destinationBitmap);
        graphics.Clear(Color.Magenta);
        graphics.CompositingMode = CompositingMode.SourceCopy;
        graphics.DrawImage(sourceBitmap, new Rectangle(0, 0, 4, 4), 0, 0, 4, 4, GraphicsUnit.Pixel, imageAttr);
        return destinationBitmap.GetPixel(1, 1);
    }

    private static Color DrawRemappedBrushPixel(Color brushColor, ImageAttributes imageAttr)
    {
        // Brush remap tables apply to brush records played back from a metafile, so record a solid fill
        // and draw the metafile with the attributes.
        using Bitmap referenceBitmap = new(16, 16);
        using Graphics referenceGraphics = Graphics.FromImage(referenceBitmap);
        IntPtr referenceHdc = referenceGraphics.GetHdc();
        Metafile metafile;
        try
        {
            metafile = new(referenceHdc, new Rectangle(0, 0, 16, 16), MetafileFrameUnit.Pixel, EmfType.EmfPlusOnly);
        }
        finally
        {
            referenceGraphics.ReleaseHdc();
        }

        using (metafile)
        {
            using (Graphics recorder = Graphics.FromImage(metafile))
            using (SolidBrush brush = new(brushColor))
            {
                recorder.FillRectangle(brush, 0, 0, 16, 16);
            }

            using Bitmap destinationBitmap = new(16, 16);
            using Graphics graphics = Graphics.FromImage(destinationBitmap);
            graphics.DrawImage(metafile, new Rectangle(0, 0, 16, 16), 0, 0, 16, 16, GraphicsUnit.Pixel, imageAttr);
            return destinationBitmap.GetPixel(8, 8);
        }
    }

    public static IEnumerable<TheoryDataRow<RemapTableOverload, ColorAdjustType>> SetRemapTable_ImageOverloads_TestData()
    {
        yield return new(RemapTableOverload.Array, ColorAdjustType.Default);
        yield return new(RemapTableOverload.Span, ColorAdjustType.Default);
        yield return new(RemapTableOverload.TupleSpan, ColorAdjustType.Default);
        yield return new(RemapTableOverload.ArrayWithType, ColorAdjustType.Default);
        yield return new(RemapTableOverload.ArrayWithType, ColorAdjustType.Bitmap);
        yield return new(RemapTableOverload.SpanWithType, ColorAdjustType.Default);
        yield return new(RemapTableOverload.SpanWithType, ColorAdjustType.Bitmap);
        yield return new(RemapTableOverload.TupleSpanWithType, ColorAdjustType.Default);
        yield return new(RemapTableOverload.TupleSpanWithType, ColorAdjustType.Bitmap);
    }

    [Theory]
    [MemberData(nameof(SetRemapTable_ImageOverloads_TestData))]
    public void SetRemapTable_ImageOverloads_RemapExactArgbValues(RemapTableOverload overload, ColorAdjustType type)
    {
        // Every array and span overload that targets images remaps each listed color to exactly its new ARGB
        // value in a single pass (yellow becomes red, not blue), matching and replacing alpha too, while colors
        // that differ from a table entry in any one channel are left untouched. Targets are opaque or fully
        // transparent because GDI+ rounds other alpha values when blending through premultiplied alpha.
        Color semiTransparentSource = Color.FromArgb(128, 10, 20, 30);
        Color semiTransparentTarget = Color.FromArgb(255, 200, 100, 50);
        ColorMap[] map = CreateRemapTable(
            (s_remapYellow, s_remapRed),
            (s_remapRed, s_remapBlue),
            (s_remapGreen, s_remapTransparent),
            (semiTransparentSource, semiTransparentTarget));

        using ImageAttributes imageAttr = new();
        ApplyRemapTable(imageAttr, overload, type, map);

        Assert.Equal(s_remapRed, DrawRemappedImagePixel(s_remapYellow, imageAttr));
        Assert.Equal(s_remapBlue, DrawRemappedImagePixel(s_remapRed, imageAttr));
        Assert.Equal(s_remapTransparent, DrawRemappedImagePixel(s_remapGreen, imageAttr));
        Assert.Equal(semiTransparentTarget, DrawRemappedImagePixel(semiTransparentSource, imageAttr));

        Color nearYellow = Color.FromArgb(255, 255, 254, 0);
        Color translucentYellow = Color.FromArgb(128, 255, 255, 0);
        Assert.Equal(nearYellow, DrawRemappedImagePixel(nearYellow, imageAttr));
        Assert.Equal(translucentYellow, DrawRemappedImagePixel(translucentYellow, imageAttr));
        Assert.Equal(s_remapBlue, DrawRemappedImagePixel(s_remapBlue, imageAttr));
    }

    public static IEnumerable<TheoryDataRow<RemapTableOverload, ColorAdjustType, bool>> SetRemapTable_BrushOverloads_TestData()
    {
        yield return new(RemapTableOverload.BrushArray, ColorAdjustType.Brush, false);
        yield return new(RemapTableOverload.BrushSpan, ColorAdjustType.Brush, false);
        yield return new(RemapTableOverload.BrushTupleSpan, ColorAdjustType.Brush, false);
        yield return new(RemapTableOverload.ArrayWithType, ColorAdjustType.Brush, false);
        yield return new(RemapTableOverload.SpanWithType, ColorAdjustType.Brush, false);
        yield return new(RemapTableOverload.TupleSpanWithType, ColorAdjustType.Brush, false);
        yield return new(RemapTableOverload.Array, ColorAdjustType.Default, true);
        yield return new(RemapTableOverload.Span, ColorAdjustType.Default, true);
        yield return new(RemapTableOverload.TupleSpan, ColorAdjustType.Default, true);
    }

    [Theory]
    [MemberData(nameof(SetRemapTable_BrushOverloads_TestData))]
    public void SetRemapTable_BrushOverloads_RemapBrushColors(RemapTableOverload overload, ColorAdjustType type, bool remapsImages)
    {
        // Brush remap tables, set through any brush overload or the Brush category, remap every listed brush
        // color exactly and leave other brush colors alone. Only the Default category also remaps images.
        ColorMap[] map = CreateRemapTable((s_remapYellow, s_remapRed), (s_remapRed, s_remapBlue));

        using ImageAttributes imageAttr = new();
        ApplyRemapTable(imageAttr, overload, type, map);

        Assert.Equal(s_remapRed, DrawRemappedBrushPixel(s_remapYellow, imageAttr));
        Assert.Equal(s_remapBlue, DrawRemappedBrushPixel(s_remapRed, imageAttr));
        Assert.Equal(s_remapGreen, DrawRemappedBrushPixel(s_remapGreen, imageAttr));
        Assert.Equal(remapsImages ? s_remapRed : s_remapYellow, DrawRemappedImagePixel(s_remapYellow, imageAttr));
    }

    public static IEnumerable<TheoryDataRow<RemapTableOverload>> SetRemapTable_LargeMap_TestData()
    {
        yield return new(RemapTableOverload.Array);
        yield return new(RemapTableOverload.Span);
        yield return new(RemapTableOverload.TupleSpan);
    }

    [Theory]
    [MemberData(nameof(SetRemapTable_LargeMap_TestData))]
    public void SetRemapTable_MapLargerThanStackBuffer_RemapsEveryEntry(RemapTableOverload overload)
    {
        // Tables with more entries than fit in the internal stack buffer are still passed through in full,
        // so the first, the boundary and the last entries are all applied.
        const int EntryCount = 40;
        ColorMap[] map = new ColorMap[EntryCount];
        for (int i = 0; i < EntryCount; i++)
        {
            map[i] = new() { OldColor = Color.FromArgb(255, i, 10, 20), NewColor = Color.FromArgb(255, 20, 10, 100 + i) };
        }

        using ImageAttributes imageAttr = new();
        ApplyRemapTable(imageAttr, overload, ColorAdjustType.Default, map);

        foreach (int i in (int[])[0, 31, 32, EntryCount - 1])
        {
            Assert.Equal(map[i].NewColor, DrawRemappedImagePixel(map[i].OldColor, imageAttr));
        }
    }

    public static IEnumerable<TheoryDataRow<RemapTableOverload>> RemapTableOverload_TestData()
    {
        foreach (RemapTableOverload overload in Enum.GetValues<RemapTableOverload>())
        {
            yield return new(overload);
        }
    }

    [Theory]
    [MemberData(nameof(RemapTableOverload_TestData))]
    public void SetRemapTable_EmptyMap_ThrowsArgumentExceptionAndKeepsPreviousTable(RemapTableOverload overload)
    {
        // An empty table is rejected by every overload, and the rejected call leaves the previously set image
        // and brush tables in effect.
        using ImageAttributes imageAttr = new();
        imageAttr.SetRemapTable(_yellowToRedColorMap);
        imageAttr.SetBrushRemapTable((s_remapYellow, s_remapBlue));

        AssertExtensions.Throws<ArgumentException>(null, () => ApplyRemapTable(imageAttr, overload, ColorAdjustType.Default, []));

        Assert.Equal(s_remapRed, DrawRemappedImagePixel(s_remapYellow, imageAttr));
        Assert.Equal(s_remapBlue, DrawRemappedBrushPixel(s_remapYellow, imageAttr));
    }

    [Fact]
    public void SetRemapTable_NullArray_ThrowsArgumentNullException()
    {
        // The array overloads without an adjustment type, for images and for brushes, reject a null table.
        using ImageAttributes imageAttr = new();
        Assert.Throws<ArgumentNullException>("map", () => imageAttr.SetRemapTable((ColorMap[])null));
        Assert.Throws<ArgumentNullException>("map", () => imageAttr.SetBrushRemapTable((ColorMap[])null));
    }

    public static IEnumerable<TheoryDataRow<RemapTableOverload>> SetRemapTable_NullEntry_TestData()
    {
        yield return new(RemapTableOverload.Array);
        yield return new(RemapTableOverload.Span);
        yield return new(RemapTableOverload.SpanWithType);
        yield return new(RemapTableOverload.BrushArray);
        yield return new(RemapTableOverload.BrushSpan);
    }

    [Theory]
    [MemberData(nameof(SetRemapTable_NullEntry_TestData))]
    public void SetRemapTable_NullEntry_ThrowsNullReferenceException(RemapTableOverload overload)
    {
        // A null ColorMap entry fails while the table is being read, before anything is sent to GDI+.
        using ImageAttributes imageAttr = new();
        Assert.Throws<NullReferenceException>(() => ApplyRemapTable(imageAttr, overload, ColorAdjustType.Default, [null]));
    }

    public static IEnumerable<TheoryDataRow<RemapTableOverload, ColorAdjustType>> SetRemapTable_SpanInvalidTypes_TestData()
    {
        foreach (TheoryDataRow<ColorAdjustType> row in ColorAdjustType_InvalidTypes_TestData())
        {
            yield return new(RemapTableOverload.SpanWithType, row.Data);
            yield return new(RemapTableOverload.TupleSpanWithType, row.Data);
        }
    }

    [Theory]
    [MemberData(nameof(SetRemapTable_SpanInvalidTypes_TestData))]
    public void SetRemapTable_SpanInvalidTypes_ThrowsArgumentException(RemapTableOverload overload, ColorAdjustType type)
    {
        // The span overloads reject adjustment types outside the valid categories.
        using ImageAttributes imageAttr = new();
        AssertExtensions.Throws<ArgumentException>(null, () => ApplyRemapTable(imageAttr, overload, type, _yellowToRedColorMap));
    }

    [Fact]
    public void SetRemapTable_Disposed_SpanAndBrushOverloadsThrowArgumentException()
    {
        // After disposal every span and brush overload, and clearing the brush table, report an invalid object.
        ImageAttributes imageAttr = new();
        imageAttr.Dispose();

        foreach (RemapTableOverload overload in Enum.GetValues<RemapTableOverload>())
        {
            AssertExtensions.Throws<ArgumentException>(null, () => ApplyRemapTable(imageAttr, overload, ColorAdjustType.Default, _yellowToRedColorMap));
        }

        AssertExtensions.Throws<ArgumentException>(null, imageAttr.ClearBrushRemapTable);
    }

    [Fact]
    public void ClearRemapTable_BrushAndBitmapCategories_ClearIndependently()
    {
        // Clearing the brush table restores original brush colors without touching the image table, and
        // clearing the Bitmap table restores original image colors without touching the brush table.
        using ImageAttributes imageAttr = new();
        imageAttr.SetRemapTable(ColorAdjustType.Bitmap, (s_remapYellow, s_remapRed));
        imageAttr.SetBrushRemapTable((s_remapYellow, s_remapBlue));
        Assert.Equal(s_remapRed, DrawRemappedImagePixel(s_remapYellow, imageAttr));
        Assert.Equal(s_remapBlue, DrawRemappedBrushPixel(s_remapYellow, imageAttr));

        imageAttr.ClearBrushRemapTable();
        Assert.Equal(s_remapRed, DrawRemappedImagePixel(s_remapYellow, imageAttr));
        Assert.Equal(s_remapYellow, DrawRemappedBrushPixel(s_remapYellow, imageAttr));

        imageAttr.SetBrushRemapTable((s_remapYellow, s_remapBlue));
        imageAttr.ClearRemapTable(ColorAdjustType.Bitmap);
        Assert.Equal(s_remapYellow, DrawRemappedImagePixel(s_remapYellow, imageAttr));
        Assert.Equal(s_remapBlue, DrawRemappedBrushPixel(s_remapYellow, imageAttr));
    }

    [Fact]
    public void SetBrushRemapTable_OverridesDefaultTableForBrushes()
    {
        // A brush table takes precedence over the Default table for brushes while images keep using the Default
        // table. Setting the brush table again replaces the previous brush table instead of merging with it.
        using ImageAttributes imageAttr = new();
        imageAttr.SetRemapTable((s_remapYellow, s_remapRed));
        imageAttr.SetBrushRemapTable((s_remapYellow, s_remapBlue));

        Assert.Equal(s_remapBlue, DrawRemappedBrushPixel(s_remapYellow, imageAttr));
        Assert.Equal(s_remapRed, DrawRemappedImagePixel(s_remapYellow, imageAttr));

        imageAttr.SetBrushRemapTable((s_remapGreen, s_remapBlue));
        Assert.Equal(s_remapYellow, DrawRemappedBrushPixel(s_remapYellow, imageAttr));
        Assert.Equal(s_remapBlue, DrawRemappedBrushPixel(s_remapGreen, imageAttr));
    }

    [Fact]
    public void ClearRemapTable_Default_KeepsBrushTable()
    {
        // Clearing the Default table restores image colors and Default-mapped brush colors, but a separately set
        // brush table stays in effect.
        using ImageAttributes imageAttr = new();
        imageAttr.SetRemapTable((s_remapYellow, s_remapRed));
        Assert.Equal(s_remapRed, DrawRemappedBrushPixel(s_remapYellow, imageAttr));

        imageAttr.ClearRemapTable();
        Assert.Equal(s_remapYellow, DrawRemappedImagePixel(s_remapYellow, imageAttr));
        Assert.Equal(s_remapYellow, DrawRemappedBrushPixel(s_remapYellow, imageAttr));

        imageAttr.SetRemapTable((s_remapYellow, s_remapRed));
        imageAttr.SetBrushRemapTable((s_remapGreen, s_remapBlue));
        imageAttr.ClearRemapTable();
        Assert.Equal(s_remapYellow, DrawRemappedImagePixel(s_remapYellow, imageAttr));
        Assert.Equal(s_remapBlue, DrawRemappedBrushPixel(s_remapGreen, imageAttr));
    }

    [Fact]
    public void ClearBrushRemapTable_DefaultTableFallbackDependsOnWhetherBrushTableWasSet()
    {
        // Clearing a brush table that was never set leaves brushes using the Default table. Once a brush table
        // has been set, clearing it restores the original brush colors instead of falling back to the Default
        // table, while images keep using the Default table in both cases.
        using ImageAttributes neverSet = new();
        neverSet.SetRemapTable((s_remapYellow, s_remapRed));
        neverSet.ClearBrushRemapTable();
        Assert.Equal(s_remapRed, DrawRemappedBrushPixel(s_remapYellow, neverSet));
        Assert.Equal(s_remapRed, DrawRemappedImagePixel(s_remapYellow, neverSet));

        using ImageAttributes previouslySet = new();
        previouslySet.SetRemapTable((s_remapYellow, s_remapRed));
        previouslySet.SetBrushRemapTable((s_remapYellow, s_remapBlue));
        previouslySet.ClearBrushRemapTable();
        Assert.Equal(s_remapYellow, DrawRemappedBrushPixel(s_remapYellow, previouslySet));
        Assert.Equal(s_remapRed, DrawRemappedImagePixel(s_remapYellow, previouslySet));
    }
}
