// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Globalization;

namespace System.Windows.Forms.Tests;

public class DataGridViewCellValueConversionTests
{
    public enum StyleLevel
    {
        Grid,
        Column,
        RowsDefault,
        AlternatingRows,
        Row,
        Cell
    }

    // Scenario: A CellFormatting handler that supplies the display text replaces the default conversion (the
    // column's "N2" format is not applied); the handler sees the raw typed value, the cell coordinates, the formatted value type and
    // the inherited style, and the stored cell value is left untouched.
    [WinFormsFact]
    public void CellFormatting_HandlerSuppliesDisplayValue_ReplacesDefaultConversion()
    {
        using DataGridView grid = CreateGrid(typeof(int), columnCount: 2);
        grid.Columns[1].DefaultCellStyle.Format = "N2";
        DataGridViewCell cell = grid.Rows[0].Cells[1];
        cell.Value = 42;
        List<(int Column, int Row, object? Value, Type? DesiredType, string Format)> calls = [];
        grid.CellFormatting += (sender, e) =>
        {
            calls.Add((e.ColumnIndex, e.RowIndex, e.Value, e.DesiredType, e.CellStyle.Format));
            e.Value = $"#{e.Value}";
            e.FormattingApplied = true;
        };

        Assert.Equal("#42", cell.FormattedValue);

        (int column, int row, object? value, Type? desiredType, string format) = Assert.Single(calls);
        Assert.Equal(1, column);
        Assert.Equal(0, row);
        Assert.Equal(42, value);
        Assert.Equal(typeof(string), desiredType);
        Assert.Equal("N2", format);
        Assert.Equal(42, cell.Value);
    }

    // Scenario: A CellFormatting handler that leaves FormattingApplied unset and does not supply display text still
    // gets the default conversion, which uses the style the handler substituted rather than the inherited one.
    [WinFormsFact]
    public void CellFormatting_NotApplied_DefaultConversionUsesHandlerStyle()
    {
        using DataGridView grid = CreateGrid(typeof(int));
        grid.DefaultCellStyle.Format = "D6";
        grid.DefaultCellStyle.FormatProvider = CultureInfo.InvariantCulture;
        DataGridViewCell cell = grid.Rows[0].Cells[0];
        cell.Value = 1234;
        bool replaceStyle = false;
        grid.CellFormatting += (sender, e) =>
        {
            if (replaceStyle)
            {
                e.CellStyle = new DataGridViewCellStyle { Format = "N1", FormatProvider = CultureInfo.InvariantCulture };
            }
        };

        Assert.Equal("001234", cell.FormattedValue);

        replaceStyle = true;
        Assert.Equal("1,234.0", cell.FormattedValue);
    }

    // Scenario: When the handler leaves the typed value unchanged and FormattingApplied unset, the cell's default value
    // converter runs exactly once; when the handler already produced display text, the converter is not invoked.
    [WinFormsTheory]
    [InlineData(false, "Token:alpha", 1)]
    [InlineData(true, "Handled", 0)]
    public void CellFormatting_HandlerDisplayText_SkipsDefaultConverter(bool supplyText, string expected, int expectedConverterCalls)
    {
        using DataGridView grid = CreateGrid(typeof(Token));
        DataGridViewCell cell = grid.Rows[0].Cells[0];
        Token token = new("alpha");
        cell.Value = token;
        grid.CellFormatting += (sender, e) =>
        {
            Assert.Same(token, e.Value);
            if (supplyText)
            {
                e.Value = "Handled";
                e.FormattingApplied = true;
            }
        };

        Assert.Equal(expected, cell.FormattedValue);
        Assert.Equal(expectedConverterCalls, token.ConvertToStringCount);
    }

    // Scenario: FormattingApplied tells the cell that the handler's value is final. A handler that returns a null
    // value with a null NullValue keeps that null when FormattingApplied is set, whereas without the flag the
    // default conversion turns the null into an empty display string.
    [WinFormsTheory]
    [InlineData(true, null)]
    [InlineData(false, "")]
    public void CellFormatting_FormattingApplied_SkipsDefaultNullConversion(bool formattingApplied, string? expected)
    {
        using DataGridView grid = CreateGrid(typeof(int));
        DataGridViewCell cell = grid.Rows[0].Cells[0];
        cell.Value = 5;
        int dataErrors = 0;
        grid.DataError += (sender, e) => dataErrors++;
        grid.CellFormatting += (sender, e) =>
        {
            e.Value = null;
            e.CellStyle.NullValue = null;
            e.FormattingApplied = formattingApplied;
        };

        Assert.Equal(expected, cell.FormattedValue);
        Assert.Equal(0, dataErrors);
    }

