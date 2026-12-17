// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Reflection;

namespace System.Windows.Forms.Tests;

public class DataGridViewDataErrorTests
{
    // Scenario: when committing typed text fails to parse, DataError reports the converter's original exception, the
    // edited cell and the Parsing and Commit context, and cancels by default; when the handler asks to rethrow,
    // EndEdit or CommitEdit propagates that exception instead of swallowing it, and the stored value is unchanged.
    [WinFormsTheory]
    [BoolData]
    public void EndEdit_ParseFailure_ThrowException_PropagatesReportedException(bool useCommitEdit)
    {
        using Form form = new();
        using ErrorTestGrid grid = new() { AllowUserToAddRows = false };
        grid.Columns.Add(new DataGridViewTextBoxColumn { ValueType = typeof(UnparsableValue) });
        UnparsableValue first = new();
        UnparsableValue second = new();
        grid.Rows.Add([first]);
        grid.Rows.Add([second]);
        form.Controls.Add(grid);
        _ = grid.Handle;
        List<DataGridViewDataErrorEventArgs> errors = [];
        bool initialCancel = false;
        bool initialThrow = true;
        grid.DataError += (sender, e) =>
        {
            Assert.Same(grid, sender);
            initialCancel = e.Cancel;
            initialThrow = e.ThrowException;
            errors.Add(e);
            e.ThrowException = true;
        };
        StartEdit(grid, 0, 1, "not a number");

        Exception thrown = useCommitEdit
            ? Assert.ThrowsAny<Exception>(() => grid.CommitEdit(DataGridViewDataErrorContexts.Parsing | DataGridViewDataErrorContexts.Commit))
            : Assert.ThrowsAny<Exception>(() => grid.EndEdit());

        DataGridViewDataErrorEventArgs error = Assert.Single(errors);
        Assert.Same(UnparsableValueConverter.Failure, error.Exception);
        Assert.Same(UnparsableValueConverter.Failure, thrown);
        Assert.Equal(0, error.ColumnIndex);
        Assert.Equal(1, error.RowIndex);
        Assert.Equal(DataGridViewDataErrorContexts.Parsing | DataGridViewDataErrorContexts.Commit, error.Context);
        Assert.True(initialCancel);
        Assert.False(initialThrow);
        Assert.Same(second, grid[0, 1].Value);
        Assert.True(grid.IsCurrentCellInEditMode);
    }

    // Scenario: when the DataError handler neither rethrows nor cancels, EndEdit restores the original value and
    // leaves edit mode successfully rather than committing the invalid text.
    [WinFormsFact]
    public void EndEdit_ParseFailure_HandlerClearsCancel_RestoresOriginalValueAndEndsEdit()
    {
        using Form form = new();
        using ErrorTestGrid grid = CreateIntGrid(form);
        int errorCount = 0;
        grid.DataError += (sender, e) =>
        {
            errorCount++;
            e.Cancel = false;
        };
        StartEdit(grid, 0, 0, "not a number");

        Assert.True(grid.EndEdit());

        Assert.Equal(1, errorCount);
        Assert.Equal(10, grid[0, 0].Value);
        Assert.False(grid.IsCurrentCellInEditMode);
        Assert.False(grid.IsCurrentCellDirty);
        Assert.Equal("10", grid[0, 0].FormattedValue);
    }

    // Scenario: CommitEdit and EndEdit report exactly the context flags the caller supplied, so applications can tell
    // which operation the failed commit belongs to; the default cancellation keeps the cell in edit mode.
    [WinFormsTheory]
    [InlineData(DataGridViewDataErrorContexts.Parsing | DataGridViewDataErrorContexts.Commit | DataGridViewDataErrorContexts.LeaveControl)]
    [InlineData(DataGridViewDataErrorContexts.Commit)]
    public void CommitEdit_ParseFailure_ReportsCallerContext(DataGridViewDataErrorContexts context)
    {
        using Form form = new();
        using ErrorTestGrid grid = CreateIntGrid(form);
        List<DataGridViewDataErrorContexts> commitContexts = [];
        List<DataGridViewDataErrorContexts> endContexts = [];
        List<DataGridViewDataErrorContexts> target = commitContexts;
        grid.DataError += (sender, e) => target.Add(e.Context);
        StartEdit(grid, 0, 0, "x");

        Assert.False(grid.CommitEdit(context));
        target = endContexts;
        Assert.False(grid.EndEdit(context));

        Assert.Equal([context], commitContexts);
        Assert.Equal([context], endContexts);
        Assert.True(grid.IsCurrentCellInEditMode);
        Assert.Equal(10, grid[0, 0].Value);
    }

