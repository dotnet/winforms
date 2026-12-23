// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.Windows.Forms.Tests;

public class DataGridViewRowCollectionTests
{
    private static DataGridView CreateUnboundGrid(int columnCount = 2, bool allowUserToAddRows = true) => new()
    {
        AllowUserToAddRows = allowUserToAddRows,
        ColumnCount = columnCount
    };

    private static DataGridViewRow CreateDetachedRow(int cellCount, string value = null)
    {
        DataGridViewRow row = new();
        for (int i = 0; i < cellCount; i++)
        {
            row.Cells.Add(new DataGridViewTextBoxCell { Value = value });
        }

        return row;
    }

    // Captures the observable shape of the grid so a rejected operation can be shown to leave it untouched.
    private static (int RowCount, int NewRowIndex, string Values) Snapshot(DataGridView grid)
    {
        List<string> values = [];
        foreach (DataGridViewRow row in grid.Rows)
        {
            List<string> cells = [];
            foreach (DataGridViewCell cell in row.Cells)
            {
                cells.Add(cell.Value?.ToString() ?? "<null>");
            }

            values.Add($"{(row.IsNewRow ? "*" : string.Empty)}[{string.Join(",", cells)}]");
        }

        return (grid.RowCount, grid.NewRowIndex, string.Join(";", values));
    }

    // Scenario: an unbound grid has no rows until it has a column; the first column creates
    // the new-row placeholder, which is the only row and carries no values.
    [WinFormsFact]
    public void DataGridViewRowCollection_NewUnboundGrid_PlaceholderCreatedWithFirstColumn()
    {
        using DataGridView grid = new();
        Assert.True(grid.AllowUserToAddRows);
        Assert.Null(grid.DataSource);
        Assert.Equal(0, grid.RowCount);
        Assert.Equal(-1, grid.NewRowIndex);

        grid.Columns.Add("Name", "Name");

        Assert.Equal(1, grid.RowCount);
        Assert.Equal(0, grid.NewRowIndex);
        Assert.True(grid.Rows[0].IsNewRow);
        Assert.Null(grid[0, 0].Value);
        Assert.Equal(1, grid.Rows.GetRowCount(DataGridViewElementStates.Visible));
    }

    // Scenario: toggling AllowUserToAddRows removes and recreates only the placeholder row;
    // the rows added through code keep their positions and values.
    [WinFormsFact]
    public void DataGridViewRowCollection_AllowUserToAddRowsToggle_OnlyAffectsPlaceholder()
    {
        using DataGridView grid = CreateUnboundGrid();
        grid.Rows.Add("a", "1");
        grid.Rows.Add("b", "2");
        Assert.Equal((3, 2, "[a,1];[b,2];*[<null>,<null>]"), Snapshot(grid));

        grid.AllowUserToAddRows = false;
        Assert.Equal((2, -1, "[a,1];[b,2]"), Snapshot(grid));

        grid.AllowUserToAddRows = true;
        Assert.Equal((3, 2, "[a,1];[b,2];*[<null>,<null>]"), Snapshot(grid));
    }

    // Scenario: rows added with values append in order, ahead of the placeholder when it exists,
    // and the values can be read back through the grid indexer and the row's cells.
    [WinFormsTheory]
    [BoolData]
    public void DataGridViewRowCollection_AddValues_AppendsRowsBeforePlaceholder(bool allowUserToAddRows)
    {
        using DataGridView grid = CreateUnboundGrid(allowUserToAddRows: allowUserToAddRows);

        Assert.Equal(0, grid.Rows.Add("a", 1));
        Assert.Equal(1, grid.Rows.Add("b", 2));

        int placeholderCount = allowUserToAddRows ? 1 : 0;
        Assert.Equal(2 + placeholderCount, grid.RowCount);
        Assert.Equal(allowUserToAddRows ? 2 : -1, grid.NewRowIndex);
        Assert.Equal("a", grid[0, 0].Value);
        Assert.Equal(1, grid.Rows[0].Cells[1].Value);
        Assert.Equal("b", grid.Rows[1].Cells[0].Value);
        Assert.Equal(2, grid[1, 1].Value);
        Assert.False(grid.Rows[0].IsNewRow);
        Assert.False(grid.Rows[1].IsNewRow);
        if (allowUserToAddRows)
        {
            Assert.True(grid.Rows[2].IsNewRow);
        }
    }

