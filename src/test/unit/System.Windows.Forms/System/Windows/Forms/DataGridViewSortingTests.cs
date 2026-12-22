// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms.Primitives;

namespace System.Windows.Forms.Tests;

public class DataGridViewSortingTests
{
    public static TheoryData<DataGridViewColumnSortMode, ListSortDirection, bool> SortModeDirectionData()
    {
        TheoryData<DataGridViewColumnSortMode, ListSortDirection, bool> data = [];
        foreach (DataGridViewColumnSortMode sortMode in Enum.GetValues<DataGridViewColumnSortMode>())
        {
            foreach (ListSortDirection direction in Enum.GetValues<ListSortDirection>())
            {
                data.Add(sortMode, direction, false);
                data.Add(sortMode, direction, true);
            }
        }

        return data;
    }

    // Scenario: Sorting an unbound grid by a column orders the rows by cell value and reports the sorted
    // column and order. Automatic columns always show the sort glyph and non-sortable columns never do. A
    // programmatic column keeps an existing header's glyph unchanged, while a header created after the sort
    // (for example on first paint) reflects the grid's sort order. Creating the header after sorting a
    // non-sortable column must not throw.
    [WinFormsTheory]
    [MemberData(nameof(SortModeDirectionData))]
    public void DataGridView_Sort_UnboundColumn_OrdersRowsAndReportsState(
        DataGridViewColumnSortMode sortMode,
        ListSortDirection direction,
        bool createHeaderCellBeforeSort)
    {
        using DataGridView grid = CreateGrid(sortMode, "B", "C", "A");
        if (createHeaderCellBeforeSort)
        {
            Assert.NotNull(grid.Columns[0].HeaderCell);
        }

        Assert.Equal(createHeaderCellBeforeSort, grid.Columns[0].HasHeaderCell);
        int sortedCount = 0;
        grid.Sorted += (sender, e) => sortedCount++;

        grid.Sort(grid.Columns[0], direction);

        bool ascending = direction == ListSortDirection.Ascending;
        SortOrder expectedSortOrder = ascending ? SortOrder.Ascending : SortOrder.Descending;
        Assert.Equal(ascending ? new[] { "A", "B", "C" } : new[] { "C", "B", "A" }, GetColumnValues(grid, 0));
        Assert.Same(grid.Columns[0], grid.SortedColumn);
        Assert.Equal(expectedSortOrder, grid.SortOrder);
        Assert.Equal(createHeaderCellBeforeSort, grid.Columns[0].HasHeaderCell);

        SortOrder expectedGlyph = sortMode switch
        {
            DataGridViewColumnSortMode.Automatic => expectedSortOrder,
            DataGridViewColumnSortMode.Programmatic when !createHeaderCellBeforeSort => expectedSortOrder,
            _ => SortOrder.None
        };
        Assert.Equal(expectedGlyph, grid.Columns[0].HeaderCell.SortGlyphDirection);

        // Reading the header cell must not change the grid's sort state.
        Assert.Same(grid.Columns[0], grid.SortedColumn);
        Assert.Equal(expectedSortOrder, grid.SortOrder);
        Assert.Equal(1, sortedCount);

        // The new row placeholder always stays at the bottom regardless of direction.
        Assert.True(grid.Rows[grid.Rows.Count - 1].IsNewRow);
        Assert.Equal(grid.Rows.Count - 1, grid.NewRowIndex);
    }

    // Scenario: Sorting by a second automatic column moves the glyph to that column and clears it from the
    // previously sorted column, so exactly one header shows the current sort.
    [WinFormsFact]
    public void DataGridView_Sort_DifferentAutomaticColumn_MovesGlyph()
    {
        using DataGridView grid = new();
        grid.Columns.Add("Name", "Name");
        grid.Columns.Add("Rank", "Rank");
        grid.Rows.Add("B", 1);
        grid.Rows.Add("A", 2);
        grid.Rows.Add("C", 0);

        grid.Sort(grid.Columns[0], ListSortDirection.Ascending);
        Assert.Equal(SortOrder.Ascending, grid.Columns[0].HeaderCell.SortGlyphDirection);

        grid.Sort(grid.Columns[1], ListSortDirection.Descending);

        Assert.Equal(new object[] { 2, 1, 0 }, GetColumnValues(grid, 1));
        Assert.Equal(new object[] { "A", "B", "C" }, GetColumnValues(grid, 0));
        Assert.Same(grid.Columns[1], grid.SortedColumn);
        Assert.Equal(SortOrder.Descending, grid.SortOrder);
        Assert.Equal(SortOrder.None, grid.Columns[0].HeaderCell.SortGlyphDirection);
        Assert.Equal(SortOrder.Descending, grid.Columns[1].HeaderCell.SortGlyphDirection);
    }

