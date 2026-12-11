// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;

namespace System.Windows.Forms.Tests;

public class DataGridViewComboBoxCellEditingTests
{
    private sealed class Option
    {
        public Option(int id, string name)
        {
            Id = id;
            Name = name;
        }

        public int Id { get; }

        public string Name { get; }
    }

    private sealed class DerivedComboBoxCell : DataGridViewComboBoxCell
    {
    }

    private static List<Option> CreateOptions() => [new(1, "Alpha"), new(2, "Beta"), new(3, "Gamma")];

    private static DataGridView CreateGrid(DataGridViewComboBoxColumn column, int rowCount, List<DataGridViewDataErrorEventArgs> errors)
    {
        DataGridView dataGridView = new()
        {
            AllowUserToAddRows = false,
            BindingContext = new BindingContext()
        };

        dataGridView.DataError += (sender, e) => errors.Add(e);
        dataGridView.Columns.Add(column);
        if (rowCount > 0)
        {
            dataGridView.Rows.Add(rowCount);
        }

        return dataGridView;
    }

    private static DataGridViewComboBoxColumn CreateBoundColumn(List<Option> options) => new()
    {
        DataSource = options,
        DisplayMember = nameof(Option.Name),
        ValueMember = nameof(Option.Id)
    };

    [WinFormsFact]
    public void FormattedValue_ValueInItems_ReturnsValueWithoutDataError()
    {
        // A value that is one of the Items is an allowed value and is displayed as-is.
        List<DataGridViewDataErrorEventArgs> errors = [];
        DataGridViewComboBoxColumn column = new();
        column.Items.AddRange("Red", "Green");
        using DataGridView dataGridView = CreateGrid(column, 1, errors);
        DataGridViewCell cell = dataGridView.Rows[0].Cells[0];

        cell.Value = "Green";

        cell.FormattedValue.Should().Be("Green");
        errors.Should().BeEmpty();
    }

    [WinFormsFact]
    public void FormattedValue_ValueNotInItems_RaisesDataErrorAndFallsBackToFirstItem()
    {
        // A value outside of Items is rejected through DataError and the first item is displayed instead.
        List<DataGridViewDataErrorEventArgs> errors = [];
        DataGridViewComboBoxColumn column = new();
        column.Items.AddRange("Red", "Green");
        using DataGridView dataGridView = CreateGrid(column, 2, errors);
        DataGridViewCell cell = dataGridView.Rows[1].Cells[0];

        cell.Value = "Blue";

        cell.FormattedValue.Should().Be("Red");
        errors.Should().ContainSingle();
        errors[0].Exception.Should().BeOfType<ArgumentException>();
        errors[0].ColumnIndex.Should().Be(0);
        errors[0].RowIndex.Should().Be(1);
        errors[0].Context.Should().Be(DataGridViewDataErrorContexts.Formatting);
    }

    [WinFormsFact]
    public void FormattedValue_ValueNotInEmptyItems_RaisesDataErrorAndReturnsEmptyString()
    {
        // With no allowed values at all, any non-empty value is invalid and nothing is displayed.
        List<DataGridViewDataErrorEventArgs> errors = [];
        using DataGridView dataGridView = CreateGrid(new DataGridViewComboBoxColumn(), 1, errors);
        DataGridViewCell cell = dataGridView.Rows[0].Cells[0];

        cell.Value = "Blue";

        cell.FormattedValue.Should().Be(string.Empty);
        errors.Should().ContainSingle().Which.Exception.Should().BeOfType<ArgumentException>();
    }

    [WinFormsFact]
    public void FormattedValue_EmptyStringNotInItems_DoesNotRaiseDataError()
    {
        // An empty string means "no selection" and is not reported as an invalid value.
        List<DataGridViewDataErrorEventArgs> errors = [];
        DataGridViewComboBoxColumn column = new();
        column.Items.Add("Red");
        using DataGridView dataGridView = CreateGrid(column, 1, errors);
        DataGridViewCell cell = dataGridView.Rows[0].Cells[0];

        cell.Value = string.Empty;

        cell.FormattedValue.Should().Be(string.Empty);
        errors.Should().BeEmpty();
    }

