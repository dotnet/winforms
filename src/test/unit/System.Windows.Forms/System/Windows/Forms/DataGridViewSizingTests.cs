// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the cells and constraints used to size grid rows and columns.
/// </summary>
public class DataGridViewSizingTests
{
    private const int InitialRowHeight = 64;
    private const int HiddenRow = 1;
    private const int OffscreenRow = 3;

    public static TheoryData<DataGridViewAutoSizeColumnsMode, bool, bool, bool, bool> ColumnSizingModes { get; } = new()
    {
        { DataGridViewAutoSizeColumnsMode.ColumnHeader, true, true, false, false },
        { DataGridViewAutoSizeColumnsMode.AllCellsExceptHeader, true, false, true, true },
        { DataGridViewAutoSizeColumnsMode.AllCells, true, true, true, true },
        { DataGridViewAutoSizeColumnsMode.DisplayedCellsExceptHeader, true, false, true, false },
        { DataGridViewAutoSizeColumnsMode.DisplayedCells, true, true, true, false },
        { DataGridViewAutoSizeColumnsMode.DisplayedCells, false, false, true, false }
    };

    [WinFormsTheory]
    [MemberData(nameof(ColumnSizingModes))]
    public void ColumnSizing_MeasuresOnlyCellsSelectedByMode(
        DataGridViewAutoSizeColumnsMode mode,
        bool headersVisible,
        bool measureHeader,
        bool measureDisplayedRows,
        bool measureOffscreenRow)
    {
        // Bulk and automatic column sizing use the requested header and row measurements, including a partial row.
        using DataGridView grid = CreateGrid();
        grid.ColumnHeadersVisible = headersVisible;
        grid.Height = (headersVisible ? grid.ColumnHeadersHeight : 0) + InitialRowHeight * 3 / 2;
        PreferredSizeProbe header = new(new Size(160, 0));
        PreferredSizeProbe[] cells = [new(new Size(100, 0)), new(new Size(250, 0)), new(new Size(140, 0)), new(new Size(180, 0))];
        DataGridViewTextBoxColumn column = new() { HeaderCell = new MeasuringColumnHeader(header), Width = 60 };
        grid.Columns.Add(column);
        for (int rowIndex = 0; rowIndex < cells.Length; rowIndex++)
        {
            DataGridViewRow row = new() { Height = InitialRowHeight, Visible = rowIndex != HiddenRow };
            row.Cells.Add(new MeasuringCell(cells[rowIndex]));
            grid.Rows.Add(row);
        }

        Assert.NotEqual(IntPtr.Zero, grid.Handle);
        AssertDisplayedRows(grid);
        int manualWidth = column.Width;
        grid.AutoResizeColumns(mode);
        AssertMeasurementsAndWidth();

        column.Width = manualWidth;
        header.Calls.Clear();
        foreach (PreferredSizeProbe cell in cells)
        {
            cell.Calls.Clear();
        }

        grid.AutoSizeColumnsMode = mode;
        AssertMeasurementsAndWidth();

        void AssertMeasurementsAndWidth()
        {
            AssertMeasured(header, -1, new Size(0, grid.ColumnHeadersHeight), measureHeader);
            int expectedWidth = measureHeader ? header.PreferredSize.Width : 0;
            for (int rowIndex = 0; rowIndex < cells.Length; rowIndex++)
            {
                bool expected = ShouldMeasureRow(rowIndex, measureDisplayedRows, measureOffscreenRow);
                PreferredSizeProbe cell = cells[rowIndex];
                AssertMeasured(cell, rowIndex, new Size(0, InitialRowHeight), expected);
                if (expected)
                {
                    expectedWidth = Math.Max(expectedWidth, cell.PreferredSize.Width);
                }
            }

            Assert.Equal(expectedWidth, column.Width);
        }
    }

