// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Text;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using Windows.Win32;
using Windows.Win32.Graphics.Gdi;

namespace System.Drawing.Tests;

public class FontTests
{
    [Theory]
    [InlineData(0, FontStyle.Regular)]
    [InlineData(1, FontStyle.Bold)]
    [InlineData(2, FontStyle.Italic)]
    [InlineData(4, FontStyle.Underline)]
    [InlineData(8, FontStyle.Strikeout)]
    public void FontStyle_NamedValues_MatchNumericAssignments(int expected, FontStyle style)
    {
        // Pin the numeric value of each public style name.
        Assert.Equal(expected, (int)style);
    }

    [Fact]
    public void FontStyle_Declaration_HasFlagsAndNoAliases()
    {
        // Preserve the flags declaration and the five distinct public names.
        Assert.True(typeof(FontStyle).IsDefined(typeof(FlagsAttribute), inherit: false));
        Assert.Equal(5, Enum.GetNames<FontStyle>().Length);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(14)]
    [InlineData(15)]
    [InlineData(16)]
    [InlineData(17)]
    public void Ctor_PixelFont_PreservesStyleAndReportsIndividualFlags(int value)
    {
        // Exercise all declared bit combinations and check how GDI+ handles the first unknown bit.
        using FontFamily family = FontFamily.GenericSerif;
        FontStyle style = (FontStyle)value;
        using Font font = new(family, 16, style, GraphicsUnit.Pixel);

        Assert.Equal(style, font.Style);
        Assert.Equal((value & 1) != 0, font.Bold);
        Assert.Equal((value & 2) != 0, font.Italic);
        Assert.Equal((value & 4) != 0, font.Underline);
        Assert.Equal((value & 8) != 0, font.Strikeout);
    }

    public static IEnumerable<TheoryDataRow<FontFamily, object>> Ctor_Family_Size_TestData()
    {
        yield return new(FontFamily.GenericMonospace, 1);
        yield return new(FontFamily.GenericSerif, float.MaxValue);

        // The smallest positive size is accepted.
        yield return new(FontFamily.GenericSansSerif, float.Epsilon);
    }

    public static IEnumerable<TheoryDataRow<FontFamily, object>> FontFamily_Equals_SameFamily_TestData()
    {
        yield return new(FontFamily.GenericMonospace, 1);
        yield return new(FontFamily.GenericSerif, float.MaxValue);
        yield return new(FontFamily.GenericSansSerif, 10);
    }

    public static IEnumerable<TheoryDataRow<FontFamily, FontFamily>> FontFamily_Equals_DifferentFamily_TestData()
    {
        yield return new(FontFamily.GenericMonospace, FontFamily.GenericSerif);
        yield return new(FontFamily.GenericSansSerif, FontFamily.GenericSerif);
        yield return new(FontFamily.GenericSansSerif, FontFamily.GenericMonospace);
    }

    [Theory]
    [MemberData(nameof(FontFamily_Equals_SameFamily_TestData))]
    public void Font_Equals_SameFontFamily(FontFamily fontFamily,
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts integers to float.
        float size)
#pragma warning restore xUnit1039
    {
        using Font font1 = new(fontFamily, size);
        using Font font2 = new(fontFamily, size);
        Assert.True(font1.Equals(font2));
    }

    [Theory]
    [MemberData(nameof(FontFamily_Equals_DifferentFamily_TestData))]
    public void Font_Equals_DifferentFontFamily(FontFamily fontFamily1, FontFamily fontFamily2)
    {
        using Font font1 = new(fontFamily1, 9);
        using Font font2 = new(fontFamily2, 9);
        // In some Linux distros all the default fonts live under the same family (Fedora, Centos, Redhat)
        if (font1.FontFamily.GetHashCode() != font2.FontFamily.GetHashCode())
            Assert.False(font1.Equals(font2));
    }

    [Fact]
    public void FontFamily_Equals_NullObject()
    {
        FontFamily nullFamily = null;
        Assert.False(FontFamily.GenericMonospace.Equals(nullFamily));
    }

    [Theory]
    [MemberData(nameof(Ctor_Family_Size_TestData))]
    public void Ctor_Family_Size(FontFamily fontFamily,
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts integers to float.
        float emSize)
#pragma warning restore xUnit1039
    {
        try
        {
            using Font font = new(fontFamily, emSize);
            VerifyFont(font, fontFamily.Name, emSize, FontStyle.Regular, GraphicsUnit.Point, 1, false);
        }
        finally
        {
            fontFamily.Dispose();
        }
    }

    // Creating a font from an installed family name resolves that family and records the requested name.
    [Theory]
    [MemberData(nameof(Ctor_Family_Size_TestData))]
    public void Ctor_FamilyName_Size(FontFamily fontFamily,
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts integers to float.
        float emSize)
#pragma warning restore xUnit1039
    {
        try
        {
            using Font font = new(fontFamily.Name, emSize);
            VerifyFont(font, fontFamily.Name, emSize, FontStyle.Regular, GraphicsUnit.Point, 1, false);
            Assert.Equal(fontFamily.Name, font.OriginalFontName);
        }
        finally
        {
            fontFamily.Dispose();
        }
    }

    public static IEnumerable<TheoryDataRow<FontFamily, object, FontStyle>> Ctor_Family_Size_Style_TestData()
    {
        yield return new(FontFamily.GenericMonospace, 1, FontStyle.Bold);
        yield return new(FontFamily.GenericSerif, 2, FontStyle.Italic);
        yield return new(FontFamily.GenericSansSerif, 3, FontStyle.Regular);
        yield return new(FontFamily.GenericSerif, 4, FontStyle.Strikeout);
        yield return new(FontFamily.GenericSerif, float.MaxValue, FontStyle.Underline);
        yield return new(FontFamily.GenericSerif, 16, (FontStyle)(-1));
        yield return new(FontFamily.GenericSerif, 16, (FontStyle)int.MinValue);
        yield return new(FontFamily.GenericSerif, 16, (FontStyle)int.MaxValue);

        // Combined styles are kept as given and reported by each style property.
        yield return new(FontFamily.GenericSansSerif, 10, FontStyle.Bold | FontStyle.Italic);
        yield return new(FontFamily.GenericMonospace, 10, FontStyle.Underline | FontStyle.Strikeout);
        yield return new(FontFamily.GenericSansSerif, 10, FontStyle.Bold | FontStyle.Italic | FontStyle.Underline | FontStyle.Strikeout);
    }

    [Theory]
    [MemberData(nameof(Ctor_Family_Size_Style_TestData))]
    public void Ctor_Family_Size_Style(FontFamily fontFamily,
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts integers to float.
        float emSize,
#pragma warning restore xUnit1039
        FontStyle style)
    {
        try
        {
            using Font font = new(fontFamily, emSize, style);
            VerifyFont(font, fontFamily.Name, emSize, style, GraphicsUnit.Point, 1, false);
        }
        finally
        {
            fontFamily.Dispose();
        }
    }

    // Creating a font from an installed family name resolves that family and records the requested name.
    [Theory]
    [MemberData(nameof(Ctor_Family_Size_Style_TestData))]
    public void Ctor_FamilyName_Size_Style(FontFamily fontFamily,
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts integers to float.
        float emSize,
#pragma warning restore xUnit1039
        FontStyle style)
    {
        try
        {
            using Font font = new(fontFamily.Name, emSize, style);
            VerifyFont(font, fontFamily.Name, emSize, style, GraphicsUnit.Point, 1, false);
            Assert.Equal(fontFamily.Name, font.OriginalFontName);
        }
        finally
        {
            fontFamily.Dispose();
        }
    }

    public static IEnumerable<TheoryDataRow<FontFamily, object, GraphicsUnit>> Ctor_Family_Size_Unit_TestData()
    {
        yield return new(FontFamily.GenericMonospace, 1, GraphicsUnit.Document);
        yield return new(FontFamily.GenericSerif, 2, GraphicsUnit.Inch);
        yield return new(FontFamily.GenericSansSerif, 3, GraphicsUnit.Millimeter);
        yield return new(FontFamily.GenericSerif, 4, GraphicsUnit.Point);
        yield return new(FontFamily.GenericSerif, float.MaxValue, GraphicsUnit.Pixel);
        yield return new(FontFamily.GenericSerif, 16, GraphicsUnit.World);
    }

    [Theory]
    [MemberData(nameof(Ctor_Family_Size_Unit_TestData))]
    public void Ctor_Family_Size_Unit(FontFamily fontFamily,
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts integers to float.
        float emSize,
#pragma warning restore xUnit1039
        GraphicsUnit unit)
    {
        try
        {
            using Font font = new(fontFamily, emSize, unit);
            VerifyFont(font, fontFamily.Name, emSize, FontStyle.Regular, unit, 1, false);
        }
        finally
        {
            fontFamily.Dispose();
        }
    }

