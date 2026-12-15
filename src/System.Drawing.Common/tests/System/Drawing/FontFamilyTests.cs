// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Text;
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

    [Fact]
    public void Dispose_MultipleTimes_Nop()
    {
        FontFamily fontFamily = FontFamily.GenericMonospace;
        fontFamily.Dispose();
        fontFamily.Dispose();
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