    [WinFormsFact]
    public void FormattedValue_ValueNotInItems_DataErrorRequestsThrow_ThrowsReportedException()
    {
        // A DataError handler that asks to throw makes the invalid-value exception escape to the caller.
        List<DataGridViewDataErrorEventArgs> errors = [];
        DataGridViewComboBoxColumn column = new();
        column.Items.Add("Red");
        using DataGridView dataGridView = CreateGrid(column, 1, errors);
        dataGridView.DataError += (sender, e) => e.ThrowException = true;
        DataGridViewCell cell = dataGridView.Rows[0].Cells[0];
        cell.Value = "Blue";

        Action action = () => _ = cell.FormattedValue;

        ArgumentException exception = action.Should().Throw<ArgumentException>().Which;
        errors.Should().ContainSingle().Which.Exception.Should().BeSameAs(exception);
    }

    [WinFormsFact]
    public void Items_WithDataSourceInGrid_ReflectsDataSourceItems()
    {
        // When bound, the allowed values come from the data source rather than a manually filled Items list.
        List<DataGridViewDataErrorEventArgs> errors = [];
        List<Option> options = CreateOptions();
        using DataGridView dataGridView = CreateGrid(CreateBoundColumn(options), 1, errors);
        DataGridViewComboBoxCell cell = (DataGridViewComboBoxCell)dataGridView.Rows[0].Cells[0];

        cell.Items.Cast<object>().Should().Equal(options);
        errors.Should().BeEmpty();
    }

    [WinFormsFact]
    public void Items_Modify_WithDataSource_ThrowsArgumentException()
    {
        // A data source locks the Items collection, so manual edits are rejected on both cell and column.
        using DataGridViewComboBoxCell cell = new() { DataSource = CreateOptions() };
        using DataGridViewComboBoxColumn column = new() { DataSource = CreateOptions() };

        ((Action)(() => cell.Items.Add("Extra"))).Should().Throw<ArgumentException>();
        ((Action)(() => cell.Items.AddRange("Extra"))).Should().Throw<ArgumentException>();
        ((Action)(() => cell.Items.Insert(0, "Extra"))).Should().Throw<ArgumentException>();
        ((Action)(() => column.Items.Add("Extra"))).Should().Throw<ArgumentException>();
        column.Items.Count.Should().Be(0);
    }

    [WinFormsFact]
    public void Items_ReplaceRemoveOrClear_WithPopulatedDataSource_ThrowsAndKeepsItems()
    {
        // Items filled from a data source cannot be replaced, removed or cleared by hand.
        List<DataGridViewDataErrorEventArgs> errors = [];
        List<Option> options = CreateOptions();
        using DataGridView dataGridView = CreateGrid(CreateBoundColumn(options), 1, errors);
        DataGridViewComboBoxCell cell = (DataGridViewComboBoxCell)dataGridView.Rows[0].Cells[0];
        cell.Items.Count.Should().Be(3);

        ((Action)(() => cell.Items[0] = "Extra")).Should().Throw<ArgumentException>();
        ((Action)(() => cell.Items.Remove(options[1]))).Should().Throw<ArgumentException>();
        ((Action)(() => cell.Items.RemoveAt(0))).Should().Throw<ArgumentException>();
        ((Action)(() => cell.Items.Clear())).Should().Throw<ArgumentException>();

        cell.Items.Cast<object>().Should().Equal(options);
    }

    [WinFormsFact]
    public void ValueType_WithValueMemberInGrid_ReturnsBoundPropertyType()
    {
        // The value type of a bound cell is the type of the ValueMember property.
        List<DataGridViewDataErrorEventArgs> errors = [];
        using DataGridView dataGridView = CreateGrid(CreateBoundColumn(CreateOptions()), 1, errors);

        dataGridView.Rows[0].Cells[0].ValueType.Should().Be(typeof(int));
    }

