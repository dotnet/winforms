// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.Drawing;
using System.Runtime.ExceptionServices;
using Moq;

namespace System.Windows.Forms.Tests;

public class ContextMenuStripTests
{
    // Scenario: A context menu strip can be constructed without a container.
    [WinFormsFact]
    public void ContextMenuStrip_Constructor()
    {
        using ContextMenuStrip cms = new();

        Assert.NotNull(cms);
    }

    // Scenario: A context menu rejects a null container and registers with a valid container.
    [WinFormsFact]
    public void ContextMenuStrip_ConstructorIContainer()
    {
        IContainer nullContainer = null;
        Mock<IContainer> mockContainer = new(MockBehavior.Strict);
        mockContainer.Setup(x => x.Add(It.IsAny<ContextMenuStrip>())).Verifiable();

        // act & assert
        ArgumentNullException ex = Assert.Throws<ArgumentNullException>(() => new ContextMenuStrip(nullContainer));
        Assert.Equal("container", ex.ParamName);

        using ContextMenuStrip cms = new(mockContainer.Object);
        Assert.NotNull(cms);
        mockContainer.Verify(x => x.Add(cms));
    }

    // Scenario: Control-relative and screen-relative show overloads open at the requested position and expose the source.
    [WinFormsTheory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void ContextMenuStrip_Show_SetsSourcePositionAndRaisesEvents(bool useSource, bool usePoint)
    {
        using MenuModeScope menuMode = new();
        using Control source = new();
        using ContextMenuStrip menu = new();
        menu.Items.Add("Item");
        Rectangle workingArea = Screen.FromControl(source).WorkingArea;
        Size preferredSize = menu.GetPreferredSize(Size.Empty);
        Assert.True(
            workingArea.Width >= preferredSize.Width && workingArea.Height >= preferredSize.Height,
            $"The screen working area {workingArea} must fit the popup size {preferredSize}.");
        Point screenLocation = new(
            workingArea.Left + Math.Max(0, (workingArea.Width - preferredSize.Width) / 2),
            workingArea.Top + Math.Max(0, (workingArea.Height - preferredSize.Height) / 2));
        Point controlLocation = source.PointToClient(screenLocation);
        List<(string Name, object Sender, bool Visible, bool NativeVisible, Control Source)> events = [];
        menu.Opening += (sender, _) => events.Add(
            ("Opening", sender, menu.Visible, menu.IsHandleCreated && PInvoke.IsWindowVisible(menu.HWND), menu.SourceControl));
        menu.Opened += (sender, _) => events.Add(
            ("Opened", sender, menu.Visible, menu.IsHandleCreated && PInvoke.IsWindowVisible(menu.HWND), menu.SourceControl));
        menu.Closed += (sender, _) => events.Add(
            ("Closed", sender, menu.Visible, menu.IsHandleCreated && PInvoke.IsWindowVisible(menu.HWND), menu.SourceControl));

        if (useSource)
        {
            if (usePoint)
            {
                menu.Show(source, controlLocation);
            }
            else
            {
                menu.Show(source, controlLocation.X, controlLocation.Y);
            }
        }
        else if (usePoint)
        {
            menu.Show(screenLocation);
        }
        else
        {
            menu.Show(screenLocation.X, screenLocation.Y);
        }

        Assert.True(menu.Visible);
        Assert.True(menu.IsHandleCreated);
        Assert.True(PInvoke.IsWindowVisible(menu.HWND));
        Assert.True(PInvokeCore.GetWindowRect(menu.HWND, out RECT nativeBounds));
        Assert.Equal(screenLocation, ((Rectangle)nativeBounds).Location);
        Assert.Equal(screenLocation, menu.Location);
        Assert.Same(useSource ? source : null, menu.SourceControl);
        Assert.Equal(["Opening", "Opened"], events.Select(e => e.Name));
        menu.Close();
        Assert.False(menu.Visible);
        Assert.False(menu.IsHandleCreated && PInvoke.IsWindowVisible(menu.HWND));
        Assert.Null(menu.SourceControl);
        Assert.Equal(["Opening", "Opened", "Closed"], events.Select(e => e.Name));
        Assert.All(events, e => Assert.Same(menu, e.Sender));
        Assert.False(events[0].Visible);
        Assert.False(events[0].NativeVisible);
        Assert.Same(useSource ? source : null, events[0].Source);
        Assert.True(events[1].Visible);
        Assert.True(events[1].NativeVisible);
        Assert.False(events[2].Visible);
        Assert.False(events[2].NativeVisible);
        Assert.Same(useSource ? source : null, events[2].Source);
    }

    // Scenario: Cancelling opening or closing suppresses the matching completion event until the action is allowed.
    [WinFormsFact]
    public void ContextMenuStrip_OpeningAndClosingCancellation_PreservesVisibilityAndSource()
    {
        using MenuModeScope menuMode = new();
        using Control source = new();
        using ContextMenuStrip menu = new();
        menu.Items.Add("Item");
        List<string> events = [];
        List<(bool Visible, Control Source)> openingStates = [];
        List<bool> openedStates = [];
        List<(bool Visible, Control Source, ToolStripDropDownCloseReason Reason)> closingStates = [];
        List<(bool Visible, ToolStripDropDownCloseReason Reason)> closedStates = [];
        bool cancelOpening = true;
        bool cancelClosing = true;
        menu.Opening += (_, e) =>
        {
            openingStates.Add((menu.Visible, menu.SourceControl));
            events.Add("Opening");
            e.Cancel = cancelOpening;
        };
        menu.Opened += (_, _) =>
        {
            openedStates.Add(menu.Visible);
            events.Add("Opened");
        };
        menu.Closing += (_, e) =>
        {
            closingStates.Add((menu.Visible, menu.SourceControl, e.CloseReason));
            events.Add("Closing");
            e.Cancel = cancelClosing;
        };
        menu.Closed += (_, e) =>
        {
            closedStates.Add((menu.Visible, e.CloseReason));
            events.Add("Closed");
        };

        menu.Show(source, Point.Empty);
        Assert.False(menu.Visible);
        Assert.Equal(["Opening"], events);

        cancelOpening = false;
        menu.Show(source, Point.Empty);
        Assert.True(menu.Visible);
        menu.Close();
        Assert.True(menu.Visible);
        Assert.Same(source, menu.SourceControl);
        Assert.Equal(["Opening", "Opening", "Opened", "Closing"], events);

        cancelClosing = false;
        menu.Close();
        Assert.False(menu.Visible);
        Assert.Null(menu.SourceControl);
        Assert.Equal(["Opening", "Opening", "Opened", "Closing", "Closing", "Closed"], events);
        Assert.Equal([(false, source), (false, source)], openingStates);
        Assert.Equal([true], openedStates);
        Assert.Equal(
            [(true, source, ToolStripDropDownCloseReason.CloseCalled), (true, source, ToolStripDropDownCloseReason.CloseCalled)],
            closingStates);
        Assert.Equal([(false, ToolStripDropDownCloseReason.CloseCalled)], closedStates);
    }

    // Scenario: Empty menus are not opened by default, but an opening handler can explicitly allow them.
    [WinFormsFact]
    public void ContextMenuStrip_EmptyMenu_OpeningCanOverrideDefaultCancellation()
    {
        using MenuModeScope menuMode = new();
        using ContextMenuStrip menu = new();
        List<bool> openingDefaults = [];
        int openedCount = 0;
        bool allowOpening = false;
        menu.Opening += (_, e) =>
        {
            openingDefaults.Add(e.Cancel);
            e.Cancel = !allowOpening;
        };
        menu.Opened += (_, _) => openedCount++;

        menu.Show(Point.Empty);
        Assert.False(menu.Visible);
        Assert.Equal(0, openedCount);

        allowOpening = true;
        menu.Show(Point.Empty);
        Assert.True(menu.Visible);
        Assert.Equal(1, openedCount);
        Assert.Equal([true, true], openingDefaults);
        menu.Close();
    }

    // Scenario: The menu filter ignores an inside click and dismisses an outside click with the correct reason.
    [WinFormsFact]
    public void ContextMenuStrip_MouseMessages_DismissOnlyOutside()
    {
        using MenuModeScope menuMode = new();
        using Control source = new();
        using ContextMenuStrip menu = new();
        menu.Items.Add("Item");
        List<ToolStripDropDownCloseReason> closingReasons = [];
        List<ToolStripDropDownCloseReason> closedReasons = [];
        List<Control> closingSources = [];
        menu.Closing += (_, e) =>
        {
            closingSources.Add(menu.SourceControl);
            closingReasons.Add(e.CloseReason);
        };
        menu.Closed += (_, e) => closedReasons.Add(e.CloseReason);

        menu.Show(source, new Point(20, 20));
        Assert.True(menu.Visible);
        Assert.Same(menu, ToolStripManager.ModalMenuFilter.GetActiveToolStrip());
        Assert.True(menu.ClientRectangle.Contains(new Point(1, 1)));
        Message inside = Message.Create(
            menu.Handle,
            (int)PInvokeCore.WM_LBUTTONDOWN,
            IntPtr.Zero,
            (IntPtr)PARAM.FromPoint(new Point(1, 1)));
        Assert.False(Application.FilterMessage(ref inside));
        Assert.True(menu.Visible);
        Assert.Empty(closingReasons);

        Point outside = source.PointToClient(menu.PointToScreen(new Point(menu.ClientSize.Width + 10, menu.ClientSize.Height + 10)));
        Message message = Message.Create(
            source.Handle,
            (int)PInvokeCore.WM_LBUTTONDOWN,
            IntPtr.Zero,
            (IntPtr)PARAM.FromPoint(outside));

        Assert.False(Application.FilterMessage(ref message));

        Assert.False(menu.Visible);
        Assert.Null(menu.SourceControl);
        Assert.Equal([ToolStripDropDownCloseReason.AppClicked], closingReasons);
        Assert.Same(source, Assert.Single(closingSources));
        Assert.Equal(closingReasons, closedReasons);
        Assert.Null(ToolStripManager.ModalMenuFilter.GetActiveToolStrip());
        Assert.False(ToolStripManager.ModalMenuFilter.InMenuMode);
    }

    // Scenario: Cancelling an outside-click dismissal keeps the popup open until a later click is accepted.
    [WinFormsFact]
    public void ContextMenuStrip_OutsideMouseMessage_CanCancelDismissal()
    {
        using MenuModeScope menuMode = new();
        using Control source = new();
        using ContextMenuStrip menu = new();
        menu.Items.Add("Item");
        bool cancelClosing = true;
        List<ToolStripDropDownCloseReason> closingReasons = [];
        List<ToolStripDropDownCloseReason> closedReasons = [];
        menu.Closing += (_, e) =>
        {
            closingReasons.Add(e.CloseReason);
            e.Cancel = cancelClosing;
        };
        menu.Closed += (_, e) => closedReasons.Add(e.CloseReason);
        menu.Show(source, Point.Empty);

        Point outside = source.PointToClient(menu.PointToScreen(new Point(menu.ClientSize.Width + 10, menu.ClientSize.Height + 10)));
        Message message = Message.Create(
            source.Handle,
            (int)PInvokeCore.WM_LBUTTONDOWN,
            IntPtr.Zero,
            (IntPtr)PARAM.FromPoint(outside));

        Assert.False(Application.FilterMessage(ref message));
        Assert.True(menu.Visible);
        Assert.Same(source, menu.SourceControl);
        Assert.Same(menu, ToolStripManager.ModalMenuFilter.GetActiveToolStrip());
        Assert.Equal([ToolStripDropDownCloseReason.AppClicked], closingReasons);
        Assert.Empty(closedReasons);

        cancelClosing = false;
        Assert.False(Application.FilterMessage(ref message));
        Assert.False(menu.Visible);
        Assert.Null(menu.SourceControl);
        Assert.Equal([ToolStripDropDownCloseReason.AppClicked, ToolStripDropDownCloseReason.AppClicked], closingReasons);
        Assert.Equal([ToolStripDropDownCloseReason.AppClicked], closedReasons);
        Assert.Null(ToolStripManager.ModalMenuFilter.GetActiveToolStrip());
        Assert.False(ToolStripManager.ModalMenuFilter.InMenuMode);
    }

    // Scenario: The owner button handles its own click, but other owner clicks dismiss the popup.
    [WinFormsFact]
    public void ContextMenuStrip_OwnerButtonClick_IsNotDismissedByFilter()
    {
        using MenuModeScope menuMode = new();
        using ToolStrip owner = new() { AutoSize = false, Size = new Size(200, 40) };
        using ToolStripDropDownButton button = new("Owner");
        using ContextMenuStrip menu = new();
        menu.Items.Add("Item");
        button.DropDown = menu;
        owner.Items.Add(button);
        owner.CreateControl();
        owner.PerformLayout();
        List<ToolStripDropDownCloseReason> closedReasons = [];
        menu.Closed += (_, e) => closedReasons.Add(e.CloseReason);
        button.ShowDropDown();
        Assert.True(menu.Visible);
        Assert.Same(button, menu.OwnerItem);
        Assert.Same(owner, menu.OwnerToolStrip);

        Point ownerPoint = new(button.Bounds.Left + 1, button.Bounds.Top + 1);
        Assert.True(button.DropDownButtonArea.Contains(ownerPoint));
        Assert.False(menu.ClientRectangle.Contains(menu.PointToClient(owner.PointToScreen(ownerPoint))));
        Message message = Message.Create(
            owner.Handle,
            (int)PInvokeCore.WM_LBUTTONDOWN,
            (IntPtr)1,
            (IntPtr)PARAM.FromPoint(ownerPoint));

        Assert.False(Application.FilterMessage(ref message));
        Assert.True(menu.Visible);
        Assert.Empty(closedReasons);

        button.TestAccessor.Dynamic.OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 1, 1, 0));
        Assert.False(menu.Visible);
        Assert.Equal([ToolStripDropDownCloseReason.AppClicked], closedReasons);
        Assert.False(ToolStripManager.ModalMenuFilter.InMenuMode);

