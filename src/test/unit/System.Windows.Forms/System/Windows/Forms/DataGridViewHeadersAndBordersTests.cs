// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing;

namespace System.Windows.Forms.Tests;

public class DataGridViewHeadersAndBordersTests
{
    private const DataGridViewAdvancedCellBorderStyle NotSet = DataGridViewAdvancedCellBorderStyle.NotSet;
    private const DataGridViewAdvancedCellBorderStyle None = DataGridViewAdvancedCellBorderStyle.None;
    private const DataGridViewAdvancedCellBorderStyle Single = DataGridViewAdvancedCellBorderStyle.Single;
    private const DataGridViewAdvancedCellBorderStyle Inset = DataGridViewAdvancedCellBorderStyle.Inset;
    private const DataGridViewAdvancedCellBorderStyle InsetDouble = DataGridViewAdvancedCellBorderStyle.InsetDouble;
    private const DataGridViewAdvancedCellBorderStyle Outset = DataGridViewAdvancedCellBorderStyle.Outset;
    private const DataGridViewAdvancedCellBorderStyle OutsetDouble = DataGridViewAdvancedCellBorderStyle.OutsetDouble;
    private const DataGridViewAdvancedCellBorderStyle OutsetPartial = DataGridViewAdvancedCellBorderStyle.OutsetPartial;

    private static void AssertSides(
        DataGridViewAdvancedBorderStyle style,
        DataGridViewAdvancedCellBorderStyle left,
        DataGridViewAdvancedCellBorderStyle right,
        DataGridViewAdvancedCellBorderStyle top,
        DataGridViewAdvancedCellBorderStyle bottom)
    {
        Assert.Equal(left, style.Left);
        Assert.Equal(right, style.Right);
        Assert.Equal(top, style.Top);
        Assert.Equal(bottom, style.Bottom);
    }

    public static TheoryData<DataGridViewCellBorderStyle, bool, DataGridViewAdvancedCellBorderStyle, DataGridViewAdvancedCellBorderStyle, DataGridViewAdvancedCellBorderStyle, DataGridViewAdvancedCellBorderStyle, DataGridViewAdvancedCellBorderStyle> CellBorderStyle_Set_TestData()
    {
        TheoryData<DataGridViewCellBorderStyle, bool, DataGridViewAdvancedCellBorderStyle, DataGridViewAdvancedCellBorderStyle, DataGridViewAdvancedCellBorderStyle, DataGridViewAdvancedCellBorderStyle, DataGridViewAdvancedCellBorderStyle> data = [];
        foreach (bool rightToLeft in new[] { false, true })
        {
            data.Add(DataGridViewCellBorderStyle.Single, rightToLeft, Single, Single, Single, Single, Single);
            data.Add(DataGridViewCellBorderStyle.Raised, rightToLeft, Outset, Outset, Outset, Outset, Outset);
            data.Add(DataGridViewCellBorderStyle.Sunken, rightToLeft, Inset, Inset, Inset, Inset, Inset);
            data.Add(DataGridViewCellBorderStyle.None, rightToLeft, None, None, None, None, None);
            data.Add(DataGridViewCellBorderStyle.RaisedVertical, rightToLeft, NotSet, Outset, Outset, None, None);
            data.Add(DataGridViewCellBorderStyle.SunkenVertical, rightToLeft, NotSet, Inset, Inset, None, None);
            data.Add(DataGridViewCellBorderStyle.SingleHorizontal, rightToLeft, NotSet, None, None, None, Single);
            data.Add(DataGridViewCellBorderStyle.RaisedHorizontal, rightToLeft, NotSet, None, None, Outset, Outset);
            data.Add(DataGridViewCellBorderStyle.SunkenHorizontal, rightToLeft, NotSet, None, None, Inset, Inset);
        }

        // A single vertical separator is drawn on the trailing edge of each cell.
        data.Add(DataGridViewCellBorderStyle.SingleVertical, false, NotSet, None, Single, None, None);
        data.Add(DataGridViewCellBorderStyle.SingleVertical, true, NotSet, Single, None, None, None);
        return data;
    }

    // Scenario: Each supported CellBorderStyle maps to the documented combination of advanced cell
    // border sides (mirrored for right-to-left where applicable) and reads back as the same value.
    [WinFormsTheory]
    [MemberData(nameof(CellBorderStyle_Set_TestData))]
    public void DataGridView_CellBorderStyle_Set_MapsToAdvancedSides(
        DataGridViewCellBorderStyle value,
        bool rightToLeft,
        DataGridViewAdvancedCellBorderStyle expectedAll,
        DataGridViewAdvancedCellBorderStyle expectedLeft,
        DataGridViewAdvancedCellBorderStyle expectedRight,
        DataGridViewAdvancedCellBorderStyle expectedTop,
        DataGridViewAdvancedCellBorderStyle expectedBottom)
    {
        using DataGridView dataGridView = new()
        {
            RightToLeft = rightToLeft ? RightToLeft.Yes : RightToLeft.No
        };

        // Start from a different style so the setter always applies the mapping.
        dataGridView.CellBorderStyle = value == DataGridViewCellBorderStyle.Raised
            ? DataGridViewCellBorderStyle.Sunken
            : DataGridViewCellBorderStyle.Raised;

        dataGridView.CellBorderStyle = value;

        Assert.Equal(value, dataGridView.CellBorderStyle);
        Assert.Equal(expectedAll, dataGridView.AdvancedCellBorderStyle.All);
        AssertSides(dataGridView.AdvancedCellBorderStyle, expectedLeft, expectedRight, expectedTop, expectedBottom);
    }

