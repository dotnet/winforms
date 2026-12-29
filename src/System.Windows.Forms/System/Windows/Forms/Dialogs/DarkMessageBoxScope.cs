// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32.Graphics.Dwm;

namespace System.Windows.Forms;

internal sealed unsafe class DarkMessageBoxScope : NativeWindow, IDisposable
{
    private const int HCBT_ACTIVATE = 5;
    private const string DialogClassName = "#32770";

    [ThreadStatic]
    private static DarkMessageBoxScope? s_pending;

    private readonly DarkMessageBoxScope? _previous;
    private readonly HBRUSH _contentBrush;
    private readonly HBRUSH _footerBrush;
    private HHOOK _hook;

    public DarkMessageBoxScope()
    {
        _previous = s_pending;
        s_pending = this;
        _contentBrush = PInvokeCore.CreateSolidBrush((COLORREF)(uint)ColorTranslator.ToWin32(SystemColors.Window));
        _footerBrush = PInvokeCore.CreateSolidBrush((COLORREF)(uint)ColorTranslator.ToWin32(SystemColors.Control));
        _hook = PInvoke.SetWindowsHookEx(
            WINDOWS_HOOK_ID.WH_CBT,
            &HookCallback,
            default,
            PInvokeCore.GetCurrentThreadId());
    }

    public void Dispose()
    {
        Unhook();
        PInvokeCore.DeleteObject(_contentBrush);
        PInvokeCore.DeleteObject(_footerBrush);
        s_pending = _previous;
    }

    private bool IsHooked => !_hook.IsNull;

    private void Unhook()
    {
        if (IsHooked)
        {
            PInvoke.UnhookWindowsHookEx(_hook);
            _hook = default;
        }
    }

#pragma warning disable CS3016 // Arrays as attribute arguments is not CLS-compliant
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
#pragma warning restore CS3016
    private static LRESULT HookCallback(int code, WPARAM wparam, LPARAM lparam)
    {
        if (code == HCBT_ACTIVATE && s_pending is { } scope && scope.IsHooked && IsDialog((HWND)(nint)wparam.Value))
        {
            scope.Unhook();
            scope.Attach((HWND)(nint)wparam.Value);
        }

        return PInvoke.CallNextHookEx(default, code, wparam, lparam);
    }

    private static bool IsDialog(HWND hwnd) => GetClassName(hwnd) == DialogClassName;

    private static string GetClassName(HWND hwnd)
    {
        Span<char> buffer = stackalloc char[16];
        fixed (char* name = buffer)
        {
            return new string(buffer[..PInvoke.GetClassName(hwnd, name, buffer.Length)]);
        }
    }

    private void Attach(HWND hwnd)
    {
        AssignHandle(hwnd);
        ApplyDarkFrame(hwnd);
    }

    internal static void ApplyDarkFrame(HWND hwnd)
    {
        BOOL dark = true;
        PInvoke.DwmSetWindowAttribute(hwnd, DWMWINDOWATTRIBUTE.DWMWA_USE_IMMERSIVE_DARK_MODE, &dark, (uint)sizeof(BOOL));

        string theme = Control.ModernDarkThemeAvailable
            ? Control.ModernDarkThemeName
            : $"{Control.DarkModeIdentifier}_{Control.ExplorerThemeIdentifier}";

        PInvokeCore.EnumChildWindows(hwnd, child =>
        {
            if (GetClassName(child) == "Button")
            {
                _ = PInvoke.SetWindowTheme(child, theme, null);
            }

            return true;
        });
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.MsgInternal)
        {
            case PInvokeCore.WM_CTLCOLORSTATIC:
                SetColors((HDC)(nint)m.WParamInternal, SystemColors.Window);
                m.ResultInternal = (LRESULT)(nint)_contentBrush.Value;
                return;
            case PInvokeCore.WM_CTLCOLORDLG:
            case PInvokeCore.WM_CTLCOLORBTN:
                SetColors((HDC)(nint)m.WParamInternal, SystemColors.Control);
                m.ResultInternal = (LRESULT)(nint)_footerBrush.Value;
                return;
            case PInvokeCore.WM_ERASEBKGND:
                m.ResultInternal = (LRESULT)1;
                return;
            case PInvokeCore.WM_PAINT:
                Paint();
                return;
            default:
                base.WndProc(ref m);
                return;
        }
    }

    private static void SetColors(HDC hdc, Color background)
    {
        PInvokeCore.SetTextColor(hdc, SystemColors.ControlText);
        PInvokeCore.SetBkColor(hdc, background);
    }

    private void Paint()
    {
        HWND hwnd = (HWND)Handle;
        using BeginPaintScope paint = new(hwnd);
        using Graphics graphics = Graphics.FromHdc((HDC)paint);
        PInvokeCore.GetClientRect(hwnd, out RECT client);
        int footerTop = client.bottom;

        PInvokeCore.EnumChildWindows(hwnd, child =>
        {
            PInvokeCore.GetWindowRect(child, out RECT rect);
            PInvokeCore.MapWindowPoints(HWND.Null, hwnd, ref rect);
            Rectangle bounds = rect;
            graphics.ExcludeClip(bounds);
            if (GetClassName(child) == "Button")
            {
                footerTop = Math.Min(footerTop, bounds.Top - (client.bottom - bounds.Bottom));
            }

            return true;
        });

        using Brush content = new SolidBrush(SystemColors.Window);
        using Brush footer = new SolidBrush(SystemColors.Control);
        graphics.FillRectangle(content, 0, 0, client.right, footerTop);
        graphics.FillRectangle(footer, 0, footerTop, client.right, client.bottom - footerTop);
    }
}
