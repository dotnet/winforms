// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Text;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.GdiPlus;

namespace System.Drawing.Tests;

public class FontFamilyTests
{
    [Theory]
    [InlineData(GenericFontFamilies.Serif - 1, "Courier New")] // Value is outside the enum range.
    [InlineData(GenericFontFamilies.Monospace + 1, "Courier New")] // Value is outside the enum range.
    [InlineData(GenericFontFamilies.Monospace, "Courier New")]
    [InlineData(GenericFontFamilies.SansSerif, "Microsoft Sans Serif")]
    [InlineData(GenericFontFamilies.Serif, "Times New Roman")]
    public void Ctor_GenericFamily(GenericFontFamilies genericFamily, string expectedName)
    {
        using FontFamily fontFamily = new(genericFamily);
        Assert.Equal(expectedName, fontFamily.Name);
    }

    [Theory]
    [InlineData("Courier New", "Courier New")]
    [InlineData("Microsoft Sans Serif", "Microsoft Sans Serif")]
    [InlineData("Times New Roman", "Times New Roman")]
    [InlineData("times new roman", "Times New Roman")]
    public void Ctor_Name(string name, string expectedName)
    {
        using FontFamily fontFamily = new(name);
        Assert.Equal(expectedName, fontFamily.Name);
    }