    [WinFormsFact]
    public void ValueType_WithOnlyDisplayMemberInGrid_ReturnsDisplayPropertyType()
    {
        // Without a ValueMember, the DisplayMember property defines both the value and the display.
        List<DataGridViewDataErrorEventArgs> errors = [];
        DataGridViewComboBoxColumn column = new() { DataSource = CreateOptions(), DisplayMember = nameof(Option.Name) };
        using DataGridView dataGridView = CreateGrid(column, 1, errors);
        DataGridViewCell cell = dataGridView.Rows[0].Cells[0];

        cell.ValueType.Should().Be(typeof(string));
        cell.Value = "Gamma";
        cell.FormattedValue.Should().Be("Gamma");
        errors.Should().BeEmpty();
    }

    [WinFormsFact]
    public void FormattedValue_ValueMemberValue_ReturnsDisplayMemberText()
    {
        // A stored ValueMember value is shown using the matching item's DisplayMember text.
        List<DataGridViewDataErrorEventArgs> errors = [];
        using DataGridView dataGridView = CreateGrid(CreateBoundColumn(CreateOptions()), 1, errors);
        DataGridViewCell cell = dataGridView.Rows[0].Cells[0];

        cell.Value = 2;

        cell.FormattedValue.Should().Be("Beta");
        errors.Should().BeEmpty();
    }

    [WinFormsFact]
    public void FormattedValue_ValueNotInDataSource_RaisesArgumentExceptionDataError()
    {
        // A value of the right type that matches no bound item is reported as an invalid value.
        List<DataGridViewDataErrorEventArgs> errors = [];
        using DataGridView dataGridView = CreateGrid(CreateBoundColumn(CreateOptions()), 1, errors);
        DataGridViewCell cell = dataGridView.Rows[0].Cells[0];

        cell.Value = 42;
        _ = cell.FormattedValue;

        errors.Should().ContainSingle();
        errors[0].Exception.Should().BeOfType<ArgumentException>();
        errors[0].RowIndex.Should().Be(0);
        errors[0].ColumnIndex.Should().Be(0);
        errors[0].Context.Should().Be(DataGridViewDataErrorContexts.Formatting);
    }

    [WinFormsFact]
    public void FormattedValue_ValueOfWrongType_RaisesFormatExceptionDataError()
    {
        // A value whose type does not match the ValueMember property type is reported as a format error.
        List<DataGridViewDataErrorEventArgs> errors = [];
        using DataGridView dataGridView = CreateGrid(CreateBoundColumn(CreateOptions()), 1, errors);
        DataGridViewCell cell = dataGridView.Rows[0].Cells[0];

        cell.Value = "Beta";
        _ = cell.FormattedValue;

        errors.Should().ContainSingle().Which.Exception.Should().BeOfType<FormatException>();
    }

    [WinFormsFact]
    public void FormattedValue_DBNullWithDataSource_DoesNotRaiseDataError()
    {
        // DBNull represents a missing value in bound data and is not treated as an invalid selection.
        List<DataGridViewDataErrorEventArgs> errors = [];
        using DataGridView dataGridView = CreateGrid(CreateBoundColumn(CreateOptions()), 1, errors);
        DataGridViewCell cell = dataGridView.Rows[0].Cells[0];

        cell.Value = DBNull.Value;
        _ = cell.FormattedValue;

        errors.Should().BeEmpty();
    }

    [WinFormsFact]
    public void ParseFormattedValue_DisplayText_ReturnsValueMemberValue()
    {
        // Text chosen in the editor is translated back into the matching item's ValueMember value.
        List<DataGridViewDataErrorEventArgs> errors = [];
        using DataGridView dataGridView = CreateGrid(CreateBoundColumn(CreateOptions()), 1, errors);
        DataGridViewCell cell = dataGridView.Rows[0].Cells[0];

        object? value = cell.ParseFormattedValue("Gamma", cell.InheritedStyle, null, null);

        value.Should().Be(3);
    }