    // Scenario: Custom cannot be assigned while the cell border is one of the predefined styles, and
    // values outside the enumeration are rejected; the existing style is preserved in both cases.
    [WinFormsTheory]
    [InlineData(DataGridViewCellBorderStyle.Custom, typeof(ArgumentException))]
    [InlineData((DataGridViewCellBorderStyle)(-1), typeof(InvalidEnumArgumentException))]
    [InlineData((DataGridViewCellBorderStyle)11, typeof(InvalidEnumArgumentException))]
    public void DataGridView_CellBorderStyle_SetInvalid_Throws(DataGridViewCellBorderStyle value, Type exceptionType)
    {
        using DataGridView dataGridView = new();
        int callCount = 0;
        dataGridView.CellBorderStyleChanged += (sender, e) => callCount++;

        Assert.Throws(exceptionType, () => dataGridView.CellBorderStyle = value);

        Assert.Equal(DataGridViewCellBorderStyle.Single, dataGridView.CellBorderStyle);
        Assert.Equal(Single, dataGridView.AdvancedCellBorderStyle.All);
        Assert.Equal(0, callCount);
    }

    // Scenario: Assigning Custom when the advanced cell border sides already form a custom combination
    // is accepted as a no-op and leaves the custom sides untouched.
    [WinFormsFact]
    public void DataGridView_CellBorderStyle_SetCustomWhenAlreadyCustom_DoesNothing()
    {
        using DataGridView dataGridView = new();
        dataGridView.AdvancedCellBorderStyle.Left = Inset;
        Assert.Equal(DataGridViewCellBorderStyle.Custom, dataGridView.CellBorderStyle);

        int callCount = 0;
        dataGridView.CellBorderStyleChanged += (sender, e) => callCount++;

        dataGridView.CellBorderStyle = DataGridViewCellBorderStyle.Custom;

        Assert.Equal(DataGridViewCellBorderStyle.Custom, dataGridView.CellBorderStyle);
        AssertSides(dataGridView.AdvancedCellBorderStyle, Inset, Single, Single, Single);
        Assert.Equal(0, callCount);
    }

    // Scenario: The grid's advanced cell border rejects the uniform double and partial styles that are
    // reserved for headers.
    [WinFormsTheory]
    [InlineData(DataGridViewAdvancedCellBorderStyle.InsetDouble)]
    [InlineData(DataGridViewAdvancedCellBorderStyle.OutsetDouble)]
    [InlineData(DataGridViewAdvancedCellBorderStyle.OutsetPartial)]
    public void DataGridView_AdvancedCellBorderStyle_SetBannedAll_ThrowsArgumentException(DataGridViewAdvancedCellBorderStyle value)
    {
        using DataGridView dataGridView = new();

        Assert.Throws<ArgumentException>(() => dataGridView.AdvancedCellBorderStyle.All = value);

        Assert.Equal(Single, dataGridView.AdvancedCellBorderStyle.All);
        Assert.Equal(DataGridViewCellBorderStyle.Single, dataGridView.CellBorderStyle);
    }

    // Scenario: Double styles are only allowed on the leading vertical edge of a grid-owned style: the
    // right side in left-to-right layout and the left side in right-to-left layout reject them.
    [WinFormsTheory]
    [InlineData(false, DataGridViewAdvancedCellBorderStyle.InsetDouble)]
    [InlineData(false, DataGridViewAdvancedCellBorderStyle.OutsetDouble)]
    [InlineData(true, DataGridViewAdvancedCellBorderStyle.InsetDouble)]
    [InlineData(true, DataGridViewAdvancedCellBorderStyle.OutsetDouble)]
    public void DataGridView_AdvancedCellBorderStyle_DoubleSide_ValidatedAgainstDirection(bool rightToLeft, DataGridViewAdvancedCellBorderStyle value)
    {
        using DataGridView dataGridView = new()
        {
            RightToLeft = rightToLeft ? RightToLeft.Yes : RightToLeft.No
        };
        DataGridViewAdvancedBorderStyle style = dataGridView.AdvancedCellBorderStyle;

        if (rightToLeft)
        {
            Assert.Throws<ArgumentException>(() => style.Left = value);
            Assert.Equal(Single, style.All);

            style.Right = value;
            AssertSides(style, Single, value, Single, Single);
        }
        else
        {
            Assert.Throws<ArgumentException>(() => style.Right = value);
            Assert.Equal(Single, style.All);

            style.Left = value;
            AssertSides(style, value, Single, Single, Single);
        }

        Assert.Equal(NotSet, style.All);
        Assert.Equal(DataGridViewCellBorderStyle.Custom, dataGridView.CellBorderStyle);
    }