    // Scenario: adding a number of blank rows returns the index of the last added row and keeps
    // the placeholder at the end; cell values can then be assigned individually.
    [WinFormsTheory]
    [BoolData]
    public void DataGridViewRowCollection_AddCount_ReturnsLastIndexAndAllowsSettingValues(bool allowUserToAddRows)
    {
        using DataGridView grid = CreateUnboundGrid(allowUserToAddRows: allowUserToAddRows);

        Assert.Equal(2, grid.Rows.Add(3));
        Assert.Equal(3, grid.Rows.Add());

        grid[1, 2].Value = "x";
        grid.Rows[3].Cells[0].Value = "y";

        string expected = "[<null>,<null>];[<null>,<null>];[<null>,x];[y,<null>]";
        Assert.Equal(
            allowUserToAddRows ? (5, 4, $"{expected};*[<null>,<null>]") : (4, -1, expected),
            Snapshot(grid));
    }

    // Scenario: when fewer values than columns are supplied the remaining cells stay empty,
    // and values beyond the last column are ignored instead of creating extra cells.
    [WinFormsFact]
    public void DataGridViewRowCollection_AddValues_MismatchedValueCount_FillsAvailableCells()
    {
        using DataGridView grid = CreateUnboundGrid();

        grid.Rows.Add("a");
        grid.Rows.Add("b", "c", "ignored");

        Assert.Equal((3, 2, "[a,<null>];[b,c];*[<null>,<null>]"), Snapshot(grid));
        Assert.Equal(2, grid.Rows[1].Cells.Count);
    }

    // Scenario: a detached row with fewer cells than columns is completed with cells for the
    // missing columns, and every cell is bound to its owning column.
    [WinFormsTheory]
    [BoolData]
    public void DataGridViewRowCollection_AddRowWithFewerCells_CompletesCells(bool allowUserToAddRows)
    {
        using DataGridView grid = CreateUnboundGrid(columnCount: 3, allowUserToAddRows: allowUserToAddRows);
        DataGridViewRow row = CreateDetachedRow(1, "a");

        Assert.Equal(0, grid.Rows.Add(row));

        Assert.Same(grid, row.DataGridView);
        Assert.Equal(0, row.Index);
        Assert.Equal(3, row.Cells.Count);
        for (int i = 0; i < 3; i++)
        {
            Assert.Same(grid.Columns[i], row.Cells[i].OwningColumn);
        }

        Assert.Equal("a", grid[0, 0].Value);
        Assert.Null(grid[2, 0].Value);
        Assert.Equal(allowUserToAddRows ? 1 : -1, grid.NewRowIndex);
    }

    // Scenario: inserting with values places the new row at the requested index, shifting later
    // rows down, while the placeholder remains last.
    [WinFormsFact]
    public void DataGridViewRowCollection_InsertValues_ShiftsLaterRows()
    {
        using DataGridView grid = CreateUnboundGrid();
        grid.Rows.Add("a", "1");
        grid.Rows.Add("c", "3");

        grid.Rows.Insert(1, "b", "2");
        grid.Rows.Insert(0, 1);

        Assert.Equal((5, 4, "[<null>,<null>];[a,1];[b,2];[c,3];*[<null>,<null>]"), Snapshot(grid));
    }

