// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests how a <see cref="ScrollableControl"/> scrolls content that is larger than its client area.
/// </summary>
public class ScrollableControlScrollingTests
{
    // The client area is deliberately not square so a mix-up between the horizontal and vertical bars is visible,
    // and large enough to leave a usable viewport whatever the system scroll bar thickness is.
    private const int ContainerWidth = 200;
    private const int ContainerHeight = 160;
    private const int AutoScrollSmallChange = 5;

    [WinFormsFact]
    public void ScrollableControl_AutoScrollMargin_ExtendsAndShrinksVirtualBounds()
    {
        // The margin adds space past the far edge of the content, and removing it clamps a scroll position that
        // no longer fits the smaller virtual area.
        using SubScrollableControl control = CreateContainer();
        using Control content = new() { Bounds = new Rectangle(0, 0, 600, 700) };
        control.Controls.Add(content);
        Assert.Equal(new Size(600, 700), control.DisplayRectangle.Size);
        AssertScrollBarsMatchPosition(control);

        control.AutoScrollMargin = new Size(25, 35);
        Assert.Equal(new Rectangle(0, 0, 625, 735), control.DisplayRectangle);
        AssertScrollBarsMatchPosition(control);

        control.AutoScrollPosition = new Point(1000, 1000);
        Rectangle client = control.ClientRectangle;
        Assert.Equal(new Point(client.Width - 625, client.Height - 735), control.AutoScrollPosition);
        Assert.Equal(client.Width - 25, content.Right);
        Assert.Equal(client.Height - 35, content.Bottom);
        AssertScrollBarsMatchPosition(control);

        control.SetAutoScrollMargin(-5, -5);
        Assert.Equal(Size.Empty, control.AutoScrollMargin);
        Assert.Equal(new Size(600, 700), control.DisplayRectangle.Size);
        Assert.Equal(new Point(client.Width - 600, client.Height - 700), control.AutoScrollPosition);
        Assert.Equal(client.Width, content.Right);
        Assert.Equal(client.Height, content.Bottom);
        AssertScrollBarsMatchPosition(control);
    }

    [WinFormsFact]
    public void ScrollableControl_AutoScrollMinSize_DefinesVirtualBoundsWithoutChildren()
    {
        // Setting a minimum size turns on AutoScroll. A minimum size smaller than the client area needs no
        // scrolling; a larger one creates a scrollable virtual area by itself, and clearing it hides the scroll
        // bars and returns to the origin.
        using SubScrollableControl control = CreateContainer(autoScroll: false);
        Assert.False(control.AutoScroll);

        control.AutoScrollMinSize = new Size(50, 60);
        Assert.True(control.AutoScroll);
        Assert.False(control.HorizontalScroll.Visible);
        Assert.False(control.VerticalScroll.Visible);
        Assert.Equal(new Rectangle(0, 0, ContainerWidth, ContainerHeight), control.DisplayRectangle);

        control.AutoScrollMinSize = new Size(600, 500);
        Assert.Equal(new Rectangle(0, 0, 600, 500), control.DisplayRectangle);
        Assert.True(control.ClientRectangle.Width < ContainerWidth);
        Assert.True(control.ClientRectangle.Height < ContainerHeight);
        AssertScrollBarsMatchPosition(control);

        control.AutoScrollPosition = new Point(1000, 1000);
        Rectangle client = control.ClientRectangle;
        Assert.Equal(new Point(client.Width - 600, client.Height - 500), control.AutoScrollPosition);
        AssertScrollBarsMatchPosition(control);

        control.AutoScrollMinSize = Size.Empty;
        Assert.True(control.AutoScroll);
        Assert.False(control.HorizontalScroll.Visible);
        Assert.False(control.VerticalScroll.Visible);
        Assert.Equal(0, control.HorizontalScroll.Value);
        Assert.Equal(0, control.VerticalScroll.Value);
        Assert.Equal(Point.Empty, control.AutoScrollPosition);
        Assert.Equal(new Rectangle(0, 0, ContainerWidth, ContainerHeight), control.ClientRectangle);
        Assert.Equal(new Rectangle(0, 0, ContainerWidth, ContainerHeight), control.DisplayRectangle);
    }

