// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.Windows.Forms.Tests;

public class DataGridViewVirtualModeTests
{
    // Scenario: in virtual mode the grid asks the application for every cell value through CellValueNeeded,
    // passing the cell's column and row, and always reflects the application's current data.
    [WinFormsFact]
    public void DataGridView_VirtualMode_CellValueNeeded_ReadsApplicationStore()
    {
        using DataGridView grid = CreateVirtualGrid(allowUserToAddRows: false);
        VirtualStore store = new(grid, ["A0", "B0"], ["A1", "B1"], ["A2", "B2"]);
        grid.RowCount = 3;
        store.Events.Clear();

        Assert.Equal("A0", grid[0, 0].Value);
        Assert.Equal("B2", grid[1, 2].Value);
        Assert.Equal(["CellValueNeeded 0,0", "CellValueNeeded 1,2"], store.Events);

        // The grid does not cache the value: a change in the application data is visible on the next read.
        store.Committed[2][1] = "Changed";
        Assert.Equal("Changed", grid[1, 2].Value);
        Assert.Equal(3, store.Events.Count);
    }

    // Scenario: assigning a cell value in virtual mode raises CellValuePushed for the application to store,
    // raises CellValueChanged, and keeps nothing in the cell itself; a push the application ignores is not visible.
    [WinFormsFact]
    public void DataGridView_VirtualMode_SetValue_RaisesCellValuePushedWithoutStoringInCell()
    {
        using DataGridView grid = CreateVirtualGrid(allowUserToAddRows: false);
        VirtualStore store = new(grid, ["A0", "B0"], ["A1", "B1"]);
        grid.RowCount = 2;
        List<string> changed = [];
        grid.CellValueChanged += (sender, e) => changed.Add($"{e.ColumnIndex},{e.RowIndex}");
        store.Events.Clear();

        grid[1, 1].Value = "Pushed";

        Assert.Contains("CellValuePushed 1,1 Pushed", store.Events);
        Assert.Equal(["1,1"], changed);
        Assert.Equal("Pushed", store.Committed[1][1]);
        Assert.Equal("Pushed", grid[1, 1].Value);

        // The application decides what is stored: a push it ignores leaves the previous value in place.
        store.IgnorePushes = true;
        store.Events.Clear();
        grid[1, 1].Value = "Ignored";
        Assert.Equal(["CellValuePushed 1,1 Ignored"], store.Events.Where(e => e.StartsWith("CellValuePushed", StringComparison.Ordinal)));
        Assert.Equal("Pushed", store.Committed[1][1]);
        Assert.Equal("Pushed", grid[1, 1].Value);

        // Leaving virtual mode shows that the cell itself never stored the pushed values.
        grid.VirtualMode = false;
        Assert.Null(grid[1, 1].Value);
    }

    // Scenario: values stored in cells while the grid is unbound are kept separately from the application's
    // virtual data: virtual mode reads and writes only the application data, and the stored cell values reappear
    // unchanged when virtual mode is turned off.
    [WinFormsFact]
    public void DataGridView_VirtualMode_Toggle_KeepsUnboundCellValuesSeparateFromApplicationStore()
    {
        using DataGridView grid = new() { AllowUserToAddRows = false };
        grid.Columns.Add("Column0", "Column0");
        grid.Columns.Add("Column1", "Column1");
        grid.Rows.Add("Unbound00", "Unbound10");
        grid.Rows.Add("Unbound01", "Unbound11");
        VirtualStore store = new(grid, ["A0", "B0"], ["A1", "B1"]);

        // Not virtual: the stored cell values are used and the application is not consulted.
        Assert.Equal("Unbound01", grid[0, 1].Value);
        Assert.Empty(store.Events);

        grid.VirtualMode = true;
        Assert.Equal("A1", grid[0, 1].Value);
        grid[0, 1].Value = "Virtual";
        Assert.Equal("Virtual", store.Committed[1][0]);
        Assert.Equal("Virtual", grid[0, 1].Value);

        grid.VirtualMode = false;
        Assert.Equal("Unbound01", grid[0, 1].Value);
        Assert.Equal("Unbound10", grid[1, 0].Value);

        // Writing while unbound updates only the cell, not the application data.
        int eventCount = store.Events.Count;
        grid[0, 1].Value = "UnboundEdit";
        Assert.Equal("UnboundEdit", grid[0, 1].Value);
        Assert.Equal("Virtual", store.Committed[1][0]);
        Assert.Equal(eventCount, store.Events.Count);

        grid.VirtualMode = true;
        Assert.Equal("Virtual", grid[0, 1].Value);
    }

