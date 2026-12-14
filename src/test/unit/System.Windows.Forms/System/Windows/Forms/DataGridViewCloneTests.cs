// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

public class DataGridViewCloneTests
{
    [WinFormsFact]
    public void DataGridViewTextBoxCell_Clone_GridOwnedCell_KeepsConfigurationButNotOwnershipOrData()
    {
        // A cell cloned out of a live grid should carry its configuration, but must not inherit
        // the grid, row, column, selection or the stored value of the original cell.
        using DataGridView dataGridView = new() { ColumnCount = 1, AllowUserToAddRows = false };
        dataGridView.Rows.Add();
        var source = (DataGridViewTextBoxCell)dataGridView.Rows[0].Cells[0];
        source.Value = "data";
        source.MaxInputLength = 12;
        source.ReadOnly = true;
        source.Style.BackColor = Color.Red;
        source.ErrorText = "error";
        source.ToolTipText = "tip";
        source.Tag = "tag";
        source.Selected = true;

        using var clone = (DataGridViewTextBoxCell)source.Clone();

        clone.Should().BeOfType<DataGridViewTextBoxCell>();
        clone.DataGridView.Should().BeNull();
        clone.OwningRow.Should().BeNull();
        clone.OwningColumn.Should().BeNull();
        clone.RowIndex.Should().Be(-1);
        clone.ColumnIndex.Should().Be(-1);
        clone.Value.Should().BeNull();
        clone.Selected.Should().BeFalse();
        clone.ReadOnly.Should().BeTrue();
        clone.MaxInputLength.Should().Be(12);
        clone.ErrorText.Should().Be("error");
        clone.ToolTipText.Should().Be("tip");
        clone.Tag.Should().Be("tag");
        clone.Style.Should().NotBeSameAs(source.Style);
        clone.Style.BackColor.Should().Be(Color.Red);

        // Changing the clone's style must not leak back into the original cell.
        clone.Style.BackColor = Color.Blue;
        source.Style.BackColor.Should().Be(Color.Red);
        source.DataGridView.Should().BeSameAs(dataGridView);
        source.Selected.Should().BeTrue();
        source.Value.Should().Be("data");
    }

    [WinFormsFact]
    public void DataGridViewTextBoxColumn_Clone_CopiesMaxInputLengthIntoIndependentTemplate()
    {
        // The textbox column has no Clone override; its MaxInputLength lives on the cell template,
        // so the clone must get its own template that carries the same limit.
        using DataGridViewTextBoxColumn source = new() { MaxInputLength = 5 };

        using var clone = (DataGridViewTextBoxColumn)source.Clone();

        clone.MaxInputLength.Should().Be(5);
        clone.CellTemplate.Should().BeOfType<DataGridViewTextBoxCell>();
        clone.CellTemplate.Should().NotBeSameAs(source.CellTemplate);

        clone.MaxInputLength = 7;
        source.MaxInputLength.Should().Be(5);
    }

    [WinFormsFact]
    public void DataGridViewCheckBoxCell_Clone_CopiesCheckStateMapping()
    {
        // A cloned checkbox cell must keep the same three-state and value mapping so cloned
        // templates interpret stored values exactly like the original.
        using DataGridViewCheckBoxCell source = new()
        {
            ValueType = typeof(string),
            ThreeState = true,
            TrueValue = "Y",
            FalseValue = "N",
            IndeterminateValue = "?",
            FlatStyle = FlatStyle.Popup
        };

        using var clone = (DataGridViewCheckBoxCell)source.Clone();

        clone.Should().NotBeSameAs(source);
        clone.ThreeState.Should().BeTrue();
        clone.TrueValue.Should().Be("Y");
        clone.FalseValue.Should().Be("N");
        clone.IndeterminateValue.Should().Be("?");
        clone.FlatStyle.Should().Be(FlatStyle.Popup);
        clone.ValueType.Should().Be(typeof(string));
    }

