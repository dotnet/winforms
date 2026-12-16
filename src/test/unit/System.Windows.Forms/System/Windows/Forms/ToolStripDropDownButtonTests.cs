// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

public class ToolStripDropDownButtonTests
{
    // Scenario: with drop-down items, every activation key targets the drop-down instead of clicking
    // the button; canceling Opening keeps the drop-down closed and the button unpressed.
    [WinFormsTheory]
    [InlineData(Keys.Enter)]
    [InlineData(Keys.Space)]
    [InlineData(Keys.Down)]
    [InlineData(Keys.Up)]
    public void ToolStripDropDownButton_ActivationKey_WithItems_CanceledOpening_DoesNotClick(Keys key)
    {
        using ToolStripDropDownButton button = new("Button");
        button.DropDownItems.Add("Item");
        List<string> events = TrackActivation(button);

        button.ProcessDialogKey(key).Should().BeTrue();

        events.Should().Equal("DropDownOpening", "Opening");
        button.DropDown.Visible.Should().BeFalse();
        button.Pressed.Should().BeFalse();
    }

    // Scenario: without drop-down items, Enter and Space click the button like a plain button,
    // while arrow keys are consumed without any activation.
    [WinFormsTheory]
    [InlineData(Keys.Enter, true)]
    [InlineData(Keys.Space, true)]
    [InlineData(Keys.Down, false)]
    [InlineData(Keys.Up, false)]
    public void ToolStripDropDownButton_ActivationKey_NoItems_ClicksOnlyForEnterAndSpace(Keys key, bool expectClick)
    {
        using ToolStripDropDownButton button = new("Button");
        List<string> events = TrackActivation(button);

        button.ProcessDialogKey(key).Should().BeTrue();

        if (expectClick)
        {
            events.Should().Equal("Click");
        }
        else
        {
            events.Should().BeEmpty();
        }

        button.DropDown.Visible.Should().BeFalse();
    }

    // Scenario: a mnemonic selects the button and asks its drop-down to open only when it has items;
    // otherwise the mnemonic is not handled and the button is left unselected.
    [WinFormsTheory]
    [BoolData]
    public void ToolStripDropDownButton_ProcessMnemonic_OpensOnlyWithItems(bool hasItems)
    {
        using ToolStripDropDownButton button = new("&Button");
        if (hasItems)
        {
            button.DropDownItems.Add("Item");
        }

        List<string> events = TrackActivation(button);

        button.ProcessMnemonic('B').Should().Be(hasItems);

        if (hasItems)
        {
            events.Should().Equal("DropDownOpening", "Opening");
        }
        else
        {
            events.Should().BeEmpty();
        }

        button.Selected.Should().Be(hasItems);
        button.DropDown.Visible.Should().BeFalse();
    }

    // Scenario: a left mouse press asks the drop-down to open before any Click; canceling Opening keeps
    // it closed, and the release raises Click without another opening attempt. Other mouse buttons
    // neither open the drop-down nor click.
    [WinFormsTheory]
    [InlineData(MouseButtons.Left, true)]
    [InlineData(MouseButtons.Right, false)]
    [InlineData(MouseButtons.Middle, false)]
    public void ToolStripDropDownButton_MouseClick_CanceledOpening_KeepsDropDownClosed(MouseButtons mouseButton, bool isLeft)
    {
        using ToolStrip owner = new() { AutoSize = false, Size = new Size(200, 40), ShowItemToolTips = false };
        owner.CreateControl();
        using ToolStripDropDownButton button = new("Button") { AutoSize = false, Size = new Size(60, 24) };
        button.DropDownItems.Add("Item");
        owner.Items.Add(button);
        owner.PerformLayout();
        button.Parent.Should().BeSameAs(owner);
        List<string> events = TrackActivation(button);

        // The drop-down button ignores presses while Alt is down, so pin the thread's modifier state.
        WithModifierKeysReleased(() =>
            button.FireEvent(new MouseEventArgs(mouseButton, 1, 5, 5, 0), ToolStripItemEventType.MouseDown));

        if (isLeft)
        {
            events.Should().Equal("DropDownOpening", "Opening");
        }
        else
        {
            events.Should().BeEmpty();
        }

        button.DropDown.Visible.Should().BeFalse();

        WithModifierKeysReleased(() =>
            button.FireEvent(new MouseEventArgs(mouseButton, 1, 5, 5, 0), ToolStripItemEventType.MouseUp));

        if (isLeft)
        {
            events.Should().Equal("DropDownOpening", "Opening", "Click");
        }
        else
        {
            events.Should().BeEmpty();
        }

        button.DropDown.Visible.Should().BeFalse();
        button.Pressed.Should().BeFalse();
    }

