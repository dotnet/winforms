// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Data;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the validation and cancellation events raised by nonvirtual grids.
/// </summary>
public class DataGridViewValidationTests
{
    // Scenario: Moving down keeps a rejected edit pending and a rejected row current.
    // EditOnEnter reopens the editor on the rejected row and starts editing the destination after a successful retry.
    [WinFormsTheory]
    [InlineData(DataGridViewEditMode.EditOnEnter)]
    [InlineData(DataGridViewEditMode.EditOnKeystroke)]
    [InlineData(DataGridViewEditMode.EditOnKeystrokeOrF2)]
    [InlineData(DataGridViewEditMode.EditOnF2)]
    [InlineData(DataGridViewEditMode.EditProgrammatically)]
    public void DataGridView_MoveDown_CanceledValidationRetainsCurrentCell(DataGridViewEditMode editMode)
    {
        using Form form = new();
        using ValidationGrid grid = CreateTextGrid(form, editMode);
        DataGridViewCell source = grid[1, 0];
        DataGridViewCell destination = grid[1, 1];
        grid.CurrentCell = source;
        Assert.True(grid.BeginEdit(selectAll: false));
        var editor = Assert.IsType<DataGridViewTextBoxEditingControl>(grid.EditingControl);
        editor.Text = "Pending";
        Assert.True(grid.IsCurrentCellDirty);

        grid.ReportFocused = true;
        bool editOnEnter = editMode == DataGridViewEditMode.EditOnEnter;
        bool rejectCell = true;
        bool rejectRow = true;
        var trace = CaptureValidationTrace(grid);
        grid.CellValidating += (_, e) => e.Cancel = rejectCell;
        grid.RowValidating += (_, e) => e.Cancel = rejectRow;

        Assert.True(grid.MoveDown());

        Assert.Equal([(nameof(grid.CellValidating), 1, 0, "Pending")], trace);
        Assert.Same(source, grid.CurrentCell);
        Assert.Same(source, Assert.Single(grid.SelectedCells.Cast<DataGridViewCell>()));
        Assert.Same(editor, grid.EditingControl);
        Assert.True(grid.IsCurrentCellInEditMode);
        Assert.True(grid.IsCurrentCellDirty);
        Assert.Equal("Pending", editor.Text);
        Assert.Equal("B1", source.Value);

        rejectCell = false;
        trace.Clear();
        Assert.True(grid.MoveDown());

        Assert.Equal(
            [
                (nameof(grid.CellValidating), 1, 0, "Pending"),
                (nameof(grid.CellValueChanged), 1, 0, "Pending"),
                (nameof(grid.CellValidated), 1, 0, "Pending"),
                (nameof(grid.CellEndEdit), 1, 0, "Pending"),
                (nameof(grid.RowValidating), 1, 0, "Pending"),
                .. editOnEnter ? [(nameof(grid.CellBeginEdit), 1, 0, "Pending")] : Array.Empty<(string, int, int, object?)>(),
            ],
            trace);
        Assert.Same(source, grid.CurrentCell);
        Assert.Same(source, Assert.Single(grid.SelectedCells.Cast<DataGridViewCell>()));
        Assert.Equal(editOnEnter, grid.IsCurrentCellInEditMode);
        if (editOnEnter)
        {
            Assert.Equal("Pending", grid.EditingControl?.Text);
        }

        Assert.False(grid.IsCurrentCellDirty);
        Assert.True(grid.IsCurrentRowDirty);
        Assert.Equal("Pending", source.Value);

        rejectRow = false;
        trace.Clear();
        Assert.True(grid.MoveDown());

        Assert.Equal(
            [
                (nameof(grid.CellValidating), 1, 0, "Pending"),
                (nameof(grid.CellValidated), 1, 0, "Pending"),
                .. editOnEnter ? [(nameof(grid.CellEndEdit), 1, 0, "Pending")] : Array.Empty<(string, int, int, object?)>(),
                (nameof(grid.RowValidating), 1, 0, "Pending"),
                (nameof(grid.RowValidated), 1, 0, "Pending"),
                (nameof(grid.CurrentCellChanged), 1, 1, "B2"),
                .. editOnEnter ? [(nameof(grid.CellBeginEdit), 1, 1, "B2")] : Array.Empty<(string, int, int, object?)>(),
            ],
            trace);
        Assert.Same(destination, grid.CurrentCell);
        Assert.Same(destination, Assert.Single(grid.SelectedCells.Cast<DataGridViewCell>()));
        Assert.Equal(editOnEnter, grid.IsCurrentCellInEditMode);
        Assert.False(grid.IsCurrentCellDirty);
        Assert.False(grid.IsCurrentRowDirty);
        Assert.Equal("Pending", source.Value);
    }

