// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

public class DataGridViewRowUnsharingTests
{
    [WinFormsFact]
    public void DataGridViewRowCollection_Indexer_UnsharesOnlyRequestedRow()
    {
        // Rows added in bulk share one row instance. Reading a row through the indexer must give
        // that index its own row with its own copied header, keep that index's selection state,
        // raise RowUnshared once, and leave the remaining rows shared.
        using SelectableDataGridView dataGridView = new() { ColumnCount = 1, AllowUserToAddRows = false };
        dataGridView.Rows.Add(3);
        DataGridViewRow shared = dataGridView.Rows.SharedRow(0);
        dataGridView.Rows.SharedRow(1).Should().BeSameAs(shared);
        dataGridView.Rows.SharedRow(2).Should().BeSameAs(shared);
        shared.Index.Should().Be(-1);
        DataGridViewRowHeaderCell sharedHeader = shared.HeaderCell;
        sharedHeader.Tag = "header";
        dataGridView.SelectRow(1);
        dataGridView.Rows.SharedRow(1).Should().BeSameAs(shared);

        List<DataGridViewRow> unsharedRows = [];
        dataGridView.RowUnshared += (sender, e) =>
        {
            // Subscribers must receive a fully published and attached row.
            unsharedRows.Add(e.Row);
            dataGridView.Rows.SharedRow(e.Row.Index).Should().BeSameAs(e.Row);
            e.Row.Selected.Should().BeTrue();
            e.Row.Cells[0].DataGridView.Should().BeSameAs(dataGridView);
            e.Row.Cells[0].OwningRow.Should().BeSameAs(e.Row);
            e.Row.Cells[0].OwningColumn.Should().BeSameAs(dataGridView.Columns[0]);
            e.Row.HeaderCell.OwningRow.Should().BeSameAs(e.Row);
            e.Row.HeaderCell.DataGridView.Should().BeSameAs(dataGridView);
        };

        DataGridViewRow row = dataGridView.Rows[1];

        row.Should().NotBeSameAs(shared);
        row.Index.Should().Be(1);
        row.DataGridView.Should().BeSameAs(dataGridView);
        row.Selected.Should().BeTrue();
        row.Cells[0].OwningRow.Should().BeSameAs(row);
        row.Cells[0].RowIndex.Should().Be(1);
        row.Cells[0].DataGridView.Should().BeSameAs(dataGridView);
        row.Cells[0].OwningColumn.Should().BeSameAs(dataGridView.Columns[0]);
        row.HeaderCell.Should().NotBeSameAs(sharedHeader);
        row.HeaderCell.Tag.Should().Be("header");
        row.HeaderCell.OwningRow.Should().BeSameAs(row);
        row.HeaderCell.DataGridView.Should().BeSameAs(dataGridView);
        sharedHeader.OwningRow.Should().BeSameAs(shared);
        unsharedRows.Should().Equal(row);
        dataGridView.Rows.SharedRow(1).Should().BeSameAs(row);
        dataGridView.Rows.SharedRow(0).Should().BeSameAs(shared);
        dataGridView.Rows.SharedRow(2).Should().BeSameAs(shared);
        dataGridView.Rows.GetRowState(0).Should().NotHaveFlag(DataGridViewElementStates.Selected);
        dataGridView.Rows.GetRowState(2).Should().NotHaveFlag(DataGridViewElementStates.Selected);
        shared.Index.Should().Be(-1);

        // Reading an already unshared row returns the same instance without another notification.
        dataGridView.Rows[1].Should().BeSameAs(row);
        unsharedRows.Should().ContainSingle();
    }