    // Scenario: in virtual mode a data-bound column still reads and writes its data source, while an unbound column
    // added beside it reads and writes the application's data through CellValueNeeded and CellValuePushed;
    // RowCount cannot be set on a bound grid.
    [WinFormsFact]
    public void DataGridView_VirtualMode_DataBoundColumn_UsesDataSourceNotApplicationStore()
    {
        BoundItem[] items = [new() { Name = "Bound0" }, new() { Name = "Bound1" }];
        using Form form = new();
        using DataGridView grid = new()
        {
            VirtualMode = true,
            AllowUserToAddRows = false,
            DataSource = items
        };
        grid.DataError += FailOnDataError;
        form.Controls.Add(grid);
        Assert.NotNull(grid.BindingContext);
        grid.Columns.Add("Extra", "Extra");
        int extraIndex = grid.Columns["Extra"].Index;
        int boundIndex = grid.Columns[nameof(BoundItem.Name)].Index;
        List<string> requests = [];
        grid.CellValueNeeded += (sender, e) =>
        {
            requests.Add($"{e.ColumnIndex},{e.RowIndex}");
            e.Value = $"Virtual{e.RowIndex}";
        };
        List<string> pushes = [];
        grid.CellValuePushed += (sender, e) => pushes.Add($"{e.ColumnIndex},{e.RowIndex} {e.Value}");

        Assert.Equal(2, grid.RowCount);
        Assert.Equal("Bound1", grid[boundIndex, 1].Value);
        Assert.Empty(requests);
        Assert.Equal("Virtual1", grid[extraIndex, 1].Value);
        Assert.Equal([$"{extraIndex},1"], requests);

        grid[boundIndex, 0].Value = "BoundEdit";
        Assert.Equal("BoundEdit", items[0].Name);
        Assert.Empty(pushes);

        grid[extraIndex, 0].Value = "VirtualEdit";
        Assert.Equal([$"{extraIndex},0 VirtualEdit"], pushes);
        Assert.Equal("BoundEdit", items[0].Name);

        Assert.Throws<InvalidOperationException>(() => grid.RowCount = 5);
        Assert.Equal(2, grid.RowCount);
    }

    // Scenario: growing and shrinking RowCount adds rows at, and removes rows from, the end of the grid with matching
    // RowsAdded and RowsRemoved notifications; newly added rows read the application's data.
    [WinFormsFact]
    public void DataGridView_VirtualMode_RowCount_GrowAndShrink_UpdatesRowsAndRaisesEvents()
    {
        using DataGridView grid = CreateVirtualGrid(allowUserToAddRows: false);
        VirtualStore store = new(grid, ["A0", "B0"], ["A1", "B1"], ["A2", "B2"], ["A3", "B3"], ["A4", "B4"]);
        List<string> rowEvents = [];
        grid.RowsAdded += (sender, e) => rowEvents.Add($"Added {e.RowIndex},{e.RowCount}");
        grid.RowsRemoved += (sender, e) => rowEvents.Add($"Removed {e.RowIndex},{e.RowCount}");

        grid.RowCount = 2;
        Assert.Equal(2, grid.Rows.Count);
        Assert.Equal(["Added 0,2"], rowEvents);

        rowEvents.Clear();
        grid.RowCount = 5;
        Assert.Equal(5, grid.Rows.Count);
        Assert.Equal(["Added 2,3"], rowEvents);
        Assert.Equal("B4", grid[1, 4].Value);

        // Setting the same count does nothing.
        rowEvents.Clear();
        grid.RowCount = 5;
        Assert.Empty(rowEvents);

        grid.RowCount = 3;
        Assert.Equal(3, grid.Rows.Count);
        Assert.Equal(["Removed 4,1", "Removed 3,1"], rowEvents);
        Assert.Equal("A2", grid[0, 2].Value);

        rowEvents.Clear();
        grid.RowCount = 0;
        Assert.Equal(0, grid.Rows.Count);
        Assert.Equal(["Removed 0,3"], rowEvents);
    }

