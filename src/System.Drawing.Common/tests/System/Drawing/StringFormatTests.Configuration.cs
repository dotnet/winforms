// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Tests;

/// <summary>
///  Tests the tab, digit substitution, and character range settings of <see cref="StringFormat"/>.
/// </summary>
public partial class StringFormatTests
{
    private const int ArabicSaudiArabiaLanguage = 0x0401;

    [Fact]
    public void SetTabStops_GetTabStops_TabStopArraysAreIndependent()
    {
        // Scenario: changing the input array or a retrieved array does not change the stored tab settings.
        const float FirstTabOffset = 8.5f;
        float[] expected = [12.5f, 20, 7.25f];
        float[] input = [.. expected];
        using StringFormat format = new();
        format.SetTabStops(FirstTabOffset, input);
        input[0] = 100;

        float[] first = format.GetTabStops(out float firstOffset);
        Assert.Equal(FirstTabOffset, firstOffset);
        Assert.Equal(expected, first);
        first[1] = 200;

        float[] second = format.GetTabStops(out float secondOffset);
        Assert.NotSame(first, second);
        Assert.Equal(FirstTabOffset, secondOffset);
        Assert.Equal(expected, second);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(15f)]
    public void SetTabStops_EmptyArray_PreservesConfiguredStopsAndOffset(float firstTabOffset)
    {
        // Scenario: passing no distances leaves the configured tab stops and offset unchanged.
        const float ConfiguredOffset = 8.5f;
        float[] configuredStops = [12.5f, 20];
        using StringFormat format = new();
        format.SetTabStops(ConfiguredOffset, configuredStops);

        format.SetTabStops(firstTabOffset, []);

        Assert.Equal(configuredStops, format.GetTabStops(out float offset));
        Assert.Equal(ConfiguredOffset, offset);
    }

