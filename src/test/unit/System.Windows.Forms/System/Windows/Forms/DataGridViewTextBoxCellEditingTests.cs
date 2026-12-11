// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;

namespace System.Windows.Forms.Tests;

public class DataGridViewTextBoxCellEditingTests
{
    // Creates an unbound, handle-backed grid with one text column holding the given values, one per row.
    private static DataGridView CreateGrid(Form form, Type? valueType, params object?[] values)
    {
        DataGridView grid = new EditGuardGrid { AllowUserToAddRows = false };
        grid.Columns.Add(new DataGridViewTextBoxColumn { ValueType = valueType });
        foreach (object? value in values)
        {
            // Null is a deliberate cell value; Add stores it as a single-element row.
            grid.Rows.Add(value!);
        }

        form.Controls.Add(grid);
        _ = grid.Handle;
        return grid;
    }

    // Scenario: MaxInputLength starts at the TextBox limit, rejects negative lengths without changing the stored
    // value, accepts zero, and is carried over when the cell is cloned.
    [WinFormsFact]
    public void DataGridViewTextBoxCell_MaxInputLength_ValidatesAndClones()
    {
        using DataGridViewTextBoxCell cell = new();
        Assert.Equal(32767, cell.MaxInputLength);

        cell.MaxInputLength = 10;
        Assert.Throws<ArgumentOutOfRangeException>("value", () => cell.MaxInputLength = -1);
        Assert.Equal(10, cell.MaxInputLength);

        using DataGridViewTextBoxCell clone = (DataGridViewTextBoxCell)cell.Clone();
        Assert.Equal(10, clone.MaxInputLength);

        cell.MaxInputLength = 0;
        Assert.Equal(0, cell.MaxInputLength);
        Assert.Equal(10, clone.MaxInputLength);
    }

    // Scenario: Beginning an edit applies the edited cell's own MaxInputLength to the editing text box, and changing
    // the limit mid-edit updates the live editor.
    [WinFormsFact]
    public void DataGridViewTextBoxCell_MaxInputLength_AppliesToEditingControl()
    {
        using Form form = new();
        using DataGridView grid = CreateGrid(form, valueType: null, "ab", "cd");
        ((DataGridViewTextBoxCell)grid[0, 0]).MaxInputLength = 4;
        ((DataGridViewTextBoxCell)grid[0, 1]).MaxInputLength = 6;

        grid.CurrentCell = grid[0, 0];
        Assert.True(grid.BeginEdit(selectAll: false));
        TextBox editor = Assert.IsAssignableFrom<TextBox>(grid.EditingControl);
        Assert.Equal(4, editor.MaxLength);
        Assert.Equal("ab", editor.Text);

        ((DataGridViewTextBoxCell)grid[0, 0]).MaxInputLength = 8;
        Assert.Equal(8, editor.MaxLength);
        editor.Text = "abxy";
        Assert.True(grid.EndEdit());
        Assert.Equal("abxy", grid[0, 0].Value);

        grid.CurrentCell = grid[0, 1];
        Assert.True(grid.BeginEdit(selectAll: false));
        editor = Assert.IsAssignableFrom<TextBox>(grid.EditingControl);
        Assert.Equal(6, editor.MaxLength);
        Assert.True(grid.EndEdit());
    }

    public static TheoryData<Type, string, string, object> ParseTypedText_TestData() => new()
    {
        { typeof(int), "en-US", "-7", -7 },
        { typeof(decimal), "en-US", "1.5", 1.5m },
        { typeof(decimal), "de-DE", "1,5", 1.5m },
        { typeof(double), "de-DE", "2,25", 2.25d },
        { typeof(DateTime), "en-US", "12/31/2025", new DateTime(2025, 12, 31) },
        { typeof(DateTime), "de-DE", "31.12.2025", new DateTime(2025, 12, 31) },
        { typeof(bool), "en-US", "True", true },
        { typeof(string), "en-US", "text", "text" },
    };