    // Scenario: with user row addition enabled RowCount includes the new row, which always stays last while data
    // rows are added or removed, so RowCount cannot drop below one.
    [WinFormsFact]
    public void DataGridView_VirtualMode_RowCount_WithNewRow_KeepsNewRowLast()
    {
        using DataGridView grid = CreateVirtualGrid(allowUserToAddRows: true);
        VirtualStore store = new(grid, ["A0", "B0"], ["A1", "B1"], ["A2", "B2"]);
        Assert.Equal(1, grid.RowCount);
        Assert.Equal(0, grid.NewRowIndex);

        grid.RowCount = 4;
        Assert.Equal(4, grid.Rows.Count);
        Assert.Equal(3, grid.NewRowIndex);
        Assert.True(grid.Rows[3].IsNewRow);
        Assert.Equal("A2", grid[0, 2].Value);

        grid.RowCount = 2;
        Assert.Equal(2, grid.Rows.Count);
        Assert.Equal(1, grid.NewRowIndex);
        Assert.Equal("A0", grid[0, 0].Value);

        Assert.Throws<ArgumentOutOfRangeException>("value", () => grid.RowCount = 0);
        Assert.Equal(2, grid.RowCount);

        grid.RowCount = 1;
        Assert.Equal(0, grid.NewRowIndex);
        Assert.True(grid.Rows[0].IsNewRow);
    }

    // Scenario: RowCount rejects values below the minimum, which is one when the grid shows a new row.
    [WinFormsTheory]
    [InlineData(false, -1)]
    [InlineData(true, -1)]
    [InlineData(true, 0)]
    public void DataGridView_VirtualMode_RowCount_SetBelowMinimum_ThrowsArgumentOutOfRangeException(bool allowUserToAddRows, int value)
    {
        using DataGridView grid = CreateVirtualGrid(allowUserToAddRows);
        int expected = grid.RowCount;

        Assert.Throws<ArgumentOutOfRangeException>("value", () => grid.RowCount = value);
        Assert.Equal(expected, grid.RowCount);
    }

    // Scenario: only in virtual mode does IsCurrentRowDirty ask the application through RowDirtyStateNeeded,
    // passing the grid's own answer as the default response that the application may override.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DataGridView_IsCurrentRowDirty_RaisesRowDirtyStateNeededOnlyInVirtualMode(bool virtualMode)
    {
        using DataGridView grid = CreateVirtualGrid(allowUserToAddRows: false);
        grid.RowCount = 1;
        grid.VirtualMode = virtualMode;
        List<bool> defaultResponses = [];
        bool response = true;
        grid.RowDirtyStateNeeded += (sender, e) =>
        {
            Assert.Same(grid, sender);
            defaultResponses.Add(e.Response);
            e.Response = response;
        };

        Assert.Equal(virtualMode, grid.IsCurrentRowDirty);

        response = false;
        Assert.False(grid.IsCurrentRowDirty);
        Assert.Equal(virtualMode ? [false, false] : [], defaultResponses);
    }

