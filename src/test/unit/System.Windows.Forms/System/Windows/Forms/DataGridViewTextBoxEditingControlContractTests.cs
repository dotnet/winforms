// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

public class DataGridViewTextBoxEditingControlContractTests
{
    public static TheoryData<RightToLeft, int, int, Keys, bool> HorizontalCaret_TestData() => new()
    {
        // Left-to-right: Right goes to the grid only with a collapsed caret at the end of the text.
        { RightToLeft.No, 3, 0, Keys.Right, false },
        { RightToLeft.No, 1, 0, Keys.Right, true },
        { RightToLeft.No, 0, 0, Keys.Right, true },
        { RightToLeft.No, 0, 3, Keys.Right, true },
        { RightToLeft.No, 3, 0, Keys.Right | Keys.Shift, false },
        { RightToLeft.No, 1, 0, Keys.Right | Keys.Shift, true },

        // Left-to-right: Left goes to the grid only with a collapsed caret at the start of the text.
        { RightToLeft.No, 0, 0, Keys.Left, false },
        { RightToLeft.No, 1, 0, Keys.Left, true },
        { RightToLeft.No, 3, 0, Keys.Left, true },
        { RightToLeft.No, 0, 3, Keys.Left, true },
        { RightToLeft.No, 0, 0, Keys.Left | Keys.Control, false },

        // Right-to-left mirrors the boundaries: Right leaves at the start, Left leaves at the end.
        { RightToLeft.Yes, 0, 0, Keys.Right, false },
        { RightToLeft.Yes, 3, 0, Keys.Right, true },
        { RightToLeft.Yes, 1, 0, Keys.Right, true },
        { RightToLeft.Yes, 0, 3, Keys.Right, true },
        { RightToLeft.Yes, 3, 0, Keys.Left, false },
        { RightToLeft.Yes, 0, 0, Keys.Left, true },
        { RightToLeft.Yes, 1, 0, Keys.Left, true },
        { RightToLeft.Yes, 0, 3, Keys.Left, true },
    };

    // Scenario: with real text, horizontal arrows stay in the editor until the collapsed caret reaches the
    // boundary in the reading direction; at that boundary (or for an RTL-mirrored boundary) the grid decides.
    [WinFormsTheory]
    [MemberData(nameof(HorizontalCaret_TestData))]
    public void EditingControlWantsInputKey_HorizontalArrows_RouteByCaretBoundaryAndDirection(
        RightToLeft rightToLeft, int selectionStart, int selectionLength, Keys keyData, bool editorHandles)
    {
        using DataGridViewTextBoxEditingControl control = new() { RightToLeft = rightToLeft, Text = "abc" };
        control.Select(selectionStart, selectionLength);

        AssertRouting(control, keyData, editorHandles);
        Assert.False(control.IsHandleCreated);
    }

    public static TheoryData<string, int, int, Keys, bool> VerticalCaret_TestData() => new()
    {
        // Down stays in the editor while a line break follows the end of the selection.
        { "ab\r\ncd\r\nef", 1, 0, Keys.Down, true },
        { "ab\r\ncd\r\nef", 5, 0, Keys.Down, true },
        { "ab\r\ncd\r\nef", 0, 2, Keys.Down, true },
        { "ab\r\ncd\r\nef", 9, 0, Keys.Down, false },
        { "ab\r\ncd\r\nef", 0, 10, Keys.Down, false },
        { "abc", 1, 0, Keys.Down, false },

        // Up stays in the editor once the end of the selection reaches the first line break, including a caret
        // at the end of the first line.
        { "ab\r\ncd\r\nef", 1, 0, Keys.Up, false },
        { "ab\r\ncd\r\nef", 2, 0, Keys.Up, true },
        { "ab\r\ncd\r\nef", 3, 0, Keys.Up, true },
        { "ab\r\ncd\r\nef", 4, 0, Keys.Up, true },
        { "ab\r\ncd\r\nef", 0, 4, Keys.Up, true },
        { "ab\r\ncd\r\nef", 10, 0, Keys.Up, true },
        { "abc", 2, 0, Keys.Up, false },
    };

    // Scenario: vertical arrows are kept by the editor only when the caret can still move to another line,
    // otherwise the grid gets the key to move to the neighboring row.
    [WinFormsTheory]
    [MemberData(nameof(VerticalCaret_TestData))]
    public void EditingControlWantsInputKey_VerticalArrows_RouteByLinePosition(
        string text, int selectionStart, int selectionLength, Keys keyData, bool editorHandles)
    {
        using DataGridViewTextBoxEditingControl control = new() { Multiline = true, Text = text };
        control.Select(selectionStart, selectionLength);

        AssertRouting(control, keyData, editorHandles);
        Assert.False(control.IsHandleCreated);
    }

