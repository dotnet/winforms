// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms.Primitives;

namespace System.Windows.Forms;

internal sealed unsafe partial class DarkTaskDialogScope : IDisposable
{
    private const string DarkThemeClass = "DarkMode_Explorer::TaskDialog";
    private const int DelayImportDirectory = 13;
    private const int DrawThemeBackgroundExOrdinal = 47;
    private const uint PageReadWrite = 4;
    private const int PrimaryPanelPart = 1;
    private const int MainInstructionPart = 2;
    private const int ContentPart = 4;
    private const int SecondaryPanelPart = 8;
    private const int FootnotePanelPart = 15;
    private const int FootnoteSeparatorPart = 17;
    private const uint TextColorOption = 1;
    private const int DisabledState = 4;
    private const int CommandLinkPart = 6;

    private static readonly Lock s_lock = new();
    private static readonly List<(nint Slot, nint Original, nint Replacement)> s_patches = [];
    private static int s_count;

    [ThreadStatic]
    private static int s_depth;

    [ThreadStatic]
    private static Dictionary<(string Class, uint Dpi), HTHEME>? s_themes;

    [ThreadStatic]
    private static List<DialogHost>? s_hosts;

    [ThreadStatic]
    private static HWND s_paintingWindow;

    private static nint s_module;

    private DarkTaskDialogScope()
    {
    }

    private static bool IsActive => s_depth > 0 && Application.IsDarkModeEnabled;

    private static uint CurrentDpi => s_paintingWindow.IsNull
        ? PInvoke.GetDpiForSystem()
        : PInvoke.GetDpiForWindow(s_paintingWindow);

    private static string ButtonThemeClass => Control.ModernDarkThemeAvailable
        ? $"{Control.ModernDarkThemeName}::Button"
        : $"{Control.DarkModeIdentifier}_{Control.ExplorerThemeIdentifier}::Button";

    private static string ProgressThemeClass => Control.ModernDarkThemeAvailable
        ? $"{Control.ModernDarkThemeName}::Progress"
        : $"{Control.DarkModeIdentifier}_CopyEngine::Progress";

    internal static DarkTaskDialogScope? TryCreate()
    {
        if (!LocalAppContextSwitches.EnableDarkTaskDialog || !Application.IsDarkModeEnabled)
        {
            return null;
        }

        if (GetTheme(DarkThemeClass, PInvoke.GetDpiForSystem()).IsNull)
        {
            CloseThemesIfUnused();
            return null;
        }

        lock (s_lock)
        {
            if (s_count == 0 && !Patch())
            {
                CloseThemesIfUnused();
                return null;
            }

            s_count++;
        }

        s_depth++;
        return new();
    }

    internal static void ApplyToWindow(HWND hwnd)
    {
        if (!IsActive)
        {
            return;
        }

        DarkMessageBoxScope.ApplyDarkFrame(hwnd);
        PInvokeCore.EnumChildWindows(hwnd, child =>
        {
            s_hosts ??= [];
            if (!s_hosts.Exists(host => host.HWND == child))
            {
                DialogHost host = new();
                host.AssignHandle(child);
                s_hosts.Add(host);
            }

            return true;
        });
    }

    public void Dispose()
    {
        lock (s_lock)
        {
            if (--s_count == 0)
            {
                Restore();
            }
        }

        s_depth--;
        CloseThemesIfUnused();
    }

    private static void CloseThemesIfUnused()
    {
        if (s_depth == 0)
        {
            CloseThemes();
            s_hosts = null;
        }
    }

    private static void CloseThemes()
    {
        if (s_themes is not null)
        {
            foreach (HTHEME theme in s_themes.Values)
            {
                if (!theme.IsNull)
                {
                    PInvoke.CloseThemeData(theme);
                }
            }

            s_themes = null;
        }
    }

    private static HTHEME GetTheme(string themeClass, uint dpi)
    {
        s_themes ??= [];
        if (s_themes.TryGetValue((themeClass, dpi), out HTHEME theme))
        {
            return theme;
        }

        theme = PInvoke.OpenThemeDataForDpi(HWND.Null, themeClass, dpi);
        if (themeClass == DarkThemeClass && !theme.IsNull
            && (PInvoke.GetThemeColor(theme, PrimaryPanelPart, 0, THEME_PROPERTY_SYMBOL_ID.TMT_FILLCOLOR, out COLORREF fill).Failed
                || ColorTranslator.FromWin32((int)fill.Value).GetBrightness() >= 0.5f))
        {
            PInvoke.CloseThemeData(theme);
            theme = default;
        }

        s_themes.Add((themeClass, dpi), theme);
        return theme;
    }

