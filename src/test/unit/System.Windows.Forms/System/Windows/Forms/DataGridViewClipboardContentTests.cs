// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text;
using System.Text.RegularExpressions;

namespace System.Windows.Forms.Tests;

// These tests only inspect the DataObject returned by DataGridView.GetClipboardContent; nothing is placed on
// or read from the system clipboard.
public class DataGridViewClipboardContentTests
{
    // Creates a 3x3 grid with column headers "A", "B", "C", row headers "R1".."R3" and cell values "A1".."C3".
    private static DataGridView CreateGrid(
        DataGridViewSelectionMode selectionMode,
        DataGridViewClipboardCopyMode copyMode = DataGridViewClipboardCopyMode.EnableWithAutoHeaderText)
    {
        DataGridView grid = new()
        {
            AllowUserToAddRows = false,
            ClipboardCopyMode = copyMode
        };

        grid.Columns.Add("ColumnA", "A");
        grid.Columns.Add("ColumnB", "B");
        grid.Columns.Add("ColumnC", "C");

        // Automatic sort columns are not allowed with column selection modes.
        foreach (DataGridViewColumn column in grid.Columns)
        {
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
        }

        for (int i = 1; i <= 3; i++)
        {
            int rowIndex = grid.Rows.Add($"A{i}", $"B{i}", $"C{i}");
            grid.Rows[rowIndex].HeaderCell.Value = $"R{i}";
        }

        grid.SelectionMode = selectionMode;
        grid.MultiSelect = true;
        grid.ClearSelection();
        return grid;
    }

    private static string GetText(DataObject dataObject, string format)
    {
        Assert.True(dataObject.TryGetData(format, autoConvert: false, out string? text));
        return text!;
    }

    // Validates the CF_HTML envelope (byte offsets are UTF-8 and the payload is null terminated)
    // and returns the HTML fragment it wraps.
    private static string GetHtmlFragment(DataObject dataObject)
    {
        // The typed retrieval API does not allow streams for the HTML format, so read the stored stream directly.
#pragma warning disable WFDEV005 // Type or member is obsolete
        MemoryStream stream = Assert.IsType<MemoryStream>(dataObject.GetData(DataFormats.Html, autoConvert: false));
#pragma warning restore WFDEV005
        byte[] bytes = stream.ToArray();
        string header = Encoding.UTF8.GetString(bytes, 0, Math.Min(bytes.Length, 97));

        int startHtml = ReadOffset(header, "StartHTML");
        int endHtml = ReadOffset(header, "EndHTML");
        int startFragment = ReadOffset(header, "StartFragment");
        int endFragment = ReadOffset(header, "EndFragment");

        Assert.Equal(endHtml + 1, bytes.Length);
        Assert.Equal(0, bytes[^1]);
        Assert.StartsWith("Version:1.0", header);
        Assert.StartsWith("<HTML>", Encoding.UTF8.GetString(bytes, startHtml, endHtml - startHtml));
        Assert.EndsWith("</HTML>", Encoding.UTF8.GetString(bytes, 0, endHtml));
        Assert.EndsWith("<!--StartFragment-->", Encoding.UTF8.GetString(bytes, 0, startFragment));
        Assert.StartsWith("<!--EndFragment-->", Encoding.UTF8.GetString(bytes, endFragment, endHtml - endFragment));

        string fragment = Encoding.UTF8.GetString(bytes, startFragment, endFragment - startFragment);
        Assert.StartsWith("<TABLE>", fragment);
        return fragment.TrimEnd();

        static int ReadOffset(string header, string name)
        {
            Match match = Regex.Match(header, $"{name}:(\\d{{8}})");
            Assert.True(match.Success, $"Missing {name} in CF_HTML header.");
            return int.Parse(match.Groups[1].Value);
        }
    }