    public static TheoryData<int, int, Keys, bool> HomeEndDelete_TestData() => new()
    {
        // Home/End stay in the editor unless the whole text is already selected.
        { 0, 3, Keys.Home, false },
        { 0, 3, Keys.End, false },
        { 0, 0, Keys.Home, true },
        { 1, 0, Keys.End, true },
        { 1, 1, Keys.Home, true },

        // Delete stays in the editor while there is a selection or text after the caret.
        { 3, 0, Keys.Delete, false },
        { 1, 0, Keys.Delete, true },
        { 0, 0, Keys.Delete, true },
        { 1, 2, Keys.Delete, true },
    };

    // Scenario: Home, End and Delete are only forwarded to the grid when the editor could not act on them.
    [WinFormsTheory]
    [MemberData(nameof(HomeEndDelete_TestData))]
    public void EditingControlWantsInputKey_HomeEndDelete_RouteBySelection(
        int selectionStart, int selectionLength, Keys keyData, bool editorHandles)
    {
        using DataGridViewTextBoxEditingControl control = new() { Text = "abc" };
        control.Select(selectionStart, selectionLength);

        AssertRouting(control, keyData, editorHandles);
        Assert.False(control.IsHandleCreated);
    }

    public static TheoryData<DataGridViewTriState, DataGridViewContentAlignment, HorizontalAlignment, bool> WrapAndAlignment_TestData() => new()
    {
        { DataGridViewTriState.NotSet, DataGridViewContentAlignment.NotSet, HorizontalAlignment.Left, false },
        { DataGridViewTriState.False, DataGridViewContentAlignment.NotSet, HorizontalAlignment.Left, false },
        { DataGridViewTriState.True, DataGridViewContentAlignment.NotSet, HorizontalAlignment.Left, true },
        { DataGridViewTriState.NotSet, DataGridViewContentAlignment.MiddleRight, HorizontalAlignment.Right, false },
        { DataGridViewTriState.True, DataGridViewContentAlignment.TopRight, HorizontalAlignment.Right, false },
    };

    // Scenario: a style that does not request wrapping leaves an existing WordWrap setting alone, an unset alignment
    // maps to left alignment, and only wrapping without a top alignment asks the grid to reposition on edits.
    [WinFormsTheory]
    [MemberData(nameof(WrapAndAlignment_TestData))]
    public void ApplyCellStyleToEditingControl_WrapAndAlignment_FollowStyleRules(
        DataGridViewTriState wrapMode,
        DataGridViewContentAlignment alignment,
        HorizontalAlignment expectedTextAlign,
        bool expectedReposition)
    {
        using DataGridViewTextBoxEditingControl control = new() { WordWrap = true, TextAlign = HorizontalAlignment.Center };

        control.ApplyCellStyleToEditingControl(new DataGridViewCellStyle { WrapMode = wrapMode, Alignment = alignment });

        Assert.True(control.WordWrap);
        Assert.Equal(expectedTextAlign, control.TextAlign);
        Assert.Equal(expectedReposition, control.RepositionEditingControlOnValueChange);
        Assert.False(control.IsHandleCreated);
    }

    // Scenario: the reposition decision is recomputed from every applied style rather than latched.
    [WinFormsFact]
    public void ApplyCellStyleToEditingControl_Reapplied_RecomputesRepositionFlag()
    {
        using DataGridViewTextBoxEditingControl control = new();

        control.ApplyCellStyleToEditingControl(new DataGridViewCellStyle
        {
            WrapMode = DataGridViewTriState.True,
            Alignment = DataGridViewContentAlignment.BottomLeft
        });
        Assert.True(control.RepositionEditingControlOnValueChange);

        control.ApplyCellStyleToEditingControl(new DataGridViewCellStyle
        {
            WrapMode = DataGridViewTriState.True,
            Alignment = DataGridViewContentAlignment.TopLeft
        });
        Assert.False(control.RepositionEditingControlOnValueChange);

        control.ApplyCellStyleToEditingControl(new DataGridViewCellStyle
        {
            WrapMode = DataGridViewTriState.True,
            Alignment = DataGridViewContentAlignment.MiddleCenter
        });
        Assert.True(control.RepositionEditingControlOnValueChange);

        control.ApplyCellStyleToEditingControl(new DataGridViewCellStyle
        {
            WrapMode = DataGridViewTriState.False,
            Alignment = DataGridViewContentAlignment.MiddleCenter
        });
        Assert.False(control.RepositionEditingControlOnValueChange);
    }