    public static TheoryData<DataGridViewAutoSizeRowsMode, bool, bool, bool, bool> RowSizingModes { get; } = new()
    {
        { DataGridViewAutoSizeRowsMode.AllHeaders, true, true, false, true },
        { DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders, true, false, true, true },
        { DataGridViewAutoSizeRowsMode.AllCells, true, true, true, true },
        { DataGridViewAutoSizeRowsMode.DisplayedHeaders, true, true, false, false },
        { DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders, true, false, true, false },
        { DataGridViewAutoSizeRowsMode.DisplayedCells, true, true, true, false },
        { DataGridViewAutoSizeRowsMode.DisplayedCells, false, false, true, false }
    };

    [WinFormsTheory]
    [MemberData(nameof(RowSizingModes))]
    public void RowSizing_MeasuresOnlyCellsSelectedByMode(
        DataGridViewAutoSizeRowsMode mode,
        bool headersVisible,
        bool measureHeader,
        bool measureCells,
        bool measureOffscreenRow)
    {
        // Bulk and automatic row sizing both honor header flags, row visibility, and fixed column widths.
        using DataGridView grid = CreateGrid();
        grid.RowHeadersVisible = headersVisible;
        grid.Height = grid.ColumnHeadersHeight + InitialRowHeight * 3 / 2;
        DataGridViewTextBoxColumn firstColumn = new() { Width = 100 };
        DataGridViewTextBoxColumn secondColumn = new() { Width = 120 };
        DataGridViewTextBoxColumn hiddenColumn = new() { Width = 80, Visible = false };
        grid.Columns.AddRange(firstColumn, secondColumn, hiddenColumn);
        PreferredSizeProbe header = new(new Size(0, 82));
        PreferredSizeProbe firstCell = new(new Size(0, 70));
        PreferredSizeProbe secondCell = new(new Size(0, 76));
        PreferredSizeProbe hiddenCell = new(new Size(0, 200));
        for (int rowIndex = 0; rowIndex <= OffscreenRow; rowIndex++)
        {
            DataGridViewRow row = new()
            {
                HeaderCell = new MeasuringRowHeader(header),
                Height = InitialRowHeight,
                Visible = rowIndex != HiddenRow
            };
            row.Cells.AddRange(new MeasuringCell(firstCell), new MeasuringCell(secondCell), new MeasuringCell(hiddenCell));
            grid.Rows.Add(row);
        }

        Assert.NotEqual(IntPtr.Zero, grid.Handle);
        AssertDisplayedRows(grid);
        grid.AutoResizeRows(mode);
        AssertMeasurementsAndHeights();

        foreach (DataGridViewRow row in grid.Rows)
        {
            row.Height = InitialRowHeight;
        }

        header.Calls.Clear();
        firstCell.Calls.Clear();
        secondCell.Calls.Clear();
        hiddenCell.Calls.Clear();

        grid.AutoSizeRowsMode = mode;
        AssertMeasurementsAndHeights();

        void AssertMeasurementsAndHeights()
        {
            int[] measuredRows = measureOffscreenRow ? [0, 2, OffscreenRow] : [0, 2];
            AssertMeasuredRows(header, new Size(grid.RowHeadersWidth, 0), measureHeader ? measuredRows : []);
            AssertMeasuredRows(firstCell, new Size(firstColumn.Width, 0), measureCells ? measuredRows : []);
            AssertMeasuredRows(secondCell, new Size(secondColumn.Width, 0), measureCells ? measuredRows : []);
            Assert.Empty(hiddenCell.Calls);

            int measuredHeight = measureHeader ? header.PreferredSize.Height : secondCell.PreferredSize.Height;
            for (int rowIndex = 0; rowIndex <= OffscreenRow; rowIndex++)
            {
                Assert.Equal(measuredRows.Contains(rowIndex) ? measuredHeight : InitialRowHeight, grid.Rows[rowIndex].Height);
            }
        }
    }

