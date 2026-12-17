// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Windows.Forms.ButtonInternal;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the managed and native states that control contextual keyboard cues.
/// </summary>
public class ControlUICuesTests
{
    private const uint BothCues = PInvoke.UISF_HIDEACCEL | PInvoke.UISF_HIDEFOCUS;

    [WinFormsTheory]
    [InlineData(PInvoke.UISF_HIDEACCEL, UICues.ChangeKeyboard)]
    [InlineData(PInvoke.UISF_HIDEFOCUS, UICues.ChangeFocus)]
    [InlineData(BothCues, UICues.Changed)]
    public void Control_UpdateUIState_RaisesAndInvalidatesOnlyForChanges(uint hideFlags, UICues changed)
    {
        // Hide selected cues, then request both to be shown; only the previously hidden cues change.
        using Control control = new() { Visible = false, Size = new Size(100, 40) };
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        SendUpdate(control, PInvoke.UIS_CLEAR, BothCues);
        AssertCueState(control, showKeyboard: true, showFocus: true);

        List<(object? Sender, UICuesEventArgs Args)> changes = [];
        List<Rectangle> invalidations = [];
        control.ChangeUICues += (sender, e) => changes.Add((sender, e));
        control.Invalidated += (_, e) => invalidations.Add(e.InvalidRect);

        SendUpdate(control, PInvoke.UIS_SET, hideFlags);
        AssertCueState(
            control,
            showKeyboard: (hideFlags & PInvoke.UISF_HIDEACCEL) == 0,
            showFocus: (hideFlags & PInvoke.UISF_HIDEFOCUS) == 0);
        (object? sender, UICuesEventArgs args) = Assert.Single(changes);
        Assert.Same(control, sender);
        AssertCueChange(args, changed, showKeyboard: false, showFocus: false);
        Assert.Equal(control.ClientRectangle, Assert.Single(invalidations));
        changes.Clear();
        invalidations.Clear();

        SendUpdate(control, PInvoke.UIS_SET, hideFlags);
        Assert.Empty(changes);
        Assert.Empty(invalidations);

        SendUpdate(control, PInvoke.UIS_CLEAR, BothCues);
        AssertCueState(control, showKeyboard: true, showFocus: true);
        (sender, args) = Assert.Single(changes);
        Assert.Same(control, sender);
        AssertCueChange(args, changed, showKeyboard: true, showFocus: true);
        Assert.Equal(control.ClientRectangle, Assert.Single(invalidations));
        changes.Clear();
        invalidations.Clear();

        SendUpdate(control, PInvoke.UIS_CLEAR, BothCues);
        Assert.Empty(changes);
        Assert.Empty(invalidations);
    }

    [WinFormsFact]
    public void Control_UpdateUIState_FirstUpdateRaisesChangeAndInvalidates()
    {
        // The first message establishes cue state and notifies listeners before any cue getter is used.
        using Form root = new();
        using Control control = new() { Parent = root, Size = new Size(100, 40) };
        Assert.NotEqual(IntPtr.Zero, root.Handle);
        Assert.NotEqual(IntPtr.Zero, control.Handle);

        List<UICuesEventArgs> changes = [];
        List<Rectangle> invalidations = [];
        control.ChangeUICues += (_, e) => changes.Add(e);
        control.Invalidated += (_, e) => invalidations.Add(e.InvalidRect);

        bool showCues = !SystemInformation.MenuAccessKeysUnderlined;
        SendUpdate(control, showCues ? PInvoke.UIS_CLEAR : PInvoke.UIS_SET, BothCues);

        AssertCueChange(Assert.Single(changes), UICues.Changed, showCues, showCues);
        Assert.Equal(control.ClientRectangle, Assert.Single(invalidations));
        AssertCueState(control, showCues, showCues);
    }

