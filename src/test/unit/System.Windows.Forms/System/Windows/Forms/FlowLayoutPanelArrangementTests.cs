// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using Size = System.Drawing.Size;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies how <see cref="FlowLayoutPanel"/> arranges and measures its children for each
///  flow direction, wrapping mode, flow break, margin, padding, visibility, right-to-left
///  and auto-size configuration.
/// </summary>
public class FlowLayoutPanelArrangementTests
{
    private const int PanelWidth = 100;
    private const int PanelHeight = 80;

    private static readonly Padding s_margin = new(left: 1, top: 2, right: 3, bottom: 4);

    // Three 30x30 children with a (1, 2, 3, 4) margin each need 34x36 of flow space, so two
    // of them fit along either axis of a 100x80 panel and the third one overflows.
    [WinFormsTheory]
    [InlineData(FlowDirection.LeftToRight, false, 1, 2, 35, 2, 69, 2)]
    [InlineData(FlowDirection.RightToLeft, false, 67, 2, 33, 2, -1, 2)]
    [InlineData(FlowDirection.TopDown, false, 1, 2, 1, 38, 1, 74)]
    [InlineData(FlowDirection.BottomUp, false, 1, 46, 1, 10, 1, -26)]
    [InlineData(FlowDirection.LeftToRight, true, 1, 2, 35, 2, 1, 38)]
    [InlineData(FlowDirection.RightToLeft, true, 67, 2, 33, 2, 67, 38)]
    [InlineData(FlowDirection.TopDown, true, 1, 2, 1, 38, 35, 2)]
    [InlineData(FlowDirection.BottomUp, true, 1, 46, 1, 10, 35, 46)]
    public void FlowLayoutPanel_Layout_WrapContents_ArrangesChildrenAlongFlowDirection(
        FlowDirection flowDirection,
        bool wrapContents,
        int x0,
        int y0,
        int x1,
        int y1,
        int x2,
        int y2)
    {
        // Scenario: children are placed one after another along the flow direction, starting at
        // the flow's origin edge and offset by their margins. With WrapContents the child that no
        // longer fits starts a new row or column; without it the child overflows the panel.
        using FlowLayoutPanel panel = CreatePanel(flowDirection, wrapContents);
        Control[] children = AddSquareChildren(panel);

        panel.PerformLayout();

        Assert.Equal(new Rectangle(x0, y0, 30, 30), children[0].Bounds);
        Assert.Equal(new Rectangle(x1, y1, 30, 30), children[1].Bounds);
        Assert.Equal(new Rectangle(x2, y2, 30, 30), children[2].Bounds);
    }

    [WinFormsTheory]
    [InlineData(FlowDirection.LeftToRight, true, 0, 0, 102, 36)]
    [InlineData(FlowDirection.LeftToRight, true, 70, 0, 68, 72)]
    [InlineData(FlowDirection.LeftToRight, false, 70, 0, 102, 36)]
    [InlineData(FlowDirection.RightToLeft, true, 70, 0, 68, 72)]
    [InlineData(FlowDirection.TopDown, true, 0, 0, 34, 108)]
    [InlineData(FlowDirection.TopDown, true, 0, 75, 68, 72)]
    [InlineData(FlowDirection.TopDown, false, 0, 75, 34, 108)]
    [InlineData(FlowDirection.BottomUp, true, 0, 75, 68, 72)]
    public void FlowLayoutPanel_GetPreferredSize_MeasuresChildrenAlongFlowDirection(
        FlowDirection flowDirection,
        bool wrapContents,
        int proposedWidth,
        int proposedHeight,
        int expectedWidth,
        int expectedHeight)
    {
        // Scenario: the preferred size is the extent of the arranged children including their
        // margins. An unbounded or non-wrapping flow keeps all children in a single row or column,
        // while a constrained wrapping flow splits them into as many rows or columns as needed.
        using FlowLayoutPanel panel = CreatePanel(flowDirection, wrapContents);
        AddSquareChildren(panel);

        Size preferredSize = panel.GetPreferredSize(new Size(proposedWidth, proposedHeight));

        Assert.Equal(new Size(expectedWidth, expectedHeight), preferredSize);
    }

