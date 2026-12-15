// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System.Drawing.Text.Tests;

public class PrivateFontCollectionTests
{
    [Fact]
    public void Ctor_Default()
    {
        using PrivateFontCollection fontCollection = new();
        Assert.Empty(fontCollection.Families);
    }

    [Fact]
    public void AddFontFile_AbsolutePath_Success()
    {
        // GDI+ on Windows 7 incorrectly throws a FileNotFoundException.
        if (PlatformDetection.IsWindows7)
        {
            return;
        }

        using PrivateFontCollection fontCollection = new();
        fontCollection.AddFontFile(Helpers.GetTestBitmapPath("empty.file"));
        fontCollection.AddFontFile(Helpers.GetTestFontPath("CodeNewRoman.otf"));

        FontFamily fontFamily = Assert.Single(fontCollection.Families);
        Assert.Equal("Code New Roman", fontFamily.Name);
    }

    [Fact]
    public void AddFontFile_RelativePath_Success()
    {
        // GDI+ on Windows 7 incorrectly throws a FileNotFoundException.
        if (PlatformDetection.IsWindows7)
        {
            return;
        }

        using PrivateFontCollection fontCollection = new();
        string relativePath = Path.Join("fonts", "CodeNewRoman.ttf");
        fontCollection.AddFontFile(relativePath);

        FontFamily fontFamily = Assert.Single(fontCollection.Families);
        Assert.Equal("Code New Roman", fontFamily.Name);
    }

    [Fact]
    public void AddFontFile_SamePathMultipleTimes_FamiliesContainsOnlyOneFont()
    {
        // GDI+ on Windows 7 incorrectly throws a FileNotFoundException.
        if (PlatformDetection.IsWindows7)
        {
            return;
        }

        using PrivateFontCollection fontCollection = new();
        fontCollection.AddFontFile(Helpers.GetTestFontPath("CodeNewRoman.ttf"));
        fontCollection.AddFontFile(Helpers.GetTestFontPath("CodeNewRoman.ttf"));

        FontFamily fontFamily = Assert.Single(fontCollection.Families);
        Assert.Equal("Code New Roman", fontFamily.Name);
    }

    [Fact]
    public void AddFontFile_SameNameMultipleTimes_FamiliesContainsFirstFontOnly()
    {
        // GDI+ on Windows 7 incorrectly throws a FileNotFoundException.
        if (PlatformDetection.IsWindows7)
        {
            return;
        }

        using PrivateFontCollection fontCollection = new();
        fontCollection.AddFontFile(Helpers.GetTestFontPath("CodeNewRoman.ttf"));
        fontCollection.AddFontFile(Helpers.GetTestFontPath("CodeNewRoman.otf"));

        // Verify that the first file is used by checking that it contains metadata
        // associated with CodeNewRoman.ttf.
        const int FrenchLCID = 1036;
        FontFamily fontFamily = Assert.Single(fontCollection.Families);
        Assert.Equal("Code New Roman", fontFamily.Name);
        Assert.Equal("Bonjour", fontFamily.GetName(FrenchLCID));
    }

    [Fact]
    public void AddFontFile_NullFileName_ThrowsArgumentNullException()
    {
        using PrivateFontCollection fontCollection = new();
        AssertExtensions.Throws<ArgumentNullException>("filename", "path", () => fontCollection.AddFontFile(null));
    }

    [Fact]
    public void AddFontFile_InvalidPath_ThrowsFileNotFoundException()
    {
        using PrivateFontCollection fontCollection = new();
        AssertExtensions.Throws<FileNotFoundException>(() => fontCollection.AddFontFile(string.Empty));
    }

    [Fact]
    public void AddFontFile_NoSuchFilePath_ThrowsFileNotFoundException()
    {
        using PrivateFontCollection fontCollection = new();
        Assert.Throws<FileNotFoundException>(() => fontCollection.AddFontFile("fileName"));
    }

    [Fact]
    public void AddFontFile_LongFilePath_ThrowsException()
    {
        using PrivateFontCollection fontCollection = new();
        Assert.Throws<FileNotFoundException>(
            () => fontCollection.AddFontFile(new string('a', 261)));
    }