    [Theory]
    [InlineData(0, StringDigitSubstitute.User, 0)]
    [InlineData(ArabicSaudiArabiaLanguage, StringDigitSubstitute.National, ArabicSaudiArabiaLanguage)]
    [InlineData(0x10000 | ArabicSaudiArabiaLanguage, StringDigitSubstitute.National, ArabicSaudiArabiaLanguage)]
    public void SetDigitSubstitution_ReplacesConfiguredLanguageAndMethod(
        int language,
        StringDigitSubstitute method,
        int expectedLanguage)
    {
        // Scenario: changing the substitution updates both properties and retains only the low language word.
        using StringFormat format = new();
        format.SetDigitSubstitution(EnglishLanguageCode, StringDigitSubstitute.Traditional);
        Assert.Equal(EnglishLanguageCode, format.DigitSubstitutionLanguage);
        Assert.Equal(StringDigitSubstitute.Traditional, format.DigitSubstitutionMethod);

        format.SetDigitSubstitution(language, method);

        Assert.Equal(expectedLanguage, format.DigitSubstitutionLanguage);
        Assert.Equal(method, format.DigitSubstitutionMethod);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SetMeasurableCharacterRanges_MaximumCount_MeasuresAllRangesAfterRejectingOneMore(bool useSpan)
    {
        // Scenario: all 32 ranges can be measured in order, even after an attempt to set 33 is rejected.
        const int MaximumRangeCount = 32;
        const int HalfRangeCount = MaximumRangeCount / 2;
        string text = new('X', MaximumRangeCount);
        CharacterRange[] ranges = new CharacterRange[MaximumRangeCount];
        for (int i = 0; i < ranges.Length; i++)
        {
            ranges[i] = new CharacterRange(ranges.Length - 1 - i, 1);
        }

        using Font font = new("Arial", 16, GraphicsUnit.Pixel);
        using Bitmap bitmap = new(640, 50);
        using Graphics graphics = Graphics.FromImage(bitmap);
        RectangleF layout = new(0, 0, bitmap.Width, bitmap.Height);

        using StringFormat reference = new(StringFormatFlags.NoWrap);
        reference.SetMeasurableCharacterRanges(ranges[..HalfRangeCount]);
        RectangleF[] firstHalf = GetMeasuredBounds(graphics, text, font, layout, reference, useSpan);
        reference.SetMeasurableCharacterRanges(ranges[HalfRangeCount..]);
        RectangleF[] secondHalf = GetMeasuredBounds(graphics, text, font, layout, reference, useSpan);
        RectangleF[] expected = [.. firstHalf, .. secondHalf];
        Assert.Equal(MaximumRangeCount, expected.Length);
        float previousLeft = float.PositiveInfinity;
        foreach (RectangleF bounds in expected)
        {
            Assert.True(bounds.Width > 0 && bounds.Height > 0);
            Assert.True(layout.Contains(bounds));
            Assert.True(bounds.Left < previousLeft);
            previousLeft = bounds.Left;
        }

        using StringFormat format = new(StringFormatFlags.NoWrap);
        format.SetMeasurableCharacterRanges(ranges);
        Assert.Throws<OverflowException>(
            () => format.SetMeasurableCharacterRanges(new CharacterRange[MaximumRangeCount + 1]));

        Assert.Equal(expected, GetMeasuredBounds(graphics, text, font, layout, format, useSpan));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SetMeasurableCharacterRanges_EmptyArray_ClearsConfiguredRanges(bool useSpan)
    {
        // Scenario: clearing a populated format makes later measurements return no regions.
        const string Text = "abcd";
        using StringFormat format = new();
        format.SetMeasurableCharacterRanges([new(0, Text.Length)]);
        using Font font = new("Arial", 16, GraphicsUnit.Pixel);
        using Bitmap bitmap = new(100, 50);
        using Graphics graphics = Graphics.FromImage(bitmap);
        RectangleF layout = new(0, 0, bitmap.Width, bitmap.Height);

        Region[] configured = MeasureConfiguredRanges(graphics, Text, font, layout, format, useSpan);
        Region[] cleared = [];
        try
        {
            Assert.False(Assert.Single(configured).IsEmpty(graphics));

            format.SetMeasurableCharacterRanges([]);
            cleared = MeasureConfiguredRanges(graphics, Text, font, layout, format, useSpan);

            Assert.Empty(cleared);
        }
        finally
        {
            DisposeMeasuredRegions(configured);
            DisposeMeasuredRegions(cleared);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SetMeasurableCharacterRanges_ZeroLengthAtTextEnd_ReturnsEmptyRegion(bool useSpan)
    {
        // Scenario: a range may end at the last character or be empty at the insertion point after it.
        const string Text = "abcd";
        using StringFormat format = new();
        format.SetMeasurableCharacterRanges([new(Text.Length - 1, 1), new(Text.Length, 0)]);
        using Font font = new("Arial", 16, GraphicsUnit.Pixel);
        using Bitmap bitmap = new(100, 50);
        using Graphics graphics = Graphics.FromImage(bitmap);
        RectangleF layout = new(0, 0, bitmap.Width, bitmap.Height);

        Region[] regions = MeasureConfiguredRanges(graphics, Text, font, layout, format, useSpan);
        try
        {
            Assert.Equal(2, regions.Length);
            Assert.False(regions[0].IsEmpty(graphics));
            Assert.True(regions[1].IsEmpty(graphics));
        }
        finally
        {
            DisposeMeasuredRegions(regions);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SetMeasurableCharacterRanges_CopiesInputAndReturnsRegionsIndependentOfFormat(bool useSpan)
    {
        // Scenario: later input array changes do not affect measurement, and regions outlive their format.
        const string Text = "abcd";
        using Font font = new("Arial", 16, GraphicsUnit.Pixel);
        using Bitmap bitmap = new(100, 50);
        using Graphics graphics = Graphics.FromImage(bitmap);
        RectangleF layout = new(0, 0, bitmap.Width, bitmap.Height);

        Region[] regions;
        using (StringFormat format = new())
        {
            CharacterRange[] ranges = [new(0, 1), new(Text.Length - 1, 1)];
            format.SetMeasurableCharacterRanges(ranges);
            ranges[0] = new CharacterRange(0, 0);
            ranges[1] = new CharacterRange(0, 1);
            regions = MeasureConfiguredRanges(graphics, Text, font, layout, format, useSpan);
        }

        try
        {
            Assert.Equal(2, regions.Length);
            Assert.False(regions[0].IsEmpty(graphics));
            Assert.False(regions[1].IsEmpty(graphics));
            Assert.True(regions[0].GetBounds(graphics).Right <= regions[1].GetBounds(graphics).Left);
        }
        finally
        {
            DisposeMeasuredRegions(regions);
        }
    }

    private static Region[] MeasureConfiguredRanges(
        Graphics graphics,
        string text,
        Font font,
        RectangleF layout,
        StringFormat format,
        bool useSpan)
        => useSpan
            ? graphics.MeasureCharacterRanges(text.AsSpan(), font, layout, format)
            : graphics.MeasureCharacterRanges(text, font, layout, format);

    private static RectangleF[] GetMeasuredBounds(
        Graphics graphics,
        string text,
        Font font,
        RectangleF layout,
        StringFormat format,
        bool useSpan)
    {
        Region[] regions = MeasureConfiguredRanges(graphics, text, font, layout, format, useSpan);
        try
        {
            return Array.ConvertAll(regions, region => region.GetBounds(graphics));
        }
        finally
        {
            DisposeMeasuredRegions(regions);
        }
    }

    private static void DisposeMeasuredRegions(Region[] regions)
    {
        foreach (Region region in regions)
        {
            region?.Dispose();
        }
    }
}