    // Scenario: Committing edited text converts it to the cell's ValueType using the cell style's format provider,
    // so the stored value has the typed value rather than the raw text.
    [WinFormsTheory]
    [MemberData(nameof(ParseTypedText_TestData))]
    public void DataGridViewTextBoxCell_EndEdit_ParsesTextToValueType(Type valueType, string culture, string text, object expected)
    {
        using Form form = new();
        using DataGridView grid = CreateGrid(form, valueType, [null]);
        grid.Columns[0].DefaultCellStyle.FormatProvider = CultureInfo.GetCultureInfo(culture);
        grid.CurrentCell = grid[0, 0];

        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl!.Text = text;
        Assert.True(grid.IsCurrentCellDirty);
        Assert.True(grid.EndEdit());

        Assert.Equal(expected, grid[0, 0].Value);
        Assert.IsType(expected.GetType(), grid[0, 0].Value);
        Assert.False(grid.IsCurrentCellDirty);
    }

    // Scenario: The editor starts with the value formatted by the cell style, and an edit that does not change the
    // text keeps the original typed value instead of re-parsing the (less precise) formatted text.
    [WinFormsFact]
    public void DataGridViewTextBoxCell_BeginEdit_ShowsStyledTextAndUnchangedEditKeepsValue()
    {
        using Form form = new();
        using DataGridView grid = CreateGrid(form, typeof(decimal), 1234.504m);
        grid.Columns[0].DefaultCellStyle.Format = "N2";
        grid.Columns[0].DefaultCellStyle.FormatProvider = CultureInfo.InvariantCulture;
        int valueChangedCount = 0;
        int parsingCount = 0;
        grid.CellValueChanged += (s, e) => valueChangedCount++;
        grid.CellParsing += (s, e) => parsingCount++;
        grid.CurrentCell = grid[0, 0];

        Assert.True(grid.BeginEdit(selectAll: false));
        Assert.Equal("1,234.50", grid.EditingControl!.Text);
        Assert.False(grid.IsCurrentCellDirty);
        Assert.True(grid.EndEdit());

        Assert.Equal(1234.504m, grid[0, 0].Value);
        Assert.Equal(0, parsingCount);
        Assert.Equal(0, valueChangedCount);
    }

    // Scenario: Clearing the text of a typed cell stores the data-source null value rather than failing to parse,
    // and a custom NullValue/DataSourceNullValue pair maps that display text to the configured stored value.
    [WinFormsFact]
    public void DataGridViewTextBoxCell_EndEdit_NullValueTextStoresDataSourceNullValue()
    {
        using Form form = new();
        using DataGridView grid = CreateGrid(form, typeof(int), 5, 6);
        int dataErrorCount = 0;
        grid.DataError += (s, e) => dataErrorCount++;

        grid.CurrentCell = grid[0, 0];
        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl!.Text = string.Empty;
        Assert.True(grid.EndEdit());
        Assert.Same(DBNull.Value, grid[0, 0].Value);

        grid.Columns[0].DefaultCellStyle.NullValue = "(none)";
        grid.Columns[0].DefaultCellStyle.DataSourceNullValue = -1;
        grid.CurrentCell = grid[0, 1];
        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl!.Text = "(none)";
        Assert.True(grid.EndEdit());
        Assert.Equal(-1, grid[0, 1].Value);

        Assert.Equal(0, dataErrorCount);
    }

    // Scenario: A CellParsing handler supplies the stored value itself only when it marks parsing as applied;
    // otherwise its replacement value is ignored and the edited text is converted normally.
    [WinFormsTheory]
    [InlineData(true, 99)]
    [InlineData(false, 42)]
    public void DataGridViewTextBoxCell_EndEdit_CellParsingHandlerOverridesConversion(bool parsingApplied, int expected)
    {
        using Form form = new();
        using DataGridView grid = CreateGrid(form, typeof(int), 1);
        object? parsingInput = null;
        Type? desiredType = null;
        grid.CellParsing += (s, e) =>
        {
            parsingInput = e.Value;
            desiredType = e.DesiredType;
            e.Value = 99;
            e.ParsingApplied = parsingApplied;
        };
        grid.CurrentCell = grid[0, 0];

        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl!.Text = "42";
        Assert.True(grid.EndEdit());

        Assert.Equal("42", parsingInput);
        Assert.Equal(typeof(int), desiredType);
        Assert.Equal(expected, grid[0, 0].Value);
    }

    private sealed class EditGuardGrid : DataGridView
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
    }
}
