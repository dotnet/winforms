// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.Design.Serialization;
using System.Drawing.Text;
using System.Globalization;
using static System.Drawing.FontConverter;

namespace System.ComponentModel.TypeConverterTests;

public class FontNameConverterTest
{
    [Fact]
    public void TestConvertFrom()
    {
        FontNameConverter converter = new();
        // returns "Times" under Linux and "Times New Roman" under Windows
        if (PlatformDetection.IsWindows)
        {
            Assert.Equal("Times New Roman", converter.ConvertFrom("Times") as string);
        }
        else
        {
            Assert.Equal("Times", converter.ConvertFrom("Times") as string);
        }

        Assert.True(converter.GetStandardValuesSupported(), "standard values supported");
        Assert.False(converter.GetStandardValuesExclusive(), "standard values exclusive");
    }

    [Fact]
    public void ExTestConvertFrom_ThrowsNotSupportedException()
    {
        FontNameConverter converter = new();
        Assert.Throws<NotSupportedException>(() => converter.ConvertFrom(null));
        Assert.Throws<NotSupportedException>(() => converter.ConvertFrom(1));
    }

    [Fact]
    public void FontNameConverter_GetStandardValues_ReturnsSortedInstalledFamilyNames()
    {
        // The name drop-down lists every installed font family exactly once, sorted with the default comparer.
        FontNameConverter converter = new();
        string[] values = converter.GetStandardValues().Cast<string>().ToArray();

        string[] installedNames;
        using (InstalledFontCollection installedFonts = new())
        {
            installedNames = installedFonts.Families.Select(f => f.Name).ToArray();
        }

        Assert.Equal(installedNames.Length, values.Length);
        Assert.Equal(installedNames.Order(StringComparer.Ordinal), values.Order(StringComparer.Ordinal));
        for (int i = 1; i < values.Length; i++)
        {
            Assert.True(Collections.Comparer.Default.Compare(values[i - 1], values[i]) <= 0, $"'{values[i - 1]}' sorts after '{values[i]}'");
        }

        Assert.Contains("Arial", values);
        Assert.Contains("Courier New", values);
        Assert.Contains("Times New Roman", values);
    }

    [Theory]
    [InlineData("Arial", "Arial")]
    [InlineData("arial", "Arial")]
    [InlineData("ARIAL", "Arial")]
    [InlineData("cOURIER nEW", "Courier New")]
    [InlineData("Courier Ne", "Courier New")]
    [InlineData("times new", "Times New Roman")]
    [InlineData("Segoe UI", "Segoe UI")]
    [InlineData("segoe u", "Segoe UI")]
    [InlineData("No Such Font Family", "No Such Font Family")]
    [InlineData("nO sUCH fONT", "nO sUCH fONT")]
    [InlineData(" Arial", " Arial")]
    [InlineData("Arial\t", "Arial\t")]
    public void FontNameConverter_ConvertFrom_MatchesInstalledNameOrPreservesText(string input, string expected)
    {
        // Exact and prefix matches are case-insensitive and return the installed family's casing; when several
        // families share the prefix the shortest wins; text that matches nothing is returned unchanged.
        FontNameConverter converter = new();
        Assert.Equal(expected, converter.ConvertFrom(input));
        Assert.Equal(expected, converter.ConvertFrom(context: null, CultureInfo.InvariantCulture, input));
    }

    [Fact]
    public void FontNameConverter_ConvertFrom_EmptyString_ReturnsShortestInstalledName()
    {
        // An empty name is a prefix of every family, so the converter picks one of the shortest installed names.
        FontNameConverter converter = new();
        string[] values = converter.GetStandardValues().Cast<string>().ToArray();

        string result = Assert.IsType<string>(converter.ConvertFrom(string.Empty));

        Assert.Contains(result, values);
        Assert.Equal(values.Min(v => v.Length), result.Length);
    }