    // Scenario: A handled SortCompare event decides the row order. The event receives the sorted column and
    // the compared cell values of data rows only, never the new row placeholder.
    [WinFormsFact]
    public void DataGridView_Sort_HandledSortCompare_UsesEventResult()
    {
        using DataGridView grid = CreateGrid(DataGridViewColumnSortMode.Automatic, "bb", "a", "cccc", "ddd");
        string[] originalValues = ["bb", "a", "cccc", "ddd"];
        int callCount = 0;
        grid.SortCompare += (sender, e) =>
        {
            Assert.Same(grid, sender);
            Assert.Same(grid.Columns[0], e.Column);
            Assert.Contains(e.CellValue1, originalValues);
            Assert.Contains(e.CellValue2, originalValues);
            Assert.NotEqual(grid.NewRowIndex, e.RowIndex1);
            Assert.NotEqual(grid.NewRowIndex, e.RowIndex2);

            // Order by text length instead of the default string comparison.
            e.SortResult = ((string)e.CellValue1!).Length.CompareTo(((string)e.CellValue2!).Length);
            e.Handled = true;
            callCount++;
        };

        grid.Sort(grid.Columns[0], ListSortDirection.Descending);

        Assert.True(callCount > 0);
        Assert.Equal(new[] { "cccc", "ddd", "bb", "a" }, GetColumnValues(grid, 0));
        Assert.Equal(SortOrder.Descending, grid.SortOrder);
        Assert.Equal(SortOrder.Descending, grid.Columns[0].HeaderCell.SortGlyphDirection);
    }

    // Scenario: When a SortCompare handler leaves Handled false, its SortResult is ignored and the default
    // value comparison is used.
    [WinFormsFact]
    public void DataGridView_Sort_UnhandledSortCompare_UsesDefaultComparison()
    {
        using DataGridView grid = CreateGrid(DataGridViewColumnSortMode.Automatic, "B", "C", "A");
        int callCount = 0;
        grid.SortCompare += (sender, e) =>
        {
            e.SortResult = -Comparer.Default.Compare(e.CellValue1, e.CellValue2);
            callCount++;
        };

        grid.Sort(grid.Columns[0], ListSortDirection.Ascending);

        Assert.True(callCount > 0);
        Assert.Equal(new[] { "A", "B", "C" }, GetColumnValues(grid, 0));
    }

    // Scenario: Values that are not comparable are ordered by their text, and empty cells sort after
    // non-empty cells when ascending and before them when descending.
    [WinFormsTheory]
    [InlineData(ListSortDirection.Ascending, new[] { "apple", "melon", "zebra", null })]
    [InlineData(ListSortDirection.Descending, new[] { null, "zebra", "melon", "apple" })]
    public void DataGridView_Sort_NonComparableValues_UsesTextAndOrdersNulls(ListSortDirection direction, string?[] expectedText)
    {
        using DataGridView grid = new();
        grid.Columns.Add(new DataGridViewTextBoxColumn { ValueType = typeof(object) });
        grid.Rows.Add(new NonComparable("zebra"));
        grid.Rows.Add([null!]);
        grid.Rows.Add(new NonComparable("apple"));
        grid.Rows.Add(new NonComparable("melon"));

        grid.Sort(grid.Columns[0], direction);

        Assert.Equal(expectedText, GetColumnValues(grid, 0).Select(value => value?.ToString()));
    }