    [WinFormsFact]
    public void AutoResizeColumn_ClampsOnlyTargetColumnUntilAllColumnsAreResized()
    {
        // One-shot column sizing respects the target minimum and leaves other columns alone until bulk sizing.
        using DataGridView grid = CreateGrid();
        PreferredSizeProbe header = new(new Size(40, 0));
        PreferredSizeProbe cell = new(new Size(30, 0));
        PreferredSizeProbe otherHeader = new(new Size(90, 0));
        PreferredSizeProbe otherCell = new(new Size(110, 0));
        DataGridViewTextBoxColumn target = new() { HeaderCell = new MeasuringColumnHeader(header), MinimumWidth = 70, Width = 100 };
        DataGridViewTextBoxColumn other = new() { HeaderCell = new MeasuringColumnHeader(otherHeader), Width = 150 };
        grid.Columns.Add(target);
        grid.Columns.Add(other);
        DataGridViewRow row = new() { Height = InitialRowHeight };
        row.Cells.AddRange(new MeasuringCell(cell), new MeasuringCell(otherCell));
        grid.Rows.Add(row);
        Assert.NotEqual(IntPtr.Zero, grid.Handle);
        int otherWidth = other.Width;

        grid.AutoResizeColumn(target.Index);

        Assert.Equal(target.MinimumWidth, target.Width);
        Assert.Equal(otherWidth, other.Width);
        AssertMeasured(header, -1, new Size(0, grid.ColumnHeadersHeight), expected: true);
        AssertMeasured(cell, 0, new Size(0, row.Height), expected: true);
        Assert.Empty(otherHeader.Calls);
        Assert.Empty(otherCell.Calls);

        grid.AutoResizeColumns();

        Assert.Equal(target.MinimumWidth, target.Width);
        AssertMeasured(otherHeader, -1, new Size(0, grid.ColumnHeadersHeight), expected: true);
        AssertMeasured(otherCell, 0, new Size(0, row.Height), expected: true);
        Assert.Equal(otherCell.PreferredSize.Width, other.Width);
    }

    [WinFormsFact]
    public void AutoSizeColumnsMode_MeasuresWithAndWithoutRowHeightWhenBothAxesAutoSize()
    {
        // When both axes autosize, the first column pass is unconstrained and the second uses the fitted row height.
        using DataGridView grid = CreateGrid();
        const int InitialWidth = 80;
        const int FirstPassWidth = 120;
        const int FirstHeight = 45;
        const int FittedHeight = 60;
        const int FittedWidth = 160;
        PreferredSizeProbe cell = new(Size.Empty, constraint => constraint switch
        {
            { IsEmpty: true } => new Size(FirstPassWidth, 0),
            { Width: InitialWidth } => new Size(0, FirstHeight),
            { Width: > 0 } => new Size(0, FittedHeight),
            { Height: FittedHeight } => new Size(FittedWidth, 0),
            _ => new Size(100, 0)
        });
        DataGridViewTextBoxColumn column = new() { Width = InitialWidth };
        grid.Columns.Add(column);
        DataGridViewRow row = new() { Height = InitialRowHeight };
        row.Cells.Add(new MeasuringCell(cell));
        grid.Rows.Add(row);
        Assert.NotEqual(IntPtr.Zero, grid.Handle);
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders;
        Assert.Equal(FirstHeight, grid.Rows[0].Height);
        cell.Calls.Clear();

        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCellsExceptHeader;

        Assert.Contains((0, Size.Empty), cell.Calls);
        Assert.Contains((0, new Size(FirstPassWidth, 0)), cell.Calls);
        Assert.Contains((0, new Size(0, FittedHeight)), cell.Calls);
        Assert.Equal(FittedHeight, grid.Rows[0].Height);
        Assert.Equal(FittedWidth, column.Width);
    }