    [Fact]
    public void FontNameConverter_Dispose_IsNoOpAndConverterRemainsUsable()
    {
        // Disposing the converter (even repeatedly) releases nothing; matching and standard values keep working.
        FontNameConverter converter = new();
        int count = converter.GetStandardValues().Count;

        ((IDisposable)converter).Dispose();
        ((IDisposable)converter).Dispose();

        Assert.Equal(count, converter.GetStandardValues().Count);
        Assert.Equal("Arial", converter.ConvertFrom("arial"));
        Assert.Equal("Unknown Font", converter.ConvertFrom("Unknown Font"));
        Assert.True(converter.GetStandardValuesSupported());
    }

    [Fact]
    public void FontNameConverter_CapabilityFlags()
    {
        // Names convert from strings (and instance descriptors via the base converter), not from other types,
        // and the standard list is a non-exclusive suggestion.
        FontNameConverter converter = new();

        Assert.True(converter.CanConvertFrom(typeof(string)));
        Assert.True(converter.CanConvertFrom(typeof(InstanceDescriptor)));
        Assert.False(converter.CanConvertFrom(typeof(int)));
        Assert.False(converter.CanConvertFrom(typeof(Font)));
        Assert.True(converter.CanConvertTo(typeof(string)));
        Assert.True(converter.GetStandardValuesSupported(context: null));
        Assert.False(converter.GetStandardValuesExclusive(context: null));
    }

    [Fact]
    public void Font_NameAndUnitProperties_UseNestedConverters()
    {
        // The Font.Name and Font.Unit properties expose the nested converters to property grids.
        using Font font = new("Arial", 10f);
        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(font);

        Assert.IsType<FontNameConverter>(properties[nameof(Font.Name)].Converter);
        Assert.IsType<FontUnitConverter>(properties[nameof(Font.Unit)].Converter);
    }
}

public class FontConverterTest
{
    public static char Separator { get; } = CultureInfo.CurrentCulture.TextInfo.ListSeparator[0];

    [Theory]
    [MemberData(nameof(TestConvertFormData))]
    public void TestConvertFrom(string input, string expectedName, float expectedSize, GraphicsUnit expectedUnits, FontStyle expectedFontStyle)
    {
        FontConverter converter = new();
        Font font = (Font)converter.ConvertFrom(input);

        // Unix fonts
        Assert.Equal(expectedName, font.Name);
        Assert.Equal(expectedSize, font.Size);
        Assert.Equal(expectedUnits, font.Unit);
        Assert.Equal(expectedFontStyle, font.Style);
    }

    [Theory]
    [MemberData(nameof(ArgumentExceptionFontConverterData))]
    public void InvalidInputThrowsArgumentException(string input, string paramName, string netfxParamName)
    {
        FontConverter converter = new();
        AssertExtensions.Throws<ArgumentException>(paramName, netfxParamName, () => converter.ConvertFrom(input));
    }

    [Theory]
    [MemberData(nameof(InvalidEnumArgumentExceptionFontConverterData))]
    public void InvalidInputThrowsInvalidEnumArgumentException(string input, string paramName)
    {
        // Reject numeric styles with unknown bits, even when valid bits are also present.
        FontConverter converter = new();
        Assert.Throws<InvalidEnumArgumentException>(paramName, () => converter.ConvertFrom(input));
    }

    [Fact]
    public void EmptyStringInput()
    {
        FontConverter converter = new();
        Font font = (Font)converter.ConvertFrom(string.Empty);
        Assert.Null(font);
    }