    // Scenario: Editing individual advanced cell border sides raises CellBorderStyleChanged and the
    // CellBorderStyle getter recognizes predefined side combinations before falling back to Custom.
    [WinFormsFact]
    public void DataGridView_AdvancedCellBorderStyle_SetSide_RaisesChangedAndDerivesCellBorderStyle()
    {
        using DataGridView dataGridView = new()
        {
            CellBorderStyle = DataGridViewCellBorderStyle.None
        };
        int callCount = 0;
        dataGridView.CellBorderStyleChanged += (sender, e) =>
        {
            Assert.Same(dataGridView, sender);
            callCount++;
        };

        dataGridView.AdvancedCellBorderStyle.Bottom = Single;
        Assert.Equal(1, callCount);
        Assert.Equal(DataGridViewCellBorderStyle.SingleHorizontal, dataGridView.CellBorderStyle);

        dataGridView.AdvancedCellBorderStyle.Bottom = Single;
        Assert.Equal(1, callCount);

        dataGridView.AdvancedCellBorderStyle.Top = Outset;
        Assert.Equal(2, callCount);
        Assert.Equal(DataGridViewCellBorderStyle.Custom, dataGridView.CellBorderStyle);

        dataGridView.AdvancedCellBorderStyle.Bottom = Outset;
        Assert.Equal(3, callCount);
        Assert.Equal(DataGridViewCellBorderStyle.RaisedHorizontal, dataGridView.CellBorderStyle);
    }

    // Scenario: Each predefined header border style maps to its advanced header border value for column
    // and row headers independently: each setter starts from a different value, reads back unchanged and
    // leaves the other header's border alone.
    [WinFormsTheory]
    [InlineData(DataGridViewHeaderBorderStyle.Single, DataGridViewAdvancedCellBorderStyle.Single)]
    [InlineData(DataGridViewHeaderBorderStyle.Raised, DataGridViewAdvancedCellBorderStyle.OutsetPartial)]
    [InlineData(DataGridViewHeaderBorderStyle.Sunken, DataGridViewAdvancedCellBorderStyle.InsetDouble)]
    [InlineData(DataGridViewHeaderBorderStyle.None, DataGridViewAdvancedCellBorderStyle.None)]
    public void DataGridView_HeadersBorderStyle_Set_MapsToAdvancedAll(DataGridViewHeaderBorderStyle value, DataGridViewAdvancedCellBorderStyle expectedAll)
    {
        DataGridViewHeaderBorderStyle initial = value == DataGridViewHeaderBorderStyle.None
            ? DataGridViewHeaderBorderStyle.Single
            : DataGridViewHeaderBorderStyle.None;
        DataGridViewAdvancedCellBorderStyle initialAll = initial == DataGridViewHeaderBorderStyle.None ? None : Single;
        using DataGridView dataGridView = new()
        {
            ColumnHeadersBorderStyle = initial,
            RowHeadersBorderStyle = initial
        };

        dataGridView.ColumnHeadersBorderStyle = value;

        Assert.Equal(value, dataGridView.ColumnHeadersBorderStyle);
        Assert.Equal(expectedAll, dataGridView.AdvancedColumnHeadersBorderStyle.All);
        Assert.Equal(initial, dataGridView.RowHeadersBorderStyle);
        Assert.Equal(initialAll, dataGridView.AdvancedRowHeadersBorderStyle.All);

        dataGridView.ColumnHeadersBorderStyle = initial;
        dataGridView.RowHeadersBorderStyle = value;

        Assert.Equal(value, dataGridView.RowHeadersBorderStyle);
        Assert.Equal(expectedAll, dataGridView.AdvancedRowHeadersBorderStyle.All);
        Assert.Equal(initial, dataGridView.ColumnHeadersBorderStyle);
        Assert.Equal(initialAll, dataGridView.AdvancedColumnHeadersBorderStyle.All);
    }

    // Scenario: Custom and out-of-range header border styles are rejected for column and row headers
    // without changing the default raised style.
    [WinFormsTheory]
    [InlineData(DataGridViewHeaderBorderStyle.Custom, typeof(ArgumentException))]
    [InlineData((DataGridViewHeaderBorderStyle)(-1), typeof(InvalidEnumArgumentException))]
    [InlineData((DataGridViewHeaderBorderStyle)5, typeof(InvalidEnumArgumentException))]
    public void DataGridView_HeadersBorderStyle_SetInvalid_Throws(DataGridViewHeaderBorderStyle value, Type exceptionType)
    {
        using DataGridView dataGridView = new();

        Assert.Throws(exceptionType, () => dataGridView.ColumnHeadersBorderStyle = value);
        Assert.Throws(exceptionType, () => dataGridView.RowHeadersBorderStyle = value);

        Assert.Equal(DataGridViewHeaderBorderStyle.Raised, dataGridView.ColumnHeadersBorderStyle);
        Assert.Equal(DataGridViewHeaderBorderStyle.Raised, dataGridView.RowHeadersBorderStyle);
    }

    // Scenario: Header advanced border styles accept uniform values and side edits that have no
    // predefined equivalent; the header border style then reports Custom, raises its own changed
    // event, and accepts Custom as a no-op.
    [WinFormsFact]
    public void DataGridView_AdvancedHeadersBorderStyle_NonPredefinedValues_ReportCustom()
    {
        using DataGridView dataGridView = new();
        int columnCallCount = 0;
        int rowCallCount = 0;
        int cellCallCount = 0;
        dataGridView.ColumnHeadersBorderStyleChanged += (sender, e) => columnCallCount++;
        dataGridView.RowHeadersBorderStyleChanged += (sender, e) => rowCallCount++;
        dataGridView.CellBorderStyleChanged += (sender, e) => cellCallCount++;

        dataGridView.AdvancedColumnHeadersBorderStyle.All = OutsetDouble;
        Assert.Equal(DataGridViewHeaderBorderStyle.Custom, dataGridView.ColumnHeadersBorderStyle);
        Assert.Equal(1, columnCallCount);

        dataGridView.AdvancedRowHeadersBorderStyle.Top = Single;
        Assert.Equal(DataGridViewHeaderBorderStyle.Custom, dataGridView.RowHeadersBorderStyle);
        Assert.Equal(NotSet, dataGridView.AdvancedRowHeadersBorderStyle.All);
        Assert.Equal(1, rowCallCount);

        dataGridView.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Custom;
        dataGridView.RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.Custom;
        Assert.Equal(OutsetDouble, dataGridView.AdvancedColumnHeadersBorderStyle.All);
        AssertSides(dataGridView.AdvancedRowHeadersBorderStyle, OutsetPartial, OutsetPartial, Single, OutsetPartial);

        Assert.Equal(1, columnCallCount);
        Assert.Equal(1, rowCallCount);
        Assert.Equal(0, cellCallCount);
    }

