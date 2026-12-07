// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;

namespace System.Windows.Forms.Tests;

#if NET11_0_OR_GREATER
// Keyboard messages in these tests are synthesized with Message.Create and passed to the
// component's in-process message processing. No OS-level input is generated.
public class KioskModeManagerKeyboardTests
{
    private const int RepeatFlag = 1 << 30;

    private static readonly Keys[] s_modifierKeys =
    [
        Keys.ShiftKey, Keys.LShiftKey, Keys.RShiftKey,
        Keys.ControlKey, Keys.LControlKey, Keys.RControlKey,
        Keys.Menu, Keys.LMenu, Keys.RMenu
    ];

    private Rectangle _originalBounds;

    // Scenario: with default settings, pressing F11 in the managed form enters fullscreen
    // mode and pressing it again restores the form to its original state.
    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_DefaultToggleKey_EntersAndExitsFullScreen()
    {
        using Form form = CreateForm();
        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        Assert.Equal(Keys.F11, manager.ToggleFullScreenKeys);

        ProcessKeyDown(manager, form.Handle, Keys.F11);
        Assert.True(manager.FullScreen);
        Assert.Equal(FormBorderStyle.None, form.FormBorderStyle);

        ProcessKeyDown(manager, form.Handle, Keys.F11);
        AssertRestored(manager, form);
    }

    // Scenario: setting ToggleFullScreenKeys to Keys.None disables key-based toggling, so F11
    // no longer enters fullscreen mode.
    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_ToggleKeysNone_F11DoesNotEnterFullScreen()
    {
        using Form form = CreateForm();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            ToggleFullScreenKeys = Keys.None
        };

        ProcessKeyDown(manager, form.Handle, Keys.F11);

