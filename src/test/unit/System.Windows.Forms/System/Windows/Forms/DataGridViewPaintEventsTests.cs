// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

// Covers how DataGridView raises RowPrePaint, CellPainting and RowPostPaint while painting to an offscreen
// Graphics, and how handlers can select paint parts, suppress default painting and use the borrowed Graphics.
public class DataGridViewPaintEventsTests
{
    private const DataGridViewPaintParts HeaderPaintParts = DataGridViewPaintParts.All & ~DataGridViewPaintParts.Focus;

    // Keeps a strip of every data cell free of text so fill colors can be sampled independently of the font.
    private static readonly Padding s_textFreePadding = new(0, 0, 8, 6);

    private static readonly Color s_cellBackColor = Color.Yellow;
    private static readonly Color s_selectionBackColor = Color.Lime;
    private static readonly Color s_gridColor = Color.Red;
    private static readonly Color s_unpainted = Color.Magenta;

    [WinFormsFact]
    public void DataGridView_Paint_RaisesRowAndCellPaintEventsInOrderWithBorrowedGraphics()
    {
        // Scenario: a full paint raises CellPainting for the top-left, column header, row header and data cells,
        // wraps each row's cells in RowPrePaint/RowPostPaint, and hands every handler the caller's Graphics with the
        // default paint parts and header text.
        using PaintingDataGridView grid = CreateGrid();
        List<string> log = [];
        List<CellPaintingRecord> cells = [];
        List<Graphics> graphicsSeen = [];
        grid.RowPrePaint += (sender, e) =>
        {
            Assert.Same(grid, sender);
            Assert.Equal(DataGridViewPaintParts.All, e.PaintParts);
            Assert.False(e.Handled);
            graphicsSeen.Add(e.Graphics);
            log.Add($"Pre:{e.RowIndex}");
        };
        grid.CellPainting += (sender, e) =>
        {
            Assert.Same(grid, sender);
            Assert.False(e.Handled);
            graphicsSeen.Add(e.Graphics!);
            cells.Add(CellPaintingRecord.From(e));
            log.Add($"Cell:{e.RowIndex},{e.ColumnIndex}");
        };
        grid.RowPostPaint += (sender, e) =>
        {
            Assert.Same(grid, sender);
            graphicsSeen.Add(e.Graphics);
            log.Add($"Post:{e.RowIndex}");
        };

        using Bitmap bitmap = CreateCanvas(grid);
        using Graphics graphics = Graphics.FromImage(bitmap);
        grid.PaintOffscreen(graphics);

        string[] expectedLog =
            [
                "Cell:-1,-1", "Cell:-1,0", "Cell:-1,1",
                "Pre:0", "Cell:0,-1", "Cell:0,0", "Cell:0,1", "Post:0",
                "Pre:1", "Cell:1,-1", "Cell:1,0", "Cell:1,1", "Post:1"
            ];
        Assert.Equal(expectedLog, log);
        Assert.All(graphicsSeen, seen => Assert.Same(graphics, seen));

        Assert.Equal(HeaderPaintParts, Find(cells, -1, -1).PaintParts);
        Assert.Equal("Name", Find(cells, -1, 0).FormattedValue);
        Assert.Equal("Value", Find(cells, -1, 1).FormattedValue);
        Assert.Equal(HeaderPaintParts, Find(cells, -1, 0).PaintParts);
        Assert.Equal(HeaderPaintParts, Find(cells, -1, 1).PaintParts);
        Assert.Equal("R0", Find(cells, 0, -1).FormattedValue);
        Assert.Equal(DataGridViewPaintParts.All, Find(cells, 0, -1).PaintParts);
        Assert.Equal(DataGridViewPaintParts.All, Find(cells, 0, 0).PaintParts);
        Assert.Equal("b", Find(cells, 1, 1).FormattedValue);

        // The grid must not dispose or otherwise keep the caller's Graphics: it is still usable afterwards.
        graphics.FillRectangle(Brushes.Black, 0, 0, 1, 1);
        Assert.Equal(Color.Black.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());
    }

