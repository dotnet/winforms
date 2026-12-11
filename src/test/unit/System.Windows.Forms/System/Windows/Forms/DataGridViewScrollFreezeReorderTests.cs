// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

public class DataGridViewScrollFreezeReorderTests
{
    private const int ColumnWidth = 50;
    private const int RowHeight = 20;

    // Creates a grid without borders, cell borders, headers, scroll bars or a new row, so the data
    // area equals the client size and scrolling depends only on explicit band sizes.
    private static DataGridView CreateGrid(int columnCount, int rowCount, int width = 120, int height = 50)
    {
        DataGridView control = new()
        {
            Size = new Size(width, height),
            BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.None,
            ScrollBars = ScrollBars.None,
            ColumnHeadersVisible = false,
            RowHeadersVisible = false,
            AllowUserToAddRows = false
        };

        control.RowTemplate.Height = RowHeight;
        for (int i = 0; i < columnCount; i++)
        {
            control.Columns.Add(new DataGridViewTextBoxColumn { Name = $"Column{i}", Width = ColumnWidth });
        }

        if (rowCount > 0)
        {
            control.Rows.Add(rowCount);
        }

        return control;
    }

    private static int[] GetDisplayIndexes(DataGridView control)
        => [.. control.Columns.Cast<DataGridViewColumn>().Select(c => c.DisplayIndex)];

    private static List<int> GetColumnsInDisplayOrder(
        DataGridView control,
        DataGridViewElementStates includeFilter,
        DataGridViewElementStates excludeFilter = DataGridViewElementStates.None)
    {
        List<int> result = [];
        DataGridViewColumn? column = control.Columns.GetFirstColumn(includeFilter, excludeFilter);
        while (column is not null)
        {
            // Guard against a navigation regression that revisits a column and would never terminate.
            result.Should().NotContain(column.Index);
            result.Add(column.Index);
            column = control.Columns.GetNextColumn(column, includeFilter, excludeFilter);
        }

        return result;
    }