    [WinFormsFact]
    public void AutoSizeModes_RemeasureCellAfterValueChanges()
    {
        // Changing a value remeasures the affected cell without another explicit sizing call.
        using DataGridView grid = CreateGrid();
        Size originalSize = new(80, 40);
        Size expandedSize = new(140, 70);
        MeasuringCell? cell = null;
        PreferredSizeProbe probe = new(originalSize, _ => cell?.Value is "expanded" ? expandedSize : originalSize);
        cell = new MeasuringCell(probe);
        DataGridViewTextBoxColumn column = new();
        grid.Columns.Add(column);
        DataGridViewRow row = new() { Height = InitialRowHeight };
        row.Cells.Add(cell);
        grid.Rows.Add(row);
        Assert.NotEqual(IntPtr.Zero, grid.Handle);
        _ = grid.Rows[0];
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCellsExceptHeader;
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders;
        Assert.Equal(originalSize, new Size(column.Width, row.Height));
        probe.Calls.Clear();

        cell.Value = "expanded";

        Assert.Contains((0, new Size(0, expandedSize.Height)), probe.Calls);
        Assert.Contains((0, new Size(expandedSize.Width, 0)), probe.Calls);
        Assert.Equal(expandedSize, new Size(column.Width, row.Height));
    }

    [WinFormsFact]
    public void AutoResizeRow_ClampsOnlyTargetRowUntilAllRowsAreResized()
    {
        // One-shot row sizing respects the target minimum and leaves other rows alone until bulk sizing.
        using DataGridView grid = CreateGrid();
        DataGridViewTextBoxColumn column = new() { Width = 100 };
        grid.Columns.Add(column);
        PreferredSizeProbe header = new(new Size(0, 32));
        PreferredSizeProbe cell = new(new Size(0, 40));
        grid.Rows.Add(CreateRow(new MeasuringRowHeader(header), new MeasuringCell(cell)));
        grid.Rows.Add(CreateRow(new MeasuringRowHeader(header), new MeasuringCell(cell)));
        Assert.NotEqual(IntPtr.Zero, grid.Handle);
        DataGridViewRow target = grid.Rows[0];
        DataGridViewRow other = grid.Rows[1];
        target.MinimumHeight = 48;

        grid.AutoResizeRow(target.Index);

        Assert.Equal(target.MinimumHeight, target.Height);
        Assert.Equal(InitialRowHeight, other.Height);
        AssertMeasured(header, target.Index, new Size(grid.RowHeadersWidth, 0), expected: true);
        AssertMeasured(cell, target.Index, new Size(column.Width, 0), expected: true);

        grid.AutoResizeRows();

        Assert.Equal(target.MinimumHeight, target.Height);
        Assert.Equal(cell.PreferredSize.Height, other.Height);

        static DataGridViewRow CreateRow(DataGridViewRowHeaderCell header, DataGridViewCell cell)
        {
            DataGridViewRow row = new() { Height = InitialRowHeight, HeaderCell = header };
            row.Cells.Add(cell);
            return row;
        }
    }