    [WinFormsFact]
    public void DataGridView_Paint_RowPrePaintHandled_SkipsOnlyThatRow()
    {
        // Scenario: a RowPrePaint handler that sets Handled suppresses the row header, the cells and RowPostPaint
        // for that row only; the next row is painted normally because the reused event args reset Handled.
        using PaintingDataGridView grid = CreateGrid();
        Dictionary<(int Row, int Column), Rectangle> bounds = CaptureCellBounds(grid);
        List<string> log = [];
        List<CellPaintingRecord> cells = [];
        grid.RowPrePaint += (sender, e) =>
        {
            Assert.False(e.Handled);
            log.Add($"Pre:{e.RowIndex}");
            e.Handled = e.RowIndex == 0;
        };
        grid.CellPainting += (sender, e) =>
        {
            cells.Add(CellPaintingRecord.From(e));
            if (e.RowIndex >= 0)
            {
                log.Add($"Cell:{e.RowIndex},{e.ColumnIndex}");
            }
        };
        grid.RowPostPaint += (sender, e) => log.Add($"Post:{e.RowIndex}");

        using Bitmap bitmap = CreateCanvas(grid);
        using Graphics graphics = Graphics.FromImage(bitmap);
        grid.PaintOffscreen(graphics);

        string[] expectedLog = ["Pre:0", "Pre:1", "Cell:1,-1", "Cell:1,0", "Cell:1,1", "Post:1"];
        Assert.Equal(expectedLog, log);

        // Row 0 keeps the sentinel color because nothing was painted over it; row 1 shows the cell back color.
        Assert.Equal(s_unpainted.ToArgb(), GetFillPixel(bitmap, bounds[(0, 0)]));
        Assert.Equal(s_unpainted.ToArgb(), GetFillPixel(bitmap, bounds[(0, 1)]));
        Assert.Equal(s_cellBackColor.ToArgb(), GetFillPixel(bitmap, Find(cells, 1, 0).CellBounds));
    }

    public static TheoryData<DataGridViewPaintParts> RowPaintParts_TestData() =>
    [
        DataGridViewPaintParts.None,
        DataGridViewPaintParts.Background,
        DataGridViewPaintParts.SelectionBackground,
        DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground,
        DataGridViewPaintParts.Border,
        DataGridViewPaintParts.Border | DataGridViewPaintParts.ContentForeground,
        DataGridViewPaintParts.All & ~DataGridViewPaintParts.Focus
    ];

    [WinFormsTheory]
    [MemberData(nameof(RowPaintParts_TestData))]
    public void DataGridView_Paint_RowPrePaintPaintParts_AppliesToRowHeaderAndCellsOnly(DataGridViewPaintParts paintParts)
    {
        // Scenario: paint parts chosen in RowPrePaint flow to that row's header and data cells, but not to
        // column headers or to the next row, and RowPostPaint is still raised for the row. The selected cell renders
        // its background, selection color and grid line only for the requested parts.
        using PaintingDataGridView grid = CreateGrid();
        grid.Rows[0].Cells[0].Selected = true;
        List<CellPaintingRecord> cells = [];
        List<int> postPainted = [];
        grid.RowPrePaint += (sender, e) =>
        {
            Assert.Equal(DataGridViewPaintParts.All, e.PaintParts);
            if (e.RowIndex == 0)
            {
                e.PaintParts = paintParts;
            }
        };
        grid.CellPainting += (sender, e) => cells.Add(CellPaintingRecord.From(e));
        grid.RowPostPaint += (sender, e) => postPainted.Add(e.RowIndex);

        using Bitmap bitmap = CreateCanvas(grid);
        using Graphics graphics = Graphics.FromImage(bitmap);
        grid.PaintOffscreen(graphics);

        Assert.Equal(paintParts, Find(cells, 0, -1).PaintParts);
        Assert.Equal(paintParts, Find(cells, 0, 0).PaintParts);
        Assert.Equal(paintParts, Find(cells, 0, 1).PaintParts);
        Assert.Equal(HeaderPaintParts, Find(cells, -1, 0).PaintParts);
        Assert.Equal(DataGridViewPaintParts.All, Find(cells, 1, -1).PaintParts);
        Assert.Equal(DataGridViewPaintParts.All, Find(cells, 1, 0).PaintParts);
        int[] expectedPostPainted = [0, 1];
        Assert.Equal(expectedPostPainted, postPainted);

        // Background drives whether the cell is filled at all; SelectionBackground picks the selection color.
        CellPaintingRecord selected = Find(cells, 0, 0);
        Assert.True((selected.State & DataGridViewElementStates.Selected) != 0);
        bool paintsBackground = (paintParts & DataGridViewPaintParts.Background) != 0;
        bool paintsSelection = (paintParts & DataGridViewPaintParts.SelectionBackground) != 0;
        int expectedFill = !paintsBackground
            ? s_unpainted.ToArgb()
            : paintsSelection ? s_selectionBackColor.ToArgb() : s_cellBackColor.ToArgb();
        Assert.Equal(expectedFill, GetFillPixel(bitmap, selected.CellBounds));

        bool paintsBorder = (paintParts & DataGridViewPaintParts.Border) != 0;
        Assert.Equal(paintsBorder ? s_gridColor.ToArgb() : s_unpainted.ToArgb(), GetRightBorderPixel(bitmap, selected.CellBounds));

        // Only ContentForeground draws the cell text over the fill.
        bool paintsText = (paintParts & DataGridViewPaintParts.ContentForeground) != 0;
        Assert.Equal(paintsText, HasPixelOtherThan(bitmap, GetInterior(selected.CellBounds), expectedFill));
    }

