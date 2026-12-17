// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

public class DataGridViewHitTestTests
{
    // Fixed geometry used by the default grid: no border, a 50 pixel row header column,
    // a 30 pixel column header row, three 60 pixel columns and four 25 pixel rows.
    // Columns start at x = 50, 110 and 170; rows start at y = 30, 55, 80 and 105.
    private const int RowHeadersWidth = 50;
    private const int ColumnHeadersHeight = 30;
    private const int ColumnWidth = 60;
    private const int RowHeight = 25;

    [WinFormsTheory]
    [InlineData(50, 30, 0, 0, 50, 30)]
    [InlineData(55, 35, 0, 0, 50, 30)]
    [InlineData(109, 54, 0, 0, 50, 30)]
    [InlineData(110, 55, 1, 1, 110, 55)]
    [InlineData(125, 80, 1, 2, 110, 80)]
    [InlineData(229, 129, 2, 3, 170, 105)]
    public void DataGridView_HitTest_PointInDataArea_ReturnsCell(int x, int y, int expectedColumn, int expectedRow, int expectedColumnX, int expectedRowY)
    {
        // A point inside the data area identifies the cell under it, including the first and last
        // pixel of a cell, and reports the left edge of its column and the top edge of its row.
        using HitTestDataGridView grid = CreateGrid();

        DataGridView.HitTestInfo info = grid.HitTest(x, y);

        Assert.Equal(DataGridViewHitTestType.Cell, info.Type);
        Assert.Equal(expectedColumn, info.ColumnIndex);
        Assert.Equal(expectedRow, info.RowIndex);
        Assert.Equal(expectedColumnX, info.ColumnX);
        Assert.Equal(expectedRowY, info.RowY);
    }

    [WinFormsTheory]
    [InlineData(80, 10, 0, 50)]
    [InlineData(110, 0, 1, 110)]
    [InlineData(200, 29, 2, 170)]
    public void DataGridView_HitTest_PointInColumnHeaders_ReturnsColumnHeader(int x, int y, int expectedColumn, int expectedColumnX)
    {
        // A point in the column header row identifies the column, has no row and reports the
        // header row's top edge.
        using HitTestDataGridView grid = CreateGrid();

        DataGridView.HitTestInfo info = grid.HitTest(x, y);

        Assert.Equal(DataGridViewHitTestType.ColumnHeader, info.Type);
        Assert.Equal(expectedColumn, info.ColumnIndex);
        Assert.Equal(-1, info.RowIndex);
        Assert.Equal(expectedColumnX, info.ColumnX);
        Assert.Equal(0, info.RowY);
    }

    [WinFormsTheory]
    [InlineData(0, 30, 0, 30)]
    [InlineData(20, 60, 1, 55)]
    [InlineData(49, 129, 3, 105)]
    public void DataGridView_HitTest_PointInRowHeaders_ReturnsRowHeader(int x, int y, int expectedRow, int expectedRowY)
    {
        // A point in the row header column identifies the row, has no column and reports the
        // header column's left edge.
        using HitTestDataGridView grid = CreateGrid();

        DataGridView.HitTestInfo info = grid.HitTest(x, y);

        Assert.Equal(DataGridViewHitTestType.RowHeader, info.Type);
        Assert.Equal(-1, info.ColumnIndex);
        Assert.Equal(expectedRow, info.RowIndex);
        Assert.Equal(0, info.ColumnX);
        Assert.Equal(expectedRowY, info.RowY);
    }

    [WinFormsTheory]
    [InlineData(0, 0)]
    [InlineData(25, 15)]
    [InlineData(49, 29)]
    public void DataGridView_HitTest_PointInTopLeftHeader_ReturnsTopLeftHeader(int x, int y)
    {
        // The corner where the header row and header column meet is the top-left header and is
        // not associated with any row or column.
        using HitTestDataGridView grid = CreateGrid();

        DataGridView.HitTestInfo info = grid.HitTest(x, y);

        Assert.Equal(DataGridViewHitTestType.TopLeftHeader, info.Type);
        Assert.Equal(-1, info.ColumnIndex);
        Assert.Equal(-1, info.RowIndex);
        Assert.Equal(0, info.ColumnX);
        Assert.Equal(0, info.RowY);
    }

