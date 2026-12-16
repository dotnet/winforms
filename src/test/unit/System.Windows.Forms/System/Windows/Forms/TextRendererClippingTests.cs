// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests raster clipping when TextRenderer borrows the HDC from a Graphics.
/// </summary>
public class TextRendererClippingTests
{
    // Text always obeys the native clip and only obeys the managed clip when requested.
    // Drawing must leave both clips and the caller's text color intact.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public unsafe void DrawText_GraphicsClip_AppliesOnlyWhenRequestedAndRestoresState(bool preserveGraphicsClipping)
    {
        const int Width = 128;
        const int Height = 40;
        const int NativeClipLeft = 24;
        const int ManagedClipRight = 64;
        const uint WhiteRgb = 0x00FF_FFFF;
        const uint RgbMask = 0x00FF_FFFF;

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
            Assert.Equal(GDI_REGION_TYPE.SIMPLEREGION, PInvokeCore.SelectClipRgn(dc, clip));
            COLORREF nativeTextColor = Color.Blue;
            using SetTextColorScope textColor = new(dc, nativeTextColor);

            using Graphics graphics = Graphics.FromHdc(dc);
            Rectangle managedClip = new(0, 0, ManagedClipRight, Height);
            graphics.SetClip(managedClip);
            using Font font = new("Arial", 24, GraphicsUnit.Pixel);

            TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            if (preserveGraphicsClipping)
            {
                flags |= TextFormatFlags.PreserveGraphicsClipping;
            }
#if DEBUG
            else
            {
                flags |= TextRenderer.SkipAssertFlag;
            }
#endif

            TextRenderer.DrawText(graphics, new string('W', 16), font, new Rectangle(0, 0, Width, Height), Color.Black, flags);

            // Inspect the original application clip before disposing Graphics.
            Assert.Equal(1, PInvokeCore.GetClipRgn(dc, clip));
            RECT restoredClip = default;
            Assert.Equal(GDI_REGION_TYPE.SIMPLEREGION, PInvoke.GetRgnBox(clip, &restoredClip));
            Assert.Equal(nativeClip, (Rectangle)restoredClip);
            Assert.Equal(nativeTextColor, PInvoke.GetTextColor(dc));
            Assert.Equal((RectangleF)managedClip, graphics.ClipBounds);

            // Flush batched GDI drawing before reading the DIB. GDI only defines the RGB channels.
            Assert.Equal(OBJ_TYPE.OBJ_MEMDC, (OBJ_TYPE)PInvokeCore.GetObjectType(dc));
            bool paintedInsideBothClips = false;
            bool paintedOutsideManagedClip = false;
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    if ((pixels[y * Width + x] & RgbMask) == WhiteRgb)
                    {
                        continue;
                    }

                    Assert.True(x >= NativeClipLeft, $"Pixel ({x}, {y}) is outside the native clip.");
                    paintedInsideBothClips |= x < ManagedClipRight;
                    paintedOutsideManagedClip |= x >= ManagedClipRight;
                }
            }

            Assert.True(paintedInsideBothClips, "Text should paint pixels inside both clips.");
            Assert.Equal(!preserveGraphicsClipping, paintedOutsideManagedClip);
        }
        finally
        {
            PInvokeCore.DeleteObject(bitmap);
        }
    }
}