    // Creating a font from an installed family name resolves that family and records the requested name.
    [Theory]
    [MemberData(nameof(Ctor_Family_Size_Unit_TestData))]
    public void Ctor_FamilyName_Size_Unit(FontFamily fontFamily,
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts integers to float.
        float emSize,
#pragma warning restore xUnit1039
        GraphicsUnit unit)
    {
        try
        {
            using Font font = new(fontFamily.Name, emSize, unit);
            VerifyFont(font, fontFamily.Name, emSize, FontStyle.Regular, unit, 1, false);
            Assert.Equal(fontFamily.Name, font.OriginalFontName);
        }
        finally
        {
            fontFamily.Dispose();
        }
    }

    public static IEnumerable<TheoryDataRow<FontFamily, object, FontStyle, GraphicsUnit>> Ctor_Family_Size_Style_Unit_TestData()
    {
        yield return new(FontFamily.GenericMonospace, 1, FontStyle.Bold, GraphicsUnit.Document);
        yield return new(FontFamily.GenericSerif, 2, FontStyle.Italic, GraphicsUnit.Inch);
        yield return new(FontFamily.GenericSansSerif, 3, FontStyle.Regular, GraphicsUnit.Millimeter);
        yield return new(FontFamily.GenericSerif, 4, FontStyle.Strikeout, GraphicsUnit.Point);
        yield return new(FontFamily.GenericSerif, float.MaxValue, FontStyle.Underline, GraphicsUnit.Pixel);
        yield return new(FontFamily.GenericSerif, 16, (FontStyle)(-1), GraphicsUnit.World);
        yield return new(FontFamily.GenericSerif, 16, (FontStyle)int.MinValue, GraphicsUnit.Millimeter);
        yield return new(FontFamily.GenericSerif, 16, (FontStyle)int.MaxValue, GraphicsUnit.Millimeter);
    }

    [Theory]
    [MemberData(nameof(Ctor_Family_Size_Style_Unit_TestData))]
    public void Ctor_Family_Size_Style_Unit(FontFamily fontFamily,
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts integers to float.
        float emSize,
#pragma warning restore xUnit1039
        FontStyle style, GraphicsUnit unit)
    {
        try
        {
            using Font font = new(fontFamily, emSize, style, unit);
            VerifyFont(font, fontFamily.Name, emSize, style, unit, 1, false);
        }
        finally
        {
            fontFamily.Dispose();
        }
    }

    // Creating a font from an installed family name resolves that family and records the requested name.
    [Theory]
    [MemberData(nameof(Ctor_Family_Size_Style_Unit_TestData))]
    public void Ctor_FamilyName_Size_Style_Unit(FontFamily fontFamily,
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts integers to float.
        float emSize,
#pragma warning restore xUnit1039
        FontStyle style, GraphicsUnit unit)
    {
        try
        {
            using Font font = new(fontFamily.Name, emSize, style, unit);
            VerifyFont(font, fontFamily.Name, emSize, style, unit, 1, false);
            Assert.Equal(fontFamily.Name, font.OriginalFontName);
        }
        finally
        {
            fontFamily.Dispose();
        }
    }

    public static IEnumerable<TheoryDataRow<FontFamily, object, FontStyle, GraphicsUnit, int>> Ctor_Family_Size_Style_Unit_GdiCharSet_TestData()
    {
        yield return new(FontFamily.GenericMonospace, 1, FontStyle.Bold, GraphicsUnit.Document, 0);
        yield return new(FontFamily.GenericSerif, 2, FontStyle.Italic, GraphicsUnit.Inch, 1);
        yield return new(FontFamily.GenericSansSerif, 3, FontStyle.Regular, GraphicsUnit.Millimeter, 255);
        yield return new(FontFamily.GenericSerif, 4, FontStyle.Strikeout, GraphicsUnit.Point, 10);
        yield return new(FontFamily.GenericSerif, float.MaxValue, FontStyle.Underline, GraphicsUnit.Pixel, 10);
        yield return new(FontFamily.GenericSerif, 16, (FontStyle)(-1), GraphicsUnit.World, 8);
        yield return new(FontFamily.GenericSerif, 16, (FontStyle)int.MinValue, GraphicsUnit.Millimeter, 127);
        yield return new(FontFamily.GenericSerif, 16, (FontStyle)int.MaxValue, GraphicsUnit.Millimeter, 200);
    }

    [Theory]
    [MemberData(nameof(Ctor_Family_Size_Style_Unit_GdiCharSet_TestData))]
    public void Ctor_Family_Size_Style_Unit_GdiCharSet(FontFamily fontFamily,
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts integers to float.
        float emSize,
#pragma warning restore xUnit1039
        FontStyle style, GraphicsUnit unit,
#pragma warning disable xUnit1039 // Preserve boxed integer character sets; xUnit converts them to byte.
        byte gdiCharSet)
#pragma warning restore xUnit1039
    {
        try
        {
            using Font font = new(fontFamily, emSize, style, unit, gdiCharSet);
            VerifyFont(font, fontFamily.Name, emSize, style, unit, gdiCharSet, false);
        }
        finally
        {
            fontFamily.Dispose();
        }
    }

    // Creating a font from an installed family name resolves that family and records the requested name.
    [Theory]
    [MemberData(nameof(Ctor_Family_Size_Style_Unit_GdiCharSet_TestData))]
    public void Ctor_FamilyName_Size_Style_Unit_GdiCharSet(FontFamily fontFamily,
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts integers to float.
        float emSize,
#pragma warning restore xUnit1039
        FontStyle style, GraphicsUnit unit,
#pragma warning disable xUnit1039 // Preserve boxed integer character sets; xUnit converts them to byte.
        byte gdiCharSet)
#pragma warning restore xUnit1039
    {
        try
        {
            using Font font = new(fontFamily.Name, emSize, style, unit, gdiCharSet);
            VerifyFont(font, fontFamily.Name, emSize, style, unit, gdiCharSet, false);
            Assert.Equal(fontFamily.Name, font.OriginalFontName);
        }
        finally
        {
            fontFamily.Dispose();
        }
    }

    public static IEnumerable<TheoryDataRow<FontFamily, object, FontStyle, GraphicsUnit, int, bool>> Ctor_Family_Size_Style_Unit_GdiCharSet_GdiVerticalFont_TestData()
    {
        yield return new(FontFamily.GenericMonospace, 1, FontStyle.Bold, GraphicsUnit.Document, 0, true);
        yield return new(FontFamily.GenericSerif, 2, FontStyle.Italic, GraphicsUnit.Inch, 1, false);
        yield return new(FontFamily.GenericSansSerif, 3, FontStyle.Regular, GraphicsUnit.Millimeter, 255, true);
        yield return new(FontFamily.GenericSerif, 4, FontStyle.Strikeout, GraphicsUnit.Point, 10, false);
        yield return new(FontFamily.GenericSerif, float.MaxValue, FontStyle.Underline, GraphicsUnit.Pixel, 10, true);
        yield return new(FontFamily.GenericSerif, 16, (FontStyle)(-1), GraphicsUnit.World, 8, false);
        yield return new(FontFamily.GenericSerif, 16, (FontStyle)int.MinValue, GraphicsUnit.Millimeter, 127, true);
        yield return new(FontFamily.GenericSerif, 16, (FontStyle)int.MaxValue, GraphicsUnit.Millimeter, 200, false);
    }

    [Theory]
    [MemberData(nameof(Ctor_Family_Size_Style_Unit_GdiCharSet_GdiVerticalFont_TestData))]
    public void Ctor_Family_Size_Style_Unit_GdiCharSet_GdiVerticalFont(FontFamily fontFamily,
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts integers to float.
        float emSize,
#pragma warning restore xUnit1039
        FontStyle style, GraphicsUnit unit,
#pragma warning disable xUnit1039 // Preserve boxed integer character sets; xUnit converts them to byte.
        byte gdiCharSet,
#pragma warning restore xUnit1039
        bool gdiVerticalFont)
    {
        try
        {
            using Font font = new(fontFamily, emSize, style, unit, gdiCharSet, gdiVerticalFont);
            VerifyFont(font, fontFamily.Name, emSize, style, unit, gdiCharSet, gdiVerticalFont);
        }
        finally
        {
            fontFamily.Dispose();
        }
    }

    // Creating a font from an installed family name resolves that family and records the requested name.
    [Theory]
    [MemberData(nameof(Ctor_Family_Size_Style_Unit_GdiCharSet_GdiVerticalFont_TestData))]
    public void Ctor_FamilyName_Size_Style_Unit_GdiCharSet_GdiVerticalFont(FontFamily fontFamily,
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts integers to float.
        float emSize,
#pragma warning restore xUnit1039
        FontStyle style, GraphicsUnit unit,
#pragma warning disable xUnit1039 // Preserve boxed integer character sets; xUnit converts them to byte.
        byte gdiCharSet,
#pragma warning restore xUnit1039
        bool gdiVerticalFont)
    {
        try
        {
            using Font font = new(fontFamily.Name, emSize, style, unit, gdiCharSet, gdiVerticalFont);
            VerifyFont(font, fontFamily.Name, emSize, style, unit, gdiCharSet, gdiVerticalFont);
            Assert.Equal(fontFamily.Name, font.OriginalFontName);
        }
        finally
        {
            fontFamily.Dispose();
        }
    }

