// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Numerics;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace System.Drawing.Tests;

public partial class GraphicsTests
{
    public static bool IsWindows7OrWindowsArm64 => PlatformDetection.IsWindows7 || (PlatformDetection.IsWindows && PlatformDetection.IsArm64Process);

    [Fact]
    public void GetHdc_FromHdc_Roundtrips()
    {
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        IntPtr hdc = graphics.GetHdc();
        try
        {
            Assert.NotEqual(IntPtr.Zero, hdc);

            using Graphics graphicsCopy = Graphics.FromHdc(hdc);
            VerifyGraphics(graphicsCopy, graphicsCopy.VisibleClipBounds);
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void GetHdc_SameImage_ReturnsSame()
    {
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics1 = Graphics.FromImage(bitmap);
        using Graphics graphics2 = Graphics.FromImage(bitmap);
        try
        {
            Assert.Equal(graphics1.GetHdc(), graphics2.GetHdc());
        }
        finally
        {
            graphics1.ReleaseHdc();
            graphics2.ReleaseHdc();
        }
    }

    // While a device context is acquired, a second acquisition and GDI+ drawing are rejected, but the
    // first device context stays usable. Releasing it once publishes its GDI output and restores
    // normal GDI+ rendering and a single new acquisition.
    [Theory]
    [InlineData(PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format24bppRgb)]
    public void GetHdc_NotReleased_ThrowsInvalidOperationException(PixelFormat format)
    {
        using Bitmap bitmap = new(10, 10, format);
        using Graphics graphics = Graphics.FromImage(bitmap);
        IntPtr hdc = graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.GetHdc());
            Assert.Throws<InvalidOperationException>(() => graphics.Clear(Color.Black));
            FillWithGdi(hdc, Color.Red, new Rectangle(0, 0, 10, 10));
        }
        finally
        {
            graphics.ReleaseHdc();
        }

        AssertRenderingRestored(bitmap, graphics, Color.Red, Color.Green);

        hdc = graphics.GetHdc();
        Assert.NotEqual(IntPtr.Zero, hdc);
        graphics.ReleaseHdc(hdc);
        AssertExtensions.Throws<ArgumentException>(null, graphics.ReleaseHdc);
    }

