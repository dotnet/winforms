// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests table cell assignment, span occupancy, and overflow.
/// </summary>
public class TableLayoutPanelPlacementTests
{
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void CellPosition_ClearingOneCoordinateReturnsControlToFlow(bool clearRow)
    {
        // Move a child between fixed cells, then clear one coordinate to put it back in flow order.
        using Control first = new();
        using Control moved = new();
        using TableLayoutPanel panel = new() { ColumnCount = 3, RowCount = 3 };
        panel.Controls.Add(first);
        panel.Controls.Add(moved);
        TableLayoutPanelCellPosition automatic = new(column: -1, row: -1);
        Assert.Equal(automatic, panel.GetCellPosition(moved));
        AssertAssignedCell(panel, moved, column: 1, row: 0);

        panel.SetCellPosition(moved, new TableLayoutPanelCellPosition(column: 0, row: 0));
        Assert.Equal(new TableLayoutPanelCellPosition(column: 0, row: 0), panel.GetCellPosition(moved));
        AssertAssignedCell(panel, moved, column: 0, row: 0);
        AssertAssignedCell(panel, first, column: 1, row: 0);

        panel.SetRow(moved, 2);
        AssertAssignedCell(panel, moved, column: 0, row: 2);
        AssertAssignedCell(panel, first, column: 0, row: 0);

        panel.SetColumn(moved, 2);
        AssertAssignedCell(panel, moved, column: 2, row: 2);
        Assert.Null(panel.GetControlFromPosition(column: 0, row: 2));

        if (clearRow)
        {
            panel.SetRow(moved, -1);
            Assert.Equal(new TableLayoutPanelCellPosition(column: 2, row: -1), panel.GetCellPosition(moved));
        }
        else
        {
            panel.SetColumn(moved, -1);
            Assert.Equal(new TableLayoutPanelCellPosition(column: -1, row: 2), panel.GetCellPosition(moved));
        }

        AssertAssignedCell(panel, moved, column: 1, row: 0);
        Assert.Null(panel.GetControlFromPosition(column: 2, row: 2));
    }