    public static TheoryData<DataGridViewAdvancedCellBorderStyle, bool, bool, bool, bool, DataGridViewAdvancedCellBorderStyle, DataGridViewAdvancedCellBorderStyle, DataGridViewAdvancedCellBorderStyle, DataGridViewAdvancedCellBorderStyle> AdjustColumnHeaderBorderStyle_TestData()
    {
        TheoryData<DataGridViewAdvancedCellBorderStyle, bool, bool, bool, bool, DataGridViewAdvancedCellBorderStyle, DataGridViewAdvancedCellBorderStyle, DataGridViewAdvancedCellBorderStyle, DataGridViewAdvancedCellBorderStyle> data = new()
        {
            // input, rightToLeft, rowHeadersVisible, isFirstDisplayedColumn, isLastVisibleColumn, left, right, top, bottom
            { OutsetPartial, false, true, true, false, Outset, OutsetPartial, OutsetDouble, Outset },
            { OutsetPartial, false, false, true, false, OutsetDouble, OutsetPartial, OutsetDouble, Outset },
            { OutsetPartial, false, true, false, false, OutsetPartial, OutsetPartial, OutsetDouble, Outset },
            { OutsetPartial, false, true, false, true, OutsetPartial, Outset, OutsetDouble, Outset },
            { OutsetPartial, true, false, true, true, Outset, OutsetDouble, OutsetDouble, Outset },
            { OutsetPartial, true, true, false, false, OutsetPartial, OutsetPartial, OutsetDouble, Outset },
            { OutsetDouble, false, true, true, true, Outset, Outset, OutsetDouble, Outset },
            { OutsetDouble, false, false, true, true, OutsetDouble, Outset, OutsetDouble, Outset },
            { OutsetDouble, false, true, false, false, Outset, Outset, OutsetDouble, Outset },
            { OutsetDouble, true, false, true, false, Outset, OutsetDouble, OutsetDouble, Outset },
            { InsetDouble, false, true, true, false, Inset, Inset, InsetDouble, Inset },
            { InsetDouble, false, false, true, false, InsetDouble, Inset, InsetDouble, Inset },
            { InsetDouble, false, true, false, true, Inset, Inset, InsetDouble, Inset },
            { InsetDouble, true, false, true, false, Inset, InsetDouble, InsetDouble, Inset },
            { Single, false, true, true, false, None, Single, Single, Single },
            { Single, false, false, false, false, None, Single, Single, Single },
            { Single, true, true, true, false, Single, None, Single, Single }
        };

        return data;
    }

    // Scenario: Without header visual styles, column header borders are adjusted per column position:
    // the first displayed column gets a doubled leading edge only when row headers are hidden, the last
    // column closes a partial border, and right-to-left layout mirrors the vertical sides.
    [WinFormsTheory]
    [MemberData(nameof(AdjustColumnHeaderBorderStyle_TestData))]
    public void DataGridView_AdjustColumnHeaderBorderStyle_WithoutVisualStyles_ReturnsExpectedPlaceholder(
        DataGridViewAdvancedCellBorderStyle input,
        bool rightToLeft,
        bool rowHeadersVisible,
        bool isFirstDisplayedColumn,
        bool isLastVisibleColumn,
        DataGridViewAdvancedCellBorderStyle expectedLeft,
        DataGridViewAdvancedCellBorderStyle expectedRight,
        DataGridViewAdvancedCellBorderStyle expectedTop,
        DataGridViewAdvancedCellBorderStyle expectedBottom)
    {
        using DataGridView dataGridView = new()
        {
            EnableHeadersVisualStyles = false,
            RightToLeft = rightToLeft ? RightToLeft.Yes : RightToLeft.No,
            RowHeadersVisible = rowHeadersVisible
        };
        DataGridViewAdvancedBorderStyle inputStyle = new() { All = input };

        // The grid reuses one placeholder across columns, so every edge must be overwritten. Two distinct
        // seeds ensure a skipped assignment cannot coincidentally match the expected edge.
        foreach (DataGridViewAdvancedCellBorderStyle seed in new[] { Single, Inset })
        {
            DataGridViewAdvancedBorderStyle placeholder = new() { All = seed };

            DataGridViewAdvancedBorderStyle result = dataGridView.AdjustColumnHeaderBorderStyle(inputStyle, placeholder, isFirstDisplayedColumn, isLastVisibleColumn);

            Assert.Same(placeholder, result);
            AssertSides(result, expectedLeft, expectedRight, expectedTop, expectedBottom);
        }

        Assert.Equal(input, inputStyle.All);
    }

