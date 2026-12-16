// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies how a table allocates rows and columns and places children within them.
/// </summary>
public class TableLayoutPanelAllocationTests
{
    [WinFormsFact]
    public void PerformLayout_MixedStyles_AllocatesFixedAndIntrinsicSpaceBeforePercent()
    {
        // Percent cells share the space left by fixed and intrinsic cells; a rounding pixel goes to the last row.
        Size fixedSize = new(25, 16);
        Size preferredSize = new(30, 21);
        using TableLayoutPanel panel = new() { ColumnCount = 4, RowCount = 4, ClientSize = new Size(121, 93) };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, fixedSize.Width));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 20));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, fixedSize.Height));

        using Control fixedChild = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
        using PreferredSizeControl intrinsicChild = new(preferredSize) { Margin = Padding.Empty };
        using Control firstPercentChild = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
        using Control secondPercentChild = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
        panel.Controls.Add(fixedChild, column: 0, row: 3);
        panel.Controls.Add(intrinsicChild, column: 1, row: 0);
        panel.Controls.Add(firstPercentChild, column: 2, row: 1);
        panel.Controls.Add(secondPercentChild, column: 3, row: 2);

        panel.PerformLayout();

        Size available = panel.ClientSize - fixedSize - preferredSize;
        Size firstShare = new(available.Width / 3, available.Height / 3);
        Size secondShare = new(available.Width * 2 / 3, available.Height * 2 / 3);
        int fixedRowTop = preferredSize.Height + firstShare.Height + secondShare.Height;
        int fixedRowHeight = panel.ClientSize.Height - fixedRowTop;
        int percentStart = fixedSize.Width + preferredSize.Width;
        Assert.Equal([fixedSize.Width, preferredSize.Width, firstShare.Width, secondShare.Width], panel.GetColumnWidths());
        Assert.Equal([preferredSize.Height, firstShare.Height, secondShare.Height, fixedRowHeight], panel.GetRowHeights());
        Assert.Equal(new Rectangle(0, fixedRowTop, fixedSize.Width, fixedRowHeight), fixedChild.Bounds);
        Assert.Equal(new Rectangle(fixedSize.Width, 0, preferredSize.Width, preferredSize.Height), intrinsicChild.Bounds);
        Assert.Equal(new Rectangle(new Point(percentStart, preferredSize.Height), firstShare), firstPercentChild.Bounds);
        Assert.Equal(
            new Rectangle(new Point(percentStart + firstShare.Width, preferredSize.Height + firstShare.Height), secondShare),
            secondPercentChild.Bounds);
        AssertNoHandles(panel);
    }

    [WinFormsTheory]
    [InlineData(20, 40, 3)]
    [InlineData(25, 75, 4)]
    [InlineData(40, 80, 3)]
    public void PerformLayout_PercentWeights_NormalizesSumAndAssignsRemainderToLastCell(
        int firstWeight, int secondWeight, int firstShareDivisor)
    {
        // Weights below, at, and above 100 divide the whole table; the last cell takes the leftover pixel.
        using TableLayoutPanel panel = new() { ColumnCount = 2, RowCount = 2, ClientSize = new Size(121, 91) };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, firstWeight));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, secondWeight));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, firstWeight));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, secondWeight));
        using Control first = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
        using Control last = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
        panel.Controls.Add(first, column: 0, row: 0);
        panel.Controls.Add(last, column: 1, row: 1);

        panel.PerformLayout();

        Size firstSize = new(panel.ClientSize.Width / firstShareDivisor, panel.ClientSize.Height / firstShareDivisor);
        Size lastSize = panel.ClientSize - firstSize;
        Assert.Equal([firstSize.Width, lastSize.Width], panel.GetColumnWidths());
        Assert.Equal([firstSize.Height, lastSize.Height], panel.GetRowHeights());
        Assert.Equal(new Rectangle(Point.Empty, firstSize), first.Bounds);
        Assert.Equal(new Rectangle(firstSize.Width, firstSize.Height, lastSize.Width, lastSize.Height), last.Bounds);
        AssertNoHandles(panel);
    }

    [WinFormsFact]
    public void PerformLayout_ZeroStyles_DoNotTakeSpaceFromPositivePercentCells()
    {
        // Zero absolute and percent sizes override child demand, while an empty AutoSize cell needs no space.
        using TableLayoutPanel panel = new() { ColumnCount = 4, RowCount = 4, ClientSize = new Size(121, 93) };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 0));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 0));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        Size wanted = new(30, 20);
        using Control fixedChild = new() { Size = wanted, Margin = Padding.Empty };
        using Control zeroWeightChild = new() { Size = wanted, Margin = Padding.Empty };
        using Control last = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
        panel.Controls.Add(fixedChild, column: 0, row: 0);
        panel.Controls.Add(zeroWeightChild, column: 1, row: 1);
        panel.Controls.Add(last, column: 3, row: 3);

        panel.PerformLayout();

        Assert.Equal([0, 0, 0, panel.ClientSize.Width], panel.GetColumnWidths());
        Assert.Equal([0, 0, 0, panel.ClientSize.Height], panel.GetRowHeights());
        Assert.Equal(panel.ClientRectangle, last.Bounds);
        AssertNoHandles(panel);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PerformLayout_AllPercentWeightsZero_KeepsIntrinsicSpaceAndExpandsLastCell(bool hasContent)
    {
        // With no positive weight, only child demand reserves space before the last strip fills the rest.
        using TableLayoutPanel panel = new() { ColumnCount = 2, RowCount = 2, ClientSize = new Size(121, 93) };
        for (int i = 0; i < 2; i++)
        {
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 0));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 0));
        }

        Size wanted = new(30, 19);
        using Control first = new() { Size = wanted, Margin = Padding.Empty };
        if (hasContent)
        {
            panel.Controls.Add(first, column: 0, row: 0);
        }

        panel.PerformLayout();

        Size firstSize = hasContent ? wanted : Size.Empty;
        Size lastSize = panel.ClientSize - firstSize;
        Assert.Equal([firstSize.Width, lastSize.Width], panel.GetColumnWidths());
        Assert.Equal([firstSize.Height, lastSize.Height], panel.GetRowHeights());
        AssertNoHandles(panel);
    }

    [WinFormsFact]
    public void PerformLayout_AutoSizeStyles_UseLargestPreferredSizeIncludingMarginsOnEachAxis()
    {
        // Margins make the narrower and shorter children determine the strips instead of the largest bare child.
        Size fixedSize = new(64, 46);
        using TableLayoutPanel panel = new()
        {
            ColumnCount = 2,
            RowCount = 2,
            ClientSize = new Size(153, 113),
            Padding = new Padding(5, 7, 9, 11)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, fixedSize.Width));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, fixedSize.Height));

        Size unpaddedSize = new(35, 30);
        Size wideSize = new(31, 14);
        Size tallSize = new(19, 25);
        using PreferredSizeControl unpadded = new(unpaddedSize) { Margin = Padding.Empty };
        using PreferredSizeControl wide = new(wideSize) { Margin = new Padding(3, 5, 7, 9) };
        using PreferredSizeControl tall = new(tallSize) { Margin = new Padding(2, 4, 6, 8) };
        panel.Controls.Add(unpadded, column: 0, row: 0);
        panel.Controls.Add(wide, column: 0, row: 1);
        panel.Controls.Add(tall, column: 1, row: 0);

        panel.PerformLayout();

        Size intrinsic = new(wideSize.Width + wide.Margin.Horizontal, tallSize.Height + tall.Margin.Vertical);
        Size content = panel.ClientSize - panel.Padding.Size;
        Assert.Equal([intrinsic.Width, content.Width - intrinsic.Width], panel.GetColumnWidths());
        Assert.Equal([intrinsic.Height, content.Height - intrinsic.Height], panel.GetRowHeights());
        Assert.Equal(intrinsic + fixedSize + panel.Padding.Size, panel.GetPreferredSize(Size.Empty));
        Assert.Equal(new Rectangle(panel.Padding.Left, panel.Padding.Top, unpaddedSize.Width, unpaddedSize.Height), unpadded.Bounds);
        AssertNoHandles(panel);
    }

    [WinFormsFact]
    public void PerformLayout_AutoSizeColumn_GrowsTowardUnconstrainedPreferredWidth()
    {
        // An AutoSize column can start below a flexible child's full width and grow as space becomes available.
        const int FixedWidth = 37;
        const int MinimumWidth = 13;
        const int PartialWidth = 23;
        const int ExtraWidth = 5;
        Size preferredSize = new(33, 17);
        using TableLayoutPanel panel = new()
        {
            ColumnCount = 2,
            RowCount = 1,
            ClientSize = new Size(FixedWidth + PartialWidth, preferredSize.Height)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, FixedWidth));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        using PreferredSizeControl child = new(preferredSize, MinimumWidth) { Margin = Padding.Empty };
        panel.Controls.Add(child, column: 0, row: 0);

        panel.PerformLayout();

        Assert.Equal([PartialWidth, FixedWidth], panel.GetColumnWidths());
        Assert.Equal(new Rectangle(0, 0, PartialWidth, preferredSize.Height), child.Bounds);

        panel.ClientSize = new Size(FixedWidth + preferredSize.Width + ExtraWidth, preferredSize.Height);
        panel.PerformLayout();

        Assert.Equal([preferredSize.Width, FixedWidth + ExtraWidth], panel.GetColumnWidths());
        Assert.Equal(new Rectangle(Point.Empty, preferredSize), child.Bounds);
        AssertNoHandles(panel);
    }

    [WinFormsFact]
    public void GetPreferredSize_PercentStyles_ReservesEnoughSpaceForEachWeightedChild()
    {
        // The smaller share sets the preferred width, while the larger share sets the preferred height.
        using TableLayoutPanel panel = new() { ColumnCount = 2, RowCount = 2 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 75));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 75));
        Size firstSize = new(25, 18);
        Size lastSize = new(60, 60);
        using PreferredSizeControl first = new(firstSize) { Margin = Padding.Empty };
        using PreferredSizeControl last = new(lastSize) { Margin = Padding.Empty };
        panel.Controls.Add(first, column: 0, row: 0);
        panel.Controls.Add(last, column: 1, row: 1);

        Assert.Equal(new Size(firstSize.Width * 4, lastSize.Height * 4 / 3), panel.GetPreferredSize(Size.Empty));
        AssertNoHandles(panel);
    }

    [WinFormsFact]
    public void PerformLayout_PercentChildExceedsAvailableSpace_ClipsWithoutShrinkingAbsoluteCells()
    {
        // A percent cell smaller than its preferred child stays within the room left by the fixed strips.
        Size fixedSize = new(35, 23);
        using TableLayoutPanel panel = new() { ColumnCount = 2, RowCount = 2, ClientSize = new Size(81, 57) };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, fixedSize.Width));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, fixedSize.Height));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        using PreferredSizeControl child = new(panel.ClientSize) { Margin = Padding.Empty };
        panel.Controls.Add(child, column: 1, row: 1);

        panel.PerformLayout();

        Size remaining = panel.ClientSize - fixedSize;
        Assert.Equal([fixedSize.Width, remaining.Width], panel.GetColumnWidths());
        Assert.Equal([fixedSize.Height, remaining.Height], panel.GetRowHeights());
        Assert.Equal(new Rectangle(fixedSize.Width, fixedSize.Height, remaining.Width, remaining.Height), child.Bounds);
        AssertNoHandles(panel);
    }

    [WinFormsTheory]
    [InlineData(TableLayoutPanelCellBorderStyle.None, 0)]
    [InlineData(TableLayoutPanelCellBorderStyle.Single, 1)]
    [InlineData(TableLayoutPanelCellBorderStyle.Inset, 2)]
    [InlineData(TableLayoutPanelCellBorderStyle.InsetDouble, 3)]
    [InlineData(TableLayoutPanelCellBorderStyle.Outset, 2)]
    [InlineData(TableLayoutPanelCellBorderStyle.OutsetDouble, 3)]
    [InlineData(TableLayoutPanelCellBorderStyle.OutsetPartial, 3)]
    public void PerformLayout_PaddingMarginsAndCellBorders_ReserveSpaceAndInsetChildren(
        TableLayoutPanelCellBorderStyle style, int borderWidth)
    {
        // Panel padding, outer and shared cell borders, and each child's margins all affect its bounds.
        Size fixedSize = new(41, 35);
        using TableLayoutPanel panel = new()
        {
            ColumnCount = 2,
            RowCount = 2,
            ClientSize = new Size(141, 103),
            Padding = new Padding(5, 7, 9, 11),
            CellBorderStyle = style
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, fixedSize.Width));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, fixedSize.Height));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        using Control first = new() { Dock = DockStyle.Fill, Margin = new Padding(2, 3, 5, 8) };
        using Control last = new() { Dock = DockStyle.Fill, Margin = new Padding(4, 6, 7, 9) };
        panel.Controls.Add(first, column: 0, row: 0);
        panel.Controls.Add(last, column: 1, row: 1);

        panel.PerformLayout();

        Size content = panel.ClientSize - panel.Padding.Size;
        Size firstStrip = fixedSize + new Size(borderWidth, borderWidth);
        Size lastStrip = content - firstStrip - new Size(borderWidth, borderWidth);
        Assert.Equal([firstStrip.Width, lastStrip.Width], panel.GetColumnWidths());
        Assert.Equal([firstStrip.Height, lastStrip.Height], panel.GetRowHeights());
        Assert.Equal(
            new Rectangle(
                panel.Padding.Left + borderWidth + first.Margin.Left,
                panel.Padding.Top + borderWidth + first.Margin.Top,
                fixedSize.Width - first.Margin.Horizontal,
                fixedSize.Height - first.Margin.Vertical),
            first.Bounds);
        Assert.Equal(
            Rectangle.FromLTRB(
                panel.Padding.Left + firstStrip.Width + borderWidth + last.Margin.Left,
                panel.Padding.Top + firstStrip.Height + borderWidth + last.Margin.Top,
                panel.ClientSize.Width - panel.Padding.Right - borderWidth - last.Margin.Right,
                panel.ClientSize.Height - panel.Padding.Bottom - borderWidth - last.Margin.Bottom),
            last.Bounds);
        AssertNoHandles(panel);
    }

    private static void AssertNoHandles(TableLayoutPanel panel)
    {
        Assert.False(panel.IsHandleCreated);
        foreach (Control child in panel.Controls)
        {
            Assert.False(child.IsHandleCreated);
        }
    }

    /// <summary>
    ///  Supplies a deterministic intrinsic size without native text or font measurement.
    /// </summary>
    private sealed class PreferredSizeControl : Control
    {
        private readonly Size _preferredSize;
        private readonly int? _minimumWidth;

        public PreferredSizeControl(Size preferredSize, int? minimumWidth = null)
        {
            _preferredSize = preferredSize;
            _minimumWidth = minimumWidth;
            AutoSize = true;
        }

        /// <inheritdoc/>
        public override Size GetPreferredSize(Size proposedSize)
            => proposedSize.Width > 0 && _minimumWidth is int minimumWidth
                ? new Size(Math.Clamp(proposedSize.Width, minimumWidth, _preferredSize.Width), _preferredSize.Height)
                : _preferredSize;
    }
}