    [WinFormsTheory]
    [InlineData(230, 10)]
    [InlineData(300, 60)]
    [InlineData(80, 130)]
    [InlineData(20, 200)]
    [InlineData(-1, 60)]
    [InlineData(80, -1)]
    [InlineData(400, 60)]
    [InlineData(80, 300)]
    public void DataGridView_HitTest_PointOutsideAnyElement_ReturnsNowhere(int x, int y)
    {
        // Points to the right of the last column, below the last row, or outside the client area
        // do not hit any grid element and compare equal to HitTestInfo.Nowhere.
        using HitTestDataGridView grid = CreateGrid();

        DataGridView.HitTestInfo info = grid.HitTest(x, y);

        Assert.Equal(DataGridViewHitTestType.None, info.Type);
        Assert.Equal(-1, info.ColumnIndex);
        Assert.Equal(-1, info.RowIndex);
        Assert.Equal(-1, info.ColumnX);
        Assert.Equal(-1, info.RowY);
        Assert.Equal(DataGridView.HitTestInfo.Nowhere, info);
    }

    [WinFormsFact]
    public void DataGridView_HitTest_PointOnScrollBars_ReturnsScrollBarTypes()
    {
        // When content overflows, points on the visible scroll bars report the scroll bar type
        // without row or column information instead of the cell painted beneath them.
        using HitTestDataGridView grid = CreateGrid(columnCount: 10, rowCount: 20, size: new Size(200, 150));

        Rectangle horizontal = grid.HorizontalScrollBarAccessor.Bounds;
        Rectangle vertical = grid.VerticalScrollBarAccessor.Bounds;
        Assert.True(grid.HorizontalScrollBarAccessor.Visible);
        Assert.True(grid.VerticalScrollBarAccessor.Visible);

        DataGridView.HitTestInfo info = grid.HitTest(horizontal.X + (horizontal.Width / 2), horizontal.Y + (horizontal.Height / 2));
        Assert.Equal(DataGridViewHitTestType.HorizontalScrollBar, info.Type);
        Assert.Equal(-1, info.ColumnIndex);
        Assert.Equal(-1, info.RowIndex);

        info = grid.HitTest(vertical.X + (vertical.Width / 2), vertical.Y + (vertical.Height / 2));
        Assert.Equal(DataGridViewHitTestType.VerticalScrollBar, info.Type);
        Assert.Equal(-1, info.ColumnIndex);
        Assert.Equal(-1, info.RowIndex);

        // A point just above the horizontal scroll bar is still a cell.
        info = grid.HitTest(horizontal.X + (horizontal.Width / 2), horizontal.Y - 1);
        Assert.Equal(DataGridViewHitTestType.Cell, info.Type);
    }

    [WinFormsFact]
    public void DataGridView_HitTest_ScrollBarsDisabled_ReturnsCellAtScrollBarLocation()
    {
        // With ScrollBars set to None the same overflowing grid has no scroll bars, so the
        // bottom-right area of the grid hit-tests as cells.
        using HitTestDataGridView grid = CreateGrid(columnCount: 10, rowCount: 20, size: new Size(200, 150), scrollBars: ScrollBars.None);

        Assert.False(grid.HorizontalScrollBarAccessor.Visible);
        Assert.False(grid.VerticalScrollBarAccessor.Visible);

        DataGridView.HitTestInfo info = grid.HitTest(195, 145);

        Assert.Equal(DataGridViewHitTestType.Cell, info.Type);
        Assert.Equal(2, info.ColumnIndex);
        Assert.Equal(4, info.RowIndex);
        Assert.Equal(170, info.ColumnX);
        Assert.Equal(130, info.RowY);
    }