    [Fact]
    public void AddFontFile_Directory_ThrowsFileNotFoundException()
    {
        using PrivateFontCollection fontCollection = new();
        AssertExtensions.Throws<FileNotFoundException, ExternalException>(() => fontCollection.AddFontFile(AppContext.BaseDirectory));
    }

    [Fact]
    public void AddFontFile_Disposed_ThrowsArgumentException()
    {
        PrivateFontCollection fontCollection = new();
        fontCollection.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => fontCollection.AddFontFile(typeof(Font).Assembly.Location));
    }

    [Fact]
    public void AddMemoryFont_ValidMemory_Success()
    {
        // The caller owns the font memory, so the collection and every family that references it are released
        // before the memory is freed.
        byte[] data = File.ReadAllBytes(Helpers.GetTestFontPath("CodeNewRoman.otf"));

        IntPtr fontBuffer = Marshal.AllocCoTaskMem(data.Length);
        try
        {
            Marshal.Copy(data, 0, fontBuffer, data.Length);
            using PrivateFontCollection fontCollection = new();
            fontCollection.AddMemoryFont(fontBuffer, data.Length);

            FontFamily[] families = fontCollection.Families;
            try
            {
                FontFamily font = Assert.Single(families);
                Assert.Equal("Code New Roman", font.Name);
            }
            finally
            {
                foreach (FontFamily family in families)
                {
                    family.Dispose();
                }
            }
        }
        finally
        {
            Marshal.FreeCoTaskMem(fontBuffer);
        }
    }

    [Fact]
    public void AddMemoryFont_ZeroMemory_ThrowsArgumentException()
    {
        using PrivateFontCollection fontCollection = new();
        AssertExtensions.Throws<ArgumentException>(null, () => fontCollection.AddMemoryFont(IntPtr.Zero, 100));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AddMemoryFont_InvalidLength_ThrowsArgumentException(int length)
    {
        // A zero or negative length is rejected by GDI+ even when the memory holds a valid font. The collection and
        // any families it returns are released before the caller frees the memory.
        byte[] data = File.ReadAllBytes(Helpers.GetTestFontPath("CodeNewRoman.otf"));

        IntPtr fontBuffer = Marshal.AllocCoTaskMem(data.Length);
        try
        {
            Marshal.Copy(data, 0, fontBuffer, data.Length);
            using PrivateFontCollection fontCollection = new();
            AssertExtensions.Throws<ArgumentException>(null, () => fontCollection.AddMemoryFont(fontBuffer, length));

            FontFamily[] families = fontCollection.Families;
            try
            {
                Assert.Empty(families);
            }
            finally
            {
                foreach (FontFamily family in families)
                {
                    family.Dispose();
                }
            }
        }
        finally
        {
            Marshal.FreeCoTaskMem(fontBuffer);
        }
    }

    [Fact]
    public void AddMemoryFont_Disposed_ThrowsArgumentException()
    {
        PrivateFontCollection fontCollection = new();
        fontCollection.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => fontCollection.AddMemoryFont(10, 100));
    }

    [Fact]
    public void Families_GetWhenDisposed_ThrowsArgumentException()
    {
        PrivateFontCollection fontCollection = new();
        fontCollection.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => fontCollection.Families);
    }

    [Fact]
    public void Dispose_MultipleTimes_Nop()
    {
        PrivateFontCollection fontCollection = new();
        fontCollection.Dispose();
        fontCollection.Dispose();
    }

    // Each enumeration of a private collection returns a new array of new wrapper objects, so callers own and can
    // dispose what they enumerate. Every wrapper resolves the loaded family.
    [Fact]
    public void Families_Get_ReturnsNewWrappersEachTime()
    {
        PrivateFontCollection fontCollection = new();
        IntPtr fontBuffer = AddTestMemoryFont(fontCollection);
        FontFamily[] families = [];
        FontFamily[] familiesAgain = [];

        try
        {
            families = fontCollection.Families;
            familiesAgain = fontCollection.Families;

            Assert.NotSame(families, familiesAgain);
            FontFamily family = Assert.Single(families);
            FontFamily familyAgain = Assert.Single(familiesAgain);
            Assert.NotSame(family, familyAgain);

            Assert.Equal("Code New Roman", family.Name);
            Assert.Equal("Code New Roman", familyAgain.Name);
            Assert.Equal(2048, family.GetEmHeight(FontStyle.Regular));
            Assert.Equal(2048, familyAgain.GetEmHeight(FontStyle.Regular));
        }
        finally
        {
            DisposeAll(families);
            DisposeAll(familiesAgain);
            fontCollection.Dispose();
            Marshal.FreeCoTaskMem(fontBuffer);
        }
    }

    // The protected dispose path, whether called for disposal or finalization, invalidates the collection, and later
    // protected or public dispose calls do not try to delete the native collection again. A family enumerated before
    // disposal holds its own reference and stays usable.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dispose_ProtectedDisposeBool_InvalidatesCollectionOnce(bool disposing)
    {
        PrivateFontCollection fontCollection = new();
        IntPtr fontBuffer = AddTestMemoryFont(fontCollection);
        FontFamily? family = null;

        try
        {
            family = Assert.Single(fontCollection.Families);

            InvokeProtectedDispose(fontCollection, disposing);
            AssertExtensions.Throws<ArgumentException>(null, () => fontCollection.Families);

            InvokeProtectedDispose(fontCollection, disposing);
            InvokeProtectedDispose(fontCollection, !disposing);
            fontCollection.Dispose();
            AssertExtensions.Throws<ArgumentException>(null, () => fontCollection.Families);

            Assert.Equal("Code New Roman", family.Name);
            Assert.Equal(2048, family.GetEmHeight(FontStyle.Regular));
        }
        finally
        {
            family?.Dispose();
            fontCollection.Dispose();
            Marshal.FreeCoTaskMem(fontBuffer);
        }
    }

    // A private collection that is dropped without being disposed is released by its finalizer, which must not
    // invalidate a family enumerated from it that is still referenced.
    [Fact]
    public void Finalize_UndisposedCollection_KeepsEnumeratedFamilyUsable()
    {
        (WeakReference collectionReference, FontFamily family, IntPtr fontBuffer) = CreateAbandonedCollection();

        try
        {
            for (int i = 0; i < 10 && collectionReference.IsAlive; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }

            // The reference can be cleared before the finalizer has run, so always wait for pending finalizers.
            GC.Collect();
            GC.WaitForPendingFinalizers();

            Assert.False(collectionReference.IsAlive);
            Assert.Equal("Code New Roman", family.Name);
            Assert.Equal(2048, family.GetEmHeight(FontStyle.Regular));
        }
        finally
        {
            family.Dispose();
            Marshal.FreeCoTaskMem(fontBuffer);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Collection, FontFamily Family, IntPtr FontBuffer) CreateAbandonedCollection()
    {
        PrivateFontCollection fontCollection = new();
        IntPtr fontBuffer = AddTestMemoryFont(fontCollection);
        FontFamily family = Assert.Single(fontCollection.Families);
        return (new WeakReference(fontCollection), family, fontBuffer);
    }

    // Loads the test font from unmanaged memory rather than a file, which would also register a process-wide GDI
    // font that is never removed. The caller frees the returned buffer after the collection and its families are
    // disposed.
    private static IntPtr AddTestMemoryFont(PrivateFontCollection fontCollection)
    {
        byte[] data = File.ReadAllBytes(Helpers.GetTestFontPath("CodeNewRoman.otf"));
        IntPtr fontBuffer = Marshal.AllocCoTaskMem(data.Length);
        try
        {
            Marshal.Copy(data, 0, fontBuffer, data.Length);
            fontCollection.AddMemoryFont(fontBuffer, data.Length);
            return fontBuffer;
        }
        catch
        {
            Marshal.FreeCoTaskMem(fontBuffer);
            throw;
        }
    }

    private static void DisposeAll(FontFamily[] families)
    {
        foreach (FontFamily family in families)
        {
            family.Dispose();
        }
    }

    private static void InvokeProtectedDispose(FontCollection fontCollection, bool disposing) =>
        typeof(FontCollection)
            .GetMethod("Dispose", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(bool)])!
            .Invoke(fontCollection, [disposing]);
}