    [WinFormsFact]
    public void DataGridView_Paint_RowPrePaintClipBounds_LimitsCellsAndRowPostPaint()
    {
        // Scenario: narrowing ClipBounds in RowPrePaint to one data cell limits CellPainting to that cell,
        // reports the narrowed clip to the cell and to RowPostPaint, and leaves the rest of the row unpainted.
        using PaintingDataGridView grid = CreateGrid();
        Dictionary<(int Row, int Column), Rectangle> bounds = CaptureCellBounds(grid);
        Rectangle narrowed = bounds[(0, 1)];
        List<CellPaintingRecord> cells = [];
        Rectangle? postClip = null;
        grid.RowPrePaint += (sender, e) =>
        {
            if (e.RowIndex == 0)
            {
                e.ClipBounds = narrowed;
            }
        };
        grid.CellPainting += (sender, e) => cells.Add(CellPaintingRecord.From(e));
        grid.RowPostPaint += (sender, e) =>
        {
            if (e.RowIndex == 0)
            {
                postClip = e.ClipBounds;
            }
        };

        using Bitmap bitmap = CreateCanvas(grid);
        using Graphics graphics = Graphics.FromImage(bitmap);
        grid.PaintOffscreen(graphics);

        CellPaintingRecord[] row0 = [.. cells.Where(c => c.RowIndex == 0)];
        CellPaintingRecord painted = Assert.Single(row0);
        Assert.Equal(1, painted.ColumnIndex);
        Assert.Equal(narrowed, painted.ClipBounds);
        Assert.Equal(narrowed, painted.CellBounds);
        Assert.Equal(narrowed, postClip);
        Assert.Equal(3, cells.Count(c => c.RowIndex == 1));

        Assert.Equal(s_cellBackColor.ToArgb(), GetFillPixel(bitmap, narrowed));
        Assert.Equal(s_unpainted.ToArgb(), GetFillPixel(bitmap, bounds[(0, 0)]));
    }

    public enum CustomCellPaint
    {
        Default,
        HandledWithoutPainting,
        HandledPaintWithoutSelection,
        HandledPaintBackgroundWithSelection,
        HandledPaintBackgroundWithoutSelection,
        HandledPaintBorderOnly
    }

