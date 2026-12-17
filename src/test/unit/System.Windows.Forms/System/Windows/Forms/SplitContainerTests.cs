// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the runtime layout and input behavior of a split container.
/// </summary>
public class SplitContainerTests
{
    private const int InitialDistance = 48;
    private const int FirstPanelMinimum = 31;
    private const int SecondPanelMinimum = 37;

    [WinFormsTheory]
    [InlineData(Orientation.Vertical)]
    [InlineData(Orientation.Horizontal)]
    public void SplitterDistance_ClampsToPanelMinimumsAndRaisesMoved(Orientation orientation)
    {
        // Moving the divider past either end preserves both panels' minimum sizes.
        using SplitContainer container = CreateContainer(orientation);
        List<Point> moved = [];
        container.SplitterMoved += (_, e) => moved.Add(new Point(e.SplitX, e.SplitY));
        int maximum = GetSplitLength(container) - container.SplitterWidth - SecondPanelMinimum;

        container.SplitterDistance = 0;
        AssertSplitBounds(container, FirstPanelMinimum);

        container.SplitterDistance = GetSplitLength(container);
        AssertSplitBounds(container, maximum);

        container.SplitterDistance = maximum;
        Assert.Equal([SplitPoint(orientation, FirstPanelMinimum), SplitPoint(orientation, maximum)], moved);
        Assert.False(container.IsHandleCreated);
    }

    [WinFormsFact]
    public void SplitterLayout_ChangingMinimumAndOrientationReflowsPanels()
    {
        // Raising the first panel's minimum moves the divider, and rotating keeps the new distance.
        using SplitContainer container = CreateContainer(Orientation.Vertical);
        const int NewMinimum = InitialDistance + 5;

        container.Panel1MinSize = NewMinimum;
        AssertSplitBounds(container, NewMinimum);

        container.Orientation = Orientation.Horizontal;
        Assert.Equal(Orientation.Horizontal, container.Orientation);
        AssertSplitBounds(container, NewMinimum);
        Assert.False(container.IsHandleCreated);
    }