    // Scenario: an edit to an existing row is pushed to the application, which buffers it as a pending row edit;
    // the grid reports the row as dirty, and leaving the row commits the buffered edit to the application's data.
    [WinFormsFact]
    public void DataGridView_VirtualMode_EditExistingRow_LeavingRowCommitsPendingEdit()
    {
        using Form form = new();
        using DataGridView grid = CreateEditableVirtualGrid(form, allowUserToAddRows: false, rowCount: 2, out VirtualStore store);
        grid.CurrentCell = grid[0, 0];
        store.Events.Clear();

        EditCurrentCell(grid, "Edited");

        Assert.Contains("CellValuePushed 0,0 Edited", store.Events);
        Assert.Equal("A0", store.Committed[0][0]);
        Assert.Equal("Edited", grid[0, 0].Value);
        Assert.True(grid.IsCurrentRowDirty);

        grid.CurrentCell = grid[0, 1];

        Assert.Contains("RowValidated 0", store.Events);
        Assert.DoesNotContain(store.Events, e => e.StartsWith("CancelRowEdit", StringComparison.Ordinal));
        Assert.Equal(["Edited", "B0"], store.Committed[0]);
        Assert.Equal(2, store.Committed.Count);
        Assert.Equal(2, grid.RowCount);
        Assert.False(grid.IsCurrentRowDirty);
    }

    // Scenario: cancelling the edit of an existing row raises CancelRowEdit without asking to discard a row; the
    // application rolls back its pending edit, the grid shows the original value and no data is committed.
    [WinFormsFact]
    public void DataGridView_VirtualMode_CancelEditExistingRow_RaisesCancelRowEditAndRollsBack()
    {
        using Form form = new();
        using DataGridView grid = CreateEditableVirtualGrid(form, allowUserToAddRows: false, rowCount: 2, out VirtualStore store);
        grid.CurrentCell = grid[1, 1];
        EditCurrentCell(grid, "Discarded");
        Assert.Equal("Discarded", grid[1, 1].Value);
        store.Events.Clear();

        Assert.True(grid.CancelEdit());

        Assert.Equal(["CancelRowEdit 1 False"], store.Events.Where(e => e.StartsWith("Cancel", StringComparison.Ordinal)));
        Assert.Equal("B1", grid[1, 1].Value);
        Assert.Equal(["A1", "B1"], store.Committed[1]);
        Assert.False(grid.IsCurrentRowDirty);

        // Nothing is left to commit when the row is left.
        grid.CurrentCell = grid[1, 0];
        Assert.Equal(["A1", "B1"], store.Committed[1]);
        Assert.Equal(2, grid.RowCount);
    }

    // Scenario: CancelEdit relies on the application's RowDirtyStateNeeded answer rather than the grid's own tracking:
    // a row the application reports dirty raises CancelRowEdit even without grid edits, and an edited row the
    // application reports clean raises none.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void DataGridView_VirtualMode_CancelEdit_UsesApplicationRowDirtyState(bool applicationSaysDirty)
    {
        using Form form = new();
        using DataGridView grid = CreateEditableVirtualGrid(form, allowUserToAddRows: false, rowCount: 2, out VirtualStore store);
        grid.CurrentCell = grid[0, 1];
        if (!applicationSaysDirty)
        {
            EditCurrentCell(grid, "Edited");
        }

        int dirtyQueries = 0;
        grid.RowDirtyStateNeeded += (sender, e) =>
        {
            dirtyQueries++;
            Assert.Equal(!applicationSaysDirty, e.Response);
            e.Response = applicationSaysDirty;
        };
        store.Events.Clear();

        Assert.Equal(applicationSaysDirty, grid.IsCurrentRowDirty);
        Assert.True(grid.CancelEdit());

        Assert.True(dirtyQueries > 1);
        Assert.Equal(
            applicationSaysDirty ? ["CancelRowEdit 1 False"] : [],
            store.Events.Where(e => e.StartsWith("CancelRowEdit", StringComparison.Ordinal)));
    }