    // Scenario: When both validators accept a dirty editor on the first attempt, the cell
    // commits and the row validates before the destination becomes current.
    [WinFormsTheory]
    [InlineData(DataGridViewEditMode.EditOnEnter)]
    [InlineData(DataGridViewEditMode.EditOnKeystroke)]
    [InlineData(DataGridViewEditMode.EditOnKeystrokeOrF2)]
    [InlineData(DataGridViewEditMode.EditOnF2)]
    [InlineData(DataGridViewEditMode.EditProgrammatically)]
    public void DataGridView_MoveDown_AcceptedValidationCommitsBeforeNavigation(DataGridViewEditMode editMode)
    {
        using Form form = new();
        using ValidationGrid grid = CreateTextGrid(form, editMode);
        DataGridViewCell source = grid[1, 0];
        DataGridViewCell destination = grid[1, 1];
        grid.CurrentCell = source;
        Assert.True(grid.BeginEdit(selectAll: false));
        var editor = Assert.IsType<DataGridViewTextBoxEditingControl>(grid.EditingControl);
        editor.Text = "Accepted";
        Assert.True(grid.IsCurrentCellDirty);
        grid.ReportFocused = true;
        bool editOnEnter = editMode == DataGridViewEditMode.EditOnEnter;
        var trace = CaptureValidationTrace(grid);

        Assert.True(grid.MoveDown());

        Assert.Equal(
            [
                (nameof(grid.CellValidating), 1, 0, "Accepted"),
                (nameof(grid.CellValueChanged), 1, 0, "Accepted"),
                (nameof(grid.CellValidated), 1, 0, "Accepted"),
                (nameof(grid.CellEndEdit), 1, 0, "Accepted"),
                (nameof(grid.RowValidating), 1, 0, "Accepted"),
                (nameof(grid.RowValidated), 1, 0, "Accepted"),
                (nameof(grid.CurrentCellChanged), 1, 1, "B2"),
                .. editOnEnter ? [(nameof(grid.CellBeginEdit), 1, 1, "B2")] : Array.Empty<(string, int, int, object?)>(),
            ],
            trace);
        Assert.Equal("Accepted", source.Value);
        Assert.Same(destination, grid.CurrentCell);
        Assert.Same(destination, Assert.Single(grid.SelectedCells.Cast<DataGridViewCell>()));
        Assert.Equal(editOnEnter, grid.IsCurrentCellInEditMode);
        Assert.False(grid.IsCurrentRowDirty);
    }

    // Scenario: Moving to another cell in the same row after edit entry is canceled validates
    // the original value without changing data or validating the row.
    [WinFormsFact]
    public void DataGridView_CurrentCellChange_AfterCanceledBeginEdit_ValidatesUnchangedValue()
    {
        using Form form = new();
        using ValidationGrid grid = CreateTextGrid(form, DataGridViewEditMode.EditProgrammatically);
        DataGridViewCell source = grid[1, 0];
        DataGridViewCell destination = grid[0, 0];
        grid.CurrentCell = source;

        List<string> trace = [];
        grid.CellBeginEdit += (_, e) =>
        {
            Assert.Equal((1, 0), (e.ColumnIndex, e.RowIndex));
            trace.Add(nameof(grid.CellBeginEdit));
            e.Cancel = true;
        };
        grid.EditingControlShowing += (_, _) => trace.Add(nameof(grid.EditingControlShowing));
        grid.CellValidating += (_, e) =>
        {
            Assert.Equal((1, 0), (e.ColumnIndex, e.RowIndex));
            Assert.Equal("B1", e.FormattedValue);
            trace.Add(nameof(grid.CellValidating));
        };
        grid.CellValidated += (_, _) => trace.Add(nameof(grid.CellValidated));
        grid.CellEndEdit += (_, _) => trace.Add(nameof(grid.CellEndEdit));
        grid.CellValueChanged += (_, _) => trace.Add(nameof(grid.CellValueChanged));
        grid.RowValidating += (_, _) => trace.Add(nameof(grid.RowValidating));
        grid.RowValidated += (_, _) => trace.Add(nameof(grid.RowValidated));
        grid.CurrentCellChanged += (_, _) => trace.Add(nameof(grid.CurrentCellChanged));

        Assert.False(grid.BeginEdit(selectAll: false));
        Assert.Equal([nameof(grid.CellBeginEdit)], trace);
        Assert.Null(grid.EditingControl);
        Assert.False(grid.IsCurrentCellInEditMode);
        Assert.False(grid.IsCurrentCellDirty);

        grid.CurrentCell = destination;

        Assert.Equal(
            [nameof(grid.CellBeginEdit), nameof(grid.CellValidating), nameof(grid.CellValidated), nameof(grid.CurrentCellChanged)],
            trace);
        Assert.Same(destination, grid.CurrentCell);
        Assert.Equal("B1", source.Value);
        Assert.Equal("A1", destination.Value);
        Assert.False(grid.IsCurrentRowDirty);
    }