    // Scenario: Each formatting-related style property (Format, FormatProvider, NullValue, DataSourceNullValue and
    // WrapMode) is resolved from the most specific level that sets it: cell, then row, then the alternating-rows
    // style on odd rows, then the rows-default style, then the column, then the grid. The alternating style is
    // ignored on even rows. The resolved style drives formatting, null display and parsing of the cell value.
    // An explicit WrapMode of either True or False on the winning level overrides the opposite value on other levels.
    [WinFormsTheory]
    [MemberData(nameof(StylePrecedence_TestData))]
    public void InheritedStyle_FormattingProperties_FollowStylePrecedence(
        StyleLevel[] levelsSet,
        int rowIndex,
        StyleLevel expectedLevel,
        DataGridViewTriState winningWrapMode)
    {
        DataGridViewTriState otherWrapMode = winningWrapMode == DataGridViewTriState.True
            ? DataGridViewTriState.False
            : DataGridViewTriState.True;
        using DataGridView grid = CreateGrid(typeof(double));
        DataGridViewCell cell = grid.Rows[rowIndex].Cells[0];
        foreach (StyleLevel level in levelsSet)
        {
            DataGridViewCellStyle style = GetStyle(grid, cell, level);
            style.Format = GetFormat(level);
            style.FormatProvider = GetProvider(level);
            style.NullValue = GetNullValue(level);
            style.DataSourceNullValue = GetDataSourceNullValue(level);
            style.WrapMode = level == expectedLevel ? winningWrapMode : otherWrapMode;
        }

        DataGridViewCellStyle inherited = cell.InheritedStyle;
        Assert.Equal(GetFormat(expectedLevel), inherited.Format);
        Assert.Same(GetProvider(expectedLevel), inherited.FormatProvider);
        Assert.Equal(GetNullValue(expectedLevel), inherited.NullValue);
        Assert.Equal(GetDataSourceNullValue(expectedLevel), inherited.DataSourceNullValue);
        Assert.Equal(winningWrapMode, inherited.WrapMode);

        string separator = GetDecimalSeparator(expectedLevel);
        int decimals = (int)expectedLevel + 1;

        cell.Value = 1.5;
        Assert.Equal($"1{separator}5{new string('0', decimals - 1)}", cell.FormattedValue);

        cell.Value = GetDataSourceNullValue(expectedLevel);
        Assert.Equal(GetNullValue(expectedLevel), cell.FormattedValue);

        cell.Value = null;
        Assert.Equal(GetNullValue(expectedLevel), cell.FormattedValue);

        Assert.Equal(
            GetDataSourceNullValue(expectedLevel),
            cell.ParseFormattedValue(GetNullValue(expectedLevel), cell.InheritedStyle, formattedValueTypeConverter: null, valueTypeConverter: null));
        Assert.Equal(
            2.25,
            cell.ParseFormattedValue($"2{separator}25", cell.InheritedStyle, formattedValueTypeConverter: null, valueTypeConverter: null));
    }

