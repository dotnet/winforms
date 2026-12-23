// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;
using Windows.Win32.Graphics.Dwm;

namespace System.Windows.Forms.Tests;

public partial class FormTests
{
    // DWM caption, text, border and corner attributes were introduced in Windows 11. In high contrast
    // the system may override custom title bar colors, so native values are only compared outside of it.
    private static bool CanReadNativeTitleBarAttributes =>
        OsVersion.IsWindows11_OrGreater() && !SystemInformation.HighContrast;

    private static readonly string[] s_titleBarColorProperties =
    [
        nameof(Form.FormBorderColor),
        nameof(Form.FormCaptionBackColor),
        nameof(Form.FormCaptionTextColor)
    ];

    private static readonly string[] s_titleBarAttributeProperties =
        [.. s_titleBarColorProperties, nameof(Form.FormCornerPreference)];

    public static TheoryData<string> TitleBarColorProperties => new(s_titleBarColorProperties);

    public static IEnumerable<TheoryDataRow<string, Color>> TitleBarColor_Set_TestData()
    {
        foreach (string property in s_titleBarColorProperties)
        {
            yield return new(property, Color.Red);
            yield return new(property, Color.FromArgb(0x12, 0x34, 0x56));
            yield return new(property, Color.FromArgb(0x80, 0x10, 0x20, 0x30));
            yield return new(property, Color.Black);
        }
    }

    public static IEnumerable<TheoryDataRow<string, EventArgs>> TitleBarAttributeChanged_TestData()
    {
        foreach (string property in s_titleBarAttributeProperties)
        {
            yield return new(property, EventArgs.Empty);
            yield return new(property, new EventArgs());
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(TitleBarColor_Set_TestData))]
    public void Form_TitleBarColor_Set_GetReturnsExpected(string property, Color value)
    {
        // Setting a title bar color before the window exists only records it (black is a real
        // color distinct from the empty "use the system default" value), and does not force a handle.
        using Form form = new();
        SetTitleBarColor(form, property, value);
        Assert.Equal(value, GetTitleBarColor(form, property));
        Assert.False(form.IsHandleCreated);

        // Set same.
        SetTitleBarColor(form, property, value);
        Assert.Equal(value, GetTitleBarColor(form, property));
        Assert.False(form.IsHandleCreated);

        // Reset to the default.
        SetTitleBarColor(form, property, Color.Empty);
        Assert.Equal(Color.Empty, GetTitleBarColor(form, property));
        Assert.False(form.IsHandleCreated);
    }

    [WinFormsTheory]
    [MemberData(nameof(TitleBarColorProperties))]
    public void Form_TitleBarColor_SetWithHandler_CallsChangedEvent(string property)
    {
        // Only the matching changed event is raised, once per actual change including the reset to empty,
        // and never for a repeated value or after the handler is removed.
        using Form form = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(form, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };

        AddTitleBarAttributeChanged(form, property, handler);
        int otherCallCount = 0;
        AddOtherTitleBarAttributeChanged(form, property, (sender, e) => otherCallCount++);

        SetTitleBarColor(form, property, Color.Red);
        Assert.Equal(1, callCount);

        SetTitleBarColor(form, property, Color.Red);
        Assert.Equal(1, callCount);

        SetTitleBarColor(form, property, Color.Blue);
        Assert.Equal(2, callCount);

        SetTitleBarColor(form, property, Color.Empty);
        Assert.Equal(Color.Empty, GetTitleBarColor(form, property));
        Assert.Equal(3, callCount);

        SetTitleBarColor(form, property, Color.Empty);
        Assert.Equal(3, callCount);

        RemoveTitleBarAttributeChanged(form, property, handler);
        SetTitleBarColor(form, property, Color.Red);
        Assert.Equal(Color.Red, GetTitleBarColor(form, property));
        Assert.Equal(3, callCount);
        Assert.Equal(0, otherCallCount);
    }

