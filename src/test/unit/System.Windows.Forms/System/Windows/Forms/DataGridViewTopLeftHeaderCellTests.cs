// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the corner header's protected query and rendering contracts.
/// </summary>
public class DataGridViewTopLeftHeaderCellTests
{
    [WinFormsFact]
    public void Queries_Detached_ReturnEmptyBoundsAndUnspecifiedSize()
    {
        // Protected queries have no detached geometry; the public error getter requires inherited style.
        using SubTopLeftHeaderCell cell = new() { Value = "Corner", ErrorText = "Error" };
        using Bitmap bitmap = new(1, 1);
        using Graphics graphics = Graphics.FromImage(bitmap);
        DataGridViewCellStyle style = new();

        Assert.Equal(Rectangle.Empty, cell.ContentBounds);
        Assert.Throws<InvalidOperationException>(() => cell.ErrorIconBounds);
        Assert.Equal(Rectangle.Empty, cell.GetContentBounds(graphics, style, -1));
        Assert.Equal(Rectangle.Empty, cell.GetErrorIconBounds(graphics, style, -1));
        Assert.Equal(new Size(-1, -1), cell.GetPreferredSize(graphics, style, -1, Size.Empty));
    }

    [WinFormsTheory]
    [InlineData(false, int.MinValue)]
    [InlineData(false, -2)]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(false, int.MaxValue)]
    [InlineData(true, int.MinValue)]
    [InlineData(true, -2)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(true, int.MaxValue)]
    public void Queries_InvalidRowIndex_Throw(bool attached, int rowIndex)
    {
        // Neither detachment nor an existing data row makes a non-header index valid.
        using DataGridView grid = new() { ColumnCount = 1, RowCount = 2 };
        using SubTopLeftHeaderCell cell = new();
        if (attached)
        {
            grid.TopLeftHeaderCell = cell;
        }

        using Bitmap bitmap = new(1, 1);
        using Graphics graphics = Graphics.FromImage(bitmap);
        DataGridViewCellStyle style = new();

        Assert.Throws<ArgumentOutOfRangeException>(nameof(rowIndex), () => cell.GetContentBounds(graphics, style, rowIndex));
        Assert.Throws<ArgumentOutOfRangeException>(nameof(rowIndex), () => cell.GetErrorIconBounds(graphics, style, rowIndex));
        Assert.Throws<ArgumentOutOfRangeException>(nameof(rowIndex), () => cell.GetPreferredSize(graphics, style, rowIndex, Size.Empty));
        Assert.False(grid.IsHandleCreated);
    }

    [WinFormsTheory]
    [BoolData]
    public void Queries_NullStyle_RespectAttachmentAndValidationOrder(bool attached)
    {
        // Content validates style first; error and size validate the index before attachment and style.
        using DataGridView grid = new();
        using SubTopLeftHeaderCell cell = new();
        if (attached)
        {
            grid.TopLeftHeaderCell = cell;
        }

        using Bitmap bitmap = new(1, 1);
        using Graphics graphics = Graphics.FromImage(bitmap);

        Assert.Throws<ArgumentNullException>("cellStyle", () => cell.GetContentBounds(graphics, null!, -1));
        Assert.Throws<ArgumentNullException>("cellStyle", () => cell.GetContentBounds(graphics, null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>("rowIndex", () => cell.GetErrorIconBounds(graphics, null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>("rowIndex", () => cell.GetPreferredSize(graphics, null!, 0, Size.Empty));
        if (attached)
        {
            Assert.Throws<ArgumentNullException>("cellStyle", () => cell.GetErrorIconBounds(graphics, null!, -1));
            Assert.Throws<ArgumentNullException>("cellStyle", () => cell.GetPreferredSize(graphics, null!, -1, Size.Empty));
        }
        else
        {
            Assert.Equal(Rectangle.Empty, cell.GetErrorIconBounds(graphics, null!, -1));
            Assert.Equal(new Size(-1, -1), cell.GetPreferredSize(graphics, null!, -1, Size.Empty));
        }

        Assert.False(grid.IsHandleCreated);
    }

    [WinFormsFact]
    public void Queries_Attached_UseHeaderRowIndex()
    {
        // Real corner queries dispatch value/error hooks with -1, never a data-row index.
        using DataGridView grid = new() { EnableHeadersVisualStyles = false };
        using SubTopLeftHeaderCell cell = new();
        grid.TopLeftHeaderCell = cell;
        grid.CreateControl();
        using Bitmap bitmap = new(1, 1);
        using Graphics graphics = Graphics.FromImage(bitmap);
        DataGridViewCellStyle style = cell.InheritedStyle;

        cell.ResetQueryTracking();
        Assert.Equal(Rectangle.Empty, cell.GetContentBounds(graphics, style, -1));
        Assert.Equal(-1, cell.LastValueRowIndex);
        cell.ResetQueryTracking();
        Size emptyPreferredSize = cell.GetPreferredSize(graphics, style, -1, Size.Empty);
        Assert.Equal(-1, cell.LastValueRowIndex);
        cell.Value = "Corner";
        cell.ResetQueryTracking();
        Assert.NotEqual(Rectangle.Empty, cell.GetContentBounds(graphics, style, -1));
        Assert.Equal(-1, cell.LastValueRowIndex);
        cell.Value = "A substantial corner header caption";
        cell.ResetQueryTracking();
        Size preferredSize = cell.GetPreferredSize(graphics, style, -1, Size.Empty);
        Assert.NotEqual(emptyPreferredSize, preferredSize);
        Assert.Equal(-1, cell.LastValueRowIndex);

        cell.ResetQueryTracking();
        Assert.Equal(Rectangle.Empty, cell.GetErrorIconBounds(graphics, style, -1));
        Assert.Equal(-1, cell.LastErrorRowIndex);
        cell.ErrorText = "Error";
        cell.ResetQueryTracking();
        Assert.NotEqual(Rectangle.Empty, cell.GetErrorIconBounds(graphics, style, -1));
        Assert.Equal(-1, cell.LastErrorRowIndex);
        Assert.True(grid.IsHandleCreated);
        Assert.Null(grid.Parent);
    }

    [WinFormsFact]
    public void ProtectedHooks_CreateCornerAccessibilityAndValidatePaint()
    {
        // Subclasses retain the corner provider and detached border painting is a no-op.
        using SubTopLeftHeaderCell cell = new();
        using Bitmap bitmap = new(1, 1);
        using Graphics graphics = Graphics.FromImage(bitmap);

        AccessibleObject accessibleObject = cell.CreateAccessibilityInstance();
        Assert.IsType(SubTopLeftHeaderCell.CornerAccessibleObjectType, accessibleObject);
        Assert.NotSame(cell.AccessibilityObject, accessibleObject);
        Assert.Equal(string.Empty, accessibleObject.Value);
        Assert.Throws<ArgumentNullException>("cellStyle", () => cell.PaintWithNullStyle(graphics));
        cell.PaintDetachedBorder(graphics);
    }

    /// <summary>
    ///  Exposes protected corner-cell hooks without changing their implementation.
    /// </summary>
    private class SubTopLeftHeaderCell : DataGridViewTopLeftHeaderCell
    {
        public int? LastValueRowIndex { get; private set; }

        public int? LastErrorRowIndex { get; private set; }

        public static Type CornerAccessibleObjectType
            => typeof(DataGridViewTopLeftHeaderCellAccessibleObject);

        public void ResetQueryTracking()
        {
            LastValueRowIndex = null;
            LastErrorRowIndex = null;
        }

        public new AccessibleObject CreateAccessibilityInstance()
            => base.CreateAccessibilityInstance();

        public new Rectangle GetContentBounds(Graphics graphics, DataGridViewCellStyle cellStyle, int rowIndex)
            => base.GetContentBounds(graphics, cellStyle, rowIndex);

        public new Rectangle GetErrorIconBounds(Graphics graphics, DataGridViewCellStyle cellStyle, int rowIndex)
            => base.GetErrorIconBounds(graphics, cellStyle, rowIndex);

        public new Size GetPreferredSize(Graphics graphics, DataGridViewCellStyle cellStyle, int rowIndex, Size constraintSize)
            => base.GetPreferredSize(graphics, cellStyle, rowIndex, constraintSize);

        protected override object? GetValue(int rowIndex)
        {
            LastValueRowIndex = rowIndex;
            return base.GetValue(rowIndex);
        }

        protected internal override string GetErrorText(int rowIndex)
        {
            LastErrorRowIndex = rowIndex;
            return base.GetErrorText(rowIndex);
        }

        public void PaintWithNullStyle(Graphics graphics)
            => base.Paint(graphics, Rectangle.Empty, Rectangle.Empty, -1, DataGridViewElementStates.None,
                null, null, null, null!, new DataGridViewAdvancedBorderStyle(), DataGridViewPaintParts.None);

        public void PaintDetachedBorder(Graphics graphics)
            => base.PaintBorder(graphics, Rectangle.Empty, Rectangle.Empty, null!, null!);
    }
}