    // Scenario: cancelling works in two stages: the first CancelEdit only discards the text typed into the current
    // cell, keeping an earlier edit of the same row, and the second CancelEdit raises CancelRowEdit so the
    // application rolls back the whole row.
    [WinFormsFact]
    public void DataGridView_VirtualMode_CancelEditTwice_DiscardsCellThenRow()
    {
        using Form form = new();
        using DataGridView grid = CreateEditableVirtualGrid(form, allowUserToAddRows: false, rowCount: 2, out VirtualStore store);
        grid.CurrentCell = grid[0, 1];
        EditCurrentCell(grid, "FirstEdit");
        grid.CurrentCell = grid[1, 1];
        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl.Text = "Typed";
        Assert.True(grid.IsCurrentCellDirty);
        store.Events.Clear();

        Assert.True(grid.CancelEdit());

        Assert.False(grid.IsCurrentCellDirty);
        Assert.True(grid.IsCurrentCellInEditMode);
        Assert.Equal("B1", ((IDataGridViewEditingControl)grid.EditingControl).EditingControlFormattedValue);
        Assert.DoesNotContain(store.Events, e => e.StartsWith("CellValuePushed", StringComparison.Ordinal));
        Assert.DoesNotContain(store.Events, e => e.StartsWith("CancelRowEdit", StringComparison.Ordinal));
        Assert.Equal("FirstEdit", grid[0, 1].Value);
        Assert.True(grid.IsCurrentRowDirty);

        Assert.True(grid.CancelEdit());

        Assert.Equal(["CancelRowEdit 1 False"], store.Events.Where(e => e.StartsWith("CancelRowEdit", StringComparison.Ordinal)));
        Assert.Equal("A1", grid[0, 1].Value);
        Assert.Equal(["A1", "B1"], store.Committed[1]);
        Assert.False(grid.IsCurrentRowDirty);
        Assert.True(grid.EndEdit());
    }

    // Scenario: entering the new row raises NewRowNeeded so the application can prepare an empty record; editing it
    // adds another new row below, and leaving the edited row commits the record and keeps the grown RowCount.
    [WinFormsFact]
    public void DataGridView_VirtualMode_EditNewRow_LeavingRowCommitsNewRecord()
    {
        using Form form = new();
        using DataGridView grid = CreateEditableVirtualGrid(form, allowUserToAddRows: true, rowCount: 2, out VirtualStore store);
        Assert.Equal(2, grid.NewRowIndex);
        store.Events.Clear();

        grid.CurrentCell = grid[0, 2];

        Assert.Equal(["NewRowNeeded 2"], store.Events.Where(e => e.StartsWith("NewRow", StringComparison.Ordinal)));

        EditCurrentCell(grid, "NewA");

        Assert.Equal(4, grid.RowCount);
        Assert.Equal(3, grid.NewRowIndex);
        Assert.Equal("NewA", grid[0, 2].Value);
        Assert.Equal(2, store.Committed.Count);

        grid.CurrentCell = grid[0, 0];

        Assert.Contains("RowValidated 2", store.Events);
        Assert.DoesNotContain(store.Events, e => e.StartsWith("CancelRowEdit", StringComparison.Ordinal));
        Assert.Equal(3, store.Committed.Count);
        Assert.Equal(["NewA", null], store.Committed[2]);
        Assert.Equal(4, grid.RowCount);
        Assert.Equal("NewA", grid[0, 2].Value);
    }

    // Scenario: entering the new row and leaving it without editing raises NewRowNeeded but adds no row to the grid
    // and no record to the application's data.
    [WinFormsFact]
    public void DataGridView_VirtualMode_EnterNewRowWithoutEditing_CommitsNothing()
    {
        using Form form = new();
        using DataGridView grid = CreateEditableVirtualGrid(form, allowUserToAddRows: true, rowCount: 2, out VirtualStore store);
        store.Events.Clear();

        grid.CurrentCell = grid[1, 2];
        grid.CurrentCell = grid[1, 0];

        Assert.Equal(["NewRowNeeded 2"], store.Events.Where(e => e.StartsWith("NewRow", StringComparison.Ordinal)));
        Assert.DoesNotContain(store.Events, e => e.StartsWith("CellValuePushed", StringComparison.Ordinal));
        Assert.Equal(3, grid.RowCount);
        Assert.Equal(2, grid.NewRowIndex);
        Assert.Equal(2, store.Committed.Count);
    }