    // Scenario: moving the current cell away from text that cannot be parsed reports the CurrentCellChange context;
    // the default cancellation keeps the current cell and fails the assignment, and a rethrow request propagates the
    // reported exception from the assignment.
    [WinFormsTheory]
    [BoolData]
    public void CurrentCell_ChangeWithUnparsableEdit_ReportsCurrentCellChangeContext(bool throwException)
    {
        using Form form = new();
        using ErrorTestGrid grid = CreateIntGrid(form);
        List<DataGridViewDataErrorEventArgs> errors = [];
        grid.DataError += (sender, e) =>
        {
            errors.Add(e);
            e.ThrowException = throwException;
        };
        StartEdit(grid, 0, 0, "x");

        Exception thrown = Assert.ThrowsAny<Exception>(() => grid.CurrentCell = grid[0, 1]);

        DataGridViewDataErrorEventArgs error = Assert.Single(errors);
        Assert.Equal(
            DataGridViewDataErrorContexts.Parsing | DataGridViewDataErrorContexts.Commit | DataGridViewDataErrorContexts.CurrentCellChange,
            error.Context);
        Assert.Equal((0, 0), (error.ColumnIndex, error.RowIndex));
        if (throwException)
        {
            Assert.Same(error.Exception, thrown);
        }
        else
        {
            Assert.IsType<InvalidOperationException>(thrown);
            Assert.NotSame(error.Exception, thrown);
        }

        Assert.Equal(new Point(0, 0), grid.CurrentCellAddress);
        Assert.True(grid.IsCurrentCellInEditMode);
        Assert.Equal(10, grid[0, 0].Value);
    }

    // Scenario: scrolling while the edited text cannot be parsed reports the Scroll context, and the default
    // cancellation leaves the grid unscrolled and still editing.
    [WinFormsFact]
    public void FirstDisplayedScrollingRowIndex_SetWithUnparsableEdit_ReportsScrollContext()
    {
        using Form form = new();
        using ErrorTestGrid grid = CreateIntGrid(form);
        grid.Size = new Size(200, 100);
        for (int i = 0; i < 20; i++)
        {
            grid.Rows.Add([i]);
        }

        grid.PerformLayout();
        List<DataGridViewDataErrorContexts> contexts = [];
        grid.DataError += (sender, e) => contexts.Add(e.Context);
        StartEdit(grid, 0, 0, "x");

        grid.FirstDisplayedScrollingRowIndex = 15;

        Assert.Equal([DataGridViewDataErrorContexts.Parsing | DataGridViewDataErrorContexts.Commit | DataGridViewDataErrorContexts.Scroll], contexts);
        Assert.Equal(0, grid.FirstDisplayedScrollingRowIndex);
        Assert.True(grid.IsCurrentCellInEditMode);
    }

    // Scenario: making the grid read-only while the edited text cannot be parsed reports the commit failure to
    // DataError and then refuses the change with an exception rather than silently discarding the edit.
    [WinFormsFact]
    public void ReadOnly_SetWithUnparsableEdit_ReportsErrorAndThrows()
    {
        using Form form = new();
        using ErrorTestGrid grid = CreateIntGrid(form);
        List<DataGridViewDataErrorContexts> contexts = [];
        grid.DataError += (sender, e) => contexts.Add(e.Context);
        StartEdit(grid, 0, 0, "x");

        Assert.Throws<InvalidOperationException>(() => grid.ReadOnly = true);

        Assert.Equal([DataGridViewDataErrorContexts.Parsing | DataGridViewDataErrorContexts.Commit], contexts);
        Assert.False(grid.ReadOnly);
        Assert.True(grid.IsCurrentCellInEditMode);
    }

