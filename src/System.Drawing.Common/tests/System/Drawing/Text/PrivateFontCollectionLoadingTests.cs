// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Buffers.Binary;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

namespace System.Drawing.Text.Tests;

/// <summary>
///  Tests for loading private fonts from files and caller-owned memory with
///  <see cref="PrivateFontCollection.AddFontFile(string)"/> and <see cref="PrivateFontCollection.AddMemoryFont(nint, int)"/>.
/// </summary>
public class PrivateFontCollectionLoadingTests
{
    private const string FontFamilyName = "Code New Roman";
    private const string PostScriptName = "CodeNewRoman";

    // A renamed copy of the fixture uses names of the same length, so that no other test registers its face with GDI.
    private const string RenamedFontFamilyName = "Code Fil Roman";
    private const string RenamedPostScriptName = "CodeFilRoman";

    // The fixture also has a French family name, which the renamed copy changes as well.
    private const string FrenchFontFamilyName = "Bonjour";
    private const string RenamedFrenchFontFamilyName = "Bonsoir";

    // Family names are compared in English, because FontFamily.Name follows the current UI culture.
    private const int EnglishLCID = 1033;

    // GDI reports the face name in the language of the operating system, so either renamed name identifies the copy.
    private static readonly string[] s_renamedFaceNames = [RenamedFontFamilyName, RenamedFrenchFontFamilyName];

    private const uint FR_PRIVATE = 0x10;

    [Fact]
    public void AddFontFile_FontFixture_FamilyProvidesMonospacedGlyphs()
    {
        // A family loaded from a font file renders its own glyphs. The fixture is monospaced, so narrow and wide
        // characters measure the same, which a proportional fallback font would not do.
        using FontFileRegistration fontFile = FontFileRegistration.ForFixtureCopy();
        using PrivateFontCollection fontCollection = new();
        fontFile.AddTo(fontCollection);

        UseSingleFamily(fontCollection, FontFamilyName, family =>
        {
            Assert.True(family.IsStyleAvailable(FontStyle.Regular));
            UseFont(family, font =>
            {
                Assert.Equal(FontFamilyName, font.FontFamily.GetName(EnglishLCID));
                AssertMonospacedGlyphsRender(font);
            });
        });
    }

    [Fact]
    public void AddMemoryFont_FontFixture_FamilyProvidesMonospacedGlyphs()
    {
        // A family loaded from caller-owned memory renders the fixture's glyphs. The caller keeps the memory alive
        // and releases every family and font that references the collection before freeing it.
        using CallerOwnedFontMemory memory = new(ReadFontFixture());
        using PrivateFontCollection fontCollection = new();
        fontCollection.AddMemoryFont(memory.Pointer, memory.Length);

        UseSingleFamily(fontCollection, FontFamilyName, family => UseFont(family, font =>
        {
            Assert.Equal(FontFamilyName, font.FontFamily.GetName(EnglishLCID));
            AssertMonospacedGlyphsRender(font);
        }));
    }