    // Scenario: cancelling an edited new row raises CancelRowEdit asking to discard the row; when the application
    // agrees the grid removes the row and RowCount shrinks back, and when it declines the row is kept.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void DataGridView_VirtualMode_CancelEditNewRow_DiscardsRowWhenApplicationAgrees(bool discard)
    {
        using Form form = new();
        using DataGridView grid = CreateEditableVirtualGrid(form, allowUserToAddRows: true, rowCount: 2, out VirtualStore store);
        store.DiscardNewRowOnCancel = discard;
        grid.CurrentCell = grid[0, 2];
        EditCurrentCell(grid, "NewA");
        Assert.Equal(4, grid.RowCount);
        store.Events.Clear();

        Assert.True(grid.CancelEdit());

        Assert.Equal(["CancelRowEdit 2 True"], store.Events.Where(e => e.StartsWith("Cancel", StringComparison.Ordinal)));
        Assert.Equal(2, store.Committed.Count);
        Assert.Equal(discard ? 3 : 4, grid.RowCount);
        Assert.Equal(discard ? 2 : 3, grid.NewRowIndex);
        Assert.Null(grid[0, 2].Value);
    }

    // Scenario: cancelling the new row while its first value is still being typed, before anything was pushed to the
    // application, raises CancelRowEdit asking to discard the row and removes the row added by typing.
    [WinFormsFact]
    public void DataGridView_VirtualMode_CancelEditNewRowWhileTyping_DiscardsRowWithoutPush()
    {
        using Form form = new();
        using DataGridView grid = CreateEditableVirtualGrid(form, allowUserToAddRows: true, rowCount: 2, out VirtualStore store);
        grid.CurrentCell = grid[0, 2];
        store.Events.Clear();
        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl.Text = "Typed";
        Assert.Equal(4, grid.RowCount);
        Assert.Equal(3, grid.NewRowIndex);

        Assert.True(grid.CancelEdit());

        Assert.Equal(["CancelRowEdit 2 True"], store.Events.Where(e => e.StartsWith("Cancel", StringComparison.Ordinal)));
        Assert.Equal(3, grid.RowCount);
        Assert.Equal(2, grid.NewRowIndex);
        Assert.Equal(2, store.Committed.Count);
        Assert.True(grid.EndEdit());
        Assert.DoesNotContain(store.Events, e => e.StartsWith("CellValuePushed", StringComparison.Ordinal));
    }

    private static DataGridView CreateVirtualGrid(bool allowUserToAddRows)
    {
        DataGridView grid = new()
        {
            VirtualMode = true,
            AllowUserToAddRows = allowUserToAddRows
        };
        grid.Columns.Add("Column0", "Column0");
        grid.Columns.Add("Column1", "Column1");
        return grid;
    }

    // Creates a virtual grid with a created handle, hosted by a form that is never shown, so that cells can be edited.
    private static DataGridView CreateEditableVirtualGrid(Form form, bool allowUserToAddRows, int rowCount, out VirtualStore store)
    {
        VirtualEditingGrid grid = new()
        {
            VirtualMode = true,
            AllowUserToAddRows = allowUserToAddRows
        };
        grid.Columns.Add("Column0", "Column0");
        grid.Columns.Add("Column1", "Column1");
        store = new VirtualStore(grid, ["A0", "B0"], ["A1", "B1"]) { BufferEdits = true };
        grid.RowCount = rowCount + (allowUserToAddRows ? 1 : 0);
        grid.DataError += FailOnDataError;
        form.Controls.Add(grid);
        _ = grid.Handle;
        return grid;
    }

    // Fails the test with the grid's error instead of letting the grid show its default error dialog.
    private static void FailOnDataError(object sender, DataGridViewDataErrorEventArgs e) =>
        Assert.Fail($"Unexpected DataError at {e.ColumnIndex},{e.RowIndex} ({e.Context}): {e.Exception}");

    private static void EditCurrentCell(DataGridView grid, string text)
    {
        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl.Text = text;
        Assert.True(grid.EndEdit());
        Assert.False(grid.IsCurrentCellInEditMode);
    }

    private sealed class BoundItem
    {
        public string Name { get; set; }
    }