    public static TheoryData<StyleLevel[], int, StyleLevel, DataGridViewTriState> StylePrecedence_TestData()
    {
        StyleLevel[] all = [StyleLevel.Grid, StyleLevel.Column, StyleLevel.RowsDefault, StyleLevel.AlternatingRows, StyleLevel.Row, StyleLevel.Cell];
        (StyleLevel[] LevelsSet, int RowIndex, StyleLevel Expected)[] cases =
        [
            ([StyleLevel.Grid], 0, StyleLevel.Grid),
            ([StyleLevel.Grid, StyleLevel.Column], 0, StyleLevel.Column),
            ([StyleLevel.Grid, StyleLevel.Column], 1, StyleLevel.Column),
            ([StyleLevel.Grid, StyleLevel.Column, StyleLevel.RowsDefault], 0, StyleLevel.RowsDefault),
            ([StyleLevel.Grid, StyleLevel.Column, StyleLevel.RowsDefault], 1, StyleLevel.RowsDefault),
            ([StyleLevel.Grid, StyleLevel.Column, StyleLevel.AlternatingRows], 0, StyleLevel.Column),
            ([StyleLevel.Grid, StyleLevel.Column, StyleLevel.AlternatingRows], 1, StyleLevel.AlternatingRows),
            ([StyleLevel.Grid, StyleLevel.Column, StyleLevel.RowsDefault, StyleLevel.AlternatingRows], 0, StyleLevel.RowsDefault),
            ([StyleLevel.Grid, StyleLevel.Column, StyleLevel.RowsDefault, StyleLevel.AlternatingRows], 1, StyleLevel.AlternatingRows),
            (all[..5], 0, StyleLevel.Row),
            (all[..5], 1, StyleLevel.Row),
            (all, 0, StyleLevel.Cell),
            (all, 1, StyleLevel.Cell)
        ];

        TheoryData<StyleLevel[], int, StyleLevel, DataGridViewTriState> data = new();
        foreach ((StyleLevel[] levelsSet, int rowIndex, StyleLevel expected) in cases)
        {
            data.Add(levelsSet, rowIndex, expected, DataGridViewTriState.True);
            data.Add(levelsSet, rowIndex, expected, DataGridViewTriState.False);
        }

        return data;
    }

    // Scenario: Style precedence is resolved per property, so a cell can take its Format, FormatProvider, NullValue,
    // DataSourceNullValue and WrapMode from different levels, and an unset property falls through to the next level.
    [WinFormsFact]
    public void InheritedStyle_FormattingProperties_ResolvedIndependently()
    {
        using DataGridView grid = CreateGrid(typeof(double));
        DataGridViewCell cell = grid.Rows[0].Cells[0];
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.DefaultCellStyle.Format = "F4";
        grid.Columns[0].DefaultCellStyle.Format = "F2";
        grid.RowsDefaultCellStyle.DataSourceNullValue = -1.0;
        grid.Rows[0].DefaultCellStyle.FormatProvider = GetProvider(StyleLevel.Row);
        cell.Style.NullValue = "(cell)";

        DataGridViewCellStyle inherited = cell.InheritedStyle;
        Assert.Equal("F2", inherited.Format);
        Assert.Same(GetProvider(StyleLevel.Row), inherited.FormatProvider);
        Assert.Equal("(cell)", inherited.NullValue);
        Assert.Equal(-1.0, inherited.DataSourceNullValue);
        Assert.Equal(DataGridViewTriState.True, inherited.WrapMode);

        cell.Value = 3.25;
        Assert.Equal($"3{GetDecimalSeparator(StyleLevel.Row)}25", cell.FormattedValue);
        cell.Value = -1.0;
        Assert.Equal("(cell)", cell.FormattedValue);
    }

    // Scenario: A CellParsing handler that sets ParsingApplied with a value of the cell's value type stores that
    // value directly, bypassing default parsing that would reject the typed text; the handler sees the typed text,
    // the desired value type, the edited cell's row and column, and the inherited editing style.
    [WinFormsFact]
    public void CellParsing_ParsingApplied_StoresHandlerValue()
    {
        using Form form = new();
        using DataGridView grid = CreateEditingGrid(form);
        grid.Columns[1].DefaultCellStyle.NullValue = "(column)";
        List<(int Row, int Column, object? Value, Type? DesiredType, object? NullValue)> calls = [];
        int dataErrors = 0;
        grid.DataError += (sender, e) => dataErrors++;
        grid.CellParsing += (sender, e) =>
        {
            calls.Add((e.RowIndex, e.ColumnIndex, e.Value, e.DesiredType, e.InheritedCellStyle?.NullValue));
            if (e.Value is "seven")
            {
                e.Value = 7;
                e.ParsingApplied = true;
            }
        };
        grid.CurrentCell = grid[1, 0];
        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl!.Text = "seven";

        Assert.True(grid.EndEdit());

        Assert.Equal(7, grid[1, 0].Value);
        (int row, int column, object? value, Type? desiredType, object? nullValue) = Assert.Single(calls);
        Assert.Equal(0, row);
        Assert.Equal(1, column);
        Assert.Equal("seven", value);
        Assert.Equal(typeof(int), desiredType);
        Assert.Equal("(column)", nullValue);
        Assert.Equal(0, dataErrors);
    }