    [WinFormsFact]
    public void FillColumns_RedistributeVisibleSpaceAndRespectMinimumWidths()
    {
        // Fill columns split space by weight, excluding hidden columns and reserving space for visible fixed columns.
        using DataGridView grid = CreateGrid();
        grid.RowHeadersVisible = false;
        DataGridViewTextBoxColumn frozen = new() { Frozen = true, Visible = false, Width = 100 };
        DataGridViewTextBoxColumn first = new() { FillWeight = 1, MinimumWidth = 20 };
        DataGridViewTextBoxColumn second = new() { FillWeight = 1, MinimumWidth = 40 };
        grid.Columns.AddRange(frozen, first, second);
        Assert.NotEqual(IntPtr.Zero, grid.Handle);
        int frozenWidth = frozen.Width;

        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        Assert.Equal(DataGridViewAutoSizeColumnMode.Fill, frozen.InheritedAutoSizeMode);
        Assert.Equal(frozenWidth, frozen.Width);
        Assert.Equal(grid.ClientSize.Width / 2, first.Width);
        Assert.Equal(first.Width, second.Width);

        frozen.Visible = true;
        Assert.True(frozen.Frozen);
        Assert.Equal(DataGridViewAutoSizeColumnMode.None, frozen.AutoSizeMode);
        Assert.Equal(frozenWidth, frozen.Width);
        int remainingWidth = grid.ClientSize.Width - frozenWidth;
        Assert.Equal(remainingWidth / 2, first.Width);
        Assert.Equal(first.Width, second.Width);

        second.FillWeight = 3;
        Assert.Equal(remainingWidth / 4, first.Width);
        Assert.Equal(remainingWidth - first.Width, second.Width);

        int secondWidth = second.Width;
        second.Visible = false;
        Assert.Equal(remainingWidth, first.Width);
        Assert.Equal(secondWidth, second.Width);
        second.Visible = true;
        Assert.Equal(remainingWidth / 4, first.Width);
        Assert.Equal(secondWidth, second.Width);

        first.MinimumWidth = 120;
        Assert.Equal(first.MinimumWidth, first.Width);
        Assert.Equal(remainingWidth - first.Width, second.Width);

        int requiredWidth = frozenWidth + first.MinimumWidth + second.MinimumWidth;
        grid.ClientSize = new Size(requiredWidth - 1, grid.ClientSize.Height);

        Assert.Equal(first.MinimumWidth, first.Width);
        Assert.Equal(second.MinimumWidth, second.Width);
        Assert.True(frozen.Width + first.Width + second.Width > grid.ClientSize.Width);
        Assert.Equal(frozenWidth, frozen.Width);
    }

    [WinFormsFact]
    public void AutoResizeColumn_InFillMode_ReservesRoomForOtherColumns()
    {
        // A content-based resize of a fill column cannot take space reserved by another column's minimum.
        using DataGridView grid = CreateGrid();
        grid.RowHeadersVisible = false;
        PreferredSizeProbe header = new(new Size(380, 0));
        DataGridViewTextBoxColumn target = new() { HeaderCell = new MeasuringColumnHeader(header) };
        DataGridViewTextBoxColumn other = new() { MinimumWidth = 80 };
        grid.Columns.Add(target);
        grid.Columns.Add(other);
        Assert.NotEqual(IntPtr.Zero, grid.Handle);
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        float originalWeight = target.FillWeight;

        grid.AutoResizeColumn(target.Index, DataGridViewAutoSizeColumnMode.ColumnHeader);

        AssertMeasured(header, -1, new Size(0, grid.ColumnHeadersHeight), expected: true);
        Assert.Equal(other.MinimumWidth, other.Width);
        Assert.Equal(grid.ClientSize.Width - other.Width, target.Width);
        Assert.True(target.FillWeight > originalWeight);
        Assert.Equal(DataGridViewAutoSizeColumnMode.Fill, target.InheritedAutoSizeMode);
    }