    // Scenario: Sorting with a custom comparer orders the rows by that comparer, passes whole rows to it,
    // skips the SortCompare event and leaves the grid with no sorted column, order or glyph.
    [WinFormsFact]
    public void DataGridView_SortComparer_OrdersRowsAndClearsSortState()
    {
        using DataGridView grid = new();
        grid.Columns.Add("Name", "Name");
        grid.Columns.Add("Rank", "Rank");
        grid.Rows.Add("A", 3);
        grid.Rows.Add("B", 1);
        grid.Rows.Add("C", 2);
        grid.Sort(grid.Columns[0], ListSortDirection.Descending);
        Assert.Equal(SortOrder.Descending, grid.Columns[0].HeaderCell.SortGlyphDirection);

        int sortCompareCount = 0;
        grid.SortCompare += (sender, e) => sortCompareCount++;
        int sortedCount = 0;
        grid.Sorted += (sender, e) => sortedCount++;
        RankComparer comparer = new();

        grid.Sort(comparer);

        Assert.True(comparer.CallCount > 0);
        Assert.Equal(new object[] { 1, 2, 3 }, GetColumnValues(grid, 1));
        Assert.Equal(new[] { "B", "C", "A" }, GetColumnValues(grid, 0));
        Assert.Null(grid.SortedColumn);
        Assert.Equal(SortOrder.None, grid.SortOrder);
        Assert.Equal(SortOrder.None, grid.Columns[0].HeaderCell.SortGlyphDirection);
        Assert.Equal(0, sortCompareCount);
        Assert.Equal(1, sortedCount);
        Assert.True(grid.Rows[grid.Rows.Count - 1].IsNewRow);
    }

    // Scenario: Sort rejects missing arguments, undefined directions and columns owned by another grid
    // without changing the sort state.
    [WinFormsFact]
    public void DataGridView_Sort_InvalidArguments_Throws()
    {
        using DataGridView grid = CreateGrid(DataGridViewColumnSortMode.Automatic, "B", "A");
        using DataGridView otherGrid = CreateGrid(DataGridViewColumnSortMode.Automatic, "B", "A");

        Assert.Throws<ArgumentNullException>("dataGridViewColumn", () => grid.Sort(null!, ListSortDirection.Ascending));
        Assert.Throws<ArgumentNullException>("comparer", () => grid.Sort((IComparer)null!));
        Assert.Throws<InvalidEnumArgumentException>("direction", () => grid.Sort(grid.Columns[0], (ListSortDirection)2));
        Assert.Throws<ArgumentException>(() => grid.Sort(otherGrid.Columns[0], ListSortDirection.Ascending));
        Assert.Throws<ArgumentException>(() => grid.Sort(new DataGridViewTextBoxColumn(), ListSortDirection.Ascending));

        Assert.Null(grid.SortedColumn);
        Assert.Equal(SortOrder.None, grid.SortOrder);
        Assert.Equal(new[] { "B", "A" }, GetColumnValues(grid, 0));
    }

    // Scenario: In virtual mode an unbound grid cannot be sorted by column or by comparer, because the
    // grid does not own the row data.
    [WinFormsFact]
    public void DataGridView_Sort_VirtualModeUnbound_ThrowsInvalidOperationException()
    {
        using DataGridView grid = CreateGrid(DataGridViewColumnSortMode.Automatic, "B", "A");
        grid.VirtualMode = true;

        Assert.Throws<InvalidOperationException>(() => grid.Sort(grid.Columns[0], ListSortDirection.Ascending));
        Assert.Throws<InvalidOperationException>(() => grid.Sort(new RankComparer()));

        Assert.Null(grid.SortedColumn);
        Assert.Equal(SortOrder.None, grid.SortOrder);
        Assert.Equal(SortOrder.None, grid.Columns[0].HeaderCell.SortGlyphDirection);
    }

    // Scenario: Sorting a grid bound to a sortable list applies the sort to the list, and the grid reports the
    // sorted column, order and glyph. A comparer cannot be used on a data-bound grid.
    [WinFormsTheory]
    [InlineData(ListSortDirection.Ascending, new[] { "A", "B", "C" }, SortOrder.Ascending)]
    [InlineData(ListSortDirection.Descending, new[] { "C", "B", "A" }, SortOrder.Descending)]
    public void DataGridView_Sort_BoundToSortableList_SortsListAndReportsState(
        ListSortDirection direction,
        string[] expectedValues,
        SortOrder expectedSortOrder)
    {
        using DataTable table = CreateTable("B", "C", "A");
        using DataGridView grid = CreateBoundGrid();
        grid.DataSource = table;
        DataGridViewColumn column = grid.Columns["Name"]!;

        grid.Sort(column, direction);

        Assert.Equal(expectedValues, GetColumnValues(grid, column.Index));
        AssertListSort(table, "Name", direction);
        Assert.Same(column, grid.SortedColumn);
        Assert.Equal(expectedSortOrder, grid.SortOrder);
        Assert.Equal(expectedSortOrder, column.HeaderCell.SortGlyphDirection);
        Assert.Equal(SortOrder.None, grid.Columns["Rank"]!.HeaderCell.SortGlyphDirection);

        Assert.Throws<InvalidOperationException>(() => grid.Sort(new RankComparer()));
        Assert.Same(column, grid.SortedColumn);
    }

