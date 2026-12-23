// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies default layout of docked child controls.
/// </summary>
public class DockedChildLayoutTests
{
    [WinFormsFact]
    public void DockedChildren_UsePaddedDisplayRectangleInReverseZOrder()
    {
        // Scenario: each edge claims its space in z-order, leaving Fill the padded remainder.
        using Panel parent = new()
        {
            Size = new Size(120, 90),
            Padding = new Padding(left: 7, top: 11, right: 13, bottom: 17)
        };
        using Control top = new() { Dock = DockStyle.Top, Height = 12 };
        using Control bottom = new() { Dock = DockStyle.Bottom, Height = 10 };
        using Control left = new() { Dock = DockStyle.Left, Width = 18 };
        using Control right = new() { Dock = DockStyle.Right, Width = 16 };
        using Control fill = new() { Dock = DockStyle.Fill };
        parent.Controls.AddRange(fill, left, right, bottom, top);

        Assert.Equal(new Rectangle(7, 11, 100, 12), top.Bounds);
        Assert.Equal(new Rectangle(7, 63, 100, 10), bottom.Bounds);
        Assert.Equal(new Rectangle(7, 23, 18, 40), left.Bounds);
        Assert.Equal(new Rectangle(91, 23, 16, 40), right.Bounds);
        Assert.Equal(new Rectangle(25, 23, 66, 40), fill.Bounds);

        left.SendToBack();

        Assert.Equal(new Rectangle(7, 11, 18, 62), left.Bounds);
        Assert.Equal(new Rectangle(25, 11, 82, 12), top.Bounds);
        Assert.Equal(new Rectangle(25, 63, 82, 10), bottom.Bounds);
        Assert.Equal(new Rectangle(91, 23, 16, 40), right.Bounds);
        Assert.Equal(new Rectangle(25, 23, 66, 40), fill.Bounds);

        parent.Padding = new Padding(left: 3, top: 5, right: 9, bottom: 7);

        Assert.Equal(new Rectangle(3, 5, 18, 78), left.Bounds);
        Assert.Equal(new Rectangle(21, 5, 90, 12), top.Bounds);
        Assert.Equal(new Rectangle(21, 73, 90, 10), bottom.Bounds);
        Assert.Equal(new Rectangle(95, 17, 16, 56), right.Bounds);
        Assert.Equal(new Rectangle(21, 17, 74, 56), fill.Bounds);

        fill.SendToBack();

        Assert.Equal(new Rectangle(3, 5, 108, 78), fill.Bounds);
        Assert.Equal(new Rectangle(3, 5, 18, 78), left.Bounds);
        Assert.Equal(new Rectangle(21, 5, 90, 12), top.Bounds);
        Assert.False(parent.IsHandleCreated);
    }

    [WinFormsFact]
    public void DockedChildren_HidingEdgeReturnsItsSpaceToFill()
    {
        // Scenario: Fill has no height when an edge takes all the available height, then expands when that edge is hidden.
        using Panel parent = new() { Size = new Size(80, 60), Padding = new Padding(5) };
        using Control top = new() { Dock = DockStyle.Top, Height = 50 };
        using Control fill = new() { Dock = DockStyle.Fill };
        parent.Controls.AddRange(fill, top);

        Assert.Equal(new Rectangle(5, 5, 70, 50), top.Bounds);
        Assert.Equal(new Rectangle(5, 55, 70, 0), fill.Bounds);

        top.Visible = false;

        Assert.Equal(new Rectangle(5, 5, 70, 50), fill.Bounds);

        top.Visible = true;

        Assert.Equal(new Rectangle(5, 55, 70, 0), fill.Bounds);
        Assert.False(parent.IsHandleCreated);
    }

    [WinFormsFact]
    public void DockAndAnchor_SwitchingModesRestoresSpecifiedBounds()
    {
        // Scenario: docking overrides anchoring, but only a different Anchor value (or Dock.None) undocks the child.
        const AnchorStyles DefaultAnchor = AnchorStyles.Top | AnchorStyles.Left;
        const AnchorStyles CustomAnchor = AnchorStyles.Bottom | AnchorStyles.Right;
        Rectangle specifiedBounds = new(40, 30, 23, 13);
        Rectangle dockedBounds = new(0, 0, 120, 90);
        using Control parent = new() { Size = dockedBounds.Size };
        using Control child = new() { Bounds = specifiedBounds, Anchor = CustomAnchor, Parent = parent };

        child.Dock = DockStyle.Fill;

        Assert.Equal(DefaultAnchor, child.Anchor);
        Assert.Equal(dockedBounds, child.Bounds);

        child.Anchor = DefaultAnchor;

        Assert.Equal(DockStyle.Fill, child.Dock);
        Assert.Equal(dockedBounds, child.Bounds);

        child.Anchor = CustomAnchor;

        Assert.Equal(DockStyle.None, child.Dock);
        Assert.Equal(CustomAnchor, child.Anchor);
        Assert.Equal(specifiedBounds, child.Bounds);

        child.Dock = DockStyle.Fill;
        Assert.Equal(dockedBounds, child.Bounds);
        child.Dock = DockStyle.None;

        Assert.Equal(DefaultAnchor, child.Anchor);
        Assert.Equal(specifiedBounds, child.Bounds);
        Assert.False(child.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(DockStyle.Top, 0, 0, 120, 19)]
    [InlineData(DockStyle.Bottom, 0, 71, 120, 19)]
    [InlineData(DockStyle.Left, 0, 0, 31, 90)]
    [InlineData(DockStyle.Right, 89, 0, 31, 90)]
    [InlineData(DockStyle.Fill, 0, 0, 120, 90)]
    public void DockedChild_AutoSizeUsesPreferredThicknessUntilUndocked(DockStyle dock, int x, int y, int width, int height)
    {
        // Scenario: AutoSize determines edge thickness, not the stretched dimension; undocking restores the
        // specified location and lets AutoSize grow the height without shrinking the specified width.
        using Control parent = new() { Size = new Size(120, 90) };
        using PreferredSizeControl child = new()
        {
            Bounds = new Rectangle(40, 30, 45, 13),
            Dock = dock,
            Parent = parent
        };

        child.AutoSize = true;

        Assert.Equal(new Rectangle(x, y, width, height), child.Bounds);

        child.Dock = DockStyle.None;

        Assert.Equal(new Rectangle(40, 30, 45, 19), child.Bounds);
        Assert.False(child.IsHandleCreated);
    }

    /// <summary>
    ///  Supplies a preferred size without measuring text or creating a handle.
    /// </summary>
    private sealed class PreferredSizeControl : Control
    {
        public override Size GetPreferredSize(Size proposedSize) => new(31, 19);
    }
}