    // Scenario: Rejecting a bound row leaves its accepted cell value proposed; accepting
    // the retry commits that value before bound navigation changes the current item.
    [WinFormsFact]
    public void DataGridView_MoveDown_BoundRowVetoKeepsProposedValue()
    {
        using DataTable table = new();
        table.Columns.Add("Name");
        table.Rows.Add("A");
        DataRow source = table.Rows.Add("B");
        table.Rows.Add("C");
        table.AcceptChanges();
        using Form form = new();
        using ValidationGrid grid = new() { AllowUserToAddRows = false, MultiSelect = false };
        form.Controls.Add(grid);
        _ = grid.Handle;
        grid.DataSource = table;
        grid.CurrentCell = grid[0, 1];
        var currency = Assert.IsType<CurrencyManager>(grid.BindingContext?[table]);
        Assert.Equal(1, currency.Position);
        Assert.True(grid.BeginEdit(selectAll: false));
        var editor = Assert.IsType<DataGridViewTextBoxEditingControl>(grid.EditingControl);
        editor.Text = "Pending";

        bool reject = true;
        List<string> trace = [];
        grid.RowValidating += (_, e) =>
        {
            Assert.Equal((0, 1), (e.ColumnIndex, e.RowIndex));
            Assert.Equal("B", source[0, DataRowVersion.Current]);
            trace.Add(nameof(grid.RowValidating));
            e.Cancel = reject;
        };
        grid.RowValidated += (_, e) =>
        {
            Assert.Equal((0, 1), (e.ColumnIndex, e.RowIndex));
            Assert.Equal("Pending", source[0, DataRowVersion.Current]);
            Assert.Equal(1, currency.Position);
            trace.Add(nameof(grid.RowValidated));
        };

        Assert.True(grid.MoveDown());

        Assert.Equal([nameof(grid.RowValidating)], trace);
        Assert.Same(grid[0, 1], grid.CurrentCell);
        Assert.Equal(1, currency.Position);
        Assert.Equal("Pending", grid[0, 1].Value);
        Assert.Equal("B", source[0, DataRowVersion.Current]);
        Assert.Equal("Pending", source[0, DataRowVersion.Proposed]);

        reject = false;
        trace.Clear();
        Assert.True(grid.MoveDown());

        Assert.Equal([nameof(grid.RowValidating), nameof(grid.RowValidated)], trace);
        Assert.Same(grid[0, 2], grid.CurrentCell);
        Assert.Equal(2, currency.Position);
        Assert.Equal("Pending", source[0, DataRowVersion.Current]);
        Assert.False(source.HasVersion(DataRowVersion.Proposed));
    }

    // Scenario: Deleting a row above a vetoed row still protects the right data without
    // blocking deletion of another selected row. Retrying without the veto deletes the preserved row.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DataGridView_DeleteSelectedRows_UserDeletingRowVetoPreservesData(bool bound)
    {
        using DataTable table = new();
        using ValidationGrid grid = new()
        {
            AllowUserToAddRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            BindingContext = new()
        };
        if (bound)
        {
            table.Columns.Add("Name");
            table.Rows.Add("A");
            table.Rows.Add("B");
            table.Rows.Add("C");
            table.Rows.Add("D");
            grid.DataSource = table;
        }
        else
        {
            grid.Columns.Add("Name", "Name");
            grid.Rows.Add("A");
            grid.Rows.Add("B");
            grid.Rows.Add("C");
            grid.Rows.Add("D");
        }

        DataGridViewRow firstSelected = grid.Rows[0];
        DataGridViewRow retained = grid.Rows[1];
        DataGridViewRow untouched = grid.Rows[2];
        DataGridViewRow lastSelected = grid.Rows[3];
        grid.CurrentCell = retained.Cells[0];
        Assert.Same(retained, Assert.Single(grid.SelectedRows.Cast<DataGridViewRow>()));
        bool veto = true;
        List<(string Event, DataGridViewRow? Row)> trace = [];
        grid.UserDeletingRow += (_, e) =>
        {
            trace.Add((nameof(grid.UserDeletingRow), e.Row));
            e.Cancel = veto && ReferenceEquals(e.Row, retained);
        };
        grid.UserDeletedRow += (_, e) => trace.Add((nameof(grid.UserDeletedRow), e.Row));

        Assert.True(grid.DeleteSelectedRows());

        Assert.Equal([(nameof(grid.UserDeletingRow), retained)], trace);
        Assert.Equal(4, grid.Rows.Count);
        Assert.Same(retained, grid.CurrentRow);
        Assert.Same(retained, Assert.Single(grid.SelectedRows.Cast<DataGridViewRow>()));
        Assert.Equal("B", retained.Cells[0].Value);
        if (bound)
        {
            Assert.Equal(4, table.Rows.Count);
            Assert.Equal("B", table.Rows[1][0]);
        }

        trace.Clear();
        grid.CurrentCell = firstSelected.Cells[0];
        retained.Selected = true;
        lastSelected.Selected = true;
        Assert.True(grid.DeleteSelectedRows());

        Assert.Equal(
            [
                (nameof(grid.UserDeletingRow), firstSelected),
                (nameof(grid.UserDeletedRow), firstSelected),
                (nameof(grid.UserDeletingRow), retained),
                (nameof(grid.UserDeletingRow), lastSelected),
                (nameof(grid.UserDeletedRow), lastSelected),
            ],
            trace);
        Assert.Equal(2, grid.Rows.Count);
        Assert.Same(retained, grid.Rows[0]);
        Assert.Equal("B", retained.Cells[0].Value);
        Assert.Same(untouched, grid.Rows[1]);
        Assert.Equal("C", untouched.Cells[0].Value);
        if (bound)
        {
            Assert.Equal(2, table.Rows.Count);
            Assert.Equal("B", table.Rows[0][0]);
            Assert.Equal("C", table.Rows[1][0]);
        }

        trace.Clear();
        veto = false;
        grid.CurrentCell = retained.Cells[0];
        grid.ClearSelection();
        retained.Selected = true;
        Assert.True(grid.DeleteSelectedRows());

        Assert.Equal([(nameof(grid.UserDeletingRow), retained), (nameof(grid.UserDeletedRow), retained)], trace);
        Assert.Same(untouched, Assert.Single(grid.Rows.Cast<DataGridViewRow>()));
        Assert.Equal("C", untouched.Cells[0].Value);
        if (bound)
        {
            Assert.Equal("C", Assert.Single(table.Rows.Cast<DataRow>())[0]);
        }
    }