    [WinFormsTheory]
    [MemberData(nameof(TitleBarColorProperties))]
    public void Form_TitleBarColor_SetWithHandle_AppliesToNativeWindow(string property)
    {
        // Changing a title bar color on a form with a (hidden) window pushes it to the existing DWM window without
        // recreating the handle, and resetting to empty removes the custom color again. The exact native
        // value written by a live reset is intentionally not asserted here; restoring the untouched system
        // default is verified through handle recreation instead.
        using Form form = new();
        CreateHiddenHandle(form);
        IntPtr handle = form.Handle;
        DWMWINDOWATTRIBUTE attribute = GetTitleBarColorAttribute(property);

        int createdCallCount = 0;
        form.HandleCreated += (sender, e) => createdCallCount++;
        int styleChangedCallCount = 0;
        form.StyleChanged += (sender, e) => styleChangedCallCount++;

        Color first = Color.FromArgb(0x12, 0x34, 0x56);
        SetTitleBarColor(form, property, first);
        Assert.Equal(first, GetTitleBarColor(form, property));
        AssertNativeColor(form, attribute, first);

        Color second = Color.FromArgb(0x65, 0x43, 0x21);
        SetTitleBarColor(form, property, second);
        Assert.Equal(second, GetTitleBarColor(form, property));
        AssertNativeColor(form, attribute, second);

        SetTitleBarColor(form, property, Color.Empty);
        Assert.Equal(Color.Empty, GetTitleBarColor(form, property));
        AssertNativeColorReset(form, attribute, second, nativeDefault: null);

        Assert.Equal(handle, form.Handle);
        Assert.Equal(0, createdCallCount);
        Assert.Equal(0, styleChangedCallCount);
    }

    [WinFormsTheory]
    [MemberData(nameof(TitleBarAttributeChanged_TestData))]
    public void Form_OnTitleBarAttributeChanged_Invoke_CallsChangedEvent(string property, EventArgs eventArgs)
    {
        // Each protected On...Changed method raises only its own event with the supplied arguments.
        using SubForm form = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(form, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        int otherCallCount = 0;
        AddOtherTitleBarAttributeChanged(form, property, (sender, e) => otherCallCount++);

        switch (property)
        {
            case nameof(Form.FormBorderColor):
                form.FormBorderColorChanged += handler;
                form.OnFormBorderColorChanged(eventArgs);
                Assert.Equal(1, callCount);
                form.FormBorderColorChanged -= handler;
                form.OnFormBorderColorChanged(eventArgs);
                break;
            case nameof(Form.FormCaptionBackColor):
                form.FormCaptionBackColorChanged += handler;
                form.OnFormCaptionBackColorChanged(eventArgs);
                Assert.Equal(1, callCount);
                form.FormCaptionBackColorChanged -= handler;
                form.OnFormCaptionBackColorChanged(eventArgs);
                break;
            case nameof(Form.FormCaptionTextColor):
                form.FormCaptionTextColorChanged += handler;
                form.OnFormCaptionTextColorChanged(eventArgs);
                Assert.Equal(1, callCount);
                form.FormCaptionTextColorChanged -= handler;
                form.OnFormCaptionTextColorChanged(eventArgs);
                break;
            case nameof(Form.FormCornerPreference):
                form.FormCornerPreferenceChanged += handler;
                form.OnFormCornerPreferenceChanged(eventArgs);
                Assert.Equal(1, callCount);
                form.FormCornerPreferenceChanged -= handler;
                form.OnFormCornerPreferenceChanged(eventArgs);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(property));
        }

        Assert.Equal(1, callCount);
        Assert.Equal(0, otherCallCount);
        Assert.False(form.IsHandleCreated);
    }

