// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace System.Drawing.Tests;

public partial class GraphicsTests
{
    private const int DibSize = 8;

    // A Graphics created over a memory device context owned by the caller only borrows it. Disposing
    // the Graphics, with or without a device context still acquired from it, leaves the caller's device
    // context alive with its saved-state depth unchanged, the state the caller saved beforehand still
    // restorable, its bitmap still selected, and the GDI+ output kept. The disposed Graphics then rejects
    // further calls with ArgumentException, and disposing it again is a no-op.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public unsafe void Dispose_BorrowedMemoryDC_LeavesCallerDCUsable(bool acquireHdc)
    {
        using CreateDcScope hdc = new(default);
        Assert.False(hdc.IsNull);
        HBITMAP hbitmap = CreateCallerDib(hdc, out void* bits);
        try
        {
            using SelectObjectScope bitmapScope = new(hdc, hbitmap);
            int callerSaveLevel = PInvokeCore.SaveDC(hdc);
            Assert.NotEqual(0, callerSaveLevel);
            int baselineSaveLevel = GetSaveLevel(hdc);

            Graphics graphics = Graphics.FromHdc(hdc);
            try
            {
                graphics.Clear(Color.Red);
                if (acquireHdc)
                {
                    Assert.Equal((nint)hdc.HDC, graphics.GetHdc());
                }

                graphics.Dispose();
                AssertDisposedGraphicsThrows(graphics);
                AssertCallerDCUsable(hdc, bits, baselineSaveLevel, Color.Blue);

                graphics.Dispose();
                AssertDisposedGraphicsThrows(graphics);
                AssertCallerDCUsable(hdc, bits, baselineSaveLevel, Color.Yellow);
            }
            finally
            {
                graphics.Dispose();
            }

            AssertCallerSavedStateRestorable(hdc, callerSaveLevel);
        }
        finally
        {
            PInvokeCore.DeleteObject(hbitmap);
        }
    }

    // A Graphics over a caller-owned memory device context only borrows it, so when such a Graphics is
    // abandoned while a device context is still acquired from it, finalizing it leaves the caller's device
    // context intact: its saved-state depth and the state the caller saved, its selected bitmap and the
    // earlier GDI+ output all survive, and the caller can keep drawing into it.
    [Fact]
    public unsafe void Finalize_AbandonedWithAcquiredBorrowedMemoryDC_LeavesCallerDCUsable()
    {
        using CreateDcScope hdc = new(default);
        Assert.False(hdc.IsNull);
        HBITMAP hbitmap = CreateCallerDib(hdc, out void* bits);
        try
        {
            using SelectObjectScope bitmapScope = new(hdc, hbitmap);
            int callerSaveLevel = PInvokeCore.SaveDC(hdc);
            Assert.NotEqual(0, callerSaveLevel);
            int baselineSaveLevel = GetSaveLevel(hdc);

            WeakReference graphics = CreateAndAbandonGraphicsWithAcquiredHdc(hdc);
            CollectUntilFinalized(graphics);

            AssertCallerDCUsable(hdc, bits, baselineSaveLevel, Color.Blue);
            AssertCallerSavedStateRestorable(hdc, callerSaveLevel);
        }
        finally
        {
            PInvokeCore.DeleteObject(hbitmap);
        }
    }