    [WinFormsFact]
    public void ParseFormattedValue_UnknownDisplayText_ThrowsFormatException()
    {
        // Text that matches no bound item cannot be committed as a cell value.
        List<DataGridViewDataErrorEventArgs> errors = [];
        using DataGridView dataGridView = CreateGrid(CreateBoundColumn(CreateOptions()), 1, errors);
        DataGridViewCell cell = dataGridView.Rows[0].Cells[0];

        Action action = () => cell.ParseFormattedValue("Delta", cell.InheritedStyle, null, null);

        action.Should().Throw<FormatException>();
    }

    [WinFormsTheory]
    [InlineData(nameof(DataGridViewComboBoxCell.DisplayMember))]
    [InlineData(nameof(DataGridViewComboBoxCell.ValueMember))]
    public void Member_SetUnknownPropertyInGrid_ThrowsArgumentException(string memberName)
    {
        // Once bound in a grid, DisplayMember and ValueMember must name real properties of the data items.
        List<DataGridViewDataErrorEventArgs> errors = [];
        using DataGridView dataGridView = CreateGrid(CreateBoundColumn(CreateOptions()), 1, errors);
        DataGridViewComboBoxCell cell = (DataGridViewComboBoxCell)dataGridView.Rows[0].Cells[0];

        Action action = memberName == nameof(DataGridViewComboBoxCell.DisplayMember)
            ? () => cell.DisplayMember = "Missing"
            : () => cell.ValueMember = "Missing";

        action.Should().Throw<ArgumentException>().WithMessage("*Missing*");
    }

    [WinFormsFact]
    public void DataSource_ChangedOnColumnInGrid_ReplacesExistingCellItems()
    {
        // Rebinding the column replaces the allowed values of cells that already exist.
        List<DataGridViewDataErrorEventArgs> errors = [];
        DataGridViewComboBoxColumn column = CreateBoundColumn(CreateOptions());
        using DataGridView dataGridView = CreateGrid(column, 1, errors);
        DataGridViewComboBoxCell cell = (DataGridViewComboBoxCell)dataGridView.Rows[0].Cells[0];
        cell.Items.Count.Should().Be(3);

        List<Option> replacement = [new(7, "Seven")];
        column.DataSource = replacement;

        cell.DataSource.Should().BeSameAs(replacement);
        cell.Items.Cast<object>().Should().Equal(replacement);
        cell.Value = 7;
        cell.FormattedValue.Should().Be("Seven");
        errors.Should().BeEmpty();
    }

    [WinFormsFact]
    public void DisplayStyle_Default_IsDropDownButton()
    {
        // A standalone cell shows a drop-down button by default.
        using DataGridViewComboBoxCell cell = new();

        cell.DisplayStyle.Should().Be(DataGridViewComboBoxDisplayStyle.DropDownButton);
    }

    [WinFormsTheory]
    [InlineData(DataGridViewComboBoxDisplayStyle.ComboBox)]
    [InlineData(DataGridViewComboBoxDisplayStyle.DropDownButton)]
    [InlineData(DataGridViewComboBoxDisplayStyle.Nothing)]
    public void DisplayStyle_SetValidValue_ChangesValue(DataGridViewComboBoxDisplayStyle style)
    {
        // Every defined display style can be applied directly to a cell.
        using DataGridViewComboBoxCell cell = new();

        cell.DisplayStyle = style;

        cell.DisplayStyle.Should().Be(style);
    }