    // Scenario: When the CellParsing handler does not set ParsingApplied, or sets it but supplies a value that is
    // missing or not of the cell's value type, the grid ignores the handler's value and parses the typed text with
    // the default conversion.
    [WinFormsTheory]
    [InlineData(false, 99)]
    [InlineData(true, "99")]
    [InlineData(true, 99L)]
    [InlineData(true, null)]
    public void CellParsing_HandlerValueNotUsable_FallsBackToDefaultParse(bool parsingApplied, object? handlerValue)
    {
        using Form form = new();
        using DataGridView grid = CreateEditingGrid(form);
        int dataErrors = 0;
        grid.DataError += (sender, e) => dataErrors++;
        grid.CellParsing += (sender, e) =>
        {
            e.Value = handlerValue;
            e.ParsingApplied = parsingApplied;
        };
        grid.CurrentCell = grid[0, 1];
        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl!.Text = "12";

        Assert.True(grid.EndEdit());

        Assert.Equal(12, grid[0, 1].Value);
        Assert.Equal(0, dataErrors);
    }

    // Scenario: Default parsing after CellParsing uses the style the handler leaves in InheritedCellStyle, so a
    // handler can substitute the NullValue, DataSourceNullValue and FormatProvider used to parse the typed text.
    [WinFormsFact]
    public void CellParsing_HandlerReplacesInheritedCellStyle_DefaultParseUsesIt()
    {
        using Form form = new();
        using DataGridView grid = CreateEditingGrid(form, typeof(double));
        grid.DefaultCellStyle.NullValue = "(grid)";
        grid.DefaultCellStyle.FormatProvider = CultureInfo.InvariantCulture;
        grid.CellParsing += (sender, e) => e.InheritedCellStyle = new DataGridViewCellStyle
        {
            NullValue = "n/a",
            DataSourceNullValue = -1.0,
            FormatProvider = GetProvider(StyleLevel.Cell)
        };
        grid.CurrentCell = grid[0, 0];

        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl!.Text = "n/a";
        Assert.True(grid.EndEdit());
        Assert.Equal(-1.0, grid[0, 0].Value);

        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl!.Text = $"4{GetDecimalSeparator(StyleLevel.Cell)}5";
        Assert.True(grid.EndEdit());
        Assert.Equal(4.5, grid[0, 0].Value);
    }

    // Scenario: Without a CellParsing handler, committing an edit parses the typed text with the cell's inherited
    // style: text equal to the inherited NullValue stores the inherited DataSourceNullValue (DBNull by default),
    // and numbers are parsed with the inherited FormatProvider, with the cell style taking precedence over the column.
    [WinFormsFact]
    public void CellParsing_NoHandler_DefaultParseUsesInheritedEditingStyle()
    {
        using Form form = new();
        using DataGridView grid = CreateEditingGrid(form, typeof(double));
        grid.Columns[0].DefaultCellStyle.NullValue = "(column)";
        grid.Columns[0].DefaultCellStyle.FormatProvider = GetProvider(StyleLevel.Column);
        DataGridViewCell styledCell = grid[0, 1];
        styledCell.Style.NullValue = "(cell)";
        styledCell.Style.DataSourceNullValue = -2.0;
        styledCell.Style.FormatProvider = GetProvider(StyleLevel.Cell);

        // The empty cells already display their NullValue, so a number is committed first to make the null text an edit.
        grid.CurrentCell = grid[0, 0];
        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl!.Text = $"6{GetDecimalSeparator(StyleLevel.Column)}5";
        Assert.True(grid.EndEdit());
        Assert.Equal(6.5, grid[0, 0].Value);

        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl!.Text = "(column)";
        Assert.True(grid.EndEdit());
        Assert.Same(DBNull.Value, grid[0, 0].Value);

        grid.CurrentCell = styledCell;
        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl!.Text = $"7{GetDecimalSeparator(StyleLevel.Cell)}25";
        Assert.True(grid.EndEdit());
        Assert.Equal(7.25, styledCell.Value);

        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl!.Text = "(cell)";
        Assert.True(grid.EndEdit());
        Assert.Equal(-2.0, styledCell.Value);
    }

