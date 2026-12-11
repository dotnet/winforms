// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Data;

namespace System.Windows.Forms.Tests;

public class DataGridViewCheckBoxCellEditingTests
{
    // Creates an unbound, handle-backed grid with one check box column holding the given values, one per row.
    private static ContentClickGrid CreateGrid(
        Form form,
        bool threeState,
        object? trueValue,
        object? falseValue,
        object? indeterminateValue,
        params object?[] values)
    {
        ContentClickGrid grid = new() { AllowUserToAddRows = false };
        grid.Columns.Add(new DataGridViewCheckBoxColumn
        {
            ThreeState = threeState,
            TrueValue = trueValue,
            FalseValue = falseValue,
            IndeterminateValue = indeterminateValue
        });

        foreach (object? value in values)
        {
            // Null is a deliberate cell value; Add stores it as a single-element row.
            grid.Rows.Add(value!);
        }

        form.Controls.Add(grid);
        _ = grid.Handle;
        return grid;
    }

    // Scenario: ThreeState selects the value and formatted types (bool or CheckState), and assigning a ValueType
    // switches ThreeState to match whether the type can hold an indeterminate state.
    [WinFormsFact]
    public void DataGridViewCheckBoxCell_ThreeStateAndValueType_StayInSync()
    {
        using DataGridViewCheckBoxCell cell = new();
        Assert.False(cell.ThreeState);
        Assert.Equal(typeof(bool), cell.ValueType);
        Assert.Equal(typeof(bool), cell.FormattedValueType);

        cell.ThreeState = true;
        Assert.Equal(typeof(CheckState), cell.ValueType);
        Assert.Equal(typeof(CheckState), cell.FormattedValueType);

        cell.ValueType = typeof(bool);
        Assert.False(cell.ThreeState);
        Assert.Equal(typeof(bool), cell.FormattedValueType);

        cell.ValueType = typeof(CheckState);
        Assert.True(cell.ThreeState);

        cell.ValueType = typeof(string);
        Assert.False(cell.ThreeState);
        Assert.Equal(typeof(string), cell.ValueType);
        Assert.Equal(typeof(bool), cell.FormattedValueType);

        using DataGridViewCheckBoxCell threeStateCell = new(threeState: true);
        Assert.True(threeStateCell.ThreeState);
        Assert.Equal(typeof(CheckState), threeStateCell.FormattedValueType);
    }

    // Scenario: Cloning keeps the cell's three-state mode and all three stored-value mappings.
    [WinFormsFact]
    public void DataGridViewCheckBoxCell_Clone_PreservesValueMappings()
    {
        using DataGridViewCheckBoxCell cell = new(threeState: true)
        {
            TrueValue = "Y",
            FalseValue = "N",
            IndeterminateValue = "?"
        };

        using DataGridViewCheckBoxCell clone = (DataGridViewCheckBoxCell)cell.Clone();

        Assert.True(clone.ThreeState);
        Assert.Equal("Y", clone.TrueValue);
        Assert.Equal("N", clone.FalseValue);
        Assert.Equal("?", clone.IndeterminateValue);
    }

    public static TheoryData<bool, object> EditingCellFormattedValue_InvalidValue_TestData() => new()
    {
        { false, "true" },
        { false, CheckState.Checked },
        { false, 1 },
        { true, true },
        { true, "Checked" },
    };

    // Scenario: The in-cell editing value only accepts the cell's formatted type (bool, or CheckState when three-state);
    // a null or mismatched value is rejected and the current editing state is left unchanged.
    [WinFormsTheory]
    [InlineData(false, null)]
    [MemberData(nameof(EditingCellFormattedValue_InvalidValue_TestData))]
    public void DataGridViewCheckBoxCell_EditingCellFormattedValue_InvalidValue_Throws(bool threeState, object? value)
    {
        using DataGridViewCheckBoxCell cell = new(threeState);
        object initial = threeState ? CheckState.Indeterminate : true;
        cell.EditingCellFormattedValue = initial;

        Assert.Throws<ArgumentException>(() => cell.EditingCellFormattedValue = value);

        Assert.Equal(initial, cell.EditingCellFormattedValue);
    }

    public static TheoryData<bool, object?, object> FormattedValue_TestData() => new()
    {
        // Two-state: custom values and integers map to checked/unchecked; null data displays as unchecked.
        { false, "Y", true },
        { false, "N", false },
        { false, 1, true },
        { false, 0, false },
        { false, true, true },
        { false, false, false },
        { false, null, false },
        { false, DBNull.Value, false },

        // Three-state: null data displays as indeterminate, never as unchecked.
        { true, "Y", CheckState.Checked },
        { true, "N", CheckState.Unchecked },
        { true, "?", CheckState.Indeterminate },
        { true, 1, CheckState.Checked },
        { true, 0, CheckState.Unchecked },
        { true, 2, CheckState.Indeterminate },
        { true, CheckState.Indeterminate, CheckState.Indeterminate },
        { true, null, CheckState.Indeterminate },
        { true, DBNull.Value, CheckState.Indeterminate },
    };