    [WinFormsFact]
    public void Form_TitleBarAttributes_RecreateHandle_ReappliesConfiguredValues()
    {
        // Title bar colors and corner preference chosen before the window exists are applied when it is
        // created, survive handle recreation, and are no longer reapplied once reset to their defaults, so the
        // recreated window matches the native defaults of a window that was never customized.
        Color border = Color.FromArgb(0x11, 0x22, 0x33);
        Color captionBack = Color.FromArgb(0x44, 0x55, 0x66);
        Color captionText = Color.FromArgb(0x77, 0x88, 0x99);

        uint? borderDefault;
        uint? captionBackDefault;
        uint? captionTextDefault;
        using (Form plainForm = new())
        {
            CreateHiddenHandle(plainForm);
            borderDefault = TryGetNativeAttribute(plainForm, DWMWINDOWATTRIBUTE.DWMWA_BORDER_COLOR, out uint value) ? value : null;
            captionBackDefault = TryGetNativeAttribute(plainForm, DWMWINDOWATTRIBUTE.DWMWA_CAPTION_COLOR, out value) ? value : null;
            captionTextDefault = TryGetNativeAttribute(plainForm, DWMWINDOWATTRIBUTE.DWMWA_TEXT_COLOR, out value) ? value : null;
        }

        using SubForm form = new()
        {
            FormBorderColor = border,
            FormCaptionBackColor = captionBack,
            FormCaptionTextColor = captionText,
            FormCornerPreference = FormCornerPreference.DoNotRound
        };

        Assert.False(form.IsHandleCreated);
        CreateHiddenHandle(form);
        AssertNativeTitleBarAttributes(form, border, captionBack, captionText, FormCornerPreference.DoNotRound);

        IntPtr handleBefore = form.Handle;
        RecreateHiddenHandle(form);
        Assert.NotEqual(handleBefore, form.Handle);
        Assert.Equal(border, form.FormBorderColor);
        Assert.Equal(captionBack, form.FormCaptionBackColor);
        Assert.Equal(captionText, form.FormCaptionTextColor);
        Assert.Equal(FormCornerPreference.DoNotRound, form.FormCornerPreference);
        AssertNativeTitleBarAttributes(form, border, captionBack, captionText, FormCornerPreference.DoNotRound);

        form.FormBorderColor = Color.Empty;
        form.FormCaptionBackColor = Color.Empty;
        form.FormCaptionTextColor = Color.Empty;
        form.FormCornerPreference = FormCornerPreference.Default;

        handleBefore = form.Handle;
        RecreateHiddenHandle(form);
        Assert.NotEqual(handleBefore, form.Handle);
        Assert.Equal(Color.Empty, form.FormBorderColor);
        Assert.Equal(Color.Empty, form.FormCaptionBackColor);
        Assert.Equal(Color.Empty, form.FormCaptionTextColor);
        Assert.Equal(FormCornerPreference.Default, form.FormCornerPreference);

        AssertNativeColorReset(form, DWMWINDOWATTRIBUTE.DWMWA_BORDER_COLOR, border, borderDefault);
        AssertNativeColorReset(form, DWMWINDOWATTRIBUTE.DWMWA_CAPTION_COLOR, captionBack, captionBackDefault);
        AssertNativeColorReset(form, DWMWINDOWATTRIBUTE.DWMWA_TEXT_COLOR, captionText, captionTextDefault);
        AssertNativeCornerPreference(form, (int)DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_DEFAULT);
    }