    [WinFormsFact]
    public void SplitterLayout_InvalidConstraintsDoNotChangeBounds()
    {
        // Reject negative distances and minimums, and a zero-width divider, without changing panel layout.
        using SplitContainer container = CreateContainer(Orientation.Vertical);
        int originalDistance = container.SplitterDistance;
        int originalWidth = container.SplitterWidth;
        int originalPanel1Minimum = container.Panel1MinSize;
        int originalPanel2Minimum = container.Panel2MinSize;
        int moved = 0;
        container.SplitterMoved += (_, _) => moved++;

        Assert.Throws<ArgumentOutOfRangeException>(nameof(SplitContainer.SplitterDistance), () => container.SplitterDistance = -1);
        Assert.Throws<ArgumentOutOfRangeException>("value", () => container.Panel1MinSize = -1);
        Assert.Throws<ArgumentOutOfRangeException>("value", () => container.Panel2MinSize = -1);
        Assert.Throws<ArgumentOutOfRangeException>("value", () => container.SplitterWidth = 0);

        Assert.Equal(originalWidth, container.SplitterWidth);
        Assert.Equal(originalPanel1Minimum, container.Panel1MinSize);
        Assert.Equal(originalPanel2Minimum, container.Panel2MinSize);
        AssertSplitBounds(container, originalDistance);
        Assert.Equal(0, moved);
        Assert.False(container.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(Orientation.Vertical, FixedPanel.None)]
    [InlineData(Orientation.Vertical, FixedPanel.Panel1)]
    [InlineData(Orientation.Vertical, FixedPanel.Panel2)]
    [InlineData(Orientation.Horizontal, FixedPanel.None)]
    [InlineData(Orientation.Horizontal, FixedPanel.Panel1)]
    [InlineData(Orientation.Horizontal, FixedPanel.Panel2)]
    public void Resize_PreservesFixedPanelSizeOrSplitProportion(Orientation orientation, FixedPanel fixedPanel)
    {
        // The fixed panel keeps its size; without one, both panels share the resize proportionally.
        using SplitContainer container = CreateContainer(orientation);
        container.FixedPanel = fixedPanel;
        int originalLength = GetSplitLength(container);
        int originalDistance = container.SplitterDistance;
        int originalPanel2Length = originalLength - originalDistance - container.SplitterWidth;
        AssertSplitBounds(container, originalDistance);

        container.Size = new Size(container.ClientSize.Width * 2, container.ClientSize.Height * 2);

        int newLength = GetSplitLength(container);
        int expectedDistance = fixedPanel switch
        {
            FixedPanel.Panel1 => originalDistance,
            FixedPanel.Panel2 => newLength - container.SplitterWidth - originalPanel2Length,
            _ => newLength * originalDistance / originalLength,
        };

        AssertSplitBounds(container, expectedDistance);
        Assert.False(container.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(Orientation.Vertical)]
    [InlineData(Orientation.Horizontal)]
    public void CollapsePanels_SwitchesVisiblePanelAndRestoresSplit(Orientation orientation)
    {
        // Each collapse fills the container with the other panel without removing either owned panel.
        using SplitContainer container = CreateContainer(orientation);
        int originalDistance = container.SplitterDistance;
        SplitterPanel panel1 = container.Panel1;
        SplitterPanel panel2 = container.Panel2;

        container.Panel1Collapsed = true;
        Assert.False(panel1.Visible);
        Assert.True(panel2.Visible);
        Assert.Equal(container.ClientRectangle, panel2.Bounds);
        AssertOwnedPanels(container, panel1, panel2);

        container.Panel2Collapsed = true;
        Assert.False(container.Panel1Collapsed);
        Assert.True(panel1.Visible);
        Assert.False(panel2.Visible);
        Assert.Equal(container.ClientRectangle, panel1.Bounds);
        AssertOwnedPanels(container, panel1, panel2);

        container.Panel2Collapsed = false;
        Assert.True(panel1.Visible);
        Assert.True(panel2.Visible);
        AssertSplitBounds(container, originalDistance);
        AssertOwnedPanels(container, panel1, panel2);
        Assert.False(container.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(Orientation.Vertical, false, false)]
    [InlineData(Orientation.Vertical, true, false)]
    [InlineData(Orientation.Vertical, true, true)]
    [InlineData(Orientation.Horizontal, false, false)]
    [InlineData(Orientation.Horizontal, true, false)]
    [InlineData(Orientation.Horizontal, true, true)]
    public void MouseDrag_RespectsPanelMinimumsAndMovingCancellation(
        Orientation orientation, bool towardPanel2, bool cancel)
    {
        // A drag previews the candidate position before committing it unless SplitterMoving cancels it.
        using SubSplitContainer container = CreateContainer(orientation);
        container.Visible = false;
        int originalDistance = container.SplitterDistance;
        int maximum = GetSplitLength(container) - container.SplitterWidth - container.Panel2MinSize;
        int candidate = towardPanel2 ? maximum : container.Panel1MinSize;
        Point start = container.SplitterRectangle.Location;
        Point end = SplitPoint(orientation, towardPanel2 ? candidate : -1);
        Point? overshoot = towardPanel2 && !cancel ? SplitPoint(orientation, GetSplitLength(container)) : null;
        List<(string Event, Point Position, int Distance)> notifications = [];
        container.SplitterMoving += (_, e) =>
        {
            notifications.Add(("Moving", new Point(e.SplitX, e.SplitY), container.SplitterDistance));
            e.Cancel = cancel;
        };
        container.SplitterMoved += (_, e) =>
            notifications.Add(("Moved", new Point(e.SplitX, e.SplitY), container.SplitterDistance));

        container.Drag(start, end, overshoot);

        AssertSplitBounds(container, cancel ? originalDistance : candidate);
        Point position = SplitPoint(orientation, candidate);
        if (cancel)
        {
            Assert.Equal([("Moving", position, originalDistance)], notifications);
        }
        else if (overshoot.HasValue)
        {
            Point previewLimit = SplitPoint(orientation, maximum + container.SplitterWidth);
            Assert.Equal(
                [("Moving", position, originalDistance), ("Moving", previewLimit, originalDistance), ("Moved", position, candidate)],
                notifications);
        }
        else
        {
            Assert.Equal([("Moving", position, originalDistance), ("Moved", position, candidate)], notifications);
        }
    }

    [WinFormsTheory]
    [InlineData(Orientation.Vertical, Keys.Left, false)]
    [InlineData(Orientation.Vertical, Keys.Right, true)]
    [InlineData(Orientation.Horizontal, Keys.Up, false)]
    [InlineData(Orientation.Horizontal, Keys.Down, true)]
    public void ArrowKeys_StopAtPanelMinimumAndFixedSplitterRejectsInput(
        Orientation orientation, Keys key, bool towardPanel2)
    {
        // A repeated arrow stops at the panel minimum; locking the divider then rejects both arrow and drag input.
        const int Increment = 5;
        using SubSplitContainer container = CreateContainer(orientation);
        container.Visible = false;
        container.SplitterIncrement = Increment;
        int boundary = towardPanel2
            ? GetSplitLength(container) - container.SplitterWidth - container.Panel2MinSize
            : container.Panel1MinSize;
        int originalDistance = towardPanel2 ? boundary - Increment : boundary + Increment;
        container.SplitterDistance = originalDistance;
        container.ClickSplitter();
        List<(string Event, Point Position, int Distance)> notifications = [];
        container.SplitterMoving += (_, e) =>
            notifications.Add(("Moving", new Point(e.SplitX, e.SplitY), container.SplitterDistance));
        container.SplitterMoved += (_, e) =>
            notifications.Add(("Moved", new Point(e.SplitX, e.SplitY), container.SplitterDistance));

        container.PressArrowTwice(key);

        AssertSplitBounds(container, boundary);
        Point position = SplitPoint(orientation, boundary);
        Assert.Equal([("Moving", position, originalDistance), ("Moved", position, boundary)], notifications);

        container.IsSplitterFixed = true;
        notifications.Clear();
        Keys awayFromBoundary = key switch
        {
            Keys.Left => Keys.Right,
            Keys.Right => Keys.Left,
            Keys.Up => Keys.Down,
            _ => Keys.Up,
        };
        container.PressArrowTwice(awayFromBoundary);
        container.Drag(container.SplitterRectangle.Location, SplitPoint(orientation, InitialDistance));

        AssertSplitBounds(container, boundary);
        Assert.Empty(notifications);
    }

    private static SubSplitContainer CreateContainer(Orientation orientation)
    {
        SubSplitContainer container = new()
        {
            Size = new Size(192, 128),
            Orientation = orientation,
            SplitterWidth = 7,
            Panel1MinSize = FirstPanelMinimum,
            Panel2MinSize = SecondPanelMinimum,
            SplitterDistance = InitialDistance,
        };

        Assert.Equal(orientation, container.Orientation);
        return container;
    }

    private static Point SplitPoint(Orientation orientation, int distance)
        => orientation == Orientation.Vertical ? new Point(distance, 0) : new Point(0, distance);

    private static int GetSplitLength(SplitContainer container)
        => container.Orientation == Orientation.Vertical ? container.ClientSize.Width : container.ClientSize.Height;

    private static void AssertSplitBounds(SplitContainer container, int distance)
    {
        Size client = container.ClientSize;
        int panel2Start = distance + container.SplitterWidth;
        Assert.Equal(distance, container.SplitterDistance);

        if (container.Orientation == Orientation.Vertical)
        {
            Assert.Equal(new Rectangle(0, 0, distance, client.Height), container.Panel1.Bounds);
            Assert.Equal(new Rectangle(distance, 0, container.SplitterWidth, client.Height), container.SplitterRectangle);
            Assert.Equal(new Rectangle(panel2Start, 0, client.Width - panel2Start, client.Height), container.Panel2.Bounds);
        }
        else
        {
            Assert.Equal(new Rectangle(0, 0, client.Width, distance), container.Panel1.Bounds);
            Assert.Equal(new Rectangle(0, distance, client.Width, container.SplitterWidth), container.SplitterRectangle);
            Assert.Equal(new Rectangle(0, panel2Start, client.Width, client.Height - panel2Start), container.Panel2.Bounds);
        }
    }

    private static void AssertOwnedPanels(SplitContainer container, SplitterPanel panel1, SplitterPanel panel2)
    {
        Assert.Same(panel1, container.Panel1);
        Assert.Same(panel2, container.Panel2);
        Assert.Same(container, panel1.Parent);
        Assert.Same(container, panel2.Parent);
        Assert.Collection(container.Controls.Cast<Control>(), child => Assert.Same(panel1, child), child => Assert.Same(panel2, child));
    }

    /// <summary>
    ///  Drives the input handlers directly without native input or window activation.
    /// </summary>
    private sealed class SubSplitContainer : SplitContainer
    {
        internal void ClickSplitter()
            => RunMouseGesture(SplitterRectangle.Location, null);

        internal void Drag(Point start, Point end, Point? finalMove = null)
            => RunMouseGesture(start, end, finalMove);

        internal void PressArrowTwice(Keys key)
        {
            OnKeyDown(new KeyEventArgs(key));
            OnKeyDown(new KeyEventArgs(key));
            OnKeyUp(new KeyEventArgs(key));
        }

        private void RunMouseGesture(Point start, Point? end, Point? finalMove = null)
        {
            try
            {
                OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, start.X, start.Y, 0));
                if (end is Point move)
                {
                    OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, move.X, move.Y, 0));
                }

                if (finalMove is Point lastMove)
                {
                    OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, lastMove.X, lastMove.Y, 0));
                }

                Point release = finalMove ?? end ?? start;
                OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, release.X, release.Y, 0));
            }
            finally
            {
                // A canceled drag can bypass the mouse-up handler's capture release.
                Capture = false;
            }
        }
    }
}
