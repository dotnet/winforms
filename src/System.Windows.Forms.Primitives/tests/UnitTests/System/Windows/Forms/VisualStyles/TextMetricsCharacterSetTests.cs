// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.VisualStyles.Tests;

/// <summary>
///  Tests the managed declaration of the Windows text character sets.
/// </summary>
public class TextMetricsCharacterSetTests
{
    // Values are published by Windows as the *_CHARSET constants in wingdi.h.
    // https://learn.microsoft.com/windows/win32/api/wingdi/ns-wingdi-textmetricw
    private static readonly (string Name, int Value, FONT_CHARSET Native)[] s_expectedValues =
    [
        ("Ansi", 0, FONT_CHARSET.ANSI_CHARSET),
        ("Default", 1, FONT_CHARSET.DEFAULT_CHARSET),
        ("Symbol", 2, FONT_CHARSET.SYMBOL_CHARSET),
        ("Mac", 77, FONT_CHARSET.MAC_CHARSET),
        ("ShiftJis", 128, FONT_CHARSET.SHIFTJIS_CHARSET),
        ("Hangul", 129, FONT_CHARSET.HANGUL_CHARSET),
        ("Johab", 130, FONT_CHARSET.JOHAB_CHARSET),
        ("Gb2312", 134, FONT_CHARSET.GB2312_CHARSET),
        ("ChineseBig5", 136, FONT_CHARSET.CHINESEBIG5_CHARSET),
        ("Greek", 161, FONT_CHARSET.GREEK_CHARSET),
        ("Turkish", 162, FONT_CHARSET.TURKISH_CHARSET),
        ("Vietnamese", 163, FONT_CHARSET.VIETNAMESE_CHARSET),
        ("Hebrew", 177, FONT_CHARSET.HEBREW_CHARSET),
        ("Arabic", 178, FONT_CHARSET.ARABIC_CHARSET),
        ("Baltic", 186, FONT_CHARSET.BALTIC_CHARSET),
        ("Russian", 204, FONT_CHARSET.RUSSIAN_CHARSET),
        ("Thai", 222, FONT_CHARSET.THAI_CHARSET),
        ("EastEurope", 238, FONT_CHARSET.EASTEUROPE_CHARSET),
        ("Oem", 255, FONT_CHARSET.OEM_CHARSET),
    ];

    public static TheoryData<string, int, byte> Values
    {
        get
        {
            TheoryData<string, int, byte> values = [];
            foreach ((string name, int value, FONT_CHARSET native) in s_expectedValues)
            {
                values.Add(name, value, (byte)native);
            }

            return values;
        }
    }

    // Each declared name must keep its published value and match the native character set byte.
    [Theory]
    [MemberData(nameof(Values))]
    public void TextMetricsCharacterSet_HasExpectedValue(string name, int expected, byte native)
    {
        TextMetricsCharacterSet value = Enum.Parse<TextMetricsCharacterSet>(name);

        Assert.Equal(expected, (int)value);
        Assert.Equal(native, (int)value);
    }

    // A native TEXTMETRICW character set byte must surface as the matching named member.
    [Theory]
    [MemberData(nameof(Values))]
    public void TextMetrics_FromTEXTMETRICW_MapsNativeCharacterSet(string name, int expected, byte native)
    {
        TextMetrics metrics = TextMetrics.FromTEXTMETRICW(new TEXTMETRICW { tmCharSet = native });

        Assert.Equal(Enum.Parse<TextMetricsCharacterSet>(name), metrics.CharSet);
        Assert.Equal(expected, (int)metrics.CharSet);
    }

    // Added, removed, renamed, and aliased names must not silently change the declaration.
    [Fact]
    public void TextMetricsCharacterSet_HasExpectedNames()
    {
        string[] expected = s_expectedValues.Select(entry => entry.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        string[] actual = Enum.GetNames<TextMetricsCharacterSet>().OrderBy(name => name, StringComparer.Ordinal).ToArray();

        Assert.Equal(expected, actual);
    }

    // Character sets are distinct int-backed identifiers, not combinable flags.
    [Fact]
    public void TextMetricsCharacterSet_IsIntBackedAndNotFlags()
    {
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(TextMetricsCharacterSet)));
        Assert.False(Attribute.IsDefined(typeof(TextMetricsCharacterSet), typeof(FlagsAttribute)));
    }
}