    [WinFormsFact]
    public void DataGridViewCheckBoxColumn_Clone_GridOwnedColumn_KeepsConfigurationButNotGridAssociation()
    {
        // A column cloned from a grid should be a detached copy: same configuration, deep-copied
        // template, header cell and default style, but no grid, index, display index or selection.
        using DataGridView dataGridView = new() { SelectionMode = DataGridViewSelectionMode.ColumnHeaderSelect };
        dataGridView.Columns.Add(new DataGridViewTextBoxColumn { SortMode = DataGridViewColumnSortMode.NotSortable });
        DataGridViewCheckBoxColumn source = new()
        {
            Name = "Done",
            HeaderText = "Done?",
            DataPropertyName = "IsDone",
            ThreeState = true,
            TrueValue = "Y",
            FalseValue = "N",
            IndeterminateValue = "?",
            FlatStyle = FlatStyle.Popup,
            Width = 80,
            MinimumWidth = 20,
            FillWeight = 50,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            SortMode = DataGridViewColumnSortMode.Programmatic,
            ReadOnly = true,
            Resizable = DataGridViewTriState.False,
            DividerWidth = 2,
            ToolTipText = "tip",
            Tag = "tag"
        };
        source.DefaultCellStyle.BackColor = Color.Red;
        source.HeaderCell.Tag = "header";
        dataGridView.Columns.Add(source);
        source.Selected = true;

        using var clone = (DataGridViewCheckBoxColumn)source.Clone();

        clone.Should().BeOfType<DataGridViewCheckBoxColumn>();
        clone.DataGridView.Should().BeNull();
        clone.Index.Should().Be(-1);
        clone.DisplayIndex.Should().Be(-1);
        clone.Selected.Should().BeFalse();
        clone.Name.Should().Be("Done");
        clone.HeaderText.Should().Be("Done?");
        clone.DataPropertyName.Should().Be("IsDone");
        clone.ThreeState.Should().BeTrue();
        clone.TrueValue.Should().Be("Y");
        clone.FalseValue.Should().Be("N");
        clone.IndeterminateValue.Should().Be("?");
        clone.FlatStyle.Should().Be(FlatStyle.Popup);
        clone.Width.Should().Be(80);
        clone.MinimumWidth.Should().Be(20);
        clone.FillWeight.Should().Be(50);
        clone.AutoSizeMode.Should().Be(DataGridViewAutoSizeColumnMode.None);
        clone.SortMode.Should().Be(DataGridViewColumnSortMode.Programmatic);
        clone.ReadOnly.Should().BeTrue();
        clone.Resizable.Should().Be(DataGridViewTriState.False);
        clone.DividerWidth.Should().Be(2);
        clone.ToolTipText.Should().Be("tip");
        clone.Tag.Should().Be("tag");
        clone.DefaultCellStyle.Should().NotBeSameAs(source.DefaultCellStyle);
        clone.DefaultCellStyle.BackColor.Should().Be(Color.Red);
        clone.CellTemplate.Should().NotBeSameAs(source.CellTemplate);
        clone.HeaderCell.Should().NotBeSameAs(source.HeaderCell);
        clone.HeaderCell.Tag.Should().Be("header");
        clone.HeaderCell.OwningColumn.Should().BeSameAs(clone);
        clone.HeaderCell.DataGridView.Should().BeNull();

        // The original stays attached to its grid and keeps its selection.
        source.DataGridView.Should().BeSameAs(dataGridView);
        source.Index.Should().Be(1);
        source.Selected.Should().BeTrue();
    }

    [WinFormsFact]
    public void DataGridViewComboBoxCell_Clone_CopiesItemsIntoIndependentCollection()
    {
        // Items of an unbound combo-box cell are copied, so adding to the clone's list must not
        // change the original template's list.
        using DataGridViewComboBoxCell source = new();
        source.Items.AddRange("a", "b");

        using var clone = (DataGridViewComboBoxCell)source.Clone();
        clone.Items.Add("c");

        clone.Items.Cast<object>().Should().Equal("a", "b", "c");
        source.Items.Cast<object>().Should().Equal("a", "b");
    }

    [WinFormsFact]
    public void DataGridViewColumnHeaderCell_Clone_GridOwnedHeader_KeepsValueButNotOwningColumn()
    {
        // A column header cell cloned from a grid keeps its caption but is not attached to the
        // original column or grid.
        using DataGridView dataGridView = new() { ColumnCount = 1 };
        DataGridViewColumnHeaderCell source = dataGridView.Columns[0].HeaderCell;
        source.Value = "Header";

        using var clone = (DataGridViewColumnHeaderCell)source.Clone();

        clone.Should().BeOfType<DataGridViewColumnHeaderCell>();
        clone.Value.Should().Be("Header");
        clone.OwningColumn.Should().BeNull();
        clone.DataGridView.Should().BeNull();
        source.OwningColumn.Should().BeSameAs(dataGridView.Columns[0]);
    }

    [WinFormsFact]
    public void DataGridViewRowHeaderCell_Clone_GridOwnedHeader_KeepsValueButNotOwningRow()
    {
        // A row header cell cloned from a grid keeps its caption but is not attached to the
        // original row or grid.
        using DataGridView dataGridView = new() { ColumnCount = 1, AllowUserToAddRows = false };
        dataGridView.Rows.Add();
        DataGridViewRowHeaderCell source = dataGridView.Rows[0].HeaderCell;
        source.Value = "1";

        using var clone = (DataGridViewRowHeaderCell)source.Clone();

        clone.Should().BeOfType<DataGridViewRowHeaderCell>();
        clone.Value.Should().Be("1");
        clone.OwningRow.Should().BeNull();
        clone.DataGridView.Should().BeNull();
        source.OwningRow.Should().BeSameAs(dataGridView.Rows[0]);
    }