    [WinFormsTheory]
    [InlineData(10, 10, 620, 530)]
    [InlineData(800, 100, 820, 530)]
    [InlineData(100, 900, 620, 930)]
    public void ScrollableControl_AutoScrollMinSize_CombinesWithChildBoundsAndMargin(int childWidth, int childHeight, int expectedWidth, int expectedHeight)
    {
        // Each dimension of the virtual area uses whichever is larger, the minimum size or the child's far edge,
        // and the margin is added to it.
        using SubScrollableControl control = CreateContainer();
        control.AutoScrollMargin = new Size(20, 30);
        control.AutoScrollMinSize = new Size(600, 500);
        using Control child = new() { Bounds = new Rectangle(0, 0, childWidth, childHeight) };
        control.Controls.Add(child);

        Assert.Equal(new Rectangle(0, 0, expectedWidth, expectedHeight), control.DisplayRectangle);
        AssertScrollBarsMatchPosition(control);
    }

    [WinFormsFact]
    public void ScrollableControl_AutoScroll_HiddenChildDoesNotExtendVirtualBounds()
    {
        // A hidden child outside the client area doesn't need scrolling until it is shown, and hiding it again
        // removes the scroll bars and resets the scroll position.
        using SubScrollableControl control = CreateContainer();
        using Control child = new()
        {
            Bounds = new Rectangle(1000, 1000, 10, 10),
            Visible = false
        };
        control.Controls.Add(child);
        Assert.False(control.HorizontalScroll.Visible);
        Assert.False(control.VerticalScroll.Visible);
        Assert.Equal(new Rectangle(0, 0, ContainerWidth, ContainerHeight), control.DisplayRectangle);

        child.Visible = true;
        Assert.Equal(new Rectangle(0, 0, 1010, 1010), control.DisplayRectangle);
        AssertScrollBarsMatchPosition(control);

        control.AutoScrollPosition = new Point(2000, 2000);
        Assert.NotEqual(Point.Empty, control.AutoScrollPosition);

        child.Visible = false;
        Assert.False(control.HorizontalScroll.Visible);
        Assert.False(control.VerticalScroll.Visible);
        Assert.Equal(Point.Empty, control.AutoScrollPosition);
        Assert.Equal(new Rectangle(0, 0, ContainerWidth, ContainerHeight), control.DisplayRectangle);
    }

    [WinFormsFact]
    public void ScrollableControl_AutoScrollPosition_SetUsesPositiveOffsets()
    {
        // The getter reports the virtual area's location as negative offsets, but the setter takes positive
        // offsets, so assigning the getter's value back scrolls to the origin instead of keeping the position.
        using SubScrollableControl control = CreateContainer();
        using Control content = new() { Bounds = new Rectangle(0, 0, 600, 700) };
        control.Controls.Add(content);

        control.AutoScrollPosition = new Point(40, 60);
        Point scrolled = control.AutoScrollPosition;
        Assert.Equal(new Point(-40, -60), scrolled);
        Assert.Equal(scrolled, content.Location);
        AssertScrollBarsMatchPosition(control);

        control.AutoScrollPosition = scrolled;
        Assert.Equal(Point.Empty, control.AutoScrollPosition);
        Assert.Equal(Point.Empty, content.Location);
        AssertScrollBarsMatchPosition(control);

        control.AutoScrollPosition = new Point(-scrolled.X, -scrolled.Y);
        Assert.Equal(scrolled, control.AutoScrollPosition);
        Assert.Equal(scrolled, content.Location);

        control.AutoScrollPosition = new Point(-10, 60);
        Assert.Equal(new Point(0, -60), control.AutoScrollPosition);
        Assert.Equal(new Point(0, -60), content.Location);
        AssertScrollBarsMatchPosition(control);
    }