    [WinFormsFact]
    public void DataGridViewRowCollection_UnsharedRowEdits_DoNotLeakToOtherSharedRows()
    {
        // Once a row is unshared, changing its style, height, tag or cell values must affect only
        // that row; the rows still sharing the original instance keep the template configuration.
        // The shared row already carries row and cell styles, so unsharing has to copy them rather
        // than hand the same style objects to the new row.
        using DataGridView dataGridView = new() { ColumnCount = 1, AllowUserToAddRows = false };
        dataGridView.RowTemplate.DefaultCellStyle.BackColor = Color.Green;
        dataGridView.Rows.Add(3);
        DataGridViewRow shared = dataGridView.Rows.SharedRow(0);
        shared.Cells[0].Style.ForeColor = Color.Yellow;
        int sharedHeight = shared.Height;

        DataGridViewRow row = dataGridView.Rows[1];
        row.DefaultCellStyle.Should().NotBeSameAs(shared.DefaultCellStyle);
        row.DefaultCellStyle.BackColor.Should().Be(Color.Green);
        row.Cells[0].Style.Should().NotBeSameAs(shared.Cells[0].Style);
        row.Cells[0].Style.ForeColor.Should().Be(Color.Yellow);

        row.DefaultCellStyle.BackColor = Color.Red;
        row.Height = sharedHeight + 10;
        row.Tag = "edited";
        row.Cells[0].Value = "value";
        row.Cells[0].Style.ForeColor = Color.Blue;

        shared.DefaultCellStyle.BackColor.Should().Be(Color.Green);
        shared.Height.Should().Be(sharedHeight);
        shared.Tag.Should().BeNull();
        shared.Cells[0].Style.ForeColor.Should().Be(Color.Yellow);
        dataGridView.Rows.SharedRow(0).Should().BeSameAs(shared);
        dataGridView.Rows.SharedRow(2).Should().BeSameAs(shared);

        // Check the shared cell's stored values before unsharing a neighbor, because cloning
        // a row discards cell values and would hide a leaked value.
        shared.Cells[0].GetValueInternal(0).Should().BeNull();
        shared.Cells[0].GetValueInternal(2).Should().BeNull();

        DataGridViewRow other = dataGridView.Rows[2];
        other.Cells[0].Value.Should().BeNull();
        other.Cells[0].Style.ForeColor.Should().Be(Color.Yellow);
        other.DefaultCellStyle.BackColor.Should().Be(Color.Green);
        other.Height.Should().Be(sharedHeight);
        other.Tag.Should().BeNull();
        dataGridView.Rows[1].Cells[0].Value.Should().Be("value");
    }

    [WinFormsFact]
    public void DataGridViewRowCollection_Indexer_LastSharedReference_IsReusedWithoutCloning()
    {
        // When only one index still references a shared row, unsharing it reuses that instance
        // instead of cloning it, while still assigning the index, restoring that index's
        // selection state and raising RowUnshared.
        using SelectableDataGridView dataGridView = new() { ColumnCount = 1, AllowUserToAddRows = false };
        dataGridView.Rows.Add(2);
        DataGridViewRow shared = dataGridView.Rows.SharedRow(0);
        DataGridViewRow first = dataGridView.Rows[0];
        first.Should().NotBeSameAs(shared);
        dataGridView.SelectRow(1);
        dataGridView.Rows.SharedRow(1).Should().BeSameAs(shared);

        List<DataGridViewRow> unsharedRows = [];
        dataGridView.RowUnshared += (sender, e) =>
        {
            // Subscribers must already see the assigned index and restored selection state.
            unsharedRows.Add(e.Row);
            e.Row.Index.Should().Be(1);
            e.Row.Selected.Should().BeTrue();
        };

        DataGridViewRow last = dataGridView.Rows[1];

        last.Should().BeSameAs(shared);
        last.Index.Should().Be(1);
        last.Selected.Should().BeTrue();
        unsharedRows.Should().Equal(last);
        first.Index.Should().Be(0);
        first.Selected.Should().BeFalse();
    }

    /// <summary>
    ///  Grid that can select a row by index without unsharing it, through the protected selection core.
    /// </summary>
    private class SelectableDataGridView : DataGridView
    {
        public void SelectRow(int rowIndex) => SetSelectedRowCore(rowIndex, selected: true);
    }
}