    [WinFormsFact]
    public void DataGridViewRow_Clone_GridOwnedRow_ClonesCellsWithoutGridAssociationOrValues()
    {
        // Cloning a grid row produces fresh cells owned by the cloned row; they keep their style
        // but neither the grid association nor the original row's values.
        using DataGridView dataGridView = new() { ColumnCount = 2, AllowUserToAddRows = false };
        dataGridView.Rows.Add("a", "b");
        DataGridViewRow source = dataGridView.Rows[0];
        source.Cells[1].Style.ForeColor = Color.Blue;

        using var clone = (DataGridViewRow)source.Clone();

        clone.Index.Should().Be(-1);
        clone.DataGridView.Should().BeNull();
        clone.Cells.Count.Should().Be(2);
        for (int i = 0; i < clone.Cells.Count; i++)
        {
            DataGridViewCell cell = clone.Cells[i];
            cell.Should().NotBeSameAs(source.Cells[i]);
            cell.OwningRow.Should().BeSameAs(clone);
            cell.DataGridView.Should().BeNull();
            cell.OwningColumn.Should().BeNull();
            cell.Value.Should().BeNull();
        }

        clone.Cells[1].Style.ForeColor.Should().Be(Color.Blue);
        source.Cells[0].Value.Should().Be("a");
        source.Cells[1].Value.Should().Be("b");
    }

    [WinFormsFact]
    public void DataGridViewColumn_Clone_SubclassOverridingClone_RetainsCustomColumnAndTemplateProperties()
    {
        // A subclass that follows the Clone pattern (call base.Clone, then copy its own state)
        // keeps its custom properties, and the column clone also clones its custom cell template.
        using PriorityColumn source = new() { Priority = 3, HeaderText = "Task" };
        var sourceTemplate = (CategoryTextBoxCell)source.CellTemplate!;
        sourceTemplate.Category = "work";
        sourceTemplate.MaxInputLength = 9;

        using var clone = (PriorityColumn)source.Clone();

        clone.Priority.Should().Be(3);
        clone.HeaderText.Should().Be("Task");
        var cloneTemplate = clone.CellTemplate.Should().BeOfType<CategoryTextBoxCell>().Subject;
        cloneTemplate.Should().NotBeSameAs(sourceTemplate);
        cloneTemplate.Category.Should().Be("work");
        cloneTemplate.MaxInputLength.Should().Be(9);

        cloneTemplate.Category = "home";
        sourceTemplate.Category.Should().Be("work");
    }

    [WinFormsFact]
    public void DataGridViewCell_Clone_SubclassWithoutCloneOverride_CreatesSubclassButResetsCustomProperty()
    {
        // The base Clone creates the runtime subclass type and copies base configuration, but it
        // cannot know about subclass state; that is why subclasses must override Clone.
        using UntrackedTextBoxCell source = new() { Category = "work", MaxInputLength = 9 };

        using var clone = (UntrackedTextBoxCell)source.Clone();

        clone.Should().BeOfType<UntrackedTextBoxCell>();
        clone.MaxInputLength.Should().Be(9);
        clone.Category.Should().BeNull();
    }

    /// <summary>
    ///  Textbox cell that adds a custom property and copies it in <see cref="Clone"/>.
    /// </summary>
    private class CategoryTextBoxCell : DataGridViewTextBoxCell
    {
        public string? Category { get; set; }

        public override object Clone()
        {
            var clone = (CategoryTextBoxCell)base.Clone();
            clone.Category = Category;

            return clone;
        }
    }

    /// <summary>
    ///  Textbox cell that adds a custom property but does not override <see cref="DataGridViewCell.Clone"/>.
    /// </summary>
    private class UntrackedTextBoxCell : DataGridViewTextBoxCell
    {
        public string? Category { get; set; }
    }

    /// <summary>
    ///  Column with a custom property and a custom cell template that copies its state in <see cref="Clone"/>.
    /// </summary>
    private class PriorityColumn : DataGridViewColumn
    {
        public PriorityColumn()
            : base(new CategoryTextBoxCell())
        {
        }

        public int Priority { get; set; }

        public override object Clone()
        {
            var clone = (PriorityColumn)base.Clone();
            clone.Priority = Priority;

            return clone;
        }
    }
}