    // Scenario: inserting exactly at the placeholder index is allowed for every insertion API; the
    // new rows land before the placeholder, which stays last.
    [WinFormsTheory]
    [InlineData("InsertValues", 1)]
    [InlineData("InsertRow", 1)]
    [InlineData("InsertCount", 2)]
    [InlineData("InsertRange", 2)]
    [InlineData("InsertCopies", 2)]
    public void DataGridViewRowCollection_InsertAtPlaceholderIndex_InsertsBeforePlaceholder(string operation, int insertedCount)
    {
        using DataGridView grid = CreateUnboundGrid();
        grid.Rows.Add("a", "1");
        int placeholderIndex = grid.NewRowIndex;
        Assert.Equal(1, placeholderIndex);

        switch (operation)
        {
            case "InsertValues":
                grid.Rows.Insert(placeholderIndex, "z", "9");
                break;
            case "InsertRow":
                grid.Rows.Insert(placeholderIndex, CreateDetachedRow(2, "z"));
                break;
            case "InsertCount":
                grid.Rows.Insert(placeholderIndex, 2);
                break;
            case "InsertRange":
                grid.Rows.InsertRange(placeholderIndex, CreateDetachedRow(2, "y"), CreateDetachedRow(2, "z"));
                break;
            case "InsertCopies":
                grid.Rows.InsertCopies(0, placeholderIndex, 2);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation));
        }

        string inserted = operation switch
        {
            "InsertValues" => "[z,9]",
            "InsertRow" => "[z,z]",
            "InsertCount" => "[<null>,<null>];[<null>,<null>]",
            "InsertRange" => "[y,y];[z,z]",
            // Copies reuse the source row's template and state but not its cell values.
            _ => "[<null>,<null>];[<null>,<null>]"
        };

        Assert.Equal(
            (2 + insertedCount, 1 + insertedCount, $"[a,1];{inserted};*[<null>,<null>]"),
            Snapshot(grid));
    }

    // Scenario: a valid batch inserted between existing rows keeps its order at the requested
    // index and shifts the later rows down.
    [WinFormsTheory]
    [BoolData]
    public void DataGridViewRowCollection_InsertRangeBetweenRows_ShiftsLaterRows(bool allowUserToAddRows)
    {
        using DataGridView grid = CreateUnboundGrid(allowUserToAddRows: allowUserToAddRows);
        grid.Rows.Add("a", "1");
        grid.Rows.Add("d", "4");
        DataGridViewRow b = CreateDetachedRow(2, "b");
        DataGridViewRow c = CreateDetachedRow(1, "c");

        grid.Rows.InsertRange(1, b, c);

        string expected = "[a,1];[b,b];[c,<null>];[d,4]";
        Assert.Equal(
            allowUserToAddRows ? (5, 4, $"{expected};*[<null>,<null>]") : (4, -1, expected),
            Snapshot(grid));
        Assert.Equal(1, b.Index);
        Assert.Equal(2, c.Index);
        Assert.Equal(2, c.Cells.Count);
    }

    // Scenario: rows cannot be inserted after the placeholder row; each insertion API rejects the
    // index past the placeholder without changing the rows.
    [WinFormsTheory]
    [InlineData("InsertCount")]
    [InlineData("InsertRow")]
    [InlineData("InsertValues")]
    [InlineData("InsertRange")]
    [InlineData("InsertCopies")]
    public void DataGridViewRowCollection_InsertAfterPlaceholder_ThrowsAndKeepsRows(string operation)
    {
        using DataGridView grid = CreateUnboundGrid();
        grid.Rows.Add("a", "1");
        var before = Snapshot(grid);
        int afterPlaceholder = grid.RowCount;
        DataGridViewRow row1 = CreateDetachedRow(2, "x");
        DataGridViewRow row2 = CreateDetachedRow(2, "y");

        Action action = operation switch
        {
            "InsertCount" => () => grid.Rows.Insert(afterPlaceholder, 1),
            "InsertRow" => () => grid.Rows.Insert(afterPlaceholder, row1),
            "InsertValues" => () => grid.Rows.Insert(afterPlaceholder, "x", "y"),
            "InsertRange" => () => grid.Rows.InsertRange(afterPlaceholder, row1, row2),
            "InsertCopies" => () => grid.Rows.InsertCopies(0, afterPlaceholder, 1),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };

        Assert.Throws<InvalidOperationException>(action);
        Assert.Equal(before, Snapshot(grid));
        Assert.Null(row1.DataGridView);
        Assert.Null(row2.DataGridView);
    }

    // Scenario: out-of-range counts and indexes are rejected with the offending parameter named
    // and leave the rows, values and placeholder untouched.
    [WinFormsTheory]
    [InlineData("AddZero", "count")]
    [InlineData("AddNegative", "count")]
    [InlineData("InsertNegativeIndex", "rowIndex")]
    [InlineData("InsertIndexPastEnd", "rowIndex")]
    [InlineData("InsertZeroCount", "count")]
    [InlineData("AddCopyNegative", "indexSource")]
    [InlineData("AddCopiesZeroCount", "count")]
    [InlineData("InsertCopiesSourcePastEnd", "indexSource")]
    [InlineData("InsertCopiesNegativeDestination", "indexDestination")]
    [InlineData("RemoveAtPastEnd", "index")]
    public void DataGridViewRowCollection_InvalidIndexOrCount_ThrowsAndKeepsRows(string operation, string paramName)
    {
        using DataGridView grid = CreateUnboundGrid();
        grid.Rows.Add("a", "1");
        grid.Rows.Add("b", "2");
        var before = Snapshot(grid);
        int count = grid.RowCount;

        Action action = operation switch
        {
            "AddZero" => () => grid.Rows.Add(0),
            "AddNegative" => () => grid.Rows.Add(-1),
            "InsertNegativeIndex" => () => grid.Rows.Insert(-1, 1),
            "InsertIndexPastEnd" => () => grid.Rows.Insert(count + 1, 1),
            "InsertZeroCount" => () => grid.Rows.Insert(0, 0),
            "AddCopyNegative" => () => grid.Rows.AddCopy(-1),
            "AddCopiesZeroCount" => () => grid.Rows.AddCopies(0, 0),
            "InsertCopiesSourcePastEnd" => () => grid.Rows.InsertCopies(count, 0, 1),
            "InsertCopiesNegativeDestination" => () => grid.Rows.InsertCopies(0, -1, 1),
            "RemoveAtPastEnd" => () => grid.Rows.RemoveAt(count),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };

        Assert.Throws<ArgumentOutOfRangeException>(paramName, action);
        Assert.Equal(before, Snapshot(grid));
    }

    // Scenario: a single row that is invalid for the grid (too many cells or owned by another grid)
    // is rejected by Add and Insert without being attached or altered.
    [WinFormsTheory]
    [InlineData("TooManyCells", false)]
    [InlineData("TooManyCells", true)]
    [InlineData("OwnedByOtherGrid", false)]
    [InlineData("OwnedByOtherGrid", true)]
    public void DataGridViewRowCollection_AddOrInsertInvalidRow_ThrowsAndKeepsCollections(string invalidKind, bool insert)
    {
        using DataGridView grid = CreateUnboundGrid();
        using DataGridView otherGrid = CreateUnboundGrid(allowUserToAddRows: false);
        grid.Rows.Add("a", "1");
        var before = Snapshot(grid);

        DataGridViewRow row = CreateDetachedRow(invalidKind == "TooManyCells" ? 3 : 2, "x");
        if (invalidKind == "OwnedByOtherGrid")
        {
            otherGrid.Rows.Add(row);
        }

        int rowCellCount = row.Cells.Count;
        Action action = insert ? () => grid.Rows.Insert(0, row) : () => grid.Rows.Add(row);

        if (invalidKind == "TooManyCells")
        {
            Assert.Throws<ArgumentException>("dataGridViewRow", action);
        }
        else
        {
            Assert.Throws<InvalidOperationException>(action);
        }

        Assert.Equal(before, Snapshot(grid));
        Assert.Equal(rowCellCount, row.Cells.Count);
        if (invalidKind == "OwnedByOtherGrid")
        {
            Assert.Same(otherGrid, row.DataGridView);
            Assert.Equal(1, otherGrid.RowCount);
        }
        else
        {
            Assert.Null(row.DataGridView);
            Assert.Equal(-1, row.Index);
        }
    }

    public static TheoryData<bool, string> AddRangeInvalidRowData()
    {
        TheoryData<bool, string> data = [];
        foreach (bool allowUserToAddRows in new[] { true, false })
        {
            foreach (string invalidKind in new[] { "Null", "TooManyCells", "Duplicate", "OwnedByOtherGrid" })
            {
                data.Add(allowUserToAddRows, invalidKind);
            }
        }

        return data;
    }

    // Scenario: when a batch of rows contains one invalid entry, AddRange and InsertRange reject
    // the whole batch atomically: no row is added and the valid rows are neither attached nor
    // completed with extra cells.
    [WinFormsTheory]
    [MemberData(nameof(AddRangeInvalidRowData))]
    public void DataGridViewRowCollection_AddRangeOrInsertRangeWithInvalidRow_AddsNothing(bool allowUserToAddRows, string invalidKind)
    {
        using DataGridView grid = CreateUnboundGrid(columnCount: 3, allowUserToAddRows: allowUserToAddRows);
        using DataGridView otherGrid = CreateUnboundGrid(allowUserToAddRows: false);
        grid.Rows.Add("a", "1", "!");
        var before = Snapshot(grid);

        DataGridViewRow first = CreateDetachedRow(1, "first");
        DataGridViewRow last = CreateDetachedRow(1, "last");
        DataGridViewRow invalid = invalidKind switch
        {
            "Null" => null,
            "TooManyCells" => CreateDetachedRow(4, "bad"),
            "Duplicate" => first,
            "OwnedByOtherGrid" => CreateDetachedRow(1, "bad"),
            _ => throw new ArgumentOutOfRangeException(nameof(invalidKind))
        };

        if (invalidKind == "OwnedByOtherGrid")
        {
            otherGrid.Rows.Add(invalid);
        }

        Assert.Throws<InvalidOperationException>(() => grid.Rows.AddRange(first, invalid, last));
        Assert.Throws<InvalidOperationException>(() => grid.Rows.InsertRange(0, first, invalid, last));

        Assert.Equal(before, Snapshot(grid));
        foreach (DataGridViewRow row in new[] { first, last })
        {
            Assert.Null(row.DataGridView);
            Assert.Equal(-1, row.Index);
            Assert.Single(row.Cells);
        }
    }

    // Scenario: a valid batch is added atomically in order, ahead of the placeholder, with every
    // row completed to the column count.
    [WinFormsTheory]
    [BoolData]
    public void DataGridViewRowCollection_AddRange_AddsAllRowsInOrder(bool allowUserToAddRows)
    {
        using DataGridView grid = CreateUnboundGrid(allowUserToAddRows: allowUserToAddRows);
        grid.Rows.Add("a", "1");
        DataGridViewRow b = CreateDetachedRow(1, "b");
        DataGridViewRow c = CreateDetachedRow(2, "c");

        grid.Rows.AddRange(b, c);

        string expected = "[a,1];[b,<null>];[c,c]";
        Assert.Equal(
            allowUserToAddRows ? (4, 3, $"{expected};*[<null>,<null>]") : (3, -1, expected),
            Snapshot(grid));
        Assert.Equal(1, b.Index);
        Assert.Equal(2, c.Index);
        Assert.Equal(2, b.Cells.Count);
    }

    // Scenario: a row template with more cells than the grid has columns cannot be used to create
    // rows; every template-based creation path is rejected and the grid and template are unchanged.
    [WinFormsTheory]
    [InlineData("Add", typeof(InvalidOperationException))]
    [InlineData("AddCount", typeof(InvalidOperationException))]
    [InlineData("AddValues", typeof(InvalidOperationException))]
    [InlineData("InsertCount", typeof(InvalidOperationException))]
    [InlineData("InsertValues", typeof(ArgumentException))]
    [InlineData("RowCount", typeof(InvalidOperationException))]
    public void DataGridViewRowCollection_RowTemplateWithTooManyCells_ThrowsAndKeepsRows(string operation, Type exceptionType)
    {
        using DataGridView grid = CreateUnboundGrid();
        grid.Rows.Add("a", "1");
        var before = Snapshot(grid);
        DataGridViewRow template = CreateDetachedRow(3);
        grid.RowTemplate = template;

        Action action = operation switch
        {
            "Add" => () => grid.Rows.Add(),
            "AddCount" => () => grid.Rows.Add(2),
            "AddValues" => () => grid.Rows.Add("x", "y"),
            "InsertCount" => () => grid.Rows.Insert(0, 1),
            "InsertValues" => () => grid.Rows.Insert(0, "x", "y"),
            "RowCount" => () => grid.RowCount = 5,
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };

        Assert.Throws(exceptionType, action);
        Assert.Equal(before, Snapshot(grid));
        Assert.Same(template, grid.RowTemplate);
        Assert.Null(template.DataGridView);
        Assert.Equal(3, template.Cells.Count);
    }

    // Scenario: a row template with fewer cells than columns is completed for each created row,
    // so new rows always have one cell per column.
    [WinFormsFact]
    public void DataGridViewRowCollection_RowTemplateWithFewerCells_CreatesCompleteRows()
    {
        using DataGridView grid = CreateUnboundGrid(columnCount: 3);
        grid.RowTemplate = CreateDetachedRow(1);

        grid.Rows.Add("a", "b", "c");
        grid.Rows.Add(2);

        Assert.Equal(4, grid.RowCount);
        foreach (DataGridViewRow row in grid.Rows)
        {
            Assert.Equal(3, row.Cells.Count);
        }

        Assert.Equal("c", grid[2, 0].Value);
        Assert.Single(grid.RowTemplate.Cells);
    }

    // Scenario: with no columns, every row creation API is rejected and the grid stays empty.
    [WinFormsTheory]
    [InlineData("Add")]
    [InlineData("AddCount")]
    [InlineData("AddValues")]
    [InlineData("AddRow")]
    [InlineData("InsertCount")]
    [InlineData("InsertRow")]
    [InlineData("AddRange")]
    public void DataGridViewRowCollection_NoColumns_ThrowsAndAddsNothing(string operation)
    {
        using DataGridView grid = new();
        DataGridViewRow row1 = new();
        DataGridViewRow row2 = new();

        Action action = operation switch
        {
            "Add" => () => grid.Rows.Add(),
            "AddCount" => () => grid.Rows.Add(2),
            "AddValues" => () => grid.Rows.Add("x"),
            "AddRow" => () => grid.Rows.Add(row1),
            "InsertCount" => () => grid.Rows.Insert(0, 1),
            "InsertRow" => () => grid.Rows.Insert(0, row1),
            "AddRange" => () => grid.Rows.AddRange(row1, row2),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };

        Assert.Throws<InvalidOperationException>(action);
        Assert.Equal(0, grid.RowCount);
        Assert.Equal(0, grid.ColumnCount);
        Assert.Equal(-1, grid.NewRowIndex);
        Assert.Null(row1.DataGridView);
        Assert.Null(row2.DataGridView);
    }

    // Scenario: the placeholder cannot be removed directly, while Clear removes the code-added rows
    // and immediately recreates the placeholder when user additions are allowed.
    [WinFormsTheory]
    [BoolData]
    public void DataGridViewRowCollection_ClearAndRemovePlaceholder_KeepsPlaceholderWhenAllowed(bool allowUserToAddRows)
    {
        using DataGridView grid = CreateUnboundGrid(allowUserToAddRows: allowUserToAddRows);
        grid.Rows.Add("a", "1");
        grid.Rows.Add("b", "2");

        if (allowUserToAddRows)
        {
            var before = Snapshot(grid);
            Assert.Throws<InvalidOperationException>(() => grid.Rows.RemoveAt(grid.NewRowIndex));
            Assert.Equal(before, Snapshot(grid));
        }

        grid.Rows.Clear();

        Assert.Equal(
            allowUserToAddRows ? (1, 0, "*[<null>,<null>]") : (0, -1, string.Empty),
            Snapshot(grid));
    }

    // Scenario: RowCount counts the placeholder; growing it appends blank rows before the
    // placeholder and shrinking it removes rows from the tail while preserving earlier values.
    [WinFormsTheory]
    [BoolData]
    public void DataGridView_RowCountSet_GrowsAndShrinksAroundPlaceholder(bool allowUserToAddRows)
    {
        using DataGridView grid = CreateUnboundGrid(allowUserToAddRows: allowUserToAddRows);
        grid.Rows.Add("a", "1");

        grid.RowCount = 4;
        Assert.Equal(4, grid.Rows.Count);
        Assert.Equal(allowUserToAddRows ? 3 : -1, grid.NewRowIndex);
        Assert.Equal("a", grid[0, 0].Value);

        grid.RowCount = 2;
        Assert.Equal(
            allowUserToAddRows ? (2, 1, "[a,1];*[<null>,<null>]") : (2, -1, "[a,1];[<null>,<null>]"),
            Snapshot(grid));
    }

    // Scenario: RowCount cannot be set below the placeholder minimum or to a negative value, and
    // the rejected value leaves the rows untouched; without a placeholder zero clears all rows.
    [WinFormsTheory]
    [InlineData(true, -1)]
    [InlineData(true, 0)]
    [InlineData(false, -1)]
    public void DataGridView_RowCountSetBelowMinimum_ThrowsAndKeepsRows(bool allowUserToAddRows, int value)
    {
        using DataGridView grid = CreateUnboundGrid(allowUserToAddRows: allowUserToAddRows);
        grid.Rows.Add("a", "1");
        var before = Snapshot(grid);

        Assert.Throws<ArgumentOutOfRangeException>("value", () => grid.RowCount = value);
        Assert.Equal(before, Snapshot(grid));
    }

    // Scenario: without a placeholder, setting RowCount to zero removes every row but keeps the columns.
    [WinFormsFact]
    public void DataGridView_RowCountSetZeroWithoutPlaceholder_RemovesAllRows()
    {
        using DataGridView grid = CreateUnboundGrid(allowUserToAddRows: false);
        grid.Rows.Add("a", "1");

        grid.RowCount = 0;

        Assert.Equal(0, grid.RowCount);
        Assert.Equal(2, grid.ColumnCount);
    }

    // Scenario: setting RowCount on a grid without columns creates a single text box column so the
    // requested number of rows, including the placeholder, can exist.
    [WinFormsTheory]
    [BoolData]
    public void DataGridView_RowCountSetWithoutColumns_CreatesTextBoxColumn(bool allowUserToAddRows)
    {
        using DataGridView grid = new() { AllowUserToAddRows = allowUserToAddRows };

        grid.RowCount = 3;

        Assert.Equal(1, grid.ColumnCount);
        Assert.IsType<DataGridViewTextBoxColumn>(grid.Columns[0]);
        Assert.Equal(3, grid.RowCount);
        Assert.Equal(allowUserToAddRows ? 2 : -1, grid.NewRowIndex);
    }
}