    // Scenario: Stored values are mapped to the displayed check state through TrueValue, FalseValue and (when
    // three-state) IndeterminateValue, while null and DBNull use the column's null display state.
    [WinFormsTheory]
    [MemberData(nameof(FormattedValue_TestData))]
    public void DataGridViewCheckBoxCell_FormattedValue_MapsStoredValue(bool threeState, object? stored, object expected)
    {
        using Form form = new();
        using DataGridView grid = CreateGrid(form, threeState, "Y", "N", "?", stored);

        Assert.Equal(expected, grid[0, 0].FormattedValue);
    }

    // Scenario: In a two-state cell, a value equal to IndeterminateValue is not mapped to any check state; it is
    // reported as a formatting data error rather than being silently shown as unchecked.
    [WinFormsFact]
    public void DataGridViewCheckBoxCell_FormattedValue_TwoStateIgnoresIndeterminateValue()
    {
        using Form form = new();
        using DataGridView grid = CreateGrid(form, threeState: false, "Y", "N", "?", "?");
        List<DataGridViewDataErrorContexts> contexts = [];
        grid.DataError += (s, e) =>
        {
            contexts.Add(e.Context);
            e.ThrowException = false;
        };

        object? formattedValue = grid[0, 0].FormattedValue;

        Assert.IsNotType<bool>(formattedValue);
        DataGridViewDataErrorContexts context = Assert.Single(contexts);
        Assert.True(context.HasFlag(DataGridViewDataErrorContexts.Formatting));
    }

    public static TheoryData<bool, Type?, object?, object?, object?, object, object?> ParseFormattedValue_TestData() => new()
    {
        // Default two-state mapping to bool.
        { false, null, null, null, null, true, true },
        { false, null, null, null, null, false, false },

        // Custom two-state values.
        { false, null, "Y", "N", "?", true, "Y" },
        { false, null, "Y", "N", "?", false, "N" },

        // Default three-state mapping to CheckState.
        { true, null, null, null, null, CheckState.Checked, CheckState.Checked },
        { true, null, null, null, null, CheckState.Unchecked, CheckState.Unchecked },
        { true, null, null, null, null, CheckState.Indeterminate, CheckState.Indeterminate },

        // Custom three-state values.
        { true, null, "Y", "N", "?", CheckState.Checked, "Y" },
        { true, null, "Y", "N", "?", CheckState.Unchecked, "N" },
        { true, null, "Y", "N", "?", CheckState.Indeterminate, "?" },

        // A three-state cell storing bool keeps indeterminate as the data-source null, not as false.
        { true, typeof(bool), null, null, null, CheckState.Checked, true },
        { true, typeof(bool), null, null, null, CheckState.Unchecked, false },
        { true, typeof(bool), null, null, null, CheckState.Indeterminate, DBNull.Value },
    };

    // Scenario: Parsing a check state back to a stored value uses TrueValue, FalseValue and IndeterminateValue when
    // they are set, and otherwise produces a value of the cell's ValueType.
    [WinFormsTheory]
    [MemberData(nameof(ParseFormattedValue_TestData))]
    public void DataGridViewCheckBoxCell_ParseFormattedValue_MapsToStoredValue(
        bool threeState,
        Type? valueType,
        object? trueValue,
        object? falseValue,
        object? indeterminateValue,
        object formattedValue,
        object? expected)
    {
        using DataGridViewCheckBoxCell cell = new()
        {
            ValueType = valueType,
            ThreeState = threeState,
            TrueValue = trueValue,
            FalseValue = falseValue,
            IndeterminateValue = indeterminateValue
        };

        object? result = cell.ParseFormattedValue(formattedValue, new DataGridViewCellStyle(), formattedValueTypeConverter: null, valueTypeConverter: null);

        Assert.Equal(expected, result);
    }

    public static TheoryData<bool, object?, int, object?> Toggle_TestData() => new()
    {
        // Two-state toggles between checked and unchecked; null data starts unchecked.
        { false, "N", 1, "Y" },
        { false, "Y", 1, "N" },
        { false, "N", 2, "N" },
        { false, null, 1, "Y" },

        // Three-state cycles unchecked -> checked -> indeterminate -> unchecked.
        { true, "N", 1, "Y" },
        { true, "N", 2, "?" },
        { true, "N", 3, "N" },
        { true, "?", 1, "N" },

        // Three-state null data starts indeterminate, so one toggle yields unchecked rather than checked.
        { true, null, 1, "N" },
    };