    [WinFormsTheory]
    [InlineData((DataGridViewComboBoxDisplayStyle)(-1))]
    [InlineData((DataGridViewComboBoxDisplayStyle)3)]
    public void DisplayStyle_SetUndefinedValue_ThrowsAndKeepsValue(DataGridViewComboBoxDisplayStyle style)
    {
        // Undefined display styles are rejected on the cell and through the column, leaving existing values intact.
        using DataGridViewComboBoxCell cell = new() { DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox };
        using DataGridViewComboBoxColumn column = new() { DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing };

        ((Action)(() => cell.DisplayStyle = style)).Should().Throw<InvalidEnumArgumentException>();
        ((Action)(() => column.DisplayStyle = style)).Should().Throw<InvalidEnumArgumentException>();
        cell.DisplayStyle.Should().Be(DataGridViewComboBoxDisplayStyle.ComboBox);
        column.DisplayStyle.Should().Be(DataGridViewComboBoxDisplayStyle.Nothing);
    }

    [WinFormsTheory]
    [InlineData((FlatStyle)(-1))]
    [InlineData((FlatStyle)4)]
    public void FlatStyle_SetUndefinedValue_ThrowsAndKeepsValue(FlatStyle style)
    {
        // Undefined flat styles are rejected on the cell and through the column, leaving existing values intact.
        using DataGridViewComboBoxCell cell = new() { FlatStyle = FlatStyle.Popup };
        using DataGridViewComboBoxColumn column = new() { FlatStyle = FlatStyle.Flat };

        ((Action)(() => cell.FlatStyle = style)).Should().Throw<InvalidEnumArgumentException>();
        ((Action)(() => column.FlatStyle = style)).Should().Throw<InvalidEnumArgumentException>();
        cell.FlatStyle.Should().Be(FlatStyle.Popup);
        column.FlatStyle.Should().Be(FlatStyle.Flat);
    }

    [WinFormsFact]
    public void DisplayStyleForCurrentCellOnly_SetOnCell_ChangesValue()
    {
        // A cell can limit its display style to when it is the current cell, and the setting can be reverted.
        using DataGridViewComboBoxCell cell = new();

        cell.DisplayStyleForCurrentCellOnly = true;
        cell.DisplayStyleForCurrentCellOnly.Should().BeTrue();

        cell.DisplayStyleForCurrentCellOnly = false;
        cell.DisplayStyleForCurrentCellOnly.Should().BeFalse();
    }

    [WinFormsFact]
    public void DisplayAndFlatStyle_SetOnSingleCellInGrid_OverridesOnlyThatCellUntilColumnIsSet()
    {
        // A per-cell style overrides only that cell; setting the column style afterwards reapplies it to every cell.
        List<DataGridViewDataErrorEventArgs> errors = [];
        DataGridViewComboBoxColumn column = new();
        using DataGridView dataGridView = CreateGrid(column, 2, errors);
        DataGridViewComboBoxCell first = (DataGridViewComboBoxCell)dataGridView.Rows[0].Cells[0];
        DataGridViewComboBoxCell second = (DataGridViewComboBoxCell)dataGridView.Rows[1].Cells[0];

        first.DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing;
        first.FlatStyle = FlatStyle.Popup;

        first.DisplayStyle.Should().Be(DataGridViewComboBoxDisplayStyle.Nothing);
        first.FlatStyle.Should().Be(FlatStyle.Popup);
        second.DisplayStyle.Should().Be(DataGridViewComboBoxDisplayStyle.DropDownButton);
        second.FlatStyle.Should().Be(FlatStyle.Standard);
        column.DisplayStyle.Should().Be(DataGridViewComboBoxDisplayStyle.DropDownButton);
        column.FlatStyle.Should().Be(FlatStyle.Standard);

        column.DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox;
        column.FlatStyle = FlatStyle.Flat;

        first.DisplayStyle.Should().Be(DataGridViewComboBoxDisplayStyle.ComboBox);
        second.DisplayStyle.Should().Be(DataGridViewComboBoxDisplayStyle.ComboBox);
        first.FlatStyle.Should().Be(FlatStyle.Flat);
        second.FlatStyle.Should().Be(FlatStyle.Flat);
    }

