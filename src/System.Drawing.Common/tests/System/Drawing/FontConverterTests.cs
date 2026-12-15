// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel.Design.Serialization;
using System.Drawing.Text;
using System.Globalization;
using System.Reflection;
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

    // Input that contains only whitespace is treated like an empty string and produces no font.
    [Fact]
    public void ConvertFrom_WhitespaceString_ReturnsNull()
    {
        FontConverter converter = new();
        Assert.Null(converter.ConvertFrom("   "));
    }

    // Only string (and the base InstanceDescriptor) sources, and only string and InstanceDescriptor
    // destinations, are advertised as supported.
    [Fact]
    public void CanConvertFromAndTo_ReportSupportedTypes()
    {
        FontConverter converter = new();

        Assert.True(converter.CanConvertFrom(typeof(string)));
        Assert.True(converter.CanConvertFrom(typeof(InstanceDescriptor)));
        Assert.False(converter.CanConvertFrom(typeof(int)));
        Assert.False(converter.CanConvertFrom(typeof(Font)));

        Assert.True(converter.CanConvertTo(typeof(string)));
        Assert.True(converter.CanConvertTo(typeof(InstanceDescriptor)));
        Assert.False(converter.CanConvertTo(typeof(int)));
        Assert.False(converter.CanConvertTo(typeof(Font)));
        Assert.False(converter.CanConvertTo(null));
    }

    // A font is formatted as "name<sep> size<unit>[<sep> style=...]" using the list and decimal
    // separators of the supplied culture, independent of the current thread culture.
    [Theory]
    [MemberData(nameof(ConvertToStringData))]
    public void ConvertTo_String_UsesCultureSeparators(
        string listSeparator,
        string decimalSeparator,
        float size,
        GraphicsUnit unit,
        FontStyle style,
        string expectedAfterName)
    {
        CultureInfo culture = CreateCulture(listSeparator, decimalSeparator);
        using Font font = new("Arial", size, style, unit);
        FontConverter converter = new();

        Assert.Equal(font.Name + expectedAfterName, converter.ConvertTo(context: null, culture, font, typeof(string)));
    }

    public static TheoryData<string, string, float, GraphicsUnit, FontStyle, string> ConvertToStringData() => new()
    {
        { ",", ".", 10.5f, GraphicsUnit.Point, FontStyle.Regular, ", 10.5pt" },
        { ";", ",", 10.5f, GraphicsUnit.Point, FontStyle.Regular, "; 10,5pt" },
        { ";", ",", 12f, GraphicsUnit.Pixel, FontStyle.Bold | FontStyle.Italic, "; 12px; style=Bold, Italic" },
        { ",", ",", 8.25f, GraphicsUnit.Point, FontStyle.Italic, ", 8,25pt, style=Italic" },
        { "|", ".", 2f, GraphicsUnit.Inch, FontStyle.Regular, "| 2in" },
        { "|", ".", 300f, GraphicsUnit.Document, FontStyle.Strikeout, "| 300doc| style=Strikeout" },
        { "|", ".", 5.5f, GraphicsUnit.Millimeter, FontStyle.Regular, "| 5.5mm" },
        { "|", ".", 14f, GraphicsUnit.World, FontStyle.Underline, "| 14world| style=Underline" },
    };

    // A font formatted with a culture parses back with the same culture into an equivalent font,
    // including cultures whose list and decimal separators are the same character.
    [Theory]
    [MemberData(nameof(CultureRoundTripData))]
    public void ConvertToAndFrom_String_RoundTripsWithCulture(string listSeparator, string decimalSeparator, GraphicsUnit unit, FontStyle style)
    {
        CultureInfo culture = CreateCulture(listSeparator, decimalSeparator);
        using Font font = new("Courier New", 9.75f, style, unit);
        FontConverter converter = new();

        string text = (string)converter.ConvertTo(context: null, culture, font, typeof(string));
        using Font result = (Font)converter.ConvertFrom(context: null, culture, text);

        AssertEquivalent(font, result);
    }

    public static TheoryData<string, string, GraphicsUnit, FontStyle> CultureRoundTripData() => new()
    {
        { ",", ".", GraphicsUnit.Point, FontStyle.Regular },
        { ";", ",", GraphicsUnit.Pixel, FontStyle.Bold | FontStyle.Italic },
        { ",", ",", GraphicsUnit.Point, FontStyle.Italic | FontStyle.Bold },
        { ";", ".", GraphicsUnit.Millimeter, FontStyle.Underline | FontStyle.Strikeout },
        { ",", ".", GraphicsUnit.Inch, FontStyle.Bold },
        { ";", ",", GraphicsUnit.Document, FontStyle.Regular },
        { ",", ".", GraphicsUnit.World, FontStyle.Italic },
    };

    // When no culture is passed, both directions fall back to the current thread culture.
    [Fact]
    public void ConvertToAndFrom_NullCulture_UsesCurrentCulture()
    {
        using ThreadCultureChange cultureChange = new(CreateCulture(";", ","));
        using Font font = new("Arial", 10.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        FontConverter converter = new();

        string text = (string)converter.ConvertTo(context: null, culture: null, font, typeof(string));
        Assert.Equal("Arial; 10,5px; style=Bold", text);

        using Font result = (Font)converter.ConvertFrom(context: null, culture: null, "Arial; 10,5px; style=Bold");
        AssertEquivalent(font, result);
    }

    // The same text is interpreted according to the explicit culture rather than the current culture.
    [Fact]
    public void ConvertFrom_ExplicitCulture_OverridesCurrentCulture()
    {
        using ThreadCultureChange cultureChange = new(CreateCulture(",", "."));
        FontConverter converter = new();

        using Font font = (Font)converter.ConvertFrom(context: null, CreateCulture(";", ","), "Arial; 12,5mm; style=Underline");

        Assert.Equal("Arial", font.Name);
        Assert.Equal(12.5f, font.Size);
        Assert.Equal(GraphicsUnit.Millimeter, font.Unit);
        Assert.Equal(FontStyle.Underline, font.Style);
    }

    // Non-string sources other than InstanceDescriptor cannot be converted.
    [Fact]
    public void ConvertFrom_UnsupportedSource_ThrowsNotSupportedException()
    {
        FontConverter converter = new();
        using Font font = new("Arial", 10f);

        Assert.Throws<NotSupportedException>(() => converter.ConvertFrom(1));
        Assert.Throws<NotSupportedException>(() => converter.ConvertFrom(font));
        Assert.Throws<NotSupportedException>(() => converter.ConvertFrom(null));
    }

    // Unsupported destinations, a null destination, and descriptors for non-font values fail; non-font
    // values still fall back to the default string conversion.
    [Fact]
    public void ConvertTo_UnsupportedInputs()
    {
        FontConverter converter = new();
        using Font font = new("Arial", 10f);

        Assert.Throws<NotSupportedException>(() => converter.ConvertTo(font, typeof(int)));
        Assert.Throws<NotSupportedException>(() => converter.ConvertTo(font, typeof(Font)));
        Assert.Throws<ArgumentNullException>("destinationType", () => converter.ConvertTo(font, null));
        Assert.Throws<NotSupportedException>(() => converter.ConvertTo(null, typeof(InstanceDescriptor)));
        Assert.Throws<NotSupportedException>(() => converter.ConvertTo("Arial", typeof(InstanceDescriptor)));
        Assert.Equal(string.Empty, converter.ConvertTo(null, typeof(string)));
        Assert.Equal("1", converter.ConvertTo(context: null, CultureInfo.InvariantCulture, 1, typeof(string)));
    }

    // The descriptor references the Font constructor whose parameters match the emitted arguments,
    // and converting the descriptor back through the converter reconstructs an equivalent font.
    [Theory]
    [MemberData(nameof(InstanceDescriptorConstructorData))]
    public void ConvertToInstanceDescriptor_UsesMatchingConstructorAndRoundTrips(
        float size,
        FontStyle style,
        GraphicsUnit unit,
        byte gdiCharSet,
        bool gdiVerticalFont,
        int expectedParameterCount)
    {
        Type[] fullParameterList = [typeof(string), typeof(float), typeof(FontStyle), typeof(GraphicsUnit), typeof(byte), typeof(bool)];
        using Font font = new("Arial", size, style, unit, gdiCharSet, gdiVerticalFont);
        FontConverter converter = new();

        InstanceDescriptor descriptor = (InstanceDescriptor)converter.ConvertTo(font, typeof(InstanceDescriptor));

        ConstructorInfo constructor = Assert.IsAssignableFrom<ConstructorInfo>(descriptor.MemberInfo);
        Assert.Equal(typeof(Font), constructor.DeclaringType);
        Assert.Equal(fullParameterList.Take(expectedParameterCount), constructor.GetParameters().Select(p => p.ParameterType));
        Assert.True(descriptor.IsComplete);

        using Font result = Assert.IsType<Font>(converter.ConvertFrom(descriptor));
        AssertEquivalent(font, result);
        Assert.Equal(font.GdiCharSet, result.GdiCharSet);
        Assert.Equal(font.GdiVerticalFont, result.GdiVerticalFont);
    }

    public static TheoryData<float, FontStyle, GraphicsUnit, byte, bool, int> InstanceDescriptorConstructorData() => new()
    {
        { 12f, FontStyle.Regular, GraphicsUnit.Point, 1, false, 2 },
        { 12f, FontStyle.Bold | FontStyle.Underline, GraphicsUnit.Point, 1, false, 3 },
        { 3f, FontStyle.Italic, GraphicsUnit.Millimeter, 1, false, 4 },
        { 12f, FontStyle.Strikeout, GraphicsUnit.Point, 2, false, 5 },
        { 12f, FontStyle.Bold, GraphicsUnit.Point, 1, true, 6 },
    };

    // Properties are filtered by the caller's attributes: browsable-only requests omit Style, while an
    // unfiltered request includes it, and a serialization-visibility filter selects only matching properties.
    [Fact(Skip = "Condition not met", SkipType = typeof(PlatformDetection), SkipUnless = nameof(PlatformDetection.IsNotBuiltWithAggressiveTrimming))]
    public void GetProperties_AppliesAttributeFilter()
    {
        FontConverter converter = new();
        using Font font = new("Arial", 10f);

        PropertyDescriptorCollection browsable = converter.GetProperties(context: null, font, [BrowsableAttribute.Yes]);
        Assert.NotNull(browsable.Find(nameof(Font.Name), ignoreCase: false));
        Assert.Null(browsable.Find(nameof(Font.Style), ignoreCase: false));

        PropertyDescriptorCollection unfiltered = converter.GetProperties(context: null, font, attributes: null);
        Assert.NotNull(unfiltered.Find(nameof(Font.Style), ignoreCase: false));

        PropertyDescriptorCollection hidden = converter.GetProperties(context: null, font, [DesignerSerializationVisibilityAttribute.Hidden]);
        Assert.NotNull(hidden.Find(nameof(Font.Bold), ignoreCase: false));
        Assert.Null(hidden.Find(nameof(Font.Size), ignoreCase: false));
    }

    // CreateInstance and GetProperties are always reported as supported.
    [Fact]
    public void GetCreateInstanceAndPropertiesSupported_ReturnTrue()
    {
        FontConverter converter = new();
        Assert.True(converter.GetCreateInstanceSupported());
        Assert.True(converter.GetCreateInstanceSupported(context: null));
        Assert.True(converter.GetPropertiesSupported());
        Assert.True(converter.GetPropertiesSupported(context: null));
    }

    // GetProperties only describes Font values; other values fall back to the base converter, which has none.
    [Fact]
    public void GetProperties_NonFontValue_ReturnsNull()
    {
        FontConverter converter = new();
        Assert.Null(converter.GetProperties(context: null, "Arial", attributes: null));
    }

    // A null property dictionary is rejected.
    [Fact]
    public void CreateInstance_NullDictionary_ThrowsArgumentNullException()
    {
        FontConverter converter = new();
        Assert.Throws<ArgumentNullException>("propertyValues", () => converter.CreateInstance(context: null, null));
    }

    // With no values supplied, CreateInstance produces the documented defaults: 8pt regular Tahoma,
    // default character set and horizontal layout.
    [Fact]
    public void CreateInstance_EmptyDictionary_UsesDefaults()
    {
        FontConverter converter = new();

        using Font font = (Font)converter.CreateInstance(context: null, new Hashtable());

        Assert.Equal("Tahoma", font.Name);
        Assert.Equal(8f, font.Size);
        Assert.Equal(GraphicsUnit.Point, font.Unit);
        Assert.Equal(FontStyle.Regular, font.Style);
        Assert.Equal((byte)1, font.GdiCharSet);
        Assert.False(font.GdiVerticalFont);
    }

    // Every supported dictionary entry is applied to the created font, style flags combine, and an
    // installed family name is matched case-insensitively.
    [Theory]
    [MemberData(nameof(CreateInstanceData))]
    public void CreateInstance_AppliesAllValues(bool bold, bool italic, bool underline, bool strikeout, FontStyle expectedStyle)
    {
        FontConverter converter = new();
        Hashtable values = new()
        {
            ["Name"] = "cOURIER nEW",
            ["Size"] = 15.5f,
            ["Unit"] = GraphicsUnit.Pixel,
            ["GdiCharSet"] = (byte)2,
            ["GdiVerticalFont"] = true,
            ["Bold"] = bold,
            ["Italic"] = italic,
            ["Underline"] = underline,
            ["Strikeout"] = strikeout,
        };

        using Font font = (Font)converter.CreateInstance(context: null, values);

        Assert.Equal("Courier New", font.FontFamily.Name);
        Assert.Equal(15.5f, font.Size);
        Assert.Equal(GraphicsUnit.Pixel, font.Unit);
        Assert.Equal(expectedStyle, font.Style);
        Assert.Equal((byte)2, font.GdiCharSet);
        Assert.True(font.GdiVerticalFont);
    }

    public static TheoryData<bool, bool, bool, bool, FontStyle> CreateInstanceData() => new()
    {
        { false, false, false, false, FontStyle.Regular },
        { true, false, false, false, FontStyle.Bold },
        { false, true, false, false, FontStyle.Italic },
        { false, false, true, false, FontStyle.Underline },
        { false, false, false, true, FontStyle.Strikeout },
        { true, true, true, true, FontStyle.Bold | FontStyle.Italic | FontStyle.Underline | FontStyle.Strikeout },
    };

    // A family name that is not installed falls back to the generic sans serif family.
    [Fact]
    public void CreateInstance_UnknownName_FallsBackToGenericSansSerif()
    {
        FontConverter converter = new();

        using Font font = (Font)converter.CreateInstance(context: null, new Hashtable { ["Name"] = "No Such Font Family 4F2A" });

        Assert.Equal(FontFamily.GenericSansSerif.Name, font.FontFamily.Name);
        Assert.Equal(8f, font.Size);
    }

    // The property-grid flow: properties read from an existing font, with size, family, style and unit
    // changed, produce a new font that reflects all changes and keeps the untouched values.
    [Fact(Skip = "Condition not met", SkipType = typeof(PlatformDetection), SkipUnless = nameof(PlatformDetection.IsNotBuiltWithAggressiveTrimming))]
    public void CreateInstance_FromModifiedProperties_ReconstructsChangedFont()
    {
        FontConverter converter = new();
        using Font original = new("Arial", 10f, FontStyle.Italic, GraphicsUnit.Point, gdiCharSet: 2);

        Hashtable values = new();
        foreach (PropertyDescriptor property in converter.GetProperties(original))
        {
            values[property.Name] = property.GetValue(original);
        }

        values["Name"] = "Courier New";
        values["Size"] = 20f;
        values["Bold"] = true;
        values["Unit"] = GraphicsUnit.Millimeter;

        using Font font = (Font)converter.CreateInstance(context: null, values);

        Assert.Equal("Courier New", font.Name);
        Assert.Equal(20f, font.Size);
        Assert.Equal(GraphicsUnit.Millimeter, font.Unit);
        Assert.Equal(FontStyle.Bold | FontStyle.Italic, font.Style);
        Assert.Equal((byte)2, font.GdiCharSet);
        Assert.False(font.GdiVerticalFont);
    }

    // Values of the wrong type are not coerced and fail with an invalid cast.
    [Theory]
    [InlineData("Size", 12)]
    [InlineData("Name", 1)]
    [InlineData("Unit", "Pixel")]
    [InlineData("GdiCharSet", 1)]
    [InlineData("GdiVerticalFont", "true")]
    [InlineData("Bold", 1)]
    [InlineData("Italic", "true")]
    [InlineData("Underline", 1)]
    [InlineData("Strikeout", "true")]
    public void CreateInstance_WrongValueType_ThrowsInvalidCastException(string key, object value)
    {
        FontConverter converter = new();
        Assert.Throws<InvalidCastException>(() => converter.CreateInstance(context: null, new Hashtable { [key] = value }));
    }

    private static CultureInfo CreateCulture(string listSeparator, string decimalSeparator)
    {
        CultureInfo culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.TextInfo.ListSeparator = listSeparator;
        culture.NumberFormat.NumberDecimalSeparator = decimalSeparator;
        culture.NumberFormat.NumberGroupSeparator = decimalSeparator == "," ? "." : ",";
        return culture;
    }

    private static void AssertEquivalent(Font expected, Font actual)
    {
        Assert.Equal(expected.Name, actual.Name);
        Assert.Equal(expected.Size, actual.Size);
        Assert.Equal(expected.Unit, actual.Unit);
        Assert.Equal(expected.Style, actual.Style);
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
                { $"11px{Separator} Style=Bold", "Microsoft Sans Serif", 8.25f, GraphicsUnit.Point, FontStyle.Bold},
                // Every unit suffix produced by ConvertTo is accepted back by ConvertFrom.
                { $"Arial{Separator} 12pt", "Arial", 12f, GraphicsUnit.Point, FontStyle.Regular },
                { $"Arial{Separator} 2in", "Arial", 2f, GraphicsUnit.Inch, FontStyle.Regular },
                { $"Arial{Separator} 300doc", "Arial", 300f, GraphicsUnit.Document, FontStyle.Regular },
                { $"Arial{Separator} 5mm{Separator} style=Underline", "Arial", 5f, GraphicsUnit.Millimeter, FontStyle.Underline },
                { $"Arial{Separator} 14world", "Arial", 14f, GraphicsUnit.World, FontStyle.Regular },
                // Surrounding whitespace is ignored.
                { $"  Arial{Separator} 10  ", "Arial", 10f, GraphicsUnit.Point, FontStyle.Regular },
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
        // Unit suffixes are case sensitive, so an upper-case suffix is rejected.
        { $"Arial{Separator} 10PX", "units", null },
        // A size that the culture's number format cannot parse is rejected.
        { $"Arial{Separator} 1-0pt", "value", null },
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