    // Scenario: Without header visual styles, single, plain inset/outset and borderless header styles
    // that need no per-column adjustment are returned unchanged, including a single border on the first
    // column when row headers are hidden.
    [WinFormsTheory]
    [InlineData(DataGridViewAdvancedCellBorderStyle.None, true)]
    [InlineData(DataGridViewAdvancedCellBorderStyle.Inset, true)]
    [InlineData(DataGridViewAdvancedCellBorderStyle.Outset, true)]
    [InlineData(DataGridViewAdvancedCellBorderStyle.Single, false)]
    public void DataGridView_AdjustColumnHeaderBorderStyle_WithoutVisualStyles_ReturnsInput(DataGridViewAdvancedCellBorderStyle input, bool rowHeadersVisible)
    {
        using DataGridView dataGridView = new()
        {
            EnableHeadersVisualStyles = false,
            RowHeadersVisible = rowHeadersVisible
        };
        DataGridViewAdvancedBorderStyle inputStyle = new() { All = input };
        DataGridViewAdvancedBorderStyle placeholder = new();

        DataGridViewAdvancedBorderStyle result = dataGridView.AdjustColumnHeaderBorderStyle(inputStyle, placeholder, isFirstDisplayedColumn: true, isLastVisibleColumn: true);

        Assert.Same(inputStyle, result);
        Assert.Equal(input, result.All);
        Assert.Equal(None, placeholder.All);
    }

    // Scenario: Without header visual styles, the top-left header cell border closes the raised or
    // sunken column header border with a doubled top and leading edge, mirrored for right-to-left.
    [WinFormsTheory]
    [InlineData(DataGridViewHeaderBorderStyle.Raised, false, DataGridViewAdvancedCellBorderStyle.OutsetDouble, DataGridViewAdvancedCellBorderStyle.Outset, DataGridViewAdvancedCellBorderStyle.OutsetDouble, DataGridViewAdvancedCellBorderStyle.Outset)]
    [InlineData(DataGridViewHeaderBorderStyle.Raised, true, DataGridViewAdvancedCellBorderStyle.Outset, DataGridViewAdvancedCellBorderStyle.OutsetDouble, DataGridViewAdvancedCellBorderStyle.OutsetDouble, DataGridViewAdvancedCellBorderStyle.Outset)]
    [InlineData(DataGridViewHeaderBorderStyle.Sunken, false, DataGridViewAdvancedCellBorderStyle.InsetDouble, DataGridViewAdvancedCellBorderStyle.Inset, DataGridViewAdvancedCellBorderStyle.InsetDouble, DataGridViewAdvancedCellBorderStyle.Inset)]
    [InlineData(DataGridViewHeaderBorderStyle.Sunken, true, DataGridViewAdvancedCellBorderStyle.Inset, DataGridViewAdvancedCellBorderStyle.InsetDouble, DataGridViewAdvancedCellBorderStyle.InsetDouble, DataGridViewAdvancedCellBorderStyle.Inset)]
    public void DataGridView_AdjustedTopLeftHeaderBorderStyle_WithoutVisualStyles_ReturnsExpected(
        DataGridViewHeaderBorderStyle columnHeadersBorderStyle,
        bool rightToLeft,
        DataGridViewAdvancedCellBorderStyle expectedLeft,
        DataGridViewAdvancedCellBorderStyle expectedRight,
        DataGridViewAdvancedCellBorderStyle expectedTop,
        DataGridViewAdvancedCellBorderStyle expectedBottom)
    {
        using DataGridView dataGridView = new()
        {
            EnableHeadersVisualStyles = false,
            RightToLeft = rightToLeft ? RightToLeft.Yes : RightToLeft.No,
            ColumnHeadersBorderStyle = columnHeadersBorderStyle
        };

        DataGridViewAdvancedBorderStyle result = dataGridView.AdjustedTopLeftHeaderBorderStyle;

        Assert.NotSame(dataGridView.AdvancedColumnHeadersBorderStyle, result);
        AssertSides(result, expectedLeft, expectedRight, expectedTop, expectedBottom);
    }

    // Scenario: Without header visual styles, uniform single or borderless column header styles are
    // used as-is for the top-left header cell.
    [WinFormsTheory]
    [InlineData(DataGridViewHeaderBorderStyle.Single)]
    [InlineData(DataGridViewHeaderBorderStyle.None)]
    public void DataGridView_AdjustedTopLeftHeaderBorderStyle_WithoutVisualStylesUniform_ReturnsColumnHeadersStyle(DataGridViewHeaderBorderStyle columnHeadersBorderStyle)
    {
        using DataGridView dataGridView = new()
        {
            EnableHeadersVisualStyles = false,
            ColumnHeadersBorderStyle = columnHeadersBorderStyle
        };

        Assert.Same(dataGridView.AdvancedColumnHeadersBorderStyle, dataGridView.AdjustedTopLeftHeaderBorderStyle);
    }

    // Scenario: With custom column header sides and no leading column header border, the top-left
    // header cell borrows the row headers' leading border so it is never left open; when the leading
    // border exists, the column header style is used unchanged.
    [WinFormsFact]
    public void DataGridView_AdjustedTopLeftHeaderBorderStyle_WithoutVisualStylesCustom_ReturnsExpected()
    {
        using DataGridView dataGridView = new()
        {
            EnableHeadersVisualStyles = false,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
            RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.Sunken
        };
        dataGridView.AdvancedColumnHeadersBorderStyle.Left = None;

        DataGridViewAdvancedBorderStyle result = dataGridView.AdjustedTopLeftHeaderBorderStyle;

        Assert.NotSame(dataGridView.AdvancedColumnHeadersBorderStyle, result);
        AssertSides(result, InsetDouble, Single, Single, Single);

        dataGridView.AdvancedColumnHeadersBorderStyle.Left = Inset;

        Assert.Same(dataGridView.AdvancedColumnHeadersBorderStyle, dataGridView.AdjustedTopLeftHeaderBorderStyle);
    }

