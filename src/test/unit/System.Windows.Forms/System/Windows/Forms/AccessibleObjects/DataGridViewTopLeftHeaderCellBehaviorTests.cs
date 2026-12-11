// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests.AccessibleObjects;

/// <summary>
///  Tests corner-header accessibility against populated, unshown grids.
/// </summary>
public class DataGridViewTopLeftHeaderCellBehaviorTests
{
    [WinFormsFact]
    public void Bounds_FollowOwningHandleLifetime()
    {
        // Bounds use the grid's screen conversion only while its HWND is alive.
        using SubDataGridView grid = new();
        AccessibleObject accessibleObject = grid.TopLeftHeaderCell.AccessibilityObject;
        Assert.Equal(Rectangle.Empty, accessibleObject.Bounds);
        Assert.False(grid.IsHandleCreated);

        grid.CreateControl();
        Assert.Equal(grid.RectangleToScreen(grid.GetCellDisplayRectangle(-1, -1, false)), accessibleObject.Bounds);
        grid.DestroyHandleForTest();
        Assert.Equal(Rectangle.Empty, accessibleObject.Bounds);
        Assert.False(grid.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(RightToLeft.No, "")]
    [InlineData(RightToLeft.Yes, "")]
    [InlineData(RightToLeft.No, 42)]
    [InlineData(RightToLeft.Yes, 42)]
    public void Name_EmptyOrNonStringValue_UsesCornerContract(RightToLeft rightToLeft, object value)
    {
        // Empty strings use the directional corner label; non-string values do not become names.
        using DataGridView grid = new() { RightToLeft = rightToLeft };
        grid.TopLeftHeaderCell.Value = value;
        string expected = value is not string
            ? string.Empty
            : rightToLeft == RightToLeft.No
                ? SR.DataGridView_AccTopLeftColumnHeaderCellName
                : SR.DataGridView_AccTopLeftColumnHeaderCellNameRTL;

        Assert.Equal(expected, grid.TopLeftHeaderCell.AccessibilityObject.Name);
        Assert.Equal(string.Empty, grid.TopLeftHeaderCell.AccessibilityObject.Value);
        Assert.False(grid.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Corner")]
    [InlineData(42)]
    public void Detached_NameAndValue_AreEmpty(object? value)
    {
        // A detached provider never exposes the cell's stored value as its name or value.
        using DataGridViewTopLeftHeaderCell cell = new() { Value = value };

        Assert.Equal(string.Empty, cell.AccessibilityObject.Name);
        Assert.Equal(string.Empty, cell.AccessibilityObject.Value);
        Assert.Equal(string.Empty, cell.AccessibilityObject.DefaultAction);
        cell.AccessibilityObject.DoDefaultAction();
        cell.AccessibilityObject.Select(AccessibleSelection.AddSelection);
    }

    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DefaultAction_RequiresHandleAndMultiSelect(bool createHandle, bool multiSelect)
    {
        // Populated grids prove the action's guards rather than vacuous selection on an empty grid.
        using DataGridView grid = CreateGrid(createHandle, multiSelect);
        grid.ClearSelection();

        grid.TopLeftHeaderCell.AccessibilityObject.DoDefaultAction();

        Assert.Equal(createHandle && multiSelect ? 4 : 0, grid.SelectedCells.Count);
        Assert.Equal(createHandle, grid.IsHandleCreated);
    }

    [WinFormsFact]
    public void State_SelectedTracksVisibleCellsOnly()
    {
        // Unselected hidden cells do not prevent the corner from representing all visible cells.
        using DataGridView grid = CreateGrid(createHandle: true);
        grid.Columns[1].Visible = false;
        grid.Rows[1].Visible = false;
        grid.ClearSelection();
        AccessibleObject accessibleObject = grid.TopLeftHeaderCell.AccessibilityObject;
        Assert.False(accessibleObject.State.HasFlag(AccessibleStates.Selected));

        grid[0, 0].Selected = true;
        Assert.True(accessibleObject.State.HasFlag(AccessibleStates.Selectable));
        Assert.True(accessibleObject.State.HasFlag(AccessibleStates.Selected));
        Assert.False(grid[1, 0].Selected);
        Assert.False(grid[0, 1].Selected);
        Assert.False(grid.AreAllCellsSelected(includeInvisibleCells: true));

        grid.Columns[1].Visible = true;
        Assert.False(accessibleObject.State.HasFlag(AccessibleStates.Selected));
        grid.SelectAll();
        Assert.True(accessibleObject.State.HasFlag(AccessibleStates.Selected));
        grid.ClearSelection();
        Assert.False(accessibleObject.State.HasFlag(AccessibleStates.Selected));
    }

    [WinFormsTheory]
    [InlineData(RightToLeft.No, AccessibleNavigation.Next, true)]
    [InlineData(RightToLeft.No, AccessibleNavigation.Right, true)]
    [InlineData(RightToLeft.No, AccessibleNavigation.Left, false)]
    [InlineData(RightToLeft.Yes, AccessibleNavigation.Next, true)]
    [InlineData(RightToLeft.Yes, AccessibleNavigation.Left, true)]
    [InlineData(RightToLeft.Yes, AccessibleNavigation.Right, false)]
    [InlineData(RightToLeft.No, AccessibleNavigation.Previous, false)]
    [InlineData(RightToLeft.Yes, AccessibleNavigation.Previous, false)]
    [InlineData(RightToLeft.No, AccessibleNavigation.Up, false)]
    [InlineData(RightToLeft.Yes, AccessibleNavigation.Down, false)]
    [InlineData(RightToLeft.No, AccessibleNavigation.FirstChild, false)]
    [InlineData(RightToLeft.Yes, AccessibleNavigation.LastChild, false)]
    [InlineData(RightToLeft.No, (AccessibleNavigation)(-1), false)]
    public void Navigate_UsesDirectionAndFirstVisibleDisplayColumn(RightToLeft rightToLeft, AccessibleNavigation direction, bool forward)
    {
        // Navigation skips a hidden first column and follows display order in either reading direction.
        using DataGridView grid = CreateGrid(createHandle: true);
        grid.Columns.Add(new DataGridViewTextBoxColumn());
        grid.Columns[0].Visible = false;
        grid.Columns[2].DisplayIndex = 1;
        grid.RightToLeft = rightToLeft;
        AccessibleObject accessibleObject = grid.TopLeftHeaderCell.AccessibilityObject;

        Assert.Same(forward ? grid.Columns[2].HeaderCell.AccessibilityObject : null, accessibleObject.Navigate(direction));

        grid.Columns[1].Visible = false;
        grid.Columns[2].Visible = false;
        Assert.Null(accessibleObject.Navigate(direction));
        Assert.True(grid.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(false, true, AccessibleSelection.AddSelection, 1)]
    [InlineData(false, true, AccessibleSelection.RemoveSelection, 1)]
    [InlineData(true, true, AccessibleSelection.AddSelection, 4)]
    [InlineData(true, true, AccessibleSelection.RemoveSelection, 0)]
    [InlineData(true, true, AccessibleSelection.AddSelection | AccessibleSelection.RemoveSelection, 4)]
    [InlineData(true, false, AccessibleSelection.AddSelection, 1)]
    [InlineData(true, false, AccessibleSelection.RemoveSelection, 0)]
    [InlineData(true, false, AccessibleSelection.AddSelection | AccessibleSelection.RemoveSelection, 1)]
    [InlineData(true, true, AccessibleSelection.TakeSelection, 1)]
    [InlineData(true, true, AccessibleSelection.ExtendSelection, 1)]
    [InlineData(true, true, AccessibleSelection.TakeSelection | AccessibleSelection.RemoveSelection, 0)]
    [InlineData(true, true, AccessibleSelection.None, 1)]
    public void Select_RespectsHandleMultiSelectAndFlagPrecedence(bool createHandle, bool multiSelect, AccessibleSelection flags, int expectedCount)
    {
        // Add wins over Remove, but cannot select all when multiselect is disabled.
        using DataGridView grid = CreateGrid(createHandle, multiSelect);
        grid.ClearSelection();
        grid[1, 1].Selected = true;

        grid.TopLeftHeaderCell.AccessibilityObject.Select(flags);

        Assert.Equal(expectedCount, grid.SelectedCells.Count);
        if (expectedCount == 1)
        {
            Assert.Same(grid[1, 1], Assert.Single(grid.SelectedCells.Cast<DataGridViewCell>()));
        }

        Assert.Equal(createHandle, grid.IsHandleCreated);
    }

    [WinFormsTheory]
    [BoolData]
    public void Select_TakeFocus_UsesFirstVisibleCellWithoutClearingSelection(bool createHandle)
    {
        // An unshown grid moves its current cell only with a handle and preserves the existing selection.
        using DataGridView grid = CreateGrid(createHandle);
        grid.Columns.Add(new DataGridViewTextBoxColumn());
        grid.Rows.Add();
        grid.CurrentCell = grid[2, 2];
        grid.Columns[0].Visible = false;
        grid.Rows[0].Visible = false;
        grid.ClearSelection();
        grid[2, 2].Selected = true;

        grid.TopLeftHeaderCell.AccessibilityObject.Select(AccessibleSelection.TakeFocus);

        Assert.Same(createHandle ? grid[1, 1] : grid[2, 2], grid.CurrentCell);
        Assert.Same(grid[2, 2], Assert.Single(grid.SelectedCells.Cast<DataGridViewCell>()));
        Assert.Equal(createHandle, grid.IsHandleCreated);
        Assert.False(grid.Focused);
    }

    private static DataGridView CreateGrid(bool createHandle, bool multiSelect = true)
    {
        DataGridView grid = new()
        {
            AllowUserToAddRows = false,
            ColumnCount = 2,
            RowCount = 2,
            MultiSelect = multiSelect,
            SelectionMode = DataGridViewSelectionMode.CellSelect
        };
        if (createHandle)
        {
            grid.CreateControl();
        }

        return grid;
    }

    /// <summary>
    ///  Exposes handle destruction without displaying a window.
    /// </summary>
    private class SubDataGridView : DataGridView
    {
        public void DestroyHandleForTest() => DestroyHandle();
    }
}