    // Scenario: any alpha below 255 (including fully transparent) is made opaque for both the editor and the
    // attached editing panel, while an already opaque style leaves the panel color untouched.
    [WinFormsFact]
    public void ApplyCellStyleToEditingControl_AlphaBoundaries_UpdatePanelOnlyWhenTransparent()
    {
        using DataGridView dataGridView = new();
        using DataGridViewTextBoxEditingControl control = new() { EditingControlDataGridView = dataGridView };
        dataGridView.EditingPanel.BackColor = Color.Red;

        control.ApplyCellStyleToEditingControl(new DataGridViewCellStyle { BackColor = Color.Transparent });
        Assert.Equal(Color.FromArgb(255, 255, 255, 255), control.BackColor);
        Assert.Equal(Color.FromArgb(255, 255, 255, 255), dataGridView.EditingPanel.BackColor);

        control.ApplyCellStyleToEditingControl(new DataGridViewCellStyle { BackColor = Color.FromArgb(254, 10, 20, 30) });
        Assert.Equal(Color.FromArgb(255, 10, 20, 30), control.BackColor);
        Assert.Equal(Color.FromArgb(255, 10, 20, 30), dataGridView.EditingPanel.BackColor);

        control.ApplyCellStyleToEditingControl(new DataGridViewCellStyle { BackColor = Color.Blue });
        Assert.Equal(Color.Blue, control.BackColor);
        Assert.Equal(Color.FromArgb(255, 10, 20, 30), dataGridView.EditingPanel.BackColor);
        Assert.False(control.IsHandleCreated);
        Assert.False(dataGridView.IsHandleCreated);
    }

    // Scenario: BeginEdit prepares the real editor for editing: selectAll selects the whole cell text, otherwise the
    // caret is placed at the end; the editor is not a tab stop and starts clean.
    [WinFormsTheory]
    [BoolData]
    public void EditSession_BeginEdit_PreparesEditorSelection(bool selectAll)
    {
        using Form form = new();
        using EditSessionGrid grid = CreateGrid(form);
        grid.CurrentCell = grid[0, 1];

        Assert.True(grid.BeginEdit(selectAll));

        DataGridViewTextBoxEditingControl editor = Assert.IsType<DataGridViewTextBoxEditingControl>(grid.EditingControl);
        // The form is never shown, so create the editor HWND explicitly to read selection from the native control.
        _ = grid.EditingPanel.Handle;
        _ = editor.Handle;
        Assert.False(editor.TabStop);
        Assert.Same(grid, editor.EditingControlDataGridView);
        Assert.Equal(1, editor.EditingControlRowIndex);
        Assert.Equal("Second", editor.Text);
        Assert.False(editor.EditingControlValueChanged);
        Assert.False(grid.IsCurrentCellDirty);
        Assert.Equal(selectAll ? 0 : 6, editor.SelectionStart);
        Assert.Equal(selectAll ? 6 : 0, editor.SelectionLength);
    }

    // Scenario: changing the editor's text, directly or through EditingControlFormattedValue (including null),
    // flags the editor as changed and notifies the grid once that the current cell became dirty; an incompatible
    // formatted value is rejected without changing the text.
    [WinFormsFact]
    public void EditSession_TextChanges_NotifyGridOfDirtyCell()
    {
        using Form form = new();
        using EditSessionGrid grid = CreateGrid(form);
        List<bool> dirtyStates = [];
        grid.CurrentCellDirtyStateChanged += (s, e) => dirtyStates.Add(grid.IsCurrentCellDirty);
        grid.CurrentCell = grid[0, 0];
        Assert.True(grid.BeginEdit(selectAll: false));
        DataGridViewTextBoxEditingControl editor = Assert.IsType<DataGridViewTextBoxEditingControl>(grid.EditingControl);

        editor.EditingControlFormattedValue = "Changed";

        Assert.Equal("Changed", editor.Text);
        Assert.True(editor.EditingControlValueChanged);
        Assert.True(grid.IsCurrentCellDirty);
        Assert.Equal([true], dirtyStates);
        Assert.Equal("First", grid[0, 0].Value);

        editor.EditingControlFormattedValue = null;

        Assert.Empty(editor.Text);
        Assert.Equal(string.Empty, editor.EditingControlFormattedValue);
        Assert.True(grid.IsCurrentCellDirty);
        Assert.Equal([true], dirtyStates);

        Assert.Throws<InvalidCastException>(() => editor.EditingControlFormattedValue = 42);
        Assert.Empty(editor.Text);

        Assert.True(grid.EndEdit());
        Assert.False(grid.IsCurrentCellDirty);
        Assert.Equal([true, false], dirtyStates);
    }

