// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the bounds of anchored controls as their containers resize.
/// </summary>
public class AnchorResizeLayoutTests
{
    private const AnchorStyles LeadingEdges = AnchorStyles.Left | AnchorStyles.Top;
    private const AnchorStyles TrailingEdges = AnchorStyles.Right | AnchorStyles.Bottom;
    private const AnchorStyles HorizontalEdges = AnchorStyles.Left | AnchorStyles.Right;
    private const AnchorStyles VerticalEdges = AnchorStyles.Top | AnchorStyles.Bottom;
    private const AnchorStyles AllEdges = LeadingEdges | TrailingEdges;

    public static TheoryData<bool, AnchorStyles, Rectangle> ResizeBoundsData()
    {
        TheoryData<bool, AnchorStyles, Rectangle> data = new();
        foreach (bool useV2 in new[] { false, true })
        {
            data.Add(useV2, AnchorStyles.None, new Rectangle(40, 45, 40, 30));
            data.Add(useV2, LeadingEdges, new Rectangle(20, 15, 40, 30));
            data.Add(useV2, TrailingEdges, new Rectangle(60, 75, 40, 30));
            data.Add(useV2, HorizontalEdges, new Rectangle(20, 45, 80, 30));
            data.Add(useV2, VerticalEdges, new Rectangle(40, 15, 40, 90));
            data.Add(useV2, AllEdges, new Rectangle(20, 15, 80, 90));
        }

        return data;
    }

