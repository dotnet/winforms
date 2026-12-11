// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing;

namespace System.Windows.Forms.Tests;

// Covers the subclass-facing contracts of DataGridView: protected keyboard hooks, protected OnXxx overrides,
// positioning and sizing helpers, accessibility factories, event argument contents and selected-collection views.
public class DataGridViewExtensibilityTests
{
    // Creates a handle-backed (but never shown) grid with text values "c,r" and non-sortable columns.
    private static ExtensibilityGrid CreateGrid(
        Form form,
        DataGridViewSelectionMode selectionMode = DataGridViewSelectionMode.CellSelect,
        int columnCount = 3,
        int rowCount = 3,
        RightToLeft rightToLeft = RightToLeft.No)
    {
        ExtensibilityGrid grid = new()
        {
            AllowUserToAddRows = false,
            Size = new Size(800, 600),
            RightToLeft = rightToLeft,
            ColumnCount = columnCount
        };

        foreach (DataGridViewColumn column in grid.Columns)
        {
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
        }

        grid.SelectionMode = selectionMode;
        grid.RowCount = rowCount;
        for (int row = 0; row < rowCount; row++)
        {
            for (int column = 0; column < columnCount; column++)
            {
                grid[column, row].Value = $"{column},{row}";
            }
        }

        form.Controls.Add(grid);
        _ = grid.Handle;
        return grid;
    }

    private static List<Point> GetSelectedCellAddresses(DataGridView grid)
    {
        List<Point> addresses = [];
        foreach (DataGridViewCell cell in grid.SelectedCells)
        {
            addresses.Add(new Point(cell.ColumnIndex, cell.RowIndex));
        }

        addresses.Sort((x, y) => x.Y != y.Y ? x.Y.CompareTo(y.Y) : x.X.CompareTo(y.X));
        return addresses;
    }

    // Scenario: Plain arrow keys move the current cell by one visible cell, keep a single selected cell,
    // and stay put (while still reporting the key as handled) at the grid edges.
    [WinFormsFact]
    public void DataGridView_ProcessArrowKeys_MoveOneCellAndStopAtEdges()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid.CurrentCell = grid[1, 1];

        Assert.True(grid.ProcessDownKey(Keys.Down));
        Assert.Equal(new Point(1, 2), grid.CurrentCellAddress);
        Assert.True(grid.ProcessDownKey(Keys.Down));
        Assert.Equal(new Point(1, 2), grid.CurrentCellAddress);

        Assert.True(grid.ProcessUpKey(Keys.Up));
        Assert.True(grid.ProcessUpKey(Keys.Up));
        Assert.Equal(new Point(1, 0), grid.CurrentCellAddress);
        Assert.True(grid.ProcessUpKey(Keys.Up));
        Assert.Equal(new Point(1, 0), grid.CurrentCellAddress);

        Assert.True(grid.ProcessRightKey(Keys.Right));
        Assert.Equal(new Point(2, 0), grid.CurrentCellAddress);
        Assert.True(grid.ProcessRightKey(Keys.Right));
        Assert.Equal(new Point(2, 0), grid.CurrentCellAddress);

        Assert.True(grid.ProcessLeftKey(Keys.Left));
        Assert.True(grid.ProcessLeftKey(Keys.Left));
        Assert.Equal(new Point(0, 0), grid.CurrentCellAddress);
        Assert.True(grid.ProcessLeftKey(Keys.Left));
        Assert.Equal(new Point(0, 0), grid.CurrentCellAddress);