    // Scenario: Hiding row and/or column headers removes them from the layout, so the point at the
    // grid's top-left corner hits the top-left header, a column header, a row header or a cell; showing
    // them again restores the top-left header.
    [WinFormsTheory]
    [InlineData(true, true, DataGridViewHitTestType.TopLeftHeader, -1, -1)]
    [InlineData(true, false, DataGridViewHitTestType.ColumnHeader, 0, -1)]
    [InlineData(false, true, DataGridViewHitTestType.RowHeader, -1, 0)]
    [InlineData(false, false, DataGridViewHitTestType.Cell, 0, 0)]
    public void DataGridView_HeadersVisible_Set_UpdatesHitTestLayout(
        bool columnHeadersVisible,
        bool rowHeadersVisible,
        DataGridViewHitTestType expectedType,
        int expectedColumnIndex,
        int expectedRowIndex)
    {
        using DataGridView dataGridView = new()
        {
            Size = new Size(300, 200),
            AllowUserToAddRows = false,
            ColumnCount = 2,
            RowCount = 2
        };
        Assert.NotEqual(IntPtr.Zero, dataGridView.Handle);
        Assert.True(dataGridView.ColumnHeadersVisible);
        Assert.True(dataGridView.RowHeadersVisible);

        // Probe the middle of the top-left header area so the point avoids resize hot zones.
        int x = dataGridView.RowHeadersWidth / 2;
        int y = dataGridView.ColumnHeadersHeight / 2;

        dataGridView.ColumnHeadersVisible = columnHeadersVisible;
        dataGridView.RowHeadersVisible = rowHeadersVisible;

        Assert.Equal(columnHeadersVisible, dataGridView.ColumnHeadersVisible);
        Assert.Equal(rowHeadersVisible, dataGridView.RowHeadersVisible);
        DataGridView.HitTestInfo hitTest = dataGridView.HitTest(x, y);
        Assert.Equal(expectedType, hitTest.Type);
        Assert.Equal(expectedColumnIndex, hitTest.ColumnIndex);
        Assert.Equal(expectedRowIndex, hitTest.RowIndex);

        // Showing the headers again, column headers first, restores them in the layout.
        dataGridView.ColumnHeadersVisible = true;
        Assert.Equal(
            rowHeadersVisible ? DataGridViewHitTestType.TopLeftHeader : DataGridViewHitTestType.ColumnHeader,
            dataGridView.HitTest(x, y).Type);

        dataGridView.RowHeadersVisible = true;
        Assert.Equal(DataGridViewHitTestType.TopLeftHeader, dataGridView.HitTest(x, y).Type);
    }

    // Scenario: The trailing and bottom edges of the top-left header are resize zones only when the
    // corresponding header size mode allows user resizing; disabled and auto-size modes treat them as
    // a plain top-left header.
    [WinFormsTheory]
    [InlineData(DataGridViewRowHeadersWidthSizeMode.EnableResizing, DataGridViewColumnHeadersHeightSizeMode.EnableResizing, true, true)]
    [InlineData(DataGridViewRowHeadersWidthSizeMode.DisableResizing, DataGridViewColumnHeadersHeightSizeMode.DisableResizing, false, false)]
    [InlineData(DataGridViewRowHeadersWidthSizeMode.AutoSizeToAllHeaders, DataGridViewColumnHeadersHeightSizeMode.AutoSize, false, false)]
    [InlineData(DataGridViewRowHeadersWidthSizeMode.EnableResizing, DataGridViewColumnHeadersHeightSizeMode.DisableResizing, true, false)]
    [InlineData(DataGridViewRowHeadersWidthSizeMode.DisableResizing, DataGridViewColumnHeadersHeightSizeMode.EnableResizing, false, true)]
    public void DataGridView_TopLeftHeaderEdges_HitTest_FollowHeaderSizeModes(
        DataGridViewRowHeadersWidthSizeMode rowHeadersWidthSizeMode,
        DataGridViewColumnHeadersHeightSizeMode columnHeadersHeightSizeMode,
        bool expectWidthResizeZone,
        bool expectHeightResizeZone)
    {
        using DataGridView dataGridView = new()
        {
            Size = new Size(300, 200),
            AllowUserToAddRows = false,
            ColumnCount = 2,
            RowCount = 2,
            RowHeadersWidthSizeMode = rowHeadersWidthSizeMode,
            ColumnHeadersHeightSizeMode = columnHeadersHeightSizeMode
        };
        Assert.NotEqual(IntPtr.Zero, dataGridView.Handle);

        // One pixel inside the trailing (right) edge and the bottom edge, both within the resize hot zones.
        DataGridView.HitTestInfo trailingEdge = dataGridView.HitTest(dataGridView.RowHeadersWidth - 1, dataGridView.ColumnHeadersHeight / 2);
        DataGridView.HitTestInfo bottomEdge = dataGridView.HitTest(dataGridView.RowHeadersWidth / 2, dataGridView.ColumnHeadersHeight - 1);

        Assert.Equal(DataGridViewHitTestType.TopLeftHeader, trailingEdge.Type);
        Assert.Equal(
            expectWidthResizeZone ? DataGridView.DataGridViewHitTestTypeInternal.TopLeftHeaderResizeLeft : DataGridView.DataGridViewHitTestTypeInternal.TopLeftHeader,
            trailingEdge._typeInternal);
        Assert.Equal(DataGridViewHitTestType.TopLeftHeader, bottomEdge.Type);
        Assert.Equal(
            expectHeightResizeZone ? DataGridView.DataGridViewHitTestTypeInternal.TopLeftHeaderResizeTop : DataGridView.DataGridViewHitTestTypeInternal.TopLeftHeader,
            bottomEdge._typeInternal);
    }