    // Scenario: a column that is not yet in a grid accepts -1 (unassigned) and any
    // non-negative display index below int.MaxValue.
    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(int.MaxValue - 1)]
    public void DataGridViewColumn_DisplayIndex_SetWithoutDataGridView_GetReturnsExpected(int value)
    {
        using DataGridViewTextBoxColumn column = new();

        column.DisplayIndex = value;

        column.DisplayIndex.Should().Be(value);
    }

    // Scenario: a column that is not yet in a grid rejects display indexes below -1 and
    // int.MaxValue, keeping its unassigned value.
    [WinFormsTheory]
    [InlineData(-2)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void DataGridViewColumn_DisplayIndex_SetWithoutDataGridViewInvalid_ThrowsArgumentOutOfRangeException(int value)
    {
        using DataGridViewTextBoxColumn column = new();

        Action action = () => column.DisplayIndex = value;

        action.Should().Throw<ArgumentOutOfRangeException>();
        column.DisplayIndex.Should().Be(-1);
    }

    // Scenario: inside a grid the display index must address an existing display slot;
    // rejected values leave the display order untouched and raise no notification.
    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(3)]
    [InlineData(int.MaxValue)]
    public void DataGridViewColumn_DisplayIndex_SetWithDataGridViewOutOfRange_ThrowsArgumentOutOfRangeException(int value)
    {
        using DataGridView control = CreateGrid(columnCount: 3, rowCount: 0);
        int callCount = 0;
        control.ColumnDisplayIndexChanged += (sender, e) => callCount++;

        Action action = () => control.Columns[1].DisplayIndex = value;

        action.Should().Throw<ArgumentOutOfRangeException>();
        GetDisplayIndexes(control).Should().Equal(0, 1, 2);
        callCount.Should().Be(0);
    }

    // Scenario: moving a column forward or backward shifts the columns between the old and
    // new slots, raises ColumnDisplayIndexChanged for the moved column first and then for each
    // shifted column, keeps Index stable and reorders display-order navigation.
    [WinFormsTheory]
    [InlineData(0, 2, new int[] { 2, 0, 1, 3 }, new int[] { 0, 1, 2 }, new int[] { 1, 2, 0, 3 })]
    [InlineData(3, 1, new int[] { 0, 2, 3, 1 }, new int[] { 3, 1, 2 }, new int[] { 0, 3, 1, 2 })]
    [InlineData(1, 3, new int[] { 0, 3, 1, 2 }, new int[] { 1, 2, 3 }, new int[] { 0, 2, 3, 1 })]
    public void DataGridViewColumn_DisplayIndex_SetWithDataGridView_ShiftsColumnsAndRaisesEvents(
        int columnIndex,
        int newDisplayIndex,
        int[] expectedDisplayIndexes,
        int[] expectedEventColumns,
        int[] expectedDisplayOrder)
    {
        using DataGridView control = CreateGrid(columnCount: 4, rowCount: 1);
        DataGridViewColumn[] columns = [.. control.Columns.Cast<DataGridViewColumn>()];
        List<int> eventColumns = [];
        control.ColumnDisplayIndexChanged += (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            eventColumns.Add(e.Column.Index);
        };

        control.Columns[columnIndex].DisplayIndex = newDisplayIndex;

        GetDisplayIndexes(control).Should().Equal(expectedDisplayIndexes);
        eventColumns.Should().Equal(expectedEventColumns);
        control.Columns.Cast<DataGridViewColumn>().Should().Equal(columns);
        control.Columns.Cast<DataGridViewColumn>().Select(c => c.Index).Should().Equal(0, 1, 2, 3);
        GetColumnsInDisplayOrder(control, DataGridViewElementStates.None).Should().Equal(expectedDisplayOrder);
        control.Columns.GetLastColumn(DataGridViewElementStates.None, DataGridViewElementStates.None)!.Index
            .Should().Be(expectedDisplayOrder[^1]);

        // Setting the same display index again is a no-op.
        eventColumns.Clear();
        control.Columns[columnIndex].DisplayIndex = newDisplayIndex;
        eventColumns.Should().BeEmpty();
        GetDisplayIndexes(control).Should().Equal(expectedDisplayIndexes);
    }

    // Scenario: after a reorder, the moved column is notified first and the shifted columns are
    // then notified in collection order, even when their display order differs.
    [WinFormsFact]
    public void DataGridViewColumn_DisplayIndex_SetAfterReorder_NotifiesShiftedColumnsInCollectionOrder()
    {
        using DataGridView control = CreateGrid(columnCount: 4, rowCount: 0);
        control.Columns[2].DisplayIndex = 1;
        GetColumnsInDisplayOrder(control, DataGridViewElementStates.None).Should().Equal(0, 2, 1, 3);
        List<int> eventColumns = [];
        control.ColumnDisplayIndexChanged += (sender, e) => eventColumns.Add(e.Column.Index);

        control.Columns[0].DisplayIndex = 3;

        GetDisplayIndexes(control).Should().Equal(3, 1, 0, 2);
        GetColumnsInDisplayOrder(control, DataGridViewElementStates.None).Should().Equal(2, 1, 3, 0);
        eventColumns.Should().Equal(0, 1, 2, 3);
    }

    // Scenario: display indexes cannot be changed while the grid is still raising the
    // notifications for a previous reorder.
    [WinFormsFact]
    public void DataGridViewColumn_DisplayIndex_SetInsideColumnDisplayIndexChanged_ThrowsInvalidOperationException()
    {
        using DataGridView control = CreateGrid(columnCount: 3, rowCount: 0);
        Exception? nestedException = null;
        int callCount = 0;
        control.ColumnDisplayIndexChanged += (sender, e) =>
        {
            callCount++;
            if (callCount == 1)
            {
                nestedException = Record.Exception(() => control.Columns[2].DisplayIndex = 0);
            }
        };

        control.Columns[0].DisplayIndex = 1;

        nestedException.Should().BeOfType<InvalidOperationException>();
        GetDisplayIndexes(control).Should().Equal(1, 0, 2);
        callCount.Should().Be(2);
    }

    // Scenario: a visible non-frozen column cannot be moved in front of a frozen column and a
    // visible frozen column cannot be moved behind a non-frozen column; failed moves leave
    // the order unchanged and raise nothing.
    [WinFormsTheory]
    [InlineData(2, 0)]
    [InlineData(2, 1)]
    [InlineData(0, 2)]
    [InlineData(1, 3)]
    public void DataGridViewColumn_DisplayIndex_SetAcrossFrozenBoundary_ThrowsInvalidOperationException(int columnIndex, int newDisplayIndex)
    {
        using DataGridView control = CreateGrid(columnCount: 4, rowCount: 0);
        control.Columns[1].Frozen = true;
        int callCount = 0;
        control.ColumnDisplayIndexChanged += (sender, e) => callCount++;

        Action action = () => control.Columns[columnIndex].DisplayIndex = newDisplayIndex;

        action.Should().Throw<InvalidOperationException>();
        GetDisplayIndexes(control).Should().Equal(0, 1, 2, 3);
        callCount.Should().Be(0);
    }

    // Scenario: moves that stay inside the frozen region or inside the scrolling region succeed
    // and leave each column's frozen state unchanged.
    [WinFormsTheory]
    [InlineData(0, 1, new int[] { 1, 0, 2, 3 })]
    [InlineData(1, 0, new int[] { 1, 0, 2, 3 })]
    [InlineData(2, 3, new int[] { 0, 1, 3, 2 })]
    [InlineData(3, 2, new int[] { 0, 1, 3, 2 })]
    public void DataGridViewColumn_DisplayIndex_SetWithinFrozenRegion_Success(int columnIndex, int newDisplayIndex, int[] expectedDisplayIndexes)
    {
        using DataGridView control = CreateGrid(columnCount: 4, rowCount: 0);
        control.Columns[1].Frozen = true;

        control.Columns[columnIndex].DisplayIndex = newDisplayIndex;

        GetDisplayIndexes(control).Should().Equal(expectedDisplayIndexes);
        control.Columns.Cast<DataGridViewColumn>().Select(c => c.Frozen).Should().Equal(true, true, false, false);
        GetColumnsInDisplayOrder(control, DataGridViewElementStates.Frozen).Should().HaveCount(2);
    }

    // Scenario: an invisible column takes no part in the frozen layout, so it can be moved
    // into the frozen region without an error.
    [WinFormsFact]
    public void DataGridViewColumn_DisplayIndex_SetInvisibleColumnIntoFrozenRegion_Success()
    {
        using DataGridView control = CreateGrid(columnCount: 4, rowCount: 0);
        control.Columns[1].Frozen = true;
        control.Columns[3].Visible = false;

        control.Columns[3].DisplayIndex = 0;

        GetDisplayIndexes(control).Should().Equal(1, 2, 3, 0);
        control.Columns[3].Frozen.Should().BeFalse();
        GetColumnsInDisplayOrder(control, DataGridViewElementStates.Visible).Should().Equal(0, 1, 2);
        GetColumnsInDisplayOrder(control, DataGridViewElementStates.None).Should().Equal(3, 0, 1, 2);
    }

    // Scenario: freezing and unfreezing follow display order rather than collection order.
    // Freezing a column freezes every visible column displayed before it; unfreezing one
    // unfreezes every visible column displayed after it.
    [WinFormsFact]
    public void DataGridViewColumn_Frozen_SetAfterReorder_FollowsDisplayOrder()
    {
        using DataGridView control = CreateGrid(columnCount: 4, rowCount: 0);
        control.Columns[3].DisplayIndex = 0;
        List<(int Column, bool Frozen)> stateChanges = [];
        control.ColumnStateChanged += (sender, e) =>
        {
            e.StateChanged.Should().Be(DataGridViewElementStates.Frozen);
            stateChanges.Add((e.Column.Index, e.Column.Frozen));
        };

        control.Columns[1].Frozen = true;

        control.Columns.Cast<DataGridViewColumn>().Select(c => c.Frozen).Should().Equal(true, true, false, true);
        GetColumnsInDisplayOrder(control, DataGridViewElementStates.Frozen).Should().Equal(3, 0, 1);
        control.Columns.GetColumnCount(DataGridViewElementStates.Frozen).Should().Be(3);
        stateChanges.Should().BeEquivalentTo([(3, true), (0, true), (1, true)]);

        stateChanges.Clear();
        control.Columns[0].Frozen = false;

        control.Columns.Cast<DataGridViewColumn>().Select(c => c.Frozen).Should().Equal(false, false, false, true);
        GetColumnsInDisplayOrder(control, DataGridViewElementStates.Frozen).Should().Equal(3);
        stateChanges.Should().BeEquivalentTo([(0, false), (1, false)]);
    }

    // Scenario: column navigation walks display order and honours include/exclude filters
    // for visible and frozen states; counts and widths aggregate only matching columns.
    [WinFormsFact]
    public void DataGridViewColumnCollection_Navigation_FiltersByStateInDisplayOrder()
    {
        using DataGridView control = CreateGrid(columnCount: 5, rowCount: 0);
        control.Columns[4].DisplayIndex = 0;
        control.Columns[0].Frozen = true;
        control.Columns[2].Visible = false;
        control.Columns[1].Width = 30;

        // Display order: 4 (frozen), 0 (frozen), 1, 2 (hidden), 3.
        GetColumnsInDisplayOrder(control, DataGridViewElementStates.None).Should().Equal(4, 0, 1, 2, 3);
        GetColumnsInDisplayOrder(control, DataGridViewElementStates.Visible).Should().Equal(4, 0, 1, 3);
        GetColumnsInDisplayOrder(control, DataGridViewElementStates.Visible | DataGridViewElementStates.Frozen).Should().Equal(4, 0);
        GetColumnsInDisplayOrder(control, DataGridViewElementStates.Visible, DataGridViewElementStates.Frozen).Should().Equal(1, 3);
        GetColumnsInDisplayOrder(control, DataGridViewElementStates.None, DataGridViewElementStates.Visible).Should().Equal(2);

        control.Columns.GetFirstColumn(DataGridViewElementStates.Visible)!.Index.Should().Be(4);
        control.Columns.GetLastColumn(DataGridViewElementStates.Visible, DataGridViewElementStates.None)!.Index.Should().Be(3);
        control.Columns.GetLastColumn(DataGridViewElementStates.Frozen, DataGridViewElementStates.None)!.Index.Should().Be(0);
        control.Columns.GetLastColumn(DataGridViewElementStates.None, DataGridViewElementStates.Visible)!.Index.Should().Be(2);
        control.Columns.GetPreviousColumn(control.Columns[3], DataGridViewElementStates.Visible, DataGridViewElementStates.None)!.Index.Should().Be(1);
        control.Columns.GetPreviousColumn(control.Columns[3], DataGridViewElementStates.None, DataGridViewElementStates.None)!.Index.Should().Be(2);
        control.Columns.GetPreviousColumn(control.Columns[1], DataGridViewElementStates.Visible, DataGridViewElementStates.Frozen).Should().BeNull();
        control.Columns.GetPreviousColumn(control.Columns[4], DataGridViewElementStates.None, DataGridViewElementStates.None).Should().BeNull();
        control.Columns.GetNextColumn(control.Columns[3], DataGridViewElementStates.None, DataGridViewElementStates.None).Should().BeNull();
        control.Columns.GetFirstColumn(DataGridViewElementStates.Visible | DataGridViewElementStates.Frozen, DataGridViewElementStates.Visible).Should().BeNull();

        control.Columns.GetColumnCount(DataGridViewElementStates.Visible).Should().Be(4);
        control.Columns.GetColumnCount(DataGridViewElementStates.Visible | DataGridViewElementStates.Frozen).Should().Be(2);
        control.Columns.GetColumnsWidth(DataGridViewElementStates.Visible).Should().Be((3 * ColumnWidth) + 30);
        control.Columns.GetColumnsWidth(DataGridViewElementStates.Visible | DataGridViewElementStates.Frozen).Should().Be(2 * ColumnWidth);
        control.Columns.GetColumnsWidth(DataGridViewElementStates.None).Should().Be((4 * ColumnWidth) + 30);

        // Cached aggregates are refreshed when a column becomes visible again.
        control.Columns[2].Visible = true;
        control.Columns.GetColumnCount(DataGridViewElementStates.Visible).Should().Be(5);
        control.Columns.GetColumnsWidth(DataGridViewElementStates.Visible).Should().Be((4 * ColumnWidth) + 30);
    }

    public static TheoryData<DataGridViewElementStates> InvalidNavigationFilters => new()
    {
        DataGridViewElementStates.ResizableSet,
        (DataGridViewElementStates)0x100,
        DataGridViewElementStates.Visible | DataGridViewElementStates.ResizableSet
    };

    // Scenario: navigation and aggregate APIs reject filters containing states that bands
    // cannot be filtered by.
    [WinFormsTheory]
    [MemberData(nameof(InvalidNavigationFilters))]
    public void DataGridViewColumnCollection_Navigation_InvalidFilter_ThrowsArgumentException(DataGridViewElementStates filter)
    {
        using DataGridView control = CreateGrid(columnCount: 2, rowCount: 0);
        DataGridViewColumn start = control.Columns[0];

        ((Action)(() => control.Columns.GetFirstColumn(filter))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Columns.GetFirstColumn(filter, DataGridViewElementStates.Visible))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Columns.GetFirstColumn(DataGridViewElementStates.Visible, filter))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Columns.GetLastColumn(filter, DataGridViewElementStates.None))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Columns.GetLastColumn(DataGridViewElementStates.None, filter))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Columns.GetNextColumn(start, filter, DataGridViewElementStates.None))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Columns.GetNextColumn(start, DataGridViewElementStates.None, filter))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Columns.GetPreviousColumn(start, filter, DataGridViewElementStates.None))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Columns.GetPreviousColumn(start, DataGridViewElementStates.None, filter))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Columns.GetColumnCount(filter))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Columns.GetColumnsWidth(filter))).Should().Throw<ArgumentException>();
    }

    // Scenario: row navigation and aggregate APIs reject filters containing states that rows
    // cannot be filtered by.
    [WinFormsTheory]
    [MemberData(nameof(InvalidNavigationFilters))]
    public void DataGridViewRowCollection_Navigation_InvalidFilter_ThrowsArgumentException(DataGridViewElementStates filter)
    {
        using DataGridView control = CreateGrid(columnCount: 1, rowCount: 2);

        ((Action)(() => control.Rows.GetFirstRow(filter))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Rows.GetFirstRow(filter, DataGridViewElementStates.Visible))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Rows.GetFirstRow(DataGridViewElementStates.Visible, filter))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Rows.GetLastRow(filter))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Rows.GetNextRow(0, filter))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Rows.GetNextRow(0, DataGridViewElementStates.Visible, filter))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Rows.GetPreviousRow(1, filter))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Rows.GetPreviousRow(1, DataGridViewElementStates.Visible, filter))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Rows.GetRowCount(filter))).Should().Throw<ArgumentException>();
        ((Action)(() => control.Rows.GetRowsHeight(filter))).Should().Throw<ArgumentException>();
    }

    // Scenario: relative column navigation requires a starting column.
    [WinFormsFact]
    public void DataGridViewColumnCollection_GetNextAndPreviousColumn_NullStart_ThrowsArgumentNullException()
    {
        using DataGridView control = CreateGrid(columnCount: 2, rowCount: 0);

        ((Action)(() => control.Columns.GetNextColumn(null!, DataGridViewElementStates.None, DataGridViewElementStates.None)))
            .Should().Throw<ArgumentNullException>().WithParameterName("dataGridViewColumnStart");
        ((Action)(() => control.Columns.GetPreviousColumn(null!, DataGridViewElementStates.None, DataGridViewElementStates.None)))
            .Should().Throw<ArgumentNullException>().WithParameterName("dataGridViewColumnStart");
    }

    // Scenario: row navigation honours visible/frozen include and exclude filters, accepts the
    // documented boundary starting indexes and aggregates heights of matching rows only.
    [WinFormsFact]
    public void DataGridViewRowCollection_Navigation_FiltersByState()
    {
        using DataGridView control = CreateGrid(columnCount: 1, rowCount: 6);
        control.Rows[1].Frozen = true;
        control.Rows[3].Visible = false;
        control.Rows[4].Height = 35;

        // Rows 0 and 1 are frozen, row 3 is hidden.
        control.Rows.GetFirstRow(DataGridViewElementStates.Visible).Should().Be(0);
        control.Rows.GetFirstRow(DataGridViewElementStates.Visible, DataGridViewElementStates.Frozen).Should().Be(2);
        control.Rows.GetLastRow(DataGridViewElementStates.Frozen).Should().Be(1);
        control.Rows.GetLastRow(DataGridViewElementStates.Visible).Should().Be(5);
        control.Rows.GetNextRow(-1, DataGridViewElementStates.Visible).Should().Be(0);
        control.Rows.GetNextRow(2, DataGridViewElementStates.Visible).Should().Be(4);
        control.Rows.GetNextRow(2, DataGridViewElementStates.None).Should().Be(3);
        control.Rows.GetNextRow(-1, DataGridViewElementStates.Visible, DataGridViewElementStates.Frozen).Should().Be(2);
        control.Rows.GetNextRow(5, DataGridViewElementStates.None).Should().Be(-1);
        control.Rows.GetNextRow(1, DataGridViewElementStates.Frozen).Should().Be(-1);
        control.Rows.GetPreviousRow(6, DataGridViewElementStates.Visible).Should().Be(5);
        control.Rows.GetPreviousRow(4, DataGridViewElementStates.Visible).Should().Be(2);
        control.Rows.GetPreviousRow(2, DataGridViewElementStates.Visible, DataGridViewElementStates.Frozen).Should().Be(-1);
        control.Rows.GetPreviousRow(0, DataGridViewElementStates.None).Should().Be(-1);

        control.Rows.GetRowCount(DataGridViewElementStates.Visible).Should().Be(5);
        control.Rows.GetRowCount(DataGridViewElementStates.Visible | DataGridViewElementStates.Frozen).Should().Be(2);
        control.Rows.GetRowsHeight(DataGridViewElementStates.Visible).Should().Be((4 * RowHeight) + 35);
        control.Rows.GetRowsHeight(DataGridViewElementStates.Visible | DataGridViewElementStates.Frozen).Should().Be(2 * RowHeight);
        control.Rows.GetRowsHeight(DataGridViewElementStates.None).Should().Be((5 * RowHeight) + 35);

        // Cached aggregates are refreshed independently when row height and visibility change.
        control.Rows[4].Height = RowHeight;
        control.Rows.GetRowsHeight(DataGridViewElementStates.Visible).Should().Be(5 * RowHeight);
        control.Rows[3].Visible = true;
        control.Rows.GetRowCount(DataGridViewElementStates.Visible).Should().Be(6);
        control.Rows.GetRowsHeight(DataGridViewElementStates.Visible).Should().Be(6 * RowHeight);
    }

    // Scenario: GetNextRow accepts -1 to start before the first row but rejects lower indexes.
    [WinFormsTheory]
    [InlineData(-2)]
    [InlineData(int.MinValue)]
    public void DataGridViewRowCollection_GetNextRow_InvalidIndexStart_ThrowsArgumentOutOfRangeException(int indexStart)
    {
        using DataGridView control = CreateGrid(columnCount: 1, rowCount: 2);

        ((Action)(() => control.Rows.GetNextRow(indexStart, DataGridViewElementStates.None))).Should().Throw<ArgumentOutOfRangeException>();
        ((Action)(() => control.Rows.GetNextRow(indexStart, DataGridViewElementStates.None, DataGridViewElementStates.Frozen))).Should().Throw<ArgumentOutOfRangeException>();
    }

    // Scenario: GetPreviousRow accepts the row count to start after the last row but rejects
    // higher indexes.
    [WinFormsTheory]
    [InlineData(3)]
    [InlineData(int.MaxValue)]
    public void DataGridViewRowCollection_GetPreviousRow_InvalidIndexStart_ThrowsArgumentOutOfRangeException(int indexStart)
    {
        using DataGridView control = CreateGrid(columnCount: 1, rowCount: 2);

        ((Action)(() => control.Rows.GetPreviousRow(indexStart, DataGridViewElementStates.None))).Should().Throw<ArgumentOutOfRangeException>();
        ((Action)(() => control.Rows.GetPreviousRow(indexStart, DataGridViewElementStates.None, DataGridViewElementStates.Frozen))).Should().Throw<ArgumentOutOfRangeException>();
    }

    // Scenario: the first displayed scrolling column index must address an existing column;
    // the check happens before any handle is created.
    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(6)]
    public void DataGridView_FirstDisplayedScrollingColumnIndex_SetOutOfRange_ThrowsArgumentOutOfRangeException(int value)
    {
        using DataGridView control = CreateGrid(columnCount: 6, rowCount: 1);

        Action action = () => control.FirstDisplayedScrollingColumnIndex = value;

        action.Should().Throw<ArgumentOutOfRangeException>();
        control.IsHandleCreated.Should().BeFalse();
    }

    // Scenario: hidden and frozen columns can never be the first displayed scrolling column.
    [WinFormsFact]
    public void DataGridView_FirstDisplayedScrollingColumnIndex_SetInvisibleOrFrozen_ThrowsInvalidOperationException()
    {
        using DataGridView control = CreateGrid(columnCount: 6, rowCount: 1);
        control.Columns[0].Frozen = true;
        control.Columns[3].Visible = false;

        ((Action)(() => control.FirstDisplayedScrollingColumnIndex = 0)).Should().Throw<InvalidOperationException>();
        ((Action)(() => control.FirstDisplayedScrollingColumnIndex = 3)).Should().Throw<InvalidOperationException>();
        control.IsHandleCreated.Should().BeFalse();
    }

    // Scenario: when frozen columns take the whole data width there is no room to scroll, so
    // choosing a first displayed scrolling column fails without changing the offset.
    [WinFormsFact]
    public void DataGridView_FirstDisplayedScrollingColumnIndex_SetWhenFrozenColumnsFillDisplay_ThrowsInvalidOperationException()
    {
        using DataGridView control = CreateGrid(columnCount: 6, rowCount: 1, width: 100);
        control.Columns[1].Frozen = true;
        control.CreateControl();

        Action action = () => control.FirstDisplayedScrollingColumnIndex = 4;

        action.Should().Throw<InvalidOperationException>();
        control.HorizontalScrollingOffset.Should().Be(0);
    }

    // Scenario: choosing the first displayed scrolling column scrolls horizontally by the
    // widths of the visible, non-frozen columns displayed before it, honouring display order,
    // hidden columns and frozen columns, and notifies through the Scroll event.
    [WinFormsFact]
    public void DataGridView_FirstDisplayedScrollingColumnIndex_Set_UpdatesHorizontalOffset()
    {
        using DataGridView control = CreateGrid(columnCount: 6, rowCount: 2);
        control.CreateControl();
        control.FirstDisplayedScrollingColumnIndex.Should().Be(0);
        control.HorizontalScrollingOffset.Should().Be(0);

        List<ScrollEventArgs> scrollEvents = [];
        control.Scroll += (sender, e) => scrollEvents.Add(e);

        control.FirstDisplayedScrollingColumnIndex = 2;
        control.FirstDisplayedScrollingColumnIndex.Should().Be(2);
        control.HorizontalScrollingOffset.Should().Be(2 * ColumnWidth);
        control.FirstDisplayedScrollingColumnHiddenWidth.Should().Be(0);
        control.FirstDisplayedCell.Should().BeSameAs(control.Rows[0].Cells[2]);

        // Scrolling is performed one column at a time; each notification continues from the previous one.
        scrollEvents.Should().NotBeEmpty();
        scrollEvents.Should().OnlyContain(e => e.ScrollOrientation == ScrollOrientation.HorizontalScroll);
        scrollEvents[0].OldValue.Should().Be(0);
        scrollEvents[^1].NewValue.Should().Be(2 * ColumnWidth);
        for (int i = 1; i < scrollEvents.Count; i++)
        {
            scrollEvents[i].OldValue.Should().Be(scrollEvents[i - 1].NewValue);
        }

        // Scrolling back to the first column restores the zero offset.
        control.FirstDisplayedScrollingColumnIndex = 0;
        control.HorizontalScrollingOffset.Should().Be(0);
        control.FirstDisplayedScrollingColumnIndex.Should().Be(0);
    }

    // Scenario: a scroll request beyond the last scroll position stops where the last column is
    // fully displayed, whether it is made through the first displayed column or the offset.
    [WinFormsFact]
    public void DataGridView_HorizontalScrollingOffset_SetBeyondMaximum_StopsAtLastScrollPosition()
    {
        using DataGridView control = CreateGrid(columnCount: 6, rowCount: 1);
        control.CreateControl();

        // Without borders or scroll bars the data area is the client area, so the last scroll
        // position is the total column width minus the client width.
        int maxOffset = (6 * ColumnWidth) - control.ClientSize.Width;
        maxOffset.Should().BeGreaterThan(0);

        control.FirstDisplayedScrollingColumnIndex = 5;

        control.HorizontalScrollingOffset.Should().Be(maxOffset);
        control.FirstDisplayedScrollingColumnIndex.Should().Be(maxOffset / ColumnWidth);
        control.FirstDisplayedScrollingColumnHiddenWidth.Should().Be(maxOffset % ColumnWidth);

        control.HorizontalScrollingOffset = 0;
        control.HorizontalScrollingOffset = 10 * ColumnWidth;

        control.HorizontalScrollingOffset.Should().Be(maxOffset);
        control.FirstDisplayedScrollingColumnIndex.Should().Be(maxOffset / ColumnWidth);
        control.FirstDisplayedScrollingColumnHiddenWidth.Should().Be(maxOffset % ColumnWidth);
    }

    // Scenario: scrolling to a column measures only the visible, non-frozen columns displayed
    // before it, so reordered, hidden and frozen columns are honoured, and the frozen column
    // remains the first displayed cell.
    [WinFormsFact]
    public void DataGridView_FirstDisplayedScrollingColumnIndex_SetWithReorderedHiddenAndFrozenColumns_UsesDisplayOrder()
    {
        using DataGridView control = CreateGrid(columnCount: 6, rowCount: 1, width: 150);
        control.Columns[5].DisplayIndex = 1;
        control.Columns[0].Frozen = true;
        control.Columns[1].Visible = false;
        control.CreateControl();

        // Display order: 0 (frozen), 5, 1 (hidden), 2, 3, 4.
        control.FirstDisplayedScrollingColumnIndex.Should().Be(5);

        control.FirstDisplayedScrollingColumnIndex = 3;

        control.FirstDisplayedScrollingColumnIndex.Should().Be(3);
        control.HorizontalScrollingOffset.Should().Be(2 * ColumnWidth);
        control.FirstDisplayedCell.Should().BeSameAs(control.Rows[0].Cells[0]);
    }

    // Scenario: the horizontal offset rejects negative values without changing the offset.
    [WinFormsFact]
    public void DataGridView_HorizontalScrollingOffset_SetNegative_ThrowsArgumentOutOfRangeException()
    {
        using DataGridView control = CreateGrid(columnCount: 6, rowCount: 1);

        Action action = () => control.HorizontalScrollingOffset = -1;

        action.Should().Throw<ArgumentOutOfRangeException>();
        control.HorizontalScrollingOffset.Should().Be(0);
    }

    // Scenario: a positive horizontal offset is ignored when all visible columns fit.
    [WinFormsFact]
    public void DataGridView_HorizontalScrollingOffset_SetWhenColumnsFit_IsIgnored()
    {
        using DataGridView control = CreateGrid(columnCount: 2, rowCount: 1, width: 150);
        control.CreateControl();

        control.HorizontalScrollingOffset = 30;

        control.HorizontalScrollingOffset.Should().Be(0);
        control.FirstDisplayedScrollingColumnIndex.Should().Be(0);
    }

    // Scenario: an in-range horizontal offset picks the first displayed scrolling column and its
    // partially hidden width, raising one horizontal Scroll notification per effective change.
    [WinFormsTheory]
    [InlineData(30, 30, 0, 30)]
    [InlineData(50, 50, 1, 0)]
    [InlineData(125, 125, 2, 25)]
    public void DataGridView_HorizontalScrollingOffset_Set_UpdatesFirstDisplayedScrollingColumn(
        int value,
        int expectedOffset,
        int expectedFirstColumn,
        int expectedHiddenWidth)
    {
        using DataGridView control = CreateGrid(columnCount: 6, rowCount: 1);
        control.CreateControl();
        int callCount = 0;
        control.Scroll += (sender, e) =>
        {
            e.ScrollOrientation.Should().Be(ScrollOrientation.HorizontalScroll);
            e.NewValue.Should().Be(expectedOffset);
            callCount++;
        };

        control.HorizontalScrollingOffset = value;

        control.HorizontalScrollingOffset.Should().Be(expectedOffset);
        control.FirstDisplayedScrollingColumnIndex.Should().Be(expectedFirstColumn);
        control.FirstDisplayedScrollingColumnHiddenWidth.Should().Be(expectedHiddenWidth);
        callCount.Should().Be(1);

        // Setting the current offset again does not scroll.
        control.HorizontalScrollingOffset = expectedOffset;
        callCount.Should().Be(1);
    }

    // Scenario: the first displayed scrolling row index must address an existing row; the check
    // happens before any handle is created.
    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(8)]
    public void DataGridView_FirstDisplayedScrollingRowIndex_SetOutOfRange_ThrowsArgumentOutOfRangeException(int value)
    {
        using DataGridView control = CreateGrid(columnCount: 1, rowCount: 8);

        Action action = () => control.FirstDisplayedScrollingRowIndex = value;

        action.Should().Throw<ArgumentOutOfRangeException>();
        control.IsHandleCreated.Should().BeFalse();
    }

    // Scenario: hidden and frozen rows can never be the first displayed scrolling row.
    [WinFormsFact]
    public void DataGridView_FirstDisplayedScrollingRowIndex_SetInvisibleOrFrozen_ThrowsInvalidOperationException()
    {
        using DataGridView control = CreateGrid(columnCount: 1, rowCount: 8);
        control.Rows[0].Frozen = true;
        control.Rows[3].Visible = false;

        ((Action)(() => control.FirstDisplayedScrollingRowIndex = 0)).Should().Throw<InvalidOperationException>();
        ((Action)(() => control.FirstDisplayedScrollingRowIndex = 3)).Should().Throw<InvalidOperationException>();
        control.IsHandleCreated.Should().BeFalse();
    }

    // Scenario: when frozen rows take the whole data height there is no room to scroll, so
    // choosing a first displayed scrolling row fails without changing the offset.
    [WinFormsFact]
    public void DataGridView_FirstDisplayedScrollingRowIndex_SetWhenFrozenRowsFillDisplay_ThrowsInvalidOperationException()
    {
        using DataGridView control = CreateGrid(columnCount: 1, rowCount: 8, height: 40);
        control.Rows[1].Frozen = true;
        control.CreateControl();

        Action action = () => control.FirstDisplayedScrollingRowIndex = 4;

        action.Should().Throw<InvalidOperationException>();
        control.VerticalScrollingOffset.Should().Be(0);
    }

    // Scenario: choosing the first displayed scrolling row scrolls vertically by the heights
    // of the visible, non-frozen rows before it, skipping hidden rows and keeping frozen rows
    // in place, and notifies through the Scroll event.
    [WinFormsFact]
    public void DataGridView_FirstDisplayedScrollingRowIndex_Set_UpdatesVerticalOffset()
    {
        using DataGridView control = CreateGrid(columnCount: 1, rowCount: 10, height: 60);
        control.Rows[0].Frozen = true;
        control.Rows[3].Visible = false;
        control.Rows[2].Height = 30;
        control.CreateControl();
        control.FirstDisplayedScrollingRowIndex.Should().Be(1);
        control.VerticalScrollingOffset.Should().Be(0);

        List<ScrollEventArgs> scrollEvents = [];
        control.Scroll += (sender, e) => scrollEvents.Add(e);

        control.FirstDisplayedScrollingRowIndex = 5;

        control.FirstDisplayedScrollingRowIndex.Should().Be(5);
        control.VerticalScrollingOffset.Should().Be(RowHeight + 30 + RowHeight);
        control.FirstDisplayedCell.Should().BeSameAs(control.Rows[0].Cells[0]);

        // Vertical Scroll notifications are expressed in scrolled-off visible rows (1, 2 and 4), not pixels.
        scrollEvents.Should().ContainSingle();
        scrollEvents[0].ScrollOrientation.Should().Be(ScrollOrientation.VerticalScroll);
        scrollEvents[0].Type.Should().Be(ScrollEventType.LargeIncrement);
        scrollEvents[0].OldValue.Should().Be(0);
        scrollEvents[0].NewValue.Should().Be(3);

        // Scrolling back up restores the offset of the earlier row.
        control.FirstDisplayedScrollingRowIndex = 2;
        control.FirstDisplayedScrollingRowIndex.Should().Be(2);
        control.VerticalScrollingOffset.Should().Be(RowHeight);

        // Setting the current row again does not scroll.
        scrollEvents.Clear();
        control.FirstDisplayedScrollingRowIndex = 2;
        scrollEvents.Should().BeEmpty();
    }

    // Scenario: requesting a row near the end stops at the last scroll position, so the last
    // row ends at the bottom of the data area instead of leaving blank space below it.
    [WinFormsFact]
    public void DataGridView_FirstDisplayedScrollingRowIndex_SetNearEnd_StopsAtLastScrollPosition()
    {
        using DataGridView control = CreateGrid(columnCount: 1, rowCount: 8, height: 60);
        control.CreateControl();

        // Without borders or scroll bars the data area is the client area.
        int maxOffset = (8 * RowHeight) - control.ClientSize.Height;
        maxOffset.Should().BeGreaterThan(0);

        control.FirstDisplayedScrollingRowIndex = 7;

        control.VerticalScrollingOffset.Should().Be(maxOffset);
        control.FirstDisplayedScrollingRowIndex.Should().Be(maxOffset / RowHeight);
    }

    // Scenario: FirstDisplayedCell only accepts visible data cells of this grid and scrolls
    // non-frozen bands so the cell becomes the first displayed scrolling cell.
    [WinFormsFact]
    public void DataGridView_FirstDisplayedCell_Set_ScrollsBothDirections()
    {
        using DataGridView control = CreateGrid(columnCount: 6, rowCount: 10);
        control.CreateControl();

        control.FirstDisplayedCell = control.Rows[4].Cells[3];

        control.FirstDisplayedScrollingRowIndex.Should().Be(4);
        control.FirstDisplayedScrollingColumnIndex.Should().Be(3);
        control.VerticalScrollingOffset.Should().Be(4 * RowHeight);
        control.HorizontalScrollingOffset.Should().Be(3 * ColumnWidth);
        control.FirstDisplayedCell.Should().BeSameAs(control.Rows[4].Cells[3]);

        control.FirstDisplayedCell = null;
        control.FirstDisplayedCell.Should().BeSameAs(control.Rows[4].Cells[3]);
    }

    // Scenario: FirstDisplayedCell rejects cells from another grid, header cells and cells in
    // hidden columns.
    [WinFormsFact]
    public void DataGridView_FirstDisplayedCell_SetInvalidCell_Throws()
    {
        using DataGridView control = CreateGrid(columnCount: 3, rowCount: 3);
        using DataGridView other = CreateGrid(columnCount: 3, rowCount: 3);
        control.Columns[1].Visible = false;

        ((Action)(() => control.FirstDisplayedCell = other.Rows[0].Cells[0])).Should().Throw<ArgumentException>();
        ((Action)(() => control.FirstDisplayedCell = control.Columns[0].HeaderCell)).Should().Throw<InvalidOperationException>();
        ((Action)(() => control.FirstDisplayedCell = control.Rows[0].Cells[1])).Should().Throw<InvalidOperationException>();
    }

    // Scenario: column width changes raise ColumnWidthChanged for the resized column only, are
    // ignored when the width is unchanged, and update the aggregate widths that drive horizontal
    // scrolling, including the frozen-region width.
    [WinFormsFact]
    public void DataGridViewColumn_Width_SetWithDataGridView_RaisesColumnWidthChangedAndUpdatesTotals()
    {
        using DataGridView control = CreateGrid(columnCount: 3, rowCount: 1);
        control.Columns[0].Frozen = true;
        control.CreateControl();
        control.Columns.GetColumnsWidth(DataGridViewElementStates.Visible).Should().Be(3 * ColumnWidth);
        control.Columns.GetColumnsWidth(DataGridViewElementStates.Visible | DataGridViewElementStates.Frozen).Should().Be(ColumnWidth);
        List<(DataGridViewColumn Column, int Width)> changes = [];
        DataGridViewColumnEventHandler handler = (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            changes.Add((e.Column, e.Column.Width));
        };
        control.ColumnWidthChanged += handler;

        control.Columns[0].Width = 70;
        control.Columns[2].Width = 30;
        control.Columns[2].Width = 30;

        changes.Should().Equal((control.Columns[0], 70), (control.Columns[2], 30));
        control.Columns.GetColumnsWidth(DataGridViewElementStates.Visible).Should().Be(70 + ColumnWidth + 30);
        control.Columns.GetColumnsWidth(DataGridViewElementStates.Visible | DataGridViewElementStates.Frozen).Should().Be(70);

        control.ColumnWidthChanged -= handler;
        control.Columns[1].Width = 40;
        changes.Should().HaveCount(2);
        control.Columns.GetColumnsWidth(DataGridViewElementStates.Visible).Should().Be(70 + 40 + 30);
    }

    // Scenario: rows added in bulk share a single row instance whose Index is -1; per-index
    // state comes from the collection, and only explicitly accessed rows are unshared.
    [WinFormsFact]
    public void DataGridViewRowCollection_SharedRows_AreNotIndependentRows()
    {
        using DataGridView control = CreateGrid(columnCount: 1, rowCount: 6, height: 60);

        DataGridViewRow shared = control.Rows.SharedRow(1);
        shared.Index.Should().Be(-1);
        control.Rows.SharedRow(2).Should().BeSameAs(shared);
        control.Rows.SharedRow(5).Should().BeSameAs(shared);
        control.Rows.GetRowState(2).Should().Be(DataGridViewElementStates.Visible);

        // Shared rows cannot be frozen or hidden through the shared instance.
        ((Action)(() => shared.Frozen = true)).Should().Throw<InvalidOperationException>();
        ((Action)(() => shared.Visible = false)).Should().Throw<InvalidOperationException>();
        ((Action)(() => shared.Height = 40)).Should().Throw<InvalidOperationException>();

        // Unsharing one index gives it an independent row without affecting the others.
        DataGridViewRow row3 = control.Rows[3];
        row3.Should().NotBeSameAs(shared);
        row3.Index.Should().Be(3);
        control.Rows.SharedRow(3).Should().BeSameAs(row3);
        control.Rows.SharedRow(2).Should().BeSameAs(shared);
        control.Rows.SharedRow(4).Should().BeSameAs(shared);

        row3.Visible = false;
        control.Rows.GetRowState(3).Should().Be(DataGridViewElementStates.None);
        control.Rows.GetRowState(2).Should().Be(DataGridViewElementStates.Visible);
        control.Rows.GetRowState(4).Should().Be(DataGridViewElementStates.Visible);
        control.Rows.GetRowCount(DataGridViewElementStates.Visible).Should().Be(5);

        // Freezing row 2 also freezes rows 0 and 1, which keep sharing the same instance as
        // rows 4 and 5 while reporting a different per-index state.
        control.Rows[2].Frozen = true;
        control.Rows.SharedRow(0).Should().BeSameAs(shared);
        control.Rows.SharedRow(1).Should().BeSameAs(shared);
        control.Rows.GetRowState(0).Should().Be(DataGridViewElementStates.Visible | DataGridViewElementStates.Frozen);
        control.Rows.GetRowState(1).Should().Be(DataGridViewElementStates.Visible | DataGridViewElementStates.Frozen);
        control.Rows.GetRowState(4).Should().Be(DataGridViewElementStates.Visible);
        control.Rows.GetRowCount(DataGridViewElementStates.Visible | DataGridViewElementStates.Frozen).Should().Be(3);
    }

    // Scenario: scrolling vertically uses the collection's per-index state, so it leaves the
    // scrolled-over rows shared; reading FirstDisplayedCell unshares only the first displayed row.
    [WinFormsFact]
    public void DataGridView_FirstDisplayedScrollingRowIndex_SetWithSharedRows_KeepsRowsShared()
    {
        using DataGridView control = CreateGrid(columnCount: 1, rowCount: 8, height: 60);
        control.CreateControl();

        // Creating the handle makes cell (0, 0) current, which unshares row 0 only.
        control.Rows.SharedRow(0).Index.Should().Be(0);
        DataGridViewRow shared = control.Rows.SharedRow(1);
        shared.Index.Should().Be(-1);

        control.FirstDisplayedScrollingRowIndex = 4;

        control.FirstDisplayedScrollingRowIndex.Should().Be(4);
        control.VerticalScrollingOffset.Should().Be(4 * RowHeight);
        for (int i = 1; i < control.Rows.Count; i++)
        {
            control.Rows.SharedRow(i).Should().BeSameAs(shared);
        }

        DataGridViewCell firstCell = control.FirstDisplayedCell!;

        firstCell.RowIndex.Should().Be(4);
        control.Rows.SharedRow(4).Index.Should().Be(4);
        control.Rows.SharedRow(3).Should().BeSameAs(shared);
        control.Rows.SharedRow(5).Should().BeSameAs(shared);
    }
}