    [WinFormsFact]
    public void FlowLayoutPanel_GetPreferredSize_ChildWiderThanConstraint_RemeasuresWithWidestChild()
    {
        // Scenario: a child wider than the proposed width forces the measured width to grow to that
        // child. The panel then measures again at the grown width, so the first two children, which
        // did not fit together at the proposed width, share a row and the height covers two rows.
        using FlowLayoutPanel panel = CreatePanel(FlowDirection.LeftToRight, wrapContents: true);
        AddChild(panel, width: 15, height: 10, Padding.Empty);
        AddChild(panel, width: 10, height: 10, Padding.Empty);
        AddChild(panel, width: 30, height: 10, Padding.Empty);

        Size preferredSize = panel.GetPreferredSize(new Size(20, 0));

        Assert.Equal(new Size(30, 20), preferredSize);
    }

    [WinFormsTheory]
    [InlineData(45, 52, 1)]
    [InlineData(46, 2, 16)]
    public void FlowLayoutPanel_Layout_ChildMargins_DecideWhetherChildFitsOnRow(int secondChildWidth, int expectedX, int expectedY)
    {
        // Scenario: the horizontal margins count towards the row width. Two children that need
        // exactly the panel width including their margins share a row; one more pixel wraps the
        // second child to the next row, below the first row's height including margins.
        Padding margin = new(left: 2, top: 1, right: 3, bottom: 4);
        using FlowLayoutPanel panel = CreatePanel(FlowDirection.LeftToRight, wrapContents: true);
        Control first = AddChild(panel, width: 45, height: 10, margin);
        Control second = AddChild(panel, secondChildWidth, height: 10, margin);

        panel.PerformLayout();

        Assert.Equal(new Rectangle(2, 1, 45, 10), first.Bounds);
        Assert.Equal(new Rectangle(expectedX, expectedY, secondChildWidth, 10), second.Bounds);
    }

    [WinFormsFact]
    public void FlowLayoutPanel_Layout_Padding_OffsetsChildrenAndPreferredSize()
    {
        // Scenario: the panel padding shrinks the display rectangle the children flow in and is
        // added back to the preferred size. Two children exactly fill the padded row width and the
        // third one wraps to a row starting at the padded left edge. A proposed width is reduced by
        // the padding before measuring, so one pixel less than the padded row width forces each
        // child onto its own row.
        using FlowLayoutPanel panel = CreatePanel(FlowDirection.LeftToRight, wrapContents: true);
        panel.Padding = new Padding(left: 5, top: 6, right: 7, bottom: 8);
        Control child1 = AddChild(panel, width: 40, height: 10, s_margin);
        Control child2 = AddChild(panel, width: 40, height: 10, s_margin);
        Control child3 = AddChild(panel, width: 40, height: 10, s_margin);

        panel.PerformLayout();

        Assert.Equal(new Rectangle(5, 6, 88, 66), panel.DisplayRectangle);
        Assert.Equal(new Rectangle(6, 8, 40, 10), child1.Bounds);
        Assert.Equal(new Rectangle(50, 8, 40, 10), child2.Bounds);
        Assert.Equal(new Rectangle(6, 24, 40, 10), child3.Bounds);
        Assert.Equal(new Size(144, 30), panel.GetPreferredSize(Size.Empty));
        Assert.Equal(new Size(56, 62), panel.GetPreferredSize(new Size(99, 0)));
    }

    [WinFormsFact]
    public void FlowLayoutPanel_SetFlowBreak_LeftToRight_StartsNewRowAfterChild()
    {
        // Scenario: a flow break on a child in the middle of a row ends that row after the child,
        // even though more children would fit. The next row starts below the tallest child of the
        // previous row. Clearing the break lays the children out in a single row again.
        using FlowLayoutPanel panel = CreatePanel(FlowDirection.LeftToRight, wrapContents: true);
        panel.Size = new Size(200, PanelHeight);
        Control a = AddChild(panel, width: 20, height: 10, s_margin);
        Control b = AddChild(panel, width: 40, height: 30, s_margin);
        Control c = AddChild(panel, width: 20, height: 10, s_margin);
        Control d = AddChild(panel, width: 20, height: 10, s_margin);

        panel.SetFlowBreak(b, true);
        panel.PerformLayout();

        Assert.Equal(new Rectangle(1, 2, 20, 10), a.Bounds);
        Assert.Equal(new Rectangle(25, 2, 40, 30), b.Bounds);
        Assert.Equal(new Rectangle(1, 38, 20, 10), c.Bounds);
        Assert.Equal(new Rectangle(25, 38, 20, 10), d.Bounds);

        panel.SetFlowBreak(b, false);

        Assert.Equal(new Rectangle(1, 2, 20, 10), a.Bounds);
        Assert.Equal(new Rectangle(25, 2, 40, 30), b.Bounds);
        Assert.Equal(new Rectangle(69, 2, 20, 10), c.Bounds);
        Assert.Equal(new Rectangle(93, 2, 20, 10), d.Bounds);
    }