    // Scenario: Column headers cannot be hidden while a visible column sizes itself from its header;
    // a hidden column with that sizing mode does not block hiding them.
    [WinFormsFact]
    public void DataGridView_ColumnHeadersVisible_SetFalseWithColumnHeaderAutoSize_ThrowsUnlessColumnHidden()
    {
        using DataGridView dataGridView = new()
        {
            ColumnCount = 2
        };
        dataGridView.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.ColumnHeader;

        Assert.Throws<InvalidOperationException>(() => dataGridView.ColumnHeadersVisible = false);
        Assert.True(dataGridView.ColumnHeadersVisible);

        dataGridView.Columns[1].Visible = false;
        dataGridView.ColumnHeadersVisible = false;

        Assert.False(dataGridView.ColumnHeadersVisible);
    }

    // Scenario: Row headers cannot be hidden while rows auto-size from headers, and header-based row
    // auto-sizing cannot be enabled while row headers are hidden; other auto-size modes are allowed.
    [WinFormsTheory]
    [InlineData(DataGridViewAutoSizeRowsMode.AllHeaders)]
    [InlineData(DataGridViewAutoSizeRowsMode.DisplayedHeaders)]
    public void DataGridView_RowHeadersVisible_HeaderAutoSizeRows_IsMutuallyExclusive(DataGridViewAutoSizeRowsMode headerMode)
    {
        using DataGridView dataGridView = new()
        {
            AutoSizeRowsMode = headerMode
        };

        Assert.Throws<InvalidOperationException>(() => dataGridView.RowHeadersVisible = false);
        Assert.True(dataGridView.RowHeadersVisible);

        dataGridView.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        dataGridView.RowHeadersVisible = false;
        Assert.False(dataGridView.RowHeadersVisible);

        Assert.Throws<InvalidOperationException>(() => dataGridView.AutoSizeRowsMode = headerMode);
        Assert.Equal(DataGridViewAutoSizeRowsMode.AllCells, dataGridView.AutoSizeRowsMode);
    }

    // Scenario: Assigning null to the column header default style restores a fresh default header style
    // (middle-left aligned, wrapping) and raises the changed event only when the style differs.
    [WinFormsFact]
    public void DataGridView_ColumnHeadersDefaultCellStyle_SetNull_RestoresDefaultHeaderStyle()
    {
        using DataGridView dataGridView = new();
        DataGridViewCellStyle custom = new()
        {
            Alignment = DataGridViewContentAlignment.BottomRight,
            WrapMode = DataGridViewTriState.False,
            BackColor = Color.Red
        };
        dataGridView.ColumnHeadersDefaultCellStyle = custom;
        int callCount = 0;
        dataGridView.ColumnHeadersDefaultCellStyleChanged += (sender, e) => callCount++;

        dataGridView.ColumnHeadersDefaultCellStyle = null;

        DataGridViewCellStyle restored = dataGridView.ColumnHeadersDefaultCellStyle;
        Assert.NotNull(restored);
        Assert.NotSame(custom, restored);
        Assert.Equal(DataGridViewContentAlignment.MiddleLeft, restored.Alignment);
        Assert.Equal(DataGridViewTriState.True, restored.WrapMode);
        Assert.Equal(1, callCount);

        // An equivalent style produces no differences, so no change is reported.
        dataGridView.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle(restored);
        Assert.Equal(1, callCount);
    }

    // Scenario: Assigning null to the row header default style restores a fresh default header style
    // (middle-left aligned, wrapping) and raises the changed event only when the style differs.
    [WinFormsFact]
    public void DataGridView_RowHeadersDefaultCellStyle_SetNull_RestoresDefaultHeaderStyle()
    {
        using DataGridView dataGridView = new();
        DataGridViewCellStyle custom = new()
        {
            Alignment = DataGridViewContentAlignment.TopCenter,
            WrapMode = DataGridViewTriState.False,
            ForeColor = Color.Blue
        };
        dataGridView.RowHeadersDefaultCellStyle = custom;
        int callCount = 0;
        dataGridView.RowHeadersDefaultCellStyleChanged += (sender, e) => callCount++;

        dataGridView.RowHeadersDefaultCellStyle = null;

        DataGridViewCellStyle restored = dataGridView.RowHeadersDefaultCellStyle;
        Assert.NotNull(restored);
        Assert.NotSame(custom, restored);
        Assert.Equal(DataGridViewContentAlignment.MiddleLeft, restored.Alignment);
        Assert.Equal(DataGridViewTriState.True, restored.WrapMode);
        Assert.Equal(1, callCount);

        dataGridView.RowHeadersDefaultCellStyle = new DataGridViewCellStyle(restored);
        Assert.Equal(1, callCount);
    }