    private static List<(string Event, int Column, int Row, object? Value)> CaptureValidationTrace(DataGridView grid)
    {
        List<(string Event, int Column, int Row, object? Value)> trace = [];
        grid.CellBeginEdit += (_, e) => RecordCurrentState(nameof(grid.CellBeginEdit), e.ColumnIndex, e.RowIndex);
        grid.CellValidating += (_, e) => trace.Add((nameof(grid.CellValidating), e.ColumnIndex, e.RowIndex, e.FormattedValue));
        grid.CellValueChanged += (_, e) => RecordCurrentState(nameof(grid.CellValueChanged), e.ColumnIndex, e.RowIndex);
        grid.CellValidated += (_, e) => RecordCurrentState(nameof(grid.CellValidated), e.ColumnIndex, e.RowIndex);
        grid.CellEndEdit += (_, e) => RecordCurrentState(nameof(grid.CellEndEdit), e.ColumnIndex, e.RowIndex);
        grid.RowValidating += (_, e) => RecordCurrentState(nameof(grid.RowValidating), e.ColumnIndex, e.RowIndex);
        grid.RowValidated += (_, e) => RecordCurrentState(nameof(grid.RowValidated), e.ColumnIndex, e.RowIndex);
        grid.CurrentCellChanged += (_, _) => RecordCurrentState(
            nameof(grid.CurrentCellChanged), grid.CurrentCellAddress.X, grid.CurrentCellAddress.Y);

        return trace;

        void RecordCurrentState(string eventName, int columnIndex, int rowIndex)
            => trace.Add((eventName, columnIndex, rowIndex, grid.CurrentCell?.Value));
    }

    private static ValidationGrid CreateTextGrid(Form form, DataGridViewEditMode editMode)
    {
        ValidationGrid grid = new()
        {
            AllowUserToAddRows = false,
            EditMode = editMode,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            Size = new(320, 180)
        };
        grid.Columns.Add("First", "First");
        grid.Columns.Add("Second", "Second");
        grid.Rows.Add("A1", "B1");
        grid.Rows.Add("A2", "B2");
        form.Controls.Add(grid);
        _ = grid.Handle;

        return grid;
    }

    /// <summary>
    ///  Exposes the grid's normal key handling without sending input to a window.
    /// </summary>
    private sealed class ValidationGrid : DataGridView
    {
        public bool ReportFocused { get; set; }

        /// <inheritdoc/>
        public override bool Focused => ReportFocused;

        public bool MoveDown() => ProcessDownKey(Keys.Down);

        public bool DeleteSelectedRows() => ProcessDeleteKey(Keys.Delete);

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            if (disposing && IsCurrentCellInEditMode)
            {
                // End any active editor without invoking the validators after a failed assertion.
                ReportFocused = false;
                CancelEdit();
                SetCurrentCellAddressCore(
                    columnIndex: -1,
                    rowIndex: -1,
                    setAnchorCellAddress: true,
                    validateCurrentCell: false,
                    throughMouseClick: false);
            }

            base.Dispose(disposing);
        }
    }
}