    [Fact]
    public void GetHdc_Disposed_ThrowsObjectDisposedException()
    {
        using Bitmap bitmap = new(10, 10);
        Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.GetHdc());
    }

    [Fact]
    public void FromHdc_ValidHdc_ReturnsExpected()
    {
        using var hdc = GetDcScope.ScreenDC;
        using Graphics graphics = Graphics.FromHdc(hdc);
        Rectangle expected = Helpers.GetWindowDCRect(hdc);
        VerifyGraphics(graphics, expected);
    }

    [Fact]
    public void FromHdc_ValidHdcWithContext_ReturnsExpected()
    {
        using var hdc = GetDcScope.ScreenDC;
        using Graphics graphics = Graphics.FromHdc(hdc, IntPtr.Zero);
        Rectangle expected = Helpers.GetWindowDCRect(hdc);
        VerifyGraphics(graphics, expected);
    }

    [Fact]
    public void FromHdcInternal_GetDC_ReturnsExpected()
    {
        using var hdc = GetDcScope.ScreenDC;
        using Graphics graphics = Graphics.FromHdcInternal(hdc);
        Rectangle expected = Helpers.GetWindowDCRect(hdc);
        VerifyGraphics(graphics, expected);
    }

    [Fact]
    public void FromHdc_ZeroHdc_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException>("hdc", () => Graphics.FromHdc(IntPtr.Zero));
    }

    [Fact]
    public void FromHdcInternal_ZeroHdc_ThrowsExternalException()
    {
        Assert.Throws<ExternalException>(() => Graphics.FromHdcInternal(IntPtr.Zero));
    }

    [Fact]
    public void FromHdc_ZeroHdc_ThrowsExternalException()
    {
        Assert.Throws<ExternalException>(() => Graphics.FromHdc(IntPtr.Zero, 10));
    }

    [Fact]
    public void FromHdc_InvalidHdc_ThrowsExternalException()
    {
        Assert.Throws<ExternalException>(() => Graphics.FromHwnd(10));
        Assert.Throws<ExternalException>(() => Graphics.FromHwndInternal(10));
    }

    // Each release entry point balances exactly one acquisition: GDI output drawn through the device
    // context reaches the bitmap, GDI+ drawing works again, and a further release is rejected.
    // Distinct colors per cycle keep stale pixels from satisfying a later cycle.
    [Theory]
    [InlineData(PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format24bppRgb)]
    public void ReleaseHdc_ValidHdc_ResetsHdc(PixelFormat format)
    {
        using Bitmap bitmap = new(10, 10, format);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Rectangle bounds = new(0, 0, 10, 10);

        IntPtr hdc = graphics.GetHdc();
        FillWithGdi(hdc, Color.Red, bounds);
        graphics.ReleaseHdc();
        AssertRenderingRestored(bitmap, graphics, Color.Red, Color.Green);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ReleaseHdc(hdc));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ReleaseHdcInternal(hdc));

        hdc = graphics.GetHdc();
        FillWithGdi(hdc, Color.Blue, bounds);
        graphics.ReleaseHdc(hdc);
        AssertRenderingRestored(bitmap, graphics, Color.Blue, Color.Yellow);
        AssertExtensions.Throws<ArgumentException>(null, graphics.ReleaseHdc);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ReleaseHdcInternal(hdc));

        hdc = graphics.GetHdc();
        FillWithGdi(hdc, Color.Magenta, bounds);
        graphics.ReleaseHdcInternal(hdc);
        AssertRenderingRestored(bitmap, graphics, Color.Magenta, Color.Cyan);
        AssertExtensions.Throws<ArgumentException>(null, graphics.ReleaseHdc);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ReleaseHdcInternal(hdc));
    }

    // GDI+ does not validate the handle passed to ReleaseHdc: an unrelated value still ends the
    // outstanding acquisition, keeps the GDI output, and restores normal rendering.
    [Theory]
    [InlineData(PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format24bppRgb)]
    public void ReleaseHdc_NoSuchHdc_ResetsHdc(PixelFormat format)
    {
        using Bitmap bitmap = new(10, 10, format);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Rectangle bounds = new(0, 0, 10, 10);

        IntPtr hdc = graphics.GetHdc();
        FillWithGdi(hdc, Color.Red, bounds);
        graphics.ReleaseHdc(10);
        AssertRenderingRestored(bitmap, graphics, Color.Red, Color.Green);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ReleaseHdcInternal(10));

        hdc = graphics.GetHdc();
        FillWithGdi(hdc, Color.Blue, bounds);
        graphics.ReleaseHdcInternal(10);
        AssertRenderingRestored(bitmap, graphics, Color.Blue, Color.Yellow);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ReleaseHdc(10));
    }

    // Passing another Graphics' device context to ReleaseHdc ends only the caller's own acquisition:
    // the other Graphics stays acquired, and each bitmap keeps its own GDI output and renders again
    // once its own Graphics has been released.
    [Theory]
    [InlineData(PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format24bppRgb)]
    public void ReleaseHdc_OtherGraphicsHdc_Success(PixelFormat format)
    {
        using Bitmap bitmap1 = new(10, 10, format);
        using Bitmap bitmap2 = new(10, 10, format);
        using Graphics graphics1 = Graphics.FromImage(bitmap1);
        using Graphics graphics2 = Graphics.FromImage(bitmap2);
        Rectangle bounds = new(0, 0, 10, 10);
        IntPtr hdc1 = graphics1.GetHdc();
        IntPtr hdc2 = graphics2.GetHdc();
        Assert.NotEqual(hdc1, hdc2);
        FillWithGdi(hdc1, Color.Red, bounds);
        FillWithGdi(hdc2, Color.Blue, bounds);

        graphics1.ReleaseHdc(hdc2);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics1.ReleaseHdc(hdc1));
        Assert.Throws<InvalidOperationException>(() => graphics2.GetHdc());
        AssertRenderingRestored(bitmap1, graphics1, Color.Red, Color.Green);

        graphics2.ReleaseHdc(hdc1);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics2.ReleaseHdc(hdc2));
        AssertRenderingRestored(bitmap2, graphics2, Color.Blue, Color.Yellow);
    }

    // A memory device context created and owned by the caller stays valid after a Graphics created
    // over it has lent it out through GetHdc/ReleaseHdc and been disposed: the caller's bitmap is
    // still selected, it keeps the GDI+ output, and the caller can keep drawing into it with GDI.
    [Theory]
    [InlineData(nameof(Graphics.FromHdc))]
    [InlineData("FromHdcWithContext")]
    [InlineData(nameof(Graphics.FromHdcInternal))]
    public unsafe void FromHdc_CallerOwnedMemoryDC_RemainsUsableAfterRelease(string factory)
    {
        const int BitmapSize = 8;
        using CreateDcScope hdc = new(default);
        Assert.False(hdc.IsNull);

        BITMAPINFO bitmapInfo = new()
        {
            bmiHeader = new()
            {
                biSize = (uint)sizeof(BITMAPINFOHEADER),
                biWidth = BitmapSize,
                biHeight = -BitmapSize,
                biPlanes = 1,
                biBitCount = 32,
                biCompression = (uint)BI_COMPRESSION.BI_RGB
            }
        };

        void* bits;
        HBITMAP hbitmap = PInvokeCore.CreateDIBSection(hdc, &bitmapInfo, DIB_USAGE.DIB_RGB_COLORS, &bits, HANDLE.Null, 0);
        Assert.False(hbitmap.IsNull);
        try
        {
            using SelectObjectScope bitmapScope = new(hdc, hbitmap);

            using (Graphics graphics = factory switch
            {
                nameof(Graphics.FromHdc) => Graphics.FromHdc(hdc),
                "FromHdcWithContext" => Graphics.FromHdc(hdc, IntPtr.Zero),
                _ => Graphics.FromHdcInternal(hdc)
            })
            {
                graphics.Clear(Color.Red);
                IntPtr borrowed = graphics.GetHdc();
                Assert.Equal((nint)hdc.HDC, borrowed);
                graphics.ReleaseHdc(borrowed);
                AssertExtensions.Throws<ArgumentException>(null, graphics.ReleaseHdc);

                // Immediately after the release, the caller's bitmap is still selected and drawable.
                FillWithGdi(hdc, Color.Blue, new Rectangle(0, 0, BitmapSize / 2, BitmapSize));
                AssertDibPixels(hdc, bits, (0, Color.Blue), (BitmapSize - 1, Color.Red));
            }

            // Disposing the Graphics leaves the caller's DC, its selected bitmap and earlier output intact.
            FillWithGdi(hdc, Color.Yellow, new Rectangle(0, 0, 2, BitmapSize));
            AssertDibPixels(hdc, bits, (0, Color.Yellow), (3, Color.Blue), (BitmapSize - 1, Color.Red));
        }
        finally
        {
            PInvokeCore.DeleteObject(hbitmap);
        }
    }

    private static void FillWithGdi(IntPtr hdc, Color color, Rectangle bounds)
    {
        HDC dc = (HDC)hdc;
        using CreatePenScope pen = new(color);
        using SelectObjectScope penScope = new(dc, pen);
        using CreateBrushScope brush = new(color);
        using SelectObjectScope brushScope = new(dc, brush);
        Assert.True(PInvokeCore.Rectangle(dc, bounds.Left, bounds.Top, bounds.Right, bounds.Bottom));
    }

    private static void AssertRenderingRestored(Bitmap bitmap, Graphics graphics, Color gdiColor, Color gdiPlusColor)
    {
        // GDI does not define alpha, so only the color channels of GDI output are compared.
        Assert.Equal(gdiColor.ToArgb() & 0x00FF_FFFF, bitmap.GetPixel(5, 5).ToArgb() & 0x00FF_FFFF);

        using SolidBrush brush = new(gdiPlusColor);
        graphics.FillRectangle(brush, 0, 0, 2, 2);
        graphics.Flush(FlushIntention.Sync);
        Assert.Equal(gdiPlusColor.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());
        Assert.Equal(gdiColor.ToArgb() & 0x00FF_FFFF, bitmap.GetPixel(5, 5).ToArgb() & 0x00FF_FFFF);
    }

    private static unsafe void AssertDibPixels(HDC hdc, void* bits, params (int Index, Color Color)[] expected)
    {
        // GetObjectType does not return a BOOL, so it also flushes any batched GDI drawing
        // before the bitmap bits are read directly.
        Assert.Equal(OBJ_TYPE.OBJ_MEMDC, (OBJ_TYPE)PInvokeCore.GetObjectType(hdc));
        uint* pixels = (uint*)bits;
        foreach ((int index, Color color) in expected)
        {
            Assert.Equal((uint)color.ToArgb() & 0x00FF_FFFF, pixels[index] & 0x00FF_FFFF);
        }
    }

    [Fact]
    public void ReleaseHdc_NoHdc_ThrowsArgumentException()
    {
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        AssertExtensions.Throws<ArgumentException>(null, graphics.ReleaseHdc);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ReleaseHdc(IntPtr.Zero));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ReleaseHdcInternal(IntPtr.Zero));
    }

    [Fact]
    public void ReleaseHdc_Disposed_ThrowsObjectDisposedException()
    {
        using Bitmap bitmap = new(10, 10);
        Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, graphics.ReleaseHdc);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ReleaseHdc(IntPtr.Zero));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ReleaseHdcInternal(IntPtr.Zero));
    }

    public static IEnumerable<TheoryDataRow<nint>> Hwnd_TestData()
    {
        yield return new((nint)0);
        yield return new((nint)PInvokeCore.GetForegroundWindow());
    }

    [Theory]
    [MemberData(nameof(Hwnd_TestData))]
    public void FromHwnd_ValidHwnd_ReturnsExpected(nint hwnd)
    {
        using Graphics graphics = Graphics.FromHwnd(hwnd);
        Rectangle expected = Helpers.GetHWndRect((HWND)hwnd);
        VerifyGraphics(graphics, expected);
    }

    [Theory]
    [MemberData(nameof(Hwnd_TestData))]
    public void FromHwndInternal_ValidHwnd_ReturnsExpected(nint hwnd)
    {
        using Graphics graphics = Graphics.FromHwnd(hwnd);
        Rectangle expected = Helpers.GetHWndRect((HWND)hwnd);
        VerifyGraphics(graphics, expected);
    }

    [Fact]
    public void FromHwnd_InvalidHwnd_ThrowsExternalException()
    {
        Assert.Throws<ExternalException>(() => Graphics.FromHdc(10));
        Assert.Throws<ExternalException>(() => Graphics.FromHdcInternal(10));
    }

    [Theory]
    [InlineData(PixelFormat.Format16bppRgb555)]
    [InlineData(PixelFormat.Format16bppRgb565)]
    [InlineData(PixelFormat.Format24bppRgb)]
    [InlineData(PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format32bppPArgb)]
    [InlineData(PixelFormat.Format32bppRgb)]
    [InlineData(PixelFormat.Format48bppRgb)]
    [InlineData(PixelFormat.Format64bppArgb)]
    [InlineData(PixelFormat.Format64bppPArgb)]
    public void FromImage_Bitmap_Success(PixelFormat format)
    {
        using Bitmap image = new(10, 10, format);
        using Graphics graphics = Graphics.FromImage(image);
        VerifyGraphics(graphics, new Rectangle(Point.Empty, image.Size));
    }

    [Fact]
    public void FromImage_NullImage_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException>("image", () => Graphics.FromImage(null));
    }

    [Theory]
    [InlineData(PixelFormat.Format1bppIndexed)]
    [InlineData(PixelFormat.Format4bppIndexed)]
    [InlineData(PixelFormat.Format8bppIndexed)]
    public void FromImage_IndexedImage_ThrowsException(PixelFormat format)
    {
        using Bitmap image = new(10, 10, format);
        Exception exception = AssertExtensions.Throws<ArgumentException, Exception>(() => Graphics.FromImage(image));
        if (exception is ArgumentException argumentException)
            Assert.Equal("image", argumentException.ParamName);
    }

    [Fact]
    public void FromImage_DisposedImage_ThrowsArgumentException()
    {
        Bitmap image = new(10, 10);
        image.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => Graphics.FromImage(image));
    }

    [Fact]
    public void FromImage_Metafile_ThrowsExternalException()
    {
        using Metafile image = new(Helpers.GetTestBitmapPath("telescope_01.wmf"));
        Assert.Throws<ExternalException>(() => Graphics.FromImage(image));
    }

    [Theory]
    [InlineData(PixelFormat.Format16bppArgb1555)]
    [InlineData(PixelFormat.Format16bppGrayScale)]
    public void FromImage_Invalid16BitFormat_ThrowsExternalException(PixelFormat format)
    {
        using Bitmap image = new(10, 10, format);
        Assert.Throws<ExternalException>(() => Graphics.FromImage(image));
    }

    [Fact]
    public void CompositingMode_DeclaredNames_AreNotFlags()
    {
        // The enum has exactly two names and does not declare flags or aliases.
        Assert.Equal(["SourceOver", "SourceCopy"], Enum.GetNames<CompositingMode>());
        Assert.False(typeof(CompositingMode).IsDefined(typeof(FlagsAttribute), inherit: false));
    }

    public static IEnumerable<TheoryDataRow<CompositingMode, int, Color>> CompositingMode_TestData()
    {
        yield return new(CompositingMode.SourceCopy, 1, Color.FromArgb(160, 255, 255, 255));
        yield return new(CompositingMode.SourceOver, 0, Color.FromArgb(220, 185, 185, 185));
    }

    [Theory]
    [MemberData(nameof(CompositingMode_TestData))]
    public void CompositingMode_Set_GetReturnsExpected(CompositingMode mode, int numericValue, Color expectedOverlap)
    {
        // Each declared numeric value round-trips through Graphics and controls overlapping pixels.
        Assert.Equal(numericValue, (int)mode);
        Color transparentBlack = Color.FromArgb(160, 0, 0, 0);
        Color transparentWhite = Color.FromArgb(160, 255, 255, 255);

        using SolidBrush transparentBlackBrush = new(transparentBlack);
        using SolidBrush transparentWhiteBrush = new(transparentWhite);
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);
        using Bitmap targetImage = new(3, 3);
        using Graphics targetGraphics = Graphics.FromImage(targetImage);
        CompositingMode previousMode = mode == CompositingMode.SourceOver
            ? CompositingMode.SourceCopy
            : CompositingMode.SourceOver;
        graphics.CompositingMode = previousMode;
        Assert.Equal(previousMode, graphics.CompositingMode);

        graphics.CompositingMode = (CompositingMode)numericValue;
        Assert.Equal(mode, graphics.CompositingMode);

        graphics.FillRectangle(transparentBlackBrush, new Rectangle(0, 0, 2, 2));
        graphics.FillRectangle(transparentWhiteBrush, new Rectangle(1, 1, 2, 2));

        targetGraphics.DrawImage(image, Point.Empty);
        Helpers.VerifyBitmap(targetImage,
        [
                [transparentBlack,   transparentBlack, Helpers.EmptyColor],
                [transparentBlack,   expectedOverlap,  transparentWhite],
                [Helpers.EmptyColor, transparentWhite, transparentWhite]
        ]);
    }

    [Theory]
    [InlineData(CompositingMode.SourceOver - 1)]
    [InlineData(CompositingMode.SourceCopy + 1)]
    [InlineData((CompositingMode)int.MinValue)]
    [InlineData((CompositingMode)int.MaxValue)]
    public void CompositingMode_SetInvalid_ThrowsInvalidEnumArgumentException(CompositingMode compositingMode)
    {
        // Rejected values at and beyond both boundaries leave the previous mode unchanged.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.CompositingMode = CompositingMode.SourceCopy;
        AssertExtensions.Throws<InvalidEnumArgumentException>("value", () => graphics.CompositingMode = compositingMode);
        Assert.Equal(CompositingMode.SourceCopy, graphics.CompositingMode);
    }

    [Fact]
    public void CompositingMode_GetSetWhenBusy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.CompositingMode);
            Assert.Throws<InvalidOperationException>(() => graphics.CompositingMode = CompositingMode.SourceCopy);
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void CompositingMode_GetSetWhenDisposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.CompositingMode);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.CompositingMode = CompositingMode.SourceCopy);
    }

    public static IEnumerable<TheoryDataRow<CompositingMode, Color, Color, Color>> CompositingMode_FillPixel_TestData()
    {
        Color red = Color.FromArgb(Color.Red.ToArgb());
        Color blue = Color.FromArgb(Color.Blue.ToArgb());
        Color translucentRed = Color.FromArgb(128, 255, 0, 0);
        Color translucentBlue = Color.FromArgb(128, 0, 0, 255);

        // An opaque source replaces the destination in both modes.
        yield return new(CompositingMode.SourceOver, red, blue, blue);
        yield return new(CompositingMode.SourceCopy, red, blue, blue);
        yield return new(CompositingMode.SourceOver, translucentRed, blue, blue);

        // A translucent source is copied unchanged, or drawn over a transparent destination without changes.
        yield return new(CompositingMode.SourceCopy, red, translucentBlue, translucentBlue);
        yield return new(CompositingMode.SourceOver, Helpers.EmptyColor, translucentBlue, translucentBlue);

        // A fully transparent source erases the destination when copied and has no effect when drawn over it.
        yield return new(CompositingMode.SourceCopy, red, Helpers.EmptyColor, Helpers.EmptyColor);
        yield return new(CompositingMode.SourceOver, red, Helpers.EmptyColor, red);
    }

    [Theory]
    [MemberData(nameof(CompositingMode_FillPixel_TestData))]
    public void CompositingMode_FillPixel_ProducesExpectedColor(CompositingMode mode, Color destination, Color source, Color expected)
    {
        // Filling the center pixel of a uniform surface shows how each compositing mode combines opaque,
        // translucent and transparent sources with the destination, while the surrounding pixels stay unchanged.
        using Bitmap image = CreateSolidColorBitmap(3, 3, destination);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush brush = new(source);
        graphics.CompositingMode = mode;

        graphics.FillRectangle(brush, new Rectangle(1, 1, 1, 1));

        Helpers.VerifyBitmap(image,
        [
                [destination, destination, destination],
                [destination, expected,    destination],
                [destination, destination, destination]
        ]);
    }

    [Fact]
    public void CompositingMode_SourceOverTranslucentOnOpaque_BlendsColors()
    {
        // Drawing a half-transparent blue over opaque red keeps the pixel opaque and mixes both colors,
        // whereas copying the same source keeps its own alpha and color.
        using Bitmap overImage = CreateSolidColorBitmap(1, 1, Color.Red);
        using Bitmap copyImage = CreateSolidColorBitmap(1, 1, Color.Red);
        using SolidBrush brush = new(Color.FromArgb(128, 0, 0, 255));

        using (Graphics graphics = Graphics.FromImage(overImage))
        {
            graphics.CompositingMode = CompositingMode.SourceOver;
            graphics.FillRectangle(brush, new Rectangle(0, 0, 1, 1));
        }

        using (Graphics graphics = Graphics.FromImage(copyImage))
        {
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.FillRectangle(brush, new Rectangle(0, 0, 1, 1));
        }

        // Linear source-over blending gives (255, 127, 0, 128); allow for rounding in the blend.
        Color blended = overImage.GetPixel(0, 0);
        Assert.Equal(255, blended.A);
        Assert.InRange(blended.R, 125, 129);
        Assert.Equal(0, blended.G);
        Assert.InRange(blended.B, 126, 130);

        Assert.Equal(Color.FromArgb(128, 0, 0, 255), copyImage.GetPixel(0, 0));
    }

    public static IEnumerable<TheoryDataRow<CompositingMode, Color>> CompositingMode_FillWithClip_TestData()
    {
        yield return new(CompositingMode.SourceOver, Color.FromArgb(Color.Blue.ToArgb()));
        yield return new(CompositingMode.SourceCopy, Color.FromArgb(Color.Blue.ToArgb()));
        yield return new(CompositingMode.SourceCopy, Helpers.EmptyColor);
    }

    [Theory]
    [MemberData(nameof(CompositingMode_FillWithClip_TestData))]
    public void CompositingMode_FillWithClip_ChangesOnlyPixelsInsideClip(CompositingMode mode, Color source)
    {
        // A fill covering the whole surface only affects pixels inside the clip rectangle, whether an opaque
        // source is drawn or copied, or a transparent source is copied to erase them.
        Color red = Color.FromArgb(Color.Red.ToArgb());

        using Bitmap image = CreateSolidColorBitmap(4, 4, red);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush brush = new(source);
        graphics.CompositingMode = mode;
        graphics.SetClip(new Rectangle(1, 1, 2, 2));

        graphics.FillRectangle(brush, new Rectangle(0, 0, 4, 4));

        Helpers.VerifyBitmap(image,
        [
                [red, red,    red,    red],
                [red, source, source, red],
                [red, source, source, red],
                [red, red,    red,    red]
        ]);
    }

    private static Bitmap CreateSolidColorBitmap(int width, int height, Color color)
    {
        Bitmap bitmap = new(width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bitmap.SetPixel(x, y, color);
            }
        }

        return bitmap;
    }

    [Theory]
    [InlineData(CompositingQuality.Invalid, -1)]
    [InlineData(CompositingQuality.Default, 0)]
    [InlineData(CompositingQuality.HighSpeed, 1)]
    [InlineData(CompositingQuality.HighQuality, 2)]
    [InlineData(CompositingQuality.GammaCorrected, 3)]
    [InlineData(CompositingQuality.AssumeLinear, 4)]
    public void CompositingQuality_Values_HaveExpectedNumbers(CompositingQuality quality, int expected)
    {
        // Each declared quality has a stable numeric value.
        Assert.Equal(expected, (int)quality);
    }

    [Fact]
    public void CompositingQuality_Declaration_HasExpectedNamesAndAliases()
    {
        // The quality modes are individual choices, not a flags enum, and the shared modes align.
        Assert.False(Attribute.IsDefined(typeof(CompositingQuality), typeof(FlagsAttribute)));
        Assert.Equal(
            ["AssumeLinear", "Default", "GammaCorrected", "HighQuality", "HighSpeed", "Invalid"],
            Enum.GetNames<CompositingQuality>().OrderBy(name => name, StringComparer.Ordinal));
        Assert.Equal((int)QualityMode.Invalid, (int)CompositingQuality.Invalid);
        Assert.Equal((int)QualityMode.Default, (int)CompositingQuality.Default);
        Assert.Equal((int)QualityMode.Low, (int)CompositingQuality.HighSpeed);
        Assert.Equal((int)QualityMode.High, (int)CompositingQuality.HighQuality);
    }

    [Theory]
    [InlineData(CompositingQuality.Invalid)]
    [InlineData(CompositingQuality.Default)]
    [InlineData(CompositingQuality.HighSpeed)]
    [InlineData(CompositingQuality.HighQuality)]
    [InlineData(CompositingQuality.GammaCorrected)]
    [InlineData(CompositingQuality.AssumeLinear)]
    public void CompositingQuality_SaveRestore_RestoresEachValue(CompositingQuality quality)
    {
        // Saving a quality and changing it restores the original value, including Invalid.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        CompositingQuality replacement = quality == CompositingQuality.HighQuality
            ? CompositingQuality.HighSpeed
            : CompositingQuality.HighQuality;
        graphics.CompositingQuality = replacement;
        Assert.Equal(replacement, graphics.CompositingQuality);
        graphics.CompositingQuality = quality;
        Assert.Equal(quality, graphics.CompositingQuality);
        GraphicsState state = graphics.Save();
        graphics.CompositingQuality = replacement;
        Assert.Equal(replacement, graphics.CompositingQuality);

        graphics.Restore(state);
        Assert.Equal(quality, graphics.CompositingQuality);
    }

    public static IEnumerable<TheoryDataRow<CompositingQuality, Color[][]>> CompositingQuality_TestData()
    {
        Color transparentBlack = Color.FromArgb(160, 0, 0, 0);
        Color transparentWhite = Color.FromArgb(160, 255, 255, 255);
        var basicExpectedColors = new Color[][]
        {
            [transparentBlack,   transparentBlack,                   Helpers.EmptyColor],
            [transparentBlack,   Color.FromArgb(220, 185, 185, 185), transparentWhite],
            [Helpers.EmptyColor, transparentWhite,                   transparentWhite]
        };

        yield return new(CompositingQuality.AssumeLinear, basicExpectedColors);
        yield return new(CompositingQuality.Default, basicExpectedColors);
        yield return new(CompositingQuality.HighSpeed, basicExpectedColors);
        yield return new(CompositingQuality.Invalid, basicExpectedColors);

        var gammaCorrectedColors = new Color[][]
        {
            [Color.FromArgb(159, 0, 0, 0), Color.FromArgb(159, 0, 0, 0),       Color.FromArgb(0, 0, 0, 0)],
            [Color.FromArgb(159, 0, 0, 0), Color.FromArgb(219, 222, 222, 222), Color.FromArgb(159, 255, 255, 255)],
            [Color.FromArgb(0, 0, 0, 0),   Color.FromArgb(159, 255, 255, 255), Color.FromArgb(159, 255, 255, 255)]
        };
        yield return new(CompositingQuality.GammaCorrected, gammaCorrectedColors);
        yield return new(CompositingQuality.HighQuality, gammaCorrectedColors);
    }

    [Theory]
    [MemberData(nameof(CompositingQuality_TestData))]
    public void CompositingQuality_Set_GetReturnsExpected(CompositingQuality quality, Color[][] expectedIntersectionColor)
    {
        Color transparentBlack = Color.FromArgb(160, 0, 0, 0);
        Color transparentWhite = Color.FromArgb(160, 255, 255, 255);

        using SolidBrush transparentBlackBrush = new(transparentBlack);
        using SolidBrush transparentWhiteBrush = new(transparentWhite);
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.CompositingQuality = quality;
        Assert.Equal(quality, graphics.CompositingQuality);

        graphics.FillRectangle(transparentBlackBrush, new Rectangle(0, 0, 2, 2));
        graphics.FillRectangle(transparentWhiteBrush, new Rectangle(1, 1, 2, 2));

        Helpers.VerifyBitmap(image, expectedIntersectionColor);
    }

    [Theory]
    [InlineData(CompositingQuality.Invalid - 1)]
    [InlineData(CompositingQuality.AssumeLinear + 1)]
    public void CompositingQuality_SetInvalid_ThrowsInvalidEnumArgumentException(CompositingQuality compositingQuality)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<InvalidEnumArgumentException>("value", () => graphics.CompositingQuality = compositingQuality);
    }

    [Fact]
    public void CompositingQuality_GetSetWhenBusy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.CompositingQuality);
            Assert.Throws<InvalidOperationException>(() => graphics.CompositingQuality = CompositingQuality.AssumeLinear);
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void CompositingQuality_GetSetWhenDisposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.CompositingQuality);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.CompositingQuality = CompositingQuality.AssumeLinear);
    }

    [Theory]
    [InlineData(CompositingQuality.Default)]
    [InlineData(CompositingQuality.HighSpeed)]
    [InlineData(CompositingQuality.HighQuality)]
    [InlineData(CompositingQuality.GammaCorrected)]
    [InlineData(CompositingQuality.AssumeLinear)]
    public void CompositingQuality_SourceOverOnOpaque_OpaqueSourceReplacesAndTranslucentSourceBlends(CompositingQuality quality)
    {
        // Whatever the quality, an opaque source fully replaces an opaque pixel, and a half-transparent
        // source produces an opaque mix that lies strictly between the source and destination colors.
        using Bitmap image = CreateSolidColorBitmap(2, 1, Color.Red);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush opaqueBrush = new(Color.Blue);
        using SolidBrush translucentBrush = new(Color.FromArgb(128, 0, 0, 255));
        graphics.CompositingQuality = quality;

        graphics.FillRectangle(opaqueBrush, new Rectangle(0, 0, 1, 1));
        graphics.FillRectangle(translucentBrush, new Rectangle(1, 0, 1, 1));

        Assert.Equal(Color.FromArgb(Color.Blue.ToArgb()), image.GetPixel(0, 0));

        Color blended = image.GetPixel(1, 0);
        Assert.Equal(255, blended.A);
        Assert.InRange(blended.R, 1, 254);
        Assert.Equal(0, blended.G);
        Assert.InRange(blended.B, 1, 254);
    }

    [Fact]
    public void CompositingQuality_SourceOverTranslucentOnOpaque_GammaCorrectionChangesBlend()
    {
        // Blending the same half-transparent blue over opaque red gives the same result for every
        // non-gamma-corrected quality, the same result for both gamma-corrected qualities, and a brighter
        // mix when gamma correction is applied.
        static Color Blend(CompositingQuality quality)
        {
            using Bitmap image = CreateSolidColorBitmap(1, 1, Color.Red);
            using Graphics graphics = Graphics.FromImage(image);
            using SolidBrush brush = new(Color.FromArgb(128, 0, 0, 255));
            graphics.CompositingQuality = quality;
            graphics.FillRectangle(brush, new Rectangle(0, 0, 1, 1));
            return image.GetPixel(0, 0);
        }

        Color linear = Blend(CompositingQuality.Default);
        Assert.Equal(linear, Blend(CompositingQuality.HighSpeed));
        Assert.Equal(linear, Blend(CompositingQuality.AssumeLinear));

        Color gammaCorrected = Blend(CompositingQuality.GammaCorrected);
        Assert.Equal(gammaCorrected, Blend(CompositingQuality.HighQuality));

        // Blending in gamma-corrected space brightens the mid-tone mix of both channels.
        Assert.Equal(255, gammaCorrected.A);
        Assert.Equal(0, gammaCorrected.G);
        Assert.True(gammaCorrected.R > linear.R, $"Expected gamma-corrected red {gammaCorrected.R} > linear red {linear.R}.");
        Assert.True(gammaCorrected.B > linear.B, $"Expected gamma-corrected blue {gammaCorrected.B} > linear blue {linear.B}.");
    }

    // Disposing an image Graphics, including with saved states and containers still open, leaves the
    // bitmap it borrowed intact with what was drawn, and later calls on the disposed Graphics fail with
    // ArgumentException instead of touching freed native state. Disposing again is a no-op.
    [Fact]
    public void Dispose_MultipleTimesWithoutHdc_Success()
    {
        using Bitmap bitmap = new(10, 10, PixelFormat.Format32bppArgb);
        Graphics graphics = Graphics.FromImage(bitmap);
        try
        {
            graphics.Clear(Color.Red);
            GraphicsState state = graphics.Save();
            GraphicsContainer container = graphics.BeginContainer();

            graphics.Dispose();

            // The backing image is not disposed and keeps the output drawn before disposal.
            Assert.Equal(10, bitmap.Height);
            Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(5, 5).ToArgb());
            AssertDisposedGraphicsThrows(graphics);
            AssertExtensions.Throws<ArgumentException>(null, () => graphics.Restore(state));
            AssertExtensions.Throws<ArgumentException>(null, () => graphics.EndContainer(container));

            graphics.Dispose();
            AssertDisposedGraphicsThrows(graphics);
            Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(5, 5).ToArgb());
            AssertImageGraphicsUsable(bitmap, Color.Green);
        }
        finally
        {
            graphics.Dispose();
        }
    }

    // Disposing an image Graphics while its device context is still acquired releases that device
    // context implicitly: the GDI output reaches the bitmap, the bitmap can be drawn on again, and the
    // disposed Graphics has no device context left to release. Disposing again is a no-op.
    [Fact]
    public void Dispose_MultipleTimesWithHdc_Success()
    {
        using Bitmap bitmap = new(10, 10, PixelFormat.Format32bppArgb);
        Graphics graphics = Graphics.FromImage(bitmap);
        try
        {
            IntPtr hdc = graphics.GetHdc();
            FillWithGdi(hdc, Color.Red, new Rectangle(0, 0, 10, 10));

            graphics.Dispose();

            // The backing image is not disposed and received the GDI output.
            Assert.Equal(10, bitmap.Height);
            AssertRgb(Color.Red, bitmap.GetPixel(5, 5));
            AssertDisposedGraphicsThrows(graphics);
            AssertExtensions.Throws<ArgumentException>(null, () => graphics.ReleaseHdc(hdc));

            graphics.Dispose();
            AssertDisposedGraphicsThrows(graphics);
            AssertRgb(Color.Red, bitmap.GetPixel(5, 5));
            AssertImageGraphicsUsable(bitmap, Color.Green);
        }
        finally
        {
            graphics.Dispose();
        }
    }

    [Fact]
    public void DpiX_GetWhenBusy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.DpiX);
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void DpiX_GetWhenDisposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DpiX);
    }

    [Fact]
    public void DpiY_GetWhenBusy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.DpiX);
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void DpiY_GetWhenDisposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DpiX);
    }

    [Theory]
    [InlineData(FlushIntention.Flush)]
    [InlineData(FlushIntention.Sync)]
    [InlineData(FlushIntention.Flush - 1)] // Not in the range of valid values of FlushIntention.
    [InlineData(FlushIntention.Sync + 1)] // Not in the range of valid values of FlushIntention.
    [InlineData((FlushIntention)int.MinValue)]
    [InlineData((FlushIntention)int.MaxValue)]
    public void Flush_MultipleTimes_Success(FlushIntention intention)
    {
        // Flushing repeatedly, including with out-of-range values that the native API accepts, must not
        // disturb drawing already done or prevent further drawing on the same Graphics. The final Sync
        // only makes the bitmap contents observable; it does not prove any asynchronous ordering.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.FillRectangle(Brushes.Red, 0, 0, 5, 10);
        if (intention == FlushIntention.Flush)
        {
            graphics.Flush();
            graphics.Flush();
        }

        graphics.Flush(intention);
        graphics.FillRectangle(Brushes.Blue, 5, 0, 5, 10);
        graphics.Flush(intention);
        graphics.Flush(FlushIntention.Sync);

        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(0, 0).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(4, 9).ToArgb());
        Assert.Equal(Color.Blue.ToArgb(), image.GetPixel(5, 0).ToArgb());
        Assert.Equal(Color.Blue.ToArgb(), image.GetPixel(9, 9).ToArgb());
    }

    [Theory]
    [InlineData(FlushIntention.Flush)]
    [InlineData(FlushIntention.Sync)]
    [InlineData(FlushIntention.Flush - 1)]
    [InlineData(FlushIntention.Sync + 1)]
    public void Flush_Busy_ThrowsInvalidOperationException(FlushIntention intention)
    {
        // While the device context is lent out, every intention (defined or not) is rejected as busy,
        // and the Graphics flushes normally again once the device context is released.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(graphics.Flush);
            Assert.Throws<InvalidOperationException>(() => graphics.Flush(intention));
        }
        finally
        {
            graphics.ReleaseHdc();
        }

        graphics.Flush(intention);
        graphics.Flush(FlushIntention.Sync);
    }

    [Theory]
    [InlineData(FlushIntention.Flush)]
    [InlineData(FlushIntention.Sync)]
    [InlineData(FlushIntention.Flush - 1)]
    [InlineData(FlushIntention.Sync + 1)]
    public void Flush_Disposed_ThrowsArgumentException(FlushIntention intention)
    {
        // A disposed Graphics rejects every intention, defined or not, as an invalid argument.
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, graphics.Flush);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.Flush(intention));
    }

    [Theory]
    [InlineData(FlushIntention.Flush)]
    [InlineData(FlushIntention.Sync)]
    [InlineData(FlushIntention.Flush - 1)]
    [InlineData(FlushIntention.Sync + 1)]
    public void Flush_RecordingMetafile_RecordsNoFlushRecord(FlushIntention intention)
    {
        // Flushing a Graphics that records into a metafile succeeds for every intention, defined or not,
        // but is not itself recorded: only the drawing done around it ends up in the metafile.
        using Bitmap reference = new(1, 1);
        using Graphics referenceGraphics = Graphics.FromImage(reference);
        IntPtr hdc = referenceGraphics.GetHdc();
        using MemoryStream stream = new();
        try
        {
            using Metafile recording = new(stream, hdc, new Rectangle(0, 0, 16, 16), MetafileFrameUnit.Pixel, EmfType.EmfPlusOnly);
            using Graphics recorder = Graphics.FromImage(recording);
            recorder.Flush(intention);
            recorder.FillRectangle(Brushes.Red, 0, 0, 8, 8);
            recorder.Flush(intention);
            recorder.Flush();
        }
        finally
        {
            referenceGraphics.ReleaseHdc(hdc);
        }

        stream.Position = 0;
        using Metafile metafile = new(stream);
        using Bitmap target = new(16, 16);
        List<EmfPlusRecordType> records = [];
        using (Graphics graphics = Graphics.FromImage(target))
        {
            Graphics.EnumerateMetafileProc callback = (type, flags, size, data, _) =>
            {
                records.Add(type);
                return true;
            };
            graphics.EnumerateMetafile(metafile, Point.Empty, callback);
            GC.KeepAlive(callback);
        }

        Assert.Equal(
            [
                EmfPlusRecordType.EmfHeader,
                EmfPlusRecordType.Header,
                EmfPlusRecordType.FillRects,
                EmfPlusRecordType.EndOfFile,
                EmfPlusRecordType.EmfEof
            ],
            records);
    }

    [Theory]
    [InlineData(InterpolationMode.Bicubic, InterpolationMode.Bicubic)]
    [InlineData(InterpolationMode.Bilinear, InterpolationMode.Bilinear)]
    [InlineData(InterpolationMode.Default, InterpolationMode.Bilinear)]
    [InlineData(InterpolationMode.High, InterpolationMode.HighQualityBicubic)]
    [InlineData(InterpolationMode.HighQualityBicubic, InterpolationMode.HighQualityBicubic)]
    [InlineData(InterpolationMode.HighQualityBilinear, InterpolationMode.HighQualityBilinear)]
    [InlineData(InterpolationMode.Low, InterpolationMode.Bilinear)]
    [InlineData(InterpolationMode.NearestNeighbor, InterpolationMode.NearestNeighbor)]
    public void InterpolationMode_SetValid_GetReturnsExpected(InterpolationMode interpolationMode, InterpolationMode expectedInterpolationMode)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.InterpolationMode = interpolationMode;
        Assert.Equal(expectedInterpolationMode, graphics.InterpolationMode);
    }

    [Theory]
    [InlineData(InterpolationMode.Invalid - 1)]
    [InlineData(InterpolationMode.HighQualityBicubic + 1)]
    public void InterpolationMode_SetInvalid_ThrowsInvalidEnumArgumentException(InterpolationMode interpolationMode)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<InvalidEnumArgumentException>("value", () => graphics.InterpolationMode = interpolationMode);
    }

    [Fact]
    public void InterpolationMode_SetToInvalid_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.InterpolationMode = InterpolationMode.Invalid);
    }

    [Fact]
    public void InterpolationMode_GetSetWhenBusy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.InterpolationMode);
            Assert.Throws<InvalidOperationException>(() => graphics.InterpolationMode = InterpolationMode.HighQualityBilinear);
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void InterpolationMode_GetSetWhenDisposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.InterpolationMode);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.InterpolationMode = InterpolationMode.HighQualityBilinear);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1000000032)]
    [InlineData(float.NaN)]
    public void PageScale_SetValid_GetReturnsExpected(float pageScale)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.PageScale = pageScale;
        Assert.Equal(pageScale, graphics.PageScale);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1000000033)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(float.PositiveInfinity)]
    public void PageScale_SetInvalid_ThrowsArgumentException(float pageScale)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.PageScale = pageScale);
    }

    [Fact]
    public void PageScale_GetSetWhenBusy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.PageScale);
            Assert.Throws<InvalidOperationException>(() => graphics.PageScale = 10);
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void PageScale_GetSetWhenDisposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.PageScale);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.PageScale = 10);
    }

    // Each named unit retains its public numeric value.
    [Theory]
    [InlineData(GraphicsUnit.World, 0)]
    [InlineData(GraphicsUnit.Display, 1)]
    [InlineData(GraphicsUnit.Pixel, 2)]
    [InlineData(GraphicsUnit.Point, 3)]
    [InlineData(GraphicsUnit.Inch, 4)]
    [InlineData(GraphicsUnit.Document, 5)]
    [InlineData(GraphicsUnit.Millimeter, 6)]
    public void GraphicsUnit_NamedValues_HaveExpectedNumericValues(GraphicsUnit unit, int expected)
    {
        Assert.Equal(expected, (int)unit);
    }

    [Theory]
    [InlineData(GraphicsUnit.Display)]
    [InlineData(GraphicsUnit.Document)]
    [InlineData(GraphicsUnit.Inch)]
    [InlineData(GraphicsUnit.Millimeter)]
    [InlineData(GraphicsUnit.Pixel)]
    [InlineData(GraphicsUnit.Point)]
    public void PageUnit_SetValid_GetReturnsExpected(GraphicsUnit pageUnit)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.PageUnit = pageUnit;
        Assert.Equal(pageUnit, graphics.PageUnit);
    }

    // Reject undefined units without changing the previously selected unit.
    [Theory]
    [InlineData((GraphicsUnit)int.MinValue)]
    [InlineData(GraphicsUnit.World - 1)]
    [InlineData(GraphicsUnit.Millimeter + 1)]
    [InlineData((GraphicsUnit)int.MaxValue)]
    public void PageUnit_SetInvalid_ThrowsInvalidEnumArgumentException(GraphicsUnit pageUnit)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.PageUnit = GraphicsUnit.Pixel;

        AssertExtensions.Throws<InvalidEnumArgumentException>("value", () => graphics.PageUnit = pageUnit);
        Assert.Equal(GraphicsUnit.Pixel, graphics.PageUnit);
    }

    // World is a defined unit, but PageUnit rejects it without changing the previous unit.
    [Fact]
    public void PageUnit_SetWorld_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.PageUnit = GraphicsUnit.Pixel;

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.PageUnit = GraphicsUnit.World);
        Assert.Equal(GraphicsUnit.Pixel, graphics.PageUnit);
    }

    [Fact]
    public void PageUnit_GetSetWhenBusy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.PageUnit);
            Assert.Throws<InvalidOperationException>(() => graphics.PageUnit = GraphicsUnit.Document);
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void PageUnit_GetSetWhenDisposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.PageUnit);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.PageUnit = GraphicsUnit.Document);
    }

    [Theory]
    [InlineData(PixelOffsetMode.Default)]
    [InlineData(PixelOffsetMode.Half)]
    [InlineData(PixelOffsetMode.HighQuality)]
    [InlineData(PixelOffsetMode.HighSpeed)]
    [InlineData(PixelOffsetMode.None)]
    public void PixelOffsetMode_SetValid_GetReturnsExpected(PixelOffsetMode pixelOffsetMode)
    {
        // A new Graphics starts in Default, and every declared mode other than the Invalid sentinel is
        // accepted by GDI+ and read back unchanged, including when set twice.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Assert.Equal(PixelOffsetMode.Default, graphics.PixelOffsetMode);

        graphics.PixelOffsetMode = pixelOffsetMode;
        Assert.Equal(pixelOffsetMode, graphics.PixelOffsetMode);

        graphics.PixelOffsetMode = pixelOffsetMode;
        Assert.Equal(pixelOffsetMode, graphics.PixelOffsetMode);
    }

    [Theory]
    [InlineData(PixelOffsetMode.Invalid - 1)]
    [InlineData(PixelOffsetMode.Half + 1)]
    [InlineData((PixelOffsetMode)int.MinValue)]
    [InlineData((PixelOffsetMode)int.MaxValue)]
    public void PixelOffsetMode_SetInvalid_ThrowsInvalidEnumArgumentException(PixelOffsetMode pixelOffsetMode)
    {
        // Values outside the declared range are rejected before reaching GDI+, and the previously set
        // mode is kept.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.PixelOffsetMode = PixelOffsetMode.Half;

        AssertExtensions.Throws<InvalidEnumArgumentException>("value", () => graphics.PixelOffsetMode = pixelOffsetMode);
        Assert.Equal(PixelOffsetMode.Half, graphics.PixelOffsetMode);
    }

    [Fact]
    public void PixelOffsetMode_SetToInvalid_ThrowsArgumentException()
    {
        // The Invalid sentinel passes the managed range check but GDI+ rejects it, leaving the previously
        // set mode in place and the Graphics usable.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.PixelOffsetMode = PixelOffsetMode.Invalid);
        Assert.Equal(PixelOffsetMode.HighQuality, graphics.PixelOffsetMode);

        graphics.PixelOffsetMode = PixelOffsetMode.None;
        Assert.Equal(PixelOffsetMode.None, graphics.PixelOffsetMode);
    }

    [Theory]
    [InlineData(PixelOffsetMode.Invalid)]
    [InlineData(PixelOffsetMode.Default)]
    [InlineData(PixelOffsetMode.HighSpeed)]
    [InlineData(PixelOffsetMode.HighQuality)]
    [InlineData(PixelOffsetMode.None)]
    [InlineData(PixelOffsetMode.Half)]
    public void PixelOffsetMode_GetSetWhenBusy_ThrowsInvalidOperationException(PixelOffsetMode pixelOffsetMode)
    {
        // While the device context is lent out, reading the mode and setting any declared value, including
        // the Invalid sentinel, is rejected as busy. The mode is unchanged once the device context is released.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.PixelOffsetMode);
            Assert.Throws<InvalidOperationException>(() => graphics.PixelOffsetMode = pixelOffsetMode);
        }
        finally
        {
            graphics.ReleaseHdc();
        }

        Assert.Equal(PixelOffsetMode.Default, graphics.PixelOffsetMode);
    }

    [Theory]
    [InlineData(PixelOffsetMode.Invalid)]
    [InlineData(PixelOffsetMode.Default)]
    [InlineData(PixelOffsetMode.HighSpeed)]
    [InlineData(PixelOffsetMode.HighQuality)]
    [InlineData(PixelOffsetMode.None)]
    [InlineData(PixelOffsetMode.Half)]
    public void PixelOffsetMode_GetSetWhenDisposed_ThrowsArgumentException(PixelOffsetMode pixelOffsetMode)
    {
        // A disposed Graphics rejects reading the mode and setting any declared value as an invalid argument.
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.PixelOffsetMode);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.PixelOffsetMode = pixelOffsetMode);
    }

    [Theory]
    [InlineData(PixelOffsetMode.Invalid - 1)]
    [InlineData(PixelOffsetMode.Half + 1)]
    public void PixelOffsetMode_SetUndefinedWhenBusyOrDisposed_ThrowsInvalidEnumArgumentException(PixelOffsetMode pixelOffsetMode)
    {
        // The managed range check runs before GDI+ is called, so undefined values are reported as invalid
        // enum arguments even when the Graphics is busy or disposed.
        using Bitmap image = new(10, 10);
        using (Graphics graphics = Graphics.FromImage(image))
        {
            graphics.GetHdc();
            try
            {
                AssertExtensions.Throws<InvalidEnumArgumentException>("value", () => graphics.PixelOffsetMode = pixelOffsetMode);
            }
            finally
            {
                graphics.ReleaseHdc();
            }
        }

        Graphics disposed = Graphics.FromImage(image);
        disposed.Dispose();
        AssertExtensions.Throws<InvalidEnumArgumentException>("value", () => disposed.PixelOffsetMode = pixelOffsetMode);
    }

    [Theory]
    [InlineData(PixelOffsetMode.Default, 3)]
    [InlineData(PixelOffsetMode.HighSpeed, 3)]
    [InlineData(PixelOffsetMode.None, 3)]
    [InlineData(PixelOffsetMode.HighQuality, 2)]
    [InlineData(PixelOffsetMode.Half, 2)]
    public void PixelOffsetMode_FillRectangleAtHalfPixel_AppliesModeOffset(PixelOffsetMode pixelOffsetMode, int expectedStart)
    {
        // An aliased 3x3 fill starting at (2.5, 2.5) lands on pixels 3..5 when no offset is applied
        // (Default, HighSpeed and None), and on pixels 2..4 when coordinates are offset by half a pixel
        // (HighQuality and Half). An integer-aligned fill paints pixels 2..4 in every mode.
        using Bitmap fractional = new(8, 8, PixelFormat.Format32bppArgb);
        using Bitmap aligned = new(8, 8, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(fractional))
        {
            graphics.SmoothingMode = SmoothingMode.None;
            graphics.PixelOffsetMode = pixelOffsetMode;
            graphics.FillRectangle(Brushes.Red, 2.5f, 2.5f, 3, 3);
        }

        using (Graphics graphics = Graphics.FromImage(aligned))
        {
            graphics.SmoothingMode = SmoothingMode.None;
            graphics.PixelOffsetMode = pixelOffsetMode;
            graphics.FillRectangle(Brushes.Red, 2, 2, 3, 3);
        }

        AssertFilledSquare(fractional, expectedStart);
        AssertFilledSquare(aligned, 2);

        static void AssertFilledSquare(Bitmap bitmap, int start)
        {
            for (int y = 0; y < bitmap.Height; y++)
            {
                for (int x = 0; x < bitmap.Width; x++)
                {
                    bool inside = x >= start && x < start + 3 && y >= start && y < start + 3;
                    Assert.Equal(inside ? Color.Red.ToArgb() : Color.Empty.ToArgb(), bitmap.GetPixel(x, y).ToArgb());
                }
            }
        }
    }

    [Fact]
    public void PixelOffsetMode_SetOnRecordingMetafile_RecordsEachModeChange()
    {
        // A Graphics recording into a metafile writes SetPixelOffsetMode records carrying the mode in the
        // low byte of their flags. Replaying those records from the initial Default yields exactly the
        // sequence of modes that were set; repeated assignments of the current mode add no transition.
        using Bitmap reference = new(1, 1);
        using Graphics referenceGraphics = Graphics.FromImage(reference);
        IntPtr hdc = referenceGraphics.GetHdc();
        using MemoryStream stream = new();
        try
        {
            using Metafile recording = new(stream, hdc, new Rectangle(0, 0, 16, 16), MetafileFrameUnit.Pixel, EmfType.EmfPlusOnly);
            using Graphics recorder = Graphics.FromImage(recording);
            recorder.PixelOffsetMode = PixelOffsetMode.Default;
            recorder.PixelOffsetMode = PixelOffsetMode.HighSpeed;
            recorder.PixelOffsetMode = PixelOffsetMode.HighQuality;
            recorder.PixelOffsetMode = PixelOffsetMode.None;
            recorder.PixelOffsetMode = PixelOffsetMode.Half;
            recorder.PixelOffsetMode = PixelOffsetMode.Half;
            recorder.PixelOffsetMode = PixelOffsetMode.Default;
        }
        finally
        {
            referenceGraphics.ReleaseHdc(hdc);
        }

        stream.Position = 0;
        using Metafile metafile = new(stream);
        using Bitmap target = new(16, 16);
        List<PixelOffsetMode> transitions = [];
        PixelOffsetMode current = PixelOffsetMode.Default;
        using (Graphics graphics = Graphics.FromImage(target))
        {
            Graphics.EnumerateMetafileProc callback = (type, flags, size, data, _) =>
            {
                if (type == EmfPlusRecordType.SetPixelOffsetMode)
                {
                    PixelOffsetMode recorded = (PixelOffsetMode)(flags & 0xFF);
                    if (recorded != current)
                    {
                        transitions.Add(recorded);
                        current = recorded;
                    }
                }

                return true;
            };
            graphics.EnumerateMetafile(metafile, Point.Empty, callback);
            GC.KeepAlive(callback);
        }

        Assert.Equal(
            [
                PixelOffsetMode.HighSpeed,
                PixelOffsetMode.HighQuality,
                PixelOffsetMode.None,
                PixelOffsetMode.Half,
                PixelOffsetMode.Default
            ],
            transitions);
    }

    public static IEnumerable<TheoryDataRow<Point, Color[][]>> RenderingOrigin_TestData()
    {
        Color empty = Color.FromArgb(255, 0, 0, 0);
        Color red = Color.FromArgb(Color.Red.ToArgb());

        yield return new(
            new Point(0, 0),
            new Color[][]
            {
                [red, red,   red],
                [red, empty, empty],
                [red, empty, empty]
            }
        );

        yield return new(
            new Point(1, 1),
            new Color[][]
            {
                [empty, red, empty],
                [red,   red, red],
                [empty, red, empty]
            }
        );

        var allEmpty = new Color[][]
        {
            [empty, empty, empty],
            [empty, empty, empty],
            [empty, empty, empty]
        };

        yield return new(new Point(-3, -3), allEmpty);
        yield return new(new Point(3, 3), allEmpty);
    }

    [Theory]
    [MemberData(nameof(RenderingOrigin_TestData))]
    public void RenderingOrigin_SetToCustom_RendersExpected(Point renderingOrigin, Color[][] expectedRendering)
    {
        // A new Graphics starts at the (0, 0) origin. Each origin round-trips and shifts where the hatch
        // pattern of a brush lands in the rendered pixels.
        Color red = Color.FromArgb(Color.Red.ToArgb());

        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);
        using HatchBrush brush = new(HatchStyle.Cross, red);
        Assert.Equal(Point.Empty, graphics.RenderingOrigin);
        graphics.RenderingOrigin = renderingOrigin;
        Assert.Equal(renderingOrigin, graphics.RenderingOrigin);

        graphics.FillRectangle(brush, new Rectangle(0, 0, 3, 3));
        Helpers.VerifyBitmap(image, expectedRendering);
    }

    [Fact]
    public void RenderingOrigin_GetSetWhenBusy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.RenderingOrigin);
            Assert.Throws<InvalidOperationException>(() => graphics.RenderingOrigin = Point.Empty);
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void RenderingOrigin_GetSetWhenDisposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.RenderingOrigin);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.RenderingOrigin = Point.Empty);
    }

    // Each named SmoothingMode constant must keep the numeric value of its GDI+ counterpart, because
    // the setter and getter cast straight between the managed and native enums.
    [Theory]
    [InlineData(SmoothingMode.Invalid, -1)]
    [InlineData(SmoothingMode.Default, 0)]
    [InlineData(SmoothingMode.HighSpeed, 1)]
    [InlineData(SmoothingMode.HighQuality, 2)]
    [InlineData(SmoothingMode.None, 3)]
    [InlineData(SmoothingMode.AntiAlias, 4)]
    public void SmoothingMode_NamedValue_MatchesNativeValue(SmoothingMode smoothingMode, int expectedValue)
    {
        ((int)smoothingMode).Should().Be(expectedValue);
    }

    // SmoothingMode is a plain (non-flags) enum with exactly six declared names and no aliases, so
    // OR-ing values together is not a supported way to combine modes.
    [Fact]
    public void SmoothingMode_Declaration_HasExpectedMembersAndIsNotFlags()
    {
        typeof(SmoothingMode).IsDefined(typeof(FlagsAttribute), inherit: false).Should().BeFalse();
        Enum.GetNames<SmoothingMode>().Should().BeEquivalentTo(
            nameof(SmoothingMode.Invalid),
            nameof(SmoothingMode.Default),
            nameof(SmoothingMode.HighSpeed),
            nameof(SmoothingMode.HighQuality),
            nameof(SmoothingMode.None),
            nameof(SmoothingMode.AntiAlias));
        Enum.GetValues<SmoothingMode>().Should().OnlyHaveUniqueItems();
    }

    // Setting each accepted mode stores the value GDI+ normalizes it to: Default and HighSpeed read
    // back as None, HighQuality reads back as AntiAlias. The graphics starts in the opposite state so
    // every row observes an actual change.
    [Theory]
    [InlineData(SmoothingMode.AntiAlias, SmoothingMode.AntiAlias)]
    [InlineData(SmoothingMode.Default, SmoothingMode.None)]
    [InlineData(SmoothingMode.HighQuality, SmoothingMode.AntiAlias)]
    [InlineData(SmoothingMode.HighSpeed, SmoothingMode.None)]
    [InlineData(SmoothingMode.None, SmoothingMode.None)]
    public void SmoothingMode_SetValid_GetReturnsExpected(SmoothingMode smoothingMode, SmoothingMode expectedSmoothingMode)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.SmoothingMode = expectedSmoothingMode == SmoothingMode.AntiAlias ? SmoothingMode.None : SmoothingMode.AntiAlias;
        graphics.SmoothingMode.Should().NotBe(expectedSmoothingMode);

        graphics.SmoothingMode = smoothingMode;
        Assert.Equal(expectedSmoothingMode, graphics.SmoothingMode);
    }

    // Values outside the declared range, including the native-only 8x8 anti-alias value (5) and the
    // extreme int values, are rejected by managed validation and leave the current mode unchanged.
    [Theory]
    [InlineData(SmoothingMode.Invalid - 1)]
    [InlineData(SmoothingMode.AntiAlias + 1)]
    [InlineData(SmoothingMode.AntiAlias + 2)]
    [InlineData((SmoothingMode)int.MinValue)]
    [InlineData((SmoothingMode)int.MaxValue)]
    public void SmoothingMode_SetInvalid_ThrowsInvalidEnumArgumentException(SmoothingMode smoothingMode)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        AssertExtensions.Throws<InvalidEnumArgumentException>("value", () => graphics.SmoothingMode = smoothingMode);
        graphics.SmoothingMode.Should().Be(SmoothingMode.AntiAlias);
    }

    // Invalid passes managed range validation but GDI+ rejects it with InvalidParameter, which
    // surfaces as ArgumentException and keeps the previously set mode.
    [Fact]
    public void SmoothingMode_SetToInvalid_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.SmoothingMode = SmoothingMode.Invalid);
        graphics.SmoothingMode.Should().Be(SmoothingMode.AntiAlias);
    }

    // A rectangle whose left and right edges fall a quarter of the way into pixel columns 2 and 6
    // is filled under each accepted mode. Modes that normalize to None must produce only fully
    // covered or fully uncovered pixels; modes that normalize to AntiAlias must blend the edge
    // columns while leaving interior and exterior pixels untouched. Equivalent modes must render
    // identical pixels.
    [Theory]
    [InlineData(SmoothingMode.Default, false)]
    [InlineData(SmoothingMode.HighSpeed, false)]
    [InlineData(SmoothingMode.None, false)]
    [InlineData(SmoothingMode.HighQuality, true)]
    [InlineData(SmoothingMode.AntiAlias, true)]
    public void SmoothingMode_FillRectangle_RendersExpectedEdgeCoverage(SmoothingMode smoothingMode, bool antiAliased)
    {
        int[] pixels = RenderSmoothingModeFill(smoothingMode);
        int[] reference = RenderSmoothingModeFill(antiAliased ? SmoothingMode.AntiAlias : SmoothingMode.None);
        pixels.Should().Equal(reference);

        const int Width = 10;
        int Pixel(int x, int y) => pixels[y * Width + x];
        int white = Color.White.ToArgb();
        int black = Color.Black.ToArgb();

        // Fully inside and fully outside the rectangle.
        Pixel(4, 4).Should().Be(black);
        Pixel(0, 4).Should().Be(white);
        Pixel(9, 4).Should().Be(white);
        Pixel(4, 0).Should().Be(white);
        Pixel(4, 9).Should().Be(white);

        if (antiAliased)
        {
            AssertOpaqueGray(Color.FromArgb(Pixel(2, 4)));
            AssertOpaqueGray(Color.FromArgb(Pixel(6, 4)));
        }
        else
        {
            pixels.Should().OnlyContain(p => p == white || p == black);
        }

        // Black blended over opaque white must give an opaque, strictly intermediate gray.
        static void AssertOpaqueGray(Color color)
        {
            color.A.Should().Be(255);
            color.G.Should().Be(color.R);
            color.B.Should().Be(color.R);
            color.R.Should().BeInRange(1, 254);
        }
    }

    private static int[] RenderSmoothingModeFill(SmoothingMode smoothingMode)
    {
        using Bitmap bitmap = new(10, 10, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.White);
            graphics.SmoothingMode = smoothingMode;
            graphics.FillRectangle(Brushes.Black, new RectangleF(2.25f, 2f, 4f, 6f));
        }

        int[] pixels = new int[bitmap.Width * bitmap.Height];
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                pixels[y * bitmap.Width + x] = bitmap.GetPixel(x, y).ToArgb();
            }
        }

        return pixels;
    }

    [Fact]
    public void SmoothingMode_GetSetWhenBusy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.SmoothingMode);
            Assert.Throws<InvalidOperationException>(() => graphics.SmoothingMode = SmoothingMode.AntiAlias);
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void SmoothingMode_GetSetWhenDisposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.SmoothingMode);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.SmoothingMode = SmoothingMode.AntiAlias);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(12)]
    public void TextContrast_SetValid_GetReturnsExpected(int textContrast)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.TextContrast = textContrast;
        Assert.Equal(textContrast, graphics.TextContrast);
    }

    // Contrast values outside 0-12 are rejected, including extremes that stay out of range when passed to
    // GDI+ as unsigned values, and a rejected value leaves the previously applied contrast in place.
    [Theory]
    [InlineData(-1)]
    [InlineData(13)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void TextContrast_SetInvalid_ThrowsArgumentException(int textContrast)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.TextContrast = 7;
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TextContrast = textContrast);
        Assert.Equal(7, graphics.TextContrast);
    }

    [Fact]
    public void TextContrast_GetSetWhenBusy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.TextContrast);
            Assert.Throws<InvalidOperationException>(() => graphics.TextContrast = 5);
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void TextContrast_GetSetWhenDisposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TextContrast);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TextContrast = 5);
    }

    [Theory]
    [InlineData(TextRenderingHint.AntiAlias)]
    [InlineData(TextRenderingHint.AntiAliasGridFit)]
    [InlineData(TextRenderingHint.ClearTypeGridFit)]
    [InlineData(TextRenderingHint.SingleBitPerPixel)]
    [InlineData(TextRenderingHint.SingleBitPerPixelGridFit)]
    [InlineData(TextRenderingHint.SystemDefault)]
    public void TextRenderingHint_SetValid_GetReturnsExpected(TextRenderingHint textRenderingHint)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.TextRenderingHint = textRenderingHint;
        Assert.Equal(textRenderingHint, graphics.TextRenderingHint);
    }

    // Undefined hint values are rejected before reaching GDI+, and a rejected value leaves the
    // previously applied hint in place.
    [Theory]
    [InlineData(TextRenderingHint.SystemDefault - 1)]
    [InlineData(TextRenderingHint.ClearTypeGridFit + 1)]
    [InlineData((TextRenderingHint)int.MinValue)]
    [InlineData((TextRenderingHint)int.MaxValue)]
    public void TextRenderingHint_SetInvalid_ThrowsInvalidEnumArgumentException(TextRenderingHint textRenderingHint)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        AssertExtensions.Throws<InvalidEnumArgumentException>("value", () => graphics.TextRenderingHint = textRenderingHint);
        Assert.Equal(TextRenderingHint.AntiAliasGridFit, graphics.TextRenderingHint);
    }

    [Fact]
    public void TextRenderingHint_GetSetWhenBusy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.TextRenderingHint);
            Assert.Throws<InvalidOperationException>(() => graphics.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit);
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void TextRenderingHint_GetSetWhenDisposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TextRenderingHint);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit);
    }

    [Fact]
    public void Transform_SetValid_GetReturnsExpected()
    {
        Color empty = Helpers.EmptyColor;
        Color red = Color.FromArgb(Color.Red.ToArgb());

        using Bitmap image = new(5, 5);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush brush = new(red);
        using Matrix matrix = new();
        matrix.Scale(1f / 3, 2);
        matrix.Translate(2, 1);
        matrix.Rotate(270);

        graphics.Transform = matrix;
        graphics.FillRectangle(brush, new Rectangle(0, 0, 3, 2));
        Helpers.VerifyBitmap(image,
        [
                [empty, red,   empty, empty, empty],
                [empty, red,   empty, empty, empty],
                [empty, empty, empty, empty, empty],
                [empty, empty, empty, empty, empty],
                [empty, empty, empty, empty, empty]
        ]);
    }

    [Fact]
    public void Transform_SetNull_ThrowsNullReferenceException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Assert.Throws<NullReferenceException>(() => graphics.Transform = null);
    }

    [Fact]
    public void Transform_SetDisposedMatrix_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Matrix matrix = new();
        matrix.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.Transform = matrix);
    }

    [Fact]
    public void Transform_SetNonInvertibleMatrix_ThrowsArgumentException()
    {
        using Bitmap image = new(5, 5);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix matrix = new(123, 24, 82, 16, 47, 30);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.Transform = matrix);
    }

    [Fact]
    public void Transform_GetSetWhenBusy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix matrix = new();
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.Transform);
            Assert.Throws<InvalidOperationException>(() => graphics.Transform = matrix);
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void Transform_GetSetWhenDisposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Matrix matrix = new();
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.Transform);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.Transform = matrix);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResetTransform_Invoke_SetsTransformToIdentity(bool useTransformElements)
    {
        // Reset clears all six world-transform elements regardless of which setter supplied them.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix transform = new(1, 2, 3, 4, 5, 6);
        if (useTransformElements)
        {
            graphics.TransformElements = transform.MatrixElements;
        }
        else
        {
            graphics.Transform = transform;
        }

        Assert.Equal(transform.MatrixElements, graphics.TransformElements);
        using Matrix beforeReset = graphics.Transform;
        Assert.False(beforeReset.IsIdentity);

        graphics.ResetTransform();
        Assert.Equal(Matrix3x2.Identity, graphics.TransformElements);
        using Matrix afterReset = graphics.Transform;
        Assert.True(afterReset.IsIdentity);
        Assert.Equal(Matrix3x2.Identity, afterReset.MatrixElements);
        Assert.Equal(new float[] { 1, 0, 0, 1, 0, 0 }, afterReset.Elements);
    }

    [Fact]
    public void ResetTransform_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(graphics.ResetTransform);
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void ResetTransform_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, graphics.ResetTransform);
    }

    [Fact]
    public void MultiplyTransform_NoOrder_Success()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix transform = new(1, 2, 3, 4, 5, 6);
        using Matrix matrix = new(1, 2, 3, 4, 5, 6);
        graphics.Transform = transform;
        Matrix expectedTransform = graphics.Transform;
        expectedTransform.Multiply(matrix);

        graphics.MultiplyTransform(matrix);
        Assert.Equal(expectedTransform, graphics.Transform);
    }

    [Theory]
    [InlineData(MatrixOrder.Prepend)]
    [InlineData(MatrixOrder.Append)]
    public void MultiplyTransform_Order_Success(MatrixOrder order)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix transform = new(1, 2, 3, 4, 5, 6);
        using Matrix matrix = new(1, 2, 3, 4, 5, 6);
        graphics.Transform = transform;
        Matrix expectedTransform = graphics.Transform;
        expectedTransform.Multiply(matrix, order);

        graphics.MultiplyTransform(matrix, order);
        Assert.Equal(expectedTransform, graphics.Transform);
    }

    [Fact]
    public void MultiplyTransform_NullMatrix_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentNullException>("matrix", () => graphics.MultiplyTransform(null));
        AssertExtensions.Throws<ArgumentNullException>("matrix", () => graphics.MultiplyTransform(null, MatrixOrder.Append));
    }

    [Fact]
    public void MultiplyTransform_DisposedMatrix_Nop()
    {
        // Scenario: multiplying the Graphics world transform by an already disposed Matrix
        // leaves the existing world transform unchanged for both overloads.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.TranslateTransform(3, 4);

        Matrix matrix = new();
        matrix.Dispose();

        graphics.MultiplyTransform(matrix);
        AssertWorldTransformElements(graphics, [1, 0, 0, 1, 3, 4]);
        graphics.MultiplyTransform(matrix, MatrixOrder.Append);
        AssertWorldTransformElements(graphics, [1, 0, 0, 1, 3, 4]);
    }

    [Fact]
    public void MultiplyTransform_NonInvertibleMatrix_ThrowsArgumentException()
    {
        // Scenario: a singular matrix is rejected by both overloads and the previous
        // world transform stays in effect.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.TranslateTransform(3, 4);
        using Matrix matrix = new(123, 24, 82, 16, 47, 30);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.MultiplyTransform(matrix));
        AssertWorldTransformElements(graphics, [1, 0, 0, 1, 3, 4]);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.MultiplyTransform(matrix, MatrixOrder.Append));
        AssertWorldTransformElements(graphics, [1, 0, 0, 1, 3, 4]);
    }

    [Theory]
    [InlineData(MatrixOrder.Prepend - 1)]
    [InlineData(MatrixOrder.Append + 1)]
    public void MultiplyTransform_InvalidOrder_ThrowsArgumentException(MatrixOrder order)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix matrix = new();
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.MultiplyTransform(matrix, order));
    }

    [Fact]
    public void MultiplyTransform_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix matrix = new();
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.MultiplyTransform(matrix));
            Assert.Throws<InvalidOperationException>(() => graphics.MultiplyTransform(matrix, MatrixOrder.Append));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void MultiplyTransform_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Matrix matrix = new();
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.MultiplyTransform(matrix));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.MultiplyTransform(matrix, MatrixOrder.Prepend));
    }

    [Theory]
    [InlineData(-1, -2)]
    [InlineData(0, 0)]
    [InlineData(1, 2)]
    public void TranslateTransform_NoOrder_Success(float dx, float dy)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix transform = new(1, 2, 3, 4, 5, 6);
        graphics.Transform = transform;
        Matrix expectedTransform = graphics.Transform;
        expectedTransform.Translate(dx, dy);

        graphics.TranslateTransform(dx, dy);
        Assert.Equal(expectedTransform, graphics.Transform);
    }

    [Theory]
    [InlineData(1, 1, MatrixOrder.Prepend)]
    [InlineData(1, 1, MatrixOrder.Append)]
    [InlineData(0, 0, MatrixOrder.Prepend)]
    [InlineData(0, 0, MatrixOrder.Append)]
    [InlineData(-1, -1, MatrixOrder.Prepend)]
    [InlineData(-1, -1, MatrixOrder.Append)]
    public void TranslateTransform_Order_Success(float dx, float dy, MatrixOrder order)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix transform = new(1, 2, 3, 4, 5, 6);
        graphics.Transform = transform;
        Matrix expectedTransform = graphics.Transform;
        expectedTransform.Translate(dx, dy, order);

        graphics.TranslateTransform(dx, dy, order);
        Assert.Equal(expectedTransform, graphics.Transform);
    }

    [Theory]
    [InlineData(MatrixOrder.Prepend - 1)]
    [InlineData(MatrixOrder.Append + 1)]
    public void TranslateTransform_InvalidOrder_ThrowsArgumentException(MatrixOrder order)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TranslateTransform(0, 0, order));
    }

    [Fact]
    public void TranslateTransform_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.TranslateTransform(0, 0));
            Assert.Throws<InvalidOperationException>(() => graphics.TranslateTransform(0, 0, MatrixOrder.Append));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void TranslateTransform_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TranslateTransform(0, 0));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TranslateTransform(0, 0, MatrixOrder.Append));
    }

    [Theory]
    [InlineData(-1, -2)]
    [InlineData(1, 2)]
    public void ScaleTransform_NoOrder_Success(float sx, float sy)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix transform = new(1, 2, 3, 4, 5, 6);
        graphics.Transform = transform;
        Matrix expectedTransform = graphics.Transform;
        expectedTransform.Scale(sx, sy);

        graphics.ScaleTransform(sx, sy);
        Assert.Equal(expectedTransform, graphics.Transform);
    }

    [Theory]
    [InlineData(1, 1, MatrixOrder.Prepend)]
    [InlineData(1, 1, MatrixOrder.Append)]
    [InlineData(-1, -1, MatrixOrder.Prepend)]
    [InlineData(-1, -1, MatrixOrder.Append)]
    public void ScaleTransform_Order_Success(float sx, float sy, MatrixOrder order)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix transform = new(1, 2, 3, 4, 5, 6);
        graphics.Transform = transform;
        Matrix expectedTransform = graphics.Transform;
        expectedTransform.Scale(sx, sy, order);

        graphics.ScaleTransform(sx, sy, order);
        Assert.Equal(expectedTransform, graphics.Transform);
    }

    [Fact]
    public void ScaleTransform_ZeroZero_ThrowsArgumentException()
    {
        // Scenario: scaling both axes by zero would make the world transform singular, so
        // it is rejected and the previous world transform stays in effect.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.TranslateTransform(3, 4);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ScaleTransform(0, 0));
        AssertWorldTransformElements(graphics, [1, 0, 0, 1, 3, 4]);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ScaleTransform(0, 0, MatrixOrder.Append));
        AssertWorldTransformElements(graphics, [1, 0, 0, 1, 3, 4]);
    }

    [Theory]
    [InlineData(0, 1, null)]
    [InlineData(1, 0, null)]
    [InlineData(0, 1, MatrixOrder.Prepend)]
    [InlineData(1, 0, MatrixOrder.Append)]
    public void ScaleTransform_SingleZeroFactor_ThrowsAndKeepsTransform(float sx, float sy, MatrixOrder? order)
    {
        // Scenario: collapsing only one axis also makes the world transform singular; the
        // call is rejected and the previous world transform stays in effect.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.TranslateTransform(3, 4);

        if (order is { } matrixOrder)
        {
            AssertExtensions.Throws<ArgumentException>(null, () => graphics.ScaleTransform(sx, sy, matrixOrder));
        }
        else
        {
            AssertExtensions.Throws<ArgumentException>(null, () => graphics.ScaleTransform(sx, sy));
        }

        AssertWorldTransformElements(graphics, [1, 0, 0, 1, 3, 4]);
    }

    [Theory]
    [InlineData(MatrixOrder.Prepend - 1)]
    [InlineData(MatrixOrder.Append + 1)]
    public void ScaleTransform_InvalidOrder_ThrowsArgumentException(MatrixOrder order)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ScaleTransform(0, 0, order));
    }

    [Fact]
    public void ScaleTransform_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.ScaleTransform(0, 0));
            Assert.Throws<InvalidOperationException>(() => graphics.ScaleTransform(0, 0, MatrixOrder.Append));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void ScaleTransform_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ScaleTransform(0, 0));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ScaleTransform(0, 0, MatrixOrder.Append));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(360)]
    public void RotateTransform_NoOrder_Success(float angle)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix transform = new(1, 2, 3, 4, 5, 6);
        graphics.Transform = transform;
        Matrix expectedTransform = graphics.Transform;
        expectedTransform.Rotate(angle);

        graphics.RotateTransform(angle);
        Assert.Equal(expectedTransform, graphics.Transform);
    }

    [Theory]
    [InlineData(1, MatrixOrder.Prepend)]
    [InlineData(1, MatrixOrder.Append)]
    [InlineData(0, MatrixOrder.Prepend)]
    [InlineData(360, MatrixOrder.Append)]
    [InlineData(-1, MatrixOrder.Prepend)]
    [InlineData(-1, MatrixOrder.Append)]
    public void RotateTransform_Order_Success(float angle, MatrixOrder order)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix transform = new(1, 2, 3, 4, 5, 6);
        graphics.Transform = transform;
        Matrix expectedTransform = graphics.Transform;
        expectedTransform.Rotate(angle, order);

        graphics.RotateTransform(angle, order);
        Assert.Equal(expectedTransform, graphics.Transform);
    }

    [Theory]
    [InlineData(MatrixOrder.Prepend - 1)]
    [InlineData(MatrixOrder.Append + 1)]
    public void RotateTransform_InvalidOrder_ThrowsArgumentException(MatrixOrder order)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.RotateTransform(0, order));
    }

    [Fact]
    public void RotateTransform_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.RotateTransform(0));
            Assert.Throws<InvalidOperationException>(() => graphics.RotateTransform(0, MatrixOrder.Append));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void RotateTransform_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.RotateTransform(0));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.RotateTransform(0, MatrixOrder.Append));
    }

    [Theory]
    [InlineData(null, 12, 23)]
    [InlineData(MatrixOrder.Prepend, 12, 23)]
    [InlineData(MatrixOrder.Append, 22, 63)]
    public void TranslateTransform_ThenScaleTransform_MapsKnownPoint(MatrixOrder? order, float expectedX, float expectedY)
    {
        // Scenario: after translating by (10, 20), a prepended (default) scale of (2, 3) is
        // applied to points first, so (1, 1) maps to (12, 23); an appended scale is applied
        // after the translation, so (1, 1) maps to ((1 + 10) * 2, (1 + 20) * 3) = (22, 63).
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.TranslateTransform(10, 20);

        if (order is { } matrixOrder)
        {
            graphics.ScaleTransform(2, 3, matrixOrder);
        }
        else
        {
            graphics.ScaleTransform(2, 3);
        }

        AssertWorldTransformMapsPoint(graphics, new PointF(1, 1), new PointF(expectedX, expectedY));
    }

    [Theory]
    [InlineData(null, -2, 11)]
    [InlineData(MatrixOrder.Prepend, -2, 11)]
    [InlineData(MatrixOrder.Append, 8, 1)]
    public void RotateTransform_ThenTranslateTransform_MapsKnownPoint(MatrixOrder? order, float expectedX, float expectedY)
    {
        // Scenario: a 90 degree rotation maps (x, y) to (-y, x). With a prepended (default)
        // translation of (10, 0), (1, 2) is translated to (11, 2) and then rotated to (-2, 11);
        // with an appended translation it is rotated to (-2, 1) and then translated to (8, 1).
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.RotateTransform(90);

        if (order is { } matrixOrder)
        {
            graphics.TranslateTransform(10, 0, matrixOrder);
        }
        else
        {
            graphics.TranslateTransform(10, 0);
        }

        AssertWorldTransformMapsPoint(graphics, new PointF(1, 2), new PointF(expectedX, expectedY));
    }

    [Fact]
    public void RotateTransform_TranslateTransform_CallSequenceIsNotCommutative()
    {
        // Scenario: with the default prepend order, rotating then translating maps (1, 2) to
        // (-2, 11), while translating then rotating maps it to (8, 1).
        using Bitmap image = new(10, 10);
        using Graphics rotateFirst = Graphics.FromImage(image);
        rotateFirst.RotateTransform(90);
        rotateFirst.TranslateTransform(10, 0);

        using Graphics translateFirst = Graphics.FromImage(image);
        translateFirst.TranslateTransform(10, 0);
        translateFirst.RotateTransform(90);

        AssertWorldTransformMapsPoint(rotateFirst, new PointF(1, 2), new PointF(-2, 11));
        AssertWorldTransformMapsPoint(translateFirst, new PointF(1, 2), new PointF(8, 1));
    }

    [Theory]
    [InlineData(null, 8, 1)]
    [InlineData(MatrixOrder.Prepend, 8, 1)]
    [InlineData(MatrixOrder.Append, -2, 11)]
    public void TranslateTransform_ThenRotateTransform_MapsKnownPoint(MatrixOrder? order, float expectedX, float expectedY)
    {
        // Scenario: after translating by (10, 0), a prepended (default) 90 degree rotation is
        // applied to points first, so (1, 2) maps to (-2, 1) + (10, 0) = (8, 1); an appended
        // rotation is applied after the translation, so (11, 2) rotates to (-2, 11).
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.TranslateTransform(10, 0);

        if (order is { } matrixOrder)
        {
            graphics.RotateTransform(90, matrixOrder);
        }
        else
        {
            graphics.RotateTransform(90);
        }

        AssertWorldTransformMapsPoint(graphics, new PointF(1, 2), new PointF(expectedX, expectedY));
    }

    [Theory]
    [InlineData(null, 12, 23)]
    [InlineData(MatrixOrder.Prepend, 12, 23)]
    [InlineData(MatrixOrder.Append, 22, 63)]
    public void MultiplyTransform_ScaleMatrix_MapsKnownPointAndLeavesArgumentUnchanged(MatrixOrder? order, float expectedX, float expectedY)
    {
        // Scenario: multiplying a (10, 20) translation by a (2, 3) scale matrix composes in the
        // requested order (prepend by default) and does not modify the matrix argument.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.TranslateTransform(10, 20);
        using Matrix matrix = new(2, 0, 0, 3, 0, 0);

        if (order is { } matrixOrder)
        {
            graphics.MultiplyTransform(matrix, matrixOrder);
        }
        else
        {
            graphics.MultiplyTransform(matrix);
        }

        AssertWorldTransformMapsPoint(graphics, new PointF(1, 1), new PointF(expectedX, expectedY));
        Assert.Equal(new float[] { 2, 0, 0, 3, 0, 0 }, matrix.Elements);
    }

    [Fact]
    public void MultiplyTransform_MatrixArgumentChangedOrDisposedAfterCall_KeepsWorldTransform()
    {
        // Scenario: the world transform captures the matrix values at call time, so the same
        // matrix can be applied twice and later mutation or disposal of it has no effect.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Matrix matrix = new(2, 0, 0, 3, 0, 0);

        graphics.MultiplyTransform(matrix);
        graphics.MultiplyTransform(matrix);
        AssertWorldTransformMapsPoint(graphics, new PointF(1, 1), new PointF(4, 9));

        matrix.Translate(100, 100);
        AssertWorldTransformMapsPoint(graphics, new PointF(1, 1), new PointF(4, 9));

        matrix.Dispose();
        AssertWorldTransformMapsPoint(graphics, new PointF(1, 1), new PointF(4, 9));
    }

    [Theory]
    [InlineData("Scale", -1, 1, -3, 4)]
    [InlineData("Scale", -2, -3, -6, -12)]
    [InlineData("Translate", -5, -7, -2, -3)]
    [InlineData("Rotate", -90, 0, 4, -3)]
    [InlineData("Rotate", 270, 0, 4, -3)]
    [InlineData("Rotate", -450, 0, 4, -3)]
    public void WorldTransform_NegativeArguments_MapKnownPoint(string operation, float a, float b, float expectedX, float expectedY)
    {
        // Scenario: negative scales mirror, negative offsets move toward the origin and
        // negative angles rotate counter to positive ones; (3, 4) maps to an independently
        // computed point (a -90 degree rotation maps (x, y) to (y, -x)).
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);

        switch (operation)
        {
            case "Scale":
                graphics.ScaleTransform(a, b);
                break;
            case "Translate":
                graphics.TranslateTransform(a, b);
                break;
            case "Rotate":
                graphics.RotateTransform(a);
                break;
        }

        AssertWorldTransformMapsPoint(graphics, new PointF(3, 4), new PointF(expectedX, expectedY));
    }

    [Theory]
    [InlineData(MatrixOrder.Prepend, 11, 10, 16, 14)]
    [InlineData(MatrixOrder.Append, 16, 14, 11, 10)]
    public void FillRectangle_ComposedWorldTransform_DrawsAtExpectedPixels(
        MatrixOrder order,
        int filledX,
        int filledY,
        int emptyX,
        int emptyY)
    {
        // Scenario: rendering honors the composed world transform. With a (5, 4) translation
        // and a (2, 2) scale, the world rectangle (2, 2, 2, 2) fills device (9, 8)-(13, 12)
        // when the scale is prepended and (14, 12)-(18, 16) when it is appended.
        using Bitmap image = new(20, 20);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.TranslateTransform(5, 4);
        graphics.ScaleTransform(2, 2, order);

        graphics.FillRectangle(Brushes.Red, 2, 2, 2, 2);

        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(filledX, filledY).ToArgb());
        Assert.Equal(0, image.GetPixel(emptyX, emptyY).ToArgb());
    }

    private static void AssertWorldTransformMapsPoint(Graphics graphics, PointF source, PointF expected)
    {
        using Matrix world = graphics.Transform;
        PointF[] points = [source];
        world.TransformPoints(points);

        Assert.Equal(expected.X, points[0].X, 0.0001f);
        Assert.Equal(expected.Y, points[0].Y, 0.0001f);
    }

    private static void AssertWorldTransformElements(Graphics graphics, float[] expected)
    {
        using Matrix world = graphics.Transform;
        Assert.Equal(expected, world.Elements);
    }

    public static IEnumerable<TheoryDataRow<int, int, int, int, Size>> CopyFromScreen_TestData()
    {
        yield return new(0, 0, 0, 0, new Size(0, 0));
        yield return new(int.MinValue, int.MinValue, 0, 0, new Size(1, 1));
        yield return new(int.MaxValue, int.MaxValue, 0, 0, new Size(1, 1));
        yield return new(int.MaxValue, int.MaxValue, 0, 0, new Size(1, 1));
        yield return new(0, 0, -1, -1, new Size(1, 1));
        yield return new(0, 0, int.MaxValue, int.MaxValue, new Size(1, 1));
        yield return new(0, 0, 0, 0, new Size(-1, -1));
    }

    [Theory]
    [MemberData(nameof(CopyFromScreen_TestData))]
    public void CopyFromScreen_OutOfRange_DoesNotAffectGraphics(int sourceX, int sourceY, int destinationX, int destinationY, Size size)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Color plum = Color.FromArgb(Color.Plum.ToArgb());
        image.SetPixel(0, 0, plum);

        graphics.CopyFromScreen(sourceX, sourceY, destinationX, destinationY, size);
        graphics.CopyFromScreen(new Point(sourceX, sourceY), new Point(destinationX, destinationY), size);
        Assert.Equal(plum, image.GetPixel(0, 0));
    }

    [Theory]
    [InlineData(0, 0, 0, 0, 10, 10)]
    [InlineData(0, 0, 0, 0, int.MaxValue, int.MaxValue)]
    [InlineData(1, 1, 2, 2, 3, 3)]
    public void CopyFromScreen_ValidRange_AffectsGraphics(int sourceX, int sourceY, int destinationX, int destinationY, int width, int height)
    {
        Color color = Color.FromArgb(2, 3, 4);
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush brush = new(color);

        graphics.FillRectangle(brush, new Rectangle(0, 0, 10, 10));
        graphics.CopyFromScreen(sourceX, sourceY, destinationX, destinationY, new Size(width, height));

        Rectangle drawnRect = new(destinationX, destinationY, width, height);
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                Color imageColor = image.GetPixel(x, y);
                if (!drawnRect.Contains(x, y))
                {
                    Assert.Equal(color, imageColor);
                }
                else
                {
                    Assert.NotEqual(color, imageColor);
                }
            }
        }
    }

    public static IEnumerable<TheoryDataRow<CopyPixelOperation>> CopyPixelOperation_TestData()
    {
        yield return new(CopyPixelOperation.NoMirrorBitmap);
        yield return new(CopyPixelOperation.Blackness);
        yield return new(CopyPixelOperation.NotSourceErase);
        yield return new(CopyPixelOperation.NotSourceCopy);
        yield return new(CopyPixelOperation.SourceErase);
        yield return new(CopyPixelOperation.DestinationInvert);
        yield return new(CopyPixelOperation.PatInvert);
        yield return new(CopyPixelOperation.SourceInvert);
        yield return new(CopyPixelOperation.SourceAnd);
        yield return new(CopyPixelOperation.MergePaint);
        yield return new(CopyPixelOperation.MergeCopy);
        yield return new(CopyPixelOperation.SourceCopy);
        yield return new(CopyPixelOperation.SourcePaint);
        yield return new(CopyPixelOperation.PatCopy);
        yield return new(CopyPixelOperation.PatPaint);
        yield return new(CopyPixelOperation.Whiteness);
        yield return new(CopyPixelOperation.CaptureBlt);
    }

    // Each member must keep the documented Win32 raster-operation code it is passed to BitBlt as.
    [Theory]
    [InlineData(CopyPixelOperation.Blackness, 0x00000042)]
    [InlineData(CopyPixelOperation.CaptureBlt, 0x40000000)]
    [InlineData(CopyPixelOperation.DestinationInvert, 0x00550009)]
    [InlineData(CopyPixelOperation.MergeCopy, 0x00C000CA)]
    [InlineData(CopyPixelOperation.MergePaint, 0x00BB0226)]
    [InlineData(CopyPixelOperation.NoMirrorBitmap, unchecked((int)0x80000000))]
    [InlineData(CopyPixelOperation.NotSourceCopy, 0x00330008)]
    [InlineData(CopyPixelOperation.NotSourceErase, 0x001100A6)]
    [InlineData(CopyPixelOperation.PatCopy, 0x00F00021)]
    [InlineData(CopyPixelOperation.PatInvert, 0x005A0049)]
    [InlineData(CopyPixelOperation.PatPaint, 0x00FB0A09)]
    [InlineData(CopyPixelOperation.SourceAnd, 0x008800C6)]
    [InlineData(CopyPixelOperation.SourceCopy, 0x00CC0020)]
    [InlineData(CopyPixelOperation.SourceErase, 0x00440328)]
    [InlineData(CopyPixelOperation.SourceInvert, 0x00660046)]
    [InlineData(CopyPixelOperation.SourcePaint, 0x00EE0086)]
    [InlineData(CopyPixelOperation.Whiteness, 0x00FF0062)]
    public void CopyPixelOperation_Value_MatchesWin32RasterOperationCode(CopyPixelOperation value, int expected)
    {
        Assert.Equal(expected, (int)value);
    }

    // The enum exposes exactly the documented raster operations as distinct int values and is not a flags enum,
    // so combining members does not produce a supported operation.
    [Fact]
    public void CopyPixelOperation_Members_AreExactlyTheDocumentedOperations()
    {
        string[] expected =
        [
            "Blackness", "CaptureBlt", "DestinationInvert", "MergeCopy", "MergePaint", "NoMirrorBitmap",
            "NotSourceCopy", "NotSourceErase", "PatCopy", "PatInvert", "PatPaint", "SourceAnd", "SourceCopy",
            "SourceErase", "SourceInvert", "SourcePaint", "Whiteness"
        ];

        Assert.Equal(expected, Enum.GetNames<CopyPixelOperation>().Order(StringComparer.Ordinal));
        Assert.Equal(expected.Length, Enum.GetValues<CopyPixelOperation>().Distinct().Count());
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(CopyPixelOperation)));
        Assert.False(typeof(CopyPixelOperation).IsDefined(typeof(FlagsAttribute), inherit: false));
    }

    [Theory]
    [MemberData(nameof(CopyPixelOperation_TestData))]
    public void CopyFromScreen_IntsAndValidCopyPixelOperation_Success(CopyPixelOperation copyPixelOperation)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        // We don't know what the screen looks like at this point in time, so
        // just make sure that this doesn't fail.
        graphics.CopyFromScreen(0, 0, 0, 0, new Size(1, 1), copyPixelOperation);
    }

    [Theory]
    [MemberData(nameof(CopyPixelOperation_TestData))]
    public void CopyFromScreen_PointsAndValidCopyPixelOperation_Success(CopyPixelOperation copyPixelOperation)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        // We don't know what the screen looks like at this point in time, so
        // just make sure that this doesn't fail.
        graphics.CopyFromScreen(Point.Empty, Point.Empty, new Size(1, 1), copyPixelOperation);
    }

    [Theory]
    [InlineData(CopyPixelOperation.NoMirrorBitmap + 1)]
    [InlineData(CopyPixelOperation.Blackness - 1)]
    [InlineData(CopyPixelOperation.NotSourceErase - 1)]
    [InlineData(CopyPixelOperation.NotSourceCopy - 1)]
    [InlineData(CopyPixelOperation.SourceErase - 1)]
    [InlineData(CopyPixelOperation.DestinationInvert - 1)]
    [InlineData(CopyPixelOperation.PatInvert - 1)]
    [InlineData(CopyPixelOperation.SourceInvert - 1)]
    [InlineData(CopyPixelOperation.SourceAnd - 1)]
    [InlineData(CopyPixelOperation.MergePaint - 1)]
    [InlineData(CopyPixelOperation.MergeCopy - 1)]
    [InlineData(CopyPixelOperation.SourceCopy - 1)]
    [InlineData(CopyPixelOperation.SourcePaint - 1)]
    [InlineData(CopyPixelOperation.PatCopy - 1)]
    [InlineData(CopyPixelOperation.PatPaint - 1)]
    [InlineData(CopyPixelOperation.Whiteness - 1)]
    [InlineData(CopyPixelOperation.CaptureBlt - 1)]
    [InlineData(CopyPixelOperation.CaptureBlt + 1)]
    [InlineData((CopyPixelOperation)0)]
    [InlineData((CopyPixelOperation)int.MaxValue)]
    [InlineData(CopyPixelOperation.SourceCopy | CopyPixelOperation.CaptureBlt)]
    [InlineData(CopyPixelOperation.SourceCopy | CopyPixelOperation.NoMirrorBitmap)]
    [InlineData(CopyPixelOperation.Blackness | CopyPixelOperation.CaptureBlt)]
    [InlineData(CopyPixelOperation.CaptureBlt | CopyPixelOperation.NoMirrorBitmap)]
    public void CopyFromScreen_InvalidCopyPixelOperation_ThrowsInvalidEnumArgumentException(CopyPixelOperation copyPixelOperation)
    {
        // Undefined values, including combinations of defined members, are rejected by both overloads
        // before anything is copied into the destination.
        using Bitmap image = new(10, 10, PixelFormat.Format24bppRgb);
        using Graphics graphics = Graphics.FromImage(image);
        Color plum = Color.FromArgb(Color.Plum.ToArgb());
        image.SetPixel(0, 0, plum);

        Assert.Throws<InvalidEnumArgumentException>(
            "copyPixelOperation",
            () => graphics.CopyFromScreen(0, 0, 0, 0, new Size(1, 1), copyPixelOperation));
        Assert.Throws<InvalidEnumArgumentException>(
            "copyPixelOperation",
            () => graphics.CopyFromScreen(Point.Empty, Point.Empty, new Size(1, 1), copyPixelOperation));
        Assert.Equal(plum, image.GetPixel(0, 0));
    }

    [Theory]
    [InlineData(CopyPixelOperation.Blackness, 0, 0, 0)]
    [InlineData(CopyPixelOperation.Whiteness, 255, 255, 255)]
    public void CopyFromScreen_ConstantColorOperation_FillsOnlyBlockRegion(CopyPixelOperation copyPixelOperation, int red, int green, int blue)
    {
        // Blackness and Whiteness ignore the screen pixels, so the copied block gets a fixed color
        // while every pixel outside it keeps the original fill color.
        Color fill = Color.FromArgb(2, 3, 4);
        Color expected = Color.FromArgb(red, green, blue);
        Rectangle block = new(2, 3, 4, 5);

        using Bitmap intsImage = new(10, 10, PixelFormat.Format24bppRgb);
        using (Graphics graphics = Graphics.FromImage(intsImage))
        {
            graphics.Clear(fill);
            graphics.CopyFromScreen(0, 0, block.X, block.Y, block.Size, copyPixelOperation);
        }

        using Bitmap pointsImage = new(10, 10, PixelFormat.Format24bppRgb);
        using (Graphics graphics = Graphics.FromImage(pointsImage))
        {
            graphics.Clear(fill);
            graphics.CopyFromScreen(Point.Empty, block.Location, block.Size, copyPixelOperation);
        }

        AssertBlockRegion(intsImage, block, fill, expected);
        AssertBlockRegion(pointsImage, block, fill, expected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public unsafe void CopyFromScreen_DestinationInvert_InvertsOnlyBlockRegion(bool usePoints)
    {
        // DestinationInvert ignores the screen pixels and inverts the destination. Drawing through a
        // caller-owned memory DC lets BitBlt work on the real destination bits, so every pixel inside the
        // block must become the exact complement of its distinct seed color while pixels outside keep theirs.
        const int BitmapSize = 8;
        Rectangle block = new(2, 3, 4, 4);
        using CreateDcScope hdc = new(default);
        Assert.False(hdc.IsNull);

        BITMAPINFO bitmapInfo = new()
        {
            bmiHeader = new()
            {
                biSize = (uint)sizeof(BITMAPINFOHEADER),
                biWidth = BitmapSize,
                biHeight = -BitmapSize,
                biPlanes = 1,
                biBitCount = 32,
                biCompression = (uint)BI_COMPRESSION.BI_RGB
            }
        };

        void* bits;
        HBITMAP hbitmap = PInvokeCore.CreateDIBSection(hdc, &bitmapInfo, DIB_USAGE.DIB_RGB_COLORS, &bits, HANDLE.Null, 0);
        Assert.False(hbitmap.IsNull);
        try
        {
            using SelectObjectScope bitmapScope = new(hdc, hbitmap);
            uint* pixels = (uint*)bits;
            uint[] seed = new uint[BitmapSize * BitmapSize];
            for (int i = 0; i < seed.Length; i++)
            {
                seed[i] = (uint)(((i * 37) & 0xFF) << 16 | ((i * 11 + 7) & 0xFF) << 8 | (255 - i * 3));
                pixels[i] = seed[i];
            }

            using (Graphics graphics = Graphics.FromHdc(hdc))
            {
                if (usePoints)
                {
                    graphics.CopyFromScreen(Point.Empty, block.Location, block.Size, CopyPixelOperation.DestinationInvert);
                }
                else
                {
                    graphics.CopyFromScreen(0, 0, block.X, block.Y, block.Size, CopyPixelOperation.DestinationInvert);
                }
            }

            // GetObjectType does not return a BOOL, so it also flushes any batched GDI drawing.
            Assert.Equal(OBJ_TYPE.OBJ_MEMDC, (OBJ_TYPE)PInvokeCore.GetObjectType(hdc));
            for (int y = 0; y < BitmapSize; y++)
            {
                for (int x = 0; x < BitmapSize; x++)
                {
                    int index = y * BitmapSize + x;
                    uint expected = block.Contains(x, y) ? ~seed[index] & 0x00FF_FFFF : seed[index];
                    Assert.Equal(expected, pixels[index] & 0x00FF_FFFF);
                }
            }
        }
        finally
        {
            PInvokeCore.DeleteObject(hbitmap);
        }
    }

    private static void AssertBlockRegion(Bitmap image, Rectangle block, Color outside, Color inside)
    {
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                Assert.Equal(block.Contains(x, y) ? inside : outside, image.GetPixel(x, y));
            }
        }
    }

    [Fact]
    public void CopyFromScreen_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);

        nint hdc = graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.CopyFromScreen(0, 0, 0, 0, Size.Empty));
            Assert.Throws<InvalidOperationException>(() => graphics.CopyFromScreen(0, 0, 0, 0, Size.Empty, CopyPixelOperation.DestinationInvert));
            Assert.Throws<InvalidOperationException>(() => graphics.CopyFromScreen(Point.Empty, Point.Empty, Size.Empty));
            Assert.Throws<InvalidOperationException>(() => graphics.CopyFromScreen(Point.Empty, Point.Empty, Size.Empty, CopyPixelOperation.DestinationInvert));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void CopyFromScreen_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.CopyFromScreen(0, 0, 0, 0, Size.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.CopyFromScreen(0, 0, 0, 0, Size.Empty, CopyPixelOperation.MergeCopy));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.CopyFromScreen(Point.Empty, Point.Empty, Size.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.CopyFromScreen(Point.Empty, Point.Empty, Size.Empty, CopyPixelOperation.MergeCopy));
    }

    public static IEnumerable<TheoryDataRow<CoordinateSpace, CoordinateSpace, Point[], Point[]>> TransformPoints_TestData()
    {
        yield return new(
            CoordinateSpace.Device,
            CoordinateSpace.Page,
            new Point[] { new(1, 1), new(2, 2) },
            new Point[] { new(1, 1), new(2, 2) }
        );

        yield return new(
           CoordinateSpace.Device,
            CoordinateSpace.World,
            new Point[] { new(1, 1), new(2, 2) },
            new Point[] { new(9, 12), new(13, 18) }
        );

        yield return new(
            CoordinateSpace.Page,
            CoordinateSpace.Device,
            new Point[] { new(1, 1), new(2, 2) },
            new Point[] { new(1, 1), new(2, 2) }
        );

        yield return new(
            CoordinateSpace.Page,
            CoordinateSpace.World,
            new Point[] { new(1, 1), new(2, 2) },
            new Point[] { new(9, 12), new(13, 18) }
        );

        yield return new(
            CoordinateSpace.World,
            CoordinateSpace.Device,
            new Point[] { new(1, 1), new(2, 2) },
            new Point[] { new(1, -1), new(0, -1) }
        );

        yield return new(
            CoordinateSpace.World,
            CoordinateSpace.Page,
            new Point[] { new(1, 1), new(2, 2) },
            new Point[] { new(1, -1), new(0, -1) }
        );
    }

    [Theory]
    [MemberData(nameof(TransformPoints_TestData))]
    public void TransformPoints_Points_Success(CoordinateSpace destSpace, CoordinateSpace srcSpace, Point[] points, Point[] expected)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix transform = new(1, 2, 3, 4, 5, 6);
        graphics.PageScale = 10;
        graphics.Transform = transform;

        graphics.TransformPoints(destSpace, srcSpace, points);
        Assert.Equal(expected, points);
    }

    public static IEnumerable<TheoryDataRow<CoordinateSpace, CoordinateSpace, PointF[], PointF[]>> TransformPointFs_TestData()
    {
        yield return new(
            CoordinateSpace.Device,
            CoordinateSpace.Page,
            new PointF[] { new Point(1, 1), new Point(2, 2) },
            new PointF[] { new Point(1, 1), new Point(2, 2) }
        );

        yield return new(
           CoordinateSpace.Device,
            CoordinateSpace.World,
            new PointF[] { new Point(1, 1), new Point(2, 2) },
            new PointF[] { new Point(9, 12), new Point(13, 18) }
        );

        yield return new(
            CoordinateSpace.Page,
            CoordinateSpace.Device,
            new PointF[] { new Point(1, 1), new Point(2, 2) },
            new PointF[] { new Point(1, 1), new Point(2, 2) }
        );

        yield return new(
            CoordinateSpace.Page,
            CoordinateSpace.World,
            new PointF[] { new Point(1, 1), new Point(2, 2) },
            new PointF[] { new Point(9, 12), new Point(13, 18) }
        );

        yield return new(
            CoordinateSpace.World,
            CoordinateSpace.Device,
            new PointF[] { new Point(1, 1), new Point(2, 2) },
            new PointF[] { new(0.5f, -1.5f), new Point(0, -1) }
        );

        yield return new(
            CoordinateSpace.World,
            CoordinateSpace.Page,
            new PointF[] { new Point(1, 1), new Point(2, 2) },
            new PointF[] { new(0.5f, -1.5f), new Point(0, -1) }
        );
    }

    [Theory]
    [MemberData(nameof(TransformPointFs_TestData))]
    public void TransformPoints_PointFs_Success(CoordinateSpace destSpace, CoordinateSpace srcSpace, PointF[] points, PointF[] expected)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix transform = new(1, 2, 3, 4, 5, 6);
        graphics.PageScale = 10;
        graphics.Transform = transform;

        graphics.TransformPoints(destSpace, srcSpace, points);
        Assert.Equal(expected, points);
    }

    // The world transform maps (x, y) to page (2x + 3, 4y - 5) and a pixel page unit with a page scale of 2
    // doubles page coordinates on the device. All values are exact in single precision so every direction
    // can be checked exactly and mapped back to the original coordinates.
    private static readonly PointF[] s_scaledWorldPointFs = [new(1, 1), new(-2, 0.5f)];
    private static readonly PointF[] s_scaledPagePointFs = [new(5, -1), new(-1, -3)];
    private static readonly PointF[] s_scaledDevicePointFs = [new(10, -2), new(-2, -6)];
    private static readonly Point[] s_scaledWorldPoints = [new(1, 1), new(-2, 2)];
    private static readonly Point[] s_scaledPagePoints = [new(5, -1), new(-1, 3)];
    private static readonly Point[] s_scaledDevicePoints = [new(10, -2), new(-2, 6)];

    private static Graphics CreateScaledPixelPageGraphics(Bitmap image)
    {
        Graphics graphics = Graphics.FromImage(image);
        using Matrix transform = new(2, 0, 0, 4, 3, -5);
        graphics.Transform = transform;
        graphics.PageUnit = GraphicsUnit.Pixel;
        graphics.PageScale = 2;
        return graphics;
    }

    public static IEnumerable<TheoryDataRow<CoordinateSpace, CoordinateSpace, PointF[], PointF[]>> TransformPoints_ScaledPixelPagePointFs_TestData()
    {
        yield return new(CoordinateSpace.Page, CoordinateSpace.World, s_scaledWorldPointFs, s_scaledPagePointFs);
        yield return new(CoordinateSpace.Device, CoordinateSpace.World, s_scaledWorldPointFs, s_scaledDevicePointFs);
        yield return new(CoordinateSpace.Device, CoordinateSpace.Page, s_scaledPagePointFs, s_scaledDevicePointFs);
        yield return new(CoordinateSpace.Page, CoordinateSpace.Device, s_scaledDevicePointFs, s_scaledPagePointFs);
        yield return new(CoordinateSpace.World, CoordinateSpace.Device, s_scaledDevicePointFs, s_scaledWorldPointFs);
        yield return new(CoordinateSpace.World, CoordinateSpace.Page, s_scaledPagePointFs, s_scaledWorldPointFs);
    }

    // Floating-point points are mapped between each pair of spaces using both the world transform and the page
    // scale, and transforming the result back to the source space restores the original points.
    [Theory]
    [MemberData(nameof(TransformPoints_ScaledPixelPagePointFs_TestData))]
    public void TransformPoints_PointFsWithPixelPageScale_MapsAndRoundTrips(CoordinateSpace destSpace, CoordinateSpace srcSpace, PointF[] source, PointF[] expected)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = CreateScaledPixelPageGraphics(image);
        PointF[] points = (PointF[])source.Clone();

        graphics.TransformPoints(destSpace, srcSpace, points);
        Assert.Equal(expected, points);

        graphics.TransformPoints(srcSpace, destSpace, points);
        Assert.Equal(source, points);
    }

    public static IEnumerable<TheoryDataRow<CoordinateSpace, CoordinateSpace, Point[], Point[]>> TransformPoints_ScaledPixelPagePoints_TestData()
    {
        yield return new(CoordinateSpace.Page, CoordinateSpace.World, s_scaledWorldPoints, s_scaledPagePoints);
        yield return new(CoordinateSpace.Device, CoordinateSpace.World, s_scaledWorldPoints, s_scaledDevicePoints);
        yield return new(CoordinateSpace.Device, CoordinateSpace.Page, s_scaledPagePoints, s_scaledDevicePoints);
        yield return new(CoordinateSpace.Page, CoordinateSpace.Device, s_scaledDevicePoints, s_scaledPagePoints);
        yield return new(CoordinateSpace.World, CoordinateSpace.Device, s_scaledDevicePoints, s_scaledWorldPoints);
        yield return new(CoordinateSpace.World, CoordinateSpace.Page, s_scaledPagePoints, s_scaledWorldPoints);
    }

    // Integer points whose mapped coordinates are whole numbers are mapped between each pair of spaces using both
    // the world transform and the page scale, and transforming the result back restores the original points.
    [Theory]
    [MemberData(nameof(TransformPoints_ScaledPixelPagePoints_TestData))]
    public void TransformPoints_PointsWithPixelPageScale_MapsAndRoundTrips(CoordinateSpace destSpace, CoordinateSpace srcSpace, Point[] source, Point[] expected)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = CreateScaledPixelPageGraphics(image);
        Point[] points = (Point[])source.Clone();

        graphics.TransformPoints(destSpace, srcSpace, points);
        Assert.Equal(expected, points);

        graphics.TransformPoints(srcSpace, destSpace, points);
        Assert.Equal(source, points);
    }

    // A quarter scale produces coordinates at and around half-way values. Integer points are rounded to the
    // nearest whole number with exact halves rounded toward positive infinity, while floating-point points
    // keep the unrounded results.
    [Fact]
    public void TransformPoints_FractionalResults_RoundsIntegerPointsOnly()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix transform = new(0.25f, 0, 0, 0.25f, 0, 0);
        graphics.Transform = transform;
        graphics.PageUnit = GraphicsUnit.Pixel;

        Point[] points = [new(1, -1), new(2, -2), new(3, -3), new(6, -6), new(10, -10)];
        graphics.TransformPoints(CoordinateSpace.Device, CoordinateSpace.World, points);
        Assert.Equal([new(0, 0), new(1, 0), new(1, -1), new(2, -1), new(3, -2)], points);

        PointF[] pointFs = [new(1, -1), new(2, -2), new(3, -3), new(6, -6), new(10, -10)];
        graphics.TransformPoints(CoordinateSpace.Device, CoordinateSpace.World, pointFs);
        Assert.Equal([new(0.25f, -0.25f), new(0.5f, -0.5f), new(0.75f, -0.75f), new(1.5f, -1.5f), new(2.5f, -2.5f)], pointFs);
    }

    // Coordinates far outside the bitmap bounds and beyond the 24-bit single-precision mantissa, but still exactly
    // representable and well inside the integer range, are translated without clamping or loss and map back to
    // the original values.
    [Fact]
    public void TransformPoints_LargeMagnitudeCoordinates_MapsExactly()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix transform = new(1, 0, 0, 1, -128, 128);
        graphics.Transform = transform;
        graphics.PageUnit = GraphicsUnit.Pixel;

        Point[] source = [new(1 << 24, -(1 << 24)), new(1 << 29, -(1 << 29))];
        Point[] points = (Point[])source.Clone();
        graphics.TransformPoints(CoordinateSpace.Device, CoordinateSpace.World, points);
        Assert.Equal([new((1 << 24) - 128, -(1 << 24) + 128), new((1 << 29) - 128, -(1 << 29) + 128)], points);
        graphics.TransformPoints(CoordinateSpace.World, CoordinateSpace.Device, points);
        Assert.Equal(source, points);

        PointF[] sourceFs = [new(1 << 24, -(1 << 24)), new(1 << 29, -(1 << 29))];
        PointF[] pointFs = (PointF[])sourceFs.Clone();
        graphics.TransformPoints(CoordinateSpace.Device, CoordinateSpace.World, pointFs);
        Assert.Equal([new((1 << 24) - 128, -(1 << 24) + 128), new((1 << 29) - 128, -(1 << 29) + 128)], pointFs);
        graphics.TransformPoints(CoordinateSpace.World, CoordinateSpace.Device, pointFs);
        Assert.Equal(sourceFs, pointFs);
    }