    [WinFormsTheory]
    [InlineData(0, 0)]
    [InlineData(10, 15)]
    public void ScrollableControl_ScrollControlIntoView_AlignsChildEdgesWithMargin(int marginWidth, int marginHeight)
    {
        // A child past the bottom-right corner scrolls until its far edges sit the margin away from the client
        // edges; a child above and to the left scrolls until its near edges sit the margin away.
        using SubScrollableControl control = CreateContainer();
        control.AutoScrollMargin = new Size(marginWidth, marginHeight);
        using Control content = new() { Bounds = new Rectangle(0, 0, 1000, 1200) };
        using Control far = new() { Bounds = new Rectangle(500, 600, 40, 30) };
        using Control near = new() { Bounds = new Rectangle(30, 40, 10, 10) };
        control.Controls.AddRange(content, far, near);
        control.SetScrollState(SubScrollableControl.UserHasScrolled, true);

        control.ScrollControlIntoView(far);
        Rectangle client = control.ClientRectangle;
        Assert.Equal(new Point(client.Width - 540 - marginWidth, client.Height - 630 - marginHeight), control.AutoScrollPosition);
        Assert.Equal(client.Width - marginWidth, far.Right);
        Assert.Equal(client.Height - marginHeight, far.Bottom);
        Assert.False(control.GetScrollState(SubScrollableControl.UserHasScrolled));
        AssertScrollBarsMatchPosition(control);

        control.ScrollControlIntoView(near);
        Assert.Equal(new Point(marginWidth - 30, marginHeight - 40), control.AutoScrollPosition);
        Assert.Equal(new Point(marginWidth, marginHeight), near.Location);
        AssertScrollBarsMatchPosition(control);
    }

    [WinFormsFact]
    public void ScrollableControl_ScrollControlIntoView_VisibleChildKeepsPosition()
    {
        // A child that is already fully inside the client area doesn't change the scroll position.
        using SubScrollableControl control = CreateContainer();
        using Control content = new() { Bounds = new Rectangle(0, 0, 1000, 1200) };
        using Control child = new() { Bounds = new Rectangle(50, 60, 10, 10) };
        control.Controls.AddRange(content, child);
        control.AutoScrollPosition = new Point(30, 40);
        Assert.Equal(new Point(20, 20), child.Location);

        control.ScrollControlIntoView(child);
        Assert.Equal(new Point(-30, -40), control.AutoScrollPosition);
        Assert.Equal(new Point(20, 20), child.Location);
        AssertScrollBarsMatchPosition(control);
    }

    [WinFormsFact]
    public void ScrollableControl_ScrollControlIntoView_NestedDescendant_ScrollsContainer()
    {
        // A control nested inside a child is measured in the scrolling container's coordinates, so the container
        // scrolls until the nested control's far edges reach the client edges.
        using SubScrollableControl control = CreateContainer();
        using Control content = new() { Bounds = new Rectangle(0, 0, 1000, 1200) };
        using Control inner = new() { Bounds = new Rectangle(400, 500, 80, 80) };
        using Control nested = new() { Bounds = new Rectangle(50, 50, 20, 20) };
        inner.Controls.Add(nested);
        control.Controls.AddRange(content, inner);

        control.ScrollControlIntoView(nested);
        Rectangle client = control.ClientRectangle;
        Point position = control.AutoScrollPosition;
        Assert.Equal(new Point(client.Width - 470, client.Height - 570), position);
        Assert.Equal(new Point(400 + position.X, 500 + position.Y), inner.Location);
        Rectangle nestedBounds = control.RectangleToClient(inner.RectangleToScreen(nested.Bounds));
        Assert.Equal(client.Width, nestedBounds.Right);
        Assert.Equal(client.Height, nestedBounds.Bottom);
        AssertScrollBarsMatchPosition(control);
    }

    [WinFormsFact]
    public void ScrollableControl_ScrollControlIntoView_AddsChildAutoScrollOffset()
    {
        // The child's AutoScrollOffset is added to the position that would align it with the client edges.
        using SubScrollableControl control = CreateContainer();
        using Control content = new() { Bounds = new Rectangle(0, 0, 1000, 1200) };
        using Control child = new()
        {
            Bounds = new Rectangle(500, 600, 40, 30),
            AutoScrollOffset = new Point(6, 8)
        };
        control.Controls.AddRange(content, child);

        control.ScrollControlIntoView(child);
        Rectangle client = control.ClientRectangle;
        Assert.Equal(new Point(client.Width - 540 + 6, client.Height - 630 + 8), control.AutoScrollPosition);
        Assert.Equal(client.Width + 6, child.Right);
        Assert.Equal(client.Height + 8, child.Bottom);
        AssertScrollBarsMatchPosition(control);
    }