    // Scenario: Content clicks on a check box cell in edit mode toggle the editing state, mark the cell dirty with a
    // single dirty-state notification while leaving the stored value alone, and EndEdit commits the mapped value.
    [WinFormsTheory]
    [MemberData(nameof(Toggle_TestData))]
    public void DataGridViewCheckBoxCell_ContentClick_TogglesAndCommitsMappedValue(bool threeState, object? initial, int clicks, object? expected)
    {
        using Form form = new();
        using ContentClickGrid grid = CreateGrid(form, threeState, "Y", "N", "?", initial);
        int dirtyChangedCount = 0;
        int valueChangedCount = 0;
        grid.CurrentCellDirtyStateChanged += (s, e) => dirtyChangedCount++;
        grid.CellValueChanged += (s, e) => valueChangedCount++;
        grid.CurrentCell = grid[0, 0];
        Assert.True(grid.BeginEdit(selectAll: false));
        IDataGridViewEditingCell editingCell = (IDataGridViewEditingCell)grid[0, 0];

        for (int i = 0; i < clicks; i++)
        {
            grid.ClickContent(0, 0);
        }

        Assert.True(editingCell.EditingCellValueChanged);
        Assert.True(grid.IsCurrentCellDirty);
        Assert.Equal(1, dirtyChangedCount);
        Assert.Equal(initial, grid[0, 0].Value);
        Assert.Equal(0, valueChangedCount);

        Assert.True(grid.EndEdit());

        Assert.Equal(expected, grid[0, 0].Value);
        Assert.False(grid.IsCurrentCellDirty);
        Assert.False(editingCell.EditingCellValueChanged);
        Assert.Equal(2, dirtyChangedCount);

        // CellValueChanged is only raised when the committed value differs from the original value.
        Assert.Equal(Equals(initial, expected) ? 0 : 1, valueChangedCount);
    }

    // Scenario: A content click on a check box cell that is not in edit mode does not toggle it or mark it dirty.
    [WinFormsFact]
    public void DataGridViewCheckBoxCell_ContentClick_NotEditing_DoesNotToggle()
    {
        using Form form = new();
        using ContentClickGrid grid = CreateGrid(form, threeState: false, "Y", "N", null, "N");
        int dirtyChangedCount = 0;
        grid.CurrentCellDirtyStateChanged += (s, e) => dirtyChangedCount++;
        grid.CurrentCell = grid[0, 0];
        Assert.False(grid.IsCurrentCellInEditMode);

        grid.ClickContent(0, 0);

        Assert.False(grid.IsCurrentCellDirty);
        Assert.False(((IDataGridViewEditingCell)grid[0, 0]).EditingCellValueChanged);
        Assert.Equal(0, dirtyChangedCount);
        Assert.Equal("N", grid[0, 0].Value);
        Assert.Equal(false, grid[0, 0].FormattedValue);
    }