    [Fact(Skip = "Condition not met", SkipType = typeof(PlatformDetection), SkipUnless = nameof(PlatformDetection.IsNotBuiltWithAggressiveTrimming))]
    public void GetFontPropsSorted()
    {
        // The order provided since .NET Framework
        string[] expectedPropNames =
        [
            nameof(Font.Name),
            nameof(Font.Size),
            nameof(Font.Unit),
            nameof(Font.Bold),
            nameof(Font.GdiCharSet),
            nameof(Font.GdiVerticalFont),
            nameof(Font.Italic),
            nameof(Font.Strikeout),
            nameof(Font.Underline),
        ];

        FontConverter converter = new();
        Font font = new($"Courier New", 8.25f, FontStyle.Regular, GraphicsUnit.Point);

        PropertyDescriptorCollection props = converter.GetProperties(font);
        string[] propNames = new string[props.Count];

        int index = 0;
        foreach (PropertyDescriptor prop in props)
        {
            propNames[index++] = prop.DisplayName;
        }

        Assert.True(propNames.SequenceEqual(expectedPropNames));
    }

    [Theory]
    [MemberData(nameof(InstanceDescriptorTestData))]
    public void ConvertToInstanceDescriptor(Font font, int expectedArguments)
    {
        try
        {
            FontConverter converter = new();
            InstanceDescriptor descriptor = (InstanceDescriptor)converter.ConvertTo(font, typeof(InstanceDescriptor));
            Assert.Equal(expectedArguments, descriptor.Arguments.Count);
            using Font newFont = (Font)descriptor.Invoke();
            Assert.Equal(font.Name, newFont.Name);
            Assert.Equal(font.Size, newFont.Size);
            Assert.Equal(font.Style, newFont.Style);
            Assert.Equal(font.Unit, newFont.Unit);
            Assert.Equal(font.GdiCharSet, newFont.GdiCharSet);
            Assert.Equal(font.GdiVerticalFont, newFont.GdiVerticalFont);
        }
        finally
        {
            font.Dispose();
        }
    }

    public static TheoryData<Font, int> InstanceDescriptorTestData => new()
    {
        { new Font("Arial", 12.0f), 2 },
        { new Font("Arial", 12.0f, FontStyle.Regular), 2 },
        { new Font("Courier", 8.0f, FontStyle.Italic), 3 },
        { new Font("Courier", 1.0f, FontStyle.Regular, GraphicsUnit.Point), 2 },
        { new Font("Courier", 1.0f, FontStyle.Regular, GraphicsUnit.Inch), 4 },
        { new Font("Courier", 1.0f, FontStyle.Regular, GraphicsUnit.Pixel, gdiCharSet: 2 /* SYMBOL_CHARSET */), 5 },
        { new Font("Courier", 1.0f, FontStyle.Regular, GraphicsUnit.Point, gdiCharSet: 1 /* DEFAULT_CHARSET */), 2 },
        { new Font("Courier", 1.0f, FontStyle.Regular, GraphicsUnit.Pixel, gdiCharSet: 1 /* DEFAULT_CHARSET */, gdiVerticalFont: true), 6 },
    };

