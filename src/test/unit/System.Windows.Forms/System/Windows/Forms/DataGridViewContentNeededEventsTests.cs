// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;

namespace System.Windows.Forms.Tests;

public class DataGridViewContentNeededEventsTests
{
    [WinFormsTheory]
    [InlineData(0, 0)]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    public void DataGridView_CellToolTipTextNeeded_VirtualMode_SuppliesLazyTextForEachRequest(int columnIndex, int rowIndex)
    {
        // In virtual mode a cell's tool tip is requested from CellToolTipTextNeeded only when it is
        // read, on every read, with the cell's own indices and its stored text as the starting value.
        using DataGridView grid = CreateVirtualGrid();
        DataGridViewCell cell = grid.Rows[rowIndex].Cells[columnIndex];

        List<(int Column, int Row, string? Initial)> requests = [];
        grid.CellToolTipTextNeeded += (sender, e) =>
        {
            Assert.Same(grid, sender);
            requests.Add((e.ColumnIndex, e.RowIndex, e.ToolTipText));
            e.ToolTipText = $"Lazy {requests.Count}";
        };

        cell.ToolTipText = "Stored";
        Assert.Empty(requests);

        Assert.Equal("Lazy 1", cell.ToolTipText);
        Assert.Equal("Lazy 2", cell.ToolTipText);
        requests.Should().Equal((columnIndex, rowIndex, "Stored"), (columnIndex, rowIndex, "Stored"));
    }

    [WinFormsFact]
    public void DataGridView_CellToolTipTextNeeded_HeaderCells_CarryHeaderIndices()
    {
        // Header cells request their tool tips too: a column header uses row -1, a row header
        // uses column -1 and the top-left header uses -1 for both.
        using DataGridView grid = CreateVirtualGrid();

        List<(int Column, int Row)> requests = [];
        grid.CellToolTipTextNeeded += (sender, e) =>
        {
            requests.Add((e.ColumnIndex, e.RowIndex));
            e.ToolTipText = $"{e.ColumnIndex},{e.RowIndex}";
        };

        Assert.Equal("2,-1", grid.Columns[2].HeaderCell.ToolTipText);
        Assert.Equal("-1,3", grid.Rows[3].HeaderCell.ToolTipText);
        Assert.Equal("-1,-1", grid.TopLeftHeaderCell.ToolTipText);

        requests.Should().Equal((2, -1), (-1, 3), (-1, -1));
    }

    [WinFormsFact]
    public void DataGridView_CellToolTipTextNeeded_DataBound_SuppliesTextWithBoundCellIndices()
    {
        // A data-bound grid that is not in virtual mode also requests tool tips lazily.
        using DataGridView grid = CreateBoundGrid();
        DataGridViewCell cell = grid.Rows[2].Cells[1];

        int callCount = 0;
        grid.CellToolTipTextNeeded += (sender, e) =>
        {
            callCount++;
            Assert.Equal(1, e.ColumnIndex);
            Assert.Equal(2, e.RowIndex);
            Assert.Equal(string.Empty, e.ToolTipText);
            e.ToolTipText = "Bound tip";
        };

        Assert.Equal("Bound tip", cell.ToolTipText);
        Assert.Equal(1, callCount);
    }

    [WinFormsFact]
    public void DataGridView_ContentNeededEvents_UnboundNonVirtualGrid_AreNotRaised()
    {
        // An unbound grid outside virtual mode stores tool tips, error text and menus itself and
        // never raises the content needed events.
        using ContextMenuStrip cellMenu = new();
        using ContextMenuStrip rowMenu = new();
        using DataGridView grid = new() { AllowUserToAddRows = false, ColumnCount = 3, RowCount = 4 };
        DataGridViewCell cell = grid.Rows[2].Cells[1];
        cell.ToolTipText = "Stored tip";
        cell.ErrorText = "Stored error";
        cell.ContextMenuStrip = cellMenu;
        grid.Rows[2].ErrorText = "Stored row error";
        grid.Rows[2].ContextMenuStrip = rowMenu;

        int callCount = 0;
        grid.CellToolTipTextNeeded += (sender, e) => callCount++;
        grid.CellErrorTextNeeded += (sender, e) => callCount++;
        grid.CellContextMenuStripNeeded += (sender, e) => callCount++;
        grid.RowErrorTextNeeded += (sender, e) => callCount++;
        grid.RowContextMenuStripNeeded += (sender, e) => callCount++;

        Assert.Equal("Stored tip", cell.ToolTipText);
        Assert.Equal("Stored error", cell.ErrorText);
        Assert.Same(cellMenu, cell.ContextMenuStrip);
        Assert.Equal("Stored row error", grid.Rows[2].ErrorText);
        Assert.Same(rowMenu, grid.Rows[2].ContextMenuStrip);
        Assert.Equal(0, callCount);
    }

    [WinFormsFact]
    public void DataGridView_CellErrorTextNeeded_DataBound_StartsFromDataErrorInfo()
    {
        // For a data-bound cell the starting error text comes from the bound item's
        // IDataErrorInfo column error and the handler can replace it.
        using DataGridView grid = CreateBoundGrid();
        DataGridViewCell cell = grid.Rows[2].Cells[1];
        string propertyName = grid.Columns[1].DataPropertyName;

        Assert.Equal($"{propertyName} error 2", cell.ErrorText);

        int callCount = 0;
        grid.CellErrorTextNeeded += (sender, e) =>
        {
            callCount++;
            Assert.Equal(1, e.ColumnIndex);
            Assert.Equal(2, e.RowIndex);
            Assert.Equal($"{propertyName} error 2", e.ErrorText);
            e.ErrorText = "Replaced";
        };

        Assert.Equal("Replaced", cell.ErrorText);
        Assert.Equal(1, callCount);
    }

