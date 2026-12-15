// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Text;
using System.Runtime.InteropServices;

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