    [WinFormsTheory]
    [InlineData(DataGridViewAutoSizeColumnsMode.ColumnHeader)]
    [InlineData(DataGridViewAutoSizeColumnsMode.Fill)]
    public void AutoSizeColumnsMode_RejectsIncompatibleColumnWithoutResizing(DataGridViewAutoSizeColumnsMode mode)
    {
        // The grid rejects header-only sizing without headers and inherited fill on a visible frozen column.
        using DataGridView grid = CreateGrid();
        grid.ColumnHeadersVisible = mode != DataGridViewAutoSizeColumnsMode.ColumnHeader;
        grid.RowHeadersVisible = false;
        DataGridViewTextBoxColumn fixedColumn = new() { Frozen = true, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, Width = 60 };
        DataGridViewTextBoxColumn blocker = new() { Frozen = true, Width = 80 };
        DataGridViewTextBoxColumn scrolling = new() { Width = 100 };
        grid.Columns.AddRange(fixedColumn, blocker, scrolling);
        Assert.NotEqual(IntPtr.Zero, grid.Handle);
        int notifications = 0;
        grid.AutoSizeColumnsModeChanged += (_, _) => notifications++;
        grid.ColumnWidthChanged += (_, _) => notifications++;

        Assert.Throws<InvalidOperationException>(() => grid.AutoSizeColumnsMode = mode);

        Assert.Equal(DataGridViewAutoSizeColumnsMode.None, grid.AutoSizeColumnsMode);
        Assert.Equal(DataGridViewAutoSizeColumnMode.NotSet, blocker.AutoSizeMode);
        Assert.Equal(DataGridViewAutoSizeColumnMode.None, scrolling.InheritedAutoSizeMode);
        Assert.Equal(60, fixedColumn.Width);
        Assert.Equal(80, blocker.Width);
        Assert.Equal(100, scrolling.Width);
        Assert.Equal(0, notifications);

        if (mode == DataGridViewAutoSizeColumnsMode.Fill)
        {
            blocker.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            grid.AutoSizeColumnsMode = mode;

            Assert.Equal(DataGridViewAutoSizeColumnMode.Fill, scrolling.InheritedAutoSizeMode);
            Assert.Equal(60, fixedColumn.Width);
            Assert.Equal(80, blocker.Width);
            Assert.Equal(grid.ClientSize.Width - fixedColumn.Width - blocker.Width, scrolling.Width);
        }
        else
        {
            grid.ColumnHeadersVisible = true;
            grid.AutoSizeColumnsMode = mode;

            Assert.Equal(DataGridViewAutoSizeColumnMode.ColumnHeader, blocker.InheritedAutoSizeMode);
            Assert.Equal(DataGridViewAutoSizeColumnMode.None, fixedColumn.InheritedAutoSizeMode);
        }
    }

    [WinFormsTheory]
    [InlineData(DataGridViewAutoSizeRowsMode.AllHeaders)]
    [InlineData(DataGridViewAutoSizeRowsMode.DisplayedHeaders)]
    public void HeaderOnlyRowSizing_RejectsHiddenHeadersWithoutResizing(DataGridViewAutoSizeRowsMode mode)
    {
        // Neither persistent nor one-shot header-only sizing can resize a grid with hidden row headers.
        using DataGridView grid = CreateGrid();
        grid.RowHeadersVisible = false;
        grid.Columns.Add(new DataGridViewTextBoxColumn());
        grid.Rows.Add(new DataGridViewRow { Height = InitialRowHeight });
        Assert.NotEqual(IntPtr.Zero, grid.Handle);
        int notifications = 0;
        grid.AutoSizeRowsModeChanged += (_, _) => notifications++;
        grid.RowHeightChanged += (_, _) => notifications++;

        Assert.Throws<InvalidOperationException>(() => grid.AutoSizeRowsMode = mode);
        AssertUnchanged();
        Assert.Throws<InvalidOperationException>(() => grid.AutoResizeRows(mode));
        AssertUnchanged();
        Assert.Throws<InvalidOperationException>(() => grid.AutoResizeRow(0, DataGridViewAutoSizeRowMode.RowHeader));
        AssertUnchanged();

        void AssertUnchanged()
        {
            Assert.Equal(DataGridViewAutoSizeRowsMode.None, grid.AutoSizeRowsMode);
            Assert.Equal(InitialRowHeight, grid.Rows[0].Height);
            Assert.Equal(0, notifications);
        }
    }