    public static TheoryData<string, string, float, GraphicsUnit, FontStyle> TestConvertFormData()
    {
        var data =
            new TheoryData<string, string, float, GraphicsUnit, FontStyle>()
            {
                { $"Courier New", "Courier New", 8.25f, GraphicsUnit.Point, FontStyle.Regular },
                { $"Courier New{Separator} 11", "Courier New", 11f, GraphicsUnit.Point, FontStyle.Regular },
                { $"Arial{Separator} 11px", "Arial", 11f, GraphicsUnit.Pixel, FontStyle.Regular },
                { $"Courier New{Separator} 11 px", "Courier New", 11f, GraphicsUnit.Pixel, FontStyle.Regular },
                { $"Courier New{Separator} 11 px{Separator} style=Regular", "Courier New", 11f, GraphicsUnit.Pixel, FontStyle.Regular },
                { $"Courier New{Separator} style=Bold", "Courier New", 8.25f, GraphicsUnit.Point, FontStyle.Bold },
                { $"Courier New{Separator} 11 px{Separator} style=Bold{Separator} Italic", "Courier New", 11f, GraphicsUnit.Pixel, FontStyle.Bold | FontStyle.Italic },
                { $"Courier New{Separator} 11 px{Separator} style=Regular, Italic", "Courier New", 11f, GraphicsUnit.Pixel, FontStyle.Regular | FontStyle.Italic },
                { $"Courier New{Separator} 11 px{Separator} style=Bold{Separator} Italic{Separator} Strikeout", "Courier New", 11f, GraphicsUnit.Pixel, FontStyle.Bold | FontStyle.Italic | FontStyle.Strikeout },
                { $"Arial{Separator} 11 px{Separator} style=Bold, Italic, Strikeout", "Arial", 11f, GraphicsUnit.Pixel, FontStyle.Bold | FontStyle.Italic | FontStyle.Strikeout },
                { $"11px", "Microsoft Sans Serif", 8.25f, GraphicsUnit.Point, FontStyle.Regular },
                { $"Style=Bold", "Microsoft Sans Serif", 8.25f, GraphicsUnit.Point, FontStyle.Regular },
                { $"arIAL{Separator} 10{Separator} style=bold", "Arial", 10f, GraphicsUnit.Point, FontStyle.Bold },
                { $"Arial{Separator} 10{Separator}", "Arial", 10f, GraphicsUnit.Point, FontStyle.Regular },
                { $"Arial{Separator}", "Arial", 8.25f, GraphicsUnit.Point, FontStyle.Regular },
                { $"Arial{Separator} 10{Separator} style=12", "Arial", 10f, GraphicsUnit.Point, FontStyle.Underline | FontStyle.Strikeout },
                { $"Courier New{Separator} Style=Bold", "Courier New", 8.25f, GraphicsUnit.Point, FontStyle.Bold }, // FullFramework style keyword is case sensitive.
                { $"11px{Separator} Style=Bold", "Microsoft Sans Serif", 8.25f, GraphicsUnit.Point, FontStyle.Bold}
            };

        // FullFramework disregards all arguments if the font name is an empty string.
        // Empty string is not an installed font on Windows 7, windows 8 and some versions of windows 10.
        if (EmptyFontPresent)
        {
            data.Add($"{Separator} 10{Separator} style=bold", "", 10f, GraphicsUnit.Point, FontStyle.Bold);
        }
        else
        {
            data.Add($"{Separator} 10{Separator} style=bold", "Microsoft Sans Serif", 10f, GraphicsUnit.Point, FontStyle.Bold);
        }

        return data;
    }

    private static bool EmptyFontPresent
    {
        get
        {
            using InstalledFontCollection installedFonts = new();
            return installedFonts.Families.Select(t => t.Name).Contains(string.Empty);
        }
    }

    public static TheoryData<string, string, string> ArgumentExceptionFontConverterData() => new()
    {
        { $"Courier New{Separator} 11 px{Separator} type=Bold{Separator} Italic", "units", null },
        { $"Courier New{Separator} {Separator} Style=Bold", "value", null },
        { $"Courier New{Separator} 11{Separator} Style=", "value", null },
        { $"Courier New{Separator} 11{Separator} Style=RandomEnum", null, null },
        { $"Arial{Separator} 10{Separator} style=bold{Separator}", "value", null },
        { $"Arial{Separator} 10{Separator} style=null", null, null },
        { $"Arial{Separator} 10{Separator} style=abc#", null, null },
        { $"Arial{Separator} 10{Separator} style=##", null, null },
        { $"Arial{Separator} 10display{Separator} style=bold", null, null },
        { $"Arial{Separator} 10style{Separator} style=bold", "units", null },
    };

    public static TheoryData<string, string> InvalidEnumArgumentExceptionFontConverterData() => new()
    {
        { $"Arial{Separator} 10px{Separator} style=16", "style" },
        { $"Arial{Separator} 10px{Separator} style=17", "style" },
        { $"Arial{Separator} 10{Separator} style=56", "style" },
        { $"Arial{Separator} 10{Separator} style=-1", "style" },
    };
}