    // When an image Graphics is abandoned while its device context is still acquired, its finalizer
    // releases that device context: GDI output drawn through it reaches the bitmap, and the bitmap can be
    // drawn on and lend out a device context again.
    [Fact]
    public void Finalize_AbandonedImageGraphicsWithAcquiredHdc_ReleasesDeviceContext()
    {
        using Bitmap bitmap = new(10, 10, PixelFormat.Format32bppArgb);

        WeakReference graphics = CreateAndAbandonImageGraphicsWithAcquiredHdc(bitmap);
        CollectUntilFinalized(graphics);

        AssertRgb(Color.Red, bitmap.GetPixel(5, 5));
        AssertImageGraphicsUsable(bitmap, Color.Green);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateAndAbandonGraphicsWithAcquiredHdc(HDC hdc)
    {
        Graphics graphics = Graphics.FromHdc(hdc);
        try
        {
            graphics.Clear(Color.Red);
            Assert.Equal((nint)hdc, graphics.GetHdc());
        }
        catch
        {
            // Release while the caller's device context still exists rather than leaving it to the finalizer.
            graphics.Dispose();
            throw;
        }

        return new WeakReference(graphics);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateAndAbandonImageGraphicsWithAcquiredHdc(Bitmap bitmap)
    {
        Graphics graphics = Graphics.FromImage(bitmap);
        try
        {
            FillWithGdi(graphics.GetHdc(), Color.Red, new Rectangle(0, 0, 10, 10));
        }
        catch
        {
            graphics.Dispose();
            throw;
        }

        return new WeakReference(graphics);
    }

    private static void CollectUntilFinalized(WeakReference reference)
    {
        for (int i = 0; i < 10 && reference.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(reference.IsAlive);

        // A short weak reference is cleared before the finalizer runs, so wait for it explicitly.
        GC.WaitForPendingFinalizers();
    }

    private static unsafe HBITMAP CreateCallerDib(HDC hdc, out void* bits)
    {
        BITMAPINFO bitmapInfo = new()
        {
            bmiHeader = new()
            {
                biSize = (uint)sizeof(BITMAPINFOHEADER),
                biWidth = DibSize,
                biHeight = -DibSize,
                biPlanes = 1,
                biBitCount = 32,
                biCompression = (uint)BI_COMPRESSION.BI_RGB
            }
        };

        void* dibBits;
        HBITMAP hbitmap = PInvokeCore.CreateDIBSection(hdc, &bitmapInfo, DIB_USAGE.DIB_RGB_COLORS, &dibBits, HANDLE.Null, 0);
        Assert.False(hbitmap.IsNull);
        bits = dibBits;
        return hbitmap;
    }

    private static unsafe void AssertCallerDCUsable(HDC hdc, void* bits, int baselineSaveLevel, Color marker)
    {
        AssertDibPixels(hdc, bits, (DibSize - 1, Color.Red));
        Assert.Equal(baselineSaveLevel, GetSaveLevel(hdc));

        // GDI drawing through the caller's device context still lands in the caller's bitmap.
        FillWithGdi((nint)hdc, marker, new Rectangle(0, 0, DibSize / 2, DibSize));
        AssertDibPixels(hdc, bits, (0, marker), (DibSize - 1, Color.Red));
    }

    private static void AssertCallerSavedStateRestorable(HDC hdc, int callerSaveLevel)
    {
        // The state the caller saved before creating the Graphics is still on the stack and restorable.
        Assert.True(PInvokeCore.RestoreDC(hdc, callerSaveLevel));
        Assert.Equal(callerSaveLevel, GetSaveLevel(hdc));
    }

    private static int GetSaveLevel(HDC hdc)
    {
        int level = PInvokeCore.SaveDC(hdc);
        Assert.NotEqual(0, level);
        Assert.True(PInvokeCore.RestoreDC(hdc, -1));
        return level;
    }

    private static void AssertDisposedGraphicsThrows(Graphics graphics)
    {
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.Clear(Color.Black));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.VisibleClipBounds);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.GetHdc());
        AssertExtensions.Throws<ArgumentException>(null, graphics.ReleaseHdc);
    }

    private static void AssertImageGraphicsUsable(Bitmap bitmap, Color color)
    {
        Color previous = bitmap.GetPixel(5, 5);

        using Graphics graphics = Graphics.FromImage(bitmap);
        using SolidBrush brush = new(color);
        graphics.FillRectangle(brush, 0, 0, 2, 2);
        graphics.Flush(FlushIntention.Sync);
        Assert.Equal(color.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());
        Assert.Equal(previous, bitmap.GetPixel(5, 5));

        IntPtr hdc = graphics.GetHdc();
        Assert.NotEqual(IntPtr.Zero, hdc);
        graphics.ReleaseHdc(hdc);
    }

    private static void AssertRgb(Color expected, Color actual)
    {
        // GDI does not define alpha, so only the color channels of GDI output are compared.
        Assert.Equal(expected.ToArgb() & 0x00FF_FFFF, actual.ToArgb() & 0x00FF_FFFF);
    }
}