    // Application data for a virtual grid: committed rows plus at most one row being edited, following the usual
    // virtual mode pattern of buffering edits and committing them when the row is validated.
    private sealed class VirtualStore
    {
        private readonly DataGridView _grid;
        private string[] _editedRow;
        private int _editedRowIndex = -1;

        public VirtualStore(DataGridView grid, params string[][] rows)
        {
            _grid = grid;
            Committed = [.. rows];
            grid.CellValueNeeded += OnCellValueNeeded;
            grid.CellValuePushed += OnCellValuePushed;
            grid.NewRowNeeded += OnNewRowNeeded;
            grid.RowValidated += OnRowValidated;
            grid.CancelRowEdit += OnCancelRowEdit;
        }

        public List<string[]> Committed { get; }

        public List<string> Events { get; } = [];

        public bool IgnorePushes { get; set; }

        // When set, pushed values are kept as a pending row edit until the row is validated.
        public bool BufferEdits { get; set; }

        public bool DiscardNewRowOnCancel { get; set; } = true;

        private void OnCellValueNeeded(object sender, DataGridViewCellValueEventArgs e)
        {
            Assert.Same(_grid, sender);
            Events.Add($"CellValueNeeded {e.ColumnIndex},{e.RowIndex}");
            Assert.Null(e.Value);
            if (e.RowIndex == _editedRowIndex)
            {
                e.Value = _editedRow[e.ColumnIndex];
            }
            else if (e.RowIndex < Committed.Count)
            {
                e.Value = Committed[e.RowIndex][e.ColumnIndex];
            }
        }

        private void OnCellValuePushed(object sender, DataGridViewCellValueEventArgs e)
        {
            Assert.Same(_grid, sender);
            Events.Add($"CellValuePushed {e.ColumnIndex},{e.RowIndex} {e.Value}");
            if (IgnorePushes)
            {
                return;
            }

            if (BufferEdits)
            {
                if (_editedRowIndex != e.RowIndex)
                {
                    _editedRowIndex = e.RowIndex;
                    _editedRow = e.RowIndex < Committed.Count ? [.. Committed[e.RowIndex]] : new string[2];
                }

                _editedRow[e.ColumnIndex] = (string)e.Value;
            }
            else
            {
                Committed[e.RowIndex][e.ColumnIndex] = (string)e.Value;
            }
        }

        private void OnNewRowNeeded(object sender, DataGridViewRowEventArgs e)
        {
            Assert.Same(_grid, sender);
            Events.Add($"NewRowNeeded {e.Row.Index}");
            _editedRowIndex = e.Row.Index;
            _editedRow = new string[2];
        }

        private void OnRowValidated(object sender, DataGridViewCellEventArgs e)
        {
            Events.Add($"RowValidated {e.RowIndex}");

            // A new row that was entered but never edited is still the grid's new row and is not committed.
            if (_editedRow is not null && e.RowIndex == _editedRowIndex && e.RowIndex != _grid.NewRowIndex)
            {
                if (e.RowIndex < Committed.Count)
                {
                    Committed[e.RowIndex] = _editedRow;
                }
                else
                {
                    Committed.Add(_editedRow);
                }

                _editedRow = null;
                _editedRowIndex = -1;
            }
        }

        private void OnCancelRowEdit(object sender, QuestionEventArgs e)
        {
            Assert.Same(_grid, sender);
            Events.Add($"CancelRowEdit {_grid.CurrentCellAddress.Y} {e.Response}");
            _editedRow = null;
            _editedRowIndex = -1;
            e.Response &= DiscardNewRowOnCancel;
        }
    }

    // Grid that leaves edit mode before disposal, because disposing a grid that is still editing trips a debug
    // assertion unrelated to the behavior under test.
    private sealed class VirtualEditingGrid : DataGridView
    {
        protected override void Dispose(bool disposing)
        {
            if (disposing && IsCurrentCellInEditMode)
            {
                CancelEdit();
                EndEdit();
                CurrentCell = null;
            }

            base.Dispose(disposing);
        }
    }
}