    [WinFormsFact]
    public void Clone_WithItems_CopiesPropertiesAndItemsIntoIndependentCollection()
    {
        // Cloning copies every combo-box setting and gives the clone its own copy of the Items.
        using DataGridViewComboBoxCell cell = new()
        {
            AutoComplete = false,
            DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing,
            DisplayStyleForCurrentCellOnly = true,
            DropDownWidth = 40,
            FlatStyle = FlatStyle.Popup,
            MaxDropDownItems = 20,
            DisplayMember = "Name",
            ValueMember = "Id"
        };
        cell.Items.AddRange("B", "A");
        cell.Sorted = true;

        using DataGridViewComboBoxCell clone = (DataGridViewComboBoxCell)cell.Clone();

        clone.Should().NotBeSameAs(cell);
        clone.AutoComplete.Should().BeFalse();
        clone.DisplayStyle.Should().Be(DataGridViewComboBoxDisplayStyle.Nothing);
        clone.DisplayStyleForCurrentCellOnly.Should().BeTrue();
        clone.DropDownWidth.Should().Be(40);
        clone.FlatStyle.Should().Be(FlatStyle.Popup);
        clone.MaxDropDownItems.Should().Be(20);
        clone.DisplayMember.Should().Be("Name");
        clone.ValueMember.Should().Be("Id");
        clone.Sorted.Should().BeTrue();
        clone.DataSource.Should().BeNull();
        clone.Items.Should().NotBeSameAs(cell.Items);
        clone.Items.Cast<object>().Should().Equal("A", "B");

        clone.Items.Add("C");
        cell.Items.Count.Should().Be(2);
    }

    [WinFormsFact]
    public void Clone_WithDataSource_SharesDataSourceAndMembers()
    {
        // A bound cell's clone points at the same data source instead of copying its items.
        List<Option> options = CreateOptions();
        using DataGridViewComboBoxCell cell = new()
        {
            DataSource = options,
            DisplayMember = nameof(Option.Name),
            ValueMember = nameof(Option.Id)
        };

        using DataGridViewComboBoxCell clone = (DataGridViewComboBoxCell)cell.Clone();

        clone.DataSource.Should().BeSameAs(options);
        clone.DisplayMember.Should().Be(nameof(Option.Name));
        clone.ValueMember.Should().Be(nameof(Option.Id));
        ((Action)(() => clone.Items.Add("Extra"))).Should().Throw<ArgumentException>();
    }

    [WinFormsFact]
    public void Clone_DerivedCell_ReturnsDerivedTypeWithCopiedSettings()
    {
        // Cloning a derived combo-box cell keeps its concrete type along with its settings.
        using DerivedComboBoxCell cell = new() { FlatStyle = FlatStyle.Flat };
        cell.Items.Add("X");

        using DataGridViewComboBoxCell clone = (DataGridViewComboBoxCell)cell.Clone();

        clone.Should().BeOfType<DerivedComboBoxCell>();
        clone.FlatStyle.Should().Be(FlatStyle.Flat);
        clone.Items.Cast<object>().Should().Equal("X");
    }

    [WinFormsFact]
    public void ColumnItems_ChangedInGrid_PropagatesToExistingCellsAsIndependentCopies()
    {
        // Editing the column's Items updates the allowed values of every existing cell, each with its own collection.
        List<DataGridViewDataErrorEventArgs> errors = [];
        DataGridViewComboBoxColumn column = new();
        column.Items.Add("Red");
        using DataGridView dataGridView = CreateGrid(column, 2, errors);
        DataGridViewComboBoxCell first = (DataGridViewComboBoxCell)dataGridView.Rows[0].Cells[0];
        dataGridView.Rows.SharedRow(1).Index.Should().Be(-1);

        column.Items.Add("Green");

        DataGridViewRow sharedRow = dataGridView.Rows.SharedRow(1);
        DataGridViewComboBoxCell sharedCell = (DataGridViewComboBoxCell)sharedRow.Cells[0];
        sharedRow.Index.Should().Be(-1);
        first.Items.Cast<object>().Should().Equal("Red", "Green");
        sharedCell.Items.Cast<object>().Should().Equal("Red", "Green");
        first.Items.Should().NotBeSameAs(sharedCell.Items);
        first.Items.Should().NotBeSameAs(column.Items);

        column.Items.Remove("Red");

        first.Items.Cast<object>().Should().Equal("Green");
        sharedCell.Items.Cast<object>().Should().Equal("Green");
        dataGridView.Rows.SharedRow(1).Index.Should().Be(-1);

        DataGridViewComboBoxCell second = (DataGridViewComboBoxCell)dataGridView.Rows[1].Cells[0];
        second.Value = "Red";
        second.FormattedValue.Should().Be("Green");
        errors.Should().ContainSingle().Which.RowIndex.Should().Be(1);
    }