    // Scenario: painting a cell whose value cannot be converted for display reports DataError with the Formatting
    // and Display contexts for each cell, and painting still completes.
    [WinFormsFact]
    public void Paint_ConversionFailure_ReportsFormattingAndDisplayContext()
    {
        using Form form = new();
        using ErrorTestGrid grid = CreateUnformattableGrid(out _);
        grid.Size = new Size(300, 150);
        form.Controls.Add(grid);
        _ = grid.Handle;
        grid.PerformLayout();
        List<(DataGridViewDataErrorContexts Context, int Column, int Row)> errors = [];
        grid.DataError += (sender, e) => errors.Add((e.Context, e.ColumnIndex, e.RowIndex));
        int errorsWhenPaintCompleted = -1;
        grid.Paint += (sender, e) => errorsWhenPaintCompleted = errors.Count;
        using Bitmap bitmap = new(grid.Width, grid.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);

        grid.PaintTo(graphics);

        Assert.Equal(errors.Count, errorsWhenPaintCompleted);
        Assert.Equal(
            [
                (DataGridViewDataErrorContexts.Formatting | DataGridViewDataErrorContexts.Display, 0, 0),
                (DataGridViewDataErrorContexts.Formatting | DataGridViewDataErrorContexts.Display, 0, 1)
            ],
            errors.Distinct().OrderBy(e => e.Row));
    }

    // Scenario: a value that cannot be converted for display reports DataError with the context the caller asked
    // for (plain formatting, or formatting for display as painting does) and the converter's exception; by default
    // the raw value is returned, and when the handler rethrows the same exception propagates to the caller.
    [WinFormsTheory]
    [InlineData(DataGridViewDataErrorContexts.Formatting, false)]
    [InlineData(DataGridViewDataErrorContexts.Formatting, true)]
    [InlineData(DataGridViewDataErrorContexts.Formatting | DataGridViewDataErrorContexts.Display, false)]
    [InlineData(DataGridViewDataErrorContexts.Formatting | DataGridViewDataErrorContexts.Display, true)]
    public void GetEditedFormattedValue_ConversionFailure_ReportsContextAndHonorsThrowException(DataGridViewDataErrorContexts context, bool throwException)
    {
        using ErrorTestGrid grid = CreateUnformattableGrid(out UnformattableValue value);
        List<DataGridViewDataErrorEventArgs> errors = [];
        grid.DataError += (sender, e) =>
        {
            errors.Add(e);
            e.ThrowException = throwException;
        };

        if (throwException)
        {
            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => grid[0, 1].GetEditedFormattedValue(1, context));
            Assert.Same(UnformattableValueConverter.Failure, thrown);
        }
        else
        {
            Assert.Same(value, grid[0, 1].GetEditedFormattedValue(1, context));
        }

