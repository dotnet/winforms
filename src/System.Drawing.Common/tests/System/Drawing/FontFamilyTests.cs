// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Text;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32.Foundation;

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
    public void Ctor_Name_FontCollection()
    {
        using PrivateFontCollection fontCollection = new();
        fontCollection.AddFontFile(Helpers.GetTestFontPath("CodeNewRoman.otf"));

        using FontFamily fontFamily = new("Code New Roman", fontCollection);
        Assert.Equal("Code New Roman", fontFamily.Name);
    }

    [Theory]
    [InlineData("NoSuchFont")]
    [InlineData("Serif")]
    public void Ctor_NoSuchFontName_ThrowsArgumentException(string? name)
    {
        AssertExtensions.Throws<ArgumentException>(null, () => new FontFamily(name));
        AssertExtensions.Throws<ArgumentException>(null, () => new FontFamily(name, null));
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
    // hash code and string form match. A font created from a generic family shares that family instance.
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
        Assert.Same(genericFromConstructor, genericFont.FontFamily);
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
            }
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
        yield return new(FontStyle.Strikeout);
        yield return new(FontStyle.Regular - 1);
        yield return new(FontStyle.Strikeout + 1);
    }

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

    [Theory]
    [InlineData(-1, "Code New Roman")]
    [InlineData(0, "Code New Roman")]
    [InlineData(int.MaxValue, "Code New Roman")]
    // This font has been modified to change the name to "Bonjour" if the language is French.
    [InlineData(FrenchLCID, "Bonjour")]
    public void GetName_LanguageCode_ReturnsExpected(int languageCode, string expectedName)
    {
        using PrivateFontCollection fontCollection = new();
        fontCollection.AddFontFile(Helpers.GetTestFontPath("CodeNewRoman.ttf"));

        using FontFamily fontFamily = new("Code New Roman", fontCollection);
        Assert.Equal(expectedName, fontFamily.GetName(languageCode));
    }

    [Fact]
    public void GetName_Disposed_ThrowsArgumentException()
    {
        using PrivateFontCollection collection = new();
        collection.AddFontFile(Helpers.GetTestFontPath("CodeNewRoman.otf"));

        FontFamily family = new("Code New Roman", collection);
        family.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => family.GetName(0));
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

    // Disposing installed families, however they were obtained, has no effect: each can be disposed repeatedly and
    // stays usable and equal to a fresh wrapper obtained the same way, and the font that supplied one of them keeps
    // working.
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
            (Assert.Single(installedCollection.Families, family => family.Name == "Courier New"), () => new("Courier New")),
            (font.FontFamily, () => new("Courier New"))
        ];

        foreach ((FontFamily family, Func<FontFamily> createFresh) in families)
        {
            family.Dispose();
            family.Dispose();

            using FontFamily fresh = createFresh();
            Assert.Equal("Courier New", family.Name);
            Assert.True(family.GetEmHeight(FontStyle.Regular) > 0);
            Assert.Equal(fresh, family);
            Assert.Equal(fresh.GetHashCode(), family.GetHashCode());
        }

        Assert.Equal("Courier New", font.Name);
        AssertCanMeasure(font);
    }

    // Disposing one wrapper of a private family more than once must not release more than that wrapper's reference:
    // after the collection itself is disposed, another wrapper of the same family and a font created from it stay
    // usable.
    [Fact]
    public void Dispose_PrivateFamilyMultipleTimes_KeepsOtherWrappersAndFontsUsable()
    {
        using MemoryFontCollection fonts = new();
        FontFamily disposedFamily = new("Code New Roman", fonts.Collection);
        FontFamily liveFamily = Assert.Single(fonts.Collection.Families);
        Font font = new(liveFamily, 10);
        FontFamily fontFamily = font.FontFamily;

        try
        {
            fonts.Collection.Dispose();
            disposedFamily.Dispose();
            disposedFamily.Dispose();
            disposedFamily.Dispose();

            Assert.False(disposedFamily.Equals(liveFamily));
            Assert.Equal("Code New Roman", liveFamily.Name);
            Assert.Equal(2048, liveFamily.GetEmHeight(FontStyle.Regular));
            Assert.Equal(liveFamily, fontFamily);
            Assert.Equal("Code New Roman", font.Name);
            AssertCanMeasure(font);

            liveFamily.Dispose();
            liveFamily.Dispose();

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

    // Finalizing private family wrappers that were dropped without being disposed, after the collection itself is
    // disposed, does not affect a font created from one of them or another wrapper of the same family that is still
    // referenced.
    [Fact]
    public void Finalize_UnreferencedPrivateFamilies_KeepsLiveFontsAndFamiliesUsable()
    {
        using MemoryFontCollection fonts = new();
        (Font font, FontFamily liveFamily, WeakReference[] droppedFamilies) = CreateFontWithDroppedFamilies(fonts.Collection);
        FontFamily fontFamily = font.FontFamily;

        try
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.All(droppedFamilies, droppedFamily => Assert.False(droppedFamily.IsAlive));
            Assert.Equal("Code New Roman", liveFamily.Name);
            Assert.Equal(2048, liveFamily.GetEmHeight(FontStyle.Regular));
            Assert.Equal(liveFamily, fontFamily);
            Assert.Equal("Code New Roman", font.Name);
            AssertCanMeasure(font);
        }
        finally
        {
            font.Dispose();
            fontFamily.Dispose();
            liveFamily.Dispose();
        }
    }

    // Creates a font and a live family from the collection, disposes the collection while two other wrappers are
    // still reachable, and then drops those wrappers so that only their finalizers can release them.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (Font Font, FontFamily LiveFamily, WeakReference[] DroppedFamilies) CreateFontWithDroppedFamilies(
        PrivateFontCollection collection)
    {
        FontFamily byName = new("Code New Roman", collection);
        FontFamily fromCollection = Assert.Single(collection.Families);
        Font font = new(byName, 10);
        FontFamily liveFamily = new("Code New Roman", collection);
        collection.Dispose();
        GC.KeepAlive(byName);
        GC.KeepAlive(fromCollection);
        return (font, liveFamily, [new(byName), new(fromCollection)]);
    }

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

    private static void DisposeAll(FontFamily[] families)
    {
        foreach (FontFamily family in families)
        {
            family.Dispose();
        }
    }

    // Loads the test font from unmanaged memory rather than a file, which would also register a process-wide GDI
    // font that is never removed. The buffer is freed only after the collection is disposed.
    private sealed class MemoryFontCollection : IDisposable
    {
        private readonly IntPtr _buffer;

        public MemoryFontCollection()
        {
            byte[] data = File.ReadAllBytes(Helpers.GetTestFontPath("CodeNewRoman.otf"));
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