    [WinFormsFact]
    public void FlowLayoutPanel_SetFlowBreak_TopDown_StartsNewColumnAfterChild()
    {
        // Scenario: in a vertical flow a flow break ends the current column after the child. The
        // next column starts to the right of the widest child of the previous column. Clearing the
        // break lays the children out in a single column again.
        using FlowLayoutPanel panel = CreatePanel(FlowDirection.TopDown, wrapContents: true);
        panel.Size = new Size(PanelWidth, 200);
        Control a = AddChild(panel, width: 20, height: 10, s_margin);
        Control b = AddChild(panel, width: 40, height: 30, s_margin);
        Control c = AddChild(panel, width: 20, height: 10, s_margin);
        Control d = AddChild(panel, width: 20, height: 10, s_margin);

        panel.SetFlowBreak(b, true);
        panel.PerformLayout();

        Assert.Equal(new Rectangle(1, 2, 20, 10), a.Bounds);
        Assert.Equal(new Rectangle(1, 18, 40, 30), b.Bounds);
        Assert.Equal(new Rectangle(45, 2, 20, 10), c.Bounds);
        Assert.Equal(new Rectangle(45, 18, 20, 10), d.Bounds);

        panel.SetFlowBreak(b, false);

        Assert.Equal(new Rectangle(1, 2, 20, 10), a.Bounds);
        Assert.Equal(new Rectangle(1, 18, 40, 30), b.Bounds);
        Assert.Equal(new Rectangle(1, 54, 20, 10), c.Bounds);
        Assert.Equal(new Rectangle(1, 70, 20, 10), d.Bounds);
    }

    [WinFormsFact]
    public void FlowLayoutPanel_SetFlowBreak_FirstChildInRow_PlacesChildAloneOnRow()
    {
        // Scenario: a flow break on the first child of a row leaves that child alone on its row and
        // moves the following children to the next row.
        using FlowLayoutPanel panel = CreatePanel(FlowDirection.LeftToRight, wrapContents: true);
        Control a = AddChild(panel, width: 20, height: 10, Padding.Empty);
        Control b = AddChild(panel, width: 20, height: 10, Padding.Empty);
        Control c = AddChild(panel, width: 20, height: 10, Padding.Empty);

        panel.SetFlowBreak(a, true);
        panel.PerformLayout();

        Assert.Equal(new Rectangle(0, 0, 20, 10), a.Bounds);
        Assert.Equal(new Rectangle(0, 10, 20, 10), b.Bounds);
        Assert.Equal(new Rectangle(20, 10, 20, 10), c.Bounds);
    }

    [WinFormsFact]
    public void FlowLayoutPanel_SetFlowBreak_LastChild_DoesNotAddEmptyRow()
    {
        // Scenario: a flow break on the last child has nothing to move to a new row, so neither the
        // arrangement nor the preferred size gains an extra row.
        using FlowLayoutPanel panel = CreatePanel(FlowDirection.LeftToRight, wrapContents: true);
        Control a = AddChild(panel, width: 20, height: 10, Padding.Empty);
        Control b = AddChild(panel, width: 20, height: 10, Padding.Empty);

        panel.SetFlowBreak(b, true);
        panel.PerformLayout();

        Assert.Equal(new Rectangle(0, 0, 20, 10), a.Bounds);
        Assert.Equal(new Rectangle(20, 0, 20, 10), b.Bounds);
        Assert.Equal(new Size(40, 10), panel.GetPreferredSize(Size.Empty));
    }

    [WinFormsFact]
    public void FlowLayoutPanel_SetFlowBreak_WrapContentsFalse_KeepsSingleRow()
    {
        // Scenario: when WrapContents is false flow breaks are ignored and all children stay on one
        // row, both when arranged and when measured.
        using FlowLayoutPanel panel = CreatePanel(FlowDirection.LeftToRight, wrapContents: false);
        Control a = AddChild(panel, width: 20, height: 10, Padding.Empty);
        Control b = AddChild(panel, width: 20, height: 10, Padding.Empty);
        Control c = AddChild(panel, width: 20, height: 10, Padding.Empty);

        panel.SetFlowBreak(a, true);
        panel.SetFlowBreak(b, true);
        panel.PerformLayout();

        Assert.Equal(new Rectangle(0, 0, 20, 10), a.Bounds);
        Assert.Equal(new Rectangle(20, 0, 20, 10), b.Bounds);
        Assert.Equal(new Rectangle(40, 0, 20, 10), c.Bounds);
        Assert.Equal(new Size(60, 10), panel.GetPreferredSize(Size.Empty));
    }