    [WinFormsFact]
    public void DataGridView_HitTest_HiddenColumnAndRow_SkipsHiddenBands()
    {
        // Hidden columns and rows take no space, so the band that follows them occupies their
        // location and the hit-test reports that band's own index.
        using HitTestDataGridView grid = CreateGrid(configure: g =>
        {
            g.Columns[1].Visible = false;
            g.Rows[1].Visible = false;
        });

        DataGridView.HitTestInfo info = grid.HitTest(125, 60);
        Assert.Equal(DataGridViewHitTestType.Cell, info.Type);
        Assert.Equal(2, info.ColumnIndex);
        Assert.Equal(2, info.RowIndex);
        Assert.Equal(110, info.ColumnX);
        Assert.Equal(55, info.RowY);

        info = grid.HitTest(125, 10);
        Assert.Equal(DataGridViewHitTestType.ColumnHeader, info.Type);
        Assert.Equal(2, info.ColumnIndex);

        info = grid.HitTest(10, 60);
        Assert.Equal(DataGridViewHitTestType.RowHeader, info.Type);
        Assert.Equal(2, info.RowIndex);

        // The space freed at the end is now outside any column or row.
        Assert.Equal(DataGridViewHitTestType.None, grid.HitTest(175, 60).Type);
        Assert.Equal(DataGridViewHitTestType.None, grid.HitTest(80, 110).Type);
    }

    [WinFormsFact]
    public void DataGridView_HitTest_ReorderedColumns_FollowsDisplayOrder()
    {
        // Columns are laid out by DisplayIndex, so after moving the last column to the front a hit
        // in the first visual column reports that column's collection index.
        using HitTestDataGridView grid = CreateGrid(configure: g => g.Columns[2].DisplayIndex = 0);

        DataGridView.HitTestInfo info = grid.HitTest(55, 35);
        Assert.Equal(DataGridViewHitTestType.Cell, info.Type);
        Assert.Equal(2, info.ColumnIndex);
        Assert.Equal(0, info.RowIndex);
        Assert.Equal(50, info.ColumnX);

        info = grid.HitTest(55, 10);
        Assert.Equal(DataGridViewHitTestType.ColumnHeader, info.Type);
        Assert.Equal(2, info.ColumnIndex);
        Assert.Equal(50, info.ColumnX);

        info = grid.HitTest(115, 35);
        Assert.Equal(0, info.ColumnIndex);
        Assert.Equal(110, info.ColumnX);
    }

    [WinFormsFact]
    public void DataGridView_HitTest_HeadersHidden_DataAreaStartsAfterSingleBorder()
    {
        // Without header row and header column there is no header hit area; the data area starts
        // one pixel in to leave room for the single cell border, so the origin hits nothing.
        using HitTestDataGridView grid = CreateGrid(configure: g =>
        {
            g.ColumnHeadersVisible = false;
            g.RowHeadersVisible = false;
        });

        Assert.Equal(DataGridViewHitTestType.None, grid.HitTest(0, 0).Type);

        DataGridView.HitTestInfo info = grid.HitTest(1, 1);
        Assert.Equal(DataGridViewHitTestType.Cell, info.Type);
        Assert.Equal(0, info.ColumnIndex);
        Assert.Equal(0, info.RowIndex);
        Assert.Equal(1, info.ColumnX);
        Assert.Equal(1, info.RowY);

        info = grid.HitTest(65, 30);
        Assert.Equal(DataGridViewHitTestType.Cell, info.Type);
        Assert.Equal(1, info.ColumnIndex);
        Assert.Equal(1, info.RowIndex);
        Assert.Equal(61, info.ColumnX);
        Assert.Equal(26, info.RowY);
    }

    [WinFormsFact]
    public void DataGridView_HitTest_RightToLeft_MirrorsColumnsAndRowHeaders()
    {
        // In right-to-left layout the row header column and the first data column are on the
        // right, and ColumnX reports the column's leading (right) edge.
        using HitTestDataGridView grid = CreateGrid(configure: g => g.RightToLeft = RightToLeft.Yes);

        DataGridView.HitTestInfo info = grid.HitTest(380, 10);
        Assert.Equal(DataGridViewHitTestType.TopLeftHeader, info.Type);
        Assert.Equal(399, info.ColumnX);
        Assert.Equal(0, info.RowY);

        info = grid.HitTest(380, 60);
        Assert.Equal(DataGridViewHitTestType.RowHeader, info.Type);
        Assert.Equal(1, info.RowIndex);
        Assert.Equal(-1, info.ColumnIndex);
        Assert.Equal(399, info.ColumnX);
        Assert.Equal(55, info.RowY);

        info = grid.HitTest(300, 60);
        Assert.Equal(DataGridViewHitTestType.Cell, info.Type);
        Assert.Equal(0, info.ColumnIndex);
        Assert.Equal(1, info.RowIndex);
        Assert.Equal(349, info.ColumnX);
        Assert.Equal(55, info.RowY);

        info = grid.HitTest(200, 10);
        Assert.Equal(DataGridViewHitTestType.ColumnHeader, info.Type);
        Assert.Equal(2, info.ColumnIndex);
        Assert.Equal(229, info.ColumnX);

        // The left side of the grid is beyond the last column.
        Assert.Equal(DataGridViewHitTestType.None, grid.HitTest(100, 60).Type);
    }