    // Scenario: Copying is refused outright when the grid's ClipboardCopyMode is Disable.
    [WinFormsFact]
    public void DataGridView_GetClipboardContent_Disabled_ThrowsNotSupportedException()
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.CellSelect, DataGridViewClipboardCopyMode.Disable);
        grid[0, 0].Selected = true;

        Assert.Throws<NotSupportedException>(() => grid.GetClipboardContent());
    }

    // Scenario: With nothing selected there is nothing to copy, so every selection mode returns null.
    [WinFormsTheory]
    [EnumData<DataGridViewSelectionMode>]
    public void DataGridView_GetClipboardContent_NoSelection_ReturnsNull(DataGridViewSelectionMode selectionMode)
    {
        using DataGridView grid = CreateGrid(selectionMode);

        Assert.Null(grid.GetClipboardContent());
    }

    // Scenario: A grid with columns but no rows has no cells to copy even after SelectAll.
    [WinFormsTheory]
    [InlineData(DataGridViewSelectionMode.CellSelect)]
    [InlineData(DataGridViewSelectionMode.FullRowSelect)]
    [InlineData(DataGridViewSelectionMode.RowHeaderSelect)]
    [InlineData(DataGridViewSelectionMode.ColumnHeaderSelect)]
    public void DataGridView_GetClipboardContent_NoRows_ReturnsNull(DataGridViewSelectionMode selectionMode)
    {
        using DataGridView grid = CreateGrid(selectionMode);
        grid.Rows.Clear();
        grid.SelectAll();

        Assert.Null(grid.GetClipboardContent());
    }

    // Scenario: In FullColumnSelect mode, selected columns are copyable even with no rows, so only the
    // header line (top-left header plus column headers) is produced and it is treated as the last line.
    [WinFormsFact]
    public void DataGridView_GetClipboardContent_FullColumnSelectNoRows_ReturnsHeadersOnly()
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.FullColumnSelect);
        grid.Rows.Clear();
        grid.SelectAll();

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal("\tA\tB\tC", GetText(dataObject, DataFormats.UnicodeText));
        Assert.Equal(",A,B,C", GetText(dataObject, DataFormats.CommaSeparatedValue));
        Assert.Equal(
            "<TABLE><THEAD><TH>&nbsp;</TH><TH>A</TH><TH>B</TH><TH>C</TH></THEAD></TABLE>",
            GetHtmlFragment(dataObject));
    }

    // Scenario: Content is published in HTML, text, Unicode text and CSV formats, with text and Unicode text identical.
    [WinFormsFact]
    public void DataGridView_GetClipboardContent_PublishesHtmlTextAndCsvFormats()
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.CellSelect);
        grid[0, 0].Selected = true;
        grid[1, 0].Selected = true;

        DataObject dataObject = Assert.IsType<DataObject>(grid.GetClipboardContent());

        Assert.Equal(
            new[] { DataFormats.Html, DataFormats.Text, DataFormats.UnicodeText, DataFormats.CommaSeparatedValue }.Order(),
            dataObject.GetFormats(autoConvert: false).Order());
        Assert.Equal("A1\tB1", GetText(dataObject, DataFormats.Text));
        Assert.Equal("A1\tB1", GetText(dataObject, DataFormats.UnicodeText));
        Assert.Equal("A1,B1", GetText(dataObject, DataFormats.CommaSeparatedValue));
        Assert.Equal("<TABLE><TR><TD>A1</TD><TD>B1</TD></TR></TABLE>", GetHtmlFragment(dataObject));
    }

    // Scenario: The HTML format is a complete CF_HTML document whose header offsets point exactly at the
    // HTML start, the fragment and the end of the document, so the closing </HTML> tag is not cut off.
    [WinFormsFact]
    public void DataGridView_GetClipboardContent_HtmlEnvelope_HasExactOffsets()
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.CellSelect);
        grid[0, 0].Selected = true;
        grid[1, 0].Selected = true;

        DataObject dataObject = grid.GetClipboardContent()!;

#pragma warning disable WFDEV005 // Type or member is obsolete
        MemoryStream stream = Assert.IsType<MemoryStream>(dataObject.GetData(DataFormats.Html, autoConvert: false));