    // Scenario: After a header default style is replaced, edits to the replaced style no longer affect
    // the grid while edits to the current style raise the header style changed events.
    [WinFormsFact]
    public void DataGridView_HeadersDefaultCellStyle_Replaced_OnlyCurrentStyleRaisesChanged()
    {
        using DataGridView dataGridView = new();
        DataGridViewCellStyle oldColumnStyle = dataGridView.ColumnHeadersDefaultCellStyle;
        DataGridViewCellStyle oldRowStyle = dataGridView.RowHeadersDefaultCellStyle;
        DataGridViewCellStyle newColumnStyle = new(oldColumnStyle);
        DataGridViewCellStyle newRowStyle = new(oldRowStyle);
        dataGridView.ColumnHeadersDefaultCellStyle = newColumnStyle;
        dataGridView.RowHeadersDefaultCellStyle = newRowStyle;

        int columnCallCount = 0;
        int rowCallCount = 0;
        dataGridView.ColumnHeadersDefaultCellStyleChanged += (sender, e) => columnCallCount++;
        dataGridView.RowHeadersDefaultCellStyleChanged += (sender, e) => rowCallCount++;

        oldColumnStyle.BackColor = Color.Green;
        oldRowStyle.BackColor = Color.Green;
        Assert.Equal(0, columnCallCount);
        Assert.Equal(0, rowCallCount);

        newColumnStyle.BackColor = Color.Green;
        Assert.Equal(1, columnCallCount);
        Assert.Equal(0, rowCallCount);

        newRowStyle.BackColor = Color.Green;
        Assert.Equal(1, columnCallCount);
        Assert.Equal(1, rowCallCount);
    }

    private sealed class MouseDownDataGridView : DataGridView
    {
        public void PressLeftButton(int x, int y) => OnMouseDown(new MouseEventArgs(MouseButtons.Left, clicks: 1, x, y, delta: 0));
    }

    private static MouseDownDataGridView CreateTopLeftClickGrid(DataGridViewSelectionMode selectionMode, bool multiSelect)
    {
        MouseDownDataGridView dataGridView = new()
        {
            Size = new Size(400, 200),
            AllowUserToAddRows = false,
            ColumnCount = 3,
            RowCount = 2
        };

        // Automatic sort columns are not allowed with column selection modes.
        foreach (DataGridViewColumn column in dataGridView.Columns)
        {
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
        }

        dataGridView.SelectionMode = selectionMode;
        dataGridView.MultiSelect = multiSelect;
        Assert.NotEqual(IntPtr.Zero, dataGridView.Handle);
        dataGridView.ClearSelection();
        return dataGridView;
    }

    // Presses the left button in the middle of the top-left header cell, away from resize hot zones,
    // and verifies the press was routed to that cell.
    private static void PressTopLeftHeader(MouseDownDataGridView dataGridView)
    {
        int x = dataGridView.RowHeadersWidth / 2;
        int y = dataGridView.ColumnHeadersHeight / 2;
        Assert.Equal(DataGridViewHitTestType.TopLeftHeader, dataGridView.HitTest(x, y).Type);

        List<(int Column, int Row)> mouseDownCells = [];
        dataGridView.CellMouseDown += (sender, e) => mouseDownCells.Add((e.ColumnIndex, e.RowIndex));

        dataGridView.PressLeftButton(x, y);

        Assert.Equal([(-1, -1)], mouseDownCells);
    }

    // Scenario: Pressing the left mouse button on the top-left header cell selects every cell in a
    // multi-select grid, regardless of selection mode, and keeps a non-first current cell.
    [WinFormsTheory]
    [InlineData(DataGridViewSelectionMode.CellSelect)]
    [InlineData(DataGridViewSelectionMode.FullRowSelect)]
    [InlineData(DataGridViewSelectionMode.FullColumnSelect)]
    [InlineData(DataGridViewSelectionMode.RowHeaderSelect)]
    [InlineData(DataGridViewSelectionMode.ColumnHeaderSelect)]
    public void DataGridView_TopLeftHeaderMouseDown_MultiSelect_SelectsAllCells(DataGridViewSelectionMode selectionMode)
    {
        using MouseDownDataGridView dataGridView = CreateTopLeftClickGrid(selectionMode, multiSelect: true);
        dataGridView.CurrentCell = dataGridView[2, 1];
        dataGridView.ClearSelection();
        Assert.Equal(new Point(2, 1), dataGridView.CurrentCellAddress);
        Assert.Empty(dataGridView.SelectedCells);

        PressTopLeftHeader(dataGridView);

        Assert.Equal(dataGridView.ColumnCount * dataGridView.RowCount, dataGridView.SelectedCells.Count);
        foreach (DataGridViewRow row in dataGridView.Rows)
        {
            foreach (DataGridViewCell cell in row.Cells)
            {
                Assert.True(cell.Selected);
            }
        }

        Assert.Equal(new Point(2, 1), dataGridView.CurrentCellAddress);
    }

    // Scenario: Pressing the left mouse button on the top-left header cell of a single-select grid
    // does not select anything.
    [WinFormsFact]
    public void DataGridView_TopLeftHeaderMouseDown_SingleSelect_DoesNotSelect()
    {
        using MouseDownDataGridView dataGridView = CreateTopLeftClickGrid(DataGridViewSelectionMode.CellSelect, multiSelect: false);

        PressTopLeftHeader(dataGridView);

        Assert.Empty(dataGridView.SelectedCells);
        Assert.Empty(dataGridView.SelectedRows);
        Assert.Empty(dataGridView.SelectedColumns);
    }
}