    [WinFormsTheory]
    [InlineData(-15, -25, false)]
    [InlineData(-5000, 10, true)]
    public void ScrollableControl_ScrollControlIntoView_UsesOverriddenScrollToControl(int x, int y, bool clamped)
    {
        // A derived container can choose the scroll location; ScrollControlIntoView applies it within the
        // scrollable range.
        using SubScrollableControl control = CreateContainer();
        using Control content = new() { Bounds = new Rectangle(0, 0, 1000, 1200) };
        using Control child = new() { Bounds = new Rectangle(500, 600, 40, 30) };
        control.Controls.AddRange(content, child);
        List<Control> requested = [];
        control.ScrollToControlHandler = activeControl =>
        {
            requested.Add(activeControl);
            return new Point(x, y);
        };

        control.ScrollControlIntoView(child);
        Rectangle client = control.ClientRectangle;
        Point expected = clamped
            ? new Point(client.Width - 1000, 0)
            : new Point(x, y);
        Assert.Same(child, Assert.Single(requested));
        Assert.Equal(expected, control.AutoScrollPosition);
        Assert.Equal(new Point(500 + expected.X, 600 + expected.Y), child.Location);
        AssertScrollBarsMatchPosition(control);
    }

    [WinFormsFact]
    public void ScrollableControl_ScrollToControl_ReturnsLocationWithoutScrolling()
    {
        // ScrollToControl only calculates where to scroll; the container stays where it is.
        using SubScrollableControl control = CreateContainer();
        using Control content = new() { Bounds = new Rectangle(0, 0, 1000, 1200) };
        using Control child = new() { Bounds = new Rectangle(500, 600, 40, 30) };
        control.Controls.AddRange(content, child);

        Point location = control.CallBaseScrollToControl(child);
        Rectangle client = control.ClientRectangle;
        Assert.Equal(new Point(client.Width - 540, client.Height - 630), location);
        Assert.Equal(Point.Empty, control.AutoScrollPosition);
        Assert.Equal(new Point(500, 600), child.Location);
    }

    [WinFormsFact]
    public void ScrollableControl_ScrollToControl_ControlWithoutParent_ThrowsInvalidOperationException()
    {
        // A control that isn't parented anywhere can't be mapped into the container's coordinates.
        using SubScrollableControl control = CreateContainer();
        using Control orphan = new() { Bounds = new Rectangle(500, 600, 40, 30) };

        Assert.Throws<InvalidOperationException>(() => control.CallBaseScrollToControl(orphan));
        Assert.Equal(Point.Empty, control.AutoScrollPosition);
    }