    [WinFormsFact]
    public void Control_UpdateUIState_InitializeAndActiveDoNotChangeManagedCues()
    {
        // Initialization and non-cue flags do not overwrite established managed cue state or cause a repaint.
        using Control control = new() { Visible = false };
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        SendUpdate(control, PInvoke.UIS_CLEAR, BothCues);
        SendUpdate(control, PInvoke.UIS_SET, PInvoke.UISF_HIDEFOCUS);
        AssertCueState(control, showKeyboard: true, showFocus: false);

        int changes = 0;
        int invalidations = 0;
        control.ChangeUICues += (_, _) => changes++;
        control.Invalidated += (_, _) => invalidations++;

        SendUpdate(control, PInvoke.UIS_INITIALIZE, BothCues);
        AssertCueState(control, showKeyboard: true, showFocus: false);
        SendUpdate(control, PInvoke.UIS_SET, PInvoke.UISF_ACTIVE);
        AssertCueState(control, showKeyboard: true, showFocus: false);
        SendUpdate(control, PInvoke.UIS_CLEAR, PInvoke.UISF_ACTIVE);
        AssertCueState(control, showKeyboard: true, showFocus: false);
        Assert.Equal(0, changes);
        Assert.Equal(0, invalidations);
    }

    [WinFormsFact]
    public void Control_ChangeUIState_UpdatesNativeAndManagedCuesThroughoutWindowTree()
    {
        // A child requests that keyboard cues be shown without revealing focus cues in its window tree.
        using Form root = new();
        using Control child = new() { Parent = root };
        using Control sibling = new() { Parent = root };
        Assert.NotEqual(IntPtr.Zero, root.Handle);
        Assert.NotEqual(IntPtr.Zero, child.Handle);
        Assert.NotEqual(IntPtr.Zero, sibling.Handle);

        Control[] controls = [root, child, sibling];
        foreach (Control control in controls)
        {
            SendUpdate(control, PInvoke.UIS_CLEAR, BothCues);
            AssertNativeAndManagedCueState(control, hiddenCues: 0);
        }

        bool alwaysShowCues = SystemInformation.MenuAccessKeysUnderlined;
        uint hiddenCues = alwaysShowCues ? 0 : BothCues;
        List<UICuesEventArgs> changes = [];
        sibling.ChangeUICues += (_, e) => changes.Add(e);
        SendUIState(root, PInvokeCore.WM_CHANGEUISTATE, PInvoke.UIS_SET, BothCues);
        foreach (Control control in controls)
        {
            AssertNativeAndManagedCueState(control, hiddenCues);
        }

        if (alwaysShowCues)
        {
            Assert.Empty(changes);
        }
        else
        {
            AssertCueChange(Assert.Single(changes), UICues.Changed, showKeyboard: false, showFocus: false);
        }

        changes.Clear();
        SendUIState(child, PInvokeCore.WM_CHANGEUISTATE, PInvoke.UIS_CLEAR, PInvoke.UISF_HIDEACCEL);

        foreach (Control control in controls)
        {
            AssertNativeAndManagedCueState(control, hiddenCues & ~PInvoke.UISF_HIDEACCEL);
        }

        if (alwaysShowCues)
        {
            Assert.Empty(changes);
        }
        else
        {
            AssertCueChange(Assert.Single(changes), UICues.ChangeKeyboard, showKeyboard: true, showFocus: false);
        }
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Label_UpdateUIState_TogglesMnemonicUnderline(bool useCompatibleTextRendering)
    {
        // Render the same mnemonic in both cue states without activating a window or changing the system preference.
        using Label label = new()
        {
            Visible = false,
            Text = "Open",
            Size = new Size(100, 40),
            UseCompatibleTextRendering = useCompatibleTextRendering,
            BackColor = Color.White,
            ForeColor = Color.Black
        };

        Assert.NotEqual(IntPtr.Zero, label.Handle);
        SendUpdate(label, PInvoke.UIS_SET, BothCues);
        using Bitmap withoutMnemonic = new(label.Width, label.Height);
        label.DrawToBitmap(withoutMnemonic, label.ClientRectangle);
        label.Text = "&Open";

        AssertCueRepaints(label, PInvoke.UISF_HIDEACCEL, PInvoke.UISF_HIDEFOCUS, (hidden, shown) =>
        {
            Assert.False(PixelsDiffer(withoutMnemonic, hidden), "Hidden mnemonics should match plain text.");
            Assert.True(PixelsDiffer(withoutMnemonic, shown), "Showing the mnemonic should add an underline.");
        });
    }

    [WinFormsFact]
    public void FlatButton_UpdateUIState_TogglesFocusOutline()
    {
        // Simulate the painter's focused state without moving real focus; only focus cues change the outline.
        Color background = SystemInformation.HighContrast ? SystemColors.Highlight : Color.White;
        using FocusedButton button = new()
        {
            Visible = false,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(100, 40),
            BackColor = background,
            ForeColor = background.GetBrightness() < 0.5f ? Color.White : Color.Black
        };

        AssertCueRepaints(button, PInvoke.UISF_HIDEFOCUS, PInvoke.UISF_HIDEACCEL, (hidden, shown) =>
        {
            Assert.False(HasInteriorDetail(hidden), "The empty button should have no focus outline while cues are hidden.");
            Assert.True(HasInteriorDetail(shown), "Showing focus cues should add an outline inside the button.");
        });
    }

    private static void AssertCueRepaints(Control control, uint cue, uint otherCue, Action<Bitmap, Bitmap> assertRenderings)
    {
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        SendUpdate(control, PInvoke.UIS_SET, BothCues);

        Rectangle bounds = control.ClientRectangle;
        using Bitmap hidden = new(bounds.Width, bounds.Height);
        using Bitmap shown = new(bounds.Width, bounds.Height);
        using Bitmap otherShown = new(bounds.Width, bounds.Height);
        control.DrawToBitmap(hidden, bounds);

        List<Rectangle> invalidations = [];
        control.Invalidated += (_, e) => invalidations.Add(e.InvalidRect);
        SendUpdate(control, PInvoke.UIS_CLEAR, cue);
        Assert.Equal(bounds, Assert.Single(invalidations));
        control.DrawToBitmap(shown, bounds);
        assertRenderings(hidden, shown);

        invalidations.Clear();
        SendUpdate(control, PInvoke.UIS_SET, cue);
        Assert.Equal(bounds, Assert.Single(invalidations));
        SendUpdate(control, PInvoke.UIS_CLEAR, otherCue);
        control.DrawToBitmap(otherShown, bounds);
        Assert.False(PixelsDiffer(hidden, otherShown), "Only the relevant cue should change the rendering.");
    }

    private static bool HasInteriorDetail(Bitmap bitmap)
    {
        const int BorderMargin = 2;
        Color background = bitmap.GetPixel(bitmap.Width / 2, bitmap.Height / 2);
        for (int y = BorderMargin; y < bitmap.Height - BorderMargin; y++)
        {
            for (int x = BorderMargin; x < bitmap.Width - BorderMargin; x++)
            {
                if (bitmap.GetPixel(x, y) != background)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool PixelsDiffer(Bitmap first, Bitmap second)
    {
        for (int y = 0; y < first.Height; y++)
        {
            for (int x = 0; x < first.Width; x++)
            {
                if (first.GetPixel(x, y) != second.GetPixel(x, y))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void AssertNativeAndManagedCueState(Control control, uint hiddenCues)
    {
        uint state = (uint)PInvokeCore.SendMessage(control, PInvokeCore.WM_QUERYUISTATE);
        Assert.Equal(hiddenCues, state & BothCues);
        AssertCueState(control, (hiddenCues & PInvoke.UISF_HIDEACCEL) == 0, (hiddenCues & PInvoke.UISF_HIDEFOCUS) == 0);
    }

    private static void AssertCueState(Control control, bool showKeyboard, bool showFocus)
    {
        Assert.Equal(showKeyboard, control.ShowKeyboardCues);
        Assert.Equal(showFocus, control.ShowFocusCues);
    }

    private static void AssertCueChange(UICuesEventArgs args, UICues changed, bool showKeyboard, bool showFocus)
    {
        Assert.Equal(changed, args.Changed);
        Assert.Equal((changed & UICues.ChangeKeyboard) != 0, args.ChangeKeyboard);
        Assert.Equal((changed & UICues.ChangeFocus) != 0, args.ChangeFocus);
        Assert.Equal(showKeyboard, args.ShowKeyboard);
        Assert.Equal(showFocus, args.ShowFocus);
    }

    private static void SendUpdate(Control control, uint action, uint flags)
        => SendUIState(control, PInvokeCore.WM_UPDATEUISTATE, action, flags);

    private static void SendUIState(Control control, uint message, uint action, uint flags)
        => PInvokeCore.SendMessage(control, message, (WPARAM)(action | (flags << 16)));

    /// <summary>
    ///  Reports focus to the classic flat renderer without setting native focus or changing the application theme.
    /// </summary>
    private sealed class FocusedButton : Button
    {
        /// <inheritdoc/>
        public override bool Focused => true;

        /// <inheritdoc/>
        internal override ButtonBaseAdapter CreateFlatAdapter()
            => new ButtonFlatAdapter(this);
    }
}