#if NET9_0_OR_GREATER
    // The span overloads transform the points in place within the span only. Elements of the backing array
    // before and after the span are left untouched, and transforming back restores the original points.
    [Fact]
    public void TransformPoints_SpanOfLargerBuffer_TransformsOnlySpanElements()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = CreateScaledPixelPageGraphics(image);

        Point guardBefore = new(-7, 7);
        Point guardAfter = new(9, -9);
        Point[] buffer = [guardBefore, .. s_scaledWorldPoints, guardAfter];
        ReadOnlySpan<Point> span = buffer.AsSpan(1, s_scaledWorldPoints.Length);
        graphics.TransformPoints(CoordinateSpace.Device, CoordinateSpace.World, span);
        Assert.Equal([guardBefore, .. s_scaledDevicePoints, guardAfter], buffer);
        graphics.TransformPoints(CoordinateSpace.World, CoordinateSpace.Device, span);
        Assert.Equal([guardBefore, .. s_scaledWorldPoints, guardAfter], buffer);

        PointF guardBeforeF = new(-7.5f, 7.5f);
        PointF guardAfterF = new(9.5f, -9.5f);
        PointF[] bufferFs = [guardBeforeF, .. s_scaledWorldPointFs, guardAfterF];
        ReadOnlySpan<PointF> spanFs = bufferFs.AsSpan(1, s_scaledWorldPointFs.Length);
        graphics.TransformPoints(CoordinateSpace.Device, CoordinateSpace.World, spanFs);
        Assert.Equal([guardBeforeF, .. s_scaledDevicePointFs, guardAfterF], bufferFs);
        graphics.TransformPoints(CoordinateSpace.World, CoordinateSpace.Device, spanFs);
        Assert.Equal([guardBeforeF, .. s_scaledWorldPointFs, guardAfterF], bufferFs);
    }

    // Empty spans are rejected by the span overloads, both with no backing storage and as an empty slice of a
    // non-empty buffer, and the buffer is left unchanged.
    [Fact]
    public void TransformPoints_EmptySpan_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = CreateScaledPixelPageGraphics(image);

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TransformPoints(CoordinateSpace.Device, CoordinateSpace.World, ReadOnlySpan<Point>.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TransformPoints(CoordinateSpace.Device, CoordinateSpace.World, ReadOnlySpan<PointF>.Empty));

        Point[] buffer = [new(1, 1), new(2, 2), new(3, 3)];
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TransformPoints(CoordinateSpace.Device, CoordinateSpace.World, (ReadOnlySpan<Point>)buffer.AsSpan(1, 0)));
        Assert.Equal([new(1, 1), new(2, 2), new(3, 3)], buffer);

        PointF[] bufferFs = [new(1, 1), new(2, 2), new(3, 3)];
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TransformPoints(CoordinateSpace.Device, CoordinateSpace.World, (ReadOnlySpan<PointF>)bufferFs.AsSpan(1, 0)));
        Assert.Equal([new(1, 1), new(2, 2), new(3, 3)], bufferFs);
    }