    [WinFormsFact]
    public void DataGridView_RowErrorTextNeeded_DataBound_StartsFromDataErrorInfo()
    {
        // For a data-bound row the starting error text comes from the bound item's
        // IDataErrorInfo.Error and the handler can replace it.
        using DataGridView grid = CreateBoundGrid();

        Assert.Equal("Row error 3", grid.Rows[3].ErrorText);

        int callCount = 0;
        grid.RowErrorTextNeeded += (sender, e) =>
        {
            callCount++;
            Assert.Equal(3, e.RowIndex);
            Assert.Equal("Row error 3", e.ErrorText);
            e.ErrorText = "Replaced";
        };

        Assert.Equal("Replaced", grid.Rows[3].ErrorText);
        Assert.Equal(1, callCount);
    }

    [WinFormsFact]
    public void DataGridView_ErrorTextNeeded_HeaderCells_UseRowEventOrNone()
    {
        // Header cells never raise CellErrorTextNeeded: a row header's error text comes from its
        // row through RowErrorTextNeeded, and a column header has no error text callback.
        using DataGridView grid = CreateVirtualGrid();
        grid.Columns[2].HeaderCell.ErrorText = "Column header error";

        int cellCallCount = 0;
        List<int> rowRequests = [];
        grid.CellErrorTextNeeded += (sender, e) => cellCallCount++;
        grid.RowErrorTextNeeded += (sender, e) =>
        {
            rowRequests.Add(e.RowIndex);
            e.ErrorText = $"Row {e.RowIndex}";
        };

        Assert.Equal("Column header error", grid.Columns[2].HeaderCell.ErrorText);
        Assert.Equal("Row 3", grid.Rows[3].HeaderCell.ErrorText);
        Assert.Equal(0, cellCallCount);
        rowRequests.Should().Equal(3);
    }

    [WinFormsFact]
    public void DataGridView_CellErrorTextNeeded_VirtualMode_CarriesCellIndices()
    {
        // In virtual mode each cell's error text is requested with that cell's indices.
        using DataGridView grid = CreateVirtualGrid();

        List<(int Column, int Row)> requests = [];
        grid.CellErrorTextNeeded += (sender, e) =>
        {
            requests.Add((e.ColumnIndex, e.RowIndex));
            e.ErrorText = $"{e.ColumnIndex},{e.RowIndex}";
        };

        Assert.Equal("2,3", grid.Rows[3].Cells[2].ErrorText);
        Assert.Equal("0,1", grid.Rows[1].Cells[0].ErrorText);

        requests.Should().Equal((2, 3), (0, 1));
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DataGridView_ContextMenuStripNeeded_CarriesCellAndRowIndices(bool dataBound)
    {
        // In virtual mode and when data-bound, cell, header and row context menus are requested
        // with the indices of the element being queried and start from the stored menu.
        using ContextMenuStrip stored = new();
        using ContextMenuStrip cellMenu = new();
        using ContextMenuStrip rowMenu = new();
        using DataGridView grid = dataBound ? CreateBoundGrid() : CreateVirtualGrid();
        grid.Rows[2].Cells[1].ContextMenuStrip = stored;
        grid.Rows[3].ContextMenuStrip = stored;

        List<(int Column, int Row, ContextMenuStrip? Initial)> cellRequests = [];
        List<(int Row, ContextMenuStrip? Initial)> rowRequests = [];
        grid.CellContextMenuStripNeeded += (sender, e) =>
        {
            cellRequests.Add((e.ColumnIndex, e.RowIndex, e.ContextMenuStrip));
            e.ContextMenuStrip = cellMenu;
        };
        grid.RowContextMenuStripNeeded += (sender, e) =>
        {
            rowRequests.Add((e.RowIndex, e.ContextMenuStrip));
            e.ContextMenuStrip = rowMenu;
        };

        Assert.Same(cellMenu, grid.Rows[2].Cells[1].ContextMenuStrip);
        Assert.Same(cellMenu, grid.Columns[1].HeaderCell.ContextMenuStrip);
        Assert.Same(cellMenu, grid.Rows[3].HeaderCell.ContextMenuStrip);
        Assert.Same(rowMenu, grid.Rows[3].ContextMenuStrip);

        cellRequests.Should().Equal((1, 2, stored), (1, -1, null), (-1, 3, null));
        rowRequests.Should().Equal((3, stored));
    }

    private static DataGridView CreateVirtualGrid() => new()
    {
        AllowUserToAddRows = false,
        VirtualMode = true,
        ColumnCount = 3,
        RowCount = 4
    };

    private static DataGridView CreateBoundGrid()
    {
        DataGridView grid = new()
        {
            AllowUserToAddRows = false,
            BindingContext = new BindingContext(),
            DataSource = new BindingList<ErrorInfoItem>([new(0), new(1), new(2), new(3)])
        };

        Assert.Equal(2, grid.ColumnCount);
        Assert.Equal(4, grid.RowCount);
        return grid;
    }

    private sealed class ErrorInfoItem : IDataErrorInfo
    {
        public ErrorInfoItem(int id)
        {
            Id = id;
            Name = $"Name {id}";
        }

        public int Id { get; set; }

        public string Name { get; set; }

        string IDataErrorInfo.Error => $"Row error {Id}";

        string IDataErrorInfo.this[string columnName] => $"{columnName} error {Id}";
    }
}
