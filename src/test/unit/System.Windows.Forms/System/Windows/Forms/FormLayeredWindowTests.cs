// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Runtime.InteropServices;

namespace System.Windows.Forms.Tests;

// These tests read the layered-window state that Windows reports for a Form's own HWND
// (the WS_EX_LAYERED style and the values given to SetLayeredWindowAttributes). They verify
// what WinForms asks the window manager to apply; they do not capture composited desktop pixels.
public partial class FormLayeredWindowTests
{
    private const uint LWA_COLORKEY = 0x1;
    private const uint LWA_ALPHA = 0x2;

    public static IEnumerable<TheoryDataRow<bool, double, Color, uint, byte, uint>> LayeredAttributes_TestData()
    {
        foreach (bool createHandleFirst in new[] { false, true })
        {
            // Opacity alone uses per-window alpha; the byte value truncates Opacity * 255.
            yield return new(createHandleFirst, 0.5, Color.Empty, LWA_ALPHA, 127, 0);
            yield return new(createHandleFirst, 0.0, Color.Empty, LWA_ALPHA, 0, 0);

            // A transparency key alone uses only the color key, in 0x00BBGGRR form.
            yield return new(createHandleFirst, 1.0, Color.Red, LWA_COLORKEY, 0, 0x0000FF);
            yield return new(createHandleFirst, 1.0, Color.FromArgb(0x12, 0x34, 0x56), LWA_COLORKEY, 0, 0x563412);

            // Both together apply alpha and the color key; the key ignores the color's alpha channel.
            yield return new(createHandleFirst, 0.5, Color.Red, LWA_ALPHA | LWA_COLORKEY, 127, 0x0000FF);
            yield return new(createHandleFirst, 0.25, Color.Transparent, LWA_ALPHA | LWA_COLORKEY, 63, 0xFFFFFF);
        }
    }

    // Setting Opacity and/or TransparencyKey on a top-level form, either before its handle exists
    // or on an existing handle, marks the window WS_EX_LAYERED and applies the matching native
    // alpha and color-key attributes.
    [WinFormsTheory]
    [MemberData(nameof(LayeredAttributes_TestData))]
    public void Form_TransparencySettings_ApplyLayeredWindowAttributes(
        bool createHandleFirst,
        double opacity,
        Color transparencyKey,
        uint expectedFlags,
        byte expectedAlpha,
        uint expectedKey)
    {
        using Form form = new();
        if (createHandleFirst)
        {
            Assert.NotEqual(IntPtr.Zero, form.Handle);
            Assert.False(IsLayered(form));
        }

        form.Opacity = opacity;
        form.TransparencyKey = transparencyKey;
        Assert.Equal(createHandleFirst, form.IsHandleCreated);
        Assert.NotEqual(IntPtr.Zero, form.Handle);

        Assert.True(IsLayered(form));
        AssertLayeredAttributes(form, expectedFlags, expectedAlpha, expectedKey);
    }

    // Changing opacity and key one at a time on a live window switches the native attributes
    // between alpha-only, alpha plus key and key-only, and restoring full opacity without a key,
    // or clearing the key at full opacity, removes WS_EX_LAYERED from the existing window.
    [WinFormsFact]
    public void Form_TransparencyChangesOnExistingHandle_UpdateLayeredState()
    {
        using Form form = new();
        IntPtr handle = form.Handle;
        Assert.False(IsLayered(form));

        form.Opacity = 0.5;
        Assert.True(IsLayered(form));
        AssertLayeredAttributes(form, LWA_ALPHA, expectedAlpha: 127, expectedKey: 0);

        form.Opacity = 1.0;
        Assert.False(IsLayered(form));

        form.Opacity = 0.5;
        Assert.True(IsLayered(form));
        AssertLayeredAttributes(form, LWA_ALPHA, expectedAlpha: 127, expectedKey: 0);

        form.TransparencyKey = Color.Red;
        Assert.True(IsLayered(form));
        AssertLayeredAttributes(form, LWA_ALPHA | LWA_COLORKEY, expectedAlpha: 127, expectedKey: 0x0000FF);

        form.Opacity = 1.0;
        Assert.True(IsLayered(form));
        AssertLayeredAttributes(form, LWA_COLORKEY, expectedAlpha: 0, expectedKey: 0x0000FF);

        form.TransparencyKey = Color.Empty;
        Assert.False(IsLayered(form));

        // The same native window is updated in place throughout.
        Assert.Equal(handle, form.Handle);
    }