#pragma warning restore WFDEV005

        // The 46 byte fragment starts at 133; the end offsets account for the line break before the end marker.
        Assert.Equal(
            "Version:1.0\r\nStartHTML:00000097\r\nEndHTML:00000217\r\nStartFragment:00000133\r\nEndFragment:00000181\r\n"
                + "<HTML>\r\n<BODY>\r\n<!--StartFragment--><TABLE><TR><TD>A1</TD><TD>B1</TD></TR></TABLE>"
                + "\r\n<!--EndFragment-->\r\n</BODY>\r\n</HTML>\0",
            Encoding.UTF8.GetString(stream.ToArray()));
    }

    // Scenario: A single selected cell in CellSelect mode copies just its value; header text is only added
    // in the "always include" mode.
    [WinFormsTheory]
    [InlineData(DataGridViewClipboardCopyMode.EnableWithAutoHeaderText, "B2", "B2", "<TABLE><TR><TD>B2</TD></TR></TABLE>")]
    [InlineData(DataGridViewClipboardCopyMode.EnableWithoutHeaderText, "B2", "B2", "<TABLE><TR><TD>B2</TD></TR></TABLE>")]
    [InlineData(
        DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText,
        "\tB\r\nR2\tB2",
        ",B\r\nR2,B2",
        "<TABLE><THEAD><TH>&nbsp;</TH><TH>B</TH></THEAD><TR><TD ALIGN=\"center\"><B>R2</B></TD><TD>B2</TD></TR></TABLE>")]
    public void DataGridView_GetClipboardContent_CellSelectSingleCell_ReturnsExpected(
        DataGridViewClipboardCopyMode copyMode,
        string expectedText,
        string expectedCsv,
        string expectedHtml)
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.CellSelect, copyMode);
        grid[1, 1].Selected = true;

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal(expectedText, GetText(dataObject, DataFormats.UnicodeText));
        Assert.Equal(expectedCsv, GetText(dataObject, DataFormats.CommaSeparatedValue));
        Assert.Equal(expectedHtml, GetHtmlFragment(dataObject));
    }

    // Scenario: When exactly one cell is copied without headers its value is copied verbatim, so CSV
    // special characters are not quoted (quoting only applies when the value sits among other cells).
    [WinFormsFact]
    public void DataGridView_GetClipboardContent_SingleCellValue_IsNotCsvEscaped()
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.CellSelect);
        grid[0, 0].Value = "x,\"y\"\tz";
        grid[0, 0].Selected = true;

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal("x,\"y\"\tz", GetText(dataObject, DataFormats.CommaSeparatedValue));
        Assert.Equal("x,\"y\"\tz", GetText(dataObject, DataFormats.UnicodeText));
    }

    // Scenario: Non-adjacent selected cells are copied as their bounding rectangle in row/column order,
    // independent of the order in which they were selected; unselected cells inside it become empty fields.
    [WinFormsFact]
    public void DataGridView_GetClipboardContent_SparseCellSelection_FillsBoundingRectangle()
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.CellSelect);
        grid[2, 2].Selected = true;
        grid[0, 1].Selected = true;

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal("A2\t\t\r\n\t\tC3", GetText(dataObject, DataFormats.UnicodeText));
        Assert.Equal("A2,,\r\n,,C3", GetText(dataObject, DataFormats.CommaSeparatedValue));
        Assert.Equal(
            "<TABLE><TR><TD>A2</TD><TD>&nbsp;</TD><TD>&nbsp;</TD></TR><TR><TD>&nbsp;</TD><TD>&nbsp;</TD><TD>C3</TD></TR></TABLE>",
            GetHtmlFragment(dataObject));
    }

    // Scenario: In CellSelect mode with "always include" headers, the column and row headers are only
    // emitted when they are visible.
    [WinFormsTheory]
    [InlineData(true, true, "\tB\r\nR1\tB1\r\nR2\tB2")]
    [InlineData(false, true, "R1\tB1\r\nR2\tB2")]
    [InlineData(true, false, "B\r\nB1\r\nB2")]
    [InlineData(false, false, "B1\r\nB2")]
    public void DataGridView_GetClipboardContent_AlwaysIncludeHeaderText_RespectsHeaderVisibility(
        bool columnHeadersVisible,
        bool rowHeadersVisible,
        string expectedText)
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.CellSelect, DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText);
        grid.ColumnHeadersVisible = columnHeadersVisible;
        grid.RowHeadersVisible = rowHeadersVisible;
        grid[1, 0].Selected = true;
        grid[1, 1].Selected = true;

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal(expectedText, GetText(dataObject, DataFormats.UnicodeText));
    }

    // Scenario: In FullRowSelect mode only the selected rows are copied (gaps are skipped, not filled). With
    // automatic header text the row headers are included, and column headers only when every row is selected.
    [WinFormsTheory]
    [InlineData(DataGridViewClipboardCopyMode.EnableWithAutoHeaderText, false, "R1\tA1\tB1\tC1\r\nR3\tA3\tB3\tC3")]
    [InlineData(DataGridViewClipboardCopyMode.EnableWithAutoHeaderText, true, "\tA\tB\tC\r\nR1\tA1\tB1\tC1\r\nR2\tA2\tB2\tC2\r\nR3\tA3\tB3\tC3")]
    [InlineData(DataGridViewClipboardCopyMode.EnableWithoutHeaderText, false, "A1\tB1\tC1\r\nA3\tB3\tC3")]
    [InlineData(DataGridViewClipboardCopyMode.EnableWithoutHeaderText, true, "A1\tB1\tC1\r\nA2\tB2\tC2\r\nA3\tB3\tC3")]
    [InlineData(DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText, false, "\tA\tB\tC\r\nR1\tA1\tB1\tC1\r\nR3\tA3\tB3\tC3")]
    public void DataGridView_GetClipboardContent_FullRowSelect_ReturnsSelectedRows(
        DataGridViewClipboardCopyMode copyMode,
        bool selectAllRows,
        string expectedText)
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.FullRowSelect, copyMode);
        grid.Rows[2].Selected = true;
        grid.Rows[0].Selected = true;
        if (selectAllRows)
        {
            grid.Rows[1].Selected = true;
        }

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal(expectedText, GetText(dataObject, DataFormats.UnicodeText));
        Assert.Equal(expectedText.Replace('\t', ','), GetText(dataObject, DataFormats.CommaSeparatedValue));
    }

    // Scenario: The HTML for selected full rows wraps each row in TR and renders row headers centered and bold.
    [WinFormsFact]
    public void DataGridView_GetClipboardContent_FullRowSelect_ReturnsRowHeaderHtml()
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.FullRowSelect);
        grid.Rows[0].Selected = true;
        grid.Rows[2].Selected = true;

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal(
            "<TABLE><TR><TD ALIGN=\"center\"><B>R1</B></TD><TD>A1</TD><TD>B1</TD><TD>C1</TD></TR>"
                + "<TR><TD ALIGN=\"center\"><B>R3</B></TD><TD>A3</TD><TD>B3</TD><TD>C3</TD></TR></TABLE>",
            GetHtmlFragment(dataObject));
    }

    // Scenario: In FullColumnSelect mode only the selected columns are copied for every row. With automatic header
    // text the column headers are included, and row headers only when every column is selected.
    [WinFormsTheory]
    [InlineData(DataGridViewClipboardCopyMode.EnableWithAutoHeaderText, false, "A\tC\r\nA1\tC1\r\nA2\tC2\r\nA3\tC3")]
    [InlineData(DataGridViewClipboardCopyMode.EnableWithAutoHeaderText, true, "\tA\tB\tC\r\nR1\tA1\tB1\tC1\r\nR2\tA2\tB2\tC2\r\nR3\tA3\tB3\tC3")]
    [InlineData(DataGridViewClipboardCopyMode.EnableWithoutHeaderText, false, "A1\tC1\r\nA2\tC2\r\nA3\tC3")]
    [InlineData(DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText, false, "\tA\tC\r\nR1\tA1\tC1\r\nR2\tA2\tC2\r\nR3\tA3\tC3")]
    public void DataGridView_GetClipboardContent_FullColumnSelect_ReturnsSelectedColumns(
        DataGridViewClipboardCopyMode copyMode,
        bool selectAllColumns,
        string expectedText)
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.FullColumnSelect, copyMode);
        grid.Columns[2].Selected = true;
        grid.Columns[0].Selected = true;
        if (selectAllColumns)
        {
            grid.Columns[1].Selected = true;
        }

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal(expectedText, GetText(dataObject, DataFormats.UnicodeText));
        Assert.Equal(expectedText.Replace('\t', ','), GetText(dataObject, DataFormats.CommaSeparatedValue));
    }

    // Scenario: In RowHeaderSelect mode a selected row plus an individually selected cell are copied as their
    // bounding rectangle; automatic header text adds row headers but no column headers.
    [WinFormsFact]
    public void DataGridView_GetClipboardContent_RowHeaderSelect_CombinesRowAndCellSelection()
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.RowHeaderSelect);
        grid.Rows[1].Selected = true;
        grid[0, 2].Selected = true;

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal("R2\tA2\tB2\tC2\r\nR3\tA3\t\t", GetText(dataObject, DataFormats.UnicodeText));
    }

    // Scenario: In ColumnHeaderSelect mode a selected column plus an individually selected cell are copied as their
    // bounding rectangle; automatic header text adds column headers but no row headers.
    [WinFormsFact]
    public void DataGridView_GetClipboardContent_ColumnHeaderSelect_CombinesColumnAndCellSelection()
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.ColumnHeaderSelect);
        grid.Columns[2].Selected = true;
        grid[0, 0].Selected = true;

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal("A\tB\tC\r\nA1\t\tC1\r\n\t\tC2\r\n\t\tC3", GetText(dataObject, DataFormats.UnicodeText));
    }

    // Scenario: Hidden rows and columns are skipped and columns are copied in display order, not collection order.
    [WinFormsFact]
    public void DataGridView_GetClipboardContent_UsesDisplayOrderAndSkipsHiddenBands()
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.CellSelect, DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText);
        grid.Columns[2].DisplayIndex = 0;
        grid.Columns[1].Visible = false;
        grid.Rows[1].Visible = false;
        grid.SelectAll();

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal("\tC\tA\r\nR1\tC1\tA1\r\nR3\tC3\tA3", GetText(dataObject, DataFormats.UnicodeText));
    }

    // Scenario: In a right-to-left grid each copied line runs from the last display column to the first, with the
    // row header (and the top-left header) at the end.
    [WinFormsTheory]
    [InlineData(false, "C1\tB1\tA1\tR1")]
    [InlineData(true, "C\tB\tA\t\r\nC1\tB1\tA1\tR1\r\nC2\tB2\tA2\tR2\r\nC3\tB3\tA3\tR3")]
    public void DataGridView_GetClipboardContent_RightToLeft_ReversesColumnOrder(bool selectAllRows, string expectedText)
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.FullRowSelect);
        grid.RightToLeft = RightToLeft.Yes;
        grid.Rows[0].Selected = true;
        if (selectAllRows)
        {
            grid.Rows[1].Selected = true;
            grid.Rows[2].Selected = true;
        }

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal(expectedText, GetText(dataObject, DataFormats.UnicodeText));
    }

    // Scenario: In a right-to-left grid the row header is the last cell of each HTML row, so it closes the row
    // opened by the first data cell instead of opening a second one.
    [WinFormsFact]
    public void DataGridView_GetClipboardContent_RightToLeftFullRowSelect_ReturnsBalancedHtml()
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.FullRowSelect);
        grid.RightToLeft = RightToLeft.Yes;
        grid.Rows[0].Selected = true;
        grid.Rows[2].Selected = true;

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal(
            "<TABLE><TR><TD>C1</TD><TD>B1</TD><TD>A1</TD><TD ALIGN=\"center\"><B>R1</B></TD></TR>"
                + "<TR><TD>C3</TD><TD>B3</TD><TD>A3</TD><TD ALIGN=\"center\"><B>R3</B></TD></TR></TABLE>",
            GetHtmlFragment(dataObject));
    }

    // Scenario: A sparse right-to-left cell selection with headers is copied as its bounding rectangle from the
    // rightmost to the leftmost column, with the top-left and row headers at the end of each line.
    [WinFormsFact]
    public void DataGridView_GetClipboardContent_RightToLeftCellSelect_ReversesBoundingRectangle()
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.CellSelect, DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText);
        grid.RightToLeft = RightToLeft.Yes;
        grid[0, 0].Selected = true;
        grid[2, 1].Selected = true;

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal("C\tB\tA\t\r\n\t\tA1\tR1\r\nC2\t\t\tR2", GetText(dataObject, DataFormats.UnicodeText));
        Assert.Equal(
            "<TABLE><THEAD><TH>C</TH><TH>B</TH><TH>A</TH><TH>&nbsp;</TH></THEAD>"
                + "<TR><TD>&nbsp;</TD><TD>&nbsp;</TD><TD>A1</TD><TD ALIGN=\"center\"><B>R1</B></TD></TR>"
                + "<TR><TD>C2</TD><TD>&nbsp;</TD><TD>&nbsp;</TD><TD ALIGN=\"center\"><B>R2</B></TD></TR></TABLE>",
            GetHtmlFragment(dataObject));
    }

    // Scenario: Selected columns in a right-to-left grid are copied from the rightmost to the leftmost column.
    [WinFormsFact]
    public void DataGridView_GetClipboardContent_RightToLeftFullColumnSelect_ReversesSelectedColumns()
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.FullColumnSelect);
        grid.RightToLeft = RightToLeft.Yes;
        grid.Columns[0].Selected = true;
        grid.Columns[2].Selected = true;

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal("C\tA\r\nC1\tA1\r\nC2\tA2\r\nC3\tA3", GetText(dataObject, DataFormats.UnicodeText));
    }

    // Scenario: Values among other copied cells are escaped per format: CSV quotes fields containing commas or quotes
    // and doubles embedded quotes, text replaces tabs with spaces, and HTML entity-encodes markup characters,
    // repeated spaces, line breaks and Latin-1 characters (non-Latin-1 characters stay as UTF-8).
    [WinFormsFact]
    public void DataGridView_GetClipboardContent_MultipleCells_EscapesValuesPerFormat()
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.CellSelect);
        grid[0, 0].Value = "a,b";
        grid[1, 0].Value = "say \"hi\"\tnow";
        grid[2, 0].Value = "<x> & \"y\"  z\r\nline2 \u00e9\u20ac";
        grid[0, 0].Selected = true;
        grid[1, 0].Selected = true;
        grid[2, 0].Selected = true;

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal(
            "\"a,b\",\"say \"\"hi\"\"\tnow\",\"<x> & \"\"y\"\"  z\r\nline2 \u00e9\u20ac\"",
            GetText(dataObject, DataFormats.CommaSeparatedValue));
        Assert.Equal(
            "a,b\tsay \"hi\" now\t<x> & \"y\"  z\r\nline2 \u00e9\u20ac",
            GetText(dataObject, DataFormats.UnicodeText));
        Assert.Equal(
            "<TABLE><TR><TD>a,b</TD><TD>say &quot;hi&quot;\tnow</TD>"
                + "<TD>&lt;x&gt; &amp; &quot;y&quot; &nbsp;z<br>line2 &#233;\u20ac</TD></TR></TABLE>",
            GetHtmlFragment(dataObject));
    }

    // Scenario: Column and row header text is escaped the same way as cell values.
    [WinFormsFact]
    public void DataGridView_GetClipboardContent_HeaderText_IsEscaped()
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.CellSelect, DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText);
        grid.Columns[0].HeaderText = "Last, \"First\"";
        grid.Rows[0].HeaderCell.Value = "<R1>";
        grid[0, 0].Selected = true;

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal(",\"Last, \"\"First\"\"\"\r\n<R1>,A1", GetText(dataObject, DataFormats.CommaSeparatedValue));
        Assert.Equal(
            "<TABLE><THEAD><TH>&nbsp;</TH><TH>Last, &quot;First&quot;</TH></THEAD>"
                + "<TR><TD ALIGN=\"center\"><B>&lt;R1&gt;</B></TD><TD>A1</TD></TR></TABLE>",
            GetHtmlFragment(dataObject));
    }

    // Scenario: Copied cells use their formatted value (cell style Format and NullValue), not the raw value.
    [WinFormsFact]
    public void DataGridView_GetClipboardContent_UsesFormattedValues()
    {
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.CellSelect);
        grid.Columns[0].DefaultCellStyle.Format = "000";
        grid.Columns[1].DefaultCellStyle.NullValue = "(none)";
        grid[0, 0].Value = 7;
        grid[1, 0].Value = null;
        grid[2, 0].Value = null;
        grid[0, 0].Selected = true;
        grid[1, 0].Selected = true;
        grid[2, 0].Selected = true;

        DataObject dataObject = grid.GetClipboardContent()!;

        Assert.Equal("007\t(none)\t", GetText(dataObject, DataFormats.UnicodeText));
        Assert.Equal("<TABLE><TR><TD>007</TD><TD>(none)</TD><TD></TD></TR></TABLE>", GetHtmlFragment(dataObject));
    }

    // Scenario: While the current cell is being edited and it is the only selected cell, there is nothing to copy
    // from the grid (the editing control owns the copy); once another cell is also selected, content is returned.
    [WinFormsFact]
    public void DataGridView_GetClipboardContent_EditingOnlySelectedCell_ReturnsNull()
    {
        using Form form = new();
        using DataGridView grid = CreateGrid(DataGridViewSelectionMode.CellSelect);
        form.Controls.Add(grid);
        _ = grid.Handle;
        grid.CurrentCell = grid[1, 1];
        Assert.True(grid.BeginEdit(selectAll: false));

        try
        {
            Assert.Null(grid.GetClipboardContent());

            grid[1, 2].Selected = true;

            DataObject dataObject = grid.GetClipboardContent()!;
            Assert.Equal("B2\r\nB3", GetText(dataObject, DataFormats.UnicodeText));
        }
        finally
        {
            grid.CancelEdit();
            grid.EndEdit();
        }
    }
}