#endif

    // Transforming between a space and itself leaves the points untouched, even though the world transform and the
    // page scale are not identities.
    [Theory]
    [InlineData(CoordinateSpace.Device)]
    [InlineData(CoordinateSpace.World)]
    [InlineData(CoordinateSpace.Page)]
    public void TransformPoints_PointsAndSameCoordinateSpace_DoesNothing(CoordinateSpace space)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = CreateScaledPixelPageGraphics(image);

        Point[] points = [new(1, 1), new(-7, 3)];
        graphics.TransformPoints(space, space, points);
        Assert.Equal([new(1, 1), new(-7, 3)], points);
    }

    // Floating-point points transformed between a space and itself keep their exact fractional values.
    [Theory]
    [InlineData(CoordinateSpace.Device)]
    [InlineData(CoordinateSpace.World)]
    [InlineData(CoordinateSpace.Page)]
    public void TransformPoints_PointFsAndSameCoordinateSpace_DoesNothing(CoordinateSpace space)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = CreateScaledPixelPageGraphics(image);

        PointF[] points = [new(1, 1), new(-7.25f, 3.5f)];
        graphics.TransformPoints(space, space, points);
        Assert.Equal([new(1, 1), new(-7.25f, 3.5f)], points);
    }

    public static TheoryData<CoordinateSpace> TransformPoints_UndefinedSpace_TestData() =>
    [
        CoordinateSpace.World - 1,
        CoordinateSpace.Device + 1,
        (CoordinateSpace)int.MinValue,
        (CoordinateSpace)int.MaxValue
    ];

    // An undefined destination space is rejected for every valid source space, and the points are left unchanged.
    [Theory]
    [MemberData(nameof(TransformPoints_UndefinedSpace_TestData))]
    public void TransformPoints_InvalidDestSpace_ThrowsArgumentException(CoordinateSpace destSpace)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = CreateScaledPixelPageGraphics(image);

        foreach (CoordinateSpace srcSpace in Enum.GetValues<CoordinateSpace>())
        {
            Point[] points = [new(1, 1)];
            AssertExtensions.Throws<ArgumentException>(null, () => graphics.TransformPoints(destSpace, srcSpace, points));
            Assert.Equal([new(1, 1)], points);

            PointF[] pointFs = [new(1.5f, 1.5f)];
            AssertExtensions.Throws<ArgumentException>(null, () => graphics.TransformPoints(destSpace, srcSpace, pointFs));
            Assert.Equal([new(1.5f, 1.5f)], pointFs);
        }
    }

    // An undefined source space is rejected for every valid destination space, and the points are left unchanged.
    [Theory]
    [MemberData(nameof(TransformPoints_UndefinedSpace_TestData))]
    public void TransformPoints_InvalidSourceSpace_ThrowsArgumentException(CoordinateSpace srcSpace)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = CreateScaledPixelPageGraphics(image);

        foreach (CoordinateSpace destSpace in Enum.GetValues<CoordinateSpace>())
        {
            Point[] points = [new(1, 1)];
            AssertExtensions.Throws<ArgumentException>(null, () => graphics.TransformPoints(destSpace, srcSpace, points));
            Assert.Equal([new(1, 1)], points);

            PointF[] pointFs = [new(1.5f, 1.5f)];
            AssertExtensions.Throws<ArgumentException>(null, () => graphics.TransformPoints(destSpace, srcSpace, pointFs));
            Assert.Equal([new(1.5f, 1.5f)], pointFs);
        }
    }

    // Two different undefined spaces are rejected rather than treated as the same space, and the points are left
    // unchanged.
    [Theory]
    [InlineData(-1, 3)]
    [InlineData(3, -1)]
    [InlineData(int.MinValue, int.MaxValue)]
    public void TransformPoints_DifferentUndefinedSpaces_ThrowsArgumentException(int destSpace, int srcSpace)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = CreateScaledPixelPageGraphics(image);

        Point[] points = [new(1, 1)];
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TransformPoints((CoordinateSpace)destSpace, (CoordinateSpace)srcSpace, points));
        Assert.Equal([new(1, 1)], points);

        PointF[] pointFs = [new(1.5f, 1.5f)];
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TransformPoints((CoordinateSpace)destSpace, (CoordinateSpace)srcSpace, pointFs));
        Assert.Equal([new(1.5f, 1.5f)], pointFs);
    }

    // When the destination and source spaces are the same, GDI+ returns before validating them, so even an
    // undefined space is accepted as long as it is used for both, and the points are left unchanged.
    [Theory]
    [MemberData(nameof(TransformPoints_UndefinedSpace_TestData))]
    public void TransformPoints_SameUndefinedSpace_DoesNothing(CoordinateSpace space)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = CreateScaledPixelPageGraphics(image);

        Point[] points = [new(1, 1), new(-7, 3)];
        graphics.TransformPoints(space, space, points);
        Assert.Equal([new(1, 1), new(-7, 3)], points);

        PointF[] pointFs = [new(1, 1), new(-7.25f, 3.5f)];
        graphics.TransformPoints(space, space, pointFs);
        Assert.Equal([new(1, 1), new(-7.25f, 3.5f)], pointFs);
    }

    [Fact]
    public void TransformPoints_NullPoints_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentNullException>("pts", () => graphics.TransformPoints(CoordinateSpace.Page, CoordinateSpace.Page, (Point[])null));
        AssertExtensions.Throws<ArgumentNullException>("pts", () => graphics.TransformPoints(CoordinateSpace.Page, CoordinateSpace.Page, (PointF[])null));
    }

    [Fact]
    public void TransformPoints_EmptyPoints_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TransformPoints(CoordinateSpace.Page, CoordinateSpace.Page, Array.Empty<Point>()));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TransformPoints(CoordinateSpace.Page, CoordinateSpace.Page, Array.Empty<PointF>()));
    }

    [Fact]
    public void TransformPoints_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.TransformPoints(CoordinateSpace.Page, CoordinateSpace.Page, [Point.Empty]));
            Assert.Throws<InvalidOperationException>(() => graphics.TransformPoints(CoordinateSpace.Page, CoordinateSpace.Page, [PointF.Empty]));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void TransformPoints_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TransformPoints(CoordinateSpace.Page, CoordinateSpace.Page, [Point.Empty]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TransformPoints(CoordinateSpace.Page, CoordinateSpace.Page, [PointF.Empty]));
    }

    public static IEnumerable<TheoryDataRow<PixelFormat, Color, Color>> GetNearestColor_TestData()
    {
        yield return new(PixelFormat.Format32bppArgb, Color.Red, Color.FromArgb(Color.Red.ToArgb()));
        yield return new(PixelFormat.Format16bppRgb555, Color.Red, Color.FromArgb(255, 248, 0, 0));

        // Opaque channel values just below and at a 5-bit step stay exact on full-depth targets.
        yield return new(PixelFormat.Format32bppArgb, Color.FromArgb(255, 7, 8, 247), Color.FromArgb(255, 7, 8, 247));
        yield return new(PixelFormat.Format24bppRgb, Color.FromArgb(255, 7, 8, 247), Color.FromArgb(255, 7, 8, 247));

        // A 5-bit-per-channel target drops the low three bits of every channel.
        yield return new(PixelFormat.Format16bppRgb555, Color.FromArgb(255, 7, 8, 247), Color.FromArgb(255, 0, 8, 240));

        // A 565 target keeps six bits of green, so green 4 survives while red and blue still drop three bits.
        yield return new(PixelFormat.Format16bppRgb565, Color.FromArgb(255, 7, 4, 8), Color.FromArgb(255, 0, 4, 8));
        yield return new(PixelFormat.Format16bppRgb565, Color.FromArgb(255, 8, 255, 7), Color.FromArgb(255, 8, 252, 0));
    }

    [Theory]
    [MemberData(nameof(GetNearestColor_TestData))]
    public void GetNearestColor_Color_ReturnsExpected(PixelFormat pixelFormat, Color color, Color expected)
    {
        // The nearest color is approximated against the bit depth of the image the Graphics draws to.
        using Bitmap image = new(10, 10, pixelFormat);
        using Graphics graphics = Graphics.FromImage(image);
        Assert.Equal(expected, graphics.GetNearestColor(color));
    }

    [Fact]
    public void GetNearestColor_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.GetNearestColor(Color.Red));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void GetNearestColor_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.GetNearestColor(Color.Red));
    }

    [Fact]
    public void GetHalftonePalette_InvokeMultipleTimes_ReturnsSameSharedReadablePalette()
    {
        // The halftone palette is a shared, process-wide handle owned by System.Drawing. Every call returns the
        // same handle, it is not tied to any Graphics instance, and callers may read it but must never delete it.
        IntPtr palette = Graphics.GetHalftonePalette();
        Assert.NotEqual(IntPtr.Zero, palette);

        using (Bitmap image = new(10, 10))
        {
            Graphics.FromImage(image).Dispose();
        }

        Assert.Equal(palette, Graphics.GetHalftonePalette());

        Span<PALETTEENTRY> first = new PALETTEENTRY[256];
        Span<PALETTEENTRY> second = new PALETTEENTRY[256];
        uint firstCount = PInvokeCore.GetPaletteEntries((HPALETTE)palette, first);
        uint secondCount = PInvokeCore.GetPaletteEntries((HPALETTE)palette, second);

        Assert.NotEqual(0u, firstCount);
        Assert.Equal(firstCount, secondCount);
        for (int i = 0; i < firstCount; i++)
        {
            Assert.Equal(first[i].peRed, second[i].peRed);
            Assert.Equal(first[i].peGreen, second[i].peGreen);
            Assert.Equal(first[i].peBlue, second[i].peBlue);
            Assert.Equal(first[i].peFlags, second[i].peFlags);
        }
    }

    [Fact]
    public void DrawArc_NullPen_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawArc(null, new Rectangle(0, 0, 1, 1), 0, 90));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawArc(null, 0, 0, 1, 1, 0, 90));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawArc(null, new RectangleF(0, 0, 1, 1), 0, 90));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawArc(null, 0f, 0f, 1f, 1f, 0, 90));
    }

    [Fact]
    public void DrawArc_DisposedPen_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Pen pen = new(Color.Red);
        pen.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, new Rectangle(0, 0, 1, 1), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, 0, 0, 1, 1, 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, new RectangleF(0, 0, 1, 1), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, 0f, 0f, 1f, 1f, 0, 90));
    }

    [Fact]
    public void DrawArc_ZeroWidth_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, new Rectangle(0, 0, 0, 1), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, 0, 0, 0, 1, 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, new RectangleF(0, 0, 0, 1), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, 0f, 0f, 0f, 1f, 0, 90));
    }

    [Fact]
    public void DrawArc_ZeroHeight_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, new Rectangle(0, 0, 1, 0), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, 0, 0, 1, 0, 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, new RectangleF(0, 0, 1, 0), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, 0f, 0f, 1f, 0f, 0, 90));
    }

    [Fact]
    public void DrawArc_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.DrawArc(pen, new Rectangle(0, 0, 1, 1), 0, 90));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawArc(pen, 0, 0, 1, 1, 0, 90));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawArc(pen, new RectangleF(0, 0, 1, 1), 0, 90));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawArc(pen, 0f, 0f, 1f, 1f, 0, 90));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void DrawArc_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Pen pen = new(Color.Red);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, new Rectangle(0, 0, 1, 1), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, 0, 0, 1, 1, 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, new RectangleF(0, 0, 1, 1), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawArc(pen, 0f, 0f, 1f, 1f, 0, 90));
    }

    [Fact]
    public void DrawRectangle_NullPen_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawRectangle(null, new Rectangle(0, 0, 1, 1)));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawRectangle(null, 0, 0, 1, 1));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawRectangle(null, 0f, 0f, 1f, 1f));
    }

    [Fact]
    public void DrawRectangle_DisposedPen_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Pen pen = new(Color.Red);
        pen.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawRectangle(pen, new Rectangle(0, 0, 1, 1)));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawRectangle(pen, 0, 0, 1, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawRectangle(pen, 0f, 0f, 1f, 1f));
    }

    [Fact]
    public void DrawRectangle_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.DrawRectangle(pen, new Rectangle(0, 0, 1, 1)));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawRectangle(pen, 0, 0, 1, 1));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawRectangle(pen, 0f, 0f, 1f, 1f));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void DrawRectangle_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Pen pen = new(Color.Red);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawRectangle(pen, new Rectangle(0, 0, 1, 1)));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawRectangle(pen, 0, 0, 1, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawRectangle(pen, 0f, 0f, 1f, 1f));
    }

    [Fact]
    public void DrawRectangles_NullPen_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawRectangles(null, new Rectangle[2]));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawRectangles(null, new RectangleF[2]));
    }

    [Fact]
    public void DrawRectangles_DisposedPen_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Pen pen = new(Color.Red);
        pen.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawRectangles(pen, new Rectangle[2]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawRectangles(pen, new RectangleF[2]));
    }

    [Fact]
    public void DrawRectangles_NullRectangles_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentNullException>("rects", () => graphics.DrawRectangles(pen, (Rectangle[])null));
        AssertExtensions.Throws<ArgumentNullException>("rects", () => graphics.DrawRectangles(pen, (RectangleF[])null));
    }

    [Fact]
    public void DrawRectangles_EmptyRectangles_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawRectangles(pen, Array.Empty<Rectangle>()));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawRectangles(pen, Array.Empty<RectangleF>()));
    }

    [Fact]
    public void DrawRectangles_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.DrawRectangles(pen, new Rectangle[2]));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawRectangles(pen, new RectangleF[2]));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void DrawRectangles_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Pen pen = new(Color.Red);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawRectangles(pen, new Rectangle[2]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawRectangles(pen, new RectangleF[2]));
    }

    [Fact]
    public void DrawEllipse_NullPen_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawEllipse(null, new Rectangle(0, 0, 1, 1)));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawEllipse(null, 0, 0, 1, 1));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawEllipse(null, new RectangleF(0, 0, 1, 1)));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawEllipse(null, 0f, 0f, 1f, 1f));
    }

    [Fact]
    public void DrawEllipse_DisposedPen_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Pen pen = new(Color.Red);
        pen.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawEllipse(pen, new Rectangle(0, 0, 1, 1)));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawEllipse(pen, 0, 0, 1, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawEllipse(pen, new RectangleF(0, 0, 1, 1)));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawEllipse(pen, 0f, 0f, 1f, 1f));
    }

    [Fact]
    public void DrawEllipse_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.DrawEllipse(pen, new Rectangle(0, 0, 1, 1)));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawEllipse(pen, 0, 0, 1, 1));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawEllipse(pen, new RectangleF(0, 0, 1, 1)));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawEllipse(pen, 0f, 0f, 1f, 1f));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void DrawEllipse_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Pen pen = new(Color.Red);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawEllipse(pen, new Rectangle(0, 0, 1, 1)));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawEllipse(pen, 0, 0, 1, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawEllipse(pen, new RectangleF(0, 0, 1, 1)));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawEllipse(pen, 0f, 0f, 1f, 1f));
    }

    [Fact]
    public void DrawPie_NullPen_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawPie(null, new Rectangle(0, 0, 1, 1), 0, 90));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawPie(null, 0, 0, 1, 1, 0, 90));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawPie(null, new RectangleF(0, 0, 1, 1), 0, 90));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawPie(null, 0f, 0f, 1f, 1f, 0, 90));
    }

    [Fact]
    public void DrawPie_DisposedPen_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Pen pen = new(Color.Red);
        pen.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, new Rectangle(0, 0, 1, 1), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, 0, 0, 1, 1, 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, new RectangleF(0, 0, 1, 1), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, 0f, 0f, 1f, 1f, 0, 90));
    }

    [Fact]
    public void DrawPie_ZeroWidth_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, new Rectangle(0, 0, 0, 1), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, 0, 0, 0, 1, 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, new RectangleF(0, 0, 0, 1), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, 0f, 0f, 0f, 1f, 0, 90));
    }

    [Fact]
    public void DrawPie_ZeroHeight_ThrowsArgumentException()
    {
        // Scenario: every DrawPie overload rejects a zero-height ellipse.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, new Rectangle(0, 0, 1, 0), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, 0, 0, 1, 0, 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, new RectangleF(0, 0, 1, 0), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, 0f, 0f, 1f, 0f, 0, 90));
    }

    [Fact]
    public void DrawPie_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.DrawPie(pen, new Rectangle(0, 0, 1, 1), 0, 90));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawPie(pen, 0, 0, 1, 1, 0, 90));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawPie(pen, new RectangleF(0, 0, 1, 1), 0, 90));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawPie(pen, 0f, 0f, 1f, 1f, 0, 90));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void DrawPie_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Pen pen = new(Color.Red);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, new Rectangle(0, 0, 1, 1), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, 0, 0, 1, 1, 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, new RectangleF(0, 0, 1, 1), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPie(pen, 0f, 0f, 1f, 1f, 0, 90));
    }

    [Fact]
    public void DrawPolygon_NullPen_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawPolygon(null, new Point[2]));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawPolygon(null, new PointF[2]));
    }

    [Fact]
    public void DrawPolygon_DisposedPen_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Pen pen = new(Color.Red);
        pen.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPolygon(pen, new Point[2]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPolygon(pen, new PointF[2]));
    }

    [Fact]
    public void DrawPolygon_NullPoints_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.DrawPolygon(pen, (Point[])null));
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.DrawPolygon(pen, (PointF[])null));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void DrawPolygon_InvalidPointsLength_ThrowsArgumentException(int length)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPolygon(pen, new Point[length]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPolygon(pen, new PointF[length]));
    }

    [Fact]
    public void DrawPolygon_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.DrawPolygon(pen, new Point[2]));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawPolygon(pen, new PointF[2]));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void DrawPolygon_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Pen pen = new(Color.Red);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPolygon(pen, new Point[2]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPolygon(pen, new PointF[2]));
    }

    [Fact]
    public void DrawPath_NullPen_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using GraphicsPath graphicsPath = new();
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawPath(null, graphicsPath));
    }

    [Fact]
    public void DrawPath_DisposedPen_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using GraphicsPath graphicsPath = new();
        Pen pen = new(Color.Red);
        pen.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPath(pen, graphicsPath));
    }

    [Fact]
    public void DrawPath_NullPath_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentNullException>("path", () => graphics.DrawPath(pen, null));
    }

    [Fact]
    public void DrawPath_DisposedPath_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        GraphicsPath graphicsPath = new();
        graphicsPath.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPath(pen, graphicsPath));
    }

    [Fact]
    public void DrawPath_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        using GraphicsPath graphicsPath = new();
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.DrawPath(pen, graphicsPath));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void DrawPath_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Pen pen = new(Color.Red);
        using GraphicsPath graphicsPath = new();
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawPath(pen, graphicsPath));
    }

    [Fact]
    public void DrawCurve_NullPen_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawCurve(null, new Point[2]));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawCurve(null, new PointF[2]));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawCurve(null, new Point[2], 1));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawCurve(null, new PointF[2], 1));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawCurve(null, new PointF[2], 0, 2));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawCurve(null, new Point[2], 0, 2, 1));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawCurve(null, new PointF[2], 0, 2, 1));
    }

    [Fact]
    public void DrawCurve_DisposedPen_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Pen pen = new(Color.Red);
        pen.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new Point[2]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new PointF[2]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new Point[2], 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new PointF[2], 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new PointF[2], 0, 2));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new Point[2], 0, 2, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new PointF[2], 0, 2, 1));
    }

    [Fact]
    public void DrawCurve_NullPoints_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.DrawCurve(pen, (Point[])null));
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.DrawCurve(pen, (PointF[])null));
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.DrawCurve(pen, (Point[])null, 1));
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.DrawCurve(pen, (PointF[])null, 1));
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.DrawCurve(pen, null, 0, 2));
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.DrawCurve(pen, (Point[])null, 0, 2, 1));
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.DrawCurve(pen, (PointF[])null, 0, 2, 1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void DrawCurve_InvalidPointsLength_ThrowsArgumentException(int length)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new Point[length]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new PointF[length]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new Point[length], 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new PointF[length], 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new PointF[length], 0, length));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new Point[length], 0, length, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new PointF[length], 0, length, 1));
#if NET9_0_OR_GREATER
        // An open curve needs at least two points, whether they are passed as an array or a span.
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, (ReadOnlySpan<Point>)new Point[length]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, (ReadOnlySpan<PointF>)new PointF[length]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, (ReadOnlySpan<Point>)new Point[length], 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, (ReadOnlySpan<PointF>)new PointF[length], 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, (ReadOnlySpan<PointF>)new PointF[length], 0, length));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, (ReadOnlySpan<Point>)new Point[length], 0, length, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, (ReadOnlySpan<PointF>)new PointF[length], 0, length, 1));
#endif
    }

    // A range is valid only when offset >= 0, numberOfSegments >= 1 and offset + numberOfSegments < length.
    // The rows include each limit exceeded by exactly one.
    [Theory]
    [InlineData(4, -1, 4)]
    [InlineData(4, 0, -1)]
    [InlineData(4, 4, 0)]
    [InlineData(4, 0, 5)]
    [InlineData(4, 3, 2)]
    [InlineData(4, 0, 4)]
    [InlineData(4, 1, 3)]
    [InlineData(4, 3, 1)]
    [InlineData(4, 1, 0)]
    [InlineData(4, -1, 1)]
    [InlineData(2, 1, 1)]
    public void DrawCurve_InvalidOffsetCount_ThrowsArgumentException(int length, int offset, int numberOfSegments)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new PointF[length], offset, numberOfSegments));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new Point[length], offset, numberOfSegments, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new PointF[length], offset, numberOfSegments, 1));
