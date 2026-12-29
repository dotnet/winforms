// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms;

internal static unsafe class DarkCheckBoxImages
{
    private const int CheckBoxPart = 3;
    private const int UncheckedState = 1;
    private const int CheckedState = 5;

    internal static void Apply(Control control, HIMAGELIST images, int firstIndex)
    {
        HandleRef<HIMAGELIST> list = new(control, images);
        if (images.IsNull || !PInvoke.ImageList.GetIconSize(list, out int width, out int height))
        {
            return;
        }

        HTHEME theme = PInvoke.OpenThemeDataForDpi(
            HWND.Null,
            Control.ModernDarkThemeAvailable
                ? $"{Control.ModernDarkThemeName}::Button"
                : $"{Control.DarkModeIdentifier}_{Control.ExplorerThemeIdentifier}::Button",
            (uint)control.DeviceDpi);

        if (theme.IsNull)
        {
            return;
        }

        using CreateDcScope dc = new(default);
        Replace(list, firstIndex, theme, dc, UncheckedState, width, height);
        Replace(list, firstIndex + 1, theme, dc, CheckedState, width, height);
        PInvoke.CloseThemeData(theme);
        control.Invalidate();
    }

    private static void Replace(HandleRef<HIMAGELIST> list, int index, HTHEME theme, HDC dc, int state, int width, int height)
    {
        BITMAPINFO info = default;
        info.bmiHeader.biSize = (uint)sizeof(BITMAPINFOHEADER);
        info.bmiHeader.biWidth = width;
        info.bmiHeader.biHeight = -height;
        info.bmiHeader.biPlanes = 1;
        info.bmiHeader.biBitCount = 32;

        RECT glyph = new(0, 0, width, height);
        void* bits;
        HBITMAP bitmap = PInvokeCore.CreateDIBSection(dc, &info, DIB_USAGE.DIB_RGB_COLORS, &bits, hSection: default, offset: 0);
        if (bitmap.IsNull)
        {
            return;
        }

        HGDIOBJ previous = PInvokeCore.SelectObject(dc, bitmap);
        PInvoke.DrawThemeBackground(theme, dc, CheckBoxPart, state, &glyph, null);
        PInvokeCore.SelectObject(dc, previous);
        PInvoke.ImageList.Replace(list, index, bitmap, default);
        PInvokeCore.DeleteObject(bitmap);
    }
}