    [WinFormsTheory]
    [MemberData(nameof(ResizeBoundsData))]
    public void Anchor_ParentGrowsAndShrinks_PreservesEdgeOrCenterOffsets(
        bool useV2, AnchorStyles anchors, Rectangle grownBounds)
    {
        // Grow both axes by different amounts, then shrink to the starting size without accumulating drift.
        using AnchorLayoutV2Scope scope = new(useV2);
        using Panel parent = new() { Size = new Size(100, 90) };
        Rectangle initialBounds = new(20, 15, 40, 30);
        using Control child = new() { Bounds = initialBounds, Anchor = anchors };
        parent.Controls.Add(child);
        Assert.Equal(initialBounds, child.Bounds);

        parent.Size = new Size(140, 150);
        Assert.Equal(grownBounds, child.Bounds);

        parent.Size = new Size(100, 90);
        Assert.Equal(initialBounds, child.Bounds);
        Assert.False(parent.IsHandleCreated);
        Assert.False(child.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void Anchor_None_OddParentSizesUseEngineRounding(bool useV2, int offsetAfterOddShrink)
    {
        // Legacy layout uses half the current size; V2 carries the unused pixel until the next resize.
        using AnchorLayoutV2Scope scope = new(useV2);
        using Panel parent = new() { Size = new Size(100, 90) };
        using Control child = new() { Bounds = new Rectangle(20, 15, 40, 30), Anchor = AnchorStyles.None };
        parent.Controls.Add(child);

        parent.Size = new Size(101, 91);
        Assert.Equal(new Rectangle(20, 15, 40, 30), child.Bounds);

        parent.Size = new Size(102, 92);
        Assert.Equal(new Rectangle(21, 16, 40, 30), child.Bounds);

        parent.Size = new Size(101, 91);
        Assert.Equal(new Rectangle(20 + offsetAfterOddShrink, 15 + offsetAfterOddShrink, 40, 30), child.Bounds);

        parent.Size = new Size(100, 90);
        Assert.Equal(new Rectangle(20, 15, 40, 30), child.Bounds);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Anchor_AllEdges_ClampedSizesDoNotReplaceAnchorDistances(bool useV2)
    {
        // Cross both limits and return within range; clamping must not become the next resize baseline.
        using AnchorLayoutV2Scope scope = new(useV2);
        using Panel parent = new() { Size = new Size(100, 90) };
        using Control child = new()
        {
            Anchor = AllEdges,
            Bounds = new Rectangle(20, 15, 40, 30),
            MinimumSize = new Size(15, 12),
            MaximumSize = new Size(55, 50)
        };
        parent.Controls.Add(child);

        parent.Size = new Size(60, 50);
        Assert.Equal(new Rectangle(20, 15, 15, 12), child.Bounds);

        parent.Size = new Size(150, 130);
        Assert.Equal(new Rectangle(20, 15, 55, 50), child.Bounds);

        parent.Size = new Size(100, 90);
        Assert.Equal(new Rectangle(20, 15, 40, 30), child.Bounds);
    }

    [WinFormsTheory]
    [InlineData(false, AutoSizeMode.GrowOnly, 25)]
    [InlineData(false, AutoSizeMode.GrowAndShrink, 15)]
    [InlineData(true, AutoSizeMode.GrowOnly, 25)]
    [InlineData(true, AutoSizeMode.GrowAndShrink, 15)]
    public void Anchor_TrailingEdges_AutoSizeRespectsModeAndLimits(bool useV2, AutoSizeMode mode, int expectedHeight)
    {
        // Grow leftward up to MaximumSize; only GrowAndShrink may reduce the height, down to MinimumSize.
        // A nonzero maximum height is used because setting a zero axis truncates the current bounds immediately.
        using AnchorLayoutV2Scope scope = new(useV2);
        using Panel parent = new() { Size = new Size(100, 90) };
        using PreferredSizePanel child = new(new Size(60, 10))
        {
            Anchor = TrailingEdges,
            Bounds = new Rectangle(20, 15, 30, 25),
            MinimumSize = new Size(0, 15),
            MaximumSize = new Size(50, 100),
            AutoSizeMode = mode,
            AutoSize = true
        };
        parent.Controls.Add(child);
        Assert.Equal(new Rectangle(0, 40 - expectedHeight, 50, expectedHeight), child.Bounds);

        parent.Size = new Size(140, 120);
        Assert.Equal(new Rectangle(40, 70 - expectedHeight, 50, expectedHeight), child.Bounds);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Anchor_AllEdges_AutoSizeUsesAvailableWidthAndHeight(bool useV2)
    {
        // With all edges anchored, AutoSize must offer the available width and height to the child,
        // and limit it to its preferred size once more space is available than it needs.
        using AnchorLayoutV2Scope scope = new(useV2);
        using Panel parent = new() { Size = new Size(100, 90) };
        using PreferredSizePanel child = new(new Size(80, 70))
        {
            Anchor = AllEdges,
            Bounds = new Rectangle(20, 15, 40, 30),
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            AutoSize = true
        };
        parent.Controls.Add(child);
        Assert.Equal(new Rectangle(20, 15, 40, 30), child.Bounds);

        parent.Size = new Size(120, 100);
        Assert.Equal(new Rectangle(20, 15, 60, 40), child.Bounds);

        parent.Size = new Size(80, 80);
        Assert.Equal(new Rectangle(20, 15, 20, 20), child.Bounds);

        // The anchored space is now 140×100, larger than the preferred 80×70.
        parent.Size = new Size(200, 160);
        Assert.Equal(new Rectangle(20, 15, 80, 70), child.Bounds);
    }

    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Anchor_TrailingEdges_InitiallyZeroSizedParent(bool useV2, bool autoSizeParent)
    {
        // A zero-width AutoSize parent defers anchor layout; a regular parent lays out the nonzero axis.
        using AnchorLayoutV2Scope scope = new(useV2);
        using Panel parent = new() { Size = Size.Empty, AutoSize = autoSizeParent };
        Rectangle initialBounds = new(20, 15, 40, 30);
        using Control child = new() { Bounds = initialBounds, Anchor = TrailingEdges };
        parent.Controls.Add(child);
        Assert.Equal(initialBounds, child.Bounds);

        parent.Height = 80;
        Assert.Equal(autoSizeParent ? initialBounds : new Rectangle(20, 95, 40, 30), child.Bounds);

        parent.Size = new Size(100, 90);
        Assert.Equal(new Rectangle(120, 105, 40, 30), child.Bounds);
    }

    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Anchor_ParentResizedWhileSuspended_UsesExpectedBaseline(bool useV2, bool performLayout)
    {
        // V2 defers initial anchors until resume; legacy layout keeps the zero-size baseline on immediate layout.
        using AnchorLayoutV2Scope scope = new(useV2);
        using Panel parent = new() { Size = Size.Empty };
        Rectangle initialBounds = new(20, 15, 40, 30);
        using Control child = new() { Bounds = initialBounds, Anchor = TrailingEdges };

        parent.SuspendLayout();
        parent.Controls.Add(child);
        parent.Size = new Size(100, 90);
        parent.ResumeLayout(performLayout);
        bool usesZeroSizeBaseline = !useV2 && performLayout;
        Assert.Equal(usesZeroSizeBaseline ? new Rectangle(120, 105, 40, 30) : initialBounds, child.Bounds);

        parent.Size = new Size(140, 120);
        Assert.Equal(
            usesZeroSizeBaseline ? new Rectangle(160, 135, 40, 30) : new Rectangle(60, 45, 40, 30),
            child.Bounds);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Anchor_ChangedAfterResize_UsesNewEdgesAndExplicitBounds(bool useV2)
    {
        // Release both trailing anchors after resizing, then move and resize the child explicitly.
        using AnchorLayoutV2Scope scope = new(useV2);
        using Panel parent = new() { Size = new Size(100, 90) };
        using Control child = new() { Bounds = new Rectangle(20, 15, 40, 30), Anchor = TrailingEdges };
        parent.Controls.Add(child);
        parent.Size = new Size(140, 120);
        Assert.Equal(new Rectangle(60, 45, 40, 30), child.Bounds);

        child.Anchor = AnchorStyles.None;
        Assert.Equal(new Rectangle(60, 45, 40, 30), child.Bounds);
        parent.Size = new Size(160, 140);
        Assert.Equal(new Rectangle(70, 55, 40, 30), child.Bounds);

        child.Bounds = new Rectangle(30, 25, 50, 40);
        parent.Size = new Size(180, 160);
        Assert.Equal(new Rectangle(40, 35, 50, 40), child.Bounds);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Anchor_ReparentedChild_UsesNewParentSizeAsBaseline(bool useV2)
    {
        // Moving the child to a differently sized parent must not carry over its old edge distances.
        using AnchorLayoutV2Scope scope = new(useV2);
        using Panel oldParent = new() { Size = new Size(100, 90) };
        using Panel newParent = new() { Size = new Size(150, 110) };
        Rectangle initialBounds = new(20, 15, 40, 30);
        using Control child = new() { Bounds = initialBounds, Anchor = AllEdges };
        oldParent.Controls.Add(child);

        newParent.Controls.Add(child);
        Assert.Equal(initialBounds, child.Bounds);

        newParent.Size = new Size(180, 150);
        Assert.Equal(new Rectangle(20, 15, 70, 70), child.Bounds);
    }

    /// <summary>
    ///  Provides a deterministic preferred size without measuring fonts or creating a handle.
    /// </summary>
    private sealed class PreferredSizePanel(Size desiredSize) : Panel
    {
        /// <inheritdoc/>
        internal override Size GetPreferredSizeCore(Size proposedSize)
            => new(Math.Min(desiredSize.Width, proposedSize.Width), Math.Min(desiredSize.Height, proposedSize.Height));
    }
}