    private static bool Patch()
    {
        if (!NativeLibrary.TryLoad("comctl32.dll", typeof(DarkTaskDialogScope).Assembly, DllImportSearchPath.System32, out s_module))
        {
            return false;
        }

        if (NativeLibrary.TryGetExport(s_module, "TaskDialogIndirect", out _))
        {
            PatchImports((byte*)s_module);
        }

        if (s_patches.Count > 0)
        {
            return true;
        }

        NativeLibrary.Free(s_module);
        return false;
    }

    private static void PatchImports(byte* module)
    {
        byte* optionalHeader = module + *(int*)(module + 0x3C) + 24;
        uint* directories = (uint*)(optionalHeader + (sizeof(nint) == 8 ? 112 : 96));
        uint rva = directories[DelayImportDirectory * 2];
        if (rva == 0)
        {
            return;
        }

        for (uint* descriptor = (uint*)(module + rva); descriptor[1] != 0; descriptor += 8)
        {
            if (!string.Equals(Marshal.PtrToStringAnsi((nint)(module + descriptor[1])), Libraries.UxTheme, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            nint* slot = (nint*)(module + descriptor[3]);
            for (nint* entry = (nint*)(module + descriptor[4]); *entry != 0; entry++, slot++)
            {
                string? name = *entry < 0 ? null : Marshal.PtrToStringAnsi((nint)(module + *entry + 2));
                int ordinal = *entry < 0 ? (ushort)*entry : 0;

                if (name == "GetThemeColor")
                {
                    delegate* unmanaged[Stdcall]<HTHEME, int, int, int, COLORREF*, HRESULT> replacement = &GetThemeColorHook;
                    Replace(slot, (nint)replacement);
                }
                else if (name == "DrawThemeBackgroundEx" || ordinal == DrawThemeBackgroundExOrdinal)
                {
                    delegate* unmanaged[Stdcall]<nint, nint, int, int, RECT*, void*, int> replacement = &DrawThemeBackgroundExHook;
                    Replace(slot, (nint)replacement);
                }
                else if (name == "DrawThemeBackground")
                {
                    delegate* unmanaged[Stdcall]<nint, nint, int, int, RECT*, RECT*, int> replacement = &DrawThemeBackgroundHook;
                    Replace(slot, (nint)replacement);
                }
                else if (name == "DrawThemeText")
                {
                    delegate* unmanaged[Stdcall]<nint, nint, int, int, char*, int, uint, uint, RECT*, int> replacement = &DrawThemeTextHook;
                    Replace(slot, (nint)replacement);
                }
                else if (name == "DrawThemeTextEx")
                {
                    delegate* unmanaged[Stdcall]<nint, nint, int, int, char*, int, uint, RECT*, void*, int> replacement = &DrawThemeTextExHook;
                    Replace(slot, (nint)replacement);
                }
            }
        }
    }

    private static void Replace(nint* slot, nint replacement)
    {
        nint original = *slot;
        if (Write(slot, replacement))
        {
            s_patches.Add(((nint)slot, original, replacement));
        }
    }

    private static void Restore()
    {
        foreach ((nint slot, nint original, nint replacement) in s_patches)
        {
            if (*(nint*)slot == replacement)
            {
                Write((nint*)slot, original);
            }
        }

        s_patches.Clear();
        NativeLibrary.Free(s_module);
    }

    private static bool Write(nint* slot, nint value)
    {
        if (!VirtualProtect(slot, sizeof(nint), PageReadWrite, out uint protection))
        {
            return false;
        }

        *slot = value;
        VirtualProtect(slot, sizeof(nint), protection, out _);
        return true;
    }

#pragma warning disable CS3016 // Arrays as attribute arguments is not CLS-compliant
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static HRESULT GetThemeColorHook(HTHEME theme, int part, int state, int property, COLORREF* color)
    {
        if (IsActive && property == (int)THEME_PROPERTY_SYMBOL_ID.TMT_TEXTCOLOR && state != DisabledState)
        {
            int darkPart = GetClass(theme) switch
            {
                "TaskDialogStyle" => part,
                "TextStyle" or "ControlPanelStyle" => MainInstructionPart,
                _ => 0
            };

            if (darkPart != 0 && TryGetDarkColor(darkPart, THEME_PROPERTY_SYMBOL_ID.TMT_TEXTCOLOR, out COLORREF dark))
            {
                *color = dark;
                return HRESULT.S_OK;
            }
        }

        HRESULT result = PInvoke.GetThemeColor(theme, part, state, (THEME_PROPERTY_SYMBOL_ID)property, out COLORREF original);
        *color = original;
        return result;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int DrawThemeBackgroundExHook(nint theme, nint hdc, int part, int state, RECT* bounds, void* options)
    {
        if (IsActive
            && part is SecondaryPanelPart or FootnotePanelPart or FootnoteSeparatorPart
            && GetClass((HTHEME)theme) == "TaskDialog"
            && !GetTheme(DarkThemeClass, CurrentDpi).IsNull)
        {
            FillPanel((HDC)hdc, part, *bounds);
            return 0;
        }

        return DrawThemeBackgroundEx(Redirect(theme, part), hdc, part, state, bounds, options);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int DrawThemeBackgroundHook(nint theme, nint hdc, int part, int state, RECT* bounds, RECT* clip)
        => DrawThemeBackground(Redirect(theme, part), hdc, part, state, bounds, clip);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int DrawThemeTextHook(nint theme, nint hdc, int part, int state, char* text, int length, uint flags, uint flags2, RECT* bounds)
    {
        if (IsCommandLinkText((HTHEME)theme, part, state))
        {
            DrawTextOptions options = new() { Size = (uint)sizeof(DrawTextOptions), Flags = TextColorOption, TextColor = GetDarkColor(MainInstructionPart) };
            RECT area = *bounds;
            return DrawThemeTextEx(theme, hdc, part, state, text, length, flags, &area, &options);
        }

        return DrawThemeText(Redirect(theme, part), hdc, part, state, text, length, flags, flags2, bounds);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int DrawThemeTextExHook(nint theme, nint hdc, int part, int state, char* text, int length, uint flags, RECT* bounds, void* options)
    {
        if (IsCommandLinkText((HTHEME)theme, part, state))
        {
            DrawTextOptions colored = options is null ? new() { Size = (uint)sizeof(DrawTextOptions) } : *(DrawTextOptions*)options;
            colored.Flags |= TextColorOption;
            colored.TextColor = GetDarkColor(MainInstructionPart);
            return DrawThemeTextEx(theme, hdc, part, state, text, length, flags, bounds, &colored);
        }

        return DrawThemeTextEx(Redirect(theme, part), hdc, part, state, text, length, flags, bounds, options);
    }
#pragma warning restore CS3016

    private static nint Redirect(nint theme, int part)
    {
        if (!IsActive)
        {
            return theme;
        }

        string? darkClass = GetClass((HTHEME)theme) switch
        {
            "TaskDialog" => DarkThemeClass,
            "Button" when !s_paintingWindow.IsNull && part != CommandLinkPart => ButtonThemeClass,
            "Progress" when !s_paintingWindow.IsNull => ProgressThemeClass,
            _ => null
        };

        if (darkClass is null)
        {
            return theme;
        }

        HTHEME dark = GetTheme(darkClass, CurrentDpi);
        return dark.IsNull ? theme : dark;
    }

    private static bool IsCommandLinkText(HTHEME theme, int part, int state)
        => IsActive && !s_paintingWindow.IsNull && part == CommandLinkPart && state != DisabledState && GetClass(theme) == "Button";

    private static bool TryGetDarkColor(int part, THEME_PROPERTY_SYMBOL_ID property, out COLORREF color)
    {
        color = default;
        HTHEME theme = GetTheme(DarkThemeClass, CurrentDpi);
        return !theme.IsNull && PInvoke.GetThemeColor(theme, part, 0, property, out color).Succeeded;
    }

    private static COLORREF GetDarkColor(int part, THEME_PROPERTY_SYMBOL_ID property = THEME_PROPERTY_SYMBOL_ID.TMT_TEXTCOLOR)
    {
        TryGetDarkColor(part, property, out COLORREF color);
        return color;
    }

    private static void FillPanel(HDC hdc, int part, RECT bounds)
    {
        Fill(hdc, bounds, GetDarkColor(SecondaryPanelPart, THEME_PROPERTY_SYMBOL_ID.TMT_FILLCOLOR));
        if (part != FootnotePanelPart)
        {
            bounds.bottom = bounds.top + 1;
            Fill(hdc, bounds, GetDarkColor(FootnoteSeparatorPart, THEME_PROPERTY_SYMBOL_ID.TMT_FILLCOLOR));
        }
    }

    private static void Fill(HDC hdc, RECT bounds, COLORREF color)
    {
        HBRUSH brush = PInvokeCore.CreateSolidBrush(color);
        FillRect((nint)hdc.Value, &bounds, (nint)brush.Value);
        PInvokeCore.DeleteObject(brush);
    }

    private static string GetClass(HTHEME theme)
    {
        char* name = stackalloc char[64];
        return GetThemeClass((nint)theme.Value, name, 64) >= 0 ? new(name) : string.Empty;
    }

    [LibraryImport(Libraries.UxTheme, EntryPoint = "#74")]
    private static partial int GetThemeClass(nint theme, char* name, int count);

    [LibraryImport(Libraries.UxTheme)]
    private static partial int DrawThemeBackgroundEx(nint theme, nint hdc, int part, int state, RECT* bounds, void* options);

    [LibraryImport(Libraries.UxTheme)]
    private static partial int DrawThemeBackground(nint theme, nint hdc, int part, int state, RECT* bounds, RECT* clip);

    [LibraryImport(Libraries.UxTheme)]
    private static partial int DrawThemeText(nint theme, nint hdc, int part, int state, char* text, int length, uint flags, uint flags2, RECT* bounds);

    [LibraryImport(Libraries.UxTheme)]
    private static partial int DrawThemeTextEx(nint theme, nint hdc, int part, int state, char* text, int length, uint flags, RECT* bounds, void* options);

    [LibraryImport(Libraries.User32)]
    private static partial int FillRect(nint hdc, RECT* bounds, nint brush);

    [LibraryImport(Libraries.Kernel32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool VirtualProtect(void* address, nint size, uint protection, out uint previous);

    private struct DrawTextOptions
    {
        public uint Size;
        public uint Flags;
        public COLORREF TextColor;
        public COLORREF BorderColor;
        public COLORREF ShadowColor;
        public int ShadowType;
        public int ShadowOffsetX;
        public int ShadowOffsetY;
        public int BorderSize;
        public int FontProperty;
        public int ColorProperty;
        public int State;
        public int ApplyOverlay;
        public int GlowSize;
        public nint Callback;
        public nint Parameter;
    }

    private sealed class DialogHost : NativeWindow
    {
        protected override void WndProc(ref Message m)
        {
            MessageId message = m.MsgInternal;
            if (message == PInvokeCore.WM_PAINT
                || message == PInvokeCore.WM_PRINT
                || message == PInvokeCore.WM_PRINTCLIENT
                || message == PInvokeCore.WM_ERASEBKGND
                || message == PInvokeCore.WM_NCPAINT
                || message == PInvokeCore.WM_TIMER)
            {
                HWND previous = s_paintingWindow;
                s_paintingWindow = HWND;
                try
                {
                    base.WndProc(ref m);
                }
                finally
                {
                    s_paintingWindow = previous;
                }

                return;
            }

            if (message == PInvokeCore.WM_THEMECHANGED)
            {
                CloseThemes();
            }
            else if (message == PInvokeCore.WM_CTLCOLORSTATIC && IsActive && IsSysLink((HWND)(nint)m.LParamInternal))
            {
                base.WndProc(ref m);
                if (TryGetDarkColor(ContentPart, THEME_PROPERTY_SYMBOL_ID.TMT_TEXTCOLOR, out COLORREF text))
                {
                    PInvokeCore.SetTextColor((HDC)(nint)m.WParamInternal, text);
                }

                return;
            }
            else if (message == PInvokeCore.WM_NOTIFY && IsActive)
            {
                NMCUSTOMDRAW* draw = (NMCUSTOMDRAW*)(nint)m.LParamInternal;
                if (draw->hdr.code == PInvoke.NM_CUSTOMDRAW && IsSysLink(draw->hdr.hwndFrom))
                {
                    if (draw->dwDrawStage == NMCUSTOMDRAW_DRAW_STAGE.CDDS_PREPAINT)
                    {
                        m.ResultInternal = (LRESULT)(nint)PInvoke.CDRF_NOTIFYITEMDRAW;
                        return;
                    }

                    if (draw->dwDrawStage == NMCUSTOMDRAW_DRAW_STAGE.CDDS_ITEMPREPAINT
                        && TryGetDarkColor(MainInstructionPart, THEME_PROPERTY_SYMBOL_ID.TMT_TEXTCOLOR, out COLORREF link))
                    {
                        PInvokeCore.SetTextColor(draw->hdc, link);
                        m.ResultInternal = (LRESULT)(nint)PInvoke.CDRF_DODEFAULT;
                        return;
                    }
                }
            }

            base.WndProc(ref m);
        }

        private static bool IsSysLink(HWND hwnd)
        {
            char* name = stackalloc char[16];
            return new string(name, 0, PInvoke.GetClassName(hwnd, name, 16)) == "SysLink";
        }
    }
}