    [WinFormsFact]
    public void DataGridView_HitTest_PointFromParentOrScreenCoordinates_RequiresClientTranslation()
    {
        // HitTest takes client coordinates. A point expressed in parent or screen coordinates must
        // be translated with PointToClient to hit the intended cell; used untranslated it hits a
        // different cell.
        using Control parent = new() { Size = new Size(600, 500) };
        using HitTestDataGridView grid = CreateGrid(configure: g =>
        {
            g.Location = new Point(100, 50);
            parent.Controls.Add(g);
        });
        Assert.NotEqual(IntPtr.Zero, parent.Handle);

        Point clientPoint = new(55, 35);
        Point parentPoint = new(clientPoint.X + 100, clientPoint.Y + 50);
        Point screenPoint = parent.PointToScreen(parentPoint);

        Assert.Equal(screenPoint, grid.PointToScreen(clientPoint));

        DataGridView.HitTestInfo expected = grid.HitTest(clientPoint.X, clientPoint.Y);
        Assert.Equal(DataGridViewHitTestType.Cell, expected.Type);
        Assert.Equal(0, expected.ColumnIndex);
        Assert.Equal(0, expected.RowIndex);

        Point translated = grid.PointToClient(screenPoint);
        Assert.Equal(clientPoint, translated);
        Assert.Equal(expected, grid.HitTest(translated.X, translated.Y));

        DataGridView.HitTestInfo untranslated = grid.HitTest(parentPoint.X, parentPoint.Y);
        Assert.Equal(DataGridViewHitTestType.Cell, untranslated.Type);
        Assert.Equal(1, untranslated.ColumnIndex);
        Assert.Equal(2, untranslated.RowIndex);
        Assert.NotEqual(expected, untranslated);
    }

    [WinFormsFact]
    public void DataGridView_HitTestInfo_EqualityAndText_ReflectTypeRowAndColumn()
    {
        // Results for the same element are equal and hash alike even when hit at different
        // pixels; results for different elements differ; ToString reports type, column and row.
        using HitTestDataGridView grid = CreateGrid();

        DataGridView.HitTestInfo first = grid.HitTest(115, 85);
        DataGridView.HitTestInfo second = grid.HitTest(160, 100);
        DataGridView.HitTestInfo header = grid.HitTest(115, 10);
        DataGridView.HitTestInfo sameColumnOtherRow = grid.HitTest(115, 110);
        DataGridView.HitTestInfo sameRowOtherColumn = grid.HitTest(175, 85);
        DataGridView.HitTestInfo topLeft = grid.HitTest(10, 10);

        Assert.NotSame(first, second);
        Assert.True(first.Equals(second));
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.False(first.Equals(header));
        Assert.False(first.Equals(sameColumnOtherRow));
        Assert.False(first.Equals(sameRowOtherColumn));

        // The top-left header and Nowhere share row and column -1 and differ only by type.
        Assert.False(topLeft.Equals(DataGridView.HitTestInfo.Nowhere));
        Assert.False(first.Equals(null));
        Assert.False(first.Equals(new object()));
        Assert.Equal("{ Type:Cell, Column:1, Row:2 }", first.ToString());
        Assert.Equal("{ Type:ColumnHeader, Column:1, Row:-1 }", header.ToString());
        Assert.Equal("{ Type:None, Column:-1, Row:-1 }", DataGridView.HitTestInfo.Nowhere.ToString());
    }