    // Scenario: Entering edit mode shows the CellFormatting output in the editor, and text typed in the same display
    // format is converted back through CellParsing into the typed value, which then formats again for display.
    [WinFormsFact]
    public void CellFormattingAndParsing_EditRoundTrip_UsesHandlers()
    {
        using Form form = new();
        using DataGridView grid = CreateEditingGrid(form);
        grid.CellFormatting += (sender, e) =>
        {
            if (e.Value is int number)
            {
                e.Value = $"<{number}>";
                e.FormattingApplied = true;
            }
        };
        grid.CellParsing += (sender, e) =>
        {
            if (e.Value is string text && text.StartsWith('<') && text.EndsWith('>'))
            {
                e.Value = int.Parse(text[1..^1], CultureInfo.InvariantCulture);
                e.ParsingApplied = true;
            }
        };
        grid[0, 0].Value = 5;
        grid.CurrentCell = grid[0, 0];

        Assert.True(grid.BeginEdit(selectAll: false));
        Assert.Equal("<5>", grid.EditingControl!.Text);
        grid.EditingControl!.Text = "<8>";
        Assert.True(grid.EndEdit());

        Assert.Equal(8, grid[0, 0].Value);
        Assert.Equal("<8>", grid[0, 0].FormattedValue);
    }

    private static DataGridView CreateGrid(Type valueType, int columnCount = 1)
    {
        DataGridView grid = new() { AllowUserToAddRows = false };
        for (int i = 0; i < columnCount; i++)
        {
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = $"Column{i}", ValueType = valueType });
        }

        grid.Rows.Add(2);
        return grid;
    }

    // Creates a two-column, two-row grid of the given value type hosted by a form with a created (not shown) handle.
    private static DataGridView CreateEditingGrid(Form form, Type? valueType = null)
    {
        DataGridView grid = CreateGrid(valueType ?? typeof(int), columnCount: 2);
        form.Controls.Add(grid);
        _ = grid.Handle;
        return grid;
    }

    private static DataGridViewCellStyle GetStyle(DataGridView grid, DataGridViewCell cell, StyleLevel level) => level switch
    {
        StyleLevel.Grid => grid.DefaultCellStyle,
        StyleLevel.Column => cell.OwningColumn!.DefaultCellStyle,
        StyleLevel.RowsDefault => grid.RowsDefaultCellStyle,
        StyleLevel.AlternatingRows => grid.AlternatingRowsDefaultCellStyle,
        StyleLevel.Row => cell.OwningRow!.DefaultCellStyle,
        _ => cell.Style
    };

    private static string GetFormat(StyleLevel level) => $"F{(int)level + 1}";

    private static string GetNullValue(StyleLevel level) => $"(null {level})";

    private static double GetDataSourceNullValue(StyleLevel level) => -1000.0 * ((int)level + 1);

    private static string GetDecimalSeparator(StyleLevel level) => $"[{level}]";

    private static readonly NumberFormatInfo[] s_providers = CreateProviders();

    private static NumberFormatInfo[] CreateProviders()
    {
        StyleLevel[] levels = Enum.GetValues<StyleLevel>();
        NumberFormatInfo[] providers = new NumberFormatInfo[levels.Length];
        foreach (StyleLevel level in levels)
        {
            NumberFormatInfo provider = (NumberFormatInfo)NumberFormatInfo.InvariantInfo.Clone();
            provider.NumberDecimalSeparator = GetDecimalSeparator(level);
            providers[(int)level] = provider;
        }

        return providers;
    }

    private static NumberFormatInfo GetProvider(StyleLevel level) => s_providers[(int)level];

    [TypeConverter(typeof(TokenConverter))]
    private sealed class Token(string name)
    {
        public string Name { get; } = name;

        public int ConvertToStringCount { get; set; }
    }

    // Formats a Token as "Token:<name>" and counts each conversion so tests can see whether default formatting ran.
    private sealed class TokenConverter : TypeConverter
    {
        public override bool CanConvertTo(ITypeDescriptorContext? context, Type? destinationType)
            => destinationType == typeof(string) || base.CanConvertTo(context, destinationType);

        public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType)
        {
            if (value is Token token && destinationType == typeof(string))
            {
                token.ConvertToStringCount++;
                return $"Token:{token.Name}";
            }

            return base.ConvertTo(context, culture, value, destinationType);
        }
    }
}