    [WinFormsTheory]
    [InlineData(CustomCellPaint.Default, true, true, true)]
    [InlineData(CustomCellPaint.HandledWithoutPainting, false, false, false)]
    [InlineData(CustomCellPaint.HandledPaintWithoutSelection, true, true, true)]
    [InlineData(CustomCellPaint.HandledPaintBackgroundWithSelection, true, true, false)]
    [InlineData(CustomCellPaint.HandledPaintBackgroundWithoutSelection, true, true, false)]
    [InlineData(CustomCellPaint.HandledPaintBorderOnly, false, true, false)]
    public void DataGridView_Paint_CellPaintingHandled_ControlsDefaultCellPainting(CustomCellPaint mode, bool expectBackground, bool expectBorder, bool expectText)
    {
        // Scenario: a CellPainting handler for a selected cell can keep default painting, suppress it entirely by
        // setting Handled, or set Handled and paint only selected parts; the selection color and grid line appear
        // only for the parts that were actually painted, and neighboring cells are unaffected.
        using PaintingDataGridView grid = CreateGrid();
        Dictionary<(int Row, int Column), Rectangle> bounds = CaptureCellBounds(grid);
        grid.Rows[0].Cells[1].Selected = true;
        CellPaintingRecord? target = null;
        grid.CellPainting += (sender, e) =>
        {
            if (e.RowIndex != 0 || e.ColumnIndex != 1)
            {
                return;
            }

            target = CellPaintingRecord.From(e);
            switch (mode)
            {
                case CustomCellPaint.HandledWithoutPainting:
                    e.Handled = true;
                    break;
                case CustomCellPaint.HandledPaintWithoutSelection:
                    e.Paint(e.ClipBounds, e.PaintParts & ~DataGridViewPaintParts.SelectionBackground);
                    e.Handled = true;
                    break;
                case CustomCellPaint.HandledPaintBackgroundWithSelection:
                    e.PaintBackground(e.ClipBounds, cellsPaintSelectionBackground: true);
                    e.Handled = true;
                    break;
                case CustomCellPaint.HandledPaintBackgroundWithoutSelection:
                    e.PaintBackground(e.ClipBounds, cellsPaintSelectionBackground: false);
                    e.Handled = true;
                    break;
                case CustomCellPaint.HandledPaintBorderOnly:
                    e.Paint(e.ClipBounds, DataGridViewPaintParts.Border);
                    e.Handled = true;
                    break;
            }
        };

        using Bitmap bitmap = CreateCanvas(grid);
        using Graphics graphics = Graphics.FromImage(bitmap);
        grid.PaintOffscreen(graphics);

        Assert.NotNull(target);
        CellPaintingRecord cell = target.Value;
        Assert.True((cell.State & DataGridViewElementStates.Selected) != 0);
        Assert.Equal(DataGridViewPaintParts.All, cell.PaintParts);

        int expectedFill = !expectBackground
            ? s_unpainted.ToArgb()
            : mode is CustomCellPaint.HandledPaintWithoutSelection or CustomCellPaint.HandledPaintBackgroundWithoutSelection
                ? s_cellBackColor.ToArgb()
                : s_selectionBackColor.ToArgb();
        Assert.Equal(expectedFill, GetFillPixel(bitmap, cell.CellBounds));

        // The single cell border draws the grid line along the right edge of the cell.
        Assert.Equal(expectBorder ? s_gridColor.ToArgb() : s_unpainted.ToArgb(), GetRightBorderPixel(bitmap, cell.CellBounds));

        // Text is the only thing that can put a pixel other than the fill color inside the cell, so its presence shows
        // whether foreground content was painted without depending on font rendering details.
        Assert.Equal(expectText, HasPixelOtherThan(bitmap, GetInterior(cell.CellBounds), expectedFill));

        // The unselected neighbor still receives default painting.
        Assert.Equal(s_cellBackColor.ToArgb(), GetFillPixel(bitmap, bounds[(0, 0)]));
    }

    [WinFormsFact]
    public void DataGridView_Paint_HandlerClipChanges_DoNotLeakToCallerGraphics()
    {
        // Scenario: handlers that change the clip of the borrowed Graphics and never restore it do not leave that
        // clip on the caller's Graphics once the grid has finished painting.
        using PaintingDataGridView grid = CreateGrid();
        int cellClipChanges = 0;
        int rowClipChanges = 0;
        grid.CellPainting += (sender, e) =>
        {
            e.Graphics!.SetClip(new Rectangle(e.CellBounds.Location, new Size(1, 1)));
            cellClipChanges++;
        };
        grid.RowPostPaint += (sender, e) =>
        {
            e.Graphics.SetClip(new Rectangle(0, 0, 1, 1));
            rowClipChanges++;
        };

        using Bitmap bitmap = CreateCanvas(grid);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Rectangle callerClip = new(2, 2, grid.Width - 4, grid.Height - 4);
        Rectangle hole = new(grid.Width / 2, grid.Height / 2, 10, 10);
        graphics.SetClip(callerClip);
        graphics.ExcludeClip(hole);
        grid.PaintOffscreen(graphics);

        Assert.Equal(9, cellClipChanges);
        Assert.Equal(2, rowClipChanges);

        // The full region, including the excluded hole, must be restored rather than just its bounding rectangle.
        Assert.Equal((RectangleF)callerClip, graphics.ClipBounds);
        Assert.False(graphics.IsVisible(hole.X + 5, hole.Y + 5));
        Assert.True(graphics.IsVisible(callerClip.X + 1, callerClip.Y + 1));
        Assert.False(graphics.IsVisible(0, 0));
    }