public class FontUnitConverterTest
{
    [Fact]
    public void GetStandardValuesTest()
    {
        // Fonts can't be measured in Display units, so that value is filtered out of the drop-down; the
        // filtered collection is computed once and reused on later calls.
        FontUnitConverter converter = new();
        var values = converter.GetStandardValues();
        Assert.Equal(6, values.Count); // The six supported values of Graphics unit: World, Pixel, Point, Inch, Document, Millimeter.

        foreach (GraphicsUnit item in values)
        {
            Assert.NotEqual(GraphicsUnit.Display, item);
        }

        Assert.Equal(
            [GraphicsUnit.World, GraphicsUnit.Pixel, GraphicsUnit.Point, GraphicsUnit.Inch, GraphicsUnit.Document, GraphicsUnit.Millimeter],
            values.Cast<GraphicsUnit>());
        Assert.Same(values, converter.GetStandardValues());
        Assert.Same(values, converter.GetStandardValues(context: null));
    }

    [Theory]
    [InlineData("Display", GraphicsUnit.Display)]
    [InlineData("Document", GraphicsUnit.Document)]
    [InlineData("Inch", GraphicsUnit.Inch)]
    [InlineData("Millimeter", GraphicsUnit.Millimeter)]
    [InlineData("Pixel", GraphicsUnit.Pixel)]
    [InlineData("Point", GraphicsUnit.Point)]
    [InlineData("World", GraphicsUnit.World)]
    public void CanConvertFrom(string input, GraphicsUnit expected)
    {
        FontUnitConverter converter = new();
        GraphicsUnit value = (GraphicsUnit)converter.ConvertFrom(input);
        Assert.Equal(expected, value);
    }

    [Fact]
    public void FontUnitConverter_CapabilityFlags()
    {
        // The unit list is exclusive, and Display is still a valid enum value even though it isn't offered.
        FontUnitConverter converter = new();

        Assert.True(converter.GetStandardValuesSupported(context: null));
        Assert.True(converter.GetStandardValuesExclusive(context: null));
        Assert.True(converter.CanConvertFrom(typeof(string)));
        Assert.False(converter.CanConvertFrom(typeof(int)));
        Assert.True(converter.CanConvertTo(typeof(string)));
        Assert.True(converter.CanConvertTo(typeof(InstanceDescriptor)));
        Assert.True(converter.IsValid(GraphicsUnit.Display));
        Assert.True(converter.IsValid(GraphicsUnit.Millimeter));
        Assert.False(converter.IsValid((GraphicsUnit)42));
    }

    [Theory]
    [InlineData(GraphicsUnit.World, "World")]
    [InlineData(GraphicsUnit.Display, "Display")]
    [InlineData(GraphicsUnit.Point, "Point")]
    [InlineData(GraphicsUnit.Millimeter, "Millimeter")]
    public void FontUnitConverter_ConvertTo_String(GraphicsUnit unit, string expected)
    {
        // Units, including the filtered Display value, render as their enum names.
        FontUnitConverter converter = new();
        Assert.Equal(expected, converter.ConvertTo(unit, typeof(string)));
        Assert.Equal(expected, converter.ConvertToInvariantString(unit));
    }

    [Theory]
    [InlineData("point", GraphicsUnit.Point)]
    [InlineData("PIXEL", GraphicsUnit.Pixel)]
    [InlineData(" Inch ", GraphicsUnit.Inch)]
    public void FontUnitConverter_ConvertFrom_IgnoresCaseAndSurroundingWhitespace(string input, GraphicsUnit expected)
    {
        // Unit names are parsed case-insensitively and tolerate surrounding whitespace.
        FontUnitConverter converter = new();
        Assert.Equal(expected, converter.ConvertFrom(input));
    }

    [Theory]
    [InlineData("Furlong")]
    [InlineData("Points")]
    public void FontUnitConverter_ConvertFrom_UnknownName_ThrowsFormatException(string input)
    {
        // Text that isn't a GraphicsUnit name is rejected rather than mapped to a default unit.
        FontUnitConverter converter = new();
        Assert.Throws<FormatException>(() => converter.ConvertFrom(input));
    }
}