    [Fact]
    public unsafe void Ctor_Name_FontCollection()
    {
        // Loading a private font enables collection lookup without changing what installed lookup returns.
        const string FamilyName = "Code New Roman";
        string? installedName = GetInstalledName();
        byte[] fontData = File.ReadAllBytes(Helpers.GetTestFontPath("CodeNewRoman.ttf"));
        fixed (byte* fontBuffer = fontData)
        {
            using PrivateFontCollection fontCollection = new();
            fontCollection.AddMemoryFont((nint)fontBuffer, fontData.Length);

            using FontFamily fontFamily = new(FamilyName, fontCollection);
            Assert.Equal("Bonjour", fontFamily.GetName(FrenchLCID));
            Assert.Equal(installedName, GetInstalledName());
        }

        static string? GetInstalledName()
        {
            FontFamily family;
            try
            {
                family = new(FamilyName);
            }
            catch (ArgumentException)
            {
                return null;
            }

            using (family)
            {
                return family.GetName(FrenchLCID);
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ctor_Name_InstalledOrNullCollection(bool useInstalledCollection)
    {
        // An explicit installed collection and a null collection both resolve an installed font.
        using InstalledFontCollection? fontCollection = useInstalledCollection ? new() : null;
        using FontFamily family = new("Times New Roman", fontCollection);
        Assert.Equal("Times New Roman", family.Name);
    }

    [Fact]
    public void Ctor_Name_DisposedPrivateCollection_UsesInstalledFonts()
    {
        // A disposed private collection no longer supplies a native collection, so an installed name still works.
        using PrivateFontCollection fontCollection = new();
        fontCollection.Dispose();

        using FontFamily family = new("Times New Roman", fontCollection);
        Assert.Equal("Times New Roman", family.Name);
    }

    [Theory]
    [InlineData("NoSuchFont")]
    [InlineData("Serif")]
    [InlineData("")]
    public void Ctor_NoSuchFontName_ThrowsArgumentException(string? name)
    {
        // Neither name-based overload substitutes a family for an unknown or empty name.
        AssertExtensions.Throws<ArgumentException>(null, () =>
        {
            using FontFamily unexpected = new(name);
        });
        AssertExtensions.Throws<ArgumentException>(null, () =>
        {
            using FontFamily unexpected = new(name, null);
        });
    }

    [Fact]
    public void Ctor_NullFontName_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException>("name", () => new FontFamily(null!));
        AssertExtensions.Throws<ArgumentNullException>("name", () => new FontFamily(null!, null));
    }

    [Fact]
    public void Ctor_NoSuchFontNameInCollection_ThrowsArgumentException()
    {
        using PrivateFontCollection fontCollection = new();
        AssertExtensions.Throws<ArgumentException>(null, () => new FontFamily("Times New Roman", fontCollection));
    }

    public static IEnumerable<TheoryDataRow<FontFamily, object?, bool>> Equals_TestData()
    {
        FontFamily fontFamily = FontFamily.GenericMonospace;
        yield return new(fontFamily, fontFamily, true);
        yield return new(FontFamily.GenericMonospace, FontFamily.GenericMonospace, true);
        yield return new(FontFamily.GenericMonospace, FontFamily.GenericSansSerif, false);

        yield return new(FontFamily.GenericSansSerif, new(), false);
        yield return new(FontFamily.GenericSansSerif, null, false);
    }

    [Theory]
    [MemberData(nameof(Equals_TestData))]
    public void Equals_Object_ReturnsExpected(FontFamily fontFamily, object? other, bool expected)
    {
        try
        {
            Assert.Equal(expected, fontFamily.Equals(other));
        }
        finally
        {
            fontFamily.Dispose();
            (other as IDisposable)?.Dispose();
        }
    }

    // Every way of getting an installed family by name (in any case, from the installed collection by name or by
    // enumeration, and from a font created by name) produces wrappers that are equal and agree on hash code and
    // string form. Generic families (from the constructor and the static property) are equal to each other but are
    // distinct native families from the named family they resolve to, so they are not equal to it even though the
    // hash code and string form match. A font created from a generic family reports a family equal to the generic
    // families.
    [Theory]
    [InlineData(GenericFontFamilies.Serif, "Times New Roman")]
    [InlineData(GenericFontFamilies.SansSerif, "Microsoft Sans Serif")]
    [InlineData(GenericFontFamilies.Monospace, "Courier New")]
    public void Equals_EquivalentInstalledFamilies_AgreeOnIdentity(GenericFontFamilies genericFamily, string name)
    {
        using Font namedFont = new(name, 10);
        using InstalledFontCollection installedCollection = new();
        FontFamily genericFromConstructor = new(genericFamily);
        using Font genericFont = new(genericFromConstructor, 10);
        FontFamily[] namedFamilies =
        [
            new(name),
            new(name.ToUpperInvariant()),
            new(name, installedCollection),
            Assert.Single(installedCollection.Families, family => family.Name == name),
            namedFont.FontFamily
        ];
        FontFamily[] genericFamilies =
        [
            genericFromConstructor,
            genericFamily switch
            {
                GenericFontFamilies.Serif => FontFamily.GenericSerif,
                GenericFontFamilies.SansSerif => FontFamily.GenericSansSerif,
                _ => FontFamily.GenericMonospace
            },
            genericFont.FontFamily
        ];

        try
        {
            string expectedString = $"[FontFamily: Name={name}]";
            AssertSameFamily(namedFamilies, expectedString);
            AssertSameFamily(genericFamilies, expectedString);

            foreach (FontFamily named in namedFamilies)
            {
                foreach (FontFamily generic in genericFamilies)
                {
                    Assert.False(named.Equals(generic));
                    Assert.False(generic.Equals(named));
                    Assert.Equal(named.GetHashCode(), generic.GetHashCode());
                }
            }
        }
        finally
        {
            DisposeAll(namedFamilies);
            DisposeAll(genericFamilies);
        }
    }

    // Wrappers of a family in a private collection (from enumerating the collection, by name in any case and from a
    // font created from the family) agree on equality, hash code and string form, and are not equal to installed
    // families.
    [Fact]
    public void Equals_EquivalentPrivateFamilies_AgreeOnIdentity()
    {
        using ThreadCultureChange uiCulture = new(null, CultureInfo.GetCultureInfo("en-US"));
        using MemoryFontCollection fonts = new();
        FontFamily fromCollection = Assert.Single(fonts.Collection.Families);
        FontFamily byName = new("Code New Roman", fonts.Collection);
        FontFamily byLowerCaseName = new("code new roman", fonts.Collection);
        using Font font = new(byName, 10);
        FontFamily[] families = [fromCollection, byName, byLowerCaseName, font.FontFamily];

        try
        {
            AssertSameFamily(families, "[FontFamily: Name=Code New Roman]");

            using FontFamily installed = FontFamily.GenericMonospace;
            Assert.False(byName.Equals(installed));
            Assert.False(installed.Equals(byName));
        }
        finally
        {
            DisposeAll(families);
        }
    }

    // Two private collections that load the same font hold separate native families, so their wrappers are not
    // equal, while the hash code, which is derived from the family name, still matches.
    [Fact]
    public void Equals_SameFontInSeparatePrivateCollections_NotEqualButSameHashCode()
    {
        using MemoryFontCollection fonts1 = new();
        using MemoryFontCollection fonts2 = new();
        using FontFamily family1 = new("Code New Roman", fonts1.Collection);
        using FontFamily family2 = new("Code New Roman", fonts2.Collection);

        Assert.False(family1.Equals(family2));
        Assert.False(family2.Equals(family1));
        Assert.Equal(family1.GetHashCode(), family2.GetHashCode());
        Assert.Equal(family1.ToString(), family2.ToString());
    }

    [Fact]
    public void Families_Get_ReturnsExpected()
    {
#pragma warning disable 0618 // FontFamily.GetFamilies is deprecated.
        using Bitmap image = new(10, 10);
        using var graphics = Graphics.FromImage(image);
        FontFamily[] families = FontFamily.Families;
        FontFamily[] familiesWithGraphics = FontFamily.GetFamilies(graphics);

        // FontFamily.Equals uses the native handle to determine equality. However, GDI+ does not always
        // cache handles, so we cannot just Assert.Equal(families, familiesWithGraphics);
        Assert.Equal(families.Length, familiesWithGraphics.Length);

        for (int i = 0; i < families.Length; i++)
        {
            Assert.Equal(families[i].Name, familiesWithGraphics[i].Name);
        }

        foreach (FontFamily fontFamily in families)
        {
            using FontFamily copy = new(fontFamily.Name);
            Assert.Equal(fontFamily.Name, copy.Name);
        }
#pragma warning restore 0618
    }

    [Fact]
    public void GenericMonospace_Get_ReturnsExpected()
    {
        using FontFamily fontFamily1 = FontFamily.GenericMonospace;
        using FontFamily fontFamily2 = FontFamily.GenericMonospace;
        Assert.NotSame(fontFamily1, fontFamily2);
        Assert.Equal("Courier New", fontFamily2.Name);
    }

    [Fact]
    public void GenericSansSerif_Get_ReturnsExpected()
    {
        using FontFamily fontFamily1 = FontFamily.GenericSansSerif;
        using FontFamily fontFamily2 = FontFamily.GenericSansSerif;
        Assert.NotSame(fontFamily1, fontFamily2);
        Assert.Equal("Microsoft Sans Serif", fontFamily2.Name);
    }

    [Fact]
    public void GenericSerif_Get_ReturnsExpected()
    {
        using FontFamily fontFamily1 = FontFamily.GenericSerif;
        using FontFamily fontFamily2 = FontFamily.GenericSerif;
        Assert.NotSame(fontFamily1, fontFamily2);
        Assert.Equal("Times New Roman", fontFamily2.Name);
    }

    [Fact]
    public void GetFamilies_NullGraphics_ThrowsArgumentNullException()
    {
#pragma warning disable 0618 // FontFamily.GetFamilies is deprecated.
        AssertExtensions.Throws<ArgumentNullException>("graphics", () => FontFamily.GetFamilies(null));
#pragma warning restore 0618
    }

    [Fact]
    public void GetHashCode_Invoke_ReturnsNameHashCode()
    {
        using FontFamily fontFamily = FontFamily.GenericSansSerif;
        Assert.Equal(fontFamily.GetName(0).GetHashCode(), fontFamily.GetHashCode());
    }

    public static IEnumerable<TheoryDataRow<FontStyle>> FontStyle_TestData()
    {
        yield return new(FontStyle.Bold);
        yield return new(FontStyle.Italic);
        yield return new(FontStyle.Regular);
        yield return new(FontStyle.Strikeout);
        yield return new(FontStyle.Underline);
        yield return new(FontStyle.Bold | FontStyle.Italic);
        yield return new(FontStyle.Bold | FontStyle.Italic | FontStyle.Underline | FontStyle.Strikeout);
        yield return new(FontStyle.Regular - 1);
        yield return new(FontStyle.Strikeout + 1);
        yield return new((FontStyle)int.MaxValue);
        yield return new((FontStyle)int.MinValue);
    }

    // A single-face private font reports the same design-unit metrics for every style, including
    // combined and out-of-range style values, because GDI+ simulates the missing faces.
    [Theory]
    [MemberData(nameof(FontStyle_TestData))]
    public void FontFamilyProperties_CustomFont_ReturnsExpected(FontStyle style)
    {
        using PrivateFontCollection fontCollection = new();
        fontCollection.AddFontFile(Helpers.GetTestFontPath("CodeNewRoman.otf"));

        using FontFamily fontFamily = new("Code New Roman", fontCollection);
        Assert.True(fontFamily.IsStyleAvailable(style));
        Assert.Equal(1884, fontFamily.GetCellAscent(style));
        Assert.Equal(514, fontFamily.GetCellDescent(style));
        Assert.Equal(2048, fontFamily.GetEmHeight(style));
        Assert.Equal(2398, fontFamily.GetLineSpacing(style));
    }

    // The TrueType build of the controlled font exposes the same design-unit metrics as the OpenType build,
    // and its line spacing is exactly the cell ascent plus the cell descent (the font has no line gap).
    [Theory]
    [InlineData(FontStyle.Regular)]
    [InlineData(FontStyle.Bold | FontStyle.Italic)]
    public void FontFamilyProperties_TrueTypeCustomFont_ReturnsExpected(FontStyle style)
    {
        using PrivateFontCollection fontCollection = new();
        fontCollection.AddFontFile(Helpers.GetTestFontPath("CodeNewRoman.ttf"));

        using FontFamily fontFamily = new("Code New Roman", fontCollection);
        Assert.True(fontFamily.IsStyleAvailable(style));
        Assert.Equal(2048, fontFamily.GetEmHeight(style));
        Assert.Equal(1884, fontFamily.GetCellAscent(style));
        Assert.Equal(514, fontFamily.GetCellDescent(style));
        Assert.Equal(
            fontFamily.GetCellAscent(style) + fontFamily.GetCellDescent(style),
            fontFamily.GetLineSpacing(style));
    }

    private static FontFamily GetGenericFamily(GenericFontFamilies genericFamily) => genericFamily switch
    {
        GenericFontFamilies.Serif => FontFamily.GenericSerif,
        GenericFontFamilies.SansSerif => FontFamily.GenericSansSerif,
        _ => FontFamily.GenericMonospace
    };

    private static unsafe nint GetNativeGenericFamily(GenericFontFamilies genericFamily)
    {
        // GDI+ hands out shared generic family objects; like FontFamily itself, the test does not delete them.
        GpFontFamily* nativeFamily;
        Status status = genericFamily switch
        {
            GenericFontFamilies.Serif => PInvokeGdiPlus.GdipGetGenericFontFamilySerif(&nativeFamily),
            GenericFontFamilies.SansSerif => PInvokeGdiPlus.GdipGetGenericFontFamilySansSerif(&nativeFamily),
            _ => PInvokeGdiPlus.GdipGetGenericFontFamilyMonospace(&nativeFamily)
        };

        Assert.Equal(Status.Ok, status);
        return (nint)nativeFamily;
    }

    // Constructing from a generic family value and reading the matching static property both resolve to the GDI+
    // generic family of the same kind, and values outside the enumeration fall back to the monospace family. The
    // comparison is against the native GDI+ lookup, so it detects swapped mappings without depending on which
    // concrete font the machine maps each generic family to.
    [Theory]
    [InlineData(GenericFontFamilies.Serif, GenericFontFamilies.Serif)]
    [InlineData(GenericFontFamilies.SansSerif, GenericFontFamilies.SansSerif)]
    [InlineData(GenericFontFamilies.Monospace, GenericFontFamilies.Monospace)]
    [InlineData(GenericFontFamilies.Serif - 1, GenericFontFamilies.Monospace)]
    [InlineData(GenericFontFamilies.Monospace + 1, GenericFontFamilies.Monospace)]
    [InlineData((GenericFontFamilies)int.MaxValue, GenericFontFamilies.Monospace)]
    public unsafe void Ctor_GenericFamily_MatchesGenericProperty(GenericFontFamilies genericFamily, GenericFontFamilies expectedFamily)
    {
        using FontFamily fontFamily = new(genericFamily);
        using FontFamily expected = GetGenericFamily(expectedFamily);
        nint nativeFamily = GetNativeGenericFamily(expectedFamily);

        Assert.Equal(nativeFamily, (nint)fontFamily.GetPointer());
        Assert.Equal(nativeFamily, (nint)expected.GetPointer());
        Assert.Equal(expected.Name, fontFamily.Name);
    }

    // The serif, sans-serif and monospace generic families map to three different installed families.
    [Fact]
    public void GenericFamilies_AreDistinct()
    {
        using FontFamily serif = FontFamily.GenericSerif;
        using FontFamily sansSerif = FontFamily.GenericSansSerif;
        using FontFamily monospace = FontFamily.GenericMonospace;

        Assert.Equal(3, new[] { serif.Name, sansSerif.Name, monospace.Name }.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    // Each generic family can be re-created by its reported name. GDI+ returns a separate native family object for
    // the generic lookup, so the name and design-unit metrics are compared rather than handle identity.
    [Theory]
    [InlineData(GenericFontFamilies.Serif)]
    [InlineData(GenericFontFamilies.SansSerif)]
    [InlineData(GenericFontFamilies.Monospace)]
    public void GenericFamily_CreateFromName_MatchesGenericFamily(GenericFontFamilies genericFamily)
    {
        using FontFamily fontFamily = GetGenericFamily(genericFamily);
        using FontFamily fromName = new(fontFamily.Name);

        Assert.Equal(fontFamily.Name, fromName.Name);
        Assert.Equal(fontFamily.GetEmHeight(FontStyle.Regular), fromName.GetEmHeight(FontStyle.Regular));
        Assert.Equal(fontFamily.GetCellAscent(FontStyle.Regular), fromName.GetCellAscent(FontStyle.Regular));
        Assert.Equal(fontFamily.GetCellDescent(FontStyle.Regular), fromName.GetCellDescent(FontStyle.Regular));
        Assert.Equal(fontFamily.GetLineSpacing(FontStyle.Regular), fromName.GetLineSpacing(FontStyle.Regular));
    }

    public static IEnumerable<TheoryDataRow<GenericFontFamilies, FontStyle>> GenericFamilyStyle_TestData()
    {
        foreach (GenericFontFamilies genericFamily in Enum.GetValues<GenericFontFamilies>())
        {
            yield return new(genericFamily, FontStyle.Regular);
            yield return new(genericFamily, FontStyle.Bold);
            yield return new(genericFamily, FontStyle.Italic);
            yield return new(genericFamily, FontStyle.Bold | FontStyle.Italic);
        }
    }

    // Generic families report usable styles and internally consistent design-unit metrics. Only the relationships
    // between the metrics are checked, because the concrete values depend on the installed font files.
    [Theory]
    [MemberData(nameof(GenericFamilyStyle_TestData))]
    public void GenericFamily_StyleMetrics_AreConsistent(GenericFontFamilies genericFamily, FontStyle style)
    {
        using FontFamily fontFamily = GetGenericFamily(genericFamily);

        Assert.True(fontFamily.IsStyleAvailable(style));

        int emHeight = fontFamily.GetEmHeight(style);
        int ascent = fontFamily.GetCellAscent(style);
        int descent = fontFamily.GetCellDescent(style);
        int lineSpacing = fontFamily.GetLineSpacing(style);

        Assert.True(emHeight > 0, $"Em height {emHeight} should be positive.");
        Assert.True(ascent > 0, $"Cell ascent {ascent} should be positive.");
        Assert.True(descent > 0, $"Cell descent {descent} should be positive.");
        Assert.True(
            lineSpacing >= ascent + descent,
            $"Line spacing {lineSpacing} should be at least ascent {ascent} plus descent {descent}.");

        // The values are exactly what GDI+ reports for the same style, so line spacing that includes a line gap
        // is not replaced by ascent plus descent.
        AssertStyleMetricsMatchNative(fontFamily, style);
    }

    // Every installed family reports the same style availability and design-unit metrics through FontFamily as
    // direct GDI+ queries for the same style. Where installed faces have metrics that differ by style, this detects
    // a style value that is not passed through, without naming machine-specific fonts. GDI+ simulates missing faces,
    // so style availability is typically true and only a wrongly false result is detected here.
    [Fact]
    public void InstalledFamilies_StyleMetrics_MatchNative()
    {
        FontStyle[] styles = [FontStyle.Regular, FontStyle.Bold, FontStyle.Italic, FontStyle.Bold | FontStyle.Italic];
        FontFamily[] families = FontFamily.Families;
        Assert.NotEmpty(families);

        try
        {
            foreach (FontFamily fontFamily in families)
            {
                foreach (FontStyle style in styles)
                {
                    AssertStyleMetricsMatchNative(fontFamily, style);
                }
            }
        }
        finally
        {
            foreach (FontFamily fontFamily in families)
            {
                fontFamily.Dispose();
            }
        }
    }

    private static unsafe void AssertStyleMetricsMatchNative(FontFamily fontFamily, FontStyle style)
    {
        GpFontFamily* nativeFamily = fontFamily.GetPointer();

        BOOL isStyleAvailable;
        AssertMatchesNative(
            PInvokeGdiPlus.GdipIsStyleAvailable(nativeFamily, (int)style, &isStyleAvailable),
            (bool)isStyleAvailable,
            () => fontFamily.IsStyleAvailable(style),
            fontFamily,
            style);

        ushort value;
        AssertMatchesNative(
            PInvokeGdiPlus.GdipGetEmHeight(nativeFamily, (int)style, &value),
            (int)value,
            () => fontFamily.GetEmHeight(style),
            fontFamily,
            style);
        AssertMatchesNative(
            PInvokeGdiPlus.GdipGetCellAscent(nativeFamily, (int)style, &value),
            (int)value,
            () => fontFamily.GetCellAscent(style),
            fontFamily,
            style);
        AssertMatchesNative(
            PInvokeGdiPlus.GdipGetCellDescent(nativeFamily, (int)style, &value),
            (int)value,
            () => fontFamily.GetCellDescent(style),
            fontFamily,
            style);
        AssertMatchesNative(
            PInvokeGdiPlus.GdipGetLineSpacing(nativeFamily, (int)style, &value),
            (int)value,
            () => fontFamily.GetLineSpacing(style),
            fontFamily,
            style);

        GC.KeepAlive(fontFamily);
    }

    private static void AssertMatchesNative<T>(Status status, T nativeValue, Func<T> getValue, FontFamily fontFamily, FontStyle style)
    {
        if (status == Status.Ok)
        {
            T value = getValue();
            Assert.True(
                EqualityComparer<T>.Default.Equals(nativeValue, value),
                $"{fontFamily.Name} ({style}): expected native value {nativeValue}, got {value}.");
        }
        else
        {
            // A family that GDI+ cannot query reports the exception mapped from the native status instead of a value.
            Exception expected = status.GetException();
            Action getValueAction = () => getValue();
            Exception actual = Assert.ThrowsAny<Exception>(getValueAction);
            Assert.IsType(expected.GetType(), actual);
            Assert.Equal(expected.HResult, actual.HResult);
        }
    }

    [Fact]
    public void IsStyleAvailable_Disposed_ThrowsArgumentException()
    {
        using PrivateFontCollection collection = new();
        collection.AddFontFile(Helpers.GetTestFontPath("CodeNewRoman.otf"));

        FontFamily family = new("Code New Roman", collection);
        family.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => family.IsStyleAvailable(FontStyle.Italic));
    }

    [Fact]
    public void GetEmHeight_Disposed_ThrowsArgumentException()
    {
        using PrivateFontCollection collection = new();
        collection.AddFontFile(Helpers.GetTestFontPath("CodeNewRoman.otf"));

        FontFamily family = new("Code New Roman", collection);
        family.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => family.GetEmHeight(FontStyle.Italic));
    }

    private const int FrenchLCID = 1036;
    private const int GermanLCID = 1031;

    [Theory]
    [InlineData(-1, "Code New Roman")]
    [InlineData(0, "Code New Roman")]
    [InlineData(int.MaxValue, "Code New Roman")]
    [InlineData(GermanLCID, "Code New Roman")]
    [InlineData(FrenchLCID, "Bonjour")]
    public unsafe void GetName_LanguageCode_ReturnsExpected(int languageCode, string expectedName)
    {
        // The font supplies a French name but falls back to its default name for German.
        byte[] fontData = File.ReadAllBytes(Helpers.GetTestFontPath("CodeNewRoman.ttf"));
        fixed (byte* fontBuffer = fontData)
        {
            using PrivateFontCollection fontCollection = new();
            fontCollection.AddMemoryFont((nint)fontBuffer, fontData.Length);

            using FontFamily fontFamily = new("Code New Roman", fontCollection);
            Assert.Equal(expectedName, fontFamily.GetName(languageCode));
        }
    }

    [Fact]
    public unsafe void GetName_Disposed_ThrowsArgumentException()
    {
        // A disposed private family cannot return a name, even while its collection is still alive.
        byte[] fontData = File.ReadAllBytes(Helpers.GetTestFontPath("CodeNewRoman.ttf"));
        fixed (byte* fontBuffer = fontData)
        {
            using PrivateFontCollection fontCollection = new();
            fontCollection.AddMemoryFont((nint)fontBuffer, fontData.Length);

            FontFamily family = new("Code New Roman", fontCollection);
            family.Dispose();

            AssertExtensions.Throws<ArgumentException>(null, () => family.GetName(0));
        }
    }

    [Fact]
    public void GetCellAscent_Disposed_ThrowsArgumentException()
    {
        using PrivateFontCollection collection = new();
        collection.AddFontFile(Helpers.GetTestFontPath("CodeNewRoman.otf"));

        FontFamily family = new("Code New Roman", collection);
        family.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => family.GetCellAscent(FontStyle.Italic));
    }

    [Fact]
    public void GetCellDescent_Disposed_ThrowsArgumentException()
    {
        using PrivateFontCollection collection = new();
        collection.AddFontFile(Helpers.GetTestFontPath("CodeNewRoman.otf"));

        FontFamily family = new("Code New Roman", collection);
        family.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => family.GetCellDescent(FontStyle.Italic));
    }