    // Scenario: when two drop-down buttons share one drop-down, the drop-down is owned by whichever
    // button is activating it at the time Opening is raised, even when Opening is canceled.
    [WinFormsFact]
    public void ToolStripDropDownButton_SharedDropDown_OwnedByActivatingButtonDuringOpening()
    {
        using ToolStripDropDownMenu dropDown = new();
        dropDown.Items.Add("Item");
        using ToolStripDropDownButton first = new("First") { DropDown = dropDown };
        using ToolStripDropDownButton second = new("Second") { DropDown = dropDown };
        List<(ToolStripItem? Owner, bool InitiallyCanceled)> openings = [];
        dropDown.Opening += (sender, e) =>
        {
            sender.Should().BeSameAs(dropDown);
            openings.Add((dropDown.OwnerItem, e.Cancel));
            e.Cancel = true;
        };
        int openedCount = 0;
        dropDown.Opened += (sender, e) => openedCount++;

        first.ProcessDialogKey(Keys.Down).Should().BeTrue();
        second.ProcessDialogKey(Keys.Down).Should().BeTrue();

        openings.Should().Equal(((ToolStripItem?)first, false), ((ToolStripItem?)second, false));
        openedCount.Should().Be(0);
        dropDown.Visible.Should().BeFalse();
        first.Pressed.Should().BeFalse();
        second.Pressed.Should().BeFalse();
    }

    private static List<string> TrackActivation(ToolStripDropDownButton button)
    {
        List<string> events = [];
        button.Click += (sender, e) =>
        {
            sender.Should().BeSameAs(button);
            events.Add("Click");
        };
        button.DropDownOpening += (sender, e) =>
        {
            sender.Should().BeSameAs(button);
            events.Add("DropDownOpening");
        };
        button.DropDownOpened += (sender, e) => events.Add("DropDownOpened");

        ToolStripDropDown dropDown = button.DropDown;
        dropDown.Opening += (sender, e) =>
        {
            sender.Should().BeSameAs(dropDown);

            // A populated drop-down is not pre-canceled, so the cancellation below is what keeps it closed.
            events.Add(e.Cancel ? "Opening(pre-canceled)" : "Opening");

            // Cancel before the popup window would be shown.
            e.Cancel = true;
        };
        dropDown.Opened += (sender, e) => events.Add("Opened");
        return events;
    }

    // Releases Shift, Ctrl and Alt in the calling thread's keyboard state (which Control.ModifierKeys reads)
    // for the duration of the callback, then restores it. No input is injected.
    private static unsafe void WithModifierKeysReleased(Action callback)
    {
        byte[] original = new byte[256];
        byte[] released = new byte[256];
        fixed (byte* originalState = original)
        fixed (byte* releasedState = released)
        {
            ((bool)PInvoke.GetKeyboardState(originalState)).Should().BeTrue();
            original.CopyTo(released, 0);
            foreach (Keys key in (ReadOnlySpan<Keys>)[Keys.ShiftKey, Keys.LShiftKey, Keys.RShiftKey, Keys.ControlKey, Keys.LControlKey, Keys.RControlKey, Keys.Menu, Keys.LMenu, Keys.RMenu])
            {
                released[(int)key] = 0;
            }

            ((bool)PInvoke.SetKeyboardState(releasedState)).Should().BeTrue();
            try
            {
                Control.ModifierKeys.Should().Be(Keys.None);
                callback();
            }
            finally
            {
                PInvoke.SetKeyboardState(originalState);
            }
        }
    }
}