    [WinFormsFact]
    public void DataGridView_Paint_ReusedEventArgs_DoNotRetainPreviousGraphicsOrChoices()
    {
        // Scenario: the grid reuses its paint event args, so a second paint with a new Graphics (after the first one
        // was disposed) must report only the new Graphics and reset Handled and PaintParts chosen during the first paint.
        using PaintingDataGridView grid = CreateGrid();
        Dictionary<(int Row, int Column), Rectangle> bounds = CaptureCellBounds(grid);
        bool firstPaint = true;
        List<Graphics> secondPaintGraphics = [];
        List<DataGridViewPaintParts> secondPaintParts = [];
        grid.RowPrePaint += (sender, e) =>
        {
            if (firstPaint)
            {
                e.PaintParts = DataGridViewPaintParts.None;
                e.Handled = e.RowIndex == 1;
                return;
            }

            Assert.False(e.Handled);
            secondPaintParts.Add(e.PaintParts);
            secondPaintGraphics.Add(e.Graphics);
        };
        grid.CellPainting += (sender, e) =>
        {
            if (firstPaint)
            {
                e.Handled = true;
                return;
            }

            Assert.False(e.Handled);
            secondPaintGraphics.Add(e.Graphics!);
        };
        grid.RowPostPaint += (sender, e) =>
        {
            if (!firstPaint)
            {
                secondPaintGraphics.Add(e.Graphics);
            }
        };

        using Bitmap bitmap = CreateCanvas(grid);
        using (Graphics first = Graphics.FromImage(bitmap))
        {
            grid.PaintOffscreen(first);
        }

        firstPaint = false;
        using Graphics second = Graphics.FromImage(bitmap);
        grid.PaintOffscreen(second);

        DataGridViewPaintParts[] expectedParts = [DataGridViewPaintParts.All, DataGridViewPaintParts.All];
        Assert.Equal(expectedParts, secondPaintParts);
        Assert.Equal(13, secondPaintGraphics.Count);
        Assert.All(secondPaintGraphics, seen => Assert.Same(second, seen));
        Assert.Equal(s_cellBackColor.ToArgb(), GetFillPixel(bitmap, bounds[(1, 1)]));
    }

    public enum FocusIndicator
    {
        None,
        CurrentCell,
        GridPerimeter
    }

    [WinFormsTheory]
    [InlineData(true, true, true, true, FocusIndicator.CurrentCell)]
    [InlineData(true, true, true, false, FocusIndicator.None)]
    [InlineData(true, false, true, true, FocusIndicator.None)]
    [InlineData(true, true, false, true, FocusIndicator.None)]
    [InlineData(false, true, true, true, FocusIndicator.GridPerimeter)]
    [InlineData(false, false, true, true, FocusIndicator.None)]
    [InlineData(false, true, false, true, FocusIndicator.None)]
    public void DataGridView_Paint_FocusIndicator_DrawnOnlyWhenFocusedWithCuesAndFocusPart(
        bool hasCurrentCell,
        bool focused,
        bool showFocusCues,
        bool keepFocusPart,
        FocusIndicator expected)
    {
        // Scenario: compared with a baseline that cannot paint any focus indicator, a focused grid that shows focus
        // cues adds only a focus rectangle outline: inside the current cell when the row keeps the Focus paint part,
        // or along the grid perimeter when there is no current cell. Removing the Focus part in RowPrePaint, losing
        // focus or hiding focus cues leaves the painted output unchanged.
        using PaintingDataGridView grid = CreateGrid();

        // The grid perimeter crosses the grid background, so keep that background distinct from every color the
        // focus pen can use: black, the inverse of the control color, or the high contrast caption text color.
        Color control = SystemColors.Control;
        int[] penColors =
        [
            Color.Black.ToArgb(),
            Color.FromArgb(255, 255 - control.R, 255 - control.G, 255 - control.B).ToArgb(),
            SystemColors.ActiveCaptionText.ToArgb()
        ];
        grid.BackgroundColor = new[] { s_unpainted, Color.Cyan, Color.Orange }.First(c => !penColors.Contains(c.ToArgb()));
        grid.CurrentCell = hasCurrentCell ? grid.Rows[0].Cells[0] : null;
        grid.ClearSelection();
        bool baseline = true;
        List<CellPaintingRecord> cells = [];
        grid.RowPrePaint += (sender, e) =>
        {
            if (baseline || !keepFocusPart)
            {
                e.PaintParts &= ~DataGridViewPaintParts.Focus;
            }
        };
        grid.CellPainting += (sender, e) =>
        {
            if (!baseline)
            {
                cells.Add(CellPaintingRecord.From(e));
            }
        };

        // The baseline is unfocused, hides focus cues and omits the Focus part, so no focus indicator can appear.
        grid.FocusedOverride = false;
        grid.ShowFocusCuesOverride = false;
        using Bitmap noFocus = Render(grid);
        baseline = false;
        grid.FocusedOverride = focused;
        grid.ShowFocusCuesOverride = showFocusCues;
        using Bitmap actual = Render(grid);

        CellPaintingRecord current = Find(cells, 0, 0);
        Assert.Equal(keepFocusPart, (current.PaintParts & DataGridViewPaintParts.Focus) != 0);
        Assert.Equal(DataGridViewElementStates.None, current.State & DataGridViewElementStates.Selected);

        List<Point> differences = GetDifferences(noFocus, actual);
        switch (expected)
        {
            case FocusIndicator.None:
                Assert.Empty(differences);
                break;
            case FocusIndicator.CurrentCell:
                Rectangle cellFocus = AssertRectangleOutline(differences);
                Assert.True(
                    GetInterior(current.CellBounds).Contains(cellFocus),
                    $"Focus rectangle {cellFocus} is outside the current cell {current.CellBounds}.");
                break;
            case FocusIndicator.GridPerimeter:
                // Without a border or scroll bars the headers and data area fill the client area, and the grid focus
                // rectangle is inset one pixel from it.
                Rectangle expectedGridFocus = Rectangle.Inflate(new Rectangle(Point.Empty, grid.ClientSize), -1, -1);
                Assert.Equal(expectedGridFocus, AssertRectangleOutline(differences));
                break;
        }
    }