    [WinFormsFact]
    public void AutoResizeColumns_RejectsFillAndMissingHeadersWithoutResizing()
    {
        // Explicit column resize rejects fill as a measurement criterion and header-only resize with hidden headers.
        using DataGridView grid = CreateGrid();
        grid.ColumnHeadersVisible = false;
        DataGridViewTextBoxColumn first = new() { Width = 60 };
        DataGridViewTextBoxColumn second = new() { Width = 80 };
        grid.Columns.AddRange(first, second);
        Assert.NotEqual(IntPtr.Zero, grid.Handle);
        int notifications = 0;
        grid.ColumnWidthChanged += (_, _) => notifications++;

        Assert.Throws<ArgumentException>(() => grid.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.Fill));
        AssertUnchanged();
        Assert.Throws<InvalidOperationException>(() => grid.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.ColumnHeader));
        AssertUnchanged();

        void AssertUnchanged()
        {
            Assert.Equal(60, first.Width);
            Assert.Equal(80, second.Width);
            Assert.Equal(0, notifications);
        }
    }

    private static DataGridView CreateGrid()
        => new DataGridView
        {
            AllowUserToAddRows = false,
            BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.None,
            ClientSize = new Size(400, 160),
            ColumnHeadersHeight = 32,
            RowHeadersWidth = 48,
            ScrollBars = ScrollBars.None,
            Visible = false
        };

    private static void AssertDisplayedRows(DataGridView grid)
    {
        Assert.Equal(0, grid.FirstDisplayedScrollingRowIndex);
        Assert.Equal(2, grid.DisplayedRowCount(includePartialRow: true));
        Assert.Equal(1, grid.DisplayedRowCount(includePartialRow: false));
    }

    private static bool ShouldMeasureRow(int rowIndex, bool measureDisplayedRows, bool measureOffscreenRow)
        => rowIndex switch
        {
            HiddenRow => false,
            OffscreenRow => measureOffscreenRow,
            _ => measureDisplayedRows
        };

    private static void AssertMeasured(PreferredSizeProbe probe, int rowIndex, Size constraint, bool expected)
        => AssertMeasuredRows(probe, constraint, expected ? [rowIndex] : []);

    private static void AssertMeasuredRows(PreferredSizeProbe probe, Size constraint, int[] expectedRows)
    {
        Assert.Equal(expectedRows.Order(), probe.Calls.Select(call => call.RowIndex).Distinct().Order());
        Assert.All(probe.Calls, call => Assert.Equal(constraint, call.Constraint));
    }

    /// <summary>
    ///  Supplies a preferred size and records each cell measurement without measuring text.
    /// </summary>
    private sealed class PreferredSizeProbe(Size preferredSize, Func<Size, Size>? measure = null)
    {
        public Size PreferredSize { get; } = preferredSize;
        public List<(int RowIndex, Size Constraint)> Calls { get; } = [];

        public Size Measure(int rowIndex, Size constraint)
        {
            Calls.Add((rowIndex, constraint));
            return measure?.Invoke(constraint) ?? PreferredSize;
        }
    }

    /// <summary>
    ///  Records measurements of a body cell.
    /// </summary>
    private sealed class MeasuringCell(PreferredSizeProbe probe) : DataGridViewTextBoxCell
    {
        /// <inheritdoc/>
        protected override Size GetPreferredSize(Graphics graphics, DataGridViewCellStyle cellStyle, int rowIndex, Size constraintSize)
            => probe.Measure(rowIndex, constraintSize);
    }

    /// <summary>
    ///  Records measurements of a column header.
    /// </summary>
    private sealed class MeasuringColumnHeader(PreferredSizeProbe probe) : DataGridViewColumnHeaderCell
    {
        /// <inheritdoc/>
        protected override Size GetPreferredSize(Graphics graphics, DataGridViewCellStyle cellStyle, int rowIndex, Size constraintSize)
            => probe.Measure(rowIndex, constraintSize);
    }

    /// <summary>
    ///  Records measurements of a row header.
    /// </summary>
    private sealed class MeasuringRowHeader(PreferredSizeProbe probe) : DataGridViewRowHeaderCell
    {
        /// <inheritdoc/>
        protected override Size GetPreferredSize(Graphics graphics, DataGridViewCellStyle cellStyle, int rowIndex, Size constraintSize)
            => probe.Measure(rowIndex, constraintSize);
    }
}