        AssertRestored(manager, form);
    }

    // Scenario: setting ToggleFullScreenKeys to Keys.None disables key-based toggling, so F11
    // does not exit fullscreen mode that was entered programmatically.
    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_ToggleKeysNone_F11DoesNotExitFullScreen()
    {
        using Form form = CreateForm();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            ToggleFullScreenKeys = Keys.None,
            FullScreen = true
        };

        ProcessKeyDown(manager, form.Handle, Keys.F11);

        Assert.True(manager.FullScreen);
        Assert.Equal(FormBorderStyle.None, form.FormBorderStyle);
    }

    // Scenario: after the shortcut is changed, the previous default key is no longer bound and
    // only the new key toggles fullscreen mode.
    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_ToggleKeysChanged_OnlyNewKeyToggles()
    {
        using Form form = CreateForm();
        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        manager.ToggleFullScreenKeys = Keys.F5;

        ProcessKeyDown(manager, form.Handle, Keys.F11);
        Assert.False(manager.FullScreen);

        ProcessKeyDown(manager, form.Handle, Keys.F5);
        Assert.True(manager.FullScreen);

        ProcessKeyDown(manager, form.Handle, Keys.F11);
        Assert.True(manager.FullScreen);

        ProcessKeyDown(manager, form.Handle, Keys.F5);
        AssertRestored(manager, form);
    }

    // Scenario: the configured combination must match exactly, so the bare key code or a
    // different modifier set does not toggle fullscreen mode.
    [WinFormsTheory]
    [InlineData(Keys.Control | Keys.F11, Keys.F11)]
    [InlineData(Keys.Control | Keys.F11, Keys.Shift | Keys.F11)]
    [InlineData(Keys.Control | Keys.F11, Keys.Control | Keys.Shift | Keys.F11)]
    [InlineData(Keys.F11, Keys.Control | Keys.F11)]
    [InlineData(Keys.F11, Keys.Alt | Keys.F11)]
    public void KioskModeManager_ProcessKeyboardActivity_ModifierMismatch_DoesNotToggle(Keys toggleKeys, Keys pressedKeys)
    {
        using Form form = CreateForm();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            ToggleFullScreenKeys = toggleKeys
        };

        manager.TestAccessor.Dynamic.ProcessKeyboardActivity(pressedKeys, false);
        Assert.False(manager.FullScreen);

        manager.FullScreen = true;
        manager.TestAccessor.Dynamic.ProcessKeyboardActivity(pressedKeys, false);
        Assert.True(manager.FullScreen);
    }

    // Scenario: Escape exits fullscreen by default and restores the form state saved on entry.
    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_EscapeWhileFullScreen_ExitsFullScreen()
    {
        using Form form = CreateForm();
        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        Assert.True(manager.EscapeExitsFullScreen);

        ProcessKeyDown(manager, form.Handle, Keys.F11);
        Assert.True(manager.FullScreen);

        int fullScreenChangedCount = 0;
        manager.FullScreenChanged += (sender, e) => fullScreenChangedCount++;

        ProcessKeyDown(manager, form.Handle, Keys.Escape);

        AssertRestored(manager, form);
        Assert.Equal(1, fullScreenChangedCount);
    }

    // Scenario: Escape only exits fullscreen mode; it never enters it.
    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_EscapeWhileNotFullScreen_DoesNothing()
    {
        using Form form = CreateForm();
        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        int fullScreenChangedCount = 0;
        manager.FullScreenChanged += (sender, e) => fullScreenChangedCount++;

        ProcessKeyDown(manager, form.Handle, Keys.Escape);

        AssertRestored(manager, form);
        Assert.Equal(0, fullScreenChangedCount);
    }

    // Scenario: when EscapeExitsFullScreen is disabled, Escape leaves the form in fullscreen
    // mode while the configured shortcut can still exit it.
    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_EscapeExitsFullScreenFalse_EscapeDoesNotExit()
    {
        using Form form = CreateForm();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            EscapeExitsFullScreen = false,
            FullScreen = true
        };

        ProcessKeyDown(manager, form.Handle, Keys.Escape);
        Assert.True(manager.FullScreen);
        Assert.Equal(FormBorderStyle.None, form.FormBorderStyle);

        ProcessKeyDown(manager, form.Handle, Keys.F11);
        AssertRestored(manager, form);
    }

    // Scenario: Escape remains an exit path when key-based toggling is disabled, so kiosk
    // applications that enter fullscreen programmatically can still be left with Escape.
    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_ToggleKeysNone_EscapeStillExits()
    {
        using Form form = CreateForm();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            ToggleFullScreenKeys = Keys.None,
            FullScreen = true
        };

        ProcessKeyDown(manager, form.Handle, Keys.Escape);

        AssertRestored(manager, form);
    }

    // Scenario: only an unmodified Escape exits fullscreen mode; Escape combined with any
    // modifier is ignored.
    [WinFormsTheory]
    [InlineData(Keys.Shift)]
    [InlineData(Keys.Control)]
    [InlineData(Keys.Alt)]
    [InlineData(Keys.Control | Keys.Shift)]
    public void KioskModeManager_ProcessKeyboardActivity_ModifiedEscape_DoesNotExit(Keys modifiers)
    {
        using Form form = CreateForm();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            FullScreen = true
        };

        manager.TestAccessor.Dynamic.ProcessKeyboardActivity(Keys.Escape | modifiers, false);
        Assert.True(manager.FullScreen);

        manager.TestAccessor.Dynamic.ProcessKeyboardActivity(Keys.Escape, false);
        AssertRestored(manager, form);
    }

    // Scenario: an auto-repeated Escape key-down is ignored, matching how repeats are ignored
    // for the toggle shortcut.
    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_RepeatedEscape_DoesNotExit()
    {
        using Form form = CreateForm();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            FullScreen = true
        };

        ProcessKeyDown(manager, form.Handle, Keys.Escape, RepeatFlag);

        Assert.True(manager.FullScreen);
    }

    // Scenario: when Escape is configured as the toggle shortcut, it acts as a toggle and can
    // therefore enter fullscreen mode as well as leave it.
    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_EscapeAsToggleKeys_TogglesFullScreen()
    {
        using Form form = CreateForm();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            ToggleFullScreenKeys = Keys.Escape
        };

        ProcessKeyDown(manager, form.Handle, Keys.Escape);
        Assert.True(manager.FullScreen);

        ProcessKeyDown(manager, form.Handle, Keys.Escape);
        AssertRestored(manager, form);
    }

    // Scenario: system key-down messages (such as F10) are evaluated like regular key-down
    // messages.
    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_SysKeyDown_TogglesFullScreen()
    {
        using Form form = CreateForm();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            ToggleFullScreenKeys = Keys.F10
        };

        ProcessMessage(manager, form.Handle, PInvokeCore.WM_SYSKEYDOWN, Keys.F10);
        Assert.True(manager.FullScreen);

        ProcessMessage(manager, form.Handle, PInvokeCore.WM_SYSKEYDOWN, Keys.F10);
        AssertRestored(manager, form);
    }

    // Scenario: keys are evaluated while a child control of the managed form has focus, so the
    // shortcut and Escape work from the control that receives keyboard input.
    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_FromChildControl_HandlesKeys()
    {
        using Form form = CreateForm();
        using Panel panel = new();
        using TextBox textBox = new();
        panel.Controls.Add(textBox);
        form.Controls.Add(panel);
        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        // Create handles parent-first so the child windows are parented to the form rather
        // than the parking window.
        _ = panel.Handle;
        Assert.True(PInvoke.IsChild(form, textBox));

        ProcessKeyDown(manager, textBox.Handle, Keys.F11);
        Assert.True(manager.FullScreen);

        ProcessKeyDown(manager, textBox.Handle, Keys.Escape);
        AssertRestored(manager, form);
    }

    // Scenario: when the component is placed on a UserControl, keys that target other controls
    // on the same parent form are still evaluated because the parent form is managed.
    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_UserControlContainer_HandlesKeysFromFormControls()
    {
        using Form form = CreateForm();
        using UserControl userControl = new();
        using Button siblingButton = new();
        form.Controls.Add(userControl);
        form.Controls.Add(siblingButton);
        using KioskModeManager manager = new()
        {
            ContainerControl = userControl
        };

        Assert.True(PInvoke.IsChild(form, siblingButton));
        Assert.False(PInvoke.IsChild(userControl, siblingButton));

        ProcessKeyDown(manager, siblingButton.Handle, Keys.F11);
        Assert.True(manager.FullScreen);

        ProcessKeyDown(manager, userControl.Handle, Keys.Escape);
        AssertRestored(manager, form);
    }

    // Scenario: keys that target a window outside the managed form, such as another top-level
    // form, an owned form, or a control on another form, pass through the attached application
    // message filter without being consumed and without changing the fullscreen state.
    [WinFormsFact]
    public void KioskModeManager_MessageFilter_FromUnrelatedWindow_IgnoresKeys()
    {
        using Form form = CreateForm();
        using Form otherForm = new();
        using TextBox otherTextBox = new();
        otherForm.Controls.Add(otherTextBox);
        using Form ownedForm = new()
        {
            Owner = form
        };
        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        _ = otherForm.Handle;
        Assert.True(PInvoke.IsChild(otherForm, otherTextBox));

        IMessageFilter filter = manager.TestAccessor.Dynamic._messageFilter;
        Assert.Contains(filter, GetCurrentThreadMessageFilters());

        foreach (nint hwnd in new[] { otherForm.Handle, otherTextBox.Handle, ownedForm.Handle, 0 })
        {
            Message message = CreateKeyDown(hwnd, Keys.F11);
            Assert.False(PreFilter(filter, ref message));
            Assert.False(manager.FullScreen);
        }

        manager.FullScreen = true;

        foreach (nint hwnd in new[] { otherForm.Handle, otherTextBox.Handle, ownedForm.Handle, 0 })
        {
            Message message = CreateKeyDown(hwnd, Keys.Escape);
            Assert.False(PreFilter(filter, ref message));
            Assert.True(manager.FullScreen);
        }
    }

    // Scenario: key-up and character messages for the shortcut or Escape do not change the
    // fullscreen state; only key-down messages are evaluated.
    [WinFormsTheory]
    [InlineData(Keys.F11)]
    [InlineData(Keys.Escape)]
    public void KioskModeManager_ProcessMessage_NonKeyDownMessages_DoNotChangeState(Keys key)
    {
        using Form form = CreateForm();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            FullScreen = true
        };

        foreach (uint msg in new[] { PInvokeCore.WM_KEYUP, PInvokeCore.WM_SYSKEYUP, PInvokeCore.WM_CHAR })
        {
            Assert.False(ProcessMessage(manager, form.Handle, msg, key));
            Assert.True(manager.FullScreen);
        }
    }

    // Scenario: keyboard handling uses an application message filter scoped to the component's
    // lifetime, not a global hook; detaching the container stops key handling.
    [WinFormsFact]
    public void KioskModeManager_ContainerControl_SetNull_StopsHandlingKeys()
    {
        using Form form = CreateForm();
        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        IMessageFilter filter = manager.TestAccessor.Dynamic._messageFilter;
        Assert.NotNull(filter);
        Assert.Contains(filter, GetCurrentThreadMessageFilters());

        manager.ContainerControl = null;
        Assert.Null(manager.TestAccessor.Dynamic._messageFilter);
        Assert.DoesNotContain(filter, GetCurrentThreadMessageFilters());

        Message message = CreateKeyDown(form.Handle, Keys.F11);
        Assert.False(PreFilter(filter, ref message));
        Assert.False(manager.FullScreen);
    }

    // Scenario: disposing the component unregisters its application message filter so the
    // application no longer routes keys to it.
    [WinFormsFact]
    public void KioskModeManager_Dispose_RemovesApplicationMessageFilter()
    {
        using Form form = CreateForm();
        KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        IMessageFilter filter = manager.TestAccessor.Dynamic._messageFilter;
        Assert.Contains(filter, GetCurrentThreadMessageFilters());

        manager.Dispose();

        Assert.Null(manager.TestAccessor.Dynamic._messageFilter);
        Assert.DoesNotContain(filter, GetCurrentThreadMessageFilters());
    }

    // Scenario: keys dispatched through the component's application message filter to the
    // managed form toggle fullscreen mode, confirming the filter is the input path.
    [WinFormsFact]
    public void KioskModeManager_MessageFilter_KeyDownForManagedForm_TogglesFullScreen()
    {
        using Form form = CreateForm();
        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        IMessageFilter filter = manager.TestAccessor.Dynamic._messageFilter;

        Message message = CreateKeyDown(form.Handle, Keys.F11);
        PreFilter(filter, ref message);
        Assert.True(manager.FullScreen);

        message = CreateKeyDown(form.Handle, Keys.Escape);
        PreFilter(filter, ref message);
        AssertRestored(manager, form);
    }

    // Scenario: two components on the same form with different shortcuts each respond only to
    // their own shortcut.
    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_TwoManagersWithDifferentKeys_EachRespondsToOwnKey()
    {
        using Form form = CreateForm();
        using KioskModeManager f11Manager = new()
        {
            ContainerControl = form
        };
        using KioskModeManager f5Manager = new()
        {
            ContainerControl = form,
            ToggleFullScreenKeys = Keys.F5
        };

        ProcessKeyDown(f11Manager, form.Handle, Keys.F11);
        ProcessKeyDown(f5Manager, form.Handle, Keys.F11);

        Assert.True(f11Manager.FullScreen);
        Assert.False(f5Manager.FullScreen);

        ProcessKeyDown(f11Manager, form.Handle, Keys.F11);
        ProcessKeyDown(f5Manager, form.Handle, Keys.F11);

        Assert.False(f11Manager.FullScreen);
        Assert.False(f5Manager.FullScreen);
        AssertRestored(f11Manager, form);

        ProcessKeyDown(f11Manager, form.Handle, Keys.F5);
        ProcessKeyDown(f5Manager, form.Handle, Keys.F5);

        Assert.False(f11Manager.FullScreen);
        Assert.True(f5Manager.FullScreen);

        ProcessKeyDown(f11Manager, form.Handle, Keys.F5);
        ProcessKeyDown(f5Manager, form.Handle, Keys.F5);

        Assert.False(f11Manager.FullScreen);
        AssertRestored(f5Manager, form);
    }

    // Scenario: a native child window that has no WinForms control (for example, one hosted by
    // interop code) is still inside the managed form, so keys targeting it are evaluated.
    [WinFormsFact]
    public void KioskModeManager_MessageFilter_FromNativeChildWindow_HandlesKeys()
    {
        using Form form = CreateForm();
        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        NativeWindow nativeChild = new();
        nativeChild.CreateHandle(new CreateParams
        {
            Parent = form.Handle,
            Style = (int)WINDOW_STYLE.WS_CHILD
        });

        try
        {
            Assert.Null(Control.FromHandle(nativeChild.Handle));
            Assert.True(PInvoke.IsChild(form, nativeChild));

            IMessageFilter filter = manager.TestAccessor.Dynamic._messageFilter;

            Message message = CreateKeyDown(nativeChild.Handle, Keys.F11);
            PreFilter(filter, ref message);
            Assert.True(manager.FullScreen);

            message = CreateKeyDown(nativeChild.Handle, Keys.Escape);
            PreFilter(filter, ref message);
            AssertRestored(manager, form);
        }
        finally
        {
            nativeChild.DestroyHandle();
        }
    }

    // Manual start position keeps the bounds stable when the handle is created. The handle is
    // created up front and the resulting bounds are used as the baseline, because Windows can
    // adjust the requested size (for example, to the minimum window size at high DPI).
    private Form CreateForm()
    {
        Form form = new()
        {
            StartPosition = FormStartPosition.Manual,
            Bounds = new Rectangle(10, 20, 300, 200),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            WindowState = FormWindowState.Normal,
            TopMost = false
        };

        _ = form.Handle;
        _originalBounds = form.Bounds;
        return form;
    }

    private void AssertRestored(KioskModeManager manager, Form form)
    {
        Assert.False(manager.FullScreen);
        Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);
        Assert.Equal(FormWindowState.Normal, form.WindowState);
        Assert.Equal(_originalBounds, form.Bounds);
        Assert.False(form.TopMost);
    }

    private static List<IMessageFilter> GetCurrentThreadMessageFilters()
        => Application.ThreadContext.FromCurrent().TestAccessor.Dynamic._messageFilters ?? new List<IMessageFilter>();

    private static Message CreateKeyDown(nint hwnd, Keys key, nint lParam = 0)
        => Message.Create(hwnd, (int)PInvokeCore.WM_KEYDOWN, (nint)key, lParam);

    private static bool ProcessKeyDown(KioskModeManager manager, nint hwnd, Keys key, nint lParam = 0)
        => WithoutModifierKeys(() => (bool)manager.TestAccessor.Dynamic.ProcessMessage(CreateKeyDown(hwnd, key, lParam)));

    private static bool ProcessMessage(KioskModeManager manager, nint hwnd, uint msg, Keys key)
        => WithoutModifierKeys(() => (bool)manager.TestAccessor.Dynamic.ProcessMessage(Message.Create(hwnd, (int)msg, (nint)key, 0)));

    private static bool PreFilter(IMessageFilter filter, ref Message message)
    {
        Message m = message;
        bool result = WithoutModifierKeys(() => filter.PreFilterMessage(ref m));
        message = m;
        return result;
    }

    // Message processing combines the message key with Control.ModifierKeys, which reads this
    // thread's keyboard state. Clear the modifiers for the call so that a key held down on the
    // machine running the tests cannot change the result, then restore the original state.
    private static unsafe T WithoutModifierKeys<T>(Func<T> action)
    {
        byte[] originalState = new byte[256];
        byte[] clearedState = new byte[256];
        fixed (byte* original = originalState)
        fixed (byte* cleared = clearedState)
        {
            Assert.True(PInvoke.GetKeyboardState(original));
            originalState.CopyTo(clearedState, 0);
            foreach (Keys key in s_modifierKeys)
            {
                clearedState[(int)key] = 0;
            }

            Assert.True(PInvoke.SetKeyboardState(cleared));
            try
            {
                return action();
            }
            finally
            {
                PInvoke.SetKeyboardState(original);
            }
        }
    }
}
#endif