    [WinFormsFact]
    public void FlowLayoutPanel_Layout_InvisibleChild_IsSkipped()
    {
        // Scenario: an invisible child takes no space, keeps its bounds and its flow break has no
        // effect, so its neighbors are placed next to each other. Once it becomes visible it is
        // arranged in order, its flow break moves the following child to a new row, and the
        // preferred size grows to include it.
        using FlowLayoutPanel panel = CreatePanel(FlowDirection.LeftToRight, wrapContents: true);
        Control a = AddChild(panel, width: 20, height: 10, Padding.Empty);
        Control hidden = new()
        {
            Size = new Size(50, 50),
            Margin = Padding.Empty,
            Visible = false
        };
        panel.Controls.Add(hidden);
        Control c = AddChild(panel, width: 20, height: 10, Padding.Empty);
        panel.SetFlowBreak(hidden, true);

        panel.PerformLayout();

        Assert.Equal(new Rectangle(0, 0, 20, 10), a.Bounds);
        Assert.Equal(new Rectangle(0, 0, 50, 50), hidden.Bounds);
        Assert.Equal(new Rectangle(20, 0, 20, 10), c.Bounds);
        Assert.Equal(new Size(40, 10), panel.GetPreferredSize(Size.Empty));

        hidden.Visible = true;
        panel.PerformLayout();

        Assert.Equal(new Rectangle(0, 0, 20, 10), a.Bounds);
        Assert.Equal(new Rectangle(20, 0, 50, 50), hidden.Bounds);
        Assert.Equal(new Rectangle(0, 50, 20, 10), c.Bounds);
        Assert.Equal(new Size(70, 60), panel.GetPreferredSize(Size.Empty));
    }

    [WinFormsTheory]
    [EnumData<FlowDirection>]
    public void FlowLayoutPanel_Layout_RightToLeftYes_MirrorsArrangementHorizontally(FlowDirection flowDirection)
    {
        // Scenario: a right-to-left panel arranges its children like the left-to-right panel and
        // then mirrors every child horizontally inside the display rectangle, for every flow
        // direction, without changing vertical positions or sizes.
        using FlowLayoutPanel leftToRightPanel = CreatePanel(flowDirection, wrapContents: true);
        Control[] leftToRightChildren = AddSquareChildren(leftToRightPanel);
        leftToRightPanel.PerformLayout();

        using FlowLayoutPanel rightToLeftPanel = CreatePanel(flowDirection, wrapContents: true);
        rightToLeftPanel.RightToLeft = RightToLeft.Yes;
        Control[] rightToLeftChildren = AddSquareChildren(rightToLeftPanel);
        rightToLeftPanel.PerformLayout();

        for (int i = 0; i < leftToRightChildren.Length; i++)
        {
            Rectangle expected = leftToRightChildren[i].Bounds;
            expected.X = PanelWidth - expected.Right;
            Assert.Equal(expected, rightToLeftChildren[i].Bounds);
        }
    }

    [WinFormsFact]
    public void FlowLayoutPanel_Layout_AutoSizeChild_UsesPreferredSize()
    {
        // Scenario: an auto-sized child is sized to its preferred size rather than its own Size. The
        // first child of a row is offered the row width minus its margins. A later child is first
        // offered an unbounded width, so it keeps its preferred width and wraps to the next row
        // when that no longer fits, where it is offered the row width as the row's first child.
        using FlowLayoutPanel panel = CreatePanel(FlowDirection.LeftToRight, wrapContents: true);
        using PreferredSizeControl first = new(new Size(60, 20))
        {
            AutoSize = true,
            Size = new Size(5, 5),
            Margin = s_margin
        };
        using PreferredSizeControl second = new(new Size(40, 10))
        {
            AutoSize = true,
            Size = new Size(5, 5),
            Margin = s_margin
        };
        panel.Controls.Add(first);
        panel.Controls.Add(second);
        first.ProposedSizes.Clear();
        second.ProposedSizes.Clear();

        panel.PerformLayout();

        Assert.Equal(new Rectangle(1, 2, 60, 20), first.Bounds);
        Assert.Equal(new Rectangle(1, 28, 40, 10), second.Bounds);
        int rowWidthWithoutMargins = panel.DisplayRectangle.Width - s_margin.Horizontal;
        Assert.Contains(first.ProposedSizes, size => size.Width == rowWidthWithoutMargins);
        Assert.Equal(int.MaxValue, second.ProposedSizes[0].Width);
        Assert.Contains(second.ProposedSizes, size => size.Width == rowWidthWithoutMargins);
        Assert.Equal(new Size(108, 26), panel.GetPreferredSize(Size.Empty));
    }