    [WinFormsTheory]
    [EnumData<FormCornerPreference>]
    public void Form_FormCornerPreference_Set_GetReturnsExpected(FormCornerPreference value)
    {
        // Every defined corner preference is recorded without forcing a window handle.
        using Form form = new() { FormCornerPreference = value };
        Assert.Equal(value, form.FormCornerPreference);
        Assert.False(form.IsHandleCreated);

        // Set same.
        form.FormCornerPreference = value;
        Assert.Equal(value, form.FormCornerPreference);
        Assert.False(form.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(4)]
    [InlineData(int.MaxValue)]
    public void Form_FormCornerPreference_SetInvalid_ThrowsArgumentOutOfRangeException(int value)
    {
        // Undefined corner preferences are rejected without changing the current value or raising the event.
        using Form form = new() { FormCornerPreference = FormCornerPreference.Round };
        int callCount = 0;
        form.FormCornerPreferenceChanged += (sender, e) => callCount++;

        Assert.Throws<ArgumentOutOfRangeException>("value", () => form.FormCornerPreference = (FormCornerPreference)value);
        Assert.Equal(FormCornerPreference.Round, form.FormCornerPreference);
        Assert.Equal(0, callCount);
        Assert.False(form.IsHandleCreated);
    }

    [WinFormsFact]
    public void Form_FormCornerPreference_SetWithHandler_CallsFormCornerPreferenceChanged()
    {
        // Only FormCornerPreferenceChanged is raised, once per actual change and not for repeated values.
        using Form form = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(form, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };

        form.FormCornerPreferenceChanged += handler;
        int otherCallCount = 0;
        AddOtherTitleBarAttributeChanged(form, nameof(Form.FormCornerPreference), (sender, e) => otherCallCount++);

        form.FormCornerPreference = FormCornerPreference.Default;
        Assert.Equal(0, callCount);

        form.FormCornerPreference = FormCornerPreference.Round;
        Assert.Equal(1, callCount);

        form.FormCornerPreference = FormCornerPreference.Round;
        Assert.Equal(1, callCount);

        form.FormCornerPreference = FormCornerPreference.RoundSmall;
        Assert.Equal(2, callCount);

        form.FormCornerPreference = FormCornerPreference.Default;
        Assert.Equal(3, callCount);

        form.FormCornerPreferenceChanged -= handler;
        form.FormCornerPreference = FormCornerPreference.DoNotRound;
        Assert.Equal(FormCornerPreference.DoNotRound, form.FormCornerPreference);
        Assert.Equal(3, callCount);
        Assert.Equal(0, otherCallCount);
    }

    [WinFormsTheory]
    [EnumData<FormCornerPreference>]
    public void Form_FormCornerPreference_SetWithHandle_AppliesToNativeWindow(FormCornerPreference value)
    {
        // Changing the corner preference on a form with a (hidden) window updates the DWM window in place.
        using Form form = new();
        CreateHiddenHandle(form);
        IntPtr handle = form.Handle;

        // Start from a different value so that every row, including Default, performs a real change.
        FormCornerPreference other = value == FormCornerPreference.Round ? FormCornerPreference.DoNotRound : FormCornerPreference.Round;
        form.FormCornerPreference = other;
        form.FormCornerPreference = value;

        Assert.Equal(value, form.FormCornerPreference);
        Assert.Equal(handle, form.Handle);
        AssertNativeCornerPreference(form, (int)value);
    }

    [WinFormsTheory]
    [EnumData<ScreenCaptureMode>]
    public void Form_FormScreenCaptureMode_Set_GetReturnsExpected(ScreenCaptureMode value)
    {
        // Every defined capture mode is recorded on a top-level form without forcing a window handle.
        using Form form = new() { FormScreenCaptureMode = value };
        Assert.Equal(value, form.FormScreenCaptureMode);
        Assert.False(form.IsHandleCreated);

        // Set same.
        form.FormScreenCaptureMode = value;
        Assert.Equal(value, form.FormScreenCaptureMode);
        Assert.False(form.IsHandleCreated);
    }

    [WinFormsTheory]
    [EnumData<ScreenCaptureMode>]
    public void Form_FormScreenCaptureMode_SetWithHandle_AppliesDisplayAffinity(ScreenCaptureMode value)
    {
        // Changing the capture mode on a form with a (hidden) window updates the window's display affinity in place,
        // and returning to Allow clears the restriction.
        using Form form = new();
        CreateHiddenHandle(form);
        IntPtr handle = form.Handle;

        form.FormScreenCaptureMode = value;
        Assert.Equal(value, form.FormScreenCaptureMode);

        // Excluding a window from capture is only supported starting with Windows 10 version 2004.
        if (value != ScreenCaptureMode.HideWindow || OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
        {
            Assert.Equal(ToDisplayAffinity(value), GetDisplayAffinity(form));
        }

        form.FormScreenCaptureMode = ScreenCaptureMode.Allow;
        Assert.Equal(ScreenCaptureMode.Allow, form.FormScreenCaptureMode);
        Assert.Equal((uint)WINDOW_DISPLAY_AFFINITY.WDA_NONE, GetDisplayAffinity(form));
        Assert.Equal(handle, form.Handle);
    }

    [WinFormsFact]
    public void Form_FormScreenCaptureMode_RecreateHandle_ReappliesDisplayAffinity()
    {
        // A capture mode chosen before the window exists is applied when it is created, survives handle
        // recreation, and is not reapplied after it is reset to Allow.
        using SubForm form = new() { FormScreenCaptureMode = ScreenCaptureMode.HideContent };
        Assert.False(form.IsHandleCreated);

        CreateHiddenHandle(form);
        Assert.Equal((uint)WINDOW_DISPLAY_AFFINITY.WDA_MONITOR, GetDisplayAffinity(form));

        IntPtr handleBefore = form.Handle;
        RecreateHiddenHandle(form);
        Assert.NotEqual(handleBefore, form.Handle);
        Assert.Equal(ScreenCaptureMode.HideContent, form.FormScreenCaptureMode);
        Assert.Equal((uint)WINDOW_DISPLAY_AFFINITY.WDA_MONITOR, GetDisplayAffinity(form));

        form.FormScreenCaptureMode = ScreenCaptureMode.Allow;
        Assert.Equal((uint)WINDOW_DISPLAY_AFFINITY.WDA_NONE, GetDisplayAffinity(form));

        handleBefore = form.Handle;
        RecreateHiddenHandle(form);
        Assert.NotEqual(handleBefore, form.Handle);
        Assert.Equal(ScreenCaptureMode.Allow, form.FormScreenCaptureMode);
        Assert.Equal((uint)WINDOW_DISPLAY_AFFINITY.WDA_NONE, GetDisplayAffinity(form));
    }

    [WinFormsFact]
    public void Form_FormScreenCaptureMode_SetCurrentValueNotTopLevel_DoesNotThrow()
    {
        // Assigning the current capture mode to a non-top-level form is a no-op rather than an error.
        using Form form = new() { TopLevel = false };
        form.FormScreenCaptureMode = ScreenCaptureMode.Allow;
        Assert.Equal(ScreenCaptureMode.Allow, form.FormScreenCaptureMode);
        Assert.Throws<InvalidOperationException>(() => form.FormScreenCaptureMode = ScreenCaptureMode.HideContent);
        Assert.Equal(ScreenCaptureMode.Allow, form.FormScreenCaptureMode);
    }

    private static void AssertNativeTitleBarAttributes(
        Form form,
        Color border,
        Color captionBack,
        Color captionText,
        FormCornerPreference cornerPreference)
    {
        AssertNativeColor(form, DWMWINDOWATTRIBUTE.DWMWA_BORDER_COLOR, border);
        AssertNativeColor(form, DWMWINDOWATTRIBUTE.DWMWA_CAPTION_COLOR, captionBack);
        AssertNativeColor(form, DWMWINDOWATTRIBUTE.DWMWA_TEXT_COLOR, captionText);
        AssertNativeCornerPreference(form, (int)cornerPreference);
    }

    // Creates the native window without showing or activating it. Form applies title bar attributes and display
    // affinity when the handle is created, independent of visibility, so no focus or foreground change is needed.
    // A launcher can request a minimized or maximized start, which Form adopts on creation and would restore with
    // a window placement that shows the window when the handle is recreated; keep the state Normal to avoid that.
    private static void CreateHiddenHandle(Form form)
    {
        Assert.NotEqual(IntPtr.Zero, form.Handle);
        Assert.True(form.IsHandleCreated);
        form.WindowState = FormWindowState.Normal;
        AssertWindowHidden(form);
    }

    // Every window creation re-reads the launcher's startup state, so it is normalized before each recreation too.
    private static void RecreateHiddenHandle(SubForm form)
    {
        form.WindowState = FormWindowState.Normal;
        form.RecreateHandle();
        form.WindowState = FormWindowState.Normal;
        AssertWindowHidden(form);
    }

    private static void AssertWindowHidden(Form form)
    {
        Assert.False(form.Visible);
        Assert.False(PInvoke.IsWindowVisible(form));
    }

    private static uint ToColorRef(Color color) => (uint)ColorTranslator.ToWin32(color);

    private static uint ToDisplayAffinity(ScreenCaptureMode mode) => mode switch
    {
        ScreenCaptureMode.Allow => (uint)WINDOW_DISPLAY_AFFINITY.WDA_NONE,
        ScreenCaptureMode.HideWindow => (uint)WINDOW_DISPLAY_AFFINITY.WDA_EXCLUDEFROMCAPTURE,
        ScreenCaptureMode.HideContent => (uint)WINDOW_DISPLAY_AFFINITY.WDA_MONITOR,
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };

    private static void AssertNativeColor(Form form, DWMWINDOWATTRIBUTE attribute, Color expected)
    {
        if (TryGetNativeAttribute(form, attribute, out uint actual))
        {
            Assert.Equal(ToColorRef(expected), actual);
        }
    }

    // After a reset the custom color must be gone and, when a default is supplied (the untouched native value of
    // a never-customized window could be read), the window must report that same system default again.
    private static void AssertNativeColorReset(Form form, DWMWINDOWATTRIBUTE attribute, Color removed, uint? nativeDefault)
    {
        if (TryGetNativeAttribute(form, attribute, out uint actual))
        {
            Assert.NotEqual(ToColorRef(removed), actual);
            if (nativeDefault is uint expected)
            {
                Assert.Equal(expected, actual);
            }
        }
    }

    private static void AssertNativeCornerPreference(Form form, int expected)
    {
        if (TryGetNativeAttribute(form, DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE, out uint actual))
        {
            Assert.Equal((uint)expected, actual);
        }
    }

    // These DWM attributes are documented for DwmSetWindowAttribute only, and some Windows builds reject reading
    // them back. Exact native values are therefore verified only where DWM reports a successful read; the managed
    // property, reset and handle recreation contract is asserted unconditionally by the callers.
    private static unsafe bool TryGetNativeAttribute(Form form, DWMWINDOWATTRIBUTE attribute, out uint value)
    {
        uint result = 0;
        bool succeeded = CanReadNativeTitleBarAttributes
            && PInvoke.DwmGetWindowAttribute(form.HWND, attribute, &result, sizeof(uint)).Succeeded;

        value = result;
        return succeeded;
    }

    private static unsafe uint GetDisplayAffinity(Form form)
    {
        uint affinity = uint.MaxValue;
        Assert.True(PInvoke.GetWindowDisplayAffinity(form.HWND, &affinity), "GetWindowDisplayAffinity failed.");
        return affinity;
    }

    private static DWMWINDOWATTRIBUTE GetTitleBarColorAttribute(string property) => property switch
    {
        nameof(Form.FormBorderColor) => DWMWINDOWATTRIBUTE.DWMWA_BORDER_COLOR,
        nameof(Form.FormCaptionBackColor) => DWMWINDOWATTRIBUTE.DWMWA_CAPTION_COLOR,
        nameof(Form.FormCaptionTextColor) => DWMWINDOWATTRIBUTE.DWMWA_TEXT_COLOR,
        _ => throw new ArgumentOutOfRangeException(nameof(property))
    };

    private static Color GetTitleBarColor(Form form, string property) => property switch
    {
        nameof(Form.FormBorderColor) => form.FormBorderColor,
        nameof(Form.FormCaptionBackColor) => form.FormCaptionBackColor,
        nameof(Form.FormCaptionTextColor) => form.FormCaptionTextColor,
        _ => throw new ArgumentOutOfRangeException(nameof(property))
    };

    private static void SetTitleBarColor(Form form, string property, Color value)
    {
        switch (property)
        {
            case nameof(Form.FormBorderColor):
                form.FormBorderColor = value;
                break;
            case nameof(Form.FormCaptionBackColor):
                form.FormCaptionBackColor = value;
                break;
            case nameof(Form.FormCaptionTextColor):
                form.FormCaptionTextColor = value;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(property));
        }
    }

    private static void AddTitleBarAttributeChanged(Form form, string property, EventHandler handler)
    {
        switch (property)
        {
            case nameof(Form.FormBorderColor):
                form.FormBorderColorChanged += handler;
                break;
            case nameof(Form.FormCaptionBackColor):
                form.FormCaptionBackColorChanged += handler;
                break;
            case nameof(Form.FormCaptionTextColor):
                form.FormCaptionTextColorChanged += handler;
                break;
            case nameof(Form.FormCornerPreference):
                form.FormCornerPreferenceChanged += handler;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(property));
        }
    }

