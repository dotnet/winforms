// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// Copyright (C) 2004,2006-2008 Novell, Inc (http://www.novell.com)
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
//
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

using System.ComponentModel;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.DotNet.RemoteExecutor;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace System.Drawing.Tests;

public class IconTests
{
    [Theory]
    [InlineData("48x48_multiple_entries_4bit.ico")]
    [InlineData("256x256_seven_entries_multiple_bits.ico")]
    [InlineData("pngwithheight_icon.ico")]
    public void Ctor_FilePath(string name)
    {
        using Icon icon = new(Helpers.GetTestBitmapPath(name));
        Assert.Equal(32, icon.Width);
        Assert.Equal(32, icon.Height);
        Assert.Equal(new Size(32, 32), icon.Size);
    }

    public static IEnumerable<TheoryDataRow<string, Size, Size>> Size_TestData()
    {
        // Normal size
        yield return new("48x48_multiple_entries_4bit.ico", new Size(16, 16), new Size(16, 16));
        yield return new("48x48_multiple_entries_4bit.ico", new Size(-32, -32), new Size(16, 16));
        yield return new("48x48_multiple_entries_4bit.ico", new Size(32, 16), new Size(32, 32));
        yield return new("256x256_seven_entries_multiple_bits.ico", new Size(48, 48), new Size(48, 48));
        yield return new("256x256_seven_entries_multiple_bits.ico", new Size(0, 0), new Size(32, 32));
        yield return new("256x256_seven_entries_multiple_bits.ico", new Size(1, 1), new Size(256, 256));

        // Equal distance to two entries of the same color depth keeps the entry listed first in the directory.
        yield return new("48x48_multiple_entries_4bit.ico", new Size(40, 40), new Size(48, 48));
        yield return new("48x48_multiple_entries_4bit.ico", new Size(24, 24), new Size(32, 32));

        // Exact matches, including a non-square entry, win over same-width entries; a tie prefers the deeper color entry.
        yield return new("256x256_seven_entries_multiple_bits.ico", new Size(24, 24), new Size(24, 24));
        yield return new("256x256_seven_entries_multiple_bits.ico", new Size(64, 64), new Size(64, 64));
        yield return new("256x256_seven_entries_multiple_bits.ico", new Size(64, 32), new Size(64, 32));
        yield return new("256x256_seven_entries_multiple_bits.ico", new Size(20, 20), new Size(24, 24));

        // Unusual size
        yield return new("10x16_one_entry_32bit.ico", new Size(16, 16), new Size(10, 16));
        yield return new("10x16_one_entry_32bit.ico", new Size(32, 32), new Size(11, 22));

        // Only 256
        yield return new("256x256_one_entry_32bit.ico", new Size(0, 0), new Size(256, 256));

        yield return new("256x256_one_entry_32bit.ico", new Size(int.MaxValue, int.MaxValue), new Size(256, 256));
    }

    [Theory]
    [MemberData(nameof(Size_TestData))]
    public void Ctor_FilePath_Width_Height(string fileName, Size size, Size expectedSize)
    {
        using Icon icon = new(Helpers.GetTestBitmapPath(fileName), size.Width, size.Height);
        Assert.Equal(expectedSize.Width, icon.Width);
        Assert.Equal(expectedSize.Height, icon.Height);
        Assert.Equal(expectedSize, icon.Size);
    }

    [Theory]
    [MemberData(nameof(Size_TestData))]
    public void Ctor_FilePath_Size(string fileName, Size size, Size expectedSize)
    {
        using Icon icon = new(Helpers.GetTestBitmapPath(fileName), size);
        Assert.Equal(expectedSize.Width, icon.Width);
        Assert.Equal(expectedSize.Height, icon.Height);
        Assert.Equal(expectedSize, icon.Size);
    }