    [WinFormsFact]
    public void DataGridView_HitTest_ResultIndices_SelectElementsWhoseNeededCallbacksCarrySameIndices()
    {
        // The indices returned by HitTest address the cell, header cell and row under the point,
        // and the lazy content callbacks raised for those elements in virtual mode carry the same
        // indices.
        using ContextMenuStrip cellMenu = new();
        using ContextMenuStrip rowMenu = new();
        using HitTestDataGridView grid = CreateGrid(configure: g => g.VirtualMode = true);

        List<(int Column, int Row)> toolTipRequests = [];
        List<(int Column, int Row)> errorRequests = [];
        List<(int Column, int Row)> menuRequests = [];
        List<int> rowMenuRequests = [];
        grid.CellToolTipTextNeeded += (sender, e) =>
        {
            toolTipRequests.Add((e.ColumnIndex, e.RowIndex));
            e.ToolTipText = $"Tip {e.ColumnIndex},{e.RowIndex}";
        };
        grid.CellErrorTextNeeded += (sender, e) =>
        {
            errorRequests.Add((e.ColumnIndex, e.RowIndex));
            e.ErrorText = $"Error {e.ColumnIndex},{e.RowIndex}";
        };
        grid.CellContextMenuStripNeeded += (sender, e) =>
        {
            menuRequests.Add((e.ColumnIndex, e.RowIndex));
            e.ContextMenuStrip = cellMenu;
        };
        grid.RowContextMenuStripNeeded += (sender, e) =>
        {
            rowMenuRequests.Add(e.RowIndex);
            e.ContextMenuStrip = rowMenu;
        };

        DataGridView.HitTestInfo cellInfo = grid.HitTest(200, 120);
        Assert.Equal(DataGridViewHitTestType.Cell, cellInfo.Type);
        DataGridViewCell cell = grid.Rows[cellInfo.RowIndex].Cells[cellInfo.ColumnIndex];
        Assert.Equal("Tip 2,3", cell.ToolTipText);
        Assert.Equal("Error 2,3", cell.ErrorText);
        Assert.Same(cellMenu, cell.ContextMenuStrip);

        DataGridView.HitTestInfo columnHeaderInfo = grid.HitTest(120, 10);
        Assert.Equal(DataGridViewHitTestType.ColumnHeader, columnHeaderInfo.Type);
        Assert.Equal("Tip 1,-1", grid.Columns[columnHeaderInfo.ColumnIndex].HeaderCell.ToolTipText);

        DataGridView.HitTestInfo rowHeaderInfo = grid.HitTest(10, 60);
        Assert.Equal(DataGridViewHitTestType.RowHeader, rowHeaderInfo.Type);
        DataGridViewRow row = grid.Rows[rowHeaderInfo.RowIndex];
        Assert.Same(cellMenu, row.HeaderCell.ContextMenuStrip);
        Assert.Same(rowMenu, row.ContextMenuStrip);

        toolTipRequests.Should().Equal((2, 3), (1, -1));
        errorRequests.Should().Equal((2, 3));
        menuRequests.Should().Equal((2, 3), (-1, 1));
        rowMenuRequests.Should().Equal(1);
    }

    private static HitTestDataGridView CreateGrid(
        int columnCount = 3,
        int rowCount = 4,
        Size? size = null,
        ScrollBars scrollBars = ScrollBars.Both,
        Action<HitTestDataGridView>? configure = null)
    {
        HitTestDataGridView grid = new()
        {
            BorderStyle = BorderStyle.None,
            Size = size ?? new Size(400, 300),
            ScrollBars = scrollBars,
            AllowUserToAddRows = false,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing,
            ColumnHeadersHeight = ColumnHeadersHeight,
            RowHeadersWidth = RowHeadersWidth,
            ColumnCount = columnCount,
            RowCount = rowCount
        };

        foreach (DataGridViewColumn column in grid.Columns)
        {
            column.Width = ColumnWidth;
        }

        foreach (DataGridViewRow row in grid.Rows)
        {
            row.Height = RowHeight;
        }

        configure?.Invoke(grid);

        // The grid has no visible top-level parent, so creating the handle lays it out without
        // showing any window.
        Assert.NotEqual(IntPtr.Zero, grid.Handle);
        return grid;
    }

    private sealed class HitTestDataGridView : DataGridView
    {
        public ScrollBar HorizontalScrollBarAccessor => HorizontalScrollBar;

        public ScrollBar VerticalScrollBarAccessor => VerticalScrollBar;
    }
}