#if NET9_0_OR_GREATER
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, (ReadOnlySpan<PointF>)new PointF[length], offset, numberOfSegments));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, (ReadOnlySpan<Point>)new Point[length], offset, numberOfSegments, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, (ReadOnlySpan<PointF>)new PointF[length], offset, numberOfSegments, 1));
#endif
    }

    [Fact]
    public void DrawCurve_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.DrawCurve(pen, new Point[2]));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawCurve(pen, new PointF[2]));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawCurve(pen, new Point[2], 1));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawCurve(pen, new PointF[2], 1));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawCurve(pen, new PointF[2], 0, 2));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawCurve(pen, new Point[2], 0, 2, 1));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawCurve(pen, new PointF[2], 0, 2, 1));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void DrawCurve_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Pen pen = new(Color.Red);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new Point[2]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new PointF[2]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new Point[2], 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new PointF[2], 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new PointF[2], 0, 2));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new Point[2], 0, 2, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawCurve(pen, new PointF[2], 0, 2, 1));
    }

    [Fact]
    public void DrawClosedCurve_NullPen_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawClosedCurve(null, new Point[3]));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawClosedCurve(null, new Point[3], 1, FillMode.Winding));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawClosedCurve(null, new PointF[3]));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawClosedCurve(null, new PointF[3], 1, FillMode.Winding));
    }

    [Fact]
    public void DrawClosedCurve_DisposedPen_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Pen pen = new(Color.Red);
        pen.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawClosedCurve(pen, new Point[3]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawClosedCurve(pen, new Point[3], 1, FillMode.Winding));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawClosedCurve(pen, new PointF[3]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawClosedCurve(pen, new PointF[3], 1, FillMode.Winding));
    }

    [Fact]
    public void DrawClosedCurve_NullPoints_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.DrawClosedCurve(pen, (Point[])null));
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.DrawClosedCurve(pen, (Point[])null, 1, FillMode.Winding));
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.DrawClosedCurve(pen, (PointF[])null));
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.DrawClosedCurve(pen, (PointF[])null, 1, FillMode.Winding));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void DrawClosedCurve_InvalidPointsLength_ThrowsArgumentException(int length)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawClosedCurve(pen, new Point[length]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawClosedCurve(pen, new Point[length], 1, FillMode.Winding));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawClosedCurve(pen, new PointF[length]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawClosedCurve(pen, new PointF[length], 1, FillMode.Winding));
#if NET9_0_OR_GREATER
        // A closed curve needs at least three points, whether they are passed as an array or a span.
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawClosedCurve(pen, (ReadOnlySpan<Point>)new Point[length]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawClosedCurve(pen, (ReadOnlySpan<Point>)new Point[length], 1, FillMode.Winding));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawClosedCurve(pen, (ReadOnlySpan<PointF>)new PointF[length]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawClosedCurve(pen, (ReadOnlySpan<PointF>)new PointF[length], 1, FillMode.Winding));
#endif
    }

    [Fact]
    public void DrawClosedCurve_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.DrawClosedCurve(pen, new Point[3]));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawClosedCurve(pen, new Point[3], 1, FillMode.Winding));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawClosedCurve(pen, new PointF[3]));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawClosedCurve(pen, new PointF[3], 1, FillMode.Winding));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void DrawClosedCurve_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Pen pen = new(Color.Red);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawClosedCurve(pen, new Point[3]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawClosedCurve(pen, new Point[3], 1, FillMode.Alternate));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawClosedCurve(pen, new PointF[3]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawClosedCurve(pen, new PointF[3], 1, FillMode.Alternate));
    }

    [Fact]
    public void FillPie_NullPen_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillPie(null, new Rectangle(0, 0, 1, 1), 0, 90));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillPie(null, 0, 0, 1, 1, 0, 90));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillPie(null, 0f, 0f, 1f, 1f, 0, 90));
    }

    [Fact]
    public void FillPie_DisposedPen_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        SolidBrush brush = new(Color.Red);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPie(brush, new Rectangle(0, 0, 1, 1), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPie(brush, 0, 0, 1, 1, 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPie(brush, 0f, 0f, 1f, 1f, 0, 90));
    }

    [Fact]
    public void FillPie_ZeroWidth_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush brush = new(Color.Red);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPie(brush, new Rectangle(0, 0, 0, 1), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPie(brush, 0, 0, 0, 1, 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPie(brush, 0f, 0f, 0f, 1f, 0, 90));
    }

    [Fact]
    public void FillPie_ZeroHeight_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush brush = new(Color.Red);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPie(brush, new Rectangle(0, 0, 1, 0), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPie(brush, 0, 0, 1, 0, 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPie(brush, 0f, 0f, 1f, 0f, 0, 90));
    }

    [Fact]
    public void FillPie_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush brush = new(Color.Red);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.FillPie(brush, new Rectangle(0, 0, 1, 1), 0, 90));
            Assert.Throws<InvalidOperationException>(() => graphics.FillPie(brush, 0, 0, 1, 1, 0, 90));
            Assert.Throws<InvalidOperationException>(() => graphics.FillPie(brush, 0f, 0f, 1f, 1f, 0, 90));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void FillPie_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using SolidBrush brush = new(Color.Red);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPie(brush, new Rectangle(0, 0, 1, 1), 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPie(brush, 0, 0, 1, 1, 0, 90));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPie(brush, 0f, 0f, 1f, 1f, 0, 90));
    }

    [Fact]
    public void Clear_Color_Success()
    {
        // Clearing a surface filled with one opaque color must replace every pixel with a different color,
        // so a clear that does nothing cannot pass.
        Color fillColor = Color.FromArgb(Color.Plum.ToArgb());
        Color clearColor = Color.FromArgb(Color.Teal.ToArgb());

        using Bitmap image = new(2, 2);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush brush = new(fillColor);
        graphics.FillRectangle(brush, new Rectangle(0, 0, 2, 2));
        Assert.Equal(fillColor, image.GetPixel(0, 0));

        graphics.Clear(clearColor);
        Helpers.VerifyBitmap(image,
        [
                [clearColor, clearColor],
                [clearColor, clearColor]
        ]);
    }

    public static IEnumerable<TheoryDataRow<CompositingMode, Color>> Clear_NonOpaqueColor_TestData()
    {
        yield return new(CompositingMode.SourceOver, Color.FromArgb(128, 0, 0, 255));
        yield return new(CompositingMode.SourceCopy, Color.FromArgb(128, 0, 0, 255));
        yield return new(CompositingMode.SourceOver, Helpers.EmptyColor);
        yield return new(CompositingMode.SourceCopy, Helpers.EmptyColor);
    }

    [Theory]
    [MemberData(nameof(Clear_NonOpaqueColor_TestData))]
    public void Clear_NonOpaqueColor_ReplacesOpaquePixelsInAnyCompositingMode(CompositingMode mode, Color clearColor)
    {
        // Clearing an opaque surface with a translucent or fully transparent color writes that color as-is,
        // rather than blending it over the existing pixels, whichever compositing mode is selected.
        using Bitmap image = CreateSolidColorBitmap(2, 2, Color.Red);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.CompositingMode = mode;

        graphics.Clear(clearColor);

        Helpers.VerifyBitmap(image,
        [
                [clearColor, clearColor],
                [clearColor, clearColor]
        ]);
    }

    [Fact]
    public void Clear_TransparentColor_ClearsAlphaOfOpaquePixels()
    {
        // Clearing with the named transparent color leaves no visible pixels behind on an opaque surface.
        using Bitmap image = CreateSolidColorBitmap(2, 2, Color.Red);
        using Graphics graphics = Graphics.FromImage(image);

        graphics.Clear(Color.Transparent);

        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                Assert.Equal(0, image.GetPixel(x, y).A);
            }
        }
    }

    [Fact]
    public void Clear_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.Clear(Color.Red));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void Clear_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Pen pen = new(Color.Red);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.Clear(Color.Red));
    }

    [Fact]
    public void DrawString_DefaultFont_Succeeds()
    {
        using Bitmap image = new(50, 50);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.DrawString("Test text", SystemFonts.DefaultFont, Brushes.White, default(Point));
        Helpers.VerifyBitmapNotBlank(image);
    }

    [Fact]
    public void DrawString_CompositingModeSourceCopy_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.CompositingMode = CompositingMode.SourceCopy;

        // GDI+ rejects ClearType text with SourceCopy composition. The hint is set explicitly because what the
        // default hint resolves to can change once any text has been drawn with an explicit hint in the process.
        graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        AssertExtensions.Throws<ArgumentException>(
            null,
            () => graphics.DrawString("Test text", SystemFonts.DefaultFont, Brushes.White, default(Point)));
    }

    private static void VerifyGraphics(Graphics graphics, RectangleF expectedVisibleClipBounds)
    {
        Assert.NotNull(graphics.Clip);
        Assert.Equal(new RectangleF(-4194304, -4194304, 8388608, 8388608), graphics.ClipBounds);
        Assert.Equal(CompositingMode.SourceOver, graphics.CompositingMode);
        Assert.Equal(CompositingQuality.Default, graphics.CompositingQuality);
        Assert.Equal(96, graphics.DpiX);
        Assert.Equal(96, graphics.DpiY);
        Assert.Equal(InterpolationMode.Bilinear, graphics.InterpolationMode);
        Assert.False(graphics.IsClipEmpty);
        Assert.False(graphics.IsVisibleClipEmpty);
        Assert.Equal(1, graphics.PageScale);
        Assert.Equal(GraphicsUnit.Display, graphics.PageUnit);
        Assert.Equal(PixelOffsetMode.Default, graphics.PixelOffsetMode);
        Assert.Equal(Point.Empty, graphics.RenderingOrigin);
        Assert.Equal(SmoothingMode.None, graphics.SmoothingMode);
        Assert.Equal(4, graphics.TextContrast);
        Assert.Equal(TextRenderingHint.SystemDefault, graphics.TextRenderingHint);
        Assert.Equal(new Matrix(), graphics.Transform);
        Assert.Equal(expectedVisibleClipBounds, graphics.VisibleClipBounds);
    }

    [Fact]
    public void IsVisible_AllOverloads_ReturnSameResult()
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);

        // Test points
        Point point = new(10, 10);
        PointF pointF = new(10.5f, 10.5f);
        int x = 10, y = 10;
        float fx = 10.5f, fy = 10.5f;

        // Test rectangles
        Rectangle rect = new(10, 10, 50, 50);
        RectangleF rectF = new(10.5f, 10.5f, 50.5f, 50.5f);
        int width = 50, height = 50;
        float fwidth = 50.5f, fheight = 50.5f;

        // Verify that all overloads return the same result for points
        bool result1 = graphics.IsVisible(x, y);
        bool result2 = graphics.IsVisible(point);
        bool result3 = graphics.IsVisible(fx, fy);
        bool result4 = graphics.IsVisible(pointF);

        // The point lies inside the unclipped 100x100 bitmap, so every overload must report it as visible.
        result1.Should().BeTrue();
        result1.Should().Be(result2);
        result1.Should().Be(result3);
        result1.Should().Be(result4);

        // Verify that all overloads return the same result for rectangles
        bool result5 = graphics.IsVisible(x, y, width, height);
        bool result6 = graphics.IsVisible(rect);
        bool result7 = graphics.IsVisible(fx, fy, fwidth, fheight);
        bool result8 = graphics.IsVisible(rectF);

        // The rectangle overlaps the unclipped bitmap, so every overload must report it as visible.
        result5.Should().BeTrue();
        result5.Should().Be(result6);
        result5.Should().Be(result7);
        result5.Should().Be(result8);
    }