    [WinFormsTheory]
    [InlineData(true, (int)SCROLLBAR_COMMAND.SB_LINEUP, ScrollEventType.SmallDecrement, false)]
    [InlineData(true, (int)SCROLLBAR_COMMAND.SB_LINEUP, ScrollEventType.SmallDecrement, true)]
    [InlineData(true, (int)SCROLLBAR_COMMAND.SB_LINEDOWN, ScrollEventType.SmallIncrement, false)]
    [InlineData(true, (int)SCROLLBAR_COMMAND.SB_LINEDOWN, ScrollEventType.SmallIncrement, true)]
    [InlineData(true, (int)SCROLLBAR_COMMAND.SB_PAGEUP, ScrollEventType.LargeDecrement, false)]
    [InlineData(true, (int)SCROLLBAR_COMMAND.SB_PAGEUP, ScrollEventType.LargeDecrement, true)]
    [InlineData(true, (int)SCROLLBAR_COMMAND.SB_PAGEDOWN, ScrollEventType.LargeIncrement, false)]
    [InlineData(true, (int)SCROLLBAR_COMMAND.SB_PAGEDOWN, ScrollEventType.LargeIncrement, true)]
    [InlineData(true, (int)SCROLLBAR_COMMAND.SB_TOP, ScrollEventType.First, false)]
    [InlineData(true, (int)SCROLLBAR_COMMAND.SB_BOTTOM, ScrollEventType.Last, false)]
    [InlineData(true, (int)SCROLLBAR_COMMAND.SB_ENDSCROLL, ScrollEventType.EndScroll, false)]
    [InlineData(false, (int)SCROLLBAR_COMMAND.SB_LINELEFT, ScrollEventType.SmallDecrement, false)]
    [InlineData(false, (int)SCROLLBAR_COMMAND.SB_LINELEFT, ScrollEventType.SmallDecrement, true)]
    [InlineData(false, (int)SCROLLBAR_COMMAND.SB_LINERIGHT, ScrollEventType.SmallIncrement, false)]
    [InlineData(false, (int)SCROLLBAR_COMMAND.SB_LINERIGHT, ScrollEventType.SmallIncrement, true)]
    [InlineData(false, (int)SCROLLBAR_COMMAND.SB_PAGELEFT, ScrollEventType.LargeDecrement, false)]
    [InlineData(false, (int)SCROLLBAR_COMMAND.SB_PAGELEFT, ScrollEventType.LargeDecrement, true)]
    [InlineData(false, (int)SCROLLBAR_COMMAND.SB_PAGERIGHT, ScrollEventType.LargeIncrement, false)]
    [InlineData(false, (int)SCROLLBAR_COMMAND.SB_PAGERIGHT, ScrollEventType.LargeIncrement, true)]
    [InlineData(false, (int)SCROLLBAR_COMMAND.SB_LEFT, ScrollEventType.First, false)]
    [InlineData(false, (int)SCROLLBAR_COMMAND.SB_RIGHT, ScrollEventType.Last, false)]
    [InlineData(false, (int)SCROLLBAR_COMMAND.SB_ENDSCROLL, ScrollEventType.EndScroll, false)]
    public void ScrollableControl_WndProc_ScrollCommand_MovesByScrollBarChange(bool vertical, int command, ScrollEventType type, bool nearEnd)
    {
        // A scroll bar command for the container's own scroll bar moves the content by that bar's small or large
        // change, stops at either end of the range when less than a full step remains, and reports the move
        // through the Scroll event.
        const int MiddleStart = 250;
        const int OtherAxisPosition = 20;
        using SubScrollableControl control = CreateContainer();
        using Control content = new() { Bounds = new Rectangle(0, 0, 800, 800) };
        control.Controls.Add(content);

        Rectangle client = control.ClientRectangle;
        if (client.Width == client.Height)
        {
            // Unusual system scroll bar sizes can leave a square viewport; widen it so the two bars stay distinct.
            control.Width += 20;
            client = control.ClientRectangle;
        }

        Rectangle display = control.DisplayRectangle;
        Assert.NotEqual(client.Width, client.Height);
        ScrollProperties bar = vertical ? control.VerticalScroll : control.HorizontalScroll;
        int largeChange = bar.LargeChange;
        int maxPosition = vertical
            ? display.Height - client.Height
            : display.Width - client.Width;
        Assert.Equal(vertical ? client.Height : client.Width, largeChange);
        Assert.Equal(AutoScrollSmallChange, bar.SmallChange);
        Assert.True(largeChange < MiddleStart);
        Assert.True(MiddleStart + largeChange < maxPosition);

        int start = (type, nearEnd) switch
        {
            (_, false) => MiddleStart,
            (ScrollEventType.SmallDecrement, true) => 2,
            (ScrollEventType.SmallIncrement, true) => maxPosition - 2,
            (ScrollEventType.LargeDecrement, true) => largeChange - 1,
            (ScrollEventType.LargeIncrement, true) => maxPosition - largeChange + 1,
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
        int expected = (type, nearEnd) switch
        {
            (ScrollEventType.SmallDecrement, false) => start - AutoScrollSmallChange,
            (ScrollEventType.SmallIncrement, false) => start + AutoScrollSmallChange,
            (ScrollEventType.LargeDecrement, false) => start - largeChange,
            (ScrollEventType.LargeIncrement, false) => start + largeChange,
            (ScrollEventType.SmallDecrement or ScrollEventType.LargeDecrement, true) => 0,
            (ScrollEventType.SmallIncrement or ScrollEventType.LargeIncrement, true) => maxPosition,
            (ScrollEventType.First, _) => 0,
            (ScrollEventType.Last, _) => maxPosition,
            _ => start
        };

        // A vertical line-up that starts inside the first step reports the unclamped value in the Scroll event,
        // although the position itself stops at zero; the horizontal bar reports the clamped value.
        int expectedEventValue = vertical && nearEnd && type == ScrollEventType.SmallDecrement
            ? start - AutoScrollSmallChange
            : expected;

        control.AutoScrollPosition = vertical
            ? new Point(OtherAxisPosition, start)
            : new Point(start, OtherAxisPosition);
        Assert.Equal(start, bar.Value);
        Assert.False(control.GetScrollState(SubScrollableControl.UserHasScrolled));

        List<ScrollEventArgs> events = [];
        control.Scroll += (sender, e) =>
        {
            Assert.Same(control, sender);
            events.Add(e);
        };

        // Dispatch the command straight to the managed window procedure; no window message is sent or posted.
        Message m = Message.Create(control.Handle, vertical ? (int)PInvokeCore.WM_VSCROLL : (int)PInvokeCore.WM_HSCROLL, command, 0);
        control.WndProc(ref m);

        Point expectedPosition = vertical
            ? new Point(-OtherAxisPosition, -expected)
            : new Point(-expected, -OtherAxisPosition);
        Assert.Equal(expectedPosition, control.AutoScrollPosition);
        Assert.Equal(expectedPosition, content.Location);
        Assert.Equal(expected, bar.Value);
        AssertScrollBarsMatchPosition(control);

        // Every command for the container's own bar, including the end of a scroll, marks the position as user-chosen.
        Assert.True(control.GetScrollState(SubScrollableControl.UserHasScrolled));
        if (type == ScrollEventType.EndScroll)
        {
            Assert.Empty(events);
        }
        else
        {
            ScrollEventArgs scrollArgs = Assert.Single(events);
            Assert.Equal(type, scrollArgs.Type);
            Assert.Equal(start, scrollArgs.OldValue);
            Assert.Equal(expectedEventValue, scrollArgs.NewValue);
            Assert.Equal(vertical ? ScrollOrientation.VerticalScroll : ScrollOrientation.HorizontalScroll, scrollArgs.ScrollOrientation);
        }
    }

    [WinFormsFact]
    public void ScrollableControl_OnMouseWheel_ScrollsVerticallyWithinRange()
    {
        // The wheel scrolls the vertical bar by the wheel delta and stops at both ends of the range.
        using SubScrollableControl control = CreateContainer();
        using Control content = new() { Bounds = new Rectangle(0, 0, 800, 800) };
        control.Controls.Add(content);
        int maxPosition = control.DisplayRectangle.Height - control.ClientRectangle.Height;

        HandledMouseEventArgs down = new(MouseButtons.None, clicks: 0, x: 0, y: 0, delta: -120);
        control.OnMouseWheel(down);
        Assert.True(down.Handled);
        Assert.Equal(new Point(0, -120), control.AutoScrollPosition);
        Assert.Equal(new Point(0, -120), content.Location);
        AssertScrollBarsMatchPosition(control);

        HandledMouseEventArgs up = new(MouseButtons.None, clicks: 0, x: 0, y: 0, delta: 360);
        control.OnMouseWheel(up);
        Assert.True(up.Handled);
        Assert.Equal(Point.Empty, control.AutoScrollPosition);
        AssertScrollBarsMatchPosition(control);

        HandledMouseEventArgs farDown = new(MouseButtons.None, clicks: 0, x: 0, y: 0, delta: -100_000);
        control.OnMouseWheel(farDown);
        Assert.True(farDown.Handled);
        Assert.Equal(new Point(0, -maxPosition), control.AutoScrollPosition);
        Assert.Equal(control.ClientRectangle.Height, content.Bottom);
        AssertScrollBarsMatchPosition(control);
    }

    [WinFormsFact]
    public void ScrollableControl_OnMouseWheel_ScrollsHorizontallyWithoutVerticalBar()
    {
        // When only the horizontal bar is shown, the wheel scrolls horizontally instead.
        using SubScrollableControl control = CreateContainer();
        using Control content = new() { Bounds = new Rectangle(0, 0, 800, 50) };
        control.Controls.Add(content);
        Assert.True(control.HorizontalScroll.Visible);
        Assert.False(control.VerticalScroll.Visible);

        HandledMouseEventArgs e = new(MouseButtons.None, clicks: 0, x: 0, y: 0, delta: -120);
        control.OnMouseWheel(e);
        Assert.True(e.Handled);
        Assert.Equal(new Point(-120, 0), control.AutoScrollPosition);
        Assert.Equal(new Point(-120, 0), content.Location);
        AssertScrollBarMatchesPosition(
            control,
            control.HorizontalScroll,
            SCROLLBAR_CONSTANTS.SB_HORZ,
            extent: control.DisplayRectangle.Width,
            page: control.ClientRectangle.Width,
            position: 120);
    }

    [WinFormsFact]
    public void ScrollableControl_OnMouseWheel_ContentFits_LeavesEventUnhandled()
    {
        // Without scroll bars the container doesn't consume the wheel, so it can be handled elsewhere.
        using SubScrollableControl control = CreateContainer();
        using Control content = new() { Bounds = new Rectangle(0, 0, 50, 50) };
        control.Controls.Add(content);

        HandledMouseEventArgs e = new(MouseButtons.None, clicks: 0, x: 0, y: 0, delta: -120);
        control.OnMouseWheel(e);
        Assert.False(e.Handled);
        Assert.Equal(Point.Empty, control.AutoScrollPosition);
        Assert.Equal(Point.Empty, content.Location);
    }

    private static SubScrollableControl CreateContainer(bool autoScroll = true)
    {
        SubScrollableControl control = new()
        {
            ClientSize = new Size(ContainerWidth, ContainerHeight),
            AutoScroll = autoScroll
        };
        control.CreateControl();
        Assert.True(control.Created);

        return control;
    }

    private static void AssertScrollBarsMatchPosition(ScrollableControl control)
    {
        Rectangle client = control.ClientRectangle;
        Rectangle display = control.DisplayRectangle;
        Point position = control.AutoScrollPosition;
        Assert.Equal(position, display.Location);

        AssertScrollBarMatchesPosition(
            control,
            control.HorizontalScroll,
            SCROLLBAR_CONSTANTS.SB_HORZ,
            extent: display.Width,
            page: client.Width,
            position: -position.X);
        AssertScrollBarMatchesPosition(
            control,
            control.VerticalScroll,
            SCROLLBAR_CONSTANTS.SB_VERT,
            extent: display.Height,
            page: client.Height,
            position: -position.Y);
    }

    private static unsafe void AssertScrollBarMatchesPosition(
        ScrollableControl control,
        ScrollProperties bar,
        SCROLLBAR_CONSTANTS nativeBar,
        int extent,
        int page,
        int position)
    {
        Assert.True(bar.Visible);
        Assert.Equal(0, bar.Minimum);
        Assert.Equal(extent - 1, bar.Maximum);
        Assert.Equal(page, bar.LargeChange);
        Assert.Equal(AutoScrollSmallChange, bar.SmallChange);
        Assert.Equal(position, bar.Value);

        SCROLLINFO info = new()
        {
            cbSize = (uint)sizeof(SCROLLINFO),
            fMask = SCROLLINFO_MASK.SIF_RANGE | SCROLLINFO_MASK.SIF_PAGE | SCROLLINFO_MASK.SIF_POS
        };
        bool succeeded = PInvoke.GetScrollInfo((HWND)control.Handle, nativeBar, ref info);
        Assert.True(succeeded);
        Assert.Equal(0, info.nMin);
        Assert.Equal(extent - 1, info.nMax);
        Assert.Equal((uint)page, info.nPage);
        Assert.Equal(position, info.nPos);
    }

    /// <summary>
    ///  Exposes the protected scrolling members of <see cref="ScrollableControl"/> and lets a test replace the
    ///  scroll location that <see cref="ScrollableControl.ScrollControlIntoView(Control?)"/> uses.
    /// </summary>
    private class SubScrollableControl : ScrollableControl
    {
        public const int UserHasScrolled = ScrollStateUserHasScrolled;

        public Func<Control, Point>? ScrollToControlHandler { get; set; }

        public Point CallBaseScrollToControl(Control activeControl) => base.ScrollToControl(activeControl);

        public new bool GetScrollState(int bit) => base.GetScrollState(bit);

        public new void SetScrollState(int bit, bool value) => base.SetScrollState(bit, value);

        public new void OnMouseWheel(MouseEventArgs e) => base.OnMouseWheel(e);

        public new void WndProc(ref Message m) => base.WndProc(ref m);

        protected override Point ScrollToControl(Control activeControl)
            => ScrollToControlHandler is null
                ? base.ScrollToControl(activeControl)
                : ScrollToControlHandler(activeControl);
    }
}