    private static void AddOtherTitleBarAttributeChanged(Form form, string property, EventHandler handler)
    {
        foreach (string other in s_titleBarAttributeProperties)
        {
            if (other != property)
            {
                AddTitleBarAttributeChanged(form, other, handler);
            }
        }
    }

    private static void RemoveTitleBarAttributeChanged(Form form, string property, EventHandler handler)
    {
        switch (property)
        {
            case nameof(Form.FormBorderColor):
                form.FormBorderColorChanged -= handler;
                break;
            case nameof(Form.FormCaptionBackColor):
                form.FormCaptionBackColorChanged -= handler;
                break;
            case nameof(Form.FormCaptionTextColor):
                form.FormCaptionTextColorChanged -= handler;
                break;
            case nameof(Form.FormCornerPreference):
                form.FormCornerPreferenceChanged -= handler;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(property));
        }
    }

    public partial class SubForm
    {
        public new void OnFormBorderColorChanged(EventArgs e) => base.OnFormBorderColorChanged(e);

        public new void OnFormCaptionBackColorChanged(EventArgs e) => base.OnFormCaptionBackColorChanged(e);

        public new void OnFormCaptionTextColorChanged(EventArgs e) => base.OnFormCaptionTextColorChanged(e);

        public new void OnFormCornerPreferenceChanged(EventArgs e) => base.OnFormCornerPreferenceChanged(e);

        public new void RecreateHandle() => base.RecreateHandle();
    }
}