#if NET8_0_OR_GREATER
    [Fact]
    public void DrawCachedBitmap_ThrowsArgumentNullException()
    {
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);

        Assert.Throws<ArgumentNullException>(() => graphics.DrawCachedBitmap(null!, 0, 0));
    }

    [Fact]
    public void DrawCachedBitmap_DisposedBitmap_ThrowsArgumentException()
    {
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        CachedBitmap cachedBitmap = new(bitmap, graphics);
        cachedBitmap.Dispose();

        Assert.Throws<ArgumentException>(() => graphics.DrawCachedBitmap(cachedBitmap, 0, 0));
    }

    [Fact]
    public void DrawCachedBitmap_Simple()
    {
        // Drawing a cached copy onto a compatible target reproduces the source pixels at the requested location.
        using Bitmap source = new(4, 4, PixelFormat.Format32bppArgb);
        using (Graphics sourceGraphics = Graphics.FromImage(source))
        {
            sourceGraphics.Clear(Color.Red);
        }

        using Bitmap target = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(target);
        graphics.Clear(Color.White);
        using CachedBitmap cachedBitmap = new(source, graphics);

        graphics.DrawCachedBitmap(cachedBitmap, 3, 5);
        graphics.Flush();

        VerifyCachedBitmapDrawnAt(target, 3, 5, 4, Color.Red, Color.White);
    }

    [Fact]
    public void DrawCachedBitmap_Translate()
    {
        // A translation on the target graphics is allowed and offsets where the cached copy lands.
        using Bitmap source = new(4, 4, PixelFormat.Format32bppArgb);
        using (Graphics sourceGraphics = Graphics.FromImage(source))
        {
            sourceGraphics.Clear(Color.Red);
        }

        using Bitmap target = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(target);
        graphics.Clear(Color.White);
        using CachedBitmap cachedBitmap = new(source, graphics);
        graphics.TranslateTransform(1.0f, 4.0f);

        graphics.DrawCachedBitmap(cachedBitmap, 2, 1);
        graphics.Flush();

        VerifyCachedBitmapDrawnAt(target, 3, 5, 4, Color.Red, Color.White);
    }

    [Fact]
    public void DrawCachedBitmap_Rotation_ThrowsInvalidOperation()
    {
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.RotateTransform(36.0f);
        using CachedBitmap cachedBitmap = new(bitmap, graphics);

        Assert.Throws<InvalidOperationException>(() => graphics.DrawCachedBitmap(cachedBitmap, 0, 0));
    }

    [Fact]
    public void DrawCachedBitmap_ScaleTransform_ThrowsInvalidOperationAndLeavesTargetUnchanged()
    {
        // Scaling is a non-translation transform on the target, so the draw is rejected and nothing is rendered.
        using Bitmap source = new(4, 4, PixelFormat.Format32bppArgb);
        using (Graphics sourceGraphics = Graphics.FromImage(source))
        {
            sourceGraphics.Clear(Color.Red);
        }

        using Bitmap target = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(target);
        using CachedBitmap cachedBitmap = new(source, graphics);
        graphics.ScaleTransform(2.0f, 2.0f);

        Assert.Throws<InvalidOperationException>(() => graphics.DrawCachedBitmap(cachedBitmap, 0, 0));
        graphics.Flush();

        VerifyBitmapEmpty(target);
    }

    [Fact]
    public void DrawCachedBitmap_MetafileTarget_ThrowsInvalidOperation()
    {
        // A cached copy created for a 32bpp RGB device is compatible with any bitmap target, yet it still cannot be
        // recorded into a metafile because cached bitmaps are device dependent.
        using Bitmap source = new(4, 4, PixelFormat.Format32bppArgb);
        using Bitmap creationDevice = new(1, 1, PixelFormat.Format32bppRgb);
        using Graphics creationGraphics = Graphics.FromImage(creationDevice);
        using CachedBitmap cachedBitmap = new(source, creationGraphics);

        using Bitmap bitmap = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.DrawCachedBitmap(cachedBitmap, 0, 0);

        IntPtr hdc = graphics.GetHdc();
        Metafile metafile;
        try
        {
            metafile = new Metafile(hdc, new Rectangle(0, 0, 10, 10), MetafileFrameUnit.Pixel, EmfType.EmfPlusOnly);
        }
        finally
        {
            graphics.ReleaseHdc(hdc);
        }

        using (metafile)
        using (Graphics recording = Graphics.FromImage(metafile))
        {
            Assert.Throws<InvalidOperationException>(() => recording.DrawCachedBitmap(cachedBitmap, 0, 0));
        }
    }

    [Theory]
    [InlineData(PixelFormat.Format32bppArgb, PixelFormat.Format32bppRgb, PixelFormat.Format16bppRgb555, true)]
    [InlineData(PixelFormat.Format32bppArgb, PixelFormat.Format32bppArgb, PixelFormat.Format16bppRgb555, false)]
    [InlineData(PixelFormat.Format16bppRgb555, PixelFormat.Format32bppRgb, PixelFormat.Format16bppRgb555, true)]
    [InlineData(PixelFormat.Format32bppRgb, PixelFormat.Format32bppRgb, PixelFormat.Format16bppRgb555, true)]
    [InlineData(PixelFormat.Format32bppRgb, PixelFormat.Format32bppArgb, PixelFormat.Format16bppRgb555, false)]
    [InlineData(PixelFormat.Format32bppRgb, PixelFormat.Format16bppRgb555, PixelFormat.Format32bppRgb, false)]
    public void DrawCachedBitmap_CreationDeviceFormat_DeterminesTargetCompatibility(
        PixelFormat imageFormat,
        PixelFormat creationDeviceFormat,
        PixelFormat targetFormat,
        bool shouldSucceed)
    {
        // Compatibility comes from the device of the graphics used to create the cached copy, not from the pixel
        // format of the source image, so the same image succeeds or fails depending only on that device.
        using Bitmap image = new(4, 4, imageFormat);
        using (Graphics imageGraphics = Graphics.FromImage(image))
        {
            imageGraphics.Clear(Color.Red);
        }

        using Bitmap creationDevice = new(1, 1, creationDeviceFormat);
        using Graphics creationGraphics = Graphics.FromImage(creationDevice);
        using CachedBitmap cachedBitmap = new(image, creationGraphics);

        using Bitmap target = new(8, 8, targetFormat);
        using Graphics targetGraphics = Graphics.FromImage(target);
        targetGraphics.Clear(Color.White);

        if (shouldSucceed)
        {
            targetGraphics.DrawCachedBitmap(cachedBitmap, 2, 2);
            targetGraphics.Flush();
            VerifyCachedBitmapDrawnAt(target, 2, 2, 4, Color.Red, Color.White);
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => targetGraphics.DrawCachedBitmap(cachedBitmap, 2, 2));
        }
    }

    private static void VerifyCachedBitmapDrawnAt(Bitmap target, int left, int top, int size, Color color, Color background)
    {
        for (int y = 0; y < target.Height; y++)
        {
            for (int x = 0; x < target.Width; x++)
            {
                bool inside = x >= left && x < left + size && y >= top && y < top + size;
                Assert.Equal((inside ? color : background).ToArgb(), target.GetPixel(x, y).ToArgb());
            }
        }
    }

    [Theory]
    [InlineData(PixelFormat.Format16bppRgb555, PixelFormat.Format32bppRgb, false)]
    [InlineData(PixelFormat.Format32bppRgb, PixelFormat.Format16bppRgb555, true)]
    [InlineData(PixelFormat.Format32bppArgb, PixelFormat.Format16bppRgb555, false)]
    public void DrawCachedBitmap_ColorDepthChange_ThrowsInvalidOperation(
        PixelFormat sourceFormat,
        PixelFormat destinationFormat,
        bool shouldSucceed)
    {
        using Bitmap bitmap = new(10, 10, sourceFormat);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using CachedBitmap cachedBitmap = new(bitmap, graphics);

        using Bitmap bitmap2 = new(10, 10, destinationFormat);
        using Graphics graphics2 = Graphics.FromImage(bitmap2);

        if (shouldSucceed)
        {
            graphics2.DrawCachedBitmap(cachedBitmap, 0, 0);
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => graphics2.DrawCachedBitmap(cachedBitmap, 0, 0));
        }
    }