    // Scenario: the cell style of the edited cell is applied to the real editor: a translucent background is made
    // opaque on both editor and editing panel, alignment maps to TextAlign and wrapping turns on multi-line editing
    // that repositions on value changes.
    [WinFormsFact]
    public void EditSession_BeginEdit_AppliesCellStyleToEditorAndPanel()
    {
        using Form form = new();
        using EditSessionGrid grid = CreateGrid(form);
        grid.Columns[0].DefaultCellStyle.BackColor = Color.FromArgb(128, 10, 20, 30);
        grid.Columns[0].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        grid.Columns[0].DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.CurrentCell = grid[0, 0];

        Assert.True(grid.BeginEdit(selectAll: false));

        DataGridViewTextBoxEditingControl editor = Assert.IsType<DataGridViewTextBoxEditingControl>(grid.EditingControl);
        Assert.Equal(Color.FromArgb(255, 10, 20, 30), editor.BackColor);
        Assert.Equal(Color.FromArgb(255, 10, 20, 30), grid.EditingPanel.BackColor);
        Assert.Equal(HorizontalAlignment.Right, editor.TextAlign);
        Assert.True(editor.WordWrap);
        Assert.True(editor.Multiline);
        Assert.True(editor.AcceptsReturn);
        Assert.True(editor.RepositionEditingControlOnValueChange);
    }

    // Scenario: for a wrapping, vertically centered cell the grid re-centers the editor as the edited text gains
    // or loses lines.
    [WinFormsFact]
    public void EditSession_WrappingMiddleAlignedCell_RepositionsEditorAsTextChanges()
    {
        using Form form = new();
        using EditSessionGrid grid = CreateGrid(form);
        grid.Height = grid.Font.Height * 20;
        grid.Rows[0].Height = grid.Font.Height * 10;
        grid.Columns[0].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        grid.Columns[0].DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.CurrentCell = grid[0, 0];
        Assert.True(grid.BeginEdit(selectAll: false));
        DataGridViewTextBoxEditingControl editor = Assert.IsType<DataGridViewTextBoxEditingControl>(grid.EditingControl);
        Assert.True(editor.RepositionEditingControlOnValueChange);

        editor.Text = "x";
        int singleLineTop = editor.Top;

        editor.Text = "a\r\nb\r\nc\r\nd";
        Assert.True(editor.Top < singleLineTop, $"Expected editor to move up from {singleLineTop}, but it is at {editor.Top}.");

        editor.Text = "x";
        Assert.Equal(singleLineTop, editor.Top);
    }

    // Scenario: in a live edit session the arrow keys leave the editor at the caret boundary of the reading
    // direction, and re-preparing the editor with a full selection keeps them in the editor.
    [WinFormsTheory]
    [InlineData(RightToLeft.No, Keys.Right, Keys.Left)]
    [InlineData(RightToLeft.Yes, Keys.Left, Keys.Right)]
    public void EditSession_ArrowKeys_RouteByCaretBoundary(RightToLeft rightToLeft, Keys leavingKey, Keys stayingKey)
    {
        using Form form = new();
        using EditSessionGrid grid = CreateGrid(form, rightToLeft);
        grid.CurrentCell = grid[0, 0];
        Assert.True(grid.BeginEdit(selectAll: false));
        DataGridViewTextBoxEditingControl editor = Assert.IsType<DataGridViewTextBoxEditingControl>(grid.EditingControl);
        // The form is never shown, so create the editor HWND explicitly to read selection from the native control.
        _ = grid.EditingPanel.Handle;
        _ = editor.Handle;
        Assert.Equal(rightToLeft, editor.RightToLeft);
        Assert.Equal(editor.Text.Length, editor.SelectionStart);

        AssertRouting(editor, leavingKey, editorHandles: false);
        AssertRouting(editor, stayingKey, editorHandles: true);

        editor.PrepareEditingControlForEdit(selectAll: true);

        AssertRouting(editor, leavingKey, editorHandles: true);
        AssertRouting(editor, stayingKey, editorHandles: true);
    }

    private static void AssertRouting(DataGridViewTextBoxEditingControl control, Keys keyData, bool editorHandles)
    {
        // When the editor declines the key, it defers to whether the grid wants it.
        Assert.Equal(editorHandles, control.EditingControlWantsInputKey(keyData, dataGridViewWantsInputKey: true));
        Assert.True(control.EditingControlWantsInputKey(keyData, dataGridViewWantsInputKey: false));
    }

    private static EditSessionGrid CreateGrid(Form form, RightToLeft rightToLeft = RightToLeft.No)
    {
        EditSessionGrid grid = new()
        {
            AllowUserToAddRows = false,
            RightToLeft = rightToLeft,
            Size = new Size(300, 300)
        };
        grid.Columns.Add("Column1", "Column1");
        grid.Rows.Add("First");
        grid.Rows.Add("Second");
        form.Controls.Add(grid);
        _ = form.Handle;
        _ = grid.Handle;
        return grid;
    }

    private sealed class EditSessionGrid : DataGridView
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