        Assert.Equal([new Point(0, 0)], GetSelectedCellAddresses(grid));
    }

    // Scenario: Ctrl+arrow keys jump the current cell to the last/first visible row or column in that direction,
    // skipping intermediate cells.
    [WinFormsFact]
    public void DataGridView_ProcessArrowKeys_ControlJumpsToGridEdges()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, columnCount: 5, rowCount: 5);
        grid.CurrentCell = grid[2, 2];

        Assert.True(grid.ProcessDownKey(Keys.Control | Keys.Down));
        Assert.Equal(new Point(2, 4), grid.CurrentCellAddress);
        Assert.True(grid.ProcessRightKey(Keys.Control | Keys.Right));
        Assert.Equal(new Point(4, 4), grid.CurrentCellAddress);
        Assert.True(grid.ProcessUpKey(Keys.Control | Keys.Up));
        Assert.Equal(new Point(4, 0), grid.CurrentCellAddress);
        Assert.True(grid.ProcessLeftKey(Keys.Control | Keys.Left));
        Assert.Equal(new Point(0, 0), grid.CurrentCellAddress);
        Assert.Equal([new Point(0, 0)], GetSelectedCellAddresses(grid));
    }

    // Scenario: Shift+arrow keys extend a rectangular selection block from the anchor cell while moving the current cell.
    [WinFormsFact]
    public void DataGridView_ProcessArrowKeys_ShiftExtendsSelectionBlock()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid.CurrentCell = grid[0, 0];

        Assert.True(grid.ProcessDownKey(Keys.Shift | Keys.Down));
        Assert.True(grid.ProcessRightKey(Keys.Shift | Keys.Right));

        Assert.Equal(new Point(1, 1), grid.CurrentCellAddress);
        Assert.Equal(
            [new Point(0, 0), new Point(1, 0), new Point(0, 1), new Point(1, 1)],
            GetSelectedCellAddresses(grid));
    }

    // Scenario: In right-to-left layout the Left key moves toward higher column indexes and the Right key toward
    // lower ones, because the hooks follow visual direction rather than column order.
    [WinFormsFact]
    public void DataGridView_ProcessLeftRightKeys_RightToLeft_FollowVisualDirection()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, rightToLeft: RightToLeft.Yes);
        grid.CurrentCell = grid[1, 0];

        Assert.True(grid.ProcessLeftKey(Keys.Left));
        Assert.Equal(new Point(2, 0), grid.CurrentCellAddress);

        Assert.True(grid.ProcessRightKey(Keys.Right));
        Assert.True(grid.ProcessRightKey(Keys.Right));
        Assert.Equal(new Point(0, 0), grid.CurrentCellAddress);
    }

    // Scenario: Navigation hooks skip hidden columns and rows, landing on the next visible band.
    [WinFormsFact]
    public void DataGridView_ProcessArrowKeys_SkipHiddenBands()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid.Columns[1].Visible = false;
        grid.Rows[1].Visible = false;
        grid.CurrentCell = grid[0, 0];

        Assert.True(grid.ProcessRightKey(Keys.Right));
        Assert.Equal(new Point(2, 0), grid.CurrentCellAddress);

        Assert.True(grid.ProcessDownKey(Keys.Down));
        Assert.Equal(new Point(2, 2), grid.CurrentCellAddress);

        Assert.True(grid.ProcessLeftKey(Keys.Left));
        Assert.True(grid.ProcessUpKey(Keys.Up));
        Assert.Equal(new Point(0, 0), grid.CurrentCellAddress);
    }

    // Scenario: When the grid has no visible cell to navigate to (no columns, or columns without rows), every
    // navigation key routed through ProcessDataGridViewKey is reported as unhandled and no current cell appears.
    [WinFormsTheory]
    [InlineData(0, 0, Keys.Down)]
    [InlineData(0, 0, Keys.Up)]
    [InlineData(0, 0, Keys.Left)]
    [InlineData(0, 0, Keys.Right)]
    [InlineData(0, 0, Keys.Home)]
    [InlineData(0, 0, Keys.End)]
    [InlineData(0, 0, Keys.Next)]
    [InlineData(0, 0, Keys.Prior)]
    [InlineData(0, 0, Keys.Tab)]
    [InlineData(0, 0, Keys.Enter)]
    [InlineData(2, 0, Keys.Down)]
    [InlineData(2, 0, Keys.Up)]
    [InlineData(2, 0, Keys.Left)]
    [InlineData(2, 0, Keys.Right)]
    [InlineData(2, 0, Keys.Home)]
    [InlineData(2, 0, Keys.End)]
    [InlineData(2, 0, Keys.Next)]
    [InlineData(2, 0, Keys.Prior)]
    [InlineData(2, 0, Keys.Tab)]
    [InlineData(2, 0, Keys.Enter)]
    public void DataGridView_ProcessDataGridViewKey_NoVisibleCells_ReturnsFalse(int columnCount, int rowCount, Keys key)
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, columnCount: columnCount, rowCount: rowCount);

        Assert.False(grid.CallProcessDataGridViewKey(new KeyEventArgs(key)));
        Assert.Null(grid.CurrentCell);
    }

    // Scenario: In CellSelect mode Home/End move to the first/last visible column of the current row, and
    // Ctrl+Home/Ctrl+End move to the first/last visible cell of the grid.
    [WinFormsFact]
    public void DataGridView_ProcessHomeEndKeys_CellSelect_MoveWithinRowOrGrid()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid.CurrentCell = grid[1, 1];

        Assert.True(grid.ProcessHomeKey(Keys.Home));
        Assert.Equal(new Point(0, 1), grid.CurrentCellAddress);
        Assert.True(grid.ProcessEndKey(Keys.End));
        Assert.Equal(new Point(2, 1), grid.CurrentCellAddress);
        Assert.True(grid.ProcessHomeKey(Keys.Control | Keys.Home));
        Assert.Equal(new Point(0, 0), grid.CurrentCellAddress);
        Assert.True(grid.ProcessEndKey(Keys.Control | Keys.End));
        Assert.Equal(new Point(2, 2), grid.CurrentCellAddress);
        Assert.Equal([new Point(2, 2)], GetSelectedCellAddresses(grid));
    }

    // Scenario: In FullRowSelect mode Home/End move within the current row (which stays selected), while
    // Ctrl+Home/Ctrl+End move to the first/last visible row and select that whole row instead.
    [WinFormsFact]
    public void DataGridView_ProcessHomeEndKeys_FullRowSelect_ControlMovesBetweenRows()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, DataGridViewSelectionMode.FullRowSelect);
        grid.CurrentCell = grid[1, 1];

        Assert.True(grid.ProcessEndKey(Keys.End));
        Assert.Equal(new Point(2, 1), grid.CurrentCellAddress);
        Assert.Same(grid.Rows[1], Assert.Single(grid.SelectedRows.Cast<DataGridViewRow>()));

        Assert.True(grid.ProcessEndKey(Keys.Control | Keys.End));
        Assert.Equal(new Point(2, 2), grid.CurrentCellAddress);
        Assert.Same(grid.Rows[2], Assert.Single(grid.SelectedRows.Cast<DataGridViewRow>()));

        Assert.True(grid.ProcessHomeKey(Keys.Control | Keys.Home));
        Assert.Equal(new Point(0, 0), grid.CurrentCellAddress);
        Assert.Same(grid.Rows[0], Assert.Single(grid.SelectedRows.Cast<DataGridViewRow>()));
    }

    // Scenario: With StandardTab off, Tab/Shift+Tab move to the next/previous cell (wrapping across rows) and are
    // unhandled at the last/first cell so focus can leave the grid; Ctrl+Tab is always left to the container.
    [WinFormsFact]
    public void DataGridView_ProcessTabKey_NotStandardTab_MovesBetweenCells()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid.CurrentCell = grid[2, 0];

        Assert.True(grid.ProcessTabKey(Keys.Tab));
        Assert.Equal(new Point(0, 1), grid.CurrentCellAddress);

        Assert.True(grid.ProcessTabKey(Keys.Shift | Keys.Tab));
        Assert.Equal(new Point(2, 0), grid.CurrentCellAddress);

        Assert.False(grid.ProcessTabKey(Keys.Control | Keys.Tab));
        Assert.Equal(new Point(2, 0), grid.CurrentCellAddress);

        grid.CurrentCell = grid[2, 2];
        Assert.False(grid.ProcessTabKey(Keys.Tab));
        Assert.Equal(new Point(2, 2), grid.CurrentCellAddress);

        grid.CurrentCell = grid[0, 0];
        Assert.False(grid.ProcessTabKey(Keys.Shift | Keys.Tab));
        Assert.Equal(new Point(0, 0), grid.CurrentCellAddress);
    }

    // Scenario: With StandardTab on, plain Tab is left to the container while Ctrl+Tab and Ctrl+Shift+Tab move between cells.
    [WinFormsFact]
    public void DataGridView_ProcessTabKey_StandardTab_UsesControlModifier()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid.StandardTab = true;
        grid.CurrentCell = grid[0, 0];

        Assert.False(grid.ProcessTabKey(Keys.Tab));
        Assert.Equal(new Point(0, 0), grid.CurrentCellAddress);

        Assert.True(grid.ProcessTabKey(Keys.Control | Keys.Tab));
        Assert.Equal(new Point(1, 0), grid.CurrentCellAddress);

        Assert.True(grid.ProcessTabKey(Keys.Control | Keys.Shift | Keys.Tab));
        Assert.Equal(new Point(0, 0), grid.CurrentCellAddress);
    }

    // Scenario: Enter behaves like Down (Shift is ignored, so it never extends the selection), while Ctrl+Enter
    // only commits and keeps the current cell.
    [WinFormsFact]
    public void DataGridView_ProcessEnterKey_MovesDownUnlessControl()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid.CurrentCell = grid[1, 0];

        Assert.True(grid.ProcessEnterKey(Keys.Enter));
        Assert.Equal(new Point(1, 1), grid.CurrentCellAddress);

        Assert.True(grid.ProcessEnterKey(Keys.Shift | Keys.Enter));
        Assert.Equal(new Point(1, 2), grid.CurrentCellAddress);
        Assert.Equal([new Point(1, 2)], GetSelectedCellAddresses(grid));

        grid.CurrentCell = grid[1, 0];
        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl!.Text = "committed";
        Assert.True(grid.ProcessEnterKey(Keys.Control | Keys.Enter));
        Assert.Equal(new Point(1, 0), grid.CurrentCellAddress);
        Assert.False(grid.IsCurrentCellInEditMode);
        Assert.False(grid.IsCurrentCellDirty);
        Assert.Equal("committed", grid[1, 0].Value);
    }

    // Scenario: When every row fits in the viewport, PageDown moves to the last row and PageUp back to the first row.
    [WinFormsFact]
    public void DataGridView_ProcessNextPriorKeys_AllRowsDisplayed_MoveToLastAndFirstRow()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        Assert.Equal(grid.RowCount, grid.DisplayedRowCount(includePartialRow: false));
        grid.CurrentCell = grid[1, 0];

        Assert.True(grid.ProcessNextKey(Keys.Next));
        Assert.Equal(new Point(1, 2), grid.CurrentCellAddress);

        Assert.True(grid.ProcessPriorKey(Keys.Prior));
        Assert.Equal(new Point(1, 0), grid.CurrentCellAddress);
    }

    // Scenario: Ctrl+A selects every cell only when MultiSelect is on; other modifier combinations are not handled.
    [WinFormsTheory]
    [InlineData(true, Keys.Control | Keys.A, true)]
    [InlineData(false, Keys.Control | Keys.A, false)]
    [InlineData(true, Keys.A, false)]
    [InlineData(true, Keys.Control | Keys.Shift | Keys.A, false)]
    [InlineData(true, Keys.Control | Keys.Alt | Keys.A, false)]
    public void DataGridView_ProcessAKey_SelectsAllOnlyForControlA(bool multiSelect, Keys keyData, bool expected)
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid.MultiSelect = multiSelect;
        grid.CurrentCell = grid[0, 0];
        grid.ClearSelection();
        grid[0, 0].Selected = true;

        Assert.Equal(expected, grid.ProcessAKey(keyData));
        Assert.Equal(expected ? 9 : 1, grid.SelectedCells.Count);
        Assert.Equal(expected, grid.AreAllCellsSelected(includeInvisibleCells: true));
    }

    // Scenario: Shift+Space selects the current row in RowHeaderSelect mode, mirroring a row header click and
    // replacing the previous cell selection.
    [WinFormsFact]
    public void DataGridView_ProcessSpaceKey_RowHeaderSelect_SelectsCurrentRow()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, DataGridViewSelectionMode.RowHeaderSelect);
        grid.CurrentCell = grid[1, 1];
        grid[0, 0].Selected = true;

        Assert.False(grid.ProcessSpaceKey(Keys.Space));
        Assert.Empty(grid.SelectedRows);

        Assert.True(grid.ProcessSpaceKey(Keys.Shift | Keys.Space));
        Assert.Same(grid.Rows[1], Assert.Single(grid.SelectedRows.Cast<DataGridViewRow>()));
        Assert.False(grid[0, 0].Selected);
    }

    // Scenario: Shift+Space selects the current column in ColumnHeaderSelect mode, mirroring a column header click.
    [WinFormsFact]
    public void DataGridView_ProcessSpaceKey_ColumnHeaderSelect_SelectsCurrentColumn()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, DataGridViewSelectionMode.ColumnHeaderSelect);
        grid.CurrentCell = grid[2, 1];

        Assert.True(grid.ProcessSpaceKey(Keys.Shift | Keys.Space));
        Assert.Same(grid.Columns[2], Assert.Single(grid.SelectedColumns.Cast<DataGridViewColumn>()));
    }

    // Scenario: Shift+Space has no band to select in CellSelect mode or without a current cell, so it is not handled.
    [WinFormsTheory]
    [InlineData(DataGridViewSelectionMode.CellSelect, true)]
    [InlineData(DataGridViewSelectionMode.RowHeaderSelect, false)]
    public void DataGridView_ProcessSpaceKey_NothingToSelect_ReturnsFalse(DataGridViewSelectionMode selectionMode, bool hasCurrentCell)
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, selectionMode);
        grid.CurrentCell = hasCurrentCell ? grid[0, 0] : null;

        Assert.False(grid.ProcessSpaceKey(Keys.Shift | Keys.Space));
        Assert.Empty(grid.SelectedRows);
        Assert.Empty(grid.SelectedColumns);
    }

    // Scenario: F2 starts editing an editable current cell in the F2-enabled edit modes, and is not handled for
    // read-only cells, programmatic-only editing or when there is no current cell.
    [WinFormsTheory]
    [InlineData(DataGridViewEditMode.EditOnKeystrokeOrF2, false, true)]
    [InlineData(DataGridViewEditMode.EditOnF2, false, true)]
    [InlineData(DataGridViewEditMode.EditOnKeystroke, false, false)]
    [InlineData(DataGridViewEditMode.EditProgrammatically, false, false)]
    [InlineData(DataGridViewEditMode.EditOnKeystrokeOrF2, true, false)]
    public void DataGridView_ProcessF2Key_BeginsEditOnlyWhenAllowed(DataGridViewEditMode editMode, bool readOnly, bool expected)
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid.EditMode = editMode;
        grid.Columns[1].ReadOnly = readOnly;
        grid.CurrentCell = grid[1, 1];

        // ProcessF2Key also reads the thread's native modifier state, so pin it to "no modifiers pressed".
        Assert.Equal(expected, WithModifierKeysReleased(() => grid.ProcessF2Key(Keys.F2)));
        Assert.Equal(expected, grid.IsCurrentCellInEditMode);

        grid.CancelEdit();
        grid.EndEdit();
        grid.CurrentCell = null;
        Assert.False(WithModifierKeysReleased(() => grid.ProcessF2Key(Keys.F2)));
    }

    // Runs the callback with Shift, Ctrl and Alt released in the calling thread's keyboard state (which is what
    // Control.ModifierKeys reads), restoring the previous state afterwards. No input is injected.
    private static unsafe bool WithModifierKeysReleased(Func<bool> callback)
    {
        byte[] original = new byte[256];
        byte[] released = new byte[256];
        fixed (byte* originalState = original)
        fixed (byte* releasedState = released)
        {
            Assert.True(PInvoke.GetKeyboardState(originalState));
            original.CopyTo(released, 0);
            foreach (Keys key in (ReadOnlySpan<Keys>)[Keys.ShiftKey, Keys.LShiftKey, Keys.RShiftKey, Keys.ControlKey, Keys.LControlKey, Keys.RControlKey, Keys.Menu, Keys.LMenu, Keys.RMenu])
            {
                released[(int)key] = 0;
            }

            Assert.True(PInvoke.SetKeyboardState(releasedState));
            try
            {
                Assert.Equal(Keys.None, Control.ModifierKeys);
                return callback();
            }
            finally
            {
                PInvoke.SetKeyboardState(originalState);
            }
        }
    }

    // Scenario: Escape is unhandled when there is nothing to cancel; while editing it cancels the edit, leaves edit
    // mode and keeps the original cell value.
    [WinFormsFact]
    public void DataGridView_ProcessEscapeKey_CancelsOnlyActiveEdit()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid.CurrentCell = grid[1, 1];

        Assert.False(grid.ProcessEscapeKey(Keys.Escape));

        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl!.Text = "changed";
        Assert.True(grid.IsCurrentCellDirty);

        Assert.True(grid.ProcessEscapeKey(Keys.Escape));
        Assert.False(grid.IsCurrentCellInEditMode);
        Assert.False(grid.IsCurrentCellDirty);
        Assert.Equal("1,1", grid[1, 1].Value);
        Assert.False(grid.ProcessEscapeKey(Keys.Escape));
    }

    // Scenario: Ctrl+0 on an editable text cell starts editing and replaces the edited value with the cell style's
    // null value, marking the cell dirty; a plain 0 starts editing but leaves the key for the editing control.
    [WinFormsFact]
    public void DataGridView_ProcessZeroKey_ControlZeroEntersNullValue()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid.DefaultCellStyle.NullValue = "(none)";
        grid.CurrentCell = grid[1, 1];

        Assert.True(grid.ProcessZeroKey(Keys.Control | Keys.D0));
        Assert.True(grid.IsCurrentCellInEditMode);
        Assert.True(grid.IsCurrentCellDirty);
        Assert.Equal("(none)", grid.EditingControl!.Text);
        Assert.True(grid.CancelEdit());
        Assert.True(grid.EndEdit());

        grid.CurrentCell = grid[0, 0];
        Assert.False(grid.ProcessZeroKey(Keys.D0));
        Assert.True(grid.IsCurrentCellInEditMode);
        Assert.False(grid.IsCurrentCellDirty);
        Assert.Equal("0,0", grid.EditingControl!.Text);
        Assert.True(grid.EndEdit());
    }

    // Scenario: The copy hook ignores Insert/C without Ctrl and ignores Ctrl+Insert/Ctrl+C when copying is disabled;
    // these paths return before any clipboard access (the fixture fails the test if clipboard content is requested).
    [WinFormsTheory]
    [InlineData(Keys.Insert, DataGridViewClipboardCopyMode.EnableWithAutoHeaderText)]
    [InlineData(Keys.C, DataGridViewClipboardCopyMode.EnableWithAutoHeaderText)]
    [InlineData(Keys.Shift | Keys.Insert, DataGridViewClipboardCopyMode.EnableWithAutoHeaderText)]
    [InlineData(Keys.Control | Keys.Insert, DataGridViewClipboardCopyMode.Disable)]
    [InlineData(Keys.Control | Keys.C, DataGridViewClipboardCopyMode.Disable)]
    public void DataGridView_ProcessInsertKey_NotCopying_ReturnsFalse(Keys keyData, DataGridViewClipboardCopyMode copyMode)
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid.ClipboardCopyMode = copyMode;
        grid.CurrentCell = grid[0, 0];

        Assert.False(grid.ProcessInsertKey(keyData));
        Assert.Equal(0, grid.ClipboardContentRequests);
    }

    // Scenario: With copying enabled, Ctrl+C and Ctrl+Insert ask the grid for clipboard content exactly once; when the
    // (overridden) content is null nothing is published and the key is left unhandled.
    [WinFormsTheory]
    [InlineData(Keys.Control | Keys.C)]
    [InlineData(Keys.Control | Keys.Insert)]
    [InlineData(Keys.Control | Keys.Shift | Keys.C)]
    public void DataGridView_ProcessInsertKey_CopyEnabledNoContent_RequestsContentOnce(Keys keyData)
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid.CurrentCell = grid[0, 0];

        Assert.False(grid.ProcessInsertKey(keyData));
        Assert.Equal(1, grid.ClipboardContentRequests);
    }

    // Scenario: F3 sorts by the current column when it is sortable, toggling ascending then descending on repeated
    // presses, and is unhandled when the current column cannot be sorted.
    [WinFormsFact]
    public void DataGridView_ProcessF3Key_SortsSortableCurrentColumn()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid[1, 0].Value = "b";
        grid[1, 1].Value = "c";
        grid[1, 2].Value = "a";
        grid.CurrentCell = grid[0, 0];

        Assert.False(grid.CallProcessDataGridViewKey(new KeyEventArgs(Keys.F3)));
        Assert.Null(grid.SortedColumn);

        grid.Columns[1].SortMode = DataGridViewColumnSortMode.Automatic;
        grid.CurrentCell = grid[1, 0];

        Assert.True(grid.CallProcessDataGridViewKey(new KeyEventArgs(Keys.F3)));
        Assert.Same(grid.Columns[1], grid.SortedColumn);
        Assert.Equal(SortOrder.Ascending, grid.SortOrder);
        Assert.Equal(["a", "b", "c"], grid.Rows.Cast<DataGridViewRow>().Select(r => r.Cells[1].Value));

        Assert.True(grid.CallProcessDataGridViewKey(new KeyEventArgs(Keys.F3)));
        Assert.Equal(SortOrder.Descending, grid.SortOrder);
        Assert.Equal(["c", "b", "a"], grid.Rows.Cast<DataGridViewRow>().Select(r => r.Cells[1].Value));
    }

    // Scenario: ProcessDataGridViewKey dispatches navigation keys to the matching hook, leaves unrelated keys
    // unhandled, and ProcessDialogKey routes Enter and Tab to the grid's navigation.
    [WinFormsFact]
    public void DataGridView_ProcessDataGridViewKeyAndDialogKey_DispatchToNavigationHooks()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid.CurrentCell = grid[0, 0];

        Assert.True(grid.CallProcessDataGridViewKey(new KeyEventArgs(Keys.Down)));
        Assert.Equal(new Point(0, 1), grid.CurrentCellAddress);
        Assert.True(grid.CallProcessDataGridViewKey(new KeyEventArgs(Keys.End)));
        Assert.Equal(new Point(2, 1), grid.CurrentCellAddress);

        Assert.False(grid.CallProcessDataGridViewKey(new KeyEventArgs(Keys.B)));
        Assert.False(grid.CallProcessDataGridViewKey(new KeyEventArgs(Keys.F10)));
        Assert.Equal(new Point(2, 1), grid.CurrentCellAddress);

        Assert.True(grid.CallProcessDialogKey(Keys.Enter));
        Assert.Equal(new Point(2, 2), grid.CurrentCellAddress);

        grid.CurrentCell = grid[0, 0];
        Assert.True(grid.CallProcessDialogKey(Keys.Tab));
        Assert.Equal(new Point(1, 0), grid.CurrentCellAddress);
    }

    // Scenario: IsInputKey claims grid navigation keys (so they reach the grid instead of dialog processing),
    // rejects Alt combinations, and claims Escape only when there is something to cancel.
    [WinFormsTheory]
    [InlineData(Keys.Up, true)]
    [InlineData(Keys.Down, true)]
    [InlineData(Keys.Left, true)]
    [InlineData(Keys.Right, true)]
    [InlineData(Keys.Home, true)]
    [InlineData(Keys.End, true)]
    [InlineData(Keys.Next, true)]
    [InlineData(Keys.Prior, true)]
    [InlineData(Keys.Enter, true)]
    [InlineData(Keys.Delete, true)]
    [InlineData(Keys.D0, true)]
    [InlineData(Keys.NumPad0, true)]
    [InlineData(Keys.F2, true)]
    [InlineData(Keys.F3, true)]
    [InlineData(Keys.Control | Keys.A, true)]
    [InlineData(Keys.Control | Keys.C, true)]
    [InlineData(Keys.Control | Keys.Insert, true)]
    [InlineData(Keys.Alt | Keys.Down, false)]
    [InlineData(Keys.Alt | Keys.Enter, false)]
    [InlineData(Keys.A, false)]
    [InlineData(Keys.Control | Keys.Shift | Keys.A, false)]
    [InlineData(Keys.Escape, false)]
    [InlineData(Keys.Shift | Keys.Space, false)]
    public void DataGridView_IsInputKey_ReturnsExpected(Keys keyData, bool expected)
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid.CurrentCell = grid[0, 0];

        Assert.Equal(expected, grid.CallIsInputKey(keyData));
    }

    // Scenario: Tab is an input key only when the grid would move to another cell: with StandardTab off plain
    // Tab/Shift+Tab qualify away from the last/first cell, and with StandardTab on only the Ctrl variants qualify.
    [WinFormsTheory]
    [InlineData(false, 1, Keys.Tab, true)]
    [InlineData(false, 1, Keys.Shift | Keys.Tab, true)]
    [InlineData(false, 1, Keys.Control | Keys.Tab, false)]
    [InlineData(false, 2, Keys.Tab, false)]
    [InlineData(false, 0, Keys.Shift | Keys.Tab, false)]
    [InlineData(true, 1, Keys.Tab, false)]
    [InlineData(true, 1, Keys.Control | Keys.Tab, true)]
    [InlineData(true, 1, Keys.Control | Keys.Shift | Keys.Tab, true)]
    [InlineData(true, 2, Keys.Control | Keys.Tab, false)]
    [InlineData(true, 0, Keys.Control | Keys.Shift | Keys.Tab, false)]
    public void DataGridView_IsInputKey_TabDependsOnStandardTabAndPosition(bool standardTab, int cellIndex, Keys keyData, bool expected)
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid.StandardTab = standardTab;
        grid.CurrentCell = cellIndex switch
        {
            0 => grid[0, 0],
            1 => grid[1, 1],
            _ => grid[2, 2]
        };

        Assert.Equal(expected, grid.CallIsInputKey(keyData));
    }

    // Scenario: Escape becomes an input key once an editing control is shown, and Shift+Space becomes one in
    // header selection modes when there is a current cell.
    [WinFormsFact]
    public void DataGridView_IsInputKey_DependsOnEditingAndSelectionState()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, DataGridViewSelectionMode.RowHeaderSelect);
        grid.CurrentCell = grid[0, 0];

        Assert.True(grid.CallIsInputKey(Keys.Shift | Keys.Space));
        Assert.False(grid.CallIsInputKey(Keys.Escape));

        Assert.True(grid.BeginEdit(selectAll: false));
        Assert.True(grid.CallIsInputKey(Keys.Escape));

        grid.CancelEdit();
        grid.EndEdit();
        grid.CurrentCell = null;
        Assert.False(grid.CallIsInputKey(Keys.Shift | Keys.Space));
    }

    // Scenario: A subclass overriding OnCurrentCellChanged/OnSelectionChanged is called for each change, and the
    // public events are raised only when the override calls the base implementation.
    [WinFormsTheory]
    [BoolData]
    public void DataGridView_OnCurrentCellAndSelectionChanged_OverrideControlsEventRaising(bool callBase)
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        grid.CurrentCell = null;
        grid.ClearSelection();
        grid.CallBase = callBase;
        grid.OverrideCalls.Clear();
        int currentCellChangedCount = 0;
        int selectionChangedCount = 0;
        grid.CurrentCellChanged += (sender, e) =>
        {
            Assert.Same(grid, sender);
            currentCellChangedCount++;
        };
        grid.SelectionChanged += (sender, e) =>
        {
            Assert.Same(grid, sender);
            selectionChangedCount++;
        };

        grid.CurrentCell = grid[1, 1];

        Assert.Contains(nameof(DataGridView.CurrentCellChanged), grid.OverrideCalls);
        Assert.Contains(nameof(DataGridView.SelectionChanged), grid.OverrideCalls);
        Assert.Equal(callBase ? 1 : 0, currentCellChangedCount);
        Assert.Equal(callBase ? 1 : 0, selectionChangedCount);
    }

    // Scenario: RowsAdded and RowsRemoved report the first affected row index and the number of rows, and a
    // subclass that does not call the base OnRowsAdded/OnRowsRemoved suppresses the public events.
    [WinFormsTheory]
    [BoolData]
    public void DataGridView_OnRowsAddedAndRemoved_ReportRangeAndHonorOverride(bool callBase)
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, rowCount: 1);
        grid.CallBase = callBase;
        grid.RowsAddedOverrideArgs.Clear();
        List<(int Index, int Count)> added = [];
        List<(int Index, int Count)> removed = [];
        grid.RowsAdded += (sender, e) => added.Add((e.RowIndex, e.RowCount));
        grid.RowsRemoved += (sender, e) => removed.Add((e.RowIndex, e.RowCount));

        grid.Rows.Add(2);
        grid.Rows.RemoveAt(2);

        Assert.Equal([(1, 2)], grid.RowsAddedOverrideArgs);
        Assert.Equal([(2, 1)], grid.RowsRemovedOverrideArgs);
        Assert.Equal(callBase ? [(1, 2)] : [], added);
        Assert.Equal(callBase ? [(2, 1)] : [], removed);
        Assert.Equal(2, grid.RowCount);
    }

    // Scenario: Protected cell-event hooks validate that the event args address an existing column and row.
    [WinFormsTheory]
    [InlineData(nameof(DataGridView.CellClick))]
    [InlineData(nameof(DataGridView.CellValueChanged))]
    [InlineData(nameof(DataGridView.CellEnter))]
    public void DataGridView_OnCellEventHooks_IndexOutOfRange_Throws(string hook)
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        int eventCount = 0;
        grid.CellClick += (sender, e) => eventCount++;
        grid.CellValueChanged += (sender, e) => eventCount++;
        grid.CellEnter += (sender, e) => eventCount++;

        Assert.Throws<ArgumentOutOfRangeException>("e.ColumnIndex", () => grid.InvokeCellHook(hook, new DataGridViewCellEventArgs(3, 0)));
        Assert.Throws<ArgumentOutOfRangeException>("e.RowIndex", () => grid.InvokeCellHook(hook, new DataGridViewCellEventArgs(0, 3)));
        Assert.Equal(0, eventCount);

        grid.InvokeCellHook(hook, new DataGridViewCellEventArgs(2, 2));
        Assert.Equal(1, eventCount);
    }

    // Scenario: Protected band-event hooks reject event args whose column or row belongs to no grid or another grid.
    [WinFormsFact]
    public void DataGridView_OnBandEventHooks_ForeignBand_ThrowsArgumentException()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        using DataGridViewTextBoxColumn foreignColumn = new();
        using DataGridViewRow foreignRow = new();
        int eventCount = 0;
        grid.ColumnAdded += (sender, e) => eventCount++;
        grid.UserAddedRow += (sender, e) => eventCount++;
        grid.NewRowNeeded += (sender, e) => eventCount++;
        grid.RowUnshared += (sender, e) => eventCount++;

        Assert.Throws<ArgumentException>(() => grid.CallOnColumnAdded(new DataGridViewColumnEventArgs(foreignColumn)));
        Assert.Throws<ArgumentException>("e.Row", () => grid.CallOnUserAddedRow(new DataGridViewRowEventArgs(foreignRow)));
        Assert.Throws<ArgumentException>("e.Row", () => grid.CallOnNewRowNeeded(new DataGridViewRowEventArgs(foreignRow)));
        Assert.Throws<ArgumentException>("e.Row", () => grid.CallOnRowUnshared(new DataGridViewRowEventArgs(foreignRow)));

        using DataGridView otherGrid = new() { AllowUserToAddRows = false, ColumnCount = 1, RowCount = 1 };
        DataGridViewColumn otherColumn = otherGrid.Columns[0];
        DataGridViewRow otherRow = otherGrid.Rows[0];
        Assert.Same(otherGrid, otherRow.DataGridView);
        Assert.Throws<ArgumentException>(() => grid.CallOnColumnAdded(new DataGridViewColumnEventArgs(otherColumn)));
        Assert.Throws<ArgumentException>("e.Row", () => grid.CallOnUserAddedRow(new DataGridViewRowEventArgs(otherRow)));
        Assert.Throws<ArgumentException>("e.Row", () => grid.CallOnNewRowNeeded(new DataGridViewRowEventArgs(otherRow)));
        Assert.Throws<ArgumentException>("e.Row", () => grid.CallOnRowUnshared(new DataGridViewRowEventArgs(otherRow)));
        Assert.Equal(0, eventCount);

        grid.CallOnColumnAdded(new DataGridViewColumnEventArgs(grid.Columns[0]));
        grid.CallOnRowUnshared(new DataGridViewRowEventArgs(grid.Rows[0]));
        Assert.Equal(2, eventCount);
    }

    // Scenario: The Delete key raises UserDeletingRow with the selected row; canceling keeps the row, and an
    // uncanceled deletion removes it and raises UserDeletedRow with the detached row.
    [WinFormsFact]
    public void DataGridView_ProcessDeleteKey_UserDeletingRowCancelAndDeletedRowArgs()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, DataGridViewSelectionMode.FullRowSelect);
        DataGridViewRow target = grid.Rows[1];
        grid.CurrentCell = grid[0, 1];
        bool cancel = true;
        List<DataGridViewRow> deleting = [];
        List<DataGridViewRow> deleted = [];
        grid.UserDeletingRow += (sender, e) =>
        {
            deleting.Add(e.Row!);
            e.Cancel = cancel;
        };
        grid.UserDeletedRow += (sender, e) =>
        {
            Assert.Equal(-1, e.Row.Index);
            Assert.Null(e.Row.DataGridView);
            deleted.Add(e.Row);
        };

        Assert.True(grid.ProcessDeleteKey(Keys.Delete));
        Assert.Equal([target], deleting);
        Assert.Empty(deleted);
        Assert.Equal(3, grid.RowCount);
        Assert.Same(target, grid.Rows[1]);

        cancel = false;
        Assert.True(grid.ProcessDeleteKey(Keys.Delete));
        Assert.Equal([target, target], deleting);
        Assert.Equal([target], deleted);
        Assert.Equal(2, grid.RowCount);
        Assert.Equal("0,2", grid[0, 1].Value);
    }

    // Scenario: The Delete key does nothing (and is unhandled) when users cannot delete rows or rows are not
    // selected as whole bands.
    [WinFormsTheory]
    [InlineData(false, DataGridViewSelectionMode.FullRowSelect)]
    [InlineData(true, DataGridViewSelectionMode.CellSelect)]
    [InlineData(true, DataGridViewSelectionMode.FullColumnSelect)]
    public void DataGridView_ProcessDeleteKey_DeletionNotApplicable_ReturnsFalse(bool allowUserToDeleteRows, DataGridViewSelectionMode selectionMode)
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, selectionMode);
        grid.AllowUserToDeleteRows = allowUserToDeleteRows;
        grid.CurrentCell = grid[0, 1];
        int deletingCount = 0;
        grid.UserDeletingRow += (sender, e) => deletingCount++;

        Assert.False(grid.ProcessDeleteKey(Keys.Delete));
        Assert.Equal(0, deletingCount);
        Assert.Equal(3, grid.RowCount);
    }

    // Scenario: Display-rectangle helpers reject indexes outside the grid (only -1 is allowed for headers in
    // GetCellDisplayRectangle).
    [WinFormsFact]
    public void DataGridView_GetDisplayRectangles_InvalidIndex_ThrowsArgumentOutOfRangeException()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);

        Assert.Throws<ArgumentOutOfRangeException>("columnIndex", () => grid.GetCellDisplayRectangle(3, 0, cutOverflow: true));
        Assert.Throws<ArgumentOutOfRangeException>("columnIndex", () => grid.GetCellDisplayRectangle(-2, 0, cutOverflow: true));
        Assert.Throws<ArgumentOutOfRangeException>("rowIndex", () => grid.GetCellDisplayRectangle(0, 3, cutOverflow: true));
        Assert.Throws<ArgumentOutOfRangeException>("rowIndex", () => grid.GetCellDisplayRectangle(0, -2, cutOverflow: true));
        Assert.Throws<ArgumentOutOfRangeException>("columnIndex", () => grid.GetColumnDisplayRectangle(-1, cutOverflow: true));
        Assert.Throws<ArgumentOutOfRangeException>("columnIndex", () => grid.GetColumnDisplayRectangle(3, cutOverflow: true));
        Assert.Throws<ArgumentOutOfRangeException>("rowIndex", () => grid.GetRowDisplayRectangle(-1, cutOverflow: true));
        Assert.Throws<ArgumentOutOfRangeException>("rowIndex", () => grid.GetRowDisplayRectangle(3, cutOverflow: true));
    }

    // Scenario: Before the grid has a handle nothing is laid out, so data cells, columns and rows have empty
    // display rectangles.
    [WinFormsFact]
    public void DataGridView_GetDisplayRectangles_NoHandle_ReturnEmpty()
    {
        using DataGridView grid = new() { ColumnCount = 2, RowCount = 2 };

        Assert.Equal(Rectangle.Empty, grid.GetCellDisplayRectangle(1, 1, cutOverflow: true));
        Assert.Equal(Rectangle.Empty, grid.GetColumnDisplayRectangle(1, cutOverflow: false));
        Assert.Equal(Rectangle.Empty, grid.GetRowDisplayRectangle(1, cutOverflow: false));
        Assert.False(grid.IsHandleCreated);
    }

    // Scenario: A handle-backed grid that has never been shown displays no bands, so its columns and rows are not
    // marked Displayed and every display rectangle for its data cells and bands is empty.
    [WinFormsTheory]
    [BoolData]
    public void DataGridView_GetDisplayRectangles_GridNotDisplayed_ReturnEmpty(bool cutOverflow)
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        Assert.True(grid.IsHandleCreated);
        Assert.False(grid.Visible);

        for (int column = 0; column < grid.ColumnCount; column++)
        {
            Assert.False(grid.Columns[column].Displayed);
            Assert.Equal(Rectangle.Empty, grid.GetColumnDisplayRectangle(column, cutOverflow));
        }

        for (int row = 0; row < grid.RowCount; row++)
        {
            Assert.False(grid.Rows[row].Displayed);
            Assert.Equal(Rectangle.Empty, grid.GetRowDisplayRectangle(row, cutOverflow));
            Assert.Equal(Rectangle.Empty, grid.GetCellDisplayRectangle(1, row, cutOverflow));
        }
    }

    // Scenario: A cell subclass's GetContentBounds, GetErrorIconBounds and GetPreferredSize overrides drive the
    // public ContentBounds, ErrorIconBounds and PreferredSize helpers, receiving the cell's row and inherited style.
    [WinFormsFact]
    public void DataGridViewCell_BoundsAndSizeOverrides_DrivePublicHelpers()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, rowCount: 0);
        using DataGridViewColumn column = new(new CustomSizingCell()) { Name = "Custom" };
        grid.Columns.Add(column);
        grid.RowCount = 2;
        grid.Rows[1].DefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
        grid.Rows[1].DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        CustomSizingCell cell = (CustomSizingCell)grid[3, 1];

        Assert.Equal(CustomSizingCell.ContentBoundsResult, cell.ContentBounds);
        Assert.Equal(1, cell.LastRowIndex);
        Assert.Equal(DataGridViewContentAlignment.BottomRight, cell.LastAlignment);
        Assert.Equal(DataGridViewTriState.True, cell.LastWrapMode);

        CustomSizingCell otherRowCell = (CustomSizingCell)grid[3, 0];
        Assert.Equal(CustomSizingCell.ContentBoundsResult, otherRowCell.ContentBounds);
        Assert.Equal(0, otherRowCell.LastRowIndex);
        Assert.NotEqual(DataGridViewContentAlignment.BottomRight, otherRowCell.LastAlignment);
        Assert.Equal(CustomSizingCell.ErrorIconBoundsResult, cell.ErrorIconBounds);
        Assert.Equal(CustomSizingCell.PreferredSizeResult, cell.PreferredSize);
        Assert.Equal(Size.Empty, cell.LastConstraintSize);
        Assert.Equal(CustomSizingCell.ContentBoundsResult, cell.GetContentBounds(1));
    }

    // Scenario: A shared cell (whose own RowIndex is -1) passes the row index supplied to GetContentBounds(int) to
    // the override and resolves that row's inherited style, so alternating rows see the alternating style.
    [WinFormsFact]
    public void DataGridViewCell_GetContentBounds_SharedCell_UsesSuppliedRowIndex()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, rowCount: 0);
        using DataGridViewColumn column = new(new CustomSizingCell()) { Name = "Custom" };
        grid.Columns.Add(column);
        grid.AlternatingRowsDefaultCellStyle.Alignment = DataGridViewContentAlignment.TopCenter;
        grid.RowCount = 3;
        CustomSizingCell sharedCell = (CustomSizingCell)grid.Rows.SharedRow(1).Cells[3];
        Assert.Equal(-1, sharedCell.RowIndex);

        Assert.Equal(CustomSizingCell.ContentBoundsResult, sharedCell.GetContentBounds(1));
        Assert.Equal(1, sharedCell.LastRowIndex);
        Assert.Equal(DataGridViewContentAlignment.TopCenter, sharedCell.LastAlignment);

        Assert.Equal(CustomSizingCell.ContentBoundsResult, sharedCell.GetContentBounds(2));
        Assert.Equal(2, sharedCell.LastRowIndex);
        Assert.NotEqual(DataGridViewContentAlignment.TopCenter, sharedCell.LastAlignment);
        Assert.Equal(-1, grid.Rows.SharedRow(1).Index);
    }

    // Scenario: DataGridViewRow.GetPreferredHeight uses the cells' GetPreferredSize overrides; a fixed width passes
    // the column width as the constraint, and AutoResizeRow applies the preferred height to the row.
    [WinFormsFact]
    public void DataGridViewRow_GetPreferredHeight_UsesCellOverrideAndAutoResizeAppliesIt()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, rowCount: 0);
        using DataGridViewColumn column = new(new CustomSizingCell()) { Name = "Custom" };
        grid.Columns.Add(column);
        grid.RowCount = 1;
        DataGridViewRow row = grid.Rows[0];
        CustomSizingCell cell = (CustomSizingCell)row.Cells[3];

        int preferredHeight = row.GetPreferredHeight(0, DataGridViewAutoSizeRowMode.AllCellsExceptHeader, fixedWidth: true);

        Assert.Equal(CustomSizingCell.PreferredSizeResult.Height, preferredHeight);
        Assert.Equal(new Size(column.Width, 0), cell.LastConstraintSize);

        grid.AutoResizeRow(0, DataGridViewAutoSizeRowMode.AllCellsExceptHeader);
        Assert.Equal(preferredHeight, row.Height);
    }

    // Scenario: DataGridViewColumn.GetPreferredWidth uses the cells' GetPreferredSize overrides, and
    // AutoResizeColumn applies the preferred width to the column.
    [WinFormsFact]
    public void DataGridViewColumn_GetPreferredWidth_UsesCellOverrideAndAutoResizeAppliesIt()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, rowCount: 0);
        using DataGridViewColumn column = new(new CustomSizingCell()) { Name = "Custom" };
        grid.Columns.Add(column);
        grid.RowCount = 2;

        int preferredWidth = column.GetPreferredWidth(DataGridViewAutoSizeColumnMode.AllCellsExceptHeader, fixedHeight: true);

        Assert.Equal(CustomSizingCell.PreferredSizeResult.Width, preferredWidth);

        grid.AutoResizeColumn(3, DataGridViewAutoSizeColumnMode.AllCellsExceptHeader);
        Assert.Equal(preferredWidth, column.Width);
    }

    // Scenario: DataGridViewRow.GetPreferredHeight validates the sizing mode, returns -1 for a row outside a grid,
    // and rejects row indexes outside the grid.
    [WinFormsFact]
    public void DataGridViewRow_GetPreferredHeight_InvalidArguments()
    {
        using DataGridViewRow detachedRow = new();
        Assert.Throws<InvalidEnumArgumentException>("autoSizeRowMode", () => detachedRow.GetPreferredHeight(0, (DataGridViewAutoSizeRowMode)4, fixedWidth: true));
        Assert.Throws<InvalidEnumArgumentException>("autoSizeRowMode", () => detachedRow.GetPreferredHeight(0, (DataGridViewAutoSizeRowMode)8, fixedWidth: true));
        Assert.Equal(-1, detachedRow.GetPreferredHeight(-1, DataGridViewAutoSizeRowMode.AllCells, fixedWidth: true));

        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        DataGridViewRow row = grid.Rows[0];
        Assert.Throws<ArgumentOutOfRangeException>("rowIndex", () => row.GetPreferredHeight(-1, DataGridViewAutoSizeRowMode.AllCells, fixedWidth: true));
        Assert.Throws<ArgumentOutOfRangeException>("rowIndex", () => row.GetPreferredHeight(3, DataGridViewAutoSizeRowMode.AllCells, fixedWidth: true));
    }

    // Scenario: Wrapped multi-line text needs a taller preferred row than single-line text, and RowHeader mode only
    // considers the header cell, so it ignores the multi-line data cell.
    [WinFormsFact]
    public void DataGridViewRow_GetPreferredHeight_ReflectsCellContentAndMode()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, rowCount: 2);
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid[0, 1].Value = "line1\r\nline2\r\nline3";

        int singleLine = grid.Rows[0].GetPreferredHeight(0, DataGridViewAutoSizeRowMode.AllCellsExceptHeader, fixedWidth: true);
        int multiLine = grid.Rows[1].GetPreferredHeight(1, DataGridViewAutoSizeRowMode.AllCellsExceptHeader, fixedWidth: true);
        int headerOnly = grid.Rows[1].GetPreferredHeight(1, DataGridViewAutoSizeRowMode.RowHeader, fixedWidth: true);

        Assert.True(singleLine > 0);
        Assert.True(multiLine > singleLine);
        Assert.True(headerOnly < multiLine);
        Assert.True(grid.Rows[1].GetPreferredHeight(1, DataGridViewAutoSizeRowMode.AllCells, fixedWidth: true) >= multiLine);
    }

    // Scenario: A row subclass's CreateAccessibilityInstance supplies its AccessibilityObject, which is created once and cached.
    [WinFormsFact]
    public void DataGridViewRow_CreateAccessibilityInstanceOverride_IsUsedAndCached()
    {
        using CustomAccessibilityRow row = new();

        AccessibleObject accessibleObject = row.AccessibilityObject;

        Assert.Same(row.Result, accessibleObject);
        Assert.Same(accessibleObject, row.AccessibilityObject);
        Assert.Equal(1, row.CreateCount);
    }

    // Scenario: Header cell subclasses' CreateAccessibilityInstance overrides supply the header AccessibilityObject.
    [WinFormsFact]
    public void DataGridViewHeaderCells_CreateAccessibilityInstanceOverride_IsUsed()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form);
        CustomAccessibilityColumnHeaderCell columnHeader = new();
        CustomAccessibilityRowHeaderCell rowHeader = new();
        grid.Columns[0].HeaderCell = columnHeader;
        grid.Rows[0].HeaderCell = rowHeader;

        Assert.Same(columnHeader.Result, grid.Columns[0].HeaderCell.AccessibilityObject);
        Assert.Same(rowHeader.Result, grid.Rows[0].HeaderCell.AccessibilityObject);
        Assert.Same(columnHeader.Result, columnHeader.AccessibilityObject);
        Assert.Same(rowHeader.Result, rowHeader.AccessibilityObject);
    }

    // Scenario: A grid subclass's CreateAccessibilityInstance supplies the grid AccessibilityObject, which is cached.
    [WinFormsFact]
    public void DataGridView_CreateAccessibilityInstanceOverride_IsUsedAndCached()
    {
        using CustomAccessibilityGrid grid = new();

        AccessibleObject accessibleObject = grid.AccessibilityObject;

        Assert.Same(grid.Result, accessibleObject);
        Assert.Same(accessibleObject, grid.AccessibilityObject);
        Assert.Equal(1, grid.CreateCount);
    }

    // Scenario: SelectedCells/SelectedRows/SelectedColumns return a new snapshot view on each access: earlier
    // snapshots do not change when the selection changes, while their items are the grid's live elements.
    [WinFormsFact]
    public void DataGridView_SelectedCollections_AreSnapshotViewsOfLiveElements()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, DataGridViewSelectionMode.RowHeaderSelect);
        grid.ClearSelection();
        grid.Rows[0].Selected = true;

        DataGridViewSelectedRowCollection rows = grid.SelectedRows;
        DataGridViewSelectedCellCollection cells = grid.SelectedCells;
        DataGridViewCell[] row0Cells = grid.Rows[0].Cells.Cast<DataGridViewCell>().ToArray();
        DataGridViewCell[] row1Cells = grid.Rows[1].Cells.Cast<DataGridViewCell>().ToArray();

        Assert.NotSame(rows, grid.SelectedRows);
        Assert.NotSame(cells, grid.SelectedCells);
        Assert.Same(grid.Rows[0], Assert.Single(rows.Cast<DataGridViewRow>()));
        Assert.Equal(3, cells.Count);
        Assert.All(row0Cells, cell => Assert.Contains(cell, cells.Cast<DataGridViewCell>()));

        grid.Rows[1].Selected = true;
        grid.Rows[0].Selected = false;

        Assert.Same(grid.Rows[0], Assert.Single(rows.Cast<DataGridViewRow>()));
        Assert.Equal(3, cells.Count);
        Assert.All(row0Cells, cell => Assert.Contains(cell, cells.Cast<DataGridViewCell>()));
        Assert.All(row1Cells, cell => Assert.DoesNotContain(cell, cells.Cast<DataGridViewCell>()));
        Assert.Same(grid.Rows[1], Assert.Single(grid.SelectedRows.Cast<DataGridViewRow>()));
        DataGridViewSelectedCellCollection freshCells = grid.SelectedCells;
        Assert.Equal(3, freshCells.Count);
        Assert.All(row1Cells, cell => Assert.Contains(cell, freshCells.Cast<DataGridViewCell>()));

        // Items are the grid's own rows, so editing through the snapshot edits the grid.
        rows[0].Cells[0].Value = "edited";
        Assert.Equal("edited", grid[0, 0].Value);

        grid.SelectionMode = DataGridViewSelectionMode.ColumnHeaderSelect;
        grid.Columns[2].Selected = true;
        DataGridViewSelectedColumnCollection columns = grid.SelectedColumns;
        grid.Columns[2].Selected = false;

        Assert.Same(grid.Columns[2], Assert.Single(columns.Cast<DataGridViewColumn>()));
        Assert.Empty(grid.SelectedColumns);
        Assert.NotSame(columns, grid.SelectedColumns);
    }

    // Scenario: Removing a selected row from the grid does not alter an earlier SelectedRows snapshot; a new
    // snapshot omits the removed row, which is detached from the grid.
    [WinFormsFact]
    public void DataGridView_SelectedRows_SnapshotUnaffectedByRowRemoval()
    {
        using Form form = new();
        using ExtensibilityGrid grid = CreateGrid(form, DataGridViewSelectionMode.FullRowSelect);
        grid.ClearSelection();
        DataGridViewRow removedRow = grid.Rows[1];
        grid.Rows[1].Selected = true;
        grid.Rows[2].Selected = true;
        DataGridViewSelectedRowCollection snapshot = grid.SelectedRows;

        grid.Rows.Remove(removedRow);

        Assert.Equal(2, snapshot.Count);
        Assert.Contains(removedRow, snapshot.Cast<DataGridViewRow>());
        Assert.Null(removedRow.DataGridView);
        Assert.DoesNotContain(removedRow, grid.SelectedRows.Cast<DataGridViewRow>());
        Assert.Same(grid.Rows[1], Assert.Single(grid.SelectedRows.Cast<DataGridViewRow>()));
    }

    private sealed class ExtensibilityGrid : DataGridView
    {
        public bool CallBase { get; set; } = true;

        public List<string> OverrideCalls { get; } = [];

        public List<(int Index, int Count)> RowsAddedOverrideArgs { get; } = [];

        public List<(int Index, int Count)> RowsRemovedOverrideArgs { get; } = [];

        public int ClipboardContentRequests { get; private set; }

        // Copy-hook tests must never reach the system clipboard; producing no content keeps ProcessInsertKey
        // from calling Clipboard.SetDataObject while the counter reveals an unexpected copy attempt.
        public override DataObject? GetClipboardContent()
        {
            ClipboardContentRequests++;
            return null;
        }

        public new bool ProcessAKey(Keys keyData) => base.ProcessAKey(keyData);

        public new bool ProcessDeleteKey(Keys keyData) => base.ProcessDeleteKey(keyData);

        public new bool ProcessDownKey(Keys keyData) => base.ProcessDownKey(keyData);

        public new bool ProcessEndKey(Keys keyData) => base.ProcessEndKey(keyData);

        public new bool ProcessEnterKey(Keys keyData) => base.ProcessEnterKey(keyData);

        public new bool ProcessEscapeKey(Keys keyData) => base.ProcessEscapeKey(keyData);

        public new bool ProcessF2Key(Keys keyData) => base.ProcessF2Key(keyData);

        public new bool ProcessHomeKey(Keys keyData) => base.ProcessHomeKey(keyData);

        public new bool ProcessInsertKey(Keys keyData) => base.ProcessInsertKey(keyData);

        public new bool ProcessLeftKey(Keys keyData) => base.ProcessLeftKey(keyData);

        public new bool ProcessNextKey(Keys keyData) => base.ProcessNextKey(keyData);

        public new bool ProcessPriorKey(Keys keyData) => base.ProcessPriorKey(keyData);

        public new bool ProcessRightKey(Keys keyData) => base.ProcessRightKey(keyData);

        public new bool ProcessSpaceKey(Keys keyData) => base.ProcessSpaceKey(keyData);

        public new bool ProcessTabKey(Keys keyData) => base.ProcessTabKey(keyData);

        public new bool ProcessUpKey(Keys keyData) => base.ProcessUpKey(keyData);

        public new bool ProcessZeroKey(Keys keyData) => base.ProcessZeroKey(keyData);

        public bool CallProcessDataGridViewKey(KeyEventArgs e) => ProcessDataGridViewKey(e);

        public bool CallProcessDialogKey(Keys keyData) => ProcessDialogKey(keyData);

        public bool CallIsInputKey(Keys keyData) => IsInputKey(keyData);

        public void CallOnColumnAdded(DataGridViewColumnEventArgs e) => OnColumnAdded(e);

        public void CallOnUserAddedRow(DataGridViewRowEventArgs e) => OnUserAddedRow(e);

        public void CallOnNewRowNeeded(DataGridViewRowEventArgs e) => OnNewRowNeeded(e);

        public void CallOnRowUnshared(DataGridViewRowEventArgs e) => OnRowUnshared(e);

        public void InvokeCellHook(string hook, DataGridViewCellEventArgs e)
        {
            switch (hook)
            {
                case nameof(CellClick):
                    OnCellClick(e);
                    break;
                case nameof(CellValueChanged):
                    OnCellValueChanged(e);
                    break;
                case nameof(CellEnter):
                    OnCellEnter(e);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(hook));
            }
        }

        protected override void OnCurrentCellChanged(EventArgs e)
        {
            OverrideCalls.Add(nameof(CurrentCellChanged));
            if (CallBase)
            {
                base.OnCurrentCellChanged(e);
            }
        }

        protected override void OnSelectionChanged(EventArgs e)
        {
            OverrideCalls.Add(nameof(SelectionChanged));
            if (CallBase)
            {
                base.OnSelectionChanged(e);
            }
        }

        protected override void OnRowsAdded(DataGridViewRowsAddedEventArgs e)
        {
            RowsAddedOverrideArgs.Add((e.RowIndex, e.RowCount));
            if (CallBase)
            {
                base.OnRowsAdded(e);
            }
        }

        protected override void OnRowsRemoved(DataGridViewRowsRemovedEventArgs e)
        {
            RowsRemovedOverrideArgs.Add((e.RowIndex, e.RowCount));
            if (CallBase)
            {
                base.OnRowsRemoved(e);
            }
        }
    }

    // Text cell whose bounds and sizing hooks return fixed values and record the arguments they receive.
    private class CustomSizingCell : DataGridViewTextBoxCell
    {
        public static Rectangle ContentBoundsResult { get; } = new(1, 2, 3, 4);

        public static Rectangle ErrorIconBoundsResult { get; } = new(5, 6, 7, 8);

        public static Size PreferredSizeResult { get; } = new(123, 45);

        public int LastRowIndex { get; private set; } = int.MinValue;

        // Style values are captured during the call because the grid reuses one placeholder style object.
        public DataGridViewContentAlignment LastAlignment { get; private set; }

        public DataGridViewTriState LastWrapMode { get; private set; }

        public Size? LastConstraintSize { get; private set; }

        protected override Rectangle GetContentBounds(Graphics graphics, DataGridViewCellStyle cellStyle, int rowIndex)
        {
            LastRowIndex = rowIndex;
            LastAlignment = cellStyle.Alignment;
            LastWrapMode = cellStyle.WrapMode;
            return ContentBoundsResult;
        }

        protected override Rectangle GetErrorIconBounds(Graphics graphics, DataGridViewCellStyle cellStyle, int rowIndex) => ErrorIconBoundsResult;

        protected override Size GetPreferredSize(Graphics graphics, DataGridViewCellStyle cellStyle, int rowIndex, Size constraintSize)
        {
            LastConstraintSize = constraintSize;
            return PreferredSizeResult;
        }
    }

    private class CustomAccessibilityRow : DataGridViewRow
    {
        public AccessibleObject Result { get; } = new();

        public int CreateCount { get; private set; }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            CreateCount++;
            return Result;
        }
    }

    private class CustomAccessibilityColumnHeaderCell : DataGridViewColumnHeaderCell
    {
        public AccessibleObject Result { get; } = new();

        protected override AccessibleObject CreateAccessibilityInstance() => Result;
    }

    private class CustomAccessibilityRowHeaderCell : DataGridViewRowHeaderCell
    {
        public AccessibleObject Result { get; } = new();

        protected override AccessibleObject CreateAccessibilityInstance() => Result;
    }

    private class CustomAccessibilityGrid : DataGridView
    {
        public AccessibleObject Result { get; } = new();

        public int CreateCount { get; private set; }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            CreateCount++;
            return Result;
        }
    }
}