#endif

    internal static unsafe void VerifyBitmapEmpty(Bitmap bitmap)
    {
        BitmapData data = bitmap.LockBits(default, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            ReadOnlySpan<byte> bytes = new((byte*)data.Scan0, data.Stride * data.Height);
            bytes.IndexOfAnyExcept((byte)0).Should().Be(-1);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    internal static unsafe void VerifyBitmapNotEmpty(Bitmap bitmap)
    {
        BitmapData data = bitmap.LockBits(default, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            ReadOnlySpan<byte> bytes = new((byte*)data.Scan0, data.Stride * data.Height);
            bytes.IndexOfAnyExcept((byte)0).Should().NotBe(-1);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

#if NET9_0_OR_GREATER
    // Draws a rounded outline with the integer overload and checks that the straight edges are stroked
    // along the bounds while the rounded-off corners, the interior and the area outside stay blank.
    [Fact]
    public void Graphics_DrawRoundedRectangle_Integer()
    {
        using Bitmap bitmap = new(64, 48, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.None;
        using Pen pen = new(Color.Red, 1);

        graphics.DrawRoundedRectangle(pen, new Rectangle(10, 10, 40, 30), new Size(12, 12));

        VerifyRoundedRectangleOutline(bitmap);
    }

    // Draws the same rounded outline with the float overload and checks the same stroke and corner witnesses.
    [Fact]
    public void Graphics_DrawRoundedRectangle_Float()
    {
        using Bitmap bitmap = new(64, 48, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.None;
        using Pen pen = new(Color.Red, 1);

        graphics.DrawRoundedRectangle(pen, new RectangleF(10, 10, 40, 30), new SizeF(12, 12));

        VerifyRoundedRectangleOutline(bitmap);
    }

    // The integer overload converts its bounds and radius to floats, so equal integer and float inputs
    // must produce exactly the same non-blank pixels, including asymmetric and non-square corners.
    [Theory]
    [InlineData(10, 10, 40, 30, 12, 12)]
    [InlineData(10, 10, 40, 30, 20, 8)]
    [InlineData(5, 8, 50, 20, 6, 18)]
    [InlineData(10, 10, 30, 30, 30, 30)]
    public void Graphics_DrawRoundedRectangle_IntegerAndFloat_DrawIdenticalOutlines(
        int x, int y, int width, int height, int radiusWidth, int radiusHeight)
    {
        using Bitmap integerBitmap = DrawRoundedRectangleOnBitmap(
            64, 48, (graphics, pen) => graphics.DrawRoundedRectangle(
                pen, new Rectangle(x, y, width, height), new Size(radiusWidth, radiusHeight)));
        using Bitmap floatBitmap = DrawRoundedRectangleOnBitmap(
            64, 48, (graphics, pen) => graphics.DrawRoundedRectangle(
                pen, new RectangleF(x, y, width, height), new SizeF(radiusWidth, radiusHeight)));

        VerifyBitmapNotEmpty(integerBitmap);
        GetInkedPixels(floatBitmap).Should().Equal(GetInkedPixels(integerBitmap));

        // The stroke stays within the requested bounds (allowing one pixel for rasterization).
        Rectangle.FromLTRB(x - 1, y - 1, x + width + 2, y + height + 2)
            .Contains(GetInkBounds(integerBitmap)).Should().BeTrue();
    }

    // A radius of zero in either dimension produces a zero-sized corner arc, which GDI+ rejects. The outline
    // is not replaced by a square-cornered rectangle; the call throws and nothing is drawn.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 8)]
    [InlineData(8, 0)]
    public void Graphics_DrawRoundedRectangle_ZeroRadius_ThrowsArgumentException(int radiusWidth, int radiusHeight)
    {
        using Bitmap bitmap = new(64, 48, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Pen pen = new(Color.Red, 1);

        AssertExtensions.Throws<ArgumentException>(null, () =>
            graphics.DrawRoundedRectangle(pen, new Rectangle(10, 10, 40, 30), new Size(radiusWidth, radiusHeight)));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            graphics.DrawRoundedRectangle(pen, new RectangleF(10, 10, 40, 30), new SizeF(radiusWidth, radiusHeight)));

        VerifyBitmapEmpty(bitmap);
    }

    // A negative radius in either dimension is passed through unchanged as a negative corner arc size; the
    // managed code neither validates nor normalizes it. Whatever GDI+ does with it, the integer and float
    // overloads must agree: either both throw the same exception type or both draw the same pixels.
    [Theory]
    [InlineData(-8, -8)]
    [InlineData(-8, 8)]
    [InlineData(8, -8)]
    public void Graphics_DrawRoundedRectangle_NegativeRadius_IntegerAndFloatAgree(int radiusWidth, int radiusHeight)
    {
        using Bitmap integerBitmap = new(64, 48, PixelFormat.Format32bppArgb);
        using Bitmap floatBitmap = new(64, 48, PixelFormat.Format32bppArgb);
        using Pen pen = new(Color.Red, 1);

        Exception integerException;
        using (Graphics graphics = Graphics.FromImage(integerBitmap))
        {
            graphics.SmoothingMode = SmoothingMode.None;
            integerException = Record.Exception(() => graphics.DrawRoundedRectangle(
                pen, new Rectangle(10, 10, 40, 30), new Size(radiusWidth, radiusHeight)));
        }

        Exception floatException;
        using (Graphics graphics = Graphics.FromImage(floatBitmap))
        {
            graphics.SmoothingMode = SmoothingMode.None;
            floatException = Record.Exception(() => graphics.DrawRoundedRectangle(
                pen, new RectangleF(10, 10, 40, 30), new SizeF(radiusWidth, radiusHeight)));
        }

        (floatException?.GetType()).Should().Be(integerException?.GetType());
        GetInkedPixels(floatBitmap).Should().Equal(GetInkedPixels(integerBitmap));
    }

    // Fractional float bounds and radii are honored rather than truncated to whole pixels.
    [Fact]
    public void Graphics_DrawRoundedRectangle_FractionalFloatValues_AreNotTruncated()
    {
        // An origin offset by three quarters of a pixel moves every straight edge one row or column further
        // than the truncated origin would.
        using Bitmap offset = DrawRoundedRectangleOnBitmap(
            64, 48, (graphics, pen) => graphics.DrawRoundedRectangle(
                pen, new RectangleF(10.75f, 10.75f, 40f, 30f), new SizeF(12f, 12f)));

        HasInk(offset, 25, 11, 35, 11).Should().BeTrue();
        HasInk(offset, 25, 10, 35, 10).Should().BeFalse();
        HasInk(offset, 11, 22, 11, 28).Should().BeTrue();
        HasInk(offset, 10, 22, 10, 28).Should().BeFalse();
        HasInk(offset, 25, 41, 35, 41).Should().BeTrue();
        HasInk(offset, 25, 40, 35, 40).Should().BeFalse();
        HasInk(offset, 51, 22, 51, 28).Should().BeTrue();
        HasInk(offset, 50, 22, 50, 28).Should().BeFalse();

        // A size with three quarters of a pixel extra moves the right and bottom edges one column and row
        // further than the truncated size would, while the left and top edges stay at the origin.
        using Bitmap sized = DrawRoundedRectangleOnBitmap(
            64, 48, (graphics, pen) => graphics.DrawRoundedRectangle(
                pen, new RectangleF(10f, 10f, 40.75f, 30.75f), new SizeF(12f, 12f)));

        HasInk(sized, 25, 10, 35, 10).Should().BeTrue();
        HasInk(sized, 10, 22, 10, 28).Should().BeTrue();
        HasInk(sized, 25, 41, 35, 41).Should().BeTrue();
        HasInk(sized, 25, 40, 35, 40).Should().BeFalse();
        HasInk(sized, 51, 22, 51, 28).Should().BeTrue();
        HasInk(sized, 50, 22, 50, 28).Should().BeFalse();

        // A half-pixel radius would truncate to zero, which is rejected; kept fractional it is a valid corner
        // and the outline is drawn.
        using Bitmap tinyRadius = DrawRoundedRectangleOnBitmap(
            64, 48, (graphics, pen) => graphics.DrawRoundedRectangle(
                pen, new RectangleF(10f, 10f, 40f, 30f), new SizeF(0.5f, 0.5f)));

        HasInk(tinyRadius, 25, 10, 35, 10).Should().BeTrue();
        HasInk(tinyRadius, 25, 40, 35, 40).Should().BeTrue();
        HasInk(tinyRadius, 10, 22, 10, 28).Should().BeTrue();
        HasInk(tinyRadius, 50, 22, 50, 28).Should().BeTrue();
    }

    // A radius larger than the bounds is not clamped. Each corner arc is anchored to its own corner, so the
    // outline still runs straight along every side of the bounds, never leaves the bounds, and differs from
    // the ellipse drawn when the radius exactly equals the bounds.
    [Fact]
    public void Graphics_DrawRoundedRectangle_RadiusLargerThanBounds_IsNotClamped()
    {
        Rectangle bounds = new(10, 10, 20, 20);
        using Bitmap oversized = DrawRoundedRectangleOnBitmap(
            40, 40, (graphics, pen) => graphics.DrawRoundedRectangle(pen, bounds, new Size(40, 40)));
        using Bitmap fullSize = DrawRoundedRectangleOnBitmap(
            40, 40, (graphics, pen) => graphics.DrawRoundedRectangle(pen, bounds, new Size(20, 20)));

        Rectangle allowed = Rectangle.FromLTRB(9, 9, 32, 32);
        allowed.Contains(GetInkBounds(oversized)).Should().BeTrue();
        allowed.Contains(GetInkBounds(fullSize)).Should().BeTrue();

        // Near the top of the left and right sides, the oversized radius strokes the straight sides of the
        // bounds while the ellipse has already curved inward.
        HasInk(oversized, 9, 12, 11, 12).Should().BeTrue();
        HasInk(oversized, 29, 12, 31, 12).Should().BeTrue();
        HasInk(fullSize, 9, 12, 11, 12).Should().BeFalse();
        HasInk(fullSize, 29, 12, 31, 12).Should().BeFalse();

        // The oversized top-right corner arc bows into the bounds, where a plain square outline or a straight
        // chord between the arc's endpoints has no ink.
        HasInk(oversized, 22, 14, 23, 15).Should().BeTrue();
        VerifyBitmapNotEmpty(fullSize);
    }

    // Empty bounds with a positive radius are valid geometry: the four corner arcs are drawn around the
    // rectangle location rather than throwing, and the integer and float overloads agree.
    [Fact]
    public void Graphics_DrawRoundedRectangle_EmptyBounds_DrawsCornerArcsAroundLocation()
    {
        using Bitmap integerBitmap = DrawRoundedRectangleOnBitmap(
            40, 40, (graphics, pen) => graphics.DrawRoundedRectangle(pen, new Rectangle(20, 20, 0, 0), new Size(8, 8)));
        using Bitmap floatBitmap = DrawRoundedRectangleOnBitmap(
            40, 40, (graphics, pen) => graphics.DrawRoundedRectangle(pen, new RectangleF(20, 20, 0, 0), new SizeF(8, 8)));

        HasInk(integerBitmap, 20, 20, 20, 20).Should().BeTrue();

        // Away from the straight connectors through the location and from the chord between its endpoints,
        // a corner arc is still drawn.
        HasInk(integerBitmap, 18, 21, 19, 21).Should().BeTrue();
        Rectangle.FromLTRB(15, 15, 26, 26).Contains(GetInkBounds(integerBitmap)).Should().BeTrue();
        GetInkedPixels(floatBitmap).Should().Equal(GetInkedPixels(integerBitmap));
    }

    // A null pen is rejected with the pen parameter name by both overloads.
    [Fact]
    public void Graphics_DrawRoundedRectangle_NullPen_ThrowsArgumentNullException()
    {
        using Bitmap bitmap = new(64, 48, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);

        AssertExtensions.Throws<ArgumentNullException>("pen", () =>
            graphics.DrawRoundedRectangle(null, new Rectangle(10, 10, 40, 30), new Size(12, 12)));
        AssertExtensions.Throws<ArgumentNullException>("pen", () =>
            graphics.DrawRoundedRectangle(null, new RectangleF(10, 10, 40, 30), new SizeF(12, 12)));

        VerifyBitmapEmpty(bitmap);
    }

    // A disposed pen has no native pen, which GDI+ rejects as an invalid parameter. Nothing is drawn.
    [Fact]
    public void Graphics_DrawRoundedRectangle_DisposedPen_ThrowsArgumentException()
    {
        using Bitmap bitmap = new(64, 48, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Pen pen = new(Color.Red, 1);
        pen.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () =>
            graphics.DrawRoundedRectangle(pen, new Rectangle(10, 10, 40, 30), new Size(12, 12)));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            graphics.DrawRoundedRectangle(pen, new RectangleF(10, 10, 40, 30), new SizeF(12, 12)));

        VerifyBitmapEmpty(bitmap);
    }

    private static Bitmap DrawRoundedRectangleOnBitmap(int width, int height, Action<Graphics, Pen> draw)
    {
        Bitmap bitmap = new(width, height, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.None;
        using Pen pen = new(Color.Red, 1);
        draw(graphics, pen);
        return bitmap;
    }

    // Witnesses for the outline of bounds (10, 10, 40, 30) with a 12 x 12 corner on a 64 x 48 bitmap.
    private static void VerifyRoundedRectangleOutline(Bitmap bitmap)
    {
        // Straight edges are stroked at the middle of each side.
        HasInk(bitmap, 30, 9, 30, 11).Should().BeTrue();
        HasInk(bitmap, 30, 39, 30, 41).Should().BeTrue();
        HasInk(bitmap, 9, 25, 11, 25).Should().BeTrue();
        HasInk(bitmap, 49, 25, 51, 25).Should().BeTrue();

        // The square corners of the bounds are cut off by the rounded corners.
        HasInk(bitmap, 10, 10, 10, 10).Should().BeFalse();
        HasInk(bitmap, 50, 10, 50, 10).Should().BeFalse();
        HasInk(bitmap, 10, 40, 10, 40).Should().BeFalse();
        HasInk(bitmap, 50, 40, 50, 40).Should().BeFalse();

        // Each corner is a curve rather than a straight bevel: the stroke passes through the middle of each
        // corner arc, which a diagonal bevel between the side endpoints would miss.
        HasInk(bitmap, 11, 11, 12, 12).Should().BeTrue();
        HasInk(bitmap, 48, 11, 49, 12).Should().BeTrue();
        HasInk(bitmap, 11, 38, 12, 39).Should().BeTrue();
        HasInk(bitmap, 48, 38, 49, 39).Should().BeTrue();

        // Only the outline is drawn: the interior is not filled and nothing is drawn outside the bounds.
        HasInk(bitmap, 15, 15, 45, 35).Should().BeFalse();
        Rectangle.FromLTRB(9, 9, 52, 42).Contains(GetInkBounds(bitmap)).Should().BeTrue();
    }

    private static bool HasInk(Bitmap bitmap, int left, int top, int right, int bottom)
    {
        for (int y = top; y <= bottom; y++)
        {
            for (int x = left; x <= right; x++)
            {
                if (bitmap.GetPixel(x, y).A != 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static List<Point> GetInkedPixels(Bitmap bitmap)
    {
        List<Point> inked = [];
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).A != 0)
                {
                    inked.Add(new Point(x, y));
                }
            }
        }

        return inked;
    }

    private static Rectangle GetInkBounds(Bitmap bitmap)
    {
        List<Point> inked = GetInkedPixels(bitmap);
        inked.Should().NotBeEmpty();
        return Rectangle.FromLTRB(
            inked.Min(p => p.X),
            inked.Min(p => p.Y),
            inked.Max(p => p.X) + 1,
            inked.Max(p => p.Y) + 1);
    }

    [Fact]
    public void Graphics_FillRoundedRectangle_Integer()
    {
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.FillRoundedRectangle(Brushes.Green, new(0, 0, 10, 10), new(2, 2));
        VerifyBitmapNotEmpty(bitmap);
    }

    [Fact]
    public void Graphics_FillRoundedRectangle_Float()
    {
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.FillRoundedRectangle(Brushes.Green, new RectangleF(0, 0, 10, 10), new(2, 2));
        VerifyBitmapNotEmpty(bitmap);
    }

    // The rounded fill fixtures below produce a device-space rounded rectangle at (10, 10, 20, 20) whose
    // radius argument is (16, 16). The radius is the size of the corner ellipse, so each corner is a circle
    // of radius 8 centered at (18, 18), (22, 18), (18, 22) or (22, 22). The sample pixels are at least one
    // pixel away from every edge so they don't depend on antialiasing or pixel center conventions.
    private const int RoundedFillBitmapSize = 40;

    private static readonly Point[] s_roundedFillInteriorPoints =
    [
        new(20, 20), new(12, 20), new(28, 20), new(20, 12), new(20, 28),
        new(14, 14), new(26, 14), new(14, 26), new(26, 26)
    ];

    private static readonly Point[] s_roundedFillCornerPoints = [new(11, 11), new(29, 11), new(11, 29), new(29, 29)];

    private static readonly Point[] s_roundedFillOutsidePoints = [new(5, 20), new(35, 20), new(20, 5), new(20, 35)];

    private static void FillRoundedRectangleWithOverload(Graphics graphics, Brush brush, Rectangle rect, Size radius, bool useFloat)
    {
        if (useFloat)
        {
            graphics.FillRoundedRectangle(brush, (RectangleF)rect, (SizeF)radius);
        }
        else
        {
            graphics.FillRoundedRectangle(brush, rect, radius);
        }
    }

    private static void VerifyPixels(Bitmap bitmap, int expectedArgb, params Point[] points)
    {
        foreach (Point point in points)
        {
            bitmap.GetPixel(point.X, point.Y).ToArgb().Should().Be(expectedArgb, $"pixel ({point.X}, {point.Y}) should be {expectedArgb:X8}");
        }
    }

    private static void VerifyRoundedFill(Bitmap bitmap, Color fillColor)
    {
        VerifyPixels(bitmap, fillColor.ToArgb(), s_roundedFillInteriorPoints);
        VerifyPixels(bitmap, 0, s_roundedFillCornerPoints);
        VerifyPixels(bitmap, 0, s_roundedFillOutsidePoints);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Graphics_FillRoundedRectangle_FillsInteriorAndExcludesCorners(bool useFloat)
    {
        // Filling a rounded rectangle paints its interior and straight edges, but leaves the pixels cut off
        // by the rounded corners and everything outside the bounds untouched, for both overloads.
        using Bitmap bitmap = new(RoundedFillBitmapSize, RoundedFillBitmapSize);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.None;
        using SolidBrush brush = new(Color.Red);

        FillRoundedRectangleWithOverload(graphics, brush, new Rectangle(10, 10, 20, 20), new Size(16, 16), useFloat);

        VerifyRoundedFill(bitmap, Color.Red);
    }

    [Theory]
    [InlineData(10, 10, 20, 20, 16, 16)]
    [InlineData(10, 10, 20, 20, 20, 20)]
    [InlineData(10, 10, 20, 20, 40, 40)]
    [InlineData(10, 10, 20, 10, 20, 4)]
    [InlineData(10, 10, 20, 20, 1, 1)]
    [InlineData(-10, -10, 60, 60, 30, 30)]
    public void Graphics_FillRoundedRectangle_IntegerAndFloatOverloadsRenderIdentically(
        int x, int y, int width, int height, int radiusWidth, int radiusHeight)
    {
        // The integer overload must render exactly the same pixels as the float overload with equivalent
        // values, including typical, elliptical, oversized, tiny and partially off-surface radii.
        Rectangle rect = new(x, y, width, height);
        Size radius = new(radiusWidth, radiusHeight);

        using Bitmap integerBitmap = new(RoundedFillBitmapSize, RoundedFillBitmapSize);
        using (Graphics graphics = Graphics.FromImage(integerBitmap))
        {
            graphics.FillRoundedRectangle(Brushes.Red, rect, radius);
        }

        using Bitmap floatBitmap = new(RoundedFillBitmapSize, RoundedFillBitmapSize);
        using (Graphics graphics = Graphics.FromImage(floatBitmap))
        {
            graphics.FillRoundedRectangle(Brushes.Red, (RectangleF)rect, (SizeF)radius);
        }

        VerifyBitmapNotEmpty(integerBitmap);
        for (int pixelY = 0; pixelY < RoundedFillBitmapSize; pixelY++)
        {
            for (int pixelX = 0; pixelX < RoundedFillBitmapSize; pixelX++)
            {
                floatBitmap.GetPixel(pixelX, pixelY).ToArgb().Should().Be(
                    integerBitmap.GetPixel(pixelX, pixelY).ToArgb(),
                    $"pixel ({pixelX}, {pixelY}) should match between overloads");
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Graphics_FillRoundedRectangle_RadiusEqualToSize_FillsEllipse(bool useFloat)
    {
        // When the corner size equals the rectangle size, the four corners meet and the fill becomes a
        // circle: the center and edge midpoints are painted while the bounding box corners stay empty.
        using Bitmap bitmap = new(RoundedFillBitmapSize, RoundedFillBitmapSize);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.None;
        using SolidBrush brush = new(Color.Red);

        FillRoundedRectangleWithOverload(graphics, brush, new Rectangle(10, 10, 20, 20), new Size(20, 20), useFloat);

        VerifyPixels(bitmap, Color.Red.ToArgb(), new(20, 20), new(12, 20), new(28, 20), new(20, 12), new(20, 28));
        VerifyPixels(bitmap, 0, new(12, 12), new(28, 12), new(12, 28), new(28, 28));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Graphics_FillRoundedRectangle_RadiusLargerThanSize_IsNotClamped(bool useFloat)
    {
        // A corner size larger than the rectangle isn't clamped to the rectangle size. The overlapping corner
        // arcs form a self-intersecting outline, so with the alternate fill mode some pixels that a clamped
        // circle would paint stay empty while pixels beside the center are still painted.
        using Bitmap bitmap = new(RoundedFillBitmapSize, RoundedFillBitmapSize);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.None;
        using SolidBrush brush = new(Color.Red);

        FillRoundedRectangleWithOverload(graphics, brush, new Rectangle(10, 10, 20, 20), new Size(40, 40), useFloat);

        VerifyPixels(bitmap, Color.Red.ToArgb(), new(20, 18), new(20, 22));
        VerifyPixels(bitmap, 0, new(15, 14), new(25, 26));
        VerifyPixels(bitmap, 0, s_roundedFillOutsidePoints);
    }

    [Fact]
    public void Graphics_FillRoundedRectangle_FractionalFloatValues_AreNotRounded()
    {
        // The float overload keeps fractional bounds and corner sizes. A 40x scale turns the fractions into
        // whole device pixels: bounds (10, 10, 70, 70) with circular corners of radius 30. Truncating or
        // rounding either the bounds or the corner size would change several of the sampled pixels.
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.None;
        graphics.ScaleTransform(40, 40);
        using SolidBrush brush = new(Color.Red);

        graphics.FillRoundedRectangle(brush, new RectangleF(0.25f, 0.25f, 1.75f, 1.75f), new SizeF(1.5f, 1.5f));

        VerifyPixels(bitmap, Color.Red.ToArgb(), new(45, 45), new(12, 45), new(78, 45), new(45, 12), new(45, 78), new(20, 20));
        VerifyPixels(bitmap, 0, new(17, 17), new(73, 73), new(5, 45), new(85, 45), new(45, 5), new(45, 85));
    }

    [Fact]
    public void Graphics_FillRoundedRectangle_FractionalUnequalCornerSize_UsesBothDimensions()
    {
        // The corner width and height are applied independently. A 40x scale turns bounds (0.25, 0.25, 1.75, 1.75)
        // and corner size (1.5, 0.75) into device bounds (10, 10, 70, 70) with elliptical corners 30 wide and 15
        // tall. Using either corner dimension for both would paint or clear some of the sampled corner pixels.
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.None;
        graphics.ScaleTransform(40, 40);
        using SolidBrush brush = new(Color.Red);

        graphics.FillRoundedRectangle(brush, new RectangleF(0.25f, 0.25f, 1.75f, 1.75f), new SizeF(1.5f, 0.75f));

        VerifyPixels(bitmap, Color.Red.ToArgb(), new(45, 45), new(12, 45), new(78, 45), new(45, 12), new(45, 78), new(17, 17), new(73, 73));
        VerifyPixels(bitmap, 0, new(20, 12), new(70, 78), new(5, 45), new(85, 45), new(45, 5), new(45, 85));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 8)]
    [InlineData(8, 0)]
    public void Graphics_FillRoundedRectangle_ZeroRadius_ThrowsArgumentException(int radiusWidth, int radiusHeight)
    {
        // A corner size with a zero dimension can't form the corner arcs, so both overloads reject it
        // without painting anything.
        using Bitmap bitmap = new(RoundedFillBitmapSize, RoundedFillBitmapSize);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using SolidBrush brush = new(Color.Red);

        AssertExtensions.Throws<ArgumentException>(null, () =>
            graphics.FillRoundedRectangle(brush, new Rectangle(10, 10, 20, 20), new Size(radiusWidth, radiusHeight)));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            graphics.FillRoundedRectangle(brush, new RectangleF(10, 10, 20, 20), new SizeF(radiusWidth, radiusHeight)));

        VerifyBitmapEmpty(bitmap);
    }

    [Fact]
    public void Graphics_FillRoundedRectangle_NullBrush_ThrowsArgumentNullException()
    {
        // A null brush is reported against the brush parameter by both overloads.
        using Bitmap bitmap = new(RoundedFillBitmapSize, RoundedFillBitmapSize);
        using Graphics graphics = Graphics.FromImage(bitmap);

        AssertExtensions.Throws<ArgumentNullException>("brush", () =>
            graphics.FillRoundedRectangle(null, new Rectangle(10, 10, 20, 20), new Size(16, 16)));
        AssertExtensions.Throws<ArgumentNullException>("brush", () =>
            graphics.FillRoundedRectangle(null, new RectangleF(10, 10, 20, 20), new SizeF(16, 16)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Graphics_FillRoundedRectangle_TranslateTransform_FillsTranslatedShape(bool useFloat)
    {
        // The fill honors the world transform: a shape at the origin translated by (10, 10) is painted at
        // the translated location, so the untranslated top-left corner area stays empty.
        using Bitmap bitmap = new(RoundedFillBitmapSize, RoundedFillBitmapSize);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.None;
        graphics.TranslateTransform(10, 10);
        using SolidBrush brush = new(Color.Red);

        FillRoundedRectangleWithOverload(graphics, brush, new Rectangle(0, 0, 20, 20), new Size(16, 16), useFloat);

        VerifyRoundedFill(bitmap, Color.Red);
        VerifyPixels(bitmap, 0, new Point(5, 5), new Point(8, 8));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Graphics_FillRoundedRectangle_ScaleTransform_ScalesBoundsAndCorners(bool useFloat)
    {
        // A 2x scale transform doubles both the bounds and the corner size, producing the same device pixels
        // as the unscaled shape drawn at twice the size.
        using Bitmap bitmap = new(RoundedFillBitmapSize, RoundedFillBitmapSize);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.None;
        graphics.ScaleTransform(2, 2);
        using SolidBrush brush = new(Color.Red);

        FillRoundedRectangleWithOverload(graphics, brush, new Rectangle(5, 5, 10, 10), new Size(8, 8), useFloat);

        VerifyRoundedFill(bitmap, Color.Red);

        // Without scaling the corner size, this pixel would fall inside a smaller rounded corner and be painted.
        VerifyPixels(bitmap, 0, new Point(28, 28));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Graphics_FillRoundedRectangle_Clip_LimitsFillToClipRegion(bool useFloat)
    {
        // Only the part of the rounded rectangle inside the clip region is painted; interior pixels to the
        // right of the clip and the rounded corners stay empty.
        using Bitmap bitmap = new(RoundedFillBitmapSize, RoundedFillBitmapSize);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.None;
        graphics.SetClip(new Rectangle(0, 0, 20, RoundedFillBitmapSize));
        using SolidBrush brush = new(Color.Red);

        FillRoundedRectangleWithOverload(graphics, brush, new Rectangle(10, 10, 20, 20), new Size(16, 16), useFloat);

        VerifyPixels(bitmap, Color.Red.ToArgb(), new(12, 20), new(17, 20), new(14, 14), new(14, 26));
        VerifyPixels(bitmap, 0, new(23, 20), new(28, 20), new(26, 14), new(26, 26));
        VerifyPixels(bitmap, 0, s_roundedFillCornerPoints);
        VerifyPixels(bitmap, 0, s_roundedFillOutsidePoints);
    }
#endif
}