    // Scenario: While one check box cell is being edited, a content click on a different check box cell (in another
    // row or another column) neither toggles either cell nor marks the current edit dirty.
    [WinFormsTheory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void DataGridViewCheckBoxCell_ContentClick_OtherCellWhileEditing_DoesNotToggle(int columnIndex, int rowIndex)
    {
        using Form form = new();
        using ContentClickGrid grid = new() { AllowUserToAddRows = false };
        grid.Columns.Add(new DataGridViewCheckBoxColumn { TrueValue = "Y", FalseValue = "N" });
        grid.Columns.Add(new DataGridViewCheckBoxColumn { TrueValue = "Y", FalseValue = "N" });
        grid.Rows.Add("N", "N");
        grid.Rows.Add("N", "N");
        form.Controls.Add(grid);
        _ = grid.Handle;
        int dirtyChangedCount = 0;
        grid.CurrentCellDirtyStateChanged += (s, e) => dirtyChangedCount++;
        grid.CurrentCell = grid[0, 0];
        Assert.True(grid.BeginEdit(selectAll: false));

        grid.ClickContent(columnIndex, rowIndex);

        Assert.False(grid.IsCurrentCellDirty);
        Assert.Equal(0, dirtyChangedCount);
        Assert.False(((IDataGridViewEditingCell)grid[0, 0]).EditingCellValueChanged);
        Assert.False(((IDataGridViewEditingCell)grid[columnIndex, rowIndex]).EditingCellValueChanged);
        Assert.Equal(false, ((IDataGridViewEditingCell)grid[0, 0]).EditingCellFormattedValue);
        Assert.Equal(false, ((IDataGridViewEditingCell)grid[columnIndex, rowIndex]).EditingCellFormattedValue);
        Assert.True(grid.EndEdit());
        Assert.Equal("N", grid[0, 0].Value);
        Assert.Equal("N", grid[columnIndex, rowIndex].Value);
        Assert.Equal(false, grid[columnIndex, rowIndex].FormattedValue);
    }

    // Scenario: A CurrentCellDirtyStateChanged handler can commit a toggle immediately, storing the mapped value
    // while the cell stays in edit mode and is no longer dirty.
    [WinFormsFact]
    public void DataGridViewCheckBoxCell_DirtyStateChanged_CommitEditStoresValueImmediately()
    {
        using Form form = new();
        using ContentClickGrid grid = CreateGrid(form, threeState: false, "Y", "N", null, "N");
        grid.CurrentCellDirtyStateChanged += (s, e) =>
        {
            if (grid.IsCurrentCellDirty)
            {
                Assert.True(grid.CommitEdit(DataGridViewDataErrorContexts.Commit));
            }
        };
        grid.CurrentCell = grid[0, 0];
        Assert.True(grid.BeginEdit(selectAll: false));

        grid.ClickContent(0, 0);

        Assert.Equal("Y", grid[0, 0].Value);
        Assert.False(grid.IsCurrentCellDirty);
        Assert.True(grid.IsCurrentCellInEditMode);

        grid.ClickContent(0, 0);

        Assert.Equal("N", grid[0, 0].Value);
        Assert.False(grid.IsCurrentCellDirty);
    }

    // Scenario: In a grid bound to a nullable bool column, editing without toggling leaves DBNull in the source,
    // and canceling a toggle restores the null state instead of writing false.
    [WinFormsFact]
    public void DataGridViewCheckBoxCell_DataBound_NullIsNotWrittenAsUnchecked()
    {
        using DataTable table = new();
        table.Columns.Add("Flag", typeof(bool));
        table.Rows.Add(DBNull.Value);
        using Form form = new();
        using ContentClickGrid grid = new() { AllowUserToAddRows = false };
        form.Controls.Add(grid);
        _ = grid.Handle;
        grid.DataSource = table;
        Assert.IsType<DataGridViewCheckBoxColumn>(grid.Columns[0]);
        Assert.Equal(false, grid[0, 0].FormattedValue);
        grid.CurrentCell = grid[0, 0];

        Assert.True(grid.BeginEdit(selectAll: false));
        Assert.True(grid.EndEdit());
        Assert.Same(DBNull.Value, table.Rows[0]["Flag"]);

        Assert.True(grid.BeginEdit(selectAll: false));
        grid.ClickContent(0, 0);
        Assert.True(grid.IsCurrentCellDirty);
        Assert.True(grid.CancelEdit());
        Assert.False(grid.IsCurrentCellDirty);
        Assert.Equal(false, ((IDataGridViewEditingCell)grid[0, 0]).EditingCellFormattedValue);
        Assert.True(grid.EndEdit());

        Assert.Same(DBNull.Value, table.Rows[0]["Flag"]);

        // Toggling back to unchecked and committing writes an explicit false over the null.
        Assert.True(grid.BeginEdit(selectAll: false));
        grid.ClickContent(0, 0);
        grid.ClickContent(0, 0);
        Assert.True(grid.EndEdit());

        Assert.Equal(false, table.Rows[0]["Flag"]);
    }

    // Scenario: A three-state column bound to a nullable bool column shows DBNull as indeterminate and cycles the
    // source through false, true and back to DBNull as each toggle is committed.
    [WinFormsFact]
    public void DataGridViewCheckBoxCell_DataBound_ThreeStateCyclesThroughDBNull()
    {
        using DataTable table = new();
        table.Columns.Add("Flag", typeof(bool));
        table.Rows.Add(DBNull.Value);
        using Form form = new();
        using ContentClickGrid grid = new() { AllowUserToAddRows = false };
        form.Controls.Add(grid);
        _ = grid.Handle;
        grid.DataSource = table;
        DataGridViewCheckBoxColumn column = Assert.IsType<DataGridViewCheckBoxColumn>(grid.Columns[0]);
        column.ThreeState = true;
        Assert.Equal(CheckState.Indeterminate, column.DefaultCellStyle.NullValue);
        Assert.Equal(CheckState.Indeterminate, grid[0, 0].FormattedValue);
        grid.CurrentCell = grid[0, 0];

        List<object> stored = [];
        for (int i = 0; i < 3; i++)
        {
            Assert.True(grid.BeginEdit(selectAll: false));
            grid.ClickContent(0, 0);
            Assert.True(grid.EndEdit());
            stored.Add(table.Rows[0]["Flag"]);
        }

        Assert.Equal([false, true, DBNull.Value], stored);
    }

    private sealed class ContentClickGrid : DataGridView
    {
        // Leaves edit mode before disposal so a failed assertion mid-edit is not masked by disposal asserts.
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

        public void ClickContent(int columnIndex, int rowIndex) =>
            OnCellContentClick(new DataGridViewCellEventArgs(columnIndex, rowIndex));
    }
}