    [Fact]
    public void GetLineSpacing_Disposed_ThrowsArgumentException()
    {
        using PrivateFontCollection collection = new();
        collection.AddFontFile(Helpers.GetTestFontPath("CodeNewRoman.otf"));

        FontFamily family = new("Code New Roman", collection);
        family.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => family.GetLineSpacing(FontStyle.Italic));
    }

    // Disposing installed families, however they were obtained, has no effect: each keeps its native family, which
    // GDI+ owns, can be disposed repeatedly and stays usable and equal to a fresh wrapper obtained the same way, and
    // the font that supplied one of them keeps working.
    [Fact]
    public void Dispose_MultipleTimes_Nop()
    {
        using Font font = new("Courier New", 10);
        using InstalledFontCollection installedCollection = new();
        (FontFamily Family, Func<FontFamily> CreateFresh)[] families =
        [
            (FontFamily.GenericMonospace, () => FontFamily.GenericMonospace),
            (new(GenericFontFamilies.Monospace), () => new(GenericFontFamilies.Monospace)),
            (new("Courier New"), () => new("Courier New")),
            (new("Courier New", installedCollection), () => new("Courier New", installedCollection)),
            (Assert.Single(installedCollection.Families, family => family.Name == "Courier New"), () => new("Courier New")),
            (font.FontFamily, () => new("Courier New"))
        ];

        foreach ((FontFamily family, Func<FontFamily> createFresh) in families)
        {
            nint pointer = NativePointer(family);
            Assert.NotEqual(0, pointer);

            family.Dispose();
            family.Dispose();

            Assert.Equal(pointer, NativePointer(family));
            using FontFamily fresh = createFresh();
            Assert.Equal("Courier New", family.Name);
            Assert.True(family.GetEmHeight(FontStyle.Regular) > 0);
            Assert.Equal(fresh, family);
            Assert.Equal(fresh.GetHashCode(), family.GetHashCode());
        }

        Assert.Equal("Courier New", font.Name);
        AssertCanMeasure(font);
    }

    // All wrappers of a private family share one native family. Disposing one wrapper releases that wrapper's native
    // family on the first call and releases nothing more on later calls: after the collection itself is disposed,
    // another wrapper of the same family and a font created from it keep the native family and stay usable.
    [Fact]
    public void Dispose_PrivateFamilyMultipleTimes_KeepsOtherWrappersAndFontsUsable()
    {
        using ThreadCultureChange uiCulture = new(null, CultureInfo.GetCultureInfo("en-US"));
        using MemoryFontCollection fonts = new();
        FontFamily disposedFamily = new("Code New Roman", fonts.Collection);
        FontFamily liveFamily = Assert.Single(fonts.Collection.Families);
        Font font = new(liveFamily, 10);
        FontFamily fontFamily = font.FontFamily;
        nint pointer = NativePointer(liveFamily);

        try
        {
            Assert.NotEqual(0, pointer);
            Assert.Equal(pointer, NativePointer(disposedFamily));
            Assert.Equal(pointer, NativePointer(fontFamily));

            fonts.Collection.Dispose();
            disposedFamily.Dispose();
            Assert.Equal(0, NativePointer(disposedFamily));
            disposedFamily.Dispose();
            disposedFamily.Dispose();

            Assert.Equal(0, NativePointer(disposedFamily));
            Assert.Equal(pointer, NativePointer(liveFamily));
            Assert.Equal(pointer, NativePointer(fontFamily));
            Assert.False(disposedFamily.Equals(liveFamily));
            Assert.Equal("Code New Roman", liveFamily.Name);
            Assert.Equal(2048, liveFamily.GetEmHeight(FontStyle.Regular));
            Assert.Equal(liveFamily, fontFamily);
            Assert.Equal("Code New Roman", font.Name);
            AssertCanMeasure(font);

            liveFamily.Dispose();
            liveFamily.Dispose();

            Assert.Equal(0, NativePointer(liveFamily));
            Assert.Equal(pointer, NativePointer(fontFamily));
            Assert.Equal("Code New Roman", fontFamily.Name);
            Assert.Equal(2048, fontFamily.GetEmHeight(FontStyle.Regular));
            AssertCanMeasure(font);
        }
        finally
        {
            font.Dispose();
            fontFamily.Dispose();
            liveFamily.Dispose();
            disposedFamily.Dispose();
        }
    }

    // The garbage collector finalizes private family wrappers that were dropped without being disposed, after the
    // collection itself is disposed, and each finalizer releases that wrapper's native family. This does not affect a
    // font created from one of the dropped wrappers or another wrapper of the same family that is still referenced:
    // both keep the shared native family.
    [Fact]
    public void Finalize_UnreferencedPrivateFamilies_KeepsLiveFontsAndFamiliesUsable()
    {
        using ThreadCultureChange uiCulture = new(null, CultureInfo.GetCultureInfo("en-US"));
        const int MaxAttempts = 5;
        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            using MemoryFontCollection fonts = new();
            (Font font, FontFamily liveFamily, WeakReference[] droppedFamilies, int collectionCount) =
                CreateFontWithDroppedFamilies(fonts.Collection);
            FontFamily fontFamily = font.FontFamily;
            nint pointer = NativePointer(liveFamily);

            try
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                nint?[] droppedPointers = ReadNativePointers(droppedFamilies);

                // Only the collection above may have happened since the wrappers were dropped. Another collection may
                // have finalized and freed them before they were inspected, so start over in that case.
                if (GC.CollectionCount(0) != collectionCount + 1)
                {
                    continue;
                }

                // The weak references track resurrection, so a finalized wrapper stays reachable through them until
                // the next collection. A wrapper whose finalizer was suppressed would already be gone.
                Assert.All(droppedPointers, droppedPointer => Assert.Equal((nint?)0, droppedPointer));

                GC.Collect();

                Assert.All(droppedFamilies, droppedFamily => Assert.False(droppedFamily.IsAlive));
                Assert.NotEqual(0, pointer);
                Assert.Equal(pointer, NativePointer(liveFamily));
                Assert.Equal(pointer, NativePointer(fontFamily));
                Assert.Equal("Code New Roman", liveFamily.Name);
                Assert.Equal(2048, liveFamily.GetEmHeight(FontStyle.Regular));
                Assert.Equal(liveFamily, fontFamily);
                Assert.Equal("Code New Roman", font.Name);
                AssertCanMeasure(font);
                return;
            }
            finally
            {
                font.Dispose();
                fontFamily.Dispose();
                liveFamily.Dispose();
            }
        }

        Assert.Fail($"Unrelated garbage collections interfered with all {MaxAttempts} attempts.");
    }

    // Running the finalizer of a private family wrapper that was never disposed, after the collection itself is
    // disposed, releases that wrapper's native family. Running it again or disposing the wrapper afterwards releases
    // nothing more, so another wrapper of the same family and a font created from it keep the native family and stay
    // usable. Running the finalizer of an installed family wrapper leaves its native family, which GDI+ owns, in place.
    [Fact]
    public void Finalize_PrivateFamily_ReleasesOnlyThatWrappersNativeFamily()
    {
        using ThreadCultureChange uiCulture = new(null, CultureInfo.GetCultureInfo("en-US"));
        MethodInfo finalize = typeof(FontFamily).GetMethod("Finalize", BindingFlags.Instance | BindingFlags.NonPublic)!;
        using MemoryFontCollection fonts = new();
        FontFamily finalizedFamily = new("Code New Roman", fonts.Collection);
        FontFamily liveFamily = Assert.Single(fonts.Collection.Families);
        Font font = new(liveFamily, 10);
        FontFamily fontFamily = font.FontFamily;
        nint pointer = NativePointer(liveFamily);

        try
        {
            Assert.NotEqual(0, pointer);
            Assert.Equal(pointer, NativePointer(finalizedFamily));

            fonts.Collection.Dispose();
            finalize.Invoke(finalizedFamily, null);
            Assert.Equal(0, NativePointer(finalizedFamily));
            finalize.Invoke(finalizedFamily, null);
            finalizedFamily.Dispose();

            Assert.Equal(0, NativePointer(finalizedFamily));
            Assert.Equal(pointer, NativePointer(liveFamily));
            Assert.Equal(pointer, NativePointer(fontFamily));
            Assert.Equal("Code New Roman", liveFamily.Name);
            Assert.Equal(2048, liveFamily.GetEmHeight(FontStyle.Regular));
            Assert.Equal("Code New Roman", font.Name);
            AssertCanMeasure(font);

            using FontFamily installedFamily = new("Courier New");
            nint installedPointer = NativePointer(installedFamily);
            finalize.Invoke(installedFamily, null);

            Assert.NotEqual(0, installedPointer);
            Assert.Equal(installedPointer, NativePointer(installedFamily));
            Assert.Equal("Courier New", installedFamily.Name);
        }
        finally
        {
            font.Dispose();
            fontFamily.Dispose();
            liveFamily.Dispose();
            finalizedFamily.Dispose();
        }
    }

    // Creates a font and a live family from the collection, disposes the collection while two other wrappers are
    // still reachable, and then drops those wrappers so that only their finalizers can release them. Also returns the
    // number of collections taken while the wrappers were still reachable, so the caller can tell whether any
    // collection other than its own happened after the drop.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (Font Font, FontFamily LiveFamily, WeakReference[] DroppedFamilies, int CollectionCount)
        CreateFontWithDroppedFamilies(PrivateFontCollection collection)
    {
        FontFamily byName = new("Code New Roman", collection);
        FontFamily fromCollection = Assert.Single(collection.Families);
        Font font = new(byName, 10);
        FontFamily liveFamily = new("Code New Roman", collection);
        collection.Dispose();
        WeakReference[] droppedFamilies =
        [
            new(byName, trackResurrection: true),
            new(fromCollection, trackResurrection: true)
        ];
        int collectionCount = GC.CollectionCount(0);
        GC.KeepAlive(byName);
        GC.KeepAlive(fromCollection);
        return (font, liveFamily, droppedFamilies, collectionCount);
    }

    // Returns the native pointer of each wrapper that is still reachable through its weak reference, or null for a
    // wrapper that has been collected, without keeping any wrapper alive after returning.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static nint?[] ReadNativePointers(WeakReference[] families) =>
        [.. families.Select(family => family.Target is FontFamily target ? NativePointer(target) : (nint?)null)];

    private static void AssertSameFamily(FontFamily[] families, string expectedString)
    {
        foreach (FontFamily family in families)
        {
            Assert.Equal(expectedString, family.ToString());
            foreach (FontFamily other in families)
            {
                Assert.True(family.Equals(other), $"{family} should equal {other}.");
                Assert.Equal(family.GetHashCode(), other.GetHashCode());
            }
        }
    }

    private static void AssertCanMeasure(Font font)
    {
        using Bitmap bitmap = new(1, 1);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Assert.True(graphics.MeasureString("Wide text", font).Width > 0);
    }

    private static unsafe nint NativePointer(FontFamily family) => (nint)family.GetPointer();

    private static void DisposeAll(FontFamily[] families)
    {
        foreach (FontFamily family in families)
        {
            family.Dispose();
        }
    }

    // Loads the test font from unmanaged memory rather than a file, which would also register a process-wide GDI
    // font that is never removed. The buffer is freed only after the collection is disposed. The TrueType file is used
    // so that this fixture loads the same font data as the tests in this class that check its localized family names.
    // That font also has a French family name, so tests that check the English name through Name or ToString run with an
    // English UI culture.
    private sealed class MemoryFontCollection : IDisposable
    {
        private readonly IntPtr _buffer;

        public MemoryFontCollection()
        {
            byte[] data = File.ReadAllBytes(Helpers.GetTestFontPath("CodeNewRoman.ttf"));
            _buffer = Marshal.AllocCoTaskMem(data.Length);
            try
            {
                Marshal.Copy(data, 0, _buffer, data.Length);
                Collection.AddMemoryFont(_buffer, data.Length);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public PrivateFontCollection Collection { get; } = new();

        public void Dispose()
        {
            Collection.Dispose();
            Marshal.FreeCoTaskMem(_buffer);
        }
    }

    [Fact]
    public unsafe void MultipleInstancesHaveSameHandle()
    {
        using FontFamily fontFamily1 = new("Calibri");
        using FontFamily fontFamily2 = new("Calibri");
        Assert.Equal(
            (nint)fontFamily1.GetPointer(),
            (nint)fontFamily2.GetPointer());
    }
}