    // A family name prefixed with '@' requests a GDI vertical font: every name overload without an explicit
    // vertical flag strips the prefix from the resolved name, keeps it in OriginalFontName and sets GdiVerticalFont.
    [Theory]
    [InlineData("Size")]
    [InlineData("Size_Style")]
    [InlineData("Size_Unit")]
    [InlineData("Size_Style_Unit")]
    [InlineData("Size_Style_Unit_GdiCharSet")]
    public void Ctor_FamilyNamePrefixedWithAtSign_StripsSign(string overload)
    {
        using FontFamily family = FontFamily.GenericMonospace;
        using Font font = CreateFontFromName(overload, $"@{family.Name}");
        Assert.Equal(family.Name, font.Name);
        Assert.Equal($"@{family.Name}", font.OriginalFontName);
        Assert.True(font.GdiVerticalFont);
    }

    // When the vertical flag is passed explicitly, the '@' prefix is still stripped from the family name, but the
    // flag alone decides GdiVerticalFont.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ctor_FamilyNamePrefixedWithAtSign_ExplicitGdiVerticalFont_UsesFlag(bool gdiVerticalFont)
    {
        using FontFamily family = FontFamily.GenericMonospace;
        using Font font = new($"@{family.Name}", 10, FontStyle.Bold, GraphicsUnit.Pixel, 2, gdiVerticalFont);
        VerifyFont(font, family.Name, 10, FontStyle.Bold, GraphicsUnit.Pixel, 2, gdiVerticalFont);
        Assert.Equal($"@{family.Name}", font.OriginalFontName);
    }

    // A family name that doesn't resolve to an installed family falls back to the generic sans-serif family,
    // while the requested name, including any vertical prefix, is preserved as OriginalFontName and an explicit
    // vertical flag is kept as passed.
    [Theory]
    [InlineData("NoSuchFontFamilyForFontTests", false)]
    [InlineData("@NoSuchFontFamilyForFontTests", true)]
    [InlineData("", false)]
    [InlineData("@", true)]
    [InlineData(null, false)]
    public void Ctor_UnresolvedFamilyName_FallsBackToGenericSansSerif(string? familyName, bool expectedGdiVerticalFont)
    {
        using FontFamily sansSerif = FontFamily.GenericSansSerif;

        using Font font = new(familyName!, 10);
        VerifyFont(font, sansSerif.Name, 10, FontStyle.Regular, GraphicsUnit.Point, 1, expectedGdiVerticalFont);
        Assert.Equal(familyName, font.OriginalFontName);

        using Font explicitFont = new(familyName!, 12, FontStyle.Italic, GraphicsUnit.Pixel, 2, gdiVerticalFont: false);
        VerifyFont(explicitFont, sansSerif.Name, 12, FontStyle.Italic, GraphicsUnit.Pixel, 2, false);
        Assert.Equal(familyName, explicitFont.OriginalFontName);

        using Font explicitVerticalFont = new(familyName!, 12, FontStyle.Italic, GraphicsUnit.Pixel, 2, gdiVerticalFont: true);
        VerifyFont(explicitVerticalFont, sansSerif.Name, 12, FontStyle.Italic, GraphicsUnit.Pixel, 2, true);
        Assert.Equal(familyName, explicitVerticalFont.OriginalFontName);
    }

    // Creating a font from a FontFamily records no original font name.
    [Fact]
    public void Ctor_Family_OriginalFontNameIsNull()
    {
        using FontFamily family = FontFamily.GenericSerif;
        using Font font = new(family, 10, FontStyle.Bold, GraphicsUnit.Pixel, 2, gdiVerticalFont: true);
        Assert.Null(font.OriginalFontName);
    }

    // The prototype constructor keeps the prototype's family, size, unit and original name, applies the new style,
    // and resets the GDI character set and vertical flag to their defaults.
    [Theory]
    [InlineData(FontStyle.Regular)]
    [InlineData(FontStyle.Bold | FontStyle.Italic)]
    [InlineData(FontStyle.Underline | FontStyle.Strikeout)]
    [InlineData(FontStyle.Bold | FontStyle.Italic | FontStyle.Underline | FontStyle.Strikeout)]
    public void Ctor_Prototype_Style_CopiesPrototypeAttributes(FontStyle newStyle)
    {
        using FontFamily family = FontFamily.GenericSerif;
        using Font prototype = new($"@{family.Name}", 12.5f, FontStyle.Bold, GraphicsUnit.Millimeter, 10, gdiVerticalFont: true);

        using Font font = new(prototype, newStyle);
        VerifyFont(font, family.Name, 12.5f, newStyle, GraphicsUnit.Millimeter, 1, false);
        Assert.Equal($"@{family.Name}", font.OriginalFontName);
    }

    [Fact]
    public void Ctor_NullFont_ThrowsNullReferenceException()
    {
        Assert.Throws<NullReferenceException>(() => new Font(null, FontStyle.Regular));
    }

    // A disposed prototype still supplies its managed family, size and unit to the new font.
    [Fact]
    public void Ctor_DisposedFont_Success()
    {
        using FontFamily family = FontFamily.GenericSerif;
        Font font = new(family, 10);
        font.Dispose();

        using Font copy = new(font, FontStyle.Italic);
        VerifyFont(copy, family.Name, 10, FontStyle.Italic, GraphicsUnit.Point, 1, false);
        Assert.Null(copy.OriginalFontName);
    }