    [WinFormsFact]
    public void FlowLayoutPanel_Layout_AutoSizeNestedPanel_WrapsToAvailableWidth()
    {
        // Scenario: an auto-sized flow panel nested in another flow panel is measured against the
        // outer row width, so its own children wrap to fit. It is then assigned exactly that
        // measured size and reflows its children into the wrapped rows by itself. Narrowing the
        // outer panel remeasures the nested panel and reflows its children again, all without
        // creating window handles.
        using FlowLayoutPanel outer = CreatePanel(FlowDirection.LeftToRight, wrapContents: true);
        outer.Size = new Size(PanelWidth, 200);
        using FlowLayoutPanel inner = new()
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = s_margin
        };
        Control[] innerChildren =
        [
            AddChild(inner, width: 30, height: 10, Padding.Empty),
            AddChild(inner, width: 30, height: 10, Padding.Empty),
            AddChild(inner, width: 30, height: 10, Padding.Empty),
            AddChild(inner, width: 30, height: 10, Padding.Empty)
        ];
        outer.Controls.Add(inner);

        outer.PerformLayout();

        Assert.Equal(new Rectangle(1, 2, 90, 20), inner.Bounds);
        Assert.Equal(new Rectangle(0, 0, 30, 10), innerChildren[0].Bounds);
        Assert.Equal(new Rectangle(30, 0, 30, 10), innerChildren[1].Bounds);
        Assert.Equal(new Rectangle(60, 0, 30, 10), innerChildren[2].Bounds);
        Assert.Equal(new Rectangle(0, 10, 30, 10), innerChildren[3].Bounds);

        outer.Width = 70;

        Assert.Equal(new Rectangle(1, 2, 60, 20), inner.Bounds);
        Assert.Equal(new Rectangle(0, 0, 30, 10), innerChildren[0].Bounds);
        Assert.Equal(new Rectangle(30, 0, 30, 10), innerChildren[1].Bounds);
        Assert.Equal(new Rectangle(0, 10, 30, 10), innerChildren[2].Bounds);
        Assert.Equal(new Rectangle(30, 10, 30, 10), innerChildren[3].Bounds);
        Assert.False(outer.IsHandleCreated);
        Assert.False(inner.IsHandleCreated);
        Assert.All(innerChildren, child => Assert.False(child.IsHandleCreated));
    }

    private static FlowLayoutPanel CreatePanel(FlowDirection flowDirection, bool wrapContents) => new()
    {
        Size = new Size(PanelWidth, PanelHeight),
        FlowDirection = flowDirection,
        WrapContents = wrapContents
    };

    private static Control AddChild(FlowLayoutPanel panel, int width, int height, Padding margin)
    {
        Control child = new()
        {
            Size = new Size(width, height),
            Margin = margin
        };
        panel.Controls.Add(child);

        return child;
    }

    private static Control[] AddSquareChildren(FlowLayoutPanel panel) =>
    [
        AddChild(panel, width: 30, height: 30, s_margin),
        AddChild(panel, width: 30, height: 30, s_margin),
        AddChild(panel, width: 30, height: 30, s_margin)
    ];

    /// <summary>
    ///  A control that reports a fixed preferred size and records the sizes it was offered.
    /// </summary>
    private sealed class PreferredSizeControl : Control
    {
        private readonly Size _preferredSize;

        public PreferredSizeControl(Size preferredSize)
        {
            _preferredSize = preferredSize;
        }

        public List<Size> ProposedSizes { get; } = [];

        public override Size GetPreferredSize(Size proposedSize)
        {
            ProposedSizes.Add(proposedSize);

            return _preferredSize;
        }
    }
}
