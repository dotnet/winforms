// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests raster clipping when TextRenderer borrows the HDC from a Graphics.
/// </summary>
public class TextRendererClippingTests
{
    private const int Width = 128;
    private const int Height = 40;
    private const int NativeClipLeft = 24;
    private const int ManagedClipRight = 64;
    private const uint WhiteRgb = 0x00FF_FFFF;
    private const uint RgbMask = 0x00FF_FFFF;

    // Text always obeys the native clip and only obeys the managed clip when requested.
    // Inside the effective clip, the output must match a draw with neither clip nor the preserve flag.
    // Drawing must leave both clips and the caller's text color intact.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DrawText_GraphicsClip_AppliesOnlyWhenRequestedAndRestoresState(bool preserveGraphicsClipping)
    {
        uint[] reference = DrawText(preserveGraphicsClipping: false, applyClips: false);
        uint[] actual = DrawText(preserveGraphicsClipping, applyClips: true);

        bool referencePaintedOutsideNativeClip = false;
        bool referencePaintedOutsideManagedClip = false;
        bool paintedInsideBothClips = false;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                int index = y * Width + x;
                bool outsideNativeClip = x < NativeClipLeft;
                bool outsideManagedClip = x >= ManagedClipRight;
                bool clipped = outsideNativeClip || (preserveGraphicsClipping && outsideManagedClip);
                uint expected = clipped ? WhiteRgb : reference[index];
                Assert.True(expected == actual[index], $"Pixel ({x}, {y}) is 0x{actual[index]:X6}, expected 0x{expected:X6}.");
                referencePaintedOutsideNativeClip |= outsideNativeClip && reference[index] != WhiteRgb;
                referencePaintedOutsideManagedClip |= outsideManagedClip && reference[index] != WhiteRgb;
                paintedInsideBothClips |= !outsideNativeClip && !outsideManagedClip && actual[index] != WhiteRgb;
            }
        }

        Assert.True(paintedInsideBothClips, "Text should paint pixels inside both clips.");
        Assert.True(referencePaintedOutsideNativeClip, "The reference should paint pixels outside the native clip.");
        Assert.True(referencePaintedOutsideManagedClip, "The reference should paint pixels outside the managed clip.");
    }

    private static unsafe uint[] DrawText(bool preserveGraphicsClipping, bool applyClips)
    {
        using CreateDcScope dc = new(default);
        Assert.False(dc.IsNull);

        BITMAPINFO bitmapInfo = new()
        {
            bmiHeader = new()
            {
                biSize = (uint)sizeof(BITMAPINFOHEADER),
                biWidth = Width,
                biHeight = -Height,
                biPlanes = 1,
                biBitCount = 32,
                biCompression = (uint)BI_COMPRESSION.BI_RGB
            }
        };

        void* bits;
        HBITMAP bitmap = PInvokeCore.CreateDIBSection(dc, &bitmapInfo, DIB_USAGE.DIB_RGB_COLORS, &bits, HANDLE.Null, 0);
        Assert.False(bitmap.IsNull);
        try
        {
            Assert.True(bits != null);
            Span<uint> pixels = new(bits, Width * Height);
            pixels.Fill(WhiteRgb);
            using SelectObjectScope selection = new(dc, bitmap);

            Rectangle nativeClip = Rectangle.FromLTRB(NativeClipLeft, 0, Width, Height);
            using RegionScope clip = new(nativeClip);
            if (applyClips)
            {
                Assert.Equal(GDI_REGION_TYPE.SIMPLEREGION, PInvokeCore.SelectClipRgn(dc, clip));
            }

            // Match the background so reusing the caller's color instead of the requested color paints nothing.
            COLORREF nativeTextColor = Color.White;
            using SetTextColorScope textColor = new(dc, nativeTextColor);

            using Graphics graphics = Graphics.FromHdc(dc);
            Rectangle managedClip = new(0, 0, ManagedClipRight, Height);
            if (applyClips)
            {
                graphics.SetClip(managedClip);
            }

            RectangleF expectedClipBounds = graphics.ClipBounds;
            using Font font = new("Arial", 24, GraphicsUnit.Pixel);

            TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            if (preserveGraphicsClipping)
            {
                flags |= TextFormatFlags.PreserveGraphicsClipping;
            }
#if DEBUG
            else if (applyClips)
            {
                flags |= TextRenderer.SkipAssertFlag;
            }
#endif

            TextRenderer.DrawText(graphics, new string('W', 16), font, new Rectangle(0, 0, Width, Height), Color.Black, flags);

            // Inspect the original application clip before disposing Graphics.
            Assert.Equal(applyClips ? 1 : 0, PInvokeCore.GetClipRgn(dc, clip));
            if (applyClips)
            {
                RECT restoredClip = default;
                Assert.Equal(GDI_REGION_TYPE.SIMPLEREGION, PInvoke.GetRgnBox(clip, &restoredClip));
                Assert.Equal(nativeClip, (Rectangle)restoredClip);
            }

            Assert.Equal(nativeTextColor, PInvoke.GetTextColor(dc));
            Assert.Equal(expectedClipBounds, graphics.ClipBounds);
            if (applyClips)
            {
                Assert.Equal((RectangleF)managedClip, graphics.ClipBounds);
            }

            // Flush batched GDI drawing before reading the DIB. GDI only defines the RGB channels.
            Assert.Equal(OBJ_TYPE.OBJ_MEMDC, (OBJ_TYPE)PInvokeCore.GetObjectType(dc));
            uint[] result = new uint[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                result[i] = pixels[i] & RgbMask;
            }

            return result;
        }
        finally
        {
            PInvokeCore.DeleteObject(bitmap);
        }
    }
}