        button.ShowDropDown();
        Assert.True(menu.Visible);
        Point outsideButton = new(owner.ClientRectangle.Right - 1, button.Bounds.Top + 1);
        Assert.True(owner.ClientRectangle.Contains(outsideButton));
        Assert.False(button.DropDownButtonArea.Contains(outsideButton));
        Assert.False(menu.ClientRectangle.Contains(menu.PointToClient(owner.PointToScreen(outsideButton))));
        Message ownerClick = Message.Create(
            owner.Handle,
            (int)PInvokeCore.WM_LBUTTONDOWN,
            (IntPtr)1,
            (IntPtr)PARAM.FromPoint(outsideButton));

        Assert.False(Application.FilterMessage(ref ownerClick));
        Assert.False(menu.Visible);
        Assert.Equal([ToolStripDropDownCloseReason.AppClicked, ToolStripDropDownCloseReason.AppClicked], closedReasons);
        Assert.Null(ToolStripManager.ModalMenuFilter.GetActiveToolStrip());
        Assert.False(ToolStripManager.ModalMenuFilter.InMenuMode);
    }

    // Scenario: A simulated change from the tracked active window closes an autoclosing popup with the focus-change reason.
    [WinFormsFact]
    public void ContextMenuStrip_TrackedActivationChange_ClosesPopup()
    {
        using MenuModeScope menuMode = new();
        ToolStripManager.ModalMenuFilter filter = ToolStripManager.ModalMenuFilter.Instance;
        HandleRef<HWND> previousLastWindow = filter.TestAccessor.Dynamic._lastActiveWindow;
        HandleRef<HWND> previousActiveWindow = filter.TestAccessor.Dynamic.ActiveHwndInternal;
        using Control source = new();
        using Control trackedWindow = new();
        using ContextMenuStrip menu = new();
        menu.Items.Add("Item");
        ToolStripDropDownCloseReason? reason = null;
        menu.Closed += (_, e) => reason = e.CloseReason;

        try
        {
            menu.Show(source, Point.Empty);
            Assert.True(menu.Visible);
            HandleRef<HWND> tracked = new(trackedWindow, trackedWindow.HWND);
            Assert.NotEqual(tracked.Handle, PInvoke.GetActiveWindow());
            // Seed both prior window references without activating a foreground window.
            filter.TestAccessor.Dynamic._lastActiveWindow = tracked;
            filter.TestAccessor.Dynamic.ActiveHwndInternal = tracked;
            Message message = Message.Create(source.Handle, (int)PInvokeCore.WM_NULL, IntPtr.Zero, IntPtr.Zero);

            Assert.False(Application.FilterMessage(ref message));

            Assert.False(menu.Visible);
            Assert.Equal(ToolStripDropDownCloseReason.AppFocusChange, reason);
            Assert.Null(menu.SourceControl);
            Assert.False(ToolStripManager.ModalMenuFilter.InMenuMode);
        }
        finally
        {
            try
            {
                menu.Close();
            }
            finally
            {
                try
                {
                    ToolStripManager.ModalMenuFilter.ExitMenuMode();
                }
                finally
                {
                    filter.TestAccessor.Dynamic._lastActiveWindow = previousLastWindow;
                    filter.TestAccessor.Dynamic.ActiveHwndInternal = previousActiveWindow;
                }
            }
        }
    }

    // Scenario: A non-autoclosing popup rejects automatic close reasons but can still be closed explicitly.
    [WinFormsFact]
    public void ContextMenuStrip_AutoCloseFalse_KeepsPopupUntilExplicitClose()
    {
        using MenuModeScope menuMode = new();
        using Control source = new();
        using ContextMenuStrip menu = new() { AutoClose = false };
        menu.Items.Add("Item");
        List<(ToolStripDropDownCloseReason reason, bool canceled)> closing = [];
        List<ToolStripDropDownCloseReason> closed = [];
        menu.Closing += (_, e) => closing.Add((e.CloseReason, e.Cancel));
        menu.Closed += (_, e) => closed.Add(e.CloseReason);
        menu.Show(source, Point.Empty);

        Assert.Null(ToolStripManager.ModalMenuFilter.GetActiveToolStrip());
        Assert.False(ToolStripManager.ModalMenuFilter.InMenuMode);
        Point outside = source.PointToClient(menu.PointToScreen(new Point(menu.ClientSize.Width + 10, menu.ClientSize.Height + 10)));
        Message message = Message.Create(
            source.Handle,
            (int)PInvokeCore.WM_LBUTTONDOWN,
            IntPtr.Zero,
            (IntPtr)PARAM.FromPoint(outside));
        Assert.False(Application.FilterMessage(ref message));
        Assert.True(menu.Visible);
        Assert.Empty(closing);

        menu.Close(ToolStripDropDownCloseReason.AppClicked);
        Assert.True(menu.Visible);
        Assert.Same(source, menu.SourceControl);
        Assert.Empty(closed);
        Assert.Equal([(ToolStripDropDownCloseReason.AppClicked, true)], closing);

        menu.Close();
        Assert.False(menu.Visible);
        Assert.Null(menu.SourceControl);
        Assert.Equal(
            [(ToolStripDropDownCloseReason.AppClicked, true), (ToolStripDropDownCloseReason.CloseCalled, false)],
            closing);
        Assert.Equal([ToolStripDropDownCloseReason.CloseCalled], closed);
    }

    // Scenario: Keyboard navigation skips disabled items and activates the selected command with the item-clicked reason.
    [WinFormsFact]
    public void ContextMenuStrip_KeyboardSelection_InvokesEnabledItemAndCloses()
    {
        using MenuModeScope menuMode = new();
        using Control source = new();
        using ContextMenuStrip menu = new();
        using ToolStripMenuItem first = new("First");
        using ToolStripMenuItem disabled = new("Disabled") { Enabled = false };
        using ToolStripMenuItem last = new("Last");
        menu.Items.AddRange([first, disabled, last]);
        int clicks = 0;
        Control sourceDuringClick = null;
        Control sourceDuringClosed = null;
        last.Click += (_, _) =>
        {
            sourceDuringClick = menu.SourceControl;
            clicks++;
        };
        ToolStripDropDownCloseReason? reason = null;
        menu.Closed += (_, e) =>
        {
            sourceDuringClosed = menu.SourceControl;
            reason = e.CloseReason;
        };
        menu.Show(source, Point.Empty);

        Assert.True(ProcessKey(source, menu, Keys.Home));
        Assert.True(first.Selected);
        Assert.True(ProcessKey(source, menu, Keys.Down));
        Assert.True(last.Selected);
        Assert.False(disabled.Selected);
        Assert.True(ProcessKey(source, menu, Keys.Enter));

        Assert.Equal(1, clicks);
        Assert.Same(source, sourceDuringClick);
        Assert.Same(source, sourceDuringClosed);
        Assert.False(menu.Visible);
        Assert.Equal(ToolStripDropDownCloseReason.ItemClicked, reason);
        Assert.Null(menu.SourceControl);
        Assert.Null(ToolStripManager.ModalMenuFilter.GetActiveToolStrip());
        Assert.False(ToolStripManager.ModalMenuFilter.InMenuMode);
    }

    // Scenario: Escape dismisses the popup without invoking a command and reports a keyboard close.
    [WinFormsFact]
    public void ContextMenuStrip_Escape_ClosesWithoutInvokingItem()
    {
        using MenuModeScope menuMode = new();
        using Control source = new();
        using ContextMenuStrip menu = new();
        using ToolStripMenuItem item = new("Item");
        menu.Items.Add(item);
        int clicks = 0;
        item.Click += (_, _) => clicks++;
        ToolStripDropDownCloseReason? reason = null;
        menu.Closed += (_, e) => reason = e.CloseReason;
        menu.Show(source, Point.Empty);

        Assert.True(ProcessKey(source, menu, Keys.Escape));

        Assert.Equal(0, clicks);
        Assert.False(menu.Visible);
        Assert.Equal(ToolStripDropDownCloseReason.Keyboard, reason);
        Assert.Null(menu.SourceControl);
        Assert.Null(ToolStripManager.ModalMenuFilter.GetActiveToolStrip());
        Assert.False(ToolStripManager.ModalMenuFilter.InMenuMode);
    }

    private static bool ProcessKey(Control source, ContextMenuStrip menu, Keys key)
    {
        Assert.True(menu.IsHandleCreated);
        HWND menuHandle = menu.HWND;
        MSG message = Message.Create(source.Handle, (int)PInvokeCore.WM_KEYDOWN, (IntPtr)(int)key, IntPtr.Zero).ToMSG();
        Application.ThreadContext context = Application.ThreadContext.FromCurrent();
        ThreadExceptionEventHandler previousHandler = context._threadExceptionHandler;
        Exception threadException = null;
        ThreadExceptionEventHandler handler = (_, e) => threadException = e.Exception;
        Application.ThreadException += handler;
        bool processed;
        try
        {
            processed = context.PreTranslateMessage(ref message);
        }
        finally
        {
            Application.ThreadException -= handler;
            if (previousHandler is not null)
            {
                Application.ThreadException += previousHandler;
            }
        }

        if (threadException is not null)
        {
            ExceptionDispatchInfo.Capture(threadException).Throw();
        }

        Assert.Equal(menuHandle, message.hwnd);
        return processed;
    }

    /// <summary>
    ///  Ensures the current thread leaves menu mode after each popup test.
    /// </summary>
    private sealed class MenuModeScope : IDisposable
    {
        public MenuModeScope() => ToolStripManager.ModalMenuFilter.ExitMenuMode();

        public void Dispose() => ToolStripManager.ModalMenuFilter.ExitMenuMode();
    }
}
