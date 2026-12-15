// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.InteropServices;
using Microsoft.DotNet.RemoteExecutor;
using Windows.Win32;
using Windows.Win32.Graphics.Gdi;

namespace System.Drawing.Imaging.Tests;

public unsafe class MetafileHandleAndPlaybackTests
{
    // A solid-color FillRects record holds an inline ARGB color, a rectangle count and one RectangleF.
    private const int FillRectsDataSize = 24;

    public static TheoryData<EmfType> EmfTypes => new() { EmfType.EmfOnly, EmfType.EmfPlusOnly, EmfType.EmfPlusDual };

    [Theory]
    [MemberData(nameof(EmfTypes))]
    public void GetHenhmetafile_ReturnsCallerOwnedHandleAndInvalidatesSource(EmfType emfType)
    {
        // Retrieving the enhanced metafile handle gives the caller the exact recorded EMF and leaves the managed
        // source unusable: later operations report an invalid parameter instead of using the handle, the handle
        // outlives disposal of the source, and the caller can still render it and must delete it.
        byte[] bytes = CreateStripedMetafile(emfType);
        Metafile source = new(new MemoryStream(bytes));
        RectangleF bounds = source.GetMetafileHeader().Bounds;
        HENHMETAFILE hemf = (HENHMETAFILE)source.GetHenhmetafile();
        try
        {
            Assert.False(hemf.IsNull);
            Assert.Equal(bytes, GetBits(hemf));
            Assert.Equal(bounds, Metafile.GetMetafileHeader((nint)hemf.Value).Bounds);

            using Bitmap target = new(32, 32);
            using Graphics graphics = Graphics.FromImage(target);
            AssertExtensions.Throws<ArgumentException>(null, () => source.Size);
            AssertExtensions.Throws<ArgumentException>(null, () => source.GetMetafileHeader());
            AssertExtensions.Throws<ArgumentException>(null, () => source.GetHenhmetafile());
            AssertExtensions.Throws<ArgumentException>(null, () => source.Clone());
            AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawImage(source, 0, 0, 32, 32));

            source.Dispose();
            Assert.Equal(bytes, GetBits(hemf));

            using Bitmap expected = new(32, 32);
            using (Metafile reloaded = new(new MemoryStream(bytes)))
            using (Graphics expectedGraphics = Graphics.FromImage(expected))
            {
                expectedGraphics.DrawImage(reloaded, 0, 0, 32, 32);
            }

            using (Metafile wrapper = new((nint)hemf.Value, deleteEmf: false))
            {
                graphics.DrawImage(wrapper, 0, 0, 32, 32);
            }

            AssertSamePixels(expected, target);
            Assert.Contains(Color.Red.ToArgb(), GetColors(target));

            // A wrapper that does not own the handle leaves it for the caller to delete.
            Assert.Equal(bytes, GetBits(hemf));
            Assert.True(PInvokeCore.DeleteEnhMetaFile(hemf));
            Assert.Equal(0u, PInvokeCore.GetEnhMetaFileBits(hemf, 0, null));
            hemf = default;
        }
        finally
        {
            source.Dispose();
            if (!hemf.IsNull)
            {
                PInvokeCore.DeleteEnhMetaFile(hemf);
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetHenhmetafile_HandleConstructedMetafile_ReturnsSameHandleToCaller(bool deleteEmf)
    {
        // A metafile created from an enhanced metafile handle returns that same handle, and returning it releases
        // the metafile's ownership even when it was asked to delete the handle.
        byte[] bytes = CreateStripedMetafile(EmfType.EmfPlusDual);
        HENHMETAFILE hemf;
        using (Metafile loaded = new(new MemoryStream(bytes)))
        {
            hemf = (HENHMETAFILE)loaded.GetHenhmetafile();
        }

        try
        {
            Metafile metafile = new((nint)hemf.Value, deleteEmf);
            Assert.Equal((nint)hemf.Value, metafile.GetHenhmetafile());
            metafile.Dispose();

            Assert.Equal(bytes, GetBits(hemf));
            Assert.True(PInvokeCore.DeleteEnhMetaFile(hemf));
            hemf = default;
        }
        finally
        {
            if (!hemf.IsNull)
            {
                PInvokeCore.DeleteEnhMetaFile(hemf);
            }
        }
    }

    [Fact]
    public void GetHenhmetafile_RecordingMetafile_ThrowsUntilRecordingCompletes()
    {
        // The enhanced metafile handle does not exist until recording ends: asking for it before a Graphics is
        // created or while one is recording fails, and after the Graphics is disposed it returns the complete
        // recorded EMF.
        using Bitmap reference = new(16, 16);
        using Graphics referenceGraphics = Graphics.FromImage(reference);
        using MemoryStream stream = new();
        Metafile recording;
        nint hdc = referenceGraphics.GetHdc();
        try
        {
            recording = new(stream, hdc, new Rectangle(0, 0, 16, 16), MetafileFrameUnit.Pixel, EmfType.EmfPlusDual);
        }
        finally
        {
            referenceGraphics.ReleaseHdc(hdc);
        }

        HENHMETAFILE hemf = default;
        try
        {
            AssertExtensions.Throws<ArgumentException>(null, () => recording.GetHenhmetafile());
            using (Graphics recorder = Graphics.FromImage(recording))
            {
                recorder.FillRectangle(Brushes.Red, 0, 0, 8, 16);
                AssertExtensions.Throws<ArgumentException>(null, () => recording.GetHenhmetafile());
            }

            hemf = (HENHMETAFILE)recording.GetHenhmetafile();
            Assert.False(hemf.IsNull);
            Assert.Equal(stream.ToArray(), GetBits(hemf));
            Assert.Equal(MetafileType.EmfPlusDual, Metafile.GetMetafileHeader((nint)hemf.Value).Type);
        }
        finally
        {
            recording.Dispose();
            if (!hemf.IsNull)
            {
                PInvokeCore.DeleteEnhMetaFile(hemf);
            }
        }
    }

    [Fact]
    public void PlayRecord_OutsideEnumeration_ThrowsArgumentException()
    {
        // Records can only be played back from inside a Graphics.EnumerateMetafile callback; playing a valid
        // record before any enumeration or after enumeration has finished fails without drawing anything.
        using Metafile metafile = new(new MemoryStream(CreateStripedMetafile(EmfType.EmfPlusOnly)));
        byte[] fill = CreateFillRectsData(Color.Red);
        AssertExtensions.Throws<ArgumentException>(null, () =>
            metafile.PlayRecord(EmfPlusRecordType.FillRects, 0x8000, FillRectsDataSize, fill));

        using Bitmap target = new(32, 32);
        using (Graphics graphics = Graphics.FromImage(target))
        {
            int callbacks = 0;
            Graphics.EnumerateMetafileProc callback = (_, _, _, _, _) =>
            {
                callbacks++;
                return true;
            };

            graphics.EnumerateMetafile(metafile, new Rectangle(0, 0, 32, 32), callback);
            GC.KeepAlive(callback);
            Assert.NotEqual(0, callbacks);

            // Playback state ends with the enumeration, not with disposal of the destination Graphics.
            AssertExtensions.Throws<ArgumentException>(null, () =>
                metafile.PlayRecord(EmfPlusRecordType.FillRects, 0x8000, FillRectsDataSize, fill));
            AssertExtensions.Throws<ArgumentException>(null, () =>
                metafile.PlayRecord(EmfPlusRecordType.EndOfFile, 0, 0, null!));
        }

        AssertExtensions.Throws<ArgumentException>(null, () =>
            metafile.PlayRecord(EmfPlusRecordType.FillRects, 0x8000, FillRectsDataSize, fill));
        Assert.Empty(GetColors(target));
    }

    [Theory]
    [InlineData("ZeroType", typeof(ArgumentException), null)]
    [InlineData("NegativeSize", typeof(ArgumentException), null)]
    [InlineData("UnknownType", null, null)]
    [InlineData("TruncatedData", null, null)]
    public void PlayRecord_InvalidRecord_FailsSafelyAndPlaybackContinues(
        string invalidRecord,
        Type? expectedException,
        string? expectedParamName)
    {
        // Replaying the red stripe's record with a bad type, size or buffer must either be rejected with an
        // argument exception or be ignored by GDI+; it must not read past the buffer, draw the red stripe, or
        // stop the remaining records (including the blue stripe) from playing.
        PlayWithInvalidFirstFill(invalidRecord, expectedException, expectedParamName);
    }

    [Theory]
    [InlineData("NullData")]
    [InlineData("SizeExceedsData")]
    public void PlayRecord_BufferSmallerThanSize_ThrowsBeforeGdiPlusReadsIt(string invalidRecord)
    {
        // A missing buffer, or one shorter than the declared size, must be rejected before GDI+ reads it. Without
        // that check GDI+ dereferences null or reads past the array, so each case runs in a separate process to
        // keep a regression from ending the run.
        RemoteExecutor.Invoke(static invalidRecord =>
        {
            if (invalidRecord == "NullData")
            {
                PlayWithInvalidFirstFill(invalidRecord, typeof(ArgumentNullException), "data");
            }
            else
            {
                PlayWithInvalidFirstFill(invalidRecord, typeof(ArgumentOutOfRangeException), "dataSize");
            }
        }, invalidRecord).Dispose();
    }

    private static void PlayWithInvalidFirstFill(
        string invalidRecord,
        Type? expectedException,
        string? expectedParamName)
    {
        using Metafile metafile = new(new MemoryStream(CreateStripedMetafile(EmfType.EmfPlusOnly)));
        using Bitmap target = new(32, 32);
        bool replacedFirstFill = false;
        int emptyRecords = 0;
        Exception? invalidPlayResult = null;
        Exception? callbackFailure = null;
        using (Graphics graphics = Graphics.FromImage(target))
        {
            // Failures are captured so that nothing unwinds through the native enumeration.
            Graphics.EnumerateMetafileProc callback = (type, flags, size, data, _) =>
            {
                try
                {
                    if (size == 0)
                    {
                        // Records without a payload, such as the end of file, may be replayed without a buffer.
                        emptyRecords++;
                        metafile.PlayRecord(type, flags, 0, null!);
                        return true;
                    }

                    byte[] copy = new byte[size];
                    Marshal.Copy(data, copy, 0, size);

                    if (type == EmfPlusRecordType.FillRects && !replacedFirstFill)
                    {
                        replacedFirstFill = true;
                        Assert.Equal(Color.Red.ToArgb(), BitConverter.ToInt32(copy, 0));
                        invalidPlayResult = Record.Exception(() => PlayInvalid(metafile, invalidRecord, flags, copy));
                        return true;
                    }

                    metafile.PlayRecord(type, flags, size, copy);
                    return true;
                }
                catch (Exception ex)
                {
                    callbackFailure = ex;
                    return false;
                }
            };

            Exception? enumerationResult = Record.Exception(
                () => graphics.EnumerateMetafile(metafile, new Rectangle(0, 0, 32, 32), callback));
            GC.KeepAlive(callback);
            Assert.Null(callbackFailure);
            Assert.Null(enumerationResult);
        }

        Assert.True(replacedFirstFill);
        Assert.NotEqual(0, emptyRecords);
        if (expectedException is null)
        {
            Assert.Null(invalidPlayResult);
        }
        else
        {
            Assert.IsType(expectedException, invalidPlayResult);
            Assert.Equal(expectedParamName, ((ArgumentException)invalidPlayResult!).ParamName);
        }

        HashSet<int> colors = GetColors(target);
        Assert.Contains(Color.Blue.ToArgb(), colors);
        Assert.DoesNotContain(Color.Red.ToArgb(), colors);
    }

    private static void PlayInvalid(Metafile metafile, string invalidRecord, int flags, byte[] data)
    {
        switch (invalidRecord)
        {
            case "ZeroType":
                metafile.PlayRecord(0, flags, data.Length, data);
                break;
            case "NegativeSize":
                metafile.PlayRecord(EmfPlusRecordType.FillRects, flags, -1, data);
                break;
            case "NullData":
                metafile.PlayRecord(EmfPlusRecordType.FillRects, flags, data.Length, null!);
                break;
            case "SizeExceedsData":
                metafile.PlayRecord(EmfPlusRecordType.FillRects, flags, data.Length + 1, data);
                break;
            case "UnknownType":
                metafile.PlayRecord((EmfPlusRecordType)9999, flags, data.Length, data);
                break;
            case "TruncatedData":
                // Only the color fits, so the record no longer describes a rectangle to fill.
                metafile.PlayRecord(EmfPlusRecordType.FillRects, flags, 4, data[..4]);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(invalidRecord));
        }
    }

    private static byte[] CreateStripedMetafile(EmfType emfType)
    {
        // Records a red left stripe followed by a blue right stripe.
        using Bitmap reference = new(16, 16);
        using Graphics referenceGraphics = Graphics.FromImage(reference);
        using MemoryStream stream = new();
        nint hdc = referenceGraphics.GetHdc();
        try
        {
            using Metafile recording = new(stream, hdc, new Rectangle(0, 0, 16, 16), MetafileFrameUnit.Pixel, emfType);
            using Graphics recorder = Graphics.FromImage(recording);
            recorder.FillRectangle(Brushes.Red, 0, 0, 8, 16);
            recorder.FillRectangle(Brushes.Blue, 8, 0, 8, 16);
        }
        finally
        {
            referenceGraphics.ReleaseHdc(hdc);
        }

        return stream.ToArray();
    }

    private static byte[] CreateFillRectsData(Color color)
    {
        byte[] data = new byte[FillRectsDataSize];
        BitConverter.GetBytes(color.ToArgb()).CopyTo(data, 0);
        BitConverter.GetBytes(1).CopyTo(data, 4);
        BitConverter.GetBytes(16f).CopyTo(data, 16);
        BitConverter.GetBytes(16f).CopyTo(data, 20);
        return data;
    }

    private static byte[] GetBits(HENHMETAFILE hemf)
    {
        uint size = PInvokeCore.GetEnhMetaFileBits(hemf, 0, null);
        Assert.NotEqual(0u, size);
        byte[] bits = new byte[size];
        fixed (byte* b = bits)
        {
            Assert.Equal(size, PInvokeCore.GetEnhMetaFileBits(hemf, size, b));
        }

        return bits;
    }

    private static HashSet<int> GetColors(Bitmap bitmap)
    {
        HashSet<int> colors = [];
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Color color = bitmap.GetPixel(x, y);
                if (color.A > 0)
                {
                    colors.Add(color.ToArgb());
                }
            }
        }

        return colors;
    }

    private static void AssertSamePixels(Bitmap expected, Bitmap actual)
    {
        for (int y = 0; y < expected.Height; y++)
        {
            for (int x = 0; x < expected.Width; x++)
            {
                Assert.Equal(expected.GetPixel(x, y).ToArgb(), actual.GetPixel(x, y).ToArgb());
            }
        }
    }
}