    [Theory]
    [InlineData("empty.file")]
    [InlineData("almogaver24bits.bmp")]
    [InlineData("invalid.ico")]
    public void AddFontFile_NonFontFile_AddsNoFamily(string fileName)
    {
        // Existing files that are not fonts are accepted without an exception but produce no family.
        using PrivateFontCollection fontCollection = new();
        fontCollection.AddFontFile(Helpers.GetTestBitmapPath(fileName));

        Assert.Empty(fontCollection.Families);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AddMemoryFont_MemoryAndFileFamilies_FamiliesContainsEachFamilyOnce(bool memoryFirst)
    {
        // A collection can mix memory and file fonts in either order. A different family added to a populated
        // collection appears next to the first one, and adding either family again from memory or from a file does
        // not duplicate it.
        using CallerOwnedFontMemory memory = new(ReadFontFixture());
        using FontFileRegistration renamedFile = FontFileRegistration.ForRenamedCopy();
        using FontFileRegistration fixtureFile = FontFileRegistration.ForFixtureCopy();
        using PrivateFontCollection fontCollection = new();

        if (memoryFirst)
        {
            fontCollection.AddMemoryFont(memory.Pointer, memory.Length);
            AssertFamilyNames(fontCollection, FontFamilyName);

            renamedFile.AddTo(fontCollection);
        }
        else
        {
            renamedFile.AddTo(fontCollection);
            AssertFamilyNames(fontCollection, RenamedFontFamilyName);

            fontCollection.AddMemoryFont(memory.Pointer, memory.Length);
        }

        AssertFamilyNames(fontCollection, FontFamilyName, RenamedFontFamilyName);

        fontCollection.AddMemoryFont(memory.Pointer, memory.Length);
        AssertFamilyNames(fontCollection, FontFamilyName, RenamedFontFamilyName);

        fixtureFile.AddTo(fontCollection);
        AssertFamilyNames(fontCollection, FontFamilyName, RenamedFontFamilyName);
    }

    [Fact]
    public void AddFontFile_FontFixture_FamilyIsAvailableToGdi()
    {
        // AddFontFile also registers the file with GDI as a process-private font, so GDI-based text rendering
        // (for example TextRenderer and native controls) selects the private face instead of a substitute. A renamed
        // copy of the fixture ensures that only this registration can make the face available, and removing it makes
        // GDI substitute another face again. AddMemoryFont has no GDI registration, so its fonts are GDI+ only.
        using FontFileRegistration fontFile = FontFileRegistration.ForRenamedCopy();
        using PrivateFontCollection fontCollection = new();
        fontFile.AddTo(fontCollection);

        UseSingleFamily(fontCollection, RenamedFontFamilyName, family => UseFont(family, font =>
        {
            AssertMonospacedGlyphsRender(font);
            Assert.Contains(GetGdiSelectedFaceName(font), s_renamedFaceNames);

            fontFile.RemoveFromGdi();
            Assert.DoesNotContain(GetGdiSelectedFaceName(font), s_renamedFaceNames);
        }));
    }

    private static byte[] ReadFontFixture() => File.ReadAllBytes(Helpers.GetTestFontPath("CodeNewRoman.ttf"));

    private static void UseFont(FontFamily family, Action<Font> action)
    {
        Font font = new(family, 20, GraphicsUnit.Pixel);

        // The font keeps its own reference to the family, which Font.Dispose does not release.
        FontFamily fontFamily = font.FontFamily;
        try
        {
            action(font);
        }
        finally
        {
            font.Dispose();
            fontFamily.Dispose();
        }
    }

    private static void UseSingleFamily(PrivateFontCollection fontCollection, string expectedName, Action<FontFamily> action)
    {
        FontFamily[] families = fontCollection.Families;
        try
        {
            FontFamily family = Assert.Single(families);
            Assert.Equal(expectedName, family.GetName(EnglishLCID));
            action(family);
        }
        finally
        {
            foreach (FontFamily family in families)
            {
                family.Dispose();
            }
        }
    }

    private static void AssertFamilyNames(PrivateFontCollection fontCollection, params string[] expectedNames)
    {
        FontFamily[] families = fontCollection.Families;
        try
        {
            Assert.Equal(expectedNames.Order(), families.Select(family => family.GetName(EnglishLCID)).Order());
        }
        finally
        {
            foreach (FontFamily family in families)
            {
                family.Dispose();
            }
        }
    }

    private static void AssertMonospacedGlyphsRender(Font font)
    {
        using Bitmap bitmap = new(200, 40, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.White);
        graphics.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;

        using StringFormat format = StringFormat.GenericTypographic;
        SizeF narrow = graphics.MeasureString("iiiiiiii", font, PointF.Empty, format);
        SizeF wide = graphics.MeasureString("WWWWWWWW", font, PointF.Empty, format);
        Assert.True(narrow.Width > 0);
        Assert.Equal(narrow.Width, wide.Width, 0.5f);

        graphics.DrawString("Hg", font, Brushes.Black, 0, 0);
        graphics.Flush();

        int inkPixels = 0;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).ToArgb() != Color.White.ToArgb())
                {
                    inkPixels++;
                }
            }
        }

        Assert.True(inkPixels > 0);
    }

    private static string GetGdiSelectedFaceName(Font font)
    {
        nint hdc = CreateCompatibleDC(0);
        Assert.NotEqual(0, hdc);
        try
        {
            nint hfont = font.ToHfont();
            try
            {
                nint previousFont = SelectObject(hdc, hfont);
                Assert.NotEqual(0, previousFont);
                try
                {
                    // LF_FACESIZE (32) characters, including the terminating null that the returned length counts.
                    char[] faceName = new char[32];
                    int length = GetTextFaceW(hdc, faceName.Length, faceName);
                    Assert.True(length > 1);
                    return new string(faceName, 0, length - 1);
                }
                finally
                {
                    SelectObject(hdc, previousFont);
                }
            }
            finally
            {
                DeleteObject(hfont);
            }
        }
        finally
        {
            DeleteDC(hdc);
        }
    }

    private static byte[] CreateRenamedFontData()
    {
        // Rename the family and PostScript names in the fixture's 'name' table. The new names have the same lengths,
        // so the table layout is unchanged and only the name strings (single-byte and UTF-16BE) differ. The table and
        // font checksums are then recomputed so the result is a well-formed font.
        byte[] data = ReadFontFixture();
        int nameRecord = FindTableRecord(data, "name");
        int headRecord = FindTableRecord(data, "head");
        int nameOffset = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(nameRecord + 8));
        int nameLength = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(nameRecord + 12));
        Span<byte> nameTable = data.AsSpan(nameOffset, nameLength);

        Assert.True(ReplaceName(nameTable, FontFamilyName, RenamedFontFamilyName) > 0);
        Assert.True(ReplaceName(nameTable, PostScriptName, RenamedPostScriptName) > 0);
        Assert.True(ReplaceName(nameTable, FrenchFontFamilyName, RenamedFrenchFontFamilyName) > 0);

        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(nameRecord + 4), CalculateChecksum(nameTable));

        // head.checkSumAdjustment is at offset 8 in the 'head' table; it is zero while the whole font is summed.
        int checksumAdjustment = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(headRecord + 8)) + 8;
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(checksumAdjustment), 0);
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(checksumAdjustment), 0xB1B0AFBA - CalculateChecksum(data));

        return data;

        static int FindTableRecord(byte[] data, string tag)
        {
            int numTables = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4));
            for (int i = 0; i < numTables; i++)
            {
                int record = 12 + (i * 16);
                if (Encoding.ASCII.GetString(data, record, 4) == tag)
                {
                    return record;
                }
            }

            throw new InvalidOperationException($"The font fixture has no '{tag}' table.");
        }

        static uint CalculateChecksum(ReadOnlySpan<byte> table)
        {
            uint sum = 0;
            Span<byte> value = stackalloc byte[4];
            for (int i = 0; i < table.Length; i += 4)
            {
                value.Clear();
                table[i..Math.Min(i + 4, table.Length)].CopyTo(value);
                sum += BinaryPrimitives.ReadUInt32BigEndian(value);
            }

            return sum;
        }

        static int ReplaceName(Span<byte> nameTable, string oldName, string newName) =>
            Replace(nameTable, Encoding.ASCII.GetBytes(oldName), Encoding.ASCII.GetBytes(newName))
                + Replace(nameTable, Encoding.BigEndianUnicode.GetBytes(oldName), Encoding.BigEndianUnicode.GetBytes(newName));

        static int Replace(Span<byte> span, byte[] oldValue, byte[] newValue)
        {
            int count = 0;
            int index;
            while ((index = span.IndexOf(oldValue)) >= 0)
            {
                newValue.CopyTo(span[index..]);
                span = span[(index + oldValue.Length)..];
                count++;
            }

            return count;
        }
    }

    /// <summary>
    ///  Native memory holding font data that the caller owns and frees after the collection using it is released.
    /// </summary>
    private sealed class CallerOwnedFontMemory : IDisposable
    {
        public CallerOwnedFontMemory(byte[] data)
        {
            Length = data.Length;
            Pointer = Marshal.AllocCoTaskMem(data.Length);
            Marshal.Copy(data, 0, Pointer, data.Length);
        }

        public nint Pointer { get; }

        public int Length { get; }

        public void Dispose() => Marshal.FreeCoTaskMem(Pointer);
    }

    /// <summary>
    ///  A temporary copy of a font file added to collections. A unique path ensures that only this copy's GDI
    ///  registration is removed: PrivateFontCollection never removes the registration that AddFontFile adds, so this
    ///  removes it after a successful add and then deletes the copy. Dispose it after the collections that use it.
    /// </summary>
    private sealed class FontFileRegistration : IDisposable
    {
        private bool _registeredWithGdi;

        private FontFileRegistration(byte[] data)
        {
            Path = IO.Path.Join(IO.Path.GetTempPath(), $"{Guid.NewGuid():N}.ttf");
            File.WriteAllBytes(Path, data);
        }

        public string Path { get; }

        public static FontFileRegistration ForFixtureCopy() => new(ReadFontFixture());

        public static FontFileRegistration ForRenamedCopy() => new(CreateRenamedFontData());

        public void AddTo(PrivateFontCollection fontCollection)
        {
            fontCollection.AddFontFile(Path);
            _registeredWithGdi = true;
        }

        public void RemoveFromGdi()
        {
            _registeredWithGdi = false;
            Assert.NotEqual(0, RemoveFontResourceExW(Path, FR_PRIVATE, 0));
        }

        public void Dispose()
        {
            if (_registeredWithGdi)
            {
                _registeredWithGdi = false;
                RemoveFontResourceExW(Path, FR_PRIVATE, 0);
            }

            File.Delete(Path);
        }
    }

    [DllImport("gdi32.dll", ExactSpelling = true)]
    private static extern nint CreateCompatibleDC(nint hdc);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    private static extern int DeleteDC(nint hdc);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    private static extern nint SelectObject(nint hdc, nint h);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    private static extern int DeleteObject(nint ho);

    [DllImport("gdi32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int GetTextFaceW(nint hdc, int c, [Out] char[] lpName);

    [DllImport("gdi32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int RemoveFontResourceExW(string name, uint fl, nint pdv);
}