    // Scenario: A sort applied to the bound list outside the grid is reflected in the grid's sorted column,
    // order and glyph.
    [WinFormsFact]
    public void DataGridView_DataSource_PresortedView_ReportsBackEndSortState()
    {
        using DataTable table = CreateTable("B", "C", "A");
        table.DefaultView.Sort = "Name DESC";
        using DataGridView grid = CreateBoundGrid();

        grid.DataSource = table.DefaultView;

        DataGridViewColumn column = grid.Columns["Name"]!;
        Assert.Equal(new[] { "C", "B", "A" }, GetColumnValues(grid, column.Index));
        Assert.Same(column, grid.SortedColumn);
        Assert.Equal(SortOrder.Descending, grid.SortOrder);
        Assert.Equal(SortOrder.Descending, column.HeaderCell.SortGlyphDirection);
        Assert.Equal(SortOrder.None, grid.Columns["Rank"]!.HeaderCell.SortGlyphDirection);
    }

    // Scenario: A grid bound to a presorted list marks its matching programmatic column as sorted, and a
    // replacement header cell for that column keeps showing the list's sort direction.
    [WinFormsFact]
    public void DataGridView_DataSource_PresortedView_ProgrammaticColumnHeaderResetKeepsGlyph()
    {
        using DataTable table = CreateTable("B", "C", "A");
        table.DefaultView.Sort = "Name DESC";
        using DataGridView grid = CreateBoundGrid();
        grid.AutoGenerateColumns = false;
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = "Name",
            SortMode = DataGridViewColumnSortMode.Programmatic
        });

        grid.DataSource = table.DefaultView;
        DataGridViewColumn column = grid.Columns[0];
        Assert.Same(column, grid.SortedColumn);
        Assert.Equal(SortOrder.Descending, column.HeaderCell.SortGlyphDirection);

        column.HeaderCell = null!;

        Assert.Equal(SortOrder.Descending, column.HeaderCell.SortGlyphDirection);
        Assert.Same(column, grid.SortedColumn);
        Assert.Equal(SortOrder.Descending, grid.SortOrder);
    }

    // Scenario: A grid bound to a list that is not an IBindingList cannot be sorted by column.
    [WinFormsFact]
    public void DataGridView_Sort_BoundToNonBindingList_ThrowsInvalidOperationException()
    {
        List<SortItem> items = [new() { Name = "B" }, new() { Name = "A" }];
        using DataGridView grid = CreateBoundGrid();
        grid.DataSource = items;

        Assert.Throws<InvalidOperationException>(() => grid.Sort(grid.Columns["Name"]!, ListSortDirection.Ascending));
        Assert.Equal(new[] { "B", "A" }, GetColumnValues(grid, grid.Columns["Name"]!.Index));
    }

    // Scenario: A grid bound to an IBindingList that does not support sorting cannot be sorted by column.
    [WinFormsFact]
    public void DataGridView_Sort_BoundToNonSortingBindingList_ThrowsInvalidOperationException()
    {
        BindingList<SortItem> items = [new() { Name = "B" }, new() { Name = "A" }];
        Assert.False(((IBindingList)items).SupportsSorting);
        using DataGridView grid = CreateBoundGrid();
        grid.DataSource = items;

        Assert.Throws<InvalidOperationException>(() => grid.Sort(grid.Columns["Name"]!, ListSortDirection.Ascending));
        Assert.Equal(new[] { "B", "A" }, GetColumnValues(grid, grid.Columns["Name"]!.Index));
    }

    // Scenario: In a grid bound to a sortable list, an unbound column cannot be used to sort, and the bound
    // list keeps its original order.
    [WinFormsFact]
    public void DataGridView_Sort_UnboundColumnInBoundGrid_ThrowsArgumentException()
    {
        using DataTable table = CreateTable("B", "A");
        using DataGridView grid = CreateBoundGrid();
        grid.DataSource = table;
        int unboundIndex = grid.Columns.Add("Extra", "Extra");

        Assert.Throws<ArgumentException>("dataGridViewColumn", () => grid.Sort(grid.Columns[unboundIndex], ListSortDirection.Ascending));
        Assert.False(((IBindingList)table.DefaultView).IsSorted);
        Assert.Equal(new[] { "B", "A" }, GetColumnValues(grid, grid.Columns["Name"]!.Index));
    }

    // Scenario: In virtual mode a data-bound column can still be sorted, because the bound list owns the data.
    [WinFormsFact]
    public void DataGridView_Sort_VirtualModeBoundColumn_SortsList()
    {
        using DataTable table = CreateTable("B", "C", "A");
        using DataGridView grid = CreateBoundGrid();
        grid.VirtualMode = true;
        grid.DataSource = table;
        DataGridViewColumn column = grid.Columns["Name"]!;

        grid.Sort(column, ListSortDirection.Descending);

        AssertListSort(table, "Name", ListSortDirection.Descending);
        Assert.Same(column, grid.SortedColumn);
        Assert.Equal(SortOrder.Descending, grid.SortOrder);
        Assert.Equal(SortOrder.Descending, column.HeaderCell.SortGlyphDirection);
    }

    // Scenario: A left click on an automatic column header sorts ascending, then toggles the direction on
    // subsequent clicks, keeping the glyph in sync. The click event is still raised.
    [WinFormsFact]
    public void DataGridView_OnColumnHeaderMouseClick_AutomaticColumn_TogglesSortDirection()
    {
        using SubDataGridView grid = new();
        AddColumnAndRows(grid, DataGridViewColumnSortMode.Automatic, "B", "C", "A");
        int clickCount = 0;
        grid.ColumnHeaderMouseClick += (sender, e) => clickCount++;

        grid.ClickColumnHeader(0, MouseButtons.Left);
        Assert.Equal(new[] { "A", "B", "C" }, GetColumnValues(grid, 0));
        Assert.Equal(SortOrder.Ascending, grid.SortOrder);
        Assert.Equal(SortOrder.Ascending, grid.Columns[0].HeaderCell.SortGlyphDirection);

        grid.ClickColumnHeader(0, MouseButtons.Left);
        Assert.Equal(new[] { "C", "B", "A" }, GetColumnValues(grid, 0));
        Assert.Equal(SortOrder.Descending, grid.SortOrder);
        Assert.Equal(SortOrder.Descending, grid.Columns[0].HeaderCell.SortGlyphDirection);

        grid.ClickColumnHeader(0, MouseButtons.Left);
        Assert.Equal(new[] { "A", "B", "C" }, GetColumnValues(grid, 0));
        Assert.Equal(SortOrder.Ascending, grid.SortOrder);
        Assert.Same(grid.Columns[0], grid.SortedColumn);
        Assert.Equal(3, clickCount);
    }

    // Scenario: Header clicks do not sort programmatic or non-sortable columns, right clicks, or unbound
    // automatic columns in virtual mode. The click event is still raised.
    [WinFormsTheory]
    [InlineData(DataGridViewColumnSortMode.Programmatic, MouseButtons.Left, false)]
    [InlineData(DataGridViewColumnSortMode.NotSortable, MouseButtons.Left, false)]
    [InlineData(DataGridViewColumnSortMode.Automatic, MouseButtons.Right, false)]
    [InlineData(DataGridViewColumnSortMode.Automatic, MouseButtons.Left, true)]
    public void DataGridView_OnColumnHeaderMouseClick_NonAutomaticSortHandling_DoesNotSort(
        DataGridViewColumnSortMode sortMode,
        MouseButtons button,
        bool virtualMode)
    {
        using SubDataGridView grid = new();
        AddColumnAndRows(grid, sortMode, "B", "C", "A");
        grid.VirtualMode = virtualMode;
        int sortedCount = 0;
        grid.Sorted += (sender, e) => sortedCount++;
        int clickCount = 0;
        grid.ColumnHeaderMouseClick += (sender, e) => clickCount++;

        grid.ClickColumnHeader(0, button);

        Assert.Equal(0, sortedCount);
        Assert.Equal(1, clickCount);
        if (!virtualMode)
        {
            // In virtual mode cell values come from CellValueNeeded, so only the sort state is checked.
            Assert.Equal(new[] { "B", "C", "A" }, GetColumnValues(grid, 0));
        }

        Assert.Null(grid.SortedColumn);
        Assert.Equal(SortOrder.None, grid.SortOrder);
        Assert.Equal(SortOrder.None, grid.Columns[0].HeaderCell.SortGlyphDirection);
    }

    // Scenario: The F3 sort command sorts the current cell's automatic column and toggles the direction, but
    // leaves programmatic and non-sortable columns unsorted.
    [WinFormsTheory]
    [InlineData(DataGridViewColumnSortMode.Automatic, true)]
    [InlineData(DataGridViewColumnSortMode.Programmatic, false)]
    [InlineData(DataGridViewColumnSortMode.NotSortable, false)]
    public void DataGridView_ProcessF3Key_SortsOnlyAutomaticColumns(DataGridViewColumnSortMode sortMode, bool expectSort)
    {
        using SubDataGridView grid = new();
        AddColumnAndRows(grid, sortMode, "B", "C", "A");
        grid.CurrentCell = grid[0, 0];

        Assert.Equal(expectSort, grid.ProcessF3Key(Keys.F3));
        Assert.Equal(expectSort ? new[] { "A", "B", "C" } : new[] { "B", "C", "A" }, GetColumnValues(grid, 0));
        Assert.Equal(expectSort ? SortOrder.Ascending : SortOrder.None, grid.SortOrder);

        if (expectSort)
        {
            Assert.True(grid.ProcessF3Key(Keys.F3));
            Assert.Equal(new[] { "C", "B", "A" }, GetColumnValues(grid, 0));
            Assert.Equal(SortOrder.Descending, grid.SortOrder);
            Assert.Equal(SortOrder.Descending, grid.Columns[0].HeaderCell.SortGlyphDirection);
        }
    }

    // Scenario: A programmatic column shows a glyph only when the caller sets one, and clearing the glyph on
    // the sorted column clears the grid's sorted column and order.
    [WinFormsFact]
    public void DataGridView_SortGlyphDirection_ProgrammaticSortedColumn_SyncsSortState()
    {
        using DataGridView grid = CreateGrid(DataGridViewColumnSortMode.Programmatic, "B", "A");
        grid.Sort(grid.Columns[0], ListSortDirection.Descending);
        DataGridViewColumnHeaderCell headerCell = grid.Columns[0].HeaderCell;

        headerCell.SortGlyphDirection = SortOrder.Ascending;
        Assert.Same(grid.Columns[0], grid.SortedColumn);
        Assert.Equal(SortOrder.Ascending, grid.SortOrder);

        headerCell.SortGlyphDirection = SortOrder.None;
        Assert.Null(grid.SortedColumn);
        Assert.Equal(SortOrder.None, grid.SortOrder);
        Assert.Equal(new[] { "B", "A" }, GetColumnValues(grid, 0));
    }

    // Scenario: A non-sortable column header cannot show an ascending or descending glyph, and a header cell
    // that is not in a grid cannot have its glyph set.
    [WinFormsTheory]
    [InlineData(SortOrder.Ascending)]
    [InlineData(SortOrder.Descending)]
    public void DataGridViewColumnHeaderCell_SortGlyphDirection_InvalidState_ThrowsInvalidOperationException(SortOrder value)
    {
        using DataGridView grid = CreateGrid(DataGridViewColumnSortMode.NotSortable, "B", "A");
        DataGridViewColumnHeaderCell headerCell = grid.Columns[0].HeaderCell;

        Assert.Throws<InvalidOperationException>(() => headerCell.SortGlyphDirection = value);
        Assert.Equal(SortOrder.None, headerCell.SortGlyphDirection);
        headerCell.SortGlyphDirection = SortOrder.None;
        Assert.Equal(SortOrder.None, headerCell.SortGlyphDirection);

        using DataGridViewColumnHeaderCell detachedCell = new();
        Assert.Throws<InvalidOperationException>(() => detachedCell.SortGlyphDirection = value);
    }

    // Scenario: Changing the sort mode of the sorted automatic column to programmatic or non-sortable clears its
    // glyph and the grid's sorted column, while the row order stays as sorted. The header cell is created up
    // front, as it is once the grid has been displayed.
    [WinFormsTheory]
    [InlineData(DataGridViewColumnSortMode.Programmatic)]
    [InlineData(DataGridViewColumnSortMode.NotSortable)]
    public void DataGridView_SortModeChanged_SortedAutomaticColumn_ClearsSortState(DataGridViewColumnSortMode newSortMode)
    {
        using DataGridView grid = CreateGrid(DataGridViewColumnSortMode.Automatic, "B", "C", "A");
        Assert.NotNull(grid.Columns[0].HeaderCell);
        grid.Sort(grid.Columns[0], ListSortDirection.Ascending);
        Assert.Equal(SortOrder.Ascending, grid.Columns[0].HeaderCell.SortGlyphDirection);

        grid.Columns[0].SortMode = newSortMode;

        Assert.Equal(SortOrder.None, grid.Columns[0].HeaderCell.SortGlyphDirection);
        Assert.Null(grid.SortedColumn);
        Assert.Equal(SortOrder.None, grid.SortOrder);
        Assert.Equal(new[] { "A", "B", "C" }, GetColumnValues(grid, 0));
    }

    // Scenario: the header painter receives the closest configured glyph color and falls
    // back to automatic color when all its overrides are cleared, even after a colored header.
    [WinFormsFact]
    public void DataGridView_SortGlyphColor_PaintingUsesClosestConfiguredStyle()
    {
        using DataGridView grid = CreateSortGlyphGrid();
        grid.Width = 360;
        grid.Columns.Add(new DataGridViewTextBoxColumn { Width = 150 });
        using Bitmap bitmap = new(grid.Width, grid.Height);
        DataGridViewColumnHeaderCell header = grid.Columns[1].HeaderCell;
        grid.Columns[0].HeaderCell.Style.SortGlyphColor = Color.Green;
        List<Color> paintedColors = [];
        grid.CellPainting += (_, e) =>
        {
            if (e.RowIndex == -1 && e.ColumnIndex >= 0)
            {
                Assert.NotNull(e.CellStyle);
                paintedColors.Add(e.CellStyle.SortGlyphColor);
            }
        };

        AssertPaintedColor(Color.Empty);
        grid.DefaultCellStyle.SortGlyphColor = Color.Orange;
        grid.ColumnHeadersDefaultCellStyle.SortGlyphColor = Color.Purple;
        header.Style.SortGlyphColor = Color.Fuchsia;
        AssertPaintedColor(Color.Fuchsia);
        header.Style.SortGlyphColor = Color.Empty;
        AssertPaintedColor(Color.Purple);
        grid.ColumnHeadersDefaultCellStyle.SortGlyphColor = Color.Empty;
        AssertPaintedColor(Color.Orange);
        grid.DefaultCellStyle.SortGlyphColor = Color.Empty;
        AssertPaintedColor(Color.Empty);

        void AssertPaintedColor(Color expected)
        {
            paintedColors.Clear();
            grid.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            Assert.Equal(new[] { Color.Green, expected }, paintedColors);
        }
    }

    // Scenario: a sorted header paints the automatic glyph color by default and
    // uses the configured color instead when dark grid theming is active.
    [WinFormsFact]
    public void DataGridView_SortGlyphColor_RenderingUsesColorForActiveMode()
    {
        using DataGridView grid = CreateSortGlyphGrid();
        using Bitmap unsorted = new(grid.Width, grid.Height, PixelFormat.Format24bppRgb);
        using Bitmap automatic = new(grid.Width, grid.Height, PixelFormat.Format24bppRgb);
        using Bitmap configured = new(grid.Width, grid.Height, PixelFormat.Format24bppRgb);
        Rectangle bounds = new(Point.Empty, grid.Size);
        DataGridViewColumnHeaderCell header = grid.Columns[0].HeaderCell;
        grid.DrawToBitmap(unsorted, bounds);
        Rectangle headerBounds = grid.GetCellDisplayRectangle(columnIndex: 0, rowIndex: -1, cutOverflow: true);

        header.SortGlyphDirection = SortOrder.Ascending;
        grid.DrawToBitmap(automatic, bounds);
        header.Style.SortGlyphColor = Color.Fuchsia;
        grid.DrawToBitmap(configured, bounds);

        bool useDarkGlyph = Application.IsDarkModeEnabled && LocalAppContextSwitches.DataGridViewDarkModeTheming;
        (Color dark, Color light) = header.GetContrastedColors(grid.ColumnHeadersDefaultCellStyle.BackColor);
        int glyphPixels = 0;
        for (int y = headerBounds.Top; y < headerBounds.Bottom; y++)
        {
            for (int x = headerBounds.Left; x < headerBounds.Right; x++)
            {
                int baseline = unsorted.GetPixel(x, y).ToArgb();
                int automaticPixel = automatic.GetPixel(x, y).ToArgb();
                int configuredPixel = configured.GetPixel(x, y).ToArgb();
                if (baseline == automaticPixel)
                {
                    Assert.Equal(baseline, configuredPixel);
                    continue;
                }

                glyphPixels++;
                if (useDarkGlyph)
                {
                    Assert.Equal(Color.White.ToArgb(), automaticPixel);
                    Assert.Equal(Color.Fuchsia.ToArgb(), configuredPixel);
                }
                else
                {
                    Assert.True(automaticPixel == dark.ToArgb() || automaticPixel == light.ToArgb());
                    Assert.Equal(automaticPixel, configuredPixel);
                }
            }
        }

        Assert.True(glyphPixels > 0, "The sorted header should paint a glyph.");
    }

    private static DataGridView CreateSortGlyphGrid()
    {
        DataGridView grid = new()
        {
            AllowUserToAddRows = false,
            BorderStyle = BorderStyle.None,
            ColumnHeadersHeight = 40,
            EnableHeadersVisualStyles = false,
            RowHeadersVisible = false,
            Size = new Size(200, 80),
        };
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.Silver;
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = string.Empty,
            SortMode = DataGridViewColumnSortMode.Programmatic,
            Width = 150,
        });

        return grid;
    }

    private static DataGridView CreateGrid(DataGridViewColumnSortMode sortMode, params string[] values)
    {
        DataGridView grid = new();
        AddColumnAndRows(grid, sortMode, values);
        return grid;
    }

    private static void AddColumnAndRows(DataGridView grid, DataGridViewColumnSortMode sortMode, params string[] values)
    {
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Value", SortMode = sortMode });
        foreach (string value in values)
        {
            grid.Rows.Add(value);
        }
    }

    private static DataGridView CreateBoundGrid() => new() { BindingContext = new BindingContext() };

    private static DataTable CreateTable(params string[] names)
    {
        DataTable table = new();
        table.Columns.Add("Name", typeof(string));
        table.Columns.Add("Rank", typeof(int));
        for (int i = 0; i < names.Length; i++)
        {
            table.Rows.Add(names[i], i);
        }

        return table;
    }

    private static void AssertListSort(DataTable table, string propertyName, ListSortDirection direction)
    {
        IBindingList list = table.DefaultView;
        Assert.True(list.IsSorted);
        Assert.Equal(propertyName, list.SortProperty!.Name);
        Assert.Equal(direction, list.SortDirection);
    }

    private static object?[] GetColumnValues(DataGridView grid, int columnIndex) =>
        grid.Rows.Cast<DataGridViewRow>()
            .Where(row => !row.IsNewRow)
            .Select(row => row.Cells[columnIndex].Value)
            .ToArray();

    private sealed class SubDataGridView : DataGridView
    {
        public void ClickColumnHeader(int columnIndex, MouseButtons button) =>
            OnColumnHeaderMouseClick(new DataGridViewCellMouseEventArgs(
                columnIndex,
                rowIndex: -1,
                localX: 0,
                localY: 0,
                new MouseEventArgs(button, clicks: 1, x: 0, y: 0, delta: 0)));

        public new bool ProcessF3Key(Keys keyData) => base.ProcessF3Key(keyData);
    }

    private sealed class NonComparable(string text)
    {
        public override string ToString() => text;
    }

    private sealed class RankComparer : IComparer
    {
        public int CallCount { get; private set; }

        public int Compare(object? x, object? y)
        {
            CallCount++;
            int rank1 = (int)((DataGridViewRow)x!).Cells["Rank"].Value!;
            int rank2 = (int)((DataGridViewRow)y!).Cells["Rank"].Value!;
            return rank1.CompareTo(rank2);
        }
    }

    private sealed class SortItem
    {
        public string? Name { get; set; }
    }
}