    [WinFormsTheory]
    [InlineData(true, true, true)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, true, false)]
    public void DataGridView_Paint_RowDrawFocus_DrawsRequestedRectangleOnBorrowedGraphics(
        bool fromRowPostPaint,
        bool rowSelected,
        bool cellsPaintSelectionBackground)
    {
        // Scenario: a handler that replaces the cell focus rectangle with its own row focus rectangle removes the Focus
        // paint part and calls DrawFocus from RowPostPaint, or from RowPrePaint after taking over the row with Handled.
        // Removing the Focus part keeps the focused current cell from drawing its own rectangle; DrawFocus then adds
        // exactly the requested dotted outline to the caller's Graphics, with colors derived from the selection back
        // color only for a selected row when cellsPaintSelectionBackground is true.
        using PaintingDataGridView grid = CreateGrid();
        Dictionary<(int Row, int Column), Rectangle> bounds = CaptureCellBounds(grid);

        // A distinct dark selection color makes the focus pen's inverted color identify which back color was used.
        grid.DefaultCellStyle.SelectionBackColor = Color.Navy;
        grid.CurrentCell = grid.Rows[0].Cells[0];
        grid.ClearSelection();
        grid.Rows[0].Selected = rowSelected;

        Rectangle focusBounds = Rectangle.FromLTRB(
            bounds[(0, 0)].Left,
            bounds[(0, 0)].Top,
            bounds[(0, 1)].Right - 1,
            bounds[(0, 0)].Bottom - 1);
        bool drawFocus = false;
        int drawFocusCalls = 0;
        grid.RowPrePaint += (sender, e) =>
        {
            e.PaintParts &= ~DataGridViewPaintParts.Focus;
            if (!fromRowPostPaint && e.RowIndex == 0)
            {
                Assert.Equal(rowSelected, (e.State & DataGridViewElementStates.Selected) != 0);
                e.Handled = true;
                if (drawFocus)
                {
                    e.DrawFocus(focusBounds, cellsPaintSelectionBackground);
                    drawFocusCalls++;
                }
            }
        };
        grid.RowPostPaint += (sender, e) =>
        {
            if (fromRowPostPaint && e.RowIndex == 0)
            {
                Assert.Equal(rowSelected, (e.State & DataGridViewElementStates.Selected) != 0);
                if (drawFocus)
                {
                    e.DrawFocus(focusBounds, cellsPaintSelectionBackground);
                    drawFocusCalls++;
                }
            }
        };

        grid.FocusedOverride = false;
        grid.ShowFocusCuesOverride = false;
        using Bitmap unfocused = Render(grid);
        grid.FocusedOverride = true;
        grid.ShowFocusCuesOverride = true;
        using Bitmap withoutFocus = Render(grid);
        Assert.Empty(GetDifferences(unfocused, withoutFocus));

        drawFocus = true;
        using Bitmap withFocus = Render(grid);

        Assert.Equal(1, drawFocusCalls);
        Assert.Equal(focusBounds, AssertRectangleOutline(GetDifferences(withoutFocus, withFocus)));

        // A dark back color makes the focus pen alternate black with the inverse of that back color, pixel by pixel.
        Color backColor = rowSelected && cellsPaintSelectionBackground ? Color.Navy : s_cellBackColor;
        Color inverted = Color.FromArgb(255, 255 - backColor.R, 255 - backColor.G, 255 - backColor.B);
        AssertAlternatingOutline(withFocus, focusBounds, Color.Black, inverted);
    }

    private static PaintingDataGridView CreateGrid()
    {
        PaintingDataGridView grid = new()
        {
            Visible = false,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            BackgroundColor = s_unpainted,
            GridColor = s_gridColor,
            ColumnCount = 2
        };

        grid.DefaultCellStyle.BackColor = s_cellBackColor;
        grid.DefaultCellStyle.SelectionBackColor = s_selectionBackColor;
        grid.DefaultCellStyle.ForeColor = Color.Black;
        grid.DefaultCellStyle.SelectionForeColor = Color.Black;
        grid.DefaultCellStyle.Padding = s_textFreePadding;
        grid.Columns[0].HeaderText = "Name";
        grid.Columns[1].HeaderText = "Value";
        grid.Rows.Add("WW", "WW");
        grid.Rows.Add("x", "b");
        grid.Rows[0].HeaderCell.Value = "R0";

        // Size the grid from its own (possibly scaled) metrics so every cell fits without scroll bars.
        grid.Size = new Size(
            grid.RowHeadersWidth + grid.Columns.GetColumnsWidth(DataGridViewElementStates.Visible) + 20,
            grid.ColumnHeadersHeight + grid.Rows.GetRowsHeight(DataGridViewElementStates.Visible) + 20);

        // The grid only computes its layout once it has a handle; it stays hidden so no window is shown.
        grid.CreateHiddenHandle();
        grid.ClearSelection();
        return grid;
    }

    private static Dictionary<(int Row, int Column), Rectangle> CaptureCellBounds(PaintingDataGridView grid)
    {
        // Records the bounds the grid reports to CellPainting during an unmodified offscreen paint, before the
        // test attaches its own handlers.
        Dictionary<(int Row, int Column), Rectangle> bounds = [];
        DataGridViewCellPaintingEventHandler handler = (sender, e) => bounds[(e.RowIndex, e.ColumnIndex)] = e.CellBounds;
        grid.CellPainting += handler;
        try
        {
            using Bitmap scratch = new(grid.Width, grid.Height);
            using Graphics graphics = Graphics.FromImage(scratch);
            grid.PaintOffscreen(graphics);
        }
        finally
        {
            grid.CellPainting -= handler;
        }

        Assert.Equal(9, bounds.Count);
        return bounds;
    }

    private static Bitmap CreateCanvas(Control control)
    {
        // Start from the same sentinel color as the grid background so skipped cell painting is detectable whether
        // or not the grid fills the area behind its rows.
        Bitmap bitmap = new(control.Width, control.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Clear(s_unpainted);
        return bitmap;
    }

    private static CellPaintingRecord Find(List<CellPaintingRecord> cells, int rowIndex, int columnIndex) =>
        Assert.Single(cells, c => c.RowIndex == rowIndex && c.ColumnIndex == columnIndex);

    // Samples the bottom-right padding of a data cell, which the background fills but text never reaches.
    private static int GetFillPixel(Bitmap bitmap, Rectangle bounds) =>
        bitmap.GetPixel(bounds.Right - 1 - (s_textFreePadding.Right / 2), bounds.Bottom - 1 - (s_textFreePadding.Bottom / 2)).ToArgb();

    private static int GetRightBorderPixel(Bitmap bitmap, Rectangle bounds) =>
        bitmap.GetPixel(bounds.Right - 1, bounds.Top + (bounds.Height / 2)).ToArgb();

    // The cell area inside its single right and bottom grid lines.
    private static Rectangle GetInterior(Rectangle bounds) => new(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);

    private static bool HasPixelOtherThan(Bitmap bitmap, Rectangle bounds, int argb)
    {
        for (int y = bounds.Top; y < bounds.Bottom; y++)
        {
            for (int x = bounds.Left; x < bounds.Right; x++)
            {
                if (bitmap.GetPixel(x, y).ToArgb() != argb)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static Bitmap Render(PaintingDataGridView grid)
    {
        Bitmap bitmap = CreateCanvas(grid);
        using Graphics graphics = Graphics.FromImage(bitmap);
        grid.PaintOffscreen(graphics);
        return bitmap;
    }

    private static List<Point> GetDifferences(Bitmap expected, Bitmap actual)
    {
        Assert.Equal(expected.Size, actual.Size);
        List<Point> differences = [];
        for (int y = 0; y < expected.Height; y++)
        {
            for (int x = 0; x < expected.Width; x++)
            {
                if (expected.GetPixel(x, y).ToArgb() != actual.GetPixel(x, y).ToArgb())
                {
                    differences.Add(new Point(x, y));
                }
            }
        }

        return differences;
    }

    // Verifies that the changed pixels lie only on the four edges of their bounding rectangle, each edge having
    // changed pixels, which is what drawing a focus rectangle adds. Returns that rectangle.
    private static Rectangle AssertRectangleOutline(List<Point> differences)
    {
        Assert.NotEmpty(differences);
        int left = differences.Min(p => p.X);
        int right = differences.Max(p => p.X);
        int top = differences.Min(p => p.Y);
        int bottom = differences.Max(p => p.Y);
        Assert.True(right - left > 2 && bottom - top > 2, $"Changed area ({left}, {top})-({right}, {bottom}) is too small for a rectangle.");

        Assert.All(differences, p => Assert.True(
            p.X == left || p.X == right || p.Y == top || p.Y == bottom,
            $"Pixel {p} is inside the outline ({left}, {top})-({right}, {bottom})."));
        Assert.Contains(differences, p => p.X == left && p.Y > top && p.Y < bottom);
        Assert.Contains(differences, p => p.X == right && p.Y > top && p.Y < bottom);
        Assert.Contains(differences, p => p.Y == top && p.X > left && p.X < right);
        Assert.Contains(differences, p => p.Y == bottom && p.X > left && p.X < right);

        return Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
    }

    // Verifies every pixel on the four edges of the outline is one of the two pen colors and that the colors alternate
    // from one pixel to the next, which is the dotted pattern a focus rectangle is drawn with.
    private static void AssertAlternatingOutline(Bitmap bitmap, Rectangle outline, Color first, Color second)
    {
        int right = outline.Right - 1;
        int bottom = outline.Bottom - 1;
        AssertAlternates([.. Enumerable.Range(outline.Left, outline.Width).Select(x => new Point(x, outline.Top))]);
        AssertAlternates([.. Enumerable.Range(outline.Left, outline.Width).Select(x => new Point(x, bottom))]);
        AssertAlternates([.. Enumerable.Range(outline.Top, outline.Height).Select(y => new Point(outline.Left, y))]);
        AssertAlternates([.. Enumerable.Range(outline.Top, outline.Height).Select(y => new Point(right, y))]);

        void AssertAlternates(Point[] edge)
        {
            int previous = 0;
            for (int i = 0; i < edge.Length; i++)
            {
                int color = bitmap.GetPixel(edge[i].X, edge[i].Y).ToArgb();
                Assert.True(
                    color == first.ToArgb() || color == second.ToArgb(),
                    $"Unexpected focus pen color {Color.FromArgb(color)} at {edge[i]}.");
                Assert.True(i == 0 || color != previous, $"Focus pen color does not alternate at {edge[i]}.");
                previous = color;
            }
        }
    }

    private readonly record struct CellPaintingRecord(
        int RowIndex,
        int ColumnIndex,
        Rectangle ClipBounds,
        Rectangle CellBounds,
        DataGridViewElementStates State,
        object? FormattedValue,
        DataGridViewPaintParts PaintParts)
    {
        public static CellPaintingRecord From(DataGridViewCellPaintingEventArgs e) =>
            new(e.RowIndex, e.ColumnIndex, e.ClipBounds, e.CellBounds, e.State, e.FormattedValue, e.PaintParts);
    }

    private sealed class PaintingDataGridView : DataGridView
    {
        // Keyboard focus belongs to the active window, which a hidden test grid never is. These let a test choose
        // whether the grid paints as focused and with focus cues without showing a window or moving focus.
        public bool? FocusedOverride { get; set; }

        public bool? ShowFocusCuesOverride { get; set; }

        public override bool Focused => FocusedOverride ?? base.Focused;

        protected internal override bool ShowFocusCues => ShowFocusCuesOverride ?? base.ShowFocusCues;

        public void CreateHiddenHandle()
        {
            Assert.False(Visible);
            CreateHandle();
            Assert.True(IsHandleCreated);
        }

        public void PaintOffscreen(Graphics graphics)
        {
            using PaintEventArgs e = new(graphics, new Rectangle(Point.Empty, Size));
            OnPaint(e);
        }
    }
}