    [WinFormsFact]
    public void GetPositionFromControl_HiddenChildHasRequestedButNotAssignedPosition()
    {
        // A child hidden before it joins the panel does not reserve its requested cell.
        using Control hidden = new() { Visible = false };
        using Control visible = new();
        using TableLayoutPanel panel = new() { ColumnCount = 2, RowCount = 2 };
        TableLayoutPanelCellPosition requested = new(column: 0, row: 0);
        panel.SetCellPosition(hidden, requested);
        panel.Controls.Add(hidden);
        panel.Controls.Add(visible);

        Assert.Equal(requested, panel.GetCellPosition(hidden));
        Assert.Equal(new TableLayoutPanelCellPosition(column: -1, row: -1), panel.GetPositionFromControl(hidden));
        AssertAssignedCell(panel, visible, column: 0, row: 0);
        Assert.False(hidden.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(true, "row")]
    [InlineData(false, "column")]
    public void SetCellPosition_MutatedInvalidCoordinateIsOnlyRejectedByGetCellPosition(bool invalidRow, string parameterName)
    {
        // Mutating a position bypasses its constructor; assignment flows, but reading the requested pair validates it.
        using Control child = new();
        using TableLayoutPanel panel = new() { ColumnCount = 2, RowCount = 2 };
        panel.SetCellPosition(child, new TableLayoutPanelCellPosition(column: 1, row: 1));
        panel.Controls.Add(child);
        AssertAssignedCell(panel, child, column: 1, row: 1);
        TableLayoutPanelCellPosition position = invalidRow
            ? new TableLayoutPanelCellPosition { Column = 1, Row = -2 }
            : new TableLayoutPanelCellPosition { Column = -2, Row = 1 };

        panel.SetCellPosition(child, position);

        Assert.Equal(position.Column, panel.GetColumn(child));
        Assert.Equal(position.Row, panel.GetRow(child));
        Assert.Throws<ArgumentOutOfRangeException>(parameterName, () => panel.GetCellPosition(child));
        AssertAssignedCell(panel, child, column: 0, row: 0);
        Assert.Null(panel.GetControlFromPosition(column: 1, row: 1));
    }

    [WinFormsFact]
    public void SetColumnSpan_ExpandingAndShrinkingReassignsFollowingControl()
    {
        // Widening a span moves its neighbor right; shrinking it lets the neighbor reclaim the cell.
        using Control spanning = new();
        using Control following = new();
        using TableLayoutPanel panel = new() { ColumnCount = 3, RowCount = 2 };
        panel.SetCellPosition(spanning, new TableLayoutPanelCellPosition(column: 0, row: 0));
        panel.Controls.Add(spanning);
        panel.Controls.Add(following);
        AssertAssignedCell(panel, following, column: 1, row: 0);

        panel.SetColumnSpan(spanning, 2);
        Assert.Same(spanning, panel.GetControlFromPosition(column: 1, row: 0));
        AssertAssignedCell(panel, following, column: 2, row: 0);

        panel.SetColumnSpan(spanning, 1);
        AssertAssignedCell(panel, following, column: 1, row: 0);
        Assert.Null(panel.GetControlFromPosition(column: 2, row: 0));
    }

    [WinFormsFact]
    public void SetRowSpan_ExpandingAndShrinkingReassignsFollowingControl()
    {
        // Extending a span into the next row moves the child there, and shortening it frees that cell again.
        using Control spanning = new();
        using Control first = new();
        using Control following = new();
        using TableLayoutPanel panel = new() { ColumnCount = 2, RowCount = 2 };
        panel.SetCellPosition(spanning, new TableLayoutPanelCellPosition(column: 0, row: 0));
        panel.Controls.Add(spanning);
        panel.Controls.Add(first);
        panel.Controls.Add(following);
        AssertAssignedCell(panel, first, column: 1, row: 0);
        AssertAssignedCell(panel, following, column: 0, row: 1);

        panel.SetRowSpan(spanning, 2);
        Assert.Same(spanning, panel.GetControlFromPosition(column: 0, row: 1));
        AssertAssignedCell(panel, following, column: 1, row: 1);

        panel.SetRowSpan(spanning, 1);
        AssertAssignedCell(panel, following, column: 0, row: 1);
        Assert.Null(panel.GetControlFromPosition(column: 1, row: 1));
    }

    [WinFormsFact]
    public void FixedSize_ExplicitPositionInsideSpan_UsesAvailableCell()
    {
        // An explicit request inside a span is moved to a free cell even when the table cannot grow.
        using Control spanning = new();
        using Control overlapping = new();
        using TableLayoutPanel panel = new()
        {
            ColumnCount = 3,
            RowCount = 2,
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize
        };
        panel.SetCellPosition(spanning, new TableLayoutPanelCellPosition(column: 0, row: 0));
        panel.SetColumnSpan(spanning, 2);
        panel.SetRowSpan(spanning, 2);
        TableLayoutPanelCellPosition requested = new(column: 1, row: 1);
        panel.SetCellPosition(overlapping, requested);
        panel.Controls.Add(spanning);
        panel.Controls.Add(overlapping);

        AssertAssignedCell(panel, spanning, column: 0, row: 0);
        Assert.Same(spanning, panel.GetControlFromPosition(column: 1, row: 0));
        Assert.Same(spanning, panel.GetControlFromPosition(column: 0, row: 1));
        Assert.Same(spanning, panel.GetControlFromPosition(column: 1, row: 1));
        Assert.Equal(requested, panel.GetCellPosition(overlapping));
        AssertAssignedCell(panel, overlapping, column: 2, row: 1);
        Assert.Null(panel.GetControlFromPosition(column: 2, row: 0));
    }

    [WinFormsFact]
    public void FixedSize_TwoControlsRequestSameCell_PreservesLegacyPrecedence()
    {
        // The second of two children requesting the same cell keeps it; the first moves to the next cell.
        using Control first = new();
        using Control second = new();
        using TableLayoutPanel panel = new()
        {
            ColumnCount = 2,
            RowCount = 1,
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize
        };
        TableLayoutPanelCellPosition requested = new(column: 0, row: 0);
        panel.SetCellPosition(first, requested);
        panel.SetCellPosition(second, requested);
        panel.Controls.Add(first);
        panel.Controls.Add(second);

        Assert.Equal(requested, panel.GetCellPosition(first));
        Assert.Equal(requested, panel.GetCellPosition(second));
        AssertAssignedCell(panel, second, column: 0, row: 0);
        AssertAssignedCell(panel, first, column: 1, row: 0);
    }

    [WinFormsFact]
    public void GrowStyle_SwitchingGrowthAxisReassignsOverflowAroundSpan()
    {
        // A full table with a spanning child adds a row or a column according to the current growth mode.
        using Control spanning = new();
        using Control first = new();
        using Control second = new();
        using Control overflow = new();
        using TableLayoutPanel panel = new() { ColumnCount = 2, RowCount = 2 };
        panel.SetCellPosition(spanning, new TableLayoutPanelCellPosition(column: 0, row: 0));
        panel.SetColumnSpan(spanning, 2);
        panel.Controls.Add(spanning);
        panel.Controls.Add(first);
        panel.Controls.Add(second);
        panel.Controls.Add(overflow);

        Assert.Same(spanning, panel.GetControlFromPosition(column: 1, row: 0));
        AssertAssignedCell(panel, first, column: 0, row: 1);
        AssertAssignedCell(panel, second, column: 1, row: 1);
        AssertAssignedCell(panel, overflow, column: 0, row: 2);
        Assert.Equal(3, panel.GetRowHeights().Length);
        Assert.Equal(2, panel.GetColumnWidths().Length);

        panel.GrowStyle = TableLayoutPanelGrowStyle.AddColumns;

        Assert.Same(spanning, panel.GetControlFromPosition(column: 1, row: 0));
        AssertAssignedCell(panel, first, column: 2, row: 0);
        AssertAssignedCell(panel, second, column: 0, row: 1);
        AssertAssignedCell(panel, overflow, column: 1, row: 1);
        Assert.Null(panel.GetControlFromPosition(column: 0, row: 2));
        Assert.Equal(2, panel.GetRowHeights().Length);
        Assert.Equal(3, panel.GetColumnWidths().Length);
        Assert.Equal(2, panel.RowCount);
        Assert.Equal(2, panel.ColumnCount);
    }

    [WinFormsFact]
    public void AddColumns_SpansRequireMoreColumnsThanTheirTotalAreaSuggests()
    {
        // The tall control splits both rows, so the wide control needs two adjacent columns on its right.
        using Control tall = new();
        using Control wide = new();
        using TableLayoutPanel panel = new()
        {
            ColumnCount = 2,
            RowCount = 2,
            GrowStyle = TableLayoutPanelGrowStyle.AddColumns
        };
        panel.SetCellPosition(tall, new TableLayoutPanelCellPosition(column: 1, row: 0));
        panel.SetRowSpan(tall, 2);
        panel.SetColumnSpan(wide, 2);
        panel.Controls.Add(tall);
        panel.Controls.Add(wide);

        AssertAssignedCell(panel, tall, column: 1, row: 0);
        Assert.Same(tall, panel.GetControlFromPosition(column: 1, row: 1));
        AssertAssignedCell(panel, wide, column: 2, row: 0);
        Assert.Same(wide, panel.GetControlFromPosition(column: 3, row: 0));
        Assert.Null(panel.GetControlFromPosition(column: 0, row: 0));
        Assert.Equal(4, panel.GetColumnWidths().Length);
        Assert.Equal(2, panel.GetRowHeights().Length);
    }

    [WinFormsTheory]
    [InlineData(TableLayoutPanelGrowStyle.AddRows, 0, 1)]
    [InlineData(TableLayoutPanelGrowStyle.AddColumns, 1, 0)]
    public void GrowStyle_UnspecifiedConstrainedAxisStacksControlsVertically(
        TableLayoutPanelGrowStyle growStyle,
        int columnCount,
        int rowCount)
    {
        // With no count on the constrained axis, automatic controls fall back to a single vertical stack.
        using Control first = new();
        using Control second = new();
        using TableLayoutPanel panel = new() { ColumnCount = columnCount, RowCount = rowCount, GrowStyle = growStyle };
        panel.Controls.Add(first);
        panel.Controls.Add(second);

        AssertAssignedCell(panel, first, column: 0, row: 0);
        AssertAssignedCell(panel, second, column: 0, row: 1);
        Assert.Single(panel.GetColumnWidths());
        Assert.Equal(2, panel.GetRowHeights().Length);
    }

    [WinFormsFact]
    public void FixedSize_SpanFillsGrid_LayoutRejectsAnotherControl()
    {
        // A span can fill the whole grid on its own; an extra child then fails the available-area check.
        using Control spanning = new();
        using Control overflow = new();
        using TableLayoutPanel panel = new()
        {
            ColumnCount = 2,
            RowCount = 2,
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize
        };
        panel.SetCellPosition(spanning, new TableLayoutPanelCellPosition(column: 0, row: 0));
        panel.SetColumnSpan(spanning, 2);
        panel.SetRowSpan(spanning, 2);
        panel.Controls.Add(spanning);
        Assert.Same(spanning, panel.GetControlFromPosition(column: 1, row: 1));

        panel.SuspendLayout();
        panel.Controls.Add(overflow);
        panel.ResumeLayout(performLayout: false);

        Assert.Equal(SR.TableLayoutPanelFullDesc, Assert.Throws<ArgumentException>(panel.PerformLayout).Message);
        Assert.False(panel.IsHandleCreated);
        Assert.False(overflow.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(0, 0, 3, 1)]
    [InlineData(0, 0, 1, 3)]
    [InlineData(1, 0, 2, 1)]
    [InlineData(0, 1, 1, 2)]
    [InlineData(2, 0, 1, 1)]
    [InlineData(0, 2, 1, 1)]
    public void FixedSize_ExplicitExtentOutsideGrid_LayoutRejectsPlacement(int column, int row, int columnSpan, int rowSpan)
    {
        // The total area fits, but an explicit anchor or its span reaches past a fixed grid edge.
        using Control child = new();
        using TableLayoutPanel panel = new()
        {
            ColumnCount = 2,
            RowCount = 2,
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize
        };
        panel.SetCellPosition(child, new TableLayoutPanelCellPosition(column, row));
        panel.SetColumnSpan(child, columnSpan);
        panel.SetRowSpan(child, rowSpan);
        panel.SuspendLayout();
        panel.Controls.Add(child);
        panel.ResumeLayout(performLayout: false);

        Assert.Equal(SR.TableLayoutPanelSpanDesc, Assert.Throws<ArgumentException>(panel.PerformLayout).Message);
        Assert.False(panel.IsHandleCreated);
        Assert.False(child.IsHandleCreated);
    }

    private static void AssertAssignedCell(TableLayoutPanel panel, Control child, int column, int row)
    {
        Assert.Equal(new TableLayoutPanelCellPosition(column, row), panel.GetPositionFromControl(child));
        Assert.Same(child, panel.GetControlFromPosition(column, row));
        Assert.False(panel.IsHandleCreated);
        Assert.False(child.IsHandleCreated);
    }
}