    // Disabling AllowTransparency on a live layered form removes WS_EX_LAYERED. The opacity and
    // key it reset stay reset across handle recreation: re-enabling transparency on a new handle
    // applies fully opaque alpha and no color key rather than the discarded values.
    [WinFormsFact]
    public void Form_AllowTransparencyDisabled_RemovesLayeredStyleAcrossRecreation()
    {
        using RecreatableForm form = new()
        {
            Opacity = 0.5,
            TransparencyKey = Color.Red
        };
        Assert.NotEqual(IntPtr.Zero, form.Handle);
        AssertLayeredAttributes(form, LWA_ALPHA | LWA_COLORKEY, expectedAlpha: 127, expectedKey: 0x0000FF);

        form.AllowTransparency = false;
        Assert.False(IsLayered(form));

        IntPtr oldHandle = form.Handle;
        form.RecreateHandle();
        Assert.NotEqual(oldHandle, form.Handle);
        Assert.False(IsLayered(form));

        form.AllowTransparency = true;
        form.RecreateHandle();
        Assert.True(IsLayered(form));
        AssertLayeredAttributes(form, LWA_ALPHA, expectedAlpha: 255, expectedKey: 0);
    }

    // Recreating the handle of a transparent form destroys the old window and reapplies the
    // layered style and the same alpha and key to the new window; disposing the form then
    // destroys that window too.
    [WinFormsFact]
    public void Form_RecreateHandleAndDispose_ReappliesThenReleasesLayeredWindow()
    {
        using RecreatableForm form = new()
        {
            Opacity = 0.5,
            TransparencyKey = Color.FromArgb(0x12, 0x34, 0x56)
        };

        IntPtr oldHandle = form.Handle;
        AssertLayeredAttributes(form, LWA_ALPHA | LWA_COLORKEY, expectedAlpha: 127, expectedKey: 0x563412);

        form.RecreateHandle();
        IntPtr newHandle = form.Handle;

        Assert.NotEqual(oldHandle, newHandle);
        Assert.False(PInvoke.IsWindow((HWND)oldHandle));
        Assert.True(IsLayered(form));
        AssertLayeredAttributes(form, LWA_ALPHA | LWA_COLORKEY, expectedAlpha: 127, expectedKey: 0x563412);

        form.Dispose();
        Assert.False(form.IsHandleCreated);
        Assert.False(PInvoke.IsWindow((HWND)newHandle));
    }

    // A form that is not top level is never given WS_EX_LAYERED, even when its opacity and key
    // request transparency.
    [WinFormsFact]
    public void Form_NotTopLevel_TransparencyDoesNotLayerWindow()
    {
        using Form form = new()
        {
            TopLevel = false,
            Opacity = 0.5,
            TransparencyKey = Color.Red
        };
        Assert.NotEqual(IntPtr.Zero, form.Handle);

        Assert.False(IsLayered(form));
    }

    private static bool IsLayered(Form form)
    {
        WINDOW_EX_STYLE extendedStyle = unchecked((WINDOW_EX_STYLE)(long)PInvokeCore.GetWindowLong(form, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE));
        return extendedStyle.HasFlag(WINDOW_EX_STYLE.WS_EX_LAYERED);
    }

    private static void AssertLayeredAttributes(Form form, uint expectedFlags, byte expectedAlpha, uint expectedKey)
    {
        Assert.True(
            GetLayeredWindowAttributes(form.Handle, out uint key, out byte alpha, out uint flags),
            $"GetLayeredWindowAttributes failed with error {Marshal.GetLastPInvokeError()}.");

        Assert.Equal(expectedFlags, flags);
        if ((expectedFlags & LWA_ALPHA) != 0)
        {
            Assert.Equal(expectedAlpha, alpha);
        }

        if ((expectedFlags & LWA_COLORKEY) != 0)
        {
            Assert.Equal(expectedKey, key);
        }
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetLayeredWindowAttributes(nint hwnd, out uint pcrKey, out byte pbAlpha, out uint pdwFlags);

    private class RecreatableForm : Form
    {
        public new void RecreateHandle() => base.RecreateHandle();
    }
}