    [WinFormsFact]
    public void Rows_AddedAfterTemplateReplaced_CloneNewTemplateOnly()
    {
        // New rows are cloned from the current template, while cells created from the previous template keep their settings.
        List<DataGridViewDataErrorEventArgs> errors = [];
        DataGridViewComboBoxColumn column = new();
        using DataGridView dataGridView = CreateGrid(column, 1, errors);
        DataGridViewComboBoxCell existingCell = (DataGridViewComboBoxCell)dataGridView.Rows[0].Cells[0];
        DataGridViewComboBoxCell template = new()
        {
            FlatStyle = FlatStyle.Popup,
            DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox
        };
        template.Items.AddRange("One", "Two");

        column.CellTemplate = template;
        int newRowIndex = dataGridView.Rows.Add();
        DataGridViewComboBoxCell newCell = (DataGridViewComboBoxCell)dataGridView.Rows[newRowIndex].Cells[0];

        newCell.Should().NotBeSameAs(template);
        newCell.Items.Should().NotBeSameAs(template.Items);
        newCell.Items.Cast<object>().Should().Equal("One", "Two");
        newCell.FlatStyle.Should().Be(FlatStyle.Popup);
        newCell.DisplayStyle.Should().Be(DataGridViewComboBoxDisplayStyle.ComboBox);
        dataGridView.Rows[0].Cells[0].Should().BeSameAs(existingCell);
        existingCell.Items.Count.Should().Be(0);
        existingCell.FlatStyle.Should().Be(FlatStyle.Standard);
        existingCell.DisplayStyle.Should().Be(DataGridViewComboBoxDisplayStyle.DropDownButton);
    }

    [WinFormsFact]
    public void CellTemplate_SetNonComboBoxCell_ThrowsInvalidCastException()
    {
        // Only combo-box cells may serve as the template of a combo-box column.
        using DataGridViewComboBoxColumn column = new();
        DataGridViewCell originalTemplate = column.CellTemplate!;
        using DataGridViewTextBoxCell textBoxCell = new();

        Action action = () => column.CellTemplate = textBoxCell;

        action.Should().Throw<InvalidCastException>();
        column.CellTemplate.Should().BeSameAs(originalTemplate);
    }

    [WinFormsFact]
    public void CellTemplate_Replaced_ColumnUsesNewTemplateAndPropagatesItemsChanges()
    {
        // Replacing the template switches column properties to it, and its Items edits still reach existing cells.
        List<DataGridViewDataErrorEventArgs> errors = [];
        DataGridViewComboBoxColumn column = new();
        using DataGridView dataGridView = CreateGrid(column, 1, errors);
        DataGridViewComboBoxCell template = new() { FlatStyle = FlatStyle.System, MaxDropDownItems = 3 };

        column.CellTemplate = template;

        template.TemplateComboBoxColumn.Should().BeSameAs(column);
        column.FlatStyle.Should().Be(FlatStyle.System);
        column.MaxDropDownItems.Should().Be(3);
        column.Items.Should().BeSameAs(template.Items);

        template.Items.Add("Z");

        ((DataGridViewComboBoxCell)dataGridView.Rows[0].Cells[0]).Items.Cast<object>().Should().Equal("Z");
    }
}