    [Fact]
    public void Ctor_NullFilePath_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException>("path", () => new Icon((string)null));
        AssertExtensions.Throws<ArgumentNullException>("path", () => new Icon((string)null, new Size(32, 32)));
        AssertExtensions.Throws<ArgumentNullException>("path", () => new Icon((string)null, 32, 32));
    }

    [Fact]
    public void Ctor_Stream()
    {
        using var stream = File.OpenRead(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"));
        Icon icon = new(stream);
        Assert.Equal(32, icon.Width);
        Assert.Equal(32, icon.Height);
        Assert.Equal(new Size(32, 32), icon.Size);
    }

    [Fact]
    public void Ctor_Stream_Trickled()
    {
        TrickleStream stream = new(File.ReadAllBytes(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico")));
        Icon icon = new(stream);
        Assert.Equal(32, icon.Width);
        Assert.Equal(32, icon.Height);
        Assert.Equal(new Size(32, 32), icon.Size);
    }

    private sealed class TrickleStream : MemoryStream
    {
        public TrickleStream(byte[] bytes) : base(bytes) { }
        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, 1));
    }

    [Theory]
    [MemberData(nameof(Size_TestData))]
    public void Ctor_Stream_Width_Height(string fileName, Size size, Size expectedSize)
    {
        using var stream = File.OpenRead(Helpers.GetTestBitmapPath(fileName));
        using Icon icon = new(stream, size.Width, size.Height);
        Assert.Equal(expectedSize.Width, icon.Width);
        Assert.Equal(expectedSize.Height, icon.Height);
        Assert.Equal(expectedSize, icon.Size);
    }

    [Theory]
    [MemberData(nameof(Size_TestData))]
    public void Ctor_Stream_Size(string fileName, Size size, Size expectedSize)
    {
        using var stream = File.OpenRead(Helpers.GetTestBitmapPath(fileName));
        using Icon icon = new(stream, size);
        Assert.Equal(expectedSize.Width, icon.Width);
        Assert.Equal(expectedSize.Height, icon.Height);
        Assert.Equal(expectedSize, icon.Size);
    }

    [Fact]
    public void Ctor_NullStream_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException, ArgumentException>("stream", null, () => new Icon((Stream)null));
        AssertExtensions.Throws<ArgumentNullException, ArgumentException>("stream", null, () => new Icon((Stream)null, 32, 32));
        AssertExtensions.Throws<ArgumentNullException, ArgumentException>("stream", null, () => new Icon((Stream)null, new Size(32, 32)));
    }

    public static IEnumerable<TheoryDataRow<byte[], Type>> Ctor_InvalidBytesInStream_TestData()
    {
        // No start entry.
        yield return new(Array.Empty<byte>(), typeof(ArgumentException));
        yield return new(new byte[6], typeof(ArgumentException));
        yield return new(new byte[21], typeof(ArgumentException));

        // First two reserved bits are not zero.
        yield return new(new byte[] { 10, 0, 1, 0, 10, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, typeof(ArgumentException));
        yield return new(new byte[] { 0, 10, 1, 0, 10, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, typeof(ArgumentException));

        // The type is not one.
        yield return new(new byte[] { 0, 0, 0, 0, 10, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, typeof(ArgumentException));
        yield return new(new byte[] { 0, 0, 2, 0, 10, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, typeof(ArgumentException));
        yield return new(new byte[] { 0, 0, 1, 2, 10, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, typeof(ArgumentException));

        // The count is zero.
        yield return new(new byte[] { 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, typeof(ArgumentException));

        // No space for the number of entries specified.
        yield return new(new byte[] { 0, 0, 1, 0, 10, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, typeof(ArgumentException));

        // The number of entries specified is negative.
        yield return new(
            new byte[] { 0, 0, 1, 0, 255, 255, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },

            // There is no such thing as a negative number in the native struct, we're throwing ArgumentException
            // here now as the data size doesn't match what is expected (as other inputs above).
            PlatformDetection.IsNetFramework ? typeof(Win32Exception) : typeof(ArgumentException));

        // The size of an entry is negative.
        yield return new(new byte[] { 0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 255, 255, 255, 255, 0, 0, 0, 0 }, typeof(Win32Exception));

        // The offset of an entry is negative.
        yield return new(new byte[] { 0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 255, 255, 255, 255 }, typeof(ArgumentException));

        // The size and offset of an entry refers to an invalid position in the list of entries.
        yield return new(new byte[] { 0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 11, 0, 0, 0, 12, 0, 0, 0 }, typeof(ArgumentException));

        // The size and offset of an entry overflows.
        yield return new(
            new byte[] { 0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 255, 255, 255, 127, 255, 255, 255, 127 },

            // Another case where we weren't checking data integrity before invoking.
            PlatformDetection.IsNetFramework ? typeof(Win32Exception) : typeof(ArgumentException));

        // The offset and the size of the list of entries overflows.
        yield return new(new byte[] { 0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 255, 255, 255, 127 }, typeof(ArgumentException));

        // No handle can be created from this.
        yield return new(new byte[] { 0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, typeof(Win32Exception));
    }

    [Theory]
    [MemberData(nameof(Ctor_InvalidBytesInStream_TestData))]
    public void Ctor_InvalidBytesInStream_ThrowsException(byte[] bytes, Type exceptionType)
    {
        using MemoryStream stream = new();
        stream.Write(bytes, 0, bytes.Length);

        stream.Position = 0;
        Assert.Throws(exceptionType, () => new Icon(stream));
    }

    [Fact]
    public void Ctor_NonSeekableStream_ThrowsNotSupportedException()
    {
        // The constructor sizes its buffer from Stream.Length, so a stream that cannot report its length is rejected.
        byte[] bytes = File.ReadAllBytes(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"));

        using NonSeekableStream stream = new(bytes);
        Assert.Throws<NotSupportedException>(() => new Icon(stream));
        Assert.Throws<NotSupportedException>(() => new Icon(stream, 16, 16));
        Assert.Throws<NotSupportedException>(() => new Icon(stream, new Size(16, 16)));
    }

    [Fact]
    public void Ctor_StreamNotAtStart_ThrowsEndOfStreamException()
    {
        // The constructor reads Stream.Length bytes from the current position, so a stream that is not
        // at its start runs out of data instead of loading a partial icon.
        using var stream = File.OpenRead(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"));
        stream.Position = 6;
        Assert.Throws<EndOfStreamException>(() => new Icon(stream, 16, 16));
    }

    [Fact]
    public void Ctor_StreamEndsBeforeReportedLength_ThrowsEndOfStreamException()
    {
        // A stream whose data ends before its reported length is treated as truncated.
        byte[] bytes = File.ReadAllBytes(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"));

        using OverstatedLengthStream stream = new(bytes, extraLength: 1);
        Assert.Throws<EndOfStreamException>(() => new Icon(stream, 16, 16));
    }

    public static IEnumerable<TheoryDataRow<int, Size>> TruncatedIconData_SelectedEntryComplete_TestData()
    {
        // Only the 16x16 image at the end of the file is missing.
        yield return new(2438, new Size(32, 32));
        yield return new(2438, new Size(48, 48));

        // The 32x32 and 16x16 images are both missing.
        yield return new(1694, new Size(48, 48));
    }

    [Theory]
    [MemberData(nameof(TruncatedIconData_SelectedEntryComplete_TestData))]
    public void Ctor_TruncatedStream_SelectedEntryComplete_LoadsEntry(int length, Size size)
    {
        // Only the entry chosen for the requested size is validated, so a file whose missing images were
        // not selected still loads.
        byte[] bytes = File.ReadAllBytes(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"));

        using MemoryStream stream = new(bytes, 0, length);
        using Icon icon = new(stream, size);
        Assert.Equal(size, icon.Size);
    }

    public static IEnumerable<TheoryDataRow<int, Size>> TruncatedIconData_SelectedEntryIncomplete_TestData()
    {
        // The directory has room for only one of its three entries.
        yield return new(30, new Size(48, 48));

        // The selected image is missing entirely.
        yield return new(2438, new Size(16, 16));
        yield return new(1694, new Size(32, 32));

        // The selected image is one byte short.
        yield return new(2437, new Size(32, 32));
        yield return new(2733, new Size(16, 16));
    }

    [Theory]
    [MemberData(nameof(TruncatedIconData_SelectedEntryIncomplete_TestData))]
    public void Ctor_TruncatedStream_SelectedEntryIncomplete_ThrowsArgumentException(int length, Size size)
    {
        // A truncated directory, or a truncated image for the selected entry, is rejected as invalid icon data.
        byte[] bytes = File.ReadAllBytes(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"));

        using MemoryStream stream = new(bytes, 0, length);
        AssertExtensions.Throws<ArgumentException>(null, () => new Icon(stream, size));
    }

    [Fact]
    public void Ctor_Stream_LeavesStreamOpenAndIconOutlivesStream()
    {
        // The constructor copies the data and leaves the caller's stream open at its end; the icon keeps
        // working after the caller disposes the stream.
        string path = Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico");
        using Icon expected = new(path, 16, 16);

        MemoryStream stream = new(File.ReadAllBytes(path));
        using Icon icon = new(stream, 16, 16);
        Assert.True(stream.CanRead);
        Assert.Equal(stream.Length, stream.Position);

        stream.Dispose();
        Assert.NotEqual(IntPtr.Zero, icon.Handle);
        Assert.Equal(new Size(16, 16), icon.Size);
        AssertSamePixels(expected, icon);
    }

    [Fact]
    public void Ctor_FilePath_DoesNotLockFileAndIconOutlivesFile()
    {
        // The constructor reads the whole file and closes it, so the file can be deleted while the icon is
        // still in use.
        string sourcePath = Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico");
        string path = Path.Join(Path.GetTempPath(), $"{Guid.NewGuid():N}.ico");
        File.Copy(sourcePath, path);

        try
        {
            using Icon expected = new(sourcePath, 48, 48);
            using Icon icon = new(path, 48, 48);

            // Exclusive access succeeds only if the constructor closed its handle to the file.
            File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose();
            File.Delete(path);

            Assert.False(File.Exists(path));
            Assert.Equal(new Size(48, 48), icon.Size);
            AssertSamePixels(expected, icon);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Ctor_FilePathNotFound_ThrowsFileNotFoundException()
    {
        // A missing file surfaces the file system error from every file path overload.
        string path = Path.Join(Path.GetTempPath(), $"{Guid.NewGuid():N}.ico");

        Assert.Throws<FileNotFoundException>(() => new Icon(path));
        Assert.Throws<FileNotFoundException>(() => new Icon(path, 16, 16));
        Assert.Throws<FileNotFoundException>(() => new Icon(path, new Size(16, 16)));
    }

    [Fact]
    public void Ctor_DirectoryPath_ThrowsUnauthorizedAccessException()
    {
        // A directory cannot be opened as an icon file.
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            Assert.Throws<UnauthorizedAccessException>(() => new Icon(directory.FullName, 16, 16));
        }
        finally
        {
            directory.Delete();
        }
    }

    private sealed class NonSeekableStream : MemoryStream
    {
        public NonSeekableStream(byte[] bytes) : base(bytes) { }
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
    }

    private sealed class OverstatedLengthStream : MemoryStream
    {
        private readonly long _extraLength;

        public OverstatedLengthStream(byte[] bytes, long extraLength) : base(bytes) => _extraLength = extraLength;
        public override long Length => base.Length + _extraLength;
    }

    [Theory]
    [MemberData(nameof(Size_TestData))]
    public void Ctor_Icon_Width_Height(string fileName, Size size, Size expectedSize)
    {
        using Icon sourceIcon = new(Helpers.GetTestBitmapPath(fileName));
        using Icon icon = new(sourceIcon, size.Width, size.Height);
        Assert.Equal(expectedSize.Width, icon.Width);
        Assert.Equal(expectedSize.Height, icon.Height);
        Assert.Equal(expectedSize, icon.Size);
        Assert.NotEqual(sourceIcon.Handle, icon.Handle);
    }

    [Theory]
    [MemberData(nameof(Size_TestData))]
    public void Ctor_Icon_Size(string fileName, Size size, Size expectedSize)
    {
        using Icon sourceIcon = new(Helpers.GetTestBitmapPath(fileName));
        using Icon icon = new(sourceIcon, size);
        Assert.Equal(expectedSize.Width, icon.Width);
        Assert.Equal(expectedSize.Height, icon.Height);
        Assert.Equal(expectedSize, icon.Size);
        Assert.NotEqual(sourceIcon.Handle, icon.Handle);
    }

    [Fact]
    public void Ctor_NullIcon_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException, ArgumentException>("original", null, () => new Icon((Icon)null, 32, 32));
        AssertExtensions.Throws<ArgumentNullException, ArgumentException>("original", null, () => new Icon((Icon)null, new Size(32, 32)));
    }

    [Fact]
    public void Ctor_Type_Resource()
    {
        using Icon icon = new(typeof(IconTests), "48x48_multiple_entries_4bit.ico");
        Assert.Equal(32, icon.Height);
        Assert.Equal(32, icon.Width);
    }

    [Fact]
    public void Ctor_NullType_ThrowsNullReferenceException()
    {
        Assert.Throws<NullReferenceException>(() => new Icon(null, "48x48_multiple_entries_4bit.ico"));
    }

    [Theory]
    [InlineData(typeof(Icon), "")]
    [InlineData(typeof(Icon), "48x48_multiple_entries_4bit.ico")]
    [InlineData(typeof(IconTests), "48x48_MULTIPLE_entries_4bit.ico")]
    public void Ctor_InvalidResource_ThrowsArgumentException(Type type, string resource)
    {
        AssertExtensions.Throws<ArgumentException>(null, () => new Icon(type, resource));
    }

    [Theory]
    [InlineData("bitmap_173x183_indexed_8bit.bmp")]
    [InlineData("empty.file")]
    [InlineData("invalid.ico")]
    public void Ctor_ResourceNotIcon_ThrowsArgumentException(string resource)
    {
        // A resource that exists but does not contain icon data is rejected as an invalid icon.
        using (Stream resourceStream = typeof(IconTests).Module.Assembly.GetManifestResourceStream(typeof(IconTests), resource))
        {
            Assert.NotNull(resourceStream);
        }

        AssertExtensions.Throws<ArgumentException>(null, () => new Icon(typeof(IconTests), resource));
    }

    [Fact]
    public void Ctor_InvalidResource_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException, ArgumentException>("resource", null, () => new Icon(typeof(Icon), null));
    }

    [Fact]
    public void Clone_ConstructedIcon_Success()
    {
        using Icon icon = new(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"));
        using Icon clone = Assert.IsType<Icon>(icon.Clone());
        Assert.NotSame(icon, clone);
        Assert.NotEqual(icon.Handle, clone.Handle);
        Assert.Equal(32, clone.Width);
        Assert.Equal(32, clone.Height);
        Assert.Equal(new Size(32, 32), clone.Size);
    }

    [Fact]
    public void Clone_IconFromHandle_Success()
    {
        using var icon = Icon.FromHandle(SystemIcons.Hand.Handle);
        using Icon clone = Assert.IsType<Icon>(icon.Clone());
        Assert.NotSame(icon, clone);
        Assert.NotEqual(icon.Handle, clone.Handle);
        Assert.Equal(SystemIcons.Hand.Width, clone.Width);
        Assert.Equal(SystemIcons.Hand.Height, clone.Height);
        Assert.Equal(SystemIcons.Hand.Size, clone.Size);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(48)]
    public void Clone_DisposeOriginal_CloneRemainsValid(int size)
    {
        // A clone owns its own handle and keeps the original's selected size, so disposing the original
        // leaves the clone usable with unchanged pixels.
        string path = Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico");
        using Icon expected = new(path, size, size);

        Icon original = new(path, size, size);
        using Icon clone = Assert.IsType<Icon>(original.Clone());
        original.Dispose();

        Assert.Throws<ObjectDisposedException>(() => original.Handle);
        Assert.NotEqual(IntPtr.Zero, clone.Handle);
        Assert.Equal(new Size(size, size), clone.Size);
        AssertSamePixels(expected, clone);
    }

    [Fact]
    public void Ctor_Icon_Resize_SelectsEntryAndOutlivesOriginal()
    {
        // Resizing reselects from the original icon data rather than scaling the original image, and the
        // resized icon does not depend on the original after it is disposed.
        string path = Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico");
        using Icon expectedSmall = new(path, 16, 16);
        using Icon expectedLarge = new(path, 48, 48);

        Icon original = new(path, 48, 48);
        using Icon resized = new(original, new Size(16, 16));
        Assert.Equal(new Size(48, 48), original.Size);
        AssertSamePixels(expectedSmall, resized);

        original.Dispose();
        Assert.Equal(new Size(16, 16), resized.Size);
        AssertSamePixels(expectedSmall, resized);

        // The original's icon data is retained, so it can still seed a new icon after disposal.
        using Icon fromDisposed = new(original, 48, 48);
        Assert.NotEqual(IntPtr.Zero, fromDisposed.Handle);
        AssertSamePixels(expectedLarge, fromDisposed);
    }

    [Fact]
    public void Ctor_Icon_HandleOnlyOriginal_CopiesHandleAndOutlivesOwner()
    {
        // An icon wrapping a borrowed handle has no icon data, so resizing copies the handle at its current
        // size, and copies remain valid after the icon that owns the handle is disposed.
        Icon owner = new(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"), 48, 48);
        using Icon borrowed = Icon.FromHandle(owner.Handle);

        using Icon resized = new(borrowed, 16, 16);
        using Icon clone = Assert.IsType<Icon>(borrowed.Clone());
        Assert.NotEqual(owner.Handle, resized.Handle);
        Assert.NotEqual(owner.Handle, clone.Handle);
        Assert.Equal(new Size(48, 48), resized.Size);
        Assert.Equal(new Size(48, 48), clone.Size);
        Color[][] sourcePixels = GetPixels(borrowed);
        AssertSamePixels(borrowed, resized);
        AssertSamePixels(borrowed, clone);

        owner.Dispose();

        Assert.Equal(new Size(48, 48), resized.Size);
        Assert.Equal(new Size(48, 48), clone.Size);
        using (Bitmap bitmap = resized.ToBitmap())
        {
            Helpers.VerifyBitmap(bitmap, sourcePixels);
        }

        using (Bitmap bitmap = clone.ToBitmap())
        {
            Helpers.VerifyBitmap(bitmap, sourcePixels);
        }
    }

    private static Color[][] GetPixels(Icon icon)
    {
        using Bitmap bitmap = icon.ToBitmap();
        Color[][] pixels = new Color[bitmap.Height][];
        for (int y = 0; y < bitmap.Height; y++)
        {
            pixels[y] = new Color[bitmap.Width];
            for (int x = 0; x < bitmap.Width; x++)
            {
                pixels[y][x] = bitmap.GetPixel(x, y);
            }
        }

        return pixels;
    }

    private static void AssertSamePixels(Icon expected, Icon actual)
    {
        Color[][] expectedPixels = GetPixels(expected);
        using Bitmap bitmap = actual.ToBitmap();
        Assert.Equal(expected.Size, bitmap.Size);
        Helpers.VerifyBitmap(bitmap, expectedPixels);
        Helpers.VerifyBitmapNotBlank(bitmap);
    }

    [Fact]
    public void Dispose_IconData_DestroysHandle()
    {
        // An icon loaded from file data owns its HICON, so disposal must release the native icon.
        Icon icon = new(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"));
        IntPtr handle = icon.Handle;
        Assert.True(IsLiveIconHandle(handle));

        icon.Dispose();
        Assert.Throws<ObjectDisposedException>(() => icon.Handle);
        Assert.False(IsLiveIconHandle(handle));
    }

    [Fact]
    public void Dispose_OwnsHandle_DestroysHandle()
    {
        // An icon created around a handle it took ownership of must release that native icon on disposal.
        Icon icon = Icon.ExtractAssociatedIcon(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"));
        IntPtr handle = icon.Handle;
        Assert.True(IsLiveIconHandle(handle));

        icon.Dispose();

        Assert.Throws<ObjectDisposedException>(() => icon.Handle);
        Assert.False(IsLiveIconHandle(handle));
    }

    [Fact]
    public void Dispose_DoesNotOwnHandle_DoesNotDestroyHandle()
    {
        // FromHandle only borrows the HICON: disposing the wrapper must leave the owner's icon alive and usable.
        using Icon source = new(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"));
        using var icon = Icon.FromHandle(source.Handle);
        IntPtr handle = icon.Handle;
        Assert.NotEqual(IntPtr.Zero, handle);

        icon.Dispose();
        Assert.Equal(handle, icon.Handle);
        Assert.Equal(handle, source.Handle);
        Assert.True(IsLiveIconHandle(handle));

        using Bitmap bitmap = source.ToBitmap();
        Assert.Equal(source.Size, bitmap.Size);
    }

    [Fact]
    public void Dispose_OwnedIconCalledTwice_IsNoOp()
    {
        // Repeated disposal of an owning icon must not throw or touch the already released handle again.
        Icon icon = new(Helpers.GetTestBitmapPath("16x16_one_entry_4bit.ico"));
        IntPtr handle = icon.Handle;

        icon.Dispose();
        icon.Dispose();

        Assert.Throws<ObjectDisposedException>(() => icon.Handle);
        Assert.False(IsLiveIconHandle(handle));
    }

    [Fact]
    public void Dispose_BorrowedIconCalledTwice_LeavesCallerHandleOwned()
    {
        // Repeated disposal of a borrowing wrapper must never destroy the caller's HICON; the caller can still destroy it.
        IntPtr handle;
        using (Bitmap bitmap = new(16, 16))
        {
            handle = bitmap.GetHicon();
        }

        bool destroyed = false;
        try
        {
            Icon icon = Icon.FromHandle(handle);
            icon.Dispose();
            icon.Dispose();

            Assert.Equal(handle, icon.Handle);
            Assert.True(IsLiveIconHandle(handle));
            destroyed = PInvokeCore.DestroyIcon((HICON)handle);
            Assert.True(destroyed);
        }
        finally
        {
            if (!destroyed)
            {
                PInvokeCore.DestroyIcon((HICON)handle);
            }
        }
    }

    [Fact]
    public void FromHandle_WrapperFinalized_DoesNotDestroyHandle()
    {
        // The finalizer of an abandoned borrowing wrapper must not release the caller's HICON, while the same
        // finalization pass does release the HICON of an abandoned owning icon.
        IntPtr handle;
        using (Bitmap bitmap = new(16, 16))
        {
            handle = bitmap.GetHicon();
        }

        try
        {
            WeakReference wrapper = CreateAbandonedIcon(() => Icon.FromHandle(handle), out _);
            WeakReference owner = CreateAbandonedIcon(
                () => new Icon(Helpers.GetTestBitmapPath("16x16_one_entry_4bit.ico")),
                out IntPtr ownedHandle);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.False(wrapper.IsAlive);
            Assert.False(owner.IsAlive);
            Assert.False(IsLiveIconHandle(ownedHandle));
            Assert.True(IsLiveIconHandle(handle));
        }
        finally
        {
            PInvokeCore.DestroyIcon((HICON)handle);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference CreateAbandonedIcon(Func<Icon> create, out IntPtr iconHandle)
        {
            Icon icon = create();
            iconHandle = icon.Handle;

            // Probe while the icon is still reachable so an unrelated GC cannot finalize it first.
            Assert.True(IsLiveIconHandle(iconHandle));
            return new(icon);
        }
    }

    [Fact]
    public void FromHandle_DestroyedHandle_IsNotValidated()
    {
        // FromHandle rejects only zero; a stale non-zero HICON is wrapped as-is, and disposing the
        // borrowing wrapper does not attempt to release it.
        IntPtr handle;
        using (Bitmap bitmap = new(16, 16))
        {
            handle = bitmap.GetHicon();
        }

        Assert.True(PInvokeCore.DestroyIcon((HICON)handle));

        Icon icon = Icon.FromHandle(handle);
        Assert.Equal(handle, icon.Handle);

        icon.Dispose();
        icon.Dispose();
        Assert.Equal(handle, icon.Handle);
    }

    [Fact]
    public void Clone_IconFromHandle_OwnsIndependentHandle()
    {
        // Cloning a borrowing wrapper copies the HICON; the clone owns the copy and outlives the wrapper,
        // while disposing the clone leaves the original owner's icon intact.
        using Icon source = new(Helpers.GetTestBitmapPath("16x16_one_entry_4bit.ico"));
        Icon wrapper = Icon.FromHandle(source.Handle);
        Icon clone = Assert.IsType<Icon>(wrapper.Clone());
        IntPtr cloneHandle = clone.Handle;
        Assert.NotEqual(source.Handle, cloneHandle);

        wrapper.Dispose();
        Assert.True(IsLiveIconHandle(cloneHandle));
        Assert.Equal(source.Size, clone.Size);
        using (Bitmap bitmap = clone.ToBitmap())
        {
            Assert.Equal(source.Size, bitmap.Size);
        }

        clone.Dispose();
        Assert.Throws<ObjectDisposedException>(() => clone.Handle);
        Assert.False(IsLiveIconHandle(cloneHandle));
        Assert.True(IsLiveIconHandle(source.Handle));
    }

    [Fact]
    public void Clone_ConstructedIcon_OwnsIndependentHandle()
    {
        // A clone of an icon loaded from file data has its own HICON that survives disposal of the original,
        // and each icon releases only its own handle.
        Icon source = new(Helpers.GetTestBitmapPath("16x16_one_entry_4bit.ico"));
        IntPtr sourceHandle = source.Handle;
        Icon clone = Assert.IsType<Icon>(source.Clone());
        IntPtr cloneHandle = clone.Handle;
        Assert.NotEqual(sourceHandle, cloneHandle);

        source.Dispose();
        Assert.False(IsLiveIconHandle(sourceHandle));
        Assert.True(IsLiveIconHandle(cloneHandle));
        using (Bitmap bitmap = clone.ToBitmap())
        {
            Assert.Equal(new Size(16, 16), bitmap.Size);
        }

        clone.Dispose();
        Assert.Throws<ObjectDisposedException>(() => clone.Handle);
        Assert.False(IsLiveIconHandle(cloneHandle));
    }

    private static bool IsLiveIconHandle(IntPtr handle)
    {
        Marshal.SetLastPInvokeError(0);
        if (PInvokeCore.GetIconInfo((HICON)handle, out ICONINFO info))
        {
            // GetIconInfo returns bitmap copies that the caller must delete.
            info.Dispose();
            return true;
        }

        // Only an invalid-handle failure proves the icon was destroyed; any other failure (for example,
        // GDI quota exhaustion while copying the icon bitmaps) means the probe itself could not decide.
        const int ERROR_INVALID_CURSOR_HANDLE = 1402;
        Assert.Equal(ERROR_INVALID_CURSOR_HANDLE, Marshal.GetLastPInvokeError());
        return false;
    }

    [Theory]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(48)]
    public void XpIcon_ToBitmap_Success(int size)
    {
        using Icon icon = new(Helpers.GetTestBitmapPath("48x48_multiple_entries_32bit.ico"), size, size);
        Assert.Equal(size, icon.Width);
        Assert.Equal(size, icon.Height);
        Assert.Equal(new Size(size, size), icon.Size);

        using Bitmap bitmap = icon.ToBitmap();
        Assert.Equal(size, bitmap.Width);
        Assert.Equal(size, bitmap.Height);
        Assert.Equal(new Size(size, size), bitmap.Size);
    }

    [Fact]
    public void ExtractAssociatedIcon_FilePath_Success()
    {
        ExtractAssociatedIcon_FilePath_Success_Helper(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"));
    }

    [Fact]
    public void ExtractAssociatedIcon_UNCFilePath_Success()
    {
        string bitmapPath = Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico");
        string bitmapPathRoot = Path.GetPathRoot(bitmapPath);
        string bitmapUncPath = $"\\\\{Environment.MachineName}\\{bitmapPath[..bitmapPathRoot.IndexOf(':')]}$\\{bitmapPath.Replace(bitmapPathRoot, "")}";

        // Some path could not be accessible
        // if so we just pass the test
        try
        {
            File.Open(bitmapUncPath, FileMode.Open, FileAccess.Read, FileShare.Read).Dispose();
        }
        catch (IOException)
        {
            return;
        }

        Assert.True(new Uri(bitmapUncPath).IsUnc);

        ExtractAssociatedIcon_FilePath_Success_Helper(bitmapUncPath);
    }

    private static void ExtractAssociatedIcon_FilePath_Success_Helper(string filePath)
    {
        using Icon icon = Icon.ExtractAssociatedIcon(filePath);
        Assert.Equal(32, icon.Width);
        Assert.Equal(32, icon.Height);
    }

    [Fact]
    public void ExtractAssociatedIcon_NonFilePath_ThrowsFileNotFound()
    {
        // Used to return null at the expense of creating a URI
        if (PlatformDetection.IsNetFramework)
        {
            Assert.Null(Icon.ExtractAssociatedIcon("http://microsoft.com"));
        }
        else
        {
            Assert.Throws<FileNotFoundException>(() => Icon.ExtractAssociatedIcon("http://microsoft.com"));
        }
    }

    [Fact]
    public void ExtractAssociatedIcon_NullFilePath_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException, ArgumentException>("filePath", null, () => Icon.ExtractAssociatedIcon(null));
    }

    [Fact]
    public void ExtractAssociatedIcon_InvalidFilePath_ThrowsArgumentException()
    {
        AssertExtensions.Throws<ArgumentException>("filePath", null, () => Icon.ExtractAssociatedIcon(""));
    }

    [Fact]
    public void ExtractAssociatedIcon_NoSuchPath_ThrowsFileNotFoundException()
    {
        Assert.Throws<FileNotFoundException>(() => Icon.ExtractAssociatedIcon("no-such-file.png"));
    }

    [Theory]
    [InlineData("16x16_one_entry_4bit.ico")]
    [InlineData("32x32_one_entry_4bit.ico")]
    [InlineData("48x48_one_entry_1bit.ico")]
    [InlineData("64x64_one_entry_8bit.ico")]
    [InlineData("96x96_one_entry_8bit.ico")]
    [InlineData("256x256_seven_entries_multiple_bits.ico")]
    public void Save_OutputStream_Success(string fileName)
    {
        SaveAndCompare(new Icon(Helpers.GetTestBitmapPath(fileName)), true);
    }

    [Fact]
    public void Save_OutputStream_ProducesIdenticalBytes()
    {
        string filePath = Helpers.GetTestBitmapPath("256x256_seven_entries_multiple_bits.ico");
        using Icon icon = new(filePath);
        using MemoryStream outputStream = new();
        icon.Save(outputStream);
        Assert.Equal(File.ReadAllBytes(filePath), outputStream.ToArray());
    }

    [Fact]
    public void Save_HasIconDataAndDisposed_ProducesIdenticalBytes()
    {
        string filePath = Helpers.GetTestBitmapPath("256x256_seven_entries_multiple_bits.ico");
        Icon icon = new(filePath);
        icon.Dispose();
        using MemoryStream outputStream = new();
        icon.Save(outputStream);
        Assert.Equal(File.ReadAllBytes(filePath), outputStream.ToArray());
    }

    [Fact]
    public void Save_NullOutputStreamIconData_ThrowsArgumentNullException()
    {
        using Icon icon = new(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"));
        Assert.Throws<ArgumentNullException>(() => icon.Save(null));
    }

    [Fact]
    public void Save_NullOutputStreamNoIconData_ThrowsArgumentNullException()
    {
        using Icon source = new(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"));
        var icon = Icon.FromHandle(source.Handle);
        icon.Dispose();

        AssertExtensions.Throws<ArgumentNullException>("outputStream", "dataStream", () => icon.Save(null));
    }

    [Fact]
    public void Save_ClosedOutputStreamIconData_ThrowsException()
    {
        using Icon icon = new(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"));
        MemoryStream stream = new();
        stream.Close();

        Assert.Throws<ObjectDisposedException>(() => icon.Save(stream));
    }

    [Fact]
    public void Save_ClosedOutputStreamNoIconData()
    {
        using Icon source = new(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"));
        using var icon = Icon.FromHandle(source.Handle);
        MemoryStream stream = new();
        stream.Close();

        if (PlatformDetection.IsNetFramework)
        {
            // The ObjectDisposedException is ignored in previous .NET versions,
            // so the following does nothing.
            icon.Save(stream);
        }
        else
        {
            Assert.Throws<ObjectDisposedException>(() => icon.Save(stream));
        }
    }

    [Fact]
    public void Save_NoIconDataOwnsHandleAndDisposed_ThrowsObjectDisposedException()
    {
        Icon icon = Icon.ExtractAssociatedIcon(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"));
        icon.Dispose();

        Assert.Throws<ObjectDisposedException>(() => icon.Save(new MemoryStream()));
    }

    [Theory]
    [InlineData(32)]
    [InlineData(1)]
    public void Save_IconData_WritesExactBytesAtCurrentPositionAndLeavesStreamOpen(int bitCount)
    {
        // Saving an icon that keeps its source data writes exactly those bytes at the caller's current position
        // inside existing content, leaves the bytes before and after that range untouched, leaves the caller's
        // stream open for further writes, and the saved bytes load back to the same pixels.
        (byte[] data, Size size, uint[] expectedPixels) = GetIconFixture(bitCount);
        const int Offset = 8;
        byte[] existing = CreateStreamContent(Offset + data.Length + 16);
        byte[] suffix = [0xDD, 0xEE];

        using Icon icon = new(new MemoryStream(data), size.Width, size.Height);
        using MemoryStream outputStream = new();
        outputStream.Write(existing);
        outputStream.Position = Offset;
        icon.Save(outputStream);

        Assert.True(outputStream.CanWrite);
        Assert.Equal((long)(Offset + data.Length), outputStream.Position);
        Assert.Equal((long)existing.Length, outputStream.Length);

        byte[] expectedOutput = [.. existing];
        data.CopyTo(expectedOutput, Offset);
        byte[] output = outputStream.ToArray();
        Assert.Equal(expectedOutput, output);

        outputStream.Write(suffix);
        suffix.CopyTo(expectedOutput, Offset + data.Length);
        Assert.Equal(expectedOutput, outputStream.ToArray());

        using Icon loaded = new(new MemoryStream(output[Offset..(Offset + data.Length)]), size.Width, size.Height);
        Assert.Equal(size, loaded.Size);
        using Bitmap bitmap = loaded.ToBitmap();
        AssertIconPixels(bitmap, size, expectedPixels);
    }

    [Fact]
    public void Save_HandleOnlyIcon_WritesAtCurrentPositionAndLeavesStreamOpen()
    {
        // An icon that only borrows a handle is saved through OLE. The icon must be written at the caller's
        // current position inside existing content without disturbing the bytes before or after it, the stream
        // must stay open for further writes, and the saved icon must reload with the same size and colors.
        using Icon owner = new(Helpers.GetTestBitmapPath("16x16_one_entry_4bit.ico"), 16, 16);
        using Icon icon = Icon.FromHandle(owner.Handle);
        Size size = owner.Size;
        Assert.Equal(new Size(16, 16), size);
        Color[][] expectedPixels = GetPixels(owner);

        const int Offset = 8;
        byte[] existing = CreateStreamContent(Offset + 4096);
        byte[] suffix = [0xDD, 0xEE];

        using MemoryStream outputStream = new();
        outputStream.Write(existing);
        outputStream.Position = Offset;
        icon.Save(outputStream);

        Assert.True(outputStream.CanWrite);
        int savedEnd = (int)outputStream.Position;
        Assert.InRange(savedEnd, Offset + 1, existing.Length - 1);
        Assert.Equal((long)existing.Length, outputStream.Length);

        byte[] output = outputStream.ToArray();
        Assert.Equal(existing[..Offset], output[..Offset]);
        Assert.Equal(existing[savedEnd..], output[savedEnd..]);

        // The written range must be exactly one icon file: its single directory entry ends where the save stopped.
        ReadOnlySpan<byte> saved = output.AsSpan(Offset);
        Assert.Equal(0, BitConverter.ToUInt16(saved[0..2]));
        Assert.Equal(1, BitConverter.ToUInt16(saved[2..4]));
        Assert.Equal(1, BitConverter.ToUInt16(saved[4..6]));
        uint bytesInResource = BitConverter.ToUInt32(saved[14..18]);
        uint imageOffset = BitConverter.ToUInt32(saved[18..22]);
        Assert.Equal((long)savedEnd, Offset + imageOffset + bytesInResource);

        outputStream.Write(suffix);
        Assert.Equal(suffix, outputStream.ToArray()[savedEnd..(savedEnd + suffix.Length)]);

        using Icon loaded = new(new MemoryStream(output[Offset..savedEnd]), size.Width, size.Height);
        Assert.Equal(size, loaded.Size);
        using Bitmap bitmap = loaded.ToBitmap();
        Assert.Equal(size, bitmap.Size);
        for (int y = 0; y < size.Height; y++)
        {
            for (int x = 0; x < size.Width; x++)
            {
                Color expected = expectedPixels[y][x];
                Color actual = bitmap.GetPixel(x, y);
                Assert.True(
                    expected.R == actual.R && expected.G == actual.G && expected.B == actual.B,
                    $"Expected {expected} at ({x}, {y}) but got {actual}.");
            }
        }
    }

    private static byte[] CreateStreamContent(int length)
    {
        byte[] content = new byte[length];
        for (int i = 0; i < content.Length; i++)
        {
            content[i] = (byte)(0x5A ^ i);
        }

        return content;
    }

    [Fact]
    public void ToBitmap_ArgbIconData_ReturnsExactPixelsFromAlphaChannel()
    {
        // A 32-bit icon entry is converted from its own color data: every pixel, including partial and zero alpha,
        // keeps its exact ARGB value, rows are not flipped, and the AND mask neither hides pixels the alpha keeps
        // nor changes the color stored in zero-alpha pixels.
        (byte[] data, Size size, uint[] expectedPixels) = GetIconFixture(32);
        using Icon icon = new(new MemoryStream(data), size.Width, size.Height);

        using Bitmap bitmap = icon.ToBitmap();

        Assert.Equal(PixelFormat.Format32bppArgb, bitmap.PixelFormat);
        AssertIconPixels(bitmap, size, expectedPixels, exactTransparentColor: true);
    }

    [Fact]
    public void ToBitmap_MonochromeIconData_UsesMaskForTransparency()
    {
        // A monochrome icon entry has no alpha channel, so its AND mask decides transparency: unmasked pixels
        // keep their exact black or white color and masked pixels become fully transparent.
        (byte[] data, Size size, uint[] expectedPixels) = GetIconFixture(1);
        using Icon icon = new(new MemoryStream(data), size.Width, size.Height);

        using Bitmap bitmap = icon.ToBitmap();

        Assert.Equal(PixelFormat.Format32bppArgb, bitmap.PixelFormat);
        AssertIconPixels(bitmap, size, expectedPixels);
    }

    [Theory]
    [InlineData(32)]
    [InlineData(1)]
    public void ToBitmap_ReturnsBitmapIndependentOfIconAndOtherBitmaps(int bitCount)
    {
        // Each converted bitmap owns its pixels: changing one does not affect another conversion or the icon,
        // and it stays fully usable (readable, writable and savable) after the icon and its handle are disposed.
        (byte[] data, Size size, uint[] expectedPixels) = GetIconFixture(bitCount);
        Icon icon = new(new MemoryStream(data), size.Width, size.Height);
        IntPtr handle = icon.Handle;

        using Bitmap first = icon.ToBitmap();
        using Bitmap second = icon.ToBitmap();
        Color changed = Color.FromArgb(0x7F, 0x12, 0x34, 0x56);
        first.SetPixel(0, 0, changed);

        Assert.Equal(changed, first.GetPixel(0, 0));
        AssertIconPixels(second, size, expectedPixels);
        using (Bitmap third = icon.ToBitmap())
        {
            AssertIconPixels(third, size, expectedPixels);
        }

        icon.Dispose();
        Assert.False(IsLiveIconHandle(handle));

        AssertIconPixels(second, size, expectedPixels);
        uint[] firstExpected = [(uint)changed.ToArgb(), .. expectedPixels[1..]];
        AssertIconPixels(first, size, firstExpected);

        second.SetPixel(size.Width - 1, size.Height - 1, changed);
        Assert.Equal(changed, second.GetPixel(size.Width - 1, size.Height - 1));

        using MemoryStream pngStream = new();
        first.Save(pngStream, ImageFormat.Png);
        pngStream.Position = 0;
        using Bitmap reloaded = new(pngStream);
        AssertIconPixels(reloaded, size, firstExpected);
    }

    // Returns a deterministic single-entry icon file for a non-square image so row order and size are observable.
    // 32-bit data uses straight ARGB values, including a zero-alpha pixel with color that the AND mask does not
    // cover and an opaque pixel that it does; 1-bit data uses a black and white palette where masked pixels carry
    // no color. Expected pixels with zero alpha are transparent.
    private static (byte[] Data, Size Size, uint[] ExpectedPixels) GetIconFixture(int bitCount)
    {
        if (bitCount == 32)
        {
            uint[] pixels =
            [
                0xFF102030, 0x80405060, 0x00000000, 0x40FF0000,
                0x00ABCDEF, 0xFF00FF00, 0xC00000FF, 0xFFFFFFFF
            ];

            bool[] mask = [false, false, true, false, false, true, false, false];
            return (CreateIconData(4, 2, 32, pixels, mask), new Size(4, 2), pixels);
        }

        Assert.Equal(1, bitCount);
        uint[] indices =
        [
            1, 0, 0, 1,
            0, 1, 0, 0
        ];

        bool[] monochromeMask = [false, false, true, false, false, false, false, true];
        uint[] expected =
        [
            0xFFFFFFFF, 0xFF000000, 0x00000000, 0xFFFFFFFF,
            0xFF000000, 0xFFFFFFFF, 0xFF000000, 0x00000000
        ];

        return (CreateIconData(4, 2, 1, indices, monochromeMask), new Size(4, 2), expected);
    }

    private static byte[] CreateIconData(int width, int height, int bitCount, uint[] pixels, bool[] mask)
    {
        int colorStride = (width * bitCount + 31) / 32 * 4;
        int maskStride = (width + 31) / 32 * 4;
        int paletteSize = bitCount == 1 ? 2 * sizeof(uint) : 0;
        int imageSize = 40 + paletteSize + (colorStride + maskStride) * height;

        using MemoryStream stream = new();
        using BinaryWriter writer = new(stream);

        // ICONDIR and the single ICONDIRENTRY.
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)1);
        writer.Write((byte)width);
        writer.Write((byte)height);
        writer.Write((byte)(bitCount == 1 ? 2 : 0));
        writer.Write((byte)0);
        writer.Write((ushort)1);
        writer.Write((ushort)bitCount);
        writer.Write(imageSize);
        writer.Write(22);

        // BITMAPINFOHEADER: the height covers both the color and the mask bitmaps.
        writer.Write(40);
        writer.Write(width);
        writer.Write(height * 2);
        writer.Write((ushort)1);
        writer.Write((ushort)bitCount);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);

        if (bitCount == 1)
        {
            writer.Write(0x00000000u);
            writer.Write(0x00FFFFFFu);
        }

        // Both bitmaps are stored bottom-up.
        for (int y = height - 1; y >= 0; y--)
        {
            byte[] row = new byte[colorStride];
            for (int x = 0; x < width; x++)
            {
                uint pixel = pixels[y * width + x];
                if (bitCount == 32)
                {
                    BitConverter.TryWriteBytes(row.AsSpan(x * 4), pixel);
                }
                else if (pixel != 0)
                {
                    row[x / 8] |= (byte)(0x80 >> (x % 8));
                }
            }

            writer.Write(row);
        }

        for (int y = height - 1; y >= 0; y--)
        {
            byte[] row = new byte[maskStride];
            for (int x = 0; x < width; x++)
            {
                if (mask[y * width + x])
                {
                    row[x / 8] |= (byte)(0x80 >> (x % 8));
                }
            }

            writer.Write(row);
        }

        writer.Flush();
        byte[] data = stream.ToArray();
        Assert.Equal(22 + imageSize, data.Length);
        return data;
    }

    private static void AssertIconPixels(Bitmap bitmap, Size size, uint[] expectedPixels, bool exactTransparentColor = false)
    {
        Assert.Equal(size, bitmap.Size);
        for (int y = 0; y < size.Height; y++)
        {
            for (int x = 0; x < size.Width; x++)
            {
                uint expected = expectedPixels[y * size.Width + x];
                Color actual = bitmap.GetPixel(x, y);
                if (expected >> 24 == 0 && !exactTransparentColor)
                {
                    // Fully transparent pixels produced by masking or re-encoding have no meaningful color.
                    Assert.True(actual.A == 0, $"Expected transparent pixel at ({x}, {y}) but got {actual}.");
                }
                else
                {
                    Assert.True(expected == (uint)actual.ToArgb(), $"Expected 0x{expected:X8} at ({x}, {y}) but got 0x{(uint)actual.ToArgb():X8}.");
                }
            }
        }
    }

    public static IEnumerable<TheoryDataRow<Icon>> ToBitmap_TestData()
    {
        yield return new(new Icon(Helpers.GetTestBitmapPath("16x16_one_entry_4bit.ico")));
        yield return new(new Icon(Helpers.GetTestBitmapPath("32x32_one_entry_4bit.ico")));
        yield return new(new Icon(Helpers.GetTestBitmapPath("48x48_one_entry_1bit.ico")));
        yield return new(new Icon(Helpers.GetTestBitmapPath("64x64_one_entry_8bit.ico")));
        yield return new(new Icon(Helpers.GetTestBitmapPath("96x96_one_entry_8bit.ico")));
        yield return new(new Icon(Helpers.GetTestBitmapPath("256x256_two_entries_multiple_bits.ico"), 48, 48));
        yield return new(new Icon(Helpers.GetTestBitmapPath("256x256_two_entries_multiple_bits.ico"), 256, 256));
        yield return new(new Icon(Helpers.GetTestBitmapPath("256x256_two_entries_multiple_bits.ico"), 0, 0));
    }

    [Theory]
    [MemberData(nameof(ToBitmap_TestData))]
    public void ToBitmap_BitmapIcon_ReturnsExpected(Icon icon)
    {
        try
        {
            using Bitmap bitmap = icon.ToBitmap();
            Assert.NotSame(icon.ToBitmap(), bitmap);
            Assert.Equal(PixelFormat.Format32bppArgb, bitmap.PixelFormat);
            Assert.Empty(bitmap.Palette.Entries);
            Assert.Equal(icon.Width, bitmap.Width);
            Assert.Equal(icon.Height, bitmap.Height);

            Assert.Equal(ImageFormat.MemoryBmp, bitmap.RawFormat);
            Assert.Equal(2, bitmap.Flags);
        }
        finally
        {
            icon.Dispose();
        }
    }

    [Fact]
    public void ToBitmap_BitmapIconFromHandle_ReturnsExpected()
    {
        // Handle refers to an icon without any colour. This is not in ToBitmap_TestData as there is
        // a chance that the original icon will be finalized as it is not kept alive in the iterator.
        using Icon originalIcon = new(Helpers.GetTestBitmapPath("48x48_one_entry_1bit.ico"));
        using Icon icon = Icon.FromHandle(originalIcon.Handle);
        ToBitmap_BitmapIcon_ReturnsExpected(icon);
    }

    private const string DontSupportPngFramesInIcons = "Switch.System.Drawing.DontSupportPngFramesInIcons";

    [Fact]
    public void ToBitmap_PngIconSupportedInSwitches_Success()
    {
        static void VerifyPng()
        {
            using Icon icon = GetPngIcon();
            using Bitmap bitmap = icon.ToBitmap();
            using (Bitmap secondBitmap = icon.ToBitmap())
            {
                Assert.NotSame(icon.ToBitmap(), bitmap);
            }

            Assert.Equal(PixelFormat.Format32bppArgb, bitmap.PixelFormat);
            Assert.Empty(bitmap.Palette.Entries);
            Assert.Equal(icon.Width, bitmap.Width);
            Assert.Equal(icon.Height, bitmap.Height);

            Assert.Equal(ImageFormat.Png, bitmap.RawFormat);
            Assert.Equal(77842, bitmap.Flags);
        }

        if (RemoteExecutor.IsSupported && (!AppContext.TryGetSwitch(DontSupportPngFramesInIcons, out bool isEnabled) || isEnabled))
        {
            RemoteExecutor.Invoke(() =>
            {
                AppContext.SetSwitch(DontSupportPngFramesInIcons, false);
                VerifyPng();
            }).Dispose();
        }
        else
        {
            VerifyPng();
        }
    }

    [Fact]
    public void ToBitmap_PngIconNotSupportedInSwitches_ThrowsArgumentOutOfRangeException()
    {
        static void VerifyPngNotSupported()
        {
            using Icon icon = GetPngIcon();
            AssertExtensions.Throws<ArgumentOutOfRangeException>(null, icon.ToBitmap);
        }

        if (RemoteExecutor.IsSupported && (!AppContext.TryGetSwitch(DontSupportPngFramesInIcons, out bool isEnabled) || !isEnabled))
        {
            RemoteExecutor.Invoke(() =>
            {
                AppContext.SetSwitch(DontSupportPngFramesInIcons, true);
                VerifyPngNotSupported();
            }).Dispose();
        }
        else
        {
            if (AppContext.TryGetSwitch(DontSupportPngFramesInIcons, out bool enabled) && enabled)
                VerifyPngNotSupported();
        }
    }

    private static Icon GetPngIcon()
    {
        using MemoryStream stream = new();
        // Create a PNG inside an ICO.
        using (Bitmap bitmap = new(10, 10))
        {
            stream.Write([0, 0, 1, 0, 1, 0, (byte)bitmap.Width, (byte)bitmap.Height, 0, 0, 0, 0, 32, 0, 0, 0, 0, 0, 22, 0, 0, 0], 0, 22);

            // Writing actual data
            bitmap.Save(stream, ImageFormat.Png);
        }

        // Getting data length (file length minus header)
        long length = stream.Length - 22;
        stream.Seek(14, SeekOrigin.Begin);
        stream.WriteByte((byte)length);
        stream.WriteByte((byte)(length >> 8));

        // Read the PNG inside an ICO.
        stream.Position = 0;
        return new Icon(stream);
    }

    [Fact]
    public void FromHandle_IconHandleOneTime_Success()
    {
        using Icon icon1 = new(Helpers.GetTestBitmapPath("16x16_one_entry_4bit.ico"));
        using Icon icon2 = Icon.FromHandle(icon1.Handle);
        Assert.Equal(icon1.Handle, icon2.Handle);
        Assert.Equal(icon1.Size, icon2.Size);
        SaveAndCompare(icon2, false);
    }

    [Fact]
    public void FromHandle_IconHandleMultipleTime_Success()
    {
        using Icon icon1 = new(Helpers.GetTestBitmapPath("16x16_one_entry_4bit.ico"));
        using (Icon icon2 = Icon.FromHandle(icon1.Handle))
        {
            Assert.Equal(icon1.Handle, icon2.Handle);
            Assert.Equal(icon1.Size, icon2.Size);
            SaveAndCompare(icon2, false);
        }

        using Icon icon3 = Icon.FromHandle(icon1.Handle);
        Assert.Equal(icon1.Handle, icon3.Handle);
        Assert.Equal(icon1.Size, icon3.Size);
        SaveAndCompare(icon3, false);
    }

    [Fact]
    public void FromHandle_BitmapHandleOneTime_Success()
    {
        IntPtr handle;
        using (Icon icon1 = new(Helpers.GetTestBitmapPath("16x16_one_entry_4bit.ico")))
        {
            handle = icon1.ToBitmap().GetHicon();
        }

        using Icon icon2 = Icon.FromHandle(handle);
        Assert.Equal(handle, icon2.Handle);
        Assert.Equal(new Size(16, 16), icon2.Size);
        SaveAndCompare(icon2, false);
    }

    [Fact]
    public void FromHandle_BitmapHandleMultipleTime_Success()
    {
        IntPtr handle;
        using (Icon icon1 = new(Helpers.GetTestBitmapPath("16x16_one_entry_4bit.ico")))
        {
            handle = icon1.ToBitmap().GetHicon();
        }

        using (Icon icon2 = Icon.FromHandle(handle))
        {
            Assert.Equal(handle, icon2.Handle);
            Assert.Equal(new Size(16, 16), icon2.Size);
            SaveAndCompare(icon2, false);
        }

        using Icon icon3 = Icon.FromHandle(handle);
        Assert.Equal(handle, icon3.Handle);
        Assert.Equal(new Size(16, 16), icon3.Size);
        SaveAndCompare(icon3, false);
    }

    [Fact]
    public void FromHandle_Zero_ThrowsArgumentException()
    {
        AssertExtensions.Throws<ArgumentException>("handle", null, () => Icon.FromHandle(IntPtr.Zero));
    }

    [Fact]
    public void Size_GetWhenDisposed_ThrowsObjectDisposedException()
    {
        Icon icon = new(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"));
        icon.Dispose();

        Assert.Throws<ObjectDisposedException>(() => icon.Width);
        Assert.Throws<ObjectDisposedException>(() => icon.Height);
        Assert.Throws<ObjectDisposedException>(() => icon.Size);
    }

    private static void SaveAndCompare(Icon icon, bool alpha)
    {
        using MemoryStream outputStream = new();
        icon.Save(outputStream);
        outputStream.Position = 0;

        using Icon loaded = new(outputStream);
        Assert.Equal(icon.Height, loaded.Height);
        Assert.Equal(icon.Width, loaded.Width);

        using Bitmap expected = icon.ToBitmap();
        using Bitmap actual = loaded.ToBitmap();
        Assert.Equal(expected.Height, actual.Height);
        Assert.Equal(expected.Width, actual.Width);

        for (int y = 0; y < expected.Height; y++)
        {
            for (int x = 0; x < expected.Width; x++)
            {
                Color e = expected.GetPixel(x, y);
                Color a = actual.GetPixel(x, y);
                if (alpha)
                {
                    Assert.Equal(e.A, a.A);
                }

                Assert.Equal(e.R, a.R);
                Assert.Equal(e.G, a.G);
                Assert.Equal(e.B, a.B);
            }
        }
    }

    [Fact]
    public void CorrectColorDepthExtracted()
    {
        using var stream = File.OpenRead(Helpers.GetTestBitmapPath("pngwithheight_icon.ico"));
        using Icon icon = new(stream, new Size(32, 32));
        // The first 32x32 icon isn't 32 bit. Checking a few pixels that are in the 32 bit entry.
        using Bitmap bitmap = icon.ToBitmap();
        Assert.Equal(new Size(32, 32), bitmap.Size);

        int expectedBitDepth;
        string fieldName = PlatformDetection.IsNetFramework ? "bitDepth" : "s_bitDepth";
        FieldInfo fi = typeof(Icon).GetField(fieldName, BindingFlags.Static | BindingFlags.NonPublic);
        expectedBitDepth = (int)fi.GetValue(null);

        // If the first icon entry was picked, the color would be black: 0xFF000000?

        switch (expectedBitDepth)
        {
            case 32:
                Assert.Equal(0x879EE532u, (uint)bitmap.GetPixel(0, 0).ToArgb());
                Assert.Equal(0x661CD8B7u, (uint)bitmap.GetPixel(0, 31).ToArgb());
                break;
            case 16:
            case 8:
                // There is no 16 bit 32x32 icon in this file, 8 will be picked
                // as the closest match.
                Assert.Equal(0x00000000u, (uint)bitmap.GetPixel(0, 0).ToArgb());
                Assert.Equal(0xFF000000u, (uint)bitmap.GetPixel(0, 31).ToArgb());
                break;
            default:
                Assert.Fail($"Unexpected bitmap depth: {expectedBitDepth}");
                break;
        }
    }

#if NET8_0_OR_GREATER
    [Fact]
    public void ExtractIcon_NullPath_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => { Icon.ExtractIcon(null!, 0, 16); });
        Assert.Throws<ArgumentNullException>(() => { Icon.ExtractIcon(null!, 0); });
    }

    [Fact]
    public void ExtractIcon_EmptyPath_ThrowsIOException()
    {
        Assert.Throws<IOException>(() => { Icon.ExtractIcon(string.Empty, 0, 16); });
        Assert.Throws<IOException>(() => { Icon.ExtractIcon(string.Empty, 0); });
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(int.MinValue)]
    [InlineData(ushort.MaxValue + 1)]
    public void ExtractIcon_InvalidSize_ThrowsArgumentOutOfRange(int size)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => { Icon.ExtractIcon("Foo", 0, size); });
    }

    [Fact]
    public void ExtractIcon_FileDoesNotExist_ThrowsIOException()
    {
        Assert.Throws<IOException>(() =>
        {
            Icon.ExtractIcon(Path.GetRandomFileName() + ".ico", 0, 16);
        });

        Assert.Throws<IOException>(() =>
        {
            Icon.ExtractIcon(Path.GetRandomFileName() + ".ico", 0);
        });
    }

    [Fact]
    public void ExtractIcon_InvalidExistingFile_ReturnsNull()
    {
        using TempFile file = TempFile.Create("NotAnIcon");
        Assert.Null(Icon.ExtractIcon(file.Path, 0, 16));
        Assert.Null(Icon.ExtractIcon(file.Path, 0));
    }

    [Fact]
    public void ExtractIcon_IterateRegeditByIndex()
    {
        Icon? icon;
        int count = 0;
        while ((icon = Icon.ExtractIcon("regedit.exe", count, 16)) is not null)
        {
            Assert.NotEqual(0, icon.Handle);
            Assert.Equal(16, icon.Width);
            Assert.Equal(16, icon.Height);
            count++;
            icon.Dispose();
        }

        // Recent builds of Windows have added a few more icons to regedit.
        Assert.True(count is 7 or 5, $"count was {count}, expected 5 or 7");
    }

    [Fact]
    public void ExtractIcon_RegeditByResourceId()
    {
        using Icon? icon = Icon.ExtractIcon("regedit.exe", -100, 256);
        Assert.NotNull(icon);
        Assert.Equal(256, icon.Width);
        Assert.Equal(256, icon.Height);
    }
#endif
}
