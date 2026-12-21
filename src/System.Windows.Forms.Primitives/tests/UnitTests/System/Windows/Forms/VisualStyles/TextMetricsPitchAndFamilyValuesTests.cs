// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.VisualStyles.Tests;

/// <summary>
///  Tests the native encoding of font pitch and technology flags.
/// </summary>
public class TextMetricsPitchAndFamilyValuesTests
{
    [Theory]
    [InlineData(0x0, (TextMetricsPitchAndFamilyValues)0)]
    [InlineData(0x1, TextMetricsPitchAndFamilyValues.FixedPitch)]
    [InlineData(0x2, TextMetricsPitchAndFamilyValues.Vector)]
    [InlineData(0x4, TextMetricsPitchAndFamilyValues.TrueType)]
    [InlineData(0x8, TextMetricsPitchAndFamilyValues.Device)]
    [InlineData(0x3, TextMetricsPitchAndFamilyValues.FixedPitch | TextMetricsPitchAndFamilyValues.Vector)]
    [InlineData(0x6, TextMetricsPitchAndFamilyValues.Vector | TextMetricsPitchAndFamilyValues.TrueType)]
    [InlineData(0x7, TextMetricsPitchAndFamilyValues.FixedPitch | TextMetricsPitchAndFamilyValues.Vector | TextMetricsPitchAndFamilyValues.TrueType)]
    [InlineData(0xA, TextMetricsPitchAndFamilyValues.Vector | TextMetricsPitchAndFamilyValues.Device)]
    [InlineData(0xB, TextMetricsPitchAndFamilyValues.FixedPitch | TextMetricsPitchAndFamilyValues.Vector | TextMetricsPitchAndFamilyValues.Device)]
    public static void FromTEXTMETRICW_PreservesPitchAndTechnologyFlags(int nativeBits, TextMetricsPitchAndFamilyValues expected)
    {
        // Map native pitch and technology bits independently, including when both are present.
        TEXTMETRICW nativeMetrics = new() { tmPitchAndFamily = (TMPF_FLAGS)nativeBits };

        Assert.Equal(expected, TextMetrics.FromTEXTMETRICW(nativeMetrics).PitchAndFamily);
    }

    [Theory]
    [InlineData((int)GET_STOCK_OBJECT_FLAGS.SYSTEM_FIXED_FONT)]
    [InlineData((int)GET_STOCK_OBJECT_FLAGS.SYSTEM_FONT)]
    public static unsafe void GetTextMetrics_PreservesPitchFlagForSelectedFont(int stockFont)
    {
        // Despite its name, TEXTMETRIC sets the fixed-pitch flag for a proportional font.
        using var dc = new CreateDcScope(HDC.Null);
        Assert.False(dc.IsNull);

        HGDIOBJ font = PInvokeCore.GetStockObject((GET_STOCK_OBJECT_FLAGS)stockFont);
        Assert.False(font.IsNull);
        using var selection = new SelectObjectScope(dc.HDC, font);
        Assert.False(selection.PreviousObject.IsNull);

        TEXTMETRICW nativeMetrics = default;
        Assert.True(PInvoke.GetTextMetrics(dc.HDC, &nativeMetrics));

        // Measure the selected font rather than assuming GDI realized a particular stock font.
        char narrowGlyph = 'i';
        char wideGlyph = 'W';
        SIZE narrowExtent;
        SIZE wideExtent;
        Assert.True(PInvoke.GetTextExtentPoint32W(dc.HDC, &narrowGlyph, 1, &narrowExtent));
        Assert.True(PInvoke.GetTextExtentPoint32W(dc.HDC, &wideGlyph, 1, &wideExtent));

        TextMetrics metrics = TextMetrics.FromTEXTMETRICW(nativeMetrics);
        Assert.Equal((int)nativeMetrics.tmPitchAndFamily, (int)metrics.PitchAndFamily);

        // Unequal widths prove variable pitch; equal widths for two glyphs don't prove fixed pitch.
        if (narrowExtent.cx != wideExtent.cx)
        {
            Assert.True((metrics.PitchAndFamily & TextMetricsPitchAndFamilyValues.FixedPitch) != 0);
        }
    }
}