        DataGridViewDataErrorEventArgs error = Assert.Single(errors);
        Assert.Same(UnformattableValueConverter.Failure, error.Exception);
        Assert.Equal(context, error.Context);
        Assert.Equal(0, error.ColumnIndex);
        Assert.Equal(1, error.RowIndex);
    }

    // Scenario: reading FormattedValue for a value that cannot be converted reports the Formatting context only.
    [WinFormsFact]
    public void FormattedValue_ConversionFailure_ReportsFormattingContext()
    {
        using ErrorTestGrid grid = CreateUnformattableGrid(out _);
        List<DataGridViewDataErrorContexts> contexts = [];
        grid.DataError += (sender, e) => contexts.Add(e.Context);

        _ = grid[0, 0].FormattedValue;

        Assert.Equal([DataGridViewDataErrorContexts.Formatting], contexts);
    }

    // Scenario: without a DataError handler the grid asks for its error dialog only at run time, not in design mode;
    // either way the unhandled error is not rethrown and the raw value is returned.
    [WinFormsTheory]
    [BoolData]
    public void OnDataError_NoHandler_RequestsDialogOnlyOutsideDesignMode(bool designMode)
    {
        using ErrorTestGrid grid = CreateUnformattableGrid(out UnformattableValue value);
        if (designMode)
        {
            grid.Site = new DesignModeSite();
        }

        Assert.Same(value, grid[0, 0].GetEditedFormattedValue(0, DataGridViewDataErrorContexts.Formatting));

        Assert.Equal([!designMode], grid.DisplayErrorDialogRequests);
    }

    // Scenario: reading a bound value whose source property throws reports DataError with the Display context and
    // the cell position; by default the cell reads as null, and when the handler rethrows the same exception
    // propagates to the reader.
    [WinFormsTheory]
    [BoolData]
    public void Value_BoundPropertyGetterThrows_ReportsDisplayContext(bool throwException)
    {
        using Form form = new();
        using ErrorTestGrid grid = new() { AllowUserToAddRows = false };
        form.Controls.Add(grid);
        grid.DataSource = new BindingList<ThrowingGetterItem> { new() { Name = "first" }, new() { Name = "second", FailRead = true } };
        int nameColumn = grid.Columns[nameof(ThrowingGetterItem.Name)]!.Index;
        List<DataGridViewDataErrorEventArgs> errors = [];
        grid.DataError += (sender, e) =>
        {
            errors.Add(e);
            e.ThrowException = throwException;
        };

        Assert.Equal("first", grid[nameColumn, 0].Value);
        Assert.Empty(errors);

        if (throwException)
        {
            Exception thrown = Assert.ThrowsAny<Exception>(() => grid[nameColumn, 1].Value);
            Assert.Same(Assert.Single(errors).Exception, thrown);
        }
        else
        {
            Assert.Null(grid[nameColumn, 1].Value);
        }

        DataGridViewDataErrorEventArgs error = Assert.Single(errors);
        Assert.Same(ThrowingGetterItem.ReadFailure, GetRootException(error.Exception));
        Assert.Equal(DataGridViewDataErrorContexts.Display, error.Context);
        Assert.Equal(nameColumn, error.ColumnIndex);
        Assert.Equal(1, error.RowIndex);
    }

    // Scenario: assigning a bound cell a value the data source rejects reports DataError with the Commit context and
    // the source's exception at the grid's column (not the source column's position), leaving the source unchanged;
    // when the handler rethrows, the assignment propagates the same exception.
    [WinFormsTheory]
    [BoolData]
    public void Value_DataSourceRejectsValue_ReportsCommitContext(bool throwException)
    {
        using DataTable table = CreateCodeTable();
        using Form form = new();
        using ErrorTestGrid grid = new() { AllowUserToAddRows = false, AutoGenerateColumns = false };
        grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Description" });
        grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Code" });
        form.Controls.Add(grid);
        grid.DataSource = table;
        List<DataGridViewDataErrorEventArgs> errors = [];
        grid.DataError += (sender, e) =>
        {
            errors.Add(e);
            e.ThrowException = throwException;
        };

        if (throwException)
        {
            ArgumentException thrown = Assert.Throws<ArgumentException>(() => grid[1, 1].Value = "TOO-LONG");
            Assert.Same(Assert.Single(errors).Exception, thrown);
        }
        else
        {
            grid[1, 1].Value = "TOO-LONG";
        }

        DataGridViewDataErrorEventArgs error = Assert.Single(errors);
        Assert.IsAssignableFrom<ArgumentException>(error.Exception);
        Assert.Equal(DataGridViewDataErrorContexts.Commit, error.Context);
        Assert.Equal(1, error.ColumnIndex);
        Assert.Equal(1, error.RowIndex);
        Assert.Equal("B", table.Rows[1]["Code"]);
        Assert.Equal("B", grid[1, 1].Value);
        Assert.Equal("second", grid[0, 1].Value);
    }

    // Scenario: committing an edit the data source rejects first reports the source exception with the Commit
    // context; when the handler cancels it, the failed edit is then reported with the caller's context and no
    // exception, EndEdit fails, and the source keeps its value while the cell stays in edit mode.
    [WinFormsFact]
    public void EndEdit_DataSourceRejectsCanceledValue_ReportsCommitThenEditFailure()
    {
        using Form form = new();
        using ErrorTestGrid grid = new() { AllowUserToAddRows = false };
        form.Controls.Add(grid);
        BindingList<LimitedCodeItem> source = [new() { Code = "A" }];
        grid.DataSource = source;
        _ = grid.Handle;
        List<(Exception? Exception, DataGridViewDataErrorContexts Context, int Column, int Row)> errors = [];
        grid.DataError += (sender, e) =>
        {
            errors.Add((e.Exception, e.Context, e.ColumnIndex, e.RowIndex));
            e.Cancel = true;
        };
        StartEdit(grid, 0, 0, "TOO-LONG");

        Assert.False(grid.EndEdit());

        Assert.Equal(2, errors.Count);
        Assert.Same(LimitedCodeItem.LengthFailure, GetRootException(errors[0].Exception));
        Assert.Equal(DataGridViewDataErrorContexts.Commit, errors[0].Context);
        Assert.Equal((0, 0), (errors[0].Column, errors[0].Row));
        Assert.Null(errors[1].Exception);
        Assert.Equal(DataGridViewDataErrorContexts.Parsing | DataGridViewDataErrorContexts.Commit, errors[1].Context);
        Assert.Equal((0, 0), (errors[1].Column, errors[1].Row));
        Assert.Equal("A", source[0].Code);
        Assert.True(grid.IsCurrentCellInEditMode);
    }

    // Scenario: when the data source refuses to delete a selected row, DataError reports the source exception with
    // the RowDeletion context and no column; the row is kept, and when the handler rethrows the same exception
    // propagates from the delete operation.
    [WinFormsTheory]
    [BoolData]
    public void ProcessDeleteKey_DataSourceRejectsDeletion_ReportsRowDeletionContext(bool throwException)
    {
        using Form form = new();
        using ErrorTestGrid grid = new()
        {
            AllowUserToAddRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect
        };
        form.Controls.Add(grid);
        UndeletableList source = [new() { Name = "first" }, new() { Name = "second" }];
        grid.DataSource = source;
        _ = grid.Handle;
        grid.CurrentCell = grid[0, 1];
        grid.ClearSelection();
        grid.Rows[1].Selected = true;
        int deletedCount = 0;
        grid.UserDeletedRow += (sender, e) => deletedCount++;
        List<DataGridViewDataErrorEventArgs> errors = [];
        grid.DataError += (sender, e) =>
        {
            errors.Add(e);
            e.ThrowException = throwException;
        };

        if (throwException)
        {
            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => grid.ProcessDeleteKey(Keys.Delete));
            Assert.Same(UndeletableList.DeleteFailure, thrown);
        }
        else
        {
            Assert.True(grid.ProcessDeleteKey(Keys.Delete));
        }

        DataGridViewDataErrorEventArgs error = Assert.Single(errors);
        Assert.Same(UndeletableList.DeleteFailure, error.Exception);
        Assert.Equal(DataGridViewDataErrorContexts.RowDeletion, error.Context);
        Assert.Equal(-1, error.ColumnIndex);
        Assert.Equal(1, error.RowIndex);
        Assert.Equal(2, source.Count);
        Assert.Equal(2, grid.Rows.Count);
        Assert.Equal(0, deletedCount);
    }

    // Scenario: a bound DataTable's row and column errors surface as the row, row header and cell ErrorText, while
    // rows without errors and the new row report no error, and clearing the source errors clears the grid's text.
    [WinFormsFact]
    public void ErrorText_DataSourceErrors_ExposedOnRowHeaderAndCell()
    {
        using DataTable table = CreateCodeTable();
        table.Rows[0].RowError = "row problem";
        table.Rows[0].SetColumnError("Code", "code problem");
        using Form form = new();
        using ErrorTestGrid grid = new();
        form.Controls.Add(grid);
        grid.DataSource = table;

        Assert.Equal("row problem", grid.Rows[0].ErrorText);
        Assert.Equal("row problem", grid.Rows[0].HeaderCell.ErrorText);
        Assert.Equal("code problem", grid[0, 0].ErrorText);
        Assert.Equal(string.Empty, grid[1, 0].ErrorText);
        Assert.Equal(string.Empty, grid.Rows[1].ErrorText);
        Assert.Equal(string.Empty, grid[0, 1].ErrorText);
        Assert.Equal(string.Empty, grid.Rows[grid.NewRowIndex].ErrorText);
        Assert.Equal(string.Empty, grid[0, grid.NewRowIndex].ErrorText);

        table.Rows[0].ClearErrors();

        Assert.Equal(string.Empty, grid.Rows[0].ErrorText);
        Assert.Equal(string.Empty, grid.Rows[0].HeaderCell.ErrorText);
        Assert.Equal(string.Empty, grid[0, 0].ErrorText);
    }

    // Scenario: ErrorText set explicitly on a bound row or cell takes precedence over the data source's errors.
    [WinFormsFact]
    public void ErrorText_ExplicitText_OverridesDataSourceErrors()
    {
        using DataTable table = CreateCodeTable();
        table.Rows[0].RowError = "row problem";
        table.Rows[0].SetColumnError("Code", "code problem");
        using Form form = new();
        using ErrorTestGrid grid = new() { AllowUserToAddRows = false };
        form.Controls.Add(grid);
        grid.DataSource = table;

        grid.Rows[0].ErrorText = "explicit row";
        grid[0, 0].ErrorText = "explicit cell";

        Assert.Equal("explicit row", grid.Rows[0].ErrorText);
        Assert.Equal("explicit row", grid.Rows[0].HeaderCell.ErrorText);
        Assert.Equal("explicit cell", grid[0, 0].ErrorText);

        grid.Rows[0].ErrorText = string.Empty;
        grid[0, 0].ErrorText = string.Empty;

        Assert.Equal("row problem", grid.Rows[0].ErrorText);
        Assert.Equal("code problem", grid[0, 0].ErrorText);
    }

    // Scenario: RowErrorTextNeeded and CellErrorTextNeeded receive the data source's error text, or explicitly set
    // text, for the requested row or cell and can replace it.
    [WinFormsFact]
    public void ErrorTextNeeded_DataSourceErrors_PassedToHandlersAndReplaceable()
    {
        using DataTable table = CreateCodeTable();
        table.Rows[1].RowError = "row problem";
        table.Rows[1].SetColumnError("Code", "code problem");
        using Form form = new();
        using ErrorTestGrid grid = new() { AllowUserToAddRows = false };
        form.Controls.Add(grid);
        grid.DataSource = table;
        List<(int Row, string? Text)> rowRequests = [];
        List<(int Column, int Row, string? Text)> cellRequests = [];
        grid.RowErrorTextNeeded += (sender, e) =>
        {
            rowRequests.Add((e.RowIndex, e.ErrorText));
            e.ErrorText = $"row: {e.ErrorText}";
        };
        grid.CellErrorTextNeeded += (sender, e) =>
        {
            cellRequests.Add((e.ColumnIndex, e.RowIndex, e.ErrorText));
            e.ErrorText = $"cell: {e.ErrorText}";
        };

        Assert.Equal("row: row problem", grid.Rows[1].ErrorText);
        Assert.Equal("cell: code problem", grid[0, 1].ErrorText);

        Assert.Equal([(1, "row problem")], rowRequests);
        Assert.Equal([(0, 1, "code problem")], cellRequests);

        // Explicit text is also passed to the handlers, including when the row text is read through its header cell.
        rowRequests.Clear();
        cellRequests.Clear();
        grid.Rows[1].ErrorText = "explicit row";
        grid[0, 1].ErrorText = "explicit cell";

        Assert.Equal("row: explicit row", grid.Rows[1].HeaderCell.ErrorText);
        Assert.Equal("cell: explicit cell", grid[0, 1].ErrorText);

        Assert.Equal([(1, "explicit row")], rowRequests);
        Assert.Equal([(0, 1, "explicit cell")], cellRequests);
    }

    // Scenario: on an unbound grid the row header cell exposes the row's ErrorText, and clearing it clears both.
    [WinFormsFact]
    public void ErrorText_UnboundRow_ExposedOnRowHeaderCell()
    {
        using ErrorTestGrid grid = new() { AllowUserToAddRows = false, ColumnCount = 1, RowCount = 2 };

        grid.Rows[1].ErrorText = "row problem";

        Assert.Equal("row problem", grid.Rows[1].HeaderCell.ErrorText);
        Assert.Equal(string.Empty, grid.Rows[0].HeaderCell.ErrorText);
        Assert.Equal(string.Empty, grid[0, 1].ErrorText);

        grid.Rows[1].ErrorText = string.Empty;

        Assert.Equal(string.Empty, grid.Rows[1].HeaderCell.ErrorText);
    }

    private static ErrorTestGrid CreateIntGrid(Form form)
    {
        ErrorTestGrid grid = new() { AllowUserToAddRows = false };
        grid.Columns.Add(new DataGridViewTextBoxColumn { ValueType = typeof(int) });
        grid.Rows.Add([10]);
        grid.Rows.Add([20]);
        form.Controls.Add(grid);
        _ = grid.Handle;
        return grid;
    }

    private static ErrorTestGrid CreateUnformattableGrid(out UnformattableValue value)
    {
        value = new UnformattableValue();
        ErrorTestGrid grid = new() { AllowUserToAddRows = false };
        grid.Columns.Add(new DataGridViewTextBoxColumn { ValueType = typeof(UnformattableValue) });
        grid.Rows.Add([value]);
        grid.Rows.Add([value]);
        return grid;
    }

    private static DataTable CreateCodeTable()
    {
        DataTable table = new();
        table.Columns.Add(new DataColumn("Code", typeof(string)) { MaxLength = 3 });
        table.Columns.Add("Description", typeof(string));
        table.Rows.Add("A", "first");
        table.Rows.Add("B", "second");
        table.AcceptChanges();
        return table;
    }

    private static void StartEdit(DataGridView grid, int columnIndex, int rowIndex, string text)
    {
        grid.CurrentCell = grid[columnIndex, rowIndex];
        Assert.True(grid.BeginEdit(selectAll: false));
        grid.EditingControl!.Text = text;
    }

    private static Exception? GetRootException(Exception? exception)
    {
        while (exception is TargetInvocationException { InnerException: not null })
        {
            exception = exception.InnerException;
        }

        return exception;
    }

    private sealed class ErrorTestGrid : DataGridView
    {
        public List<bool> DisplayErrorDialogRequests { get; } = [];

        public new bool ProcessDeleteKey(Keys keyData) => base.ProcessDeleteKey(keyData);

        public void PaintTo(Graphics graphics) => OnPaint(new PaintEventArgs(graphics, ClientRectangle));

        protected override void OnDataError(bool displayErrorDialogIfNoHandler, DataGridViewDataErrorEventArgs e)
        {
            DisplayErrorDialogRequests.Add(displayErrorDialogIfNoHandler);

            // Handlers still run, but the modal error dialog for unhandled errors can never be shown during tests.
            base.OnDataError(displayErrorDialogIfNoHandler: false, e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && IsCurrentCellInEditMode)
            {
                CancelEdit();
                EndEdit();
                CurrentCell = null;
            }

            base.Dispose(disposing);
        }
    }

    [TypeConverter(typeof(UnparsableValueConverter))]
    private sealed class UnparsableValue
    {
    }

    private sealed class UnparsableValueConverter : TypeConverter
    {
        public static InvalidOperationException Failure { get; } = new("This text cannot be parsed.");

        public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) =>
            sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

        public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) =>
            value is string ? throw Failure : base.ConvertFrom(context, culture, value);

        public override bool CanConvertTo(ITypeDescriptorContext? context, Type? destinationType) =>
            destinationType == typeof(string) || base.CanConvertTo(context, destinationType);

        public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType) =>
            destinationType == typeof(string) ? "value" : base.ConvertTo(context, culture, value, destinationType);
    }

    [TypeConverter(typeof(UnformattableValueConverter))]
    private sealed class UnformattableValue
    {
    }

    private sealed class UnformattableValueConverter : TypeConverter
    {
        public static InvalidOperationException Failure { get; } = new("This value cannot be formatted.");

        public override bool CanConvertTo(ITypeDescriptorContext? context, Type? destinationType) =>
            destinationType == typeof(string) || base.CanConvertTo(context, destinationType);

        public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType) =>
            destinationType == typeof(string) ? throw Failure : base.ConvertTo(context, culture, value, destinationType);
    }

    private sealed class ThrowingGetterItem
    {
        public static InvalidOperationException ReadFailure { get; } = new("This value cannot be read.");

        private string? _name;

        [Browsable(false)]
        public bool FailRead { get; set; }

        public string? Name
        {
            get => FailRead ? throw ReadFailure : _name;
            set => _name = value;
        }
    }

    private sealed class LimitedCodeItem
    {
        public static ArgumentException LengthFailure { get; } = new("The code is too long.");

        private string? _code;

        public string? Code
        {
            get => _code;
            set => _code = value?.Length > 3 ? throw LengthFailure : value;
        }
    }

    private sealed class UndeletableItem
    {
        public string? Name { get; set; }
    }

    private sealed class UndeletableList : BindingList<UndeletableItem>
    {
        public static InvalidOperationException DeleteFailure { get; } = new("This row cannot be deleted.");

        protected override void RemoveItem(int index) => throw DeleteFailure;
    }

    private sealed class DesignModeSite : ISite
    {
        public IComponent Component => null!;

        public IContainer? Container => null;

        public bool DesignMode => true;

        public string? Name { get; set; }

        public object? GetService(Type serviceType) => null;
    }
}