    [Fact]
    public void Ctor_NullFamily_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException>("family", () => new Font((FontFamily)null, 10));
        AssertExtensions.Throws<ArgumentNullException>("family", () => new Font((FontFamily)null, 10, FontStyle.Italic));
        AssertExtensions.Throws<ArgumentNullException>("family", () => new Font((FontFamily)null, 10, GraphicsUnit.Display));
        AssertExtensions.Throws<ArgumentNullException>("family", () => new Font((FontFamily)null, 10, FontStyle.Italic, GraphicsUnit.Display));
        AssertExtensions.Throws<ArgumentNullException>("family", () => new Font((FontFamily)null, 10, FontStyle.Italic, GraphicsUnit.Display, 10));
        AssertExtensions.Throws<ArgumentNullException>("family", () => new Font((FontFamily)null, 10, FontStyle.Italic, GraphicsUnit.Display, 10, gdiVerticalFont: true));
    }

    [Fact]
    public void Ctor_DisposedFamily_ThrowsArgumentException()
    {
        using PrivateFontCollection collection = new();
        collection.AddFontFile(Helpers.GetTestFontPath("CodeNewRoman.otf"));

        FontFamily family = new("Code New Roman", collection);
        family.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => new Font(family, 10));
        AssertExtensions.Throws<ArgumentException>(null, () => new Font(family, 10, FontStyle.Italic));
        AssertExtensions.Throws<ArgumentException>(null, () => new Font(family, 10, GraphicsUnit.Display));
        AssertExtensions.Throws<ArgumentException>(null, () => new Font(family, 10, FontStyle.Italic, GraphicsUnit.Display));
        AssertExtensions.Throws<ArgumentException>(null, () => new Font(family, 10, FontStyle.Italic, GraphicsUnit.Display, 10));
        AssertExtensions.Throws<ArgumentException>(null, () => new Font(family, 10, FontStyle.Italic, GraphicsUnit.Display, 10, gdiVerticalFont: true));
    }

    // Sizes that are zero (including negative zero), negative, NaN or infinite are rejected by every family and
    // family-name constructor.
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(-0.0f)]
    [InlineData(-float.Epsilon)]
    [InlineData(float.MinValue)]
    [InlineData(float.NaN)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(float.PositiveInfinity)]
    public void Ctor_InvalidEmSize_ThrowsArgumentException(float emSize)
    {
        using FontFamily family = FontFamily.GenericSansSerif;
        AssertExtensions.Throws<ArgumentException>("emSize", () => new Font(family, emSize));
        AssertExtensions.Throws<ArgumentException>("emSize", () => new Font(family.Name, emSize));
        AssertExtensions.Throws<ArgumentException>("emSize", () => new Font(family, emSize, FontStyle.Italic));
        AssertExtensions.Throws<ArgumentException>("emSize", () => new Font(family.Name, emSize, FontStyle.Italic));
        AssertExtensions.Throws<ArgumentException>("emSize", () => new Font(family, emSize, GraphicsUnit.Document));
        AssertExtensions.Throws<ArgumentException>("emSize", () => new Font(family.Name, emSize, GraphicsUnit.Document));
        AssertExtensions.Throws<ArgumentException>("emSize", () => new Font(family, emSize, FontStyle.Italic, GraphicsUnit.Document));
        AssertExtensions.Throws<ArgumentException>("emSize", () => new Font(family.Name, emSize, FontStyle.Italic, GraphicsUnit.Document));
        AssertExtensions.Throws<ArgumentException>("emSize", () => new Font(family, emSize, FontStyle.Italic, GraphicsUnit.Document, 10));
        AssertExtensions.Throws<ArgumentException>("emSize", () => new Font(family.Name, emSize, FontStyle.Italic, GraphicsUnit.Document, 10));
        AssertExtensions.Throws<ArgumentException>("emSize", () => new Font(family, emSize, FontStyle.Italic, GraphicsUnit.Document, 10, gdiVerticalFont: true));
        AssertExtensions.Throws<ArgumentException>("emSize", () => new Font(family.Name, emSize, FontStyle.Italic, GraphicsUnit.Document, 10, gdiVerticalFont: true));
    }

    [Theory]
    [InlineData(GraphicsUnit.Display)]
    [InlineData(GraphicsUnit.World - 1)]
    [InlineData(GraphicsUnit.Millimeter + 1)]
    public void Ctor_InvalidUnit_ThrowsArgumentException(GraphicsUnit unit)
    {
        using FontFamily family = FontFamily.GenericSansSerif;
        AssertExtensions.Throws<ArgumentException>(null, () => new Font(family, 10, unit));
        AssertExtensions.Throws<ArgumentException>(null, () => new Font(family.Name, 10, unit));
        AssertExtensions.Throws<ArgumentException>(null, () => new Font(family, 10, FontStyle.Italic, unit));
        AssertExtensions.Throws<ArgumentException>(null, () => new Font(family.Name, 10, FontStyle.Italic, unit));
        AssertExtensions.Throws<ArgumentException>(null, () => new Font(family, 10, FontStyle.Italic, unit, 10));
        AssertExtensions.Throws<ArgumentException>(null, () => new Font(family.Name, 10, FontStyle.Italic, unit, 10));
        AssertExtensions.Throws<ArgumentException>(null, () => new Font(family, 10, FontStyle.Italic, unit, 10, gdiVerticalFont: true));
        AssertExtensions.Throws<ArgumentException>(null, () => new Font(family.Name, 10, FontStyle.Italic, unit, 10, gdiVerticalFont: true));
    }

    [Fact]
    public void Clone_Invoke_ReturnsExpected()
    {
        using FontFamily family = FontFamily.GenericSansSerif;
        using Font font = new(family, 10, FontStyle.Bold, GraphicsUnit.Inch, 10, gdiVerticalFont: true);
        Font clone = Assert.IsType<Font>(font.Clone());
        Assert.NotSame(font, clone);

        Assert.Equal(font.Name, clone.FontFamily.Name);
        Assert.Equal(font.Size, clone.Size);
        Assert.Equal(font.Style, clone.Style);
        Assert.Equal(font.Unit, clone.Unit);
        Assert.Equal(font.GdiCharSet, clone.GdiCharSet);
        Assert.Equal(font.GdiVerticalFont, clone.GdiVerticalFont);
    }

    [Fact]
    public void Clone_DisposedFont_ThrowsArgumentException()
    {
        using FontFamily family = FontFamily.GenericSansSerif;
        Font font = new(family, 10);
        font.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, font.Clone);
    }

    public static IEnumerable<TheoryDataRow<Font, object?, bool>> Equals_TestData()
    {
        FontFamily family = FontFamily.GenericSansSerif;
        Font font = new(family, 10, FontStyle.Bold, GraphicsUnit.Inch, 10, gdiVerticalFont: true);

        yield return new(font, font, true);
        yield return new((Font)font.Clone(), new Font(family, 10, FontStyle.Bold, GraphicsUnit.Inch, 10, gdiVerticalFont: true), false);
        yield return new((Font)font.Clone(), new Font(family, 9, FontStyle.Bold, GraphicsUnit.Inch, 10, gdiVerticalFont: true), false);
        yield return new((Font)font.Clone(), new Font(family, 10, FontStyle.Italic, GraphicsUnit.Millimeter, 10, gdiVerticalFont: true), false);
        yield return new((Font)font.Clone(), new Font(family, 10, FontStyle.Bold, GraphicsUnit.Inch, 9, gdiVerticalFont: true), false);
        yield return new((Font)font.Clone(), new Font(family, 10, FontStyle.Bold, GraphicsUnit.Inch, 10, gdiVerticalFont: false), false);

        yield return new(new Font(family, 10), new(), false);
        yield return new(new Font(family, 10), null, false);
    }

    [Theory]
    [MemberData(nameof(Equals_TestData))]
    public void Equals_Other_ReturnsExpected(Font font, object? other, bool expected)
    {
        // Windows7 GDI+ returns different results than later versions of Windows.
        if (PlatformDetection.IsWindows7)
        {
            return;
        }

        try
        {
            Assert.Equal(expected, font.Equals(other));
            Assert.Equal(font.GetHashCode(), font.GetHashCode());
        }
        finally
        {
            font.Dispose();
            if (other is Font otherFont && !ReferenceEquals(font, otherFont))
            {
                otherFont.Dispose();
            }
        }
    }

    [Fact]
    public void FromHdc_ZeroHdc_ThrowsArgumentException()
    {
        AssertExtensions.Throws<ArgumentException>(null, () => Font.FromHdc(IntPtr.Zero));
    }

    [Fact]
    public void FromHdc_GraphicsHdc_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        IntPtr hdc = graphics.GetHdc();
        try
        {
            AssertExtensions.Throws<ArgumentException>(null, () => Font.FromHdc(hdc));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void FromHfont_Zero_ThrowsArgumentException()
    {
        AssertExtensions.Throws<ArgumentException>(null, () => Font.FromHfont(IntPtr.Zero));
    }

    [Fact]
    public void GetHeight_Parameterless_ReturnsExpected()
    {
        using FontFamily family = FontFamily.GenericSansSerif;
        using Font font = new(family, 10);
        float height = font.GetHeight();
        AssertExtensions.GreaterThan(height, 0);

        Assert.Equal((int)Math.Ceiling(height), font.Height);
    }

    [Fact]
    public void GetHeight_Graphics_ReturnsExpected()
    {
        using FontFamily family = FontFamily.GenericSansSerif;
        using Font font = new(family, 10);
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Assert.Equal((double)font.GetHeight(graphics.DpiY), font.GetHeight(graphics), 5);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, -0.1571995)]
    [InlineData(1, 0.1571995)]
    [InlineData(float.NaN, float.NaN)]
    [InlineData(float.PositiveInfinity, float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity, float.NegativeInfinity)]
    public void GetHeight_Dpi_ReturnsExpected(float dpi, float expected)
    {
        using FontFamily family = FontFamily.GenericSansSerif;
        using Font font = new(family, 10);
        Assert.Equal((double)expected, font.GetHeight(dpi), 5);
    }

    [Fact]
    public void GetHeight_NullGraphics_ThrowsArgumentNullException()
    {
        using FontFamily family = FontFamily.GenericSansSerif;
        using Font font = new(family, 10);
        AssertExtensions.Throws<ArgumentNullException>("graphics", () => font.GetHeight(null));
    }

    [Fact]
    public void GetHeight_DisposedGraphics_ThrowsArgumentException()
    {
        using FontFamily family = FontFamily.GenericMonospace;
        using Font font = new(family, 10);
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>("graphics", () => font.GetHeight(graphics));
    }

    [Fact]
    public void GetHeight_Disposed_ThrowsArgumentException()
    {
        using FontFamily family = FontFamily.GenericSansSerif;
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Font font = new(family, 10);
        font.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => font.GetHeight());
        AssertExtensions.Throws<ArgumentException>(null, () => font.GetHeight(10));
        AssertExtensions.Throws<ArgumentException>(null, () => font.GetHeight(graphics));
    }

    [Theory]
    [InlineData(FontStyle.Bold, int.MinValue, 0)]
    [InlineData(FontStyle.Bold, -2147483099, 0)]
    [InlineData(FontStyle.Regular, -2147483098, 0)]
    [InlineData(FontStyle.Regular, -1, 0)]
    [InlineData(FontStyle.Regular, 0, 0)]
    [InlineData(FontStyle.Regular, 300, 0)]
    [InlineData(FontStyle.Regular, 400, 0)]
    [InlineData(FontStyle.Strikeout | FontStyle.Underline | FontStyle.Italic, 549, 1)]
    [InlineData(FontStyle.Strikeout | FontStyle.Underline | FontStyle.Italic | FontStyle.Bold, 550, 1)]
    [InlineData(FontStyle.Strikeout | FontStyle.Underline | FontStyle.Bold | FontStyle.Italic, int.MaxValue, 1)]
    public void FromLogFont_ValidLogFont_ReturnsExpected(FontStyle fontStyle, int weight, byte charSet)
    {
        // The boundary values of the weight that is considered Bold are different between Windows 7 and Windows 8.
        if (PlatformDetection.IsWindows7 || PlatformDetection.IsWindows8x)
        {
            return;
        }

        using FontFamily family = FontFamily.GenericMonospace;
        LOGFONT logFont = new()
        {
            lfFaceName = family.Name,
            lfWeight = weight,
            lfItalic = (fontStyle & FontStyle.Italic) != 0 ? (byte)1 : (byte)0,
            lfStrikeOut = (fontStyle & FontStyle.Strikeout) != 0 ? (byte)1 : (byte)0,
            lfUnderline = (fontStyle & FontStyle.Underline) != 0 ? (byte)1 : (byte)0,
            lfCharSet = charSet
        };
        using Font font = Font.FromLogFont(logFont);
        VerifyFont(font, family.Name, font.Size, fontStyle, GraphicsUnit.World, charSet, expectedGdiVerticalFont: false);
    }

    [Fact]
    public void FromLogFont_NullLogFont_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        IntPtr hdc = graphics.GetHdc();
        try
        {
            if (PlatformDetection.IsNetFramework)
            {
                AssertExtensions.Throws<ArgumentException>(null, () => Font.FromLogFont(null));
                AssertExtensions.Throws<ArgumentException>(null, () => Font.FromLogFont(null, hdc));
            }
            else
            {
                AssertExtensions.Throws<ArgumentNullException>("lf", () => Font.FromLogFont(null));
                AssertExtensions.Throws<ArgumentNullException>("lf", () => Font.FromLogFont(null, hdc));
            }
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void FromLogFont_InvalidLogFont_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        IntPtr hdc = graphics.GetHdc();
        try
        {
            LOGFONT logFont = new();
            AssertExtensions.Throws<ArgumentException>(null, () => Font.FromLogFont(logFont));
            AssertExtensions.Throws<ArgumentException>(null, () => Font.FromLogFont(logFont, hdc));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void FromLogFont_UnblittableStruct()
    {
        const byte OUT_TT_ONLY_PRECIS = 7;
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            UnblittableLOGFONT logFont = new()
            {
                lfOutPrecision = OUT_TT_ONLY_PRECIS
            };

            using Font font = Font.FromLogFont(logFont);
            Assert.NotNull(font);
            Assert.NotEmpty(font.Name);
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Serializable]
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    public struct UnblittableLOGFONT
    {
        public int lfHeight;
        public int lfWidth;
        public int lfEscapement;
        public int lfOrientation;
        public int lfWeight;
        public byte lfItalic;
        public byte lfUnderline;
        public byte lfStrikeOut;
        public byte lfCharSet;
        public byte lfOutPrecision;
        public byte lfClipPrecision;
        public byte lfQuality;
        public byte lfPitchAndFamily;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string lfFaceName;
    }

    // SizeInPoints converts the em-size of physical units (points, inches, millimeters and 1/300 inch document
    // units) to points by their fixed ratio. Pixel and world sizes depend on the screen resolution, so only a
    // positive result is checked for them.
    [Theory]
    [InlineData(GraphicsUnit.Document, 72f / 300f)]
    [InlineData(GraphicsUnit.Inch, 72f)]
    [InlineData(GraphicsUnit.Millimeter, 72f / 25.4f)]
    [InlineData(GraphicsUnit.Pixel, float.NaN)]
    [InlineData(GraphicsUnit.Point, 1f)]
    [InlineData(GraphicsUnit.World, float.NaN)]
    public void SizeInPoints_Get_ReturnsExpected(GraphicsUnit unit, float pointsPerUnit)
    {
        using FontFamily family = FontFamily.GenericMonospace;
        using Font font = new(family, 10, unit);
        float sizeInPoints = font.SizeInPoints;
        if (unit == GraphicsUnit.Point)
        {
            Assert.Equal(font.Size, sizeInPoints);
        }
        else if (float.IsNaN(pointsPerUnit))
        {
            Assert.True(sizeInPoints > 0);
        }
        else
        {
            float expected = font.Size * pointsPerUnit;
            Assert.Equal(expected, sizeInPoints, expected * 1e-4f);
        }

        Assert.Equal(10, font.Size);
        Assert.Equal(unit, font.Unit);
    }

    [Theory]
    [InlineData(FontStyle.Strikeout | FontStyle.Bold | FontStyle.Italic, 255, true, "@", 700)]
    [InlineData(FontStyle.Regular, 0, false, "", 400)]
    [InlineData(FontStyle.Regular, 10, false, "", 400)]
    public void ToLogFont_Invoke_ReturnsExpected(FontStyle fontStyle, byte gdiCharSet, bool gdiVerticalFont, string expectedNamePrefix, int expectedWeight)
    {
        using FontFamily family = FontFamily.GenericMonospace;
        using Font font = new(family, 10, fontStyle, GraphicsUnit.Point, gdiCharSet, gdiVerticalFont);
        LOGFONT logFont = new();
        font.ToLogFont(logFont);

        Assert.Equal(-13, logFont.lfHeight);
        Assert.Equal(0, logFont.lfWidth);
        Assert.Equal(0, logFont.lfEscapement);
        Assert.Equal(0, logFont.lfOrientation);
        Assert.Equal(expectedWeight, logFont.lfWeight);
        Assert.Equal(font.Italic ? 1 : 0, logFont.lfItalic);
        Assert.Equal(font.Underline ? 1 : 0, logFont.lfUnderline);
        Assert.Equal(font.Strikeout ? 1 : 0, logFont.lfStrikeOut);
        Assert.Equal(SystemFonts.DefaultFont.GdiCharSet <= 2 ? font.GdiCharSet : SystemFonts.DefaultFont.GdiCharSet, logFont.lfCharSet);
        Assert.Equal(0, logFont.lfOutPrecision);
        Assert.Equal(0, logFont.lfClipPrecision);
        Assert.Equal(0, logFont.lfQuality);
        Assert.Equal(0, logFont.lfPitchAndFamily);
        Assert.Equal($"{expectedNamePrefix}{family.Name}", logFont.lfFaceName);
    }

    [Theory]
    [InlineData(TextRenderingHint.SystemDefault)]
    [InlineData(TextRenderingHint.AntiAlias)]
    [InlineData(TextRenderingHint.AntiAliasGridFit)]
    [InlineData(TextRenderingHint.SingleBitPerPixel)]
    [InlineData(TextRenderingHint.SingleBitPerPixelGridFit)]
    [InlineData(TextRenderingHint.ClearTypeGridFit)]
    public void ToLogFont_InvokeGraphics_ReturnsExpected(TextRenderingHint textRenderingHint)
    {
        using FontFamily family = FontFamily.GenericMonospace;
        using Font font = new(family, 10);
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.TextRenderingHint = textRenderingHint;

        LOGFONT logFont = new();
        font.ToLogFont(logFont, graphics);

        Assert.Equal(-13, logFont.lfHeight);
        Assert.Equal(0, logFont.lfWidth);
        Assert.Equal(0, logFont.lfEscapement);
        Assert.Equal(0, logFont.lfOrientation);
        Assert.Equal(400, logFont.lfWeight);
        Assert.Equal(0, logFont.lfItalic);
        Assert.Equal(0, logFont.lfUnderline);
        Assert.Equal(0, logFont.lfStrikeOut);
        Assert.Equal(SystemFonts.DefaultFont.GdiCharSet <= 2 ? font.GdiCharSet : SystemFonts.DefaultFont.GdiCharSet, logFont.lfCharSet);
        Assert.Equal(0, logFont.lfOutPrecision);
        Assert.Equal(0, logFont.lfClipPrecision);
        Assert.Equal(0, logFont.lfQuality);
        Assert.Equal(0, logFont.lfPitchAndFamily);
        Assert.Equal(family.Name, logFont.lfFaceName);
    }

    [Fact]
    public void ToLogFont_NullLogFont_ThrowsArgumentNullException()
    {
        using FontFamily family = FontFamily.GenericMonospace;
        using Font font = new(family, 10);
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Assert.Throws<ArgumentNullException>(() => font.ToLogFont(null));
        Assert.Throws<ArgumentNullException>(() => font.ToLogFont(null, graphics));
    }

    [Fact]
    public void ToLogFont_NullGraphics_ThrowsArgumentNullException()
    {
        using FontFamily family = FontFamily.GenericMonospace;
        using Font font = new(family, 10);
        AssertExtensions.Throws<ArgumentNullException>("graphics", () => font.ToLogFont(new LOGFONT(), null));
    }

    [Fact]
    public void ToLogFont_DisposedGraphics_ThrowsArgumentException()
    {
        using FontFamily family = FontFamily.GenericMonospace;
        using Font font = new(family, 10);
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        Assert.Throws<ArgumentException>(() => font.ToLogFont(new LOGFONT(), graphics));
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public class LOGFONT
    {
        public int lfHeight;
        public int lfWidth;
        public int lfEscapement;
        public int lfOrientation;
        public int lfWeight;
        public byte lfItalic;
        public byte lfUnderline;
        public byte lfStrikeOut;
        public byte lfCharSet;
        public byte lfOutPrecision;
        public byte lfClipPrecision;
        public byte lfQuality;
        public byte lfPitchAndFamily;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string lfFaceName;
    }

    [Fact]
    public void ToHfont_SimpleFont_Roundtrips()
    {
        using FontFamily family = FontFamily.GenericSansSerif;
        using Font font = new(family, 10);
        IntPtr hfont = font.ToHfont();
        Assert.NotEqual(IntPtr.Zero, hfont);
        Assert.NotEqual(hfont, font.ToHfont());

        Font newFont = Font.FromHfont(hfont);
        Assert.Equal(font.Name, newFont.Name);
    }

    [Fact]
    public void ToHfont_ComplicatedFont_DoesNotRoundtrip()
    {
        using FontFamily family = FontFamily.GenericSansSerif;
        using Font font = new(family, 10, FontStyle.Bold, GraphicsUnit.Inch, 10, gdiVerticalFont: true);
        IntPtr hfont = font.ToHfont();
        Assert.NotEqual(IntPtr.Zero, hfont);
        Assert.NotEqual(hfont, font.ToHfont());

        Font newFont = Font.FromHfont(hfont);
        Assert.NotEqual(font.Name, newFont.Name);
    }

    [Fact]
    public void ToHfont_Disposed_ThrowsArgumentException()
    {
        using FontFamily family = FontFamily.GenericSansSerif;
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Font font = new(family, 10);
        font.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => font.ToHfont());
    }

    [Fact]
    public void ToString_Invoke_ReturnsExpected()
    {
        using FontFamily family = FontFamily.GenericSansSerif;
        using Font font = new(family, 10, FontStyle.Bold, GraphicsUnit.Inch, 10, gdiVerticalFont: true);
        Assert.Equal($"[Font: Name={family.Name}, Size=10, Units=4, GdiCharSet=10, GdiVerticalFont=True]", font.ToString());
    }

    private static Font CreateFontFromName(string overload, string familyName) => overload switch
    {
        "Size" => new(familyName, 10),
        "Size_Style" => new(familyName, 10, FontStyle.Bold),
        "Size_Unit" => new(familyName, 10, GraphicsUnit.Pixel),
        "Size_Style_Unit" => new(familyName, 10, FontStyle.Bold, GraphicsUnit.Pixel),
        "Size_Style_Unit_GdiCharSet" => new(familyName, 10, FontStyle.Bold, GraphicsUnit.Pixel, 2),
        _ => throw new ArgumentOutOfRangeException(nameof(overload))
    };

    private static void VerifyFont(Font font, string expectedName, float expectedEmSize, FontStyle expectedStyle, GraphicsUnit expectedUnit, byte expectedGdiCharset, bool expectedGdiVerticalFont)
    {
        Assert.Equal(expectedName, font.Name);
        Assert.Equal(expectedEmSize, font.Size);

        Assert.Equal(expectedStyle, font.Style);
        Assert.Equal((expectedStyle & FontStyle.Bold) != 0, font.Bold);
        Assert.Equal((expectedStyle & FontStyle.Italic) != 0, font.Italic);
        Assert.Equal((expectedStyle & FontStyle.Strikeout) != 0, font.Strikeout);
        Assert.Equal((expectedStyle & FontStyle.Underline) != 0, font.Underline);

        Assert.Equal(expectedUnit, font.Unit);
        Assert.Equal(expectedGdiCharset, font.GdiCharSet);
        Assert.Equal(expectedGdiVerticalFont, font.GdiVerticalFont);

        Assert.False(font.IsSystemFont);
        Assert.Empty(font.SystemFontName);
    }

    [Fact]
    public void GetHashCode_DifferentNameSameSizeStyleUnit_HashCodeIsNotSame()
    {
        using FontFamily family1 = FontFamily.GenericSansSerif;
        using Font font1 = new(family1, 1, FontStyle.Bold, GraphicsUnit.Point);

        using FontFamily family2 = FontFamily.GenericMonospace;
        using Font font2 = new(family2, 1, FontStyle.Bold, GraphicsUnit.Point);
        // This test depends on machine setup and whether the fonts we use are installed or not.
        // If not installed we could get the same font for the two Font families we are testing for.
        if (font1.Name.Equals(font2.Name, StringComparison.OrdinalIgnoreCase))
            return;

        Assert.NotEqual(font1.GetHashCode(), font2.GetHashCode());
    }

    [Fact]
    public void Clone_DisposeEitherCopy_OtherCopyRemainsUsable()
    {
        // A clone owns its own native font: disposing the clone must not invalidate the source, and
        // disposing the source must not invalidate the clone.
        using FontFamily family = FontFamily.GenericSansSerif;
        Font source = new(family, 12, FontStyle.Italic, GraphicsUnit.Point, gdiCharSet: 2, gdiVerticalFont: true);
        Font clone = (Font)source.Clone();

        clone.Dispose();
        using (Font secondClone = (Font)source.Clone())
        {
            VerifyFont(secondClone, family.Name, 12, FontStyle.Italic, GraphicsUnit.Point, 2, expectedGdiVerticalFont: true);
        }

        Font survivingClone = (Font)source.Clone();
        source.Dispose();
        try
        {
            using Font cloneOfClone = (Font)survivingClone.Clone();
            VerifyFont(cloneOfClone, family.Name, 12, FontStyle.Italic, GraphicsUnit.Point, 2, expectedGdiVerticalFont: true);
            DeleteFontHandle(survivingClone.ToHfont());
        }
        finally
        {
            survivingClone.Dispose();
        }
    }

    [Fact]
    public void Clone_FinalizeClone_SourceRemainsUsable()
    {
        // Finalizing a clone detaches only the clone from its native font; the source stays usable.
        using FontFamily family = FontFamily.GenericSansSerif;
        using Font source = new(family, 10, FontStyle.Bold);
        Font clone = (Font)source.Clone();

        RunFinalizer(clone);

        using Font secondClone = (Font)source.Clone();
        VerifyFont(secondClone, family.Name, 10, FontStyle.Bold, GraphicsUnit.Point, 1, expectedGdiVerticalFont: false);
    }

    public static TheoryData<float, FontStyle, GraphicsUnit, byte, bool, bool> Equals_SingleFieldDiffers_TestData() => new()
    {
        // emSize, style, unit, gdiCharSet, gdiVerticalFont, hash code includes the differing field
        { 11, FontStyle.Regular, GraphicsUnit.Point, 1, false, true },
        { 10, FontStyle.Italic, GraphicsUnit.Point, 1, false, true },
        { 10, FontStyle.Regular, GraphicsUnit.Pixel, 1, false, true },
        { 10, FontStyle.Regular, GraphicsUnit.Point, 2, false, false },
        { 10, FontStyle.Regular, GraphicsUnit.Point, 1, true, false }
    };

    [Theory]
    [MemberData(nameof(Equals_SingleFieldDiffers_TestData))]
    public void Equals_SingleFieldDiffers_ReturnsFalseInBothDirections(
        float emSize,
        FontStyle style,
        GraphicsUnit unit,
        byte gdiCharSet,
        bool gdiVerticalFont,
        bool hashIncludesField)
    {
        // Equality compares family, size, style, unit, GDI character set and vertical flag, so changing any
        // single field breaks equality symmetrically. The hash code only combines name, style, size and unit,
        // so fonts differing only by GDI character set or vertical flag still share a hash code.
        using FontFamily family = FontFamily.GenericSansSerif;
        using Font baseline = new(family, 10, FontStyle.Regular, GraphicsUnit.Point, 1, gdiVerticalFont: false);
        using Font other = new(family, emSize, style, unit, gdiCharSet, gdiVerticalFont);

        Assert.False(baseline.Equals(other));
        Assert.False(other.Equals(baseline));

        if (!hashIncludesField)
        {
            Assert.Equal(baseline.GetHashCode(), other.GetHashCode());
        }
    }

    [Fact]
    public void Equals_SameValues_IsSymmetricWithMatchingHashCodes()
    {
        // Two independently constructed fonts with the same values are equal in both directions and, per the
        // hash code contract, have the same hash code.
        using FontFamily family = FontFamily.GenericSansSerif;
        using Font font1 = new(family, 10.5f, FontStyle.Bold | FontStyle.Underline, GraphicsUnit.Pixel, 2, gdiVerticalFont: true);
        using Font font2 = new(family, 10.5f, FontStyle.Bold | FontStyle.Underline, GraphicsUnit.Pixel, 2, gdiVerticalFont: true);

        Assert.True(font1.Equals(font2));
        Assert.True(font2.Equals(font1));
        Assert.True(font1.Equals((object)font1));
        Assert.Equal(font1.GetHashCode(), font2.GetHashCode());
    }

    [Fact]
    public void Equals_DisposedFonts_ComparesCachedValues()
    {
        // Equality, hash code and ToString use values cached at construction, so they keep working and stay
        // stable after the native fonts have been released.
        using FontFamily family = FontFamily.GenericSansSerif;
        Font font1 = new(family, 10, FontStyle.Bold);
        Font font2 = new(family, 10, FontStyle.Bold);
        int hashCode = font1.GetHashCode();
        string text = font1.ToString();

        font1.Dispose();
        font2.Dispose();

        Assert.True(font1.Equals(font2));
        Assert.Equal(hashCode, font1.GetHashCode());
        Assert.Equal(font1.GetHashCode(), font2.GetHashCode());
        Assert.Equal(text, font1.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    public void ToString_FractionalSize_UsesCurrentCulture(string cultureName)
    {
        // ToString formats the size with the current culture's decimal separator and keeps the rest of the
        // format fixed, including default GDI character set and vertical flag values.
        CultureInfo culture = CultureInfo.GetCultureInfo(cultureName);
        using ThreadCultureChange cultureChange = new(culture);
        using FontFamily family = FontFamily.GenericSansSerif;
        using Font font = new(family, 10.5f, FontStyle.Regular, GraphicsUnit.Pixel);

        string expectedSize = culture.Name == "de-DE" ? "10,5" : "10.5";
        Assert.Equal($"[Font: Name={family.Name}, Size={expectedSize}, Units=2, GdiCharSet=1, GdiVerticalFont=False]", font.ToString());
    }

    [Fact]
    public void GetObjectData_FontFromFamily_WritesNameSizeStyleAndUnitDeterministically()
    {
        // Binary serialization stores the family name, size, style and unit. Serializing twice, or after
        // disposal, produces the same values because they come from cached state.
        using FontFamily family = FontFamily.GenericSansSerif;
        Font font = new(family, 10.5f, FontStyle.Bold | FontStyle.Strikeout, GraphicsUnit.Millimeter, 2, gdiVerticalFont: true);

        SerializationInfo first = GetFontObjectData(font);
        SerializationInfo second = GetFontObjectData(font);
        font.Dispose();
        SerializationInfo afterDispose = GetFontObjectData(font);

        foreach (SerializationInfo info in new[] { first, second, afterDispose })
        {
            Assert.Equal(4, info.MemberCount);
            Assert.Equal(family.Name, info.GetString("Name"));
            Assert.Equal(10.5f, info.GetSingle("Size"));
            Assert.Equal(FontStyle.Bold | FontStyle.Strikeout, (FontStyle)info.GetValue("Style", typeof(FontStyle))!);
            Assert.Equal(GraphicsUnit.Millimeter, (GraphicsUnit)info.GetValue("Unit", typeof(GraphicsUnit))!);
        }
    }

    [Fact]
    public void SerializationConstructor_RoundTrip_PreservesSerializedFieldsOnly()
    {
        // Round-tripping restores name, size, style and unit. The GDI character set is not serialized, so
        // it resets to the default, and the vertical flag is only restored from an '@' name prefix.
        using FontFamily family = FontFamily.GenericSansSerif;
        using Font font = new(family, 10.5f, FontStyle.Italic, GraphicsUnit.Pixel, 2, gdiVerticalFont: true);

        using Font roundTripped = InvokeFontSerializationConstructor(GetFontObjectData(font));

        VerifyFont(roundTripped, family.Name, 10.5f, FontStyle.Italic, GraphicsUnit.Pixel, 1, expectedGdiVerticalFont: false);
        using Font roundTrippedAgain = InvokeFontSerializationConstructor(GetFontObjectData(roundTripped));
        Assert.True(roundTripped.Equals(roundTrippedAgain));
    }

    [Fact]
    public void SerializationConstructor_VerticalOriginalName_RestoresVerticalFont()
    {
        // A font created from an '@'-prefixed vertical name serializes that original name, so the
        // deserialized font is vertical again with the prefix stripped from its family name.
        using FontFamily family = FontFamily.GenericMonospace;
        using Font font = new($"@{family.Name}", 9, FontStyle.Underline, GraphicsUnit.Point);

        SerializationInfo info = GetFontObjectData(font);
        Assert.Equal($"@{family.Name}", info.GetString("Name"));

        using Font roundTripped = InvokeFontSerializationConstructor(info);
        Assert.Equal(family.Name, roundTripped.Name);
        Assert.Equal($"@{family.Name}", roundTripped.OriginalFontName);
        Assert.True(roundTripped.GdiVerticalFont);
        Assert.Equal(9f, roundTripped.Size);
        Assert.Equal(FontStyle.Underline, roundTripped.Style);
        Assert.Equal(GraphicsUnit.Point, roundTripped.Unit);
    }

    [Fact]
    public void Dispose_CalledTwice_InvalidatesNativeFontAndKeepsCachedValues()
    {
        // Disposal detaches the font from its native font, so native-backed operations fail afterwards;
        // disposing again is a no-op and cached properties remain readable.
        using FontFamily family = FontFamily.GenericSansSerif;
        Font font = new(family, 10, FontStyle.Bold, GraphicsUnit.Pixel);

        font.Dispose();
        font.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, font.Clone);
        Assert.Equal(family.Name, font.Name);
        Assert.Equal(10f, font.Size);
        Assert.Equal(FontStyle.Bold, font.Style);
        Assert.Equal(GraphicsUnit.Pixel, font.Unit);
    }

    [Theory]
    [InlineData(nameof(Font.FromHfont), false, false)]
    [InlineData(nameof(Font.FromHfont), true, false)]
    [InlineData(nameof(Font.FromLogFont), false, false)]
    [InlineData(nameof(Font.FromLogFont), true, false)]
    [InlineData(nameof(Font.FromHdc), false, false)]
    [InlineData(nameof(Font.FromHdc), true, false)]
    [InlineData(nameof(Font.FromHdc), false, true)]
    [InlineData(nameof(Font.FromHdc), true, true)]
    public void FromNativeSource_DisposeOrFinalize_LeavesCallerHandlesIntact(string factory, bool finalize, bool keepSourceSelected)
    {
        // A font created from caller-owned GDI objects copies what it needs: disposing or finalizing it
        // must not delete the caller's source HFONT or device context, or change what the caller has
        // selected into that DC. The source HFONT is deliberately not selected while the font is released,
        // because GDI refuses to delete a selected object and would hide an erroneous deletion; a second
        // caller-owned HFONT stays selected instead to detect selection changes. The rows that keep the
        // source HFONT selected verify that FromHdc fonts leave the very font they were created from selected.
        using FontFamily family = FontFamily.GenericSansSerif;
        using Font template = new(family, 10);
        using ObjectScope hfont = new((HGDIOBJ)template.ToHfont());
        Assert.False(hfont.HGDIOBJ.IsNull);
        using ObjectScope selectedFont = new((HGDIOBJ)template.ToHfont());
        Assert.False(selectedFont.HGDIOBJ.IsNull);
        using CreateDcScope hdc = new(default);
        Assert.False(hdc.IsNull);

        // The sentinel is selected before the font is created so that changes made by construction, as well as
        // by release, are detected.
        HGDIOBJ sentinel = keepSourceSelected ? hfont : selectedFont;
        HGDIOBJ previous = PInvokeCore.SelectObject(hdc, sentinel);
        Assert.False(previous.IsNull);
        try
        {
            Font font = CreateFontFromNativeSource(factory, hfont, hdc);
            Assert.Equal(family.Name, font.Name);

            // Reselecting returns the currently selected object, proving construction left the selection unchanged.
            Assert.Equal((nint)sentinel, (nint)PInvokeCore.SelectObject(hdc, sentinel));

            if (finalize)
            {
                RunFinalizer(font);
            }
            else
            {
                font.Dispose();
                AssertExtensions.Throws<ArgumentException>(null, font.Clone);
            }

            // The caller's selection is also unchanged after the font is released.
            Assert.Equal((nint)sentinel, (nint)PInvokeCore.SelectObject(hdc, sentinel));
        }
        finally
        {
            PInvokeCore.SelectObject(hdc, previous);
        }

        Assert.Equal(OBJ_TYPE.OBJ_FONT, (OBJ_TYPE)PInvokeCore.GetObjectType(hfont));
        Assert.Equal(OBJ_TYPE.OBJ_FONT, (OBJ_TYPE)PInvokeCore.GetObjectType(selectedFont));
        Assert.Equal(OBJ_TYPE.OBJ_MEMDC, (OBJ_TYPE)PInvokeCore.GetObjectType(hdc));

        using Font recreated = Font.FromHfont((nint)hfont.HGDIOBJ);
        Assert.Equal(family.Name, recreated.Name);
    }

    private static Font CreateFontFromNativeSource(string factory, HGDIOBJ hfont, HDC hdc)
    {
        if (factory == nameof(Font.FromHfont))
        {
            return Font.FromHfont((nint)hfont);
        }

        if (factory == nameof(Font.FromLogFont))
        {
            PInvokeCore.GetObject(hfont, out System.Drawing.Interop.LOGFONT logFont);

            return Font.FromLogFont(logFont, hdc);
        }

        // FromHdc reads the font selected into the DC; selecting it must not change the caller's selection.
        HGDIOBJ previous = PInvokeCore.SelectObject(hdc, hfont);
        Assert.False(previous.IsNull);
        try
        {
            Font font = Font.FromHdc(hdc);

            // Reselecting returns the currently selected object, proving FromHdc left the selection unchanged.
            Assert.Equal((nint)hfont, (nint)PInvokeCore.SelectObject(hdc, hfont));

            return font;
        }
        finally
        {
            PInvokeCore.SelectObject(hdc, previous);
        }
    }

    private static void RunFinalizer(Font font)
    {
        // Runs the finalizer deterministically instead of relying on GC timing, then verifies that it
        // detached the font from its own native font.
        MethodInfo? finalizer = typeof(Font).GetMethod("Finalize", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(finalizer);
        finalizer.Invoke(font, null);
        GC.SuppressFinalize(font);

        AssertExtensions.Throws<ArgumentException>(null, font.Clone);
    }

    private static void DeleteFontHandle(IntPtr hfont)
    {
        Assert.NotEqual(IntPtr.Zero, hfont);
        Assert.True(PInvokeCore.DeleteObject((HGDIOBJ)hfont));
    }

#pragma warning disable SYSLIB0050 // Type or member is obsolete
    private static SerializationInfo GetFontObjectData(Font font)
    {
        SerializationInfo info = new(typeof(Font), new FormatterConverter());
        ((ISerializable)font).GetObjectData(info, default);

        return info;
    }
#pragma warning restore SYSLIB0050

    private static Font InvokeFontSerializationConstructor(SerializationInfo info)
    {
        ConstructorInfo? constructor = typeof(Font).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            [typeof(SerializationInfo), typeof(StreamingContext)]);

        Assert.NotNull(constructor);

        return (Font)constructor.Invoke([info, default(StreamingContext)]);
    }

    // Family names are matched without regard to case: the font reports the installed family's own name and
    // family, while OriginalFontName keeps the name exactly as it was requested.
    [Theory]
    [InlineData(GenericFontFamilies.Monospace, true)]
    [InlineData(GenericFontFamilies.Monospace, false)]
    [InlineData(GenericFontFamilies.SansSerif, true)]
    [InlineData(GenericFontFamilies.SansSerif, false)]
    [InlineData(GenericFontFamilies.Serif, true)]
    [InlineData(GenericFontFamilies.Serif, false)]
    public void Name_FamilyNameInDifferentCase_ReportsInstalledNameAndKeepsRequestedName(GenericFontFamilies genericFamily, bool upperCase)
    {
        using FontFamily family = new(genericFamily);
        using FontFamily installedFamily = new(family.Name);
        string requestedName = upperCase ? family.Name.ToUpperInvariant() : family.Name.ToLowerInvariant();
        Assert.NotEqual(family.Name, requestedName);

        using Font font = new(requestedName, 10, FontStyle.Italic);
        VerifyFont(font, family.Name, 10, FontStyle.Italic, GraphicsUnit.Point, 1, false);
        Assert.Equal(requestedName, font.OriginalFontName);
        Assert.Equal(installedFamily, font.FontFamily);
    }

    public static IEnumerable<TheoryDataRow<Func<Font?>, string>> SystemFonts_TestData()
    {
        yield return new(() => SystemFonts.CaptionFont, nameof(SystemFonts.CaptionFont));
        yield return new(() => SystemFonts.DefaultFont, nameof(SystemFonts.DefaultFont));
        yield return new(() => SystemFonts.DialogFont, nameof(SystemFonts.DialogFont));
        yield return new(() => SystemFonts.IconTitleFont, nameof(SystemFonts.IconTitleFont));
        yield return new(() => SystemFonts.MenuFont, nameof(SystemFonts.MenuFont));
        yield return new(() => SystemFonts.MessageBoxFont, nameof(SystemFonts.MessageBoxFont));
        yield return new(() => SystemFonts.SmallCaptionFont, nameof(SystemFonts.SmallCaptionFont));
        yield return new(() => SystemFonts.StatusFont, nameof(SystemFonts.StatusFont));
    }

    // A font returned by SystemFonts identifies itself as a system font by name and reports its size in points,
    // but fonts created from it or from its family are ordinary fonts with the same face.
    [Theory]
    [MemberData(nameof(SystemFonts_TestData))]
    public void IsSystemFont_SystemFontAndDerivedFonts_ReportsExpected(Func<Font?> getFont, string systemFontName)
    {
        using Font? systemFont = getFont();
        Assert.NotNull(systemFont);

        Assert.True(systemFont.IsSystemFont);
        Assert.Equal(systemFontName, systemFont.SystemFontName);
        Assert.Equal(systemFont.FontFamily.Name, systemFont.Name);
        Assert.Equal(GraphicsUnit.Point, systemFont.Unit);
        Assert.Equal(systemFont.Size, systemFont.SizeInPoints);

        using Font fromPrototype = new(systemFont, systemFont.Style);
        Assert.False(fromPrototype.IsSystemFont);
        Assert.Empty(fromPrototype.SystemFontName);

        using Font fromFamily = new(systemFont.FontFamily, systemFont.Size, systemFont.Style, systemFont.Unit, systemFont.GdiCharSet, systemFont.GdiVerticalFont);
        Assert.False(fromFamily.IsSystemFont);
        Assert.Empty(fromFamily.SystemFontName);
        Assert.Equal(systemFont, fromFamily);
    }

    // Installed families are shared rather than copied, and disposing them has no effect: the font returns the
    // caller's family, disposing that family leaves the font's identity and native font intact, and disposing the
    // font leaves its family usable.
    [Fact]
    public void FontFamily_InstalledFamily_LifetimeIsIndependentOfFont()
    {
        FontFamily family = new(FontFamily.GenericSerif.Name);
        string familyName = family.Name;
        using Font font = new(family, 12, FontStyle.Bold, GraphicsUnit.Pixel, 2, gdiVerticalFont: true);
        FontFamily fontFamily = font.FontFamily;
        Assert.Same(family, fontFamily);
        float height = font.GetHeight(96f);

        family.Dispose();
        fontFamily.Dispose();
        VerifyFont(font, familyName, 12, FontStyle.Bold, GraphicsUnit.Pixel, 2, true);
        Assert.Equal(height, font.GetHeight(96f));
        using (Font derived = new(font, FontStyle.Italic))
        {
            Assert.Equal(familyName, derived.Name);
        }

        font.Dispose();
        Assert.Same(fontFamily, font.FontFamily);
        Assert.Equal(familyName, font.FontFamily.Name);
        Assert.Equal(familyName, font.Name);
        Assert.True(font.FontFamily.GetEmHeight(FontStyle.Bold) > 0);
    }

    // A font created from a family in a private collection holds a separate FontFamily instance for the same
    // face, so disposing the caller's family does not affect the font, and disposing the font does not affect
    // the family it returned.
    [Fact]
    public void FontFamily_PrivateFamily_LifetimeIsIndependentOfFont()
    {
        using PrivateFontCollection collection = new();
        collection.AddFontFile(Helpers.GetTestFontPath("CodeNewRoman.otf"));

        FontFamily family = new("Code New Roman", collection);
        Font font = new(family, 10);
        FontFamily fontFamily = font.FontFamily;
        try
        {
            Assert.NotSame(family, fontFamily);
            Assert.Equal(family, fontFamily);
            float height = font.GetHeight(96f);

            family.Dispose();
            VerifyFont(font, "Code New Roman", 10, FontStyle.Regular, GraphicsUnit.Point, 1, false);
            Assert.Equal(height, font.GetHeight(96f));
            Assert.Same(fontFamily, font.FontFamily);
            Assert.True(fontFamily.GetEmHeight(FontStyle.Regular) > 0);
            using (Font derived = new(font, FontStyle.Regular))
            {
                using FontFamily derivedFamily = derived.FontFamily;
                Assert.Equal("Code New Roman", derived.Name);
            }

            font.Dispose();
            Assert.Equal("Code New Roman", font.Name);
            Assert.Equal("Code New Roman", fontFamily.Name);
            Assert.True(fontFamily.GetEmHeight(FontStyle.Regular) > 0);
        }
        finally
        {
            font.Dispose();
            fontFamily.Dispose();
            family.Dispose();
        }
    }
}
