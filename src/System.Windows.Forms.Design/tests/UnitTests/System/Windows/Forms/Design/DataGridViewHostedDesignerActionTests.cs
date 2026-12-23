// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Exercises grid smart tags, verbs, and property metadata on a design surface.
/// </summary>
public sealed class DataGridViewHostedDesignerActionTests
{
    [WinFormsFact]
    public void DataSourceAction_BindsAndRemovesOnlyTheOwnersGeneratedColumns()
    {
        // Choosing a source creates sited, associated columns; deleting it leaves manually added columns alone.
        using GridDesignSurface surface = new();
        DataGridView grid = surface.CreateGrid();
        DataGridView otherGrid = surface.CreateGrid();
        DataGridViewColumn manualColumn = surface.AddColumn(grid);
        DataGridViewColumn otherColumn = surface.AddColumn(otherGrid);
        var source = (BindingSource)surface.Host.CreateComponent(typeof(BindingSource));
        source.DataSource = new BindingList<SourceRow> { new() };
        var designer = Assert.IsType<DataGridViewDesigner>(surface.Host.GetDesigner(grid));
        var (action, descriptor) = GetPropertyAction(designer, nameof(DataGridView.DataSource));
        List<bool> committed = [];
        surface.Host.TransactionClosed += (_, e) => committed.Add(e.TransactionCommitted);

        descriptor.SetValue(action, source);

        Assert.Same(source, grid.DataSource);
        Assert.False(grid.AutoGenerateColumns);
        var generatedColumn = Assert.IsType<DataGridViewCheckBoxColumn>(Assert.Single(
            designer.AssociatedComponents.Cast<DataGridViewColumn>(), column => column != manualColumn));
        Assert.Equal(nameof(SourceRow.Selected), generatedColumn.DataPropertyName);
        surface.AssertHosted(generatedColumn);
        Assert.True(Assert.Single(committed));

        using (generatedColumn)
        {
            surface.Host.DestroyComponent(source);

            Assert.Null(grid.DataSource);
            Assert.True(grid.AutoGenerateColumns);
            Assert.Same(manualColumn, Assert.Single(designer.AssociatedComponents.Cast<DataGridViewColumn>()));
            Assert.Null(generatedColumn.Site);
            Assert.Null(otherGrid.DataSource);
            Assert.Same(otherColumn, Assert.Single(otherGrid.Columns.Cast<DataGridViewColumn>()));
        }
    }

    [WinFormsFact]
    public void DataSourceAction_CheckoutCanceled_LeavesGridUnchanged()
    {
        // A checkout veto is raised before the grid or its column collection changes.
        using GridDesignSurface surface = new();
        DataGridView grid = surface.CreateGrid();
        DataGridViewColumn column = surface.AddColumn(grid);
        var designer = Assert.IsType<DataGridViewDesigner>(surface.Host.GetDesigner(grid));
        var (action, descriptor) = GetPropertyAction(designer, nameof(DataGridView.DataSource));
        List<bool> committed = [];
        surface.Host.TransactionClosed += (_, e) => committed.Add(e.TransactionCommitted);
        surface.ChangeService.ComponentChanging += (_, e) =>
        {
            if (e.Component == grid && e.Member?.Name == nameof(DataGridView.DataSource))
            {
                throw CheckoutException.Canceled;
            }
        };

        Exception error = Assert.ThrowsAny<Exception>(
            () => descriptor.SetValue(action, new BindingList<SourceRow>()));

        Assert.Same(CheckoutException.Canceled, error.GetBaseException());
        Assert.False(Assert.Single(committed));
        Assert.Null(grid.DataSource);
        Assert.True(grid.AutoGenerateColumns);
        Assert.Same(column, Assert.Single(grid.Columns.Cast<DataGridViewColumn>()));
    }

    [WinFormsTheory]
    [InlineData(true, DialogResult.OK)]
    [InlineData(true, DialogResult.Cancel)]
    [InlineData(false, DialogResult.OK)]
    [InlineData(false, DialogResult.Cancel)]
    public void ColumnVerb_UpdatesOnlyItsGridWhenAccepted(bool addColumn, DialogResult result)
    {
        // The dialog service accepts or cancels an add/edit without opening a window.
        Mock<IUIService> uiService = new(MockBehavior.Strict);
        uiService.SetupGet(service => service.Styles)
            .Returns(new Hashtable { ["DialogFont"] = Control.DefaultFont });
        using GridDesignSurface surface = new(uiService.Object);
        DataGridView grid = surface.CreateGrid();
        DataGridView otherGrid = surface.CreateGrid();
        using DataGridViewColumn original = surface.AddColumn(grid);
        DataGridViewColumn otherColumn = surface.AddColumn(otherGrid);
        var designer = Assert.IsType<DataGridViewDesigner>(surface.Host.GetDesigner(grid));
        List<bool> committed = [];
        surface.Host.TransactionClosed += (_, e) => committed.Add(e.TransactionCommitted);
        const string EditedHeader = "Edited header";

        uiService.Setup(service => service.ShowDialog(It.IsAny<Form>())).Returns((Form dialog) =>
        {
            using (dialog)
            {
                Assert.True(surface.Host.InTransaction);
                if (addColumn)
                {
                    var addDialog = Assert.IsType<DataGridViewAddColumnDialog>(dialog);
                    if (result == DialogResult.OK)
                    {
                        addDialog.TestAccessor.Dynamic.DataGridViewAddColumnDialog_Load(addDialog, EventArgs.Empty);
                        addDialog.TestAccessor.Dynamic.addButton_Click(addDialog, EventArgs.Empty);
                        addDialog.TestAccessor.Dynamic.DataGridViewAddColumnDialog_Closed(addDialog, EventArgs.Empty);
                        Assert.Equal(DialogResult.OK, addDialog.DialogResult);
                    }
                }
                else
                {
                    var editDialog = Assert.IsType<DataGridViewColumnCollectionDialog>(dialog);
                    var items = (ListBox)editDialog.TestAccessor.Dynamic._selectedColumns;
                    var item = Assert.IsType<DataGridViewColumnCollectionDialog.ListBoxItem>(Assert.Single(items.Items));
                    PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(item);
                    PropertyDescriptor columnType = properties["ColumnType"]!;
                    Assert.Equal(nameof(DataGridViewTextBoxColumn), columnType.GetValue(item));
                    Assert.False(columnType.ShouldSerializeValue(item));
                    Assert.True(properties[nameof(DataGridViewColumn.Name)]!.IsBrowsable);
                    Assert.False(properties["UserAddedColumn"]!.IsBrowsable);

                    PropertyDescriptor header = properties[nameof(DataGridViewColumn.HeaderText)]!;
                    header.SetValue(item.DataGridViewColumn, EditedHeader);
                    surface.ChangeService.OnComponentChanged(item, header, original.HeaderText, EditedHeader);
                    Assert.Equal(EditedHeader, item.DataGridViewColumn.HeaderText);
                    Assert.NotEqual(EditedHeader, original.HeaderText);
                    if (result == DialogResult.OK)
                    {
                        editDialog.TestAccessor.Dynamic.okButton_Click(editDialog, EventArgs.Empty);
                        Assert.NotEqual(DialogResult.Cancel, editDialog.DialogResult);
                    }
                }

                return result;
            }
        });

        string verbText = addColumn ? SR.DataGridViewAddColumnVerb : SR.DataGridViewEditColumnsVerb;
        var verb = Assert.Single(designer.Verbs.Cast<DesignerVerb>(), verb => verb.Text == verbText);
        verb.Invoke();

        uiService.Verify(service => service.ShowDialog(It.IsAny<Form>()), Times.Once);
        Assert.Equal(result == DialogResult.OK, Assert.Single(committed));
        Assert.Same(otherColumn, Assert.Single(otherGrid.Columns.Cast<DataGridViewColumn>()));
        if (result == DialogResult.Cancel)
        {
            Assert.Same(original, Assert.Single(grid.Columns.Cast<DataGridViewColumn>()));
            Assert.NotEqual(EditedHeader, original.HeaderText);
        }
        else if (addColumn)
        {
            Assert.Same(original, grid.Columns[0]);
            var added = Assert.IsType<DataGridViewTextBoxColumn>(Assert.Single(
                grid.Columns.Cast<DataGridViewColumn>(), column => column != original));
            surface.AssertHosted(added);
            Assert.Equal(true, TypeDescriptor.GetProperties(added)["UserAddedColumn"]!.GetValue(added));
        }
        else
        {
            DataGridViewColumn replacement = Assert.Single(grid.Columns.Cast<DataGridViewColumn>());
            Assert.NotSame(original, replacement);
            Assert.Null(original.Site);
            Assert.Equal(EditedHeader, replacement.HeaderText);
            surface.AssertHosted(replacement);
        }
    }

    [WinFormsFact]
    public void AutoSizeColumnsMode_ControlsHostedWidthSerialization()
    {
        // Default and fill-managed widths are omitted; an explicit width is serialized when sizing is manual.
        using GridDesignSurface surface = new();
        DataGridView grid = surface.CreateGrid();
        DataGridViewColumn column = surface.AddColumn(grid);
        PropertyDescriptor mode = TypeDescriptor.GetProperties(grid)[nameof(DataGridView.AutoSizeColumnsMode)]!;
        PropertyDescriptor width = TypeDescriptor.GetProperties(column)[nameof(DataGridViewColumn.Width)]!;

        Assert.Equal(typeof(DataGridViewDesigner), mode.ComponentType);
        Assert.Equal(typeof(DataGridViewColumnDesigner), width.ComponentType);
        Assert.False(mode.ShouldSerializeValue(grid));
        column.Width = 100;
        Assert.False(width.ShouldSerializeValue(column));
        column.Width = 150;
        Assert.True(width.ShouldSerializeValue(column));

        mode.SetValue(grid, DataGridViewAutoSizeColumnsMode.Fill);

        Assert.Equal(DataGridViewAutoSizeColumnsMode.Fill, grid.AutoSizeColumnsMode);
        Assert.True(mode.ShouldSerializeValue(grid));
        Assert.False(width.ShouldSerializeValue(column));

        column.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
        column.Width = 150;
        Assert.True(width.ShouldSerializeValue(column));
    }

    [WinFormsFact]
    public void DockAction_AlternatesBetweenFillAndNoneForItsGrid()
    {
        // The inherited docking action is exposed through the service and affects only its owning grid.
        using GridDesignSurface surface = new();
        using DesignerActionService actionService = new(surface);
        DataGridView grid = surface.CreateGrid();
        DataGridView otherGrid = surface.CreateGrid();
        List<bool> committed = [];
        surface.Host.TransactionClosed += (_, e) => committed.Add(e.TransactionCommitted);

        GetDockVerb(SR.DesignerShortcutDockInParent).Invoke();

        Assert.Equal(DockStyle.Fill, grid.Dock);
        Assert.Equal(DockStyle.None, otherGrid.Dock);

        GetDockVerb(SR.DesignerShortcutUndockInParent).Invoke();

        Assert.Equal(DockStyle.None, grid.Dock);
        Assert.Equal(DockStyle.None, otherGrid.Dock);
        Assert.Equal(new[] { true, true }, committed);

        DesignerActionVerbItem GetDockVerb(string text)
            => Assert.Single(actionService.GetComponentActions(grid)
                .Cast<DesignerActionList>()
                .SelectMany(list => list.GetSortedActionItems().OfType<DesignerActionVerbItem>()),
                item => item.DisplayName == text);
    }

    [WinFormsTheory]
    [InlineData(nameof(DataGridView.AllowUserToAddRows), nameof(DataGridView.AllowUserToAddRows), false)]
    [InlineData(nameof(DataGridView.AllowUserToDeleteRows), nameof(DataGridView.AllowUserToDeleteRows), false)]
    [InlineData(nameof(DataGridView.AllowUserToOrderColumns), nameof(DataGridView.AllowUserToOrderColumns), true)]
    [InlineData(nameof(DataGridView.ReadOnly), nameof(DataGridView.ReadOnly), false)]
    public void PropertyAction_ChangesOwnerOnce(string actionName, string propertyName, bool actionValue)
    {
        // Toggle a smart-tag setting on one grid; requesting the same value again must be a no-op.
        using GridDesignSurface surface = new();
        DataGridView grid = surface.CreateGrid();
        DataGridView otherGrid = surface.CreateGrid();
        var designer = Assert.IsType<DataGridViewDesigner>(surface.Host.GetDesigner(grid));
        var (action, descriptor) = GetPropertyAction(designer, actionName);
        List<bool> committed = [];
        List<object?> modified = [];
        surface.Host.TransactionClosed += (_, e) => committed.Add(e.TransactionCommitted);
        surface.ChangeService.ComponentChanged += (_, e) =>
        {
            if (e.Component == grid || e.Component == otherGrid)
            {
                modified.Add(e.Component);
            }
        };

        descriptor.SetValue(action, actionValue);
        descriptor.SetValue(action, actionValue);

        Assert.Equal(actionValue, descriptor.GetValue(action));
        bool expected = propertyName == nameof(DataGridView.ReadOnly) ? !actionValue : actionValue;
        Assert.Equal(expected, TypeDescriptor.GetProperties(grid)[propertyName]!.GetValue(grid));
        Assert.Equal(!expected, TypeDescriptor.GetProperties(otherGrid)[propertyName]!.GetValue(otherGrid));
        Assert.True(Assert.Single(committed));
        Assert.Same(grid, Assert.Single(modified));
    }

    [WinFormsFact]
    public void BoundSource_InvalidatedSchema_ReportsOriginalFailure()
    {
        // When a bound list loses its schema, the designer reports a stale source rather than losing the cause.
        using GridDesignSurface surface = new();
        DataGridView grid = surface.CreateGrid();
        var designer = Assert.IsType<DataGridViewDesigner>(surface.Host.GetDesigner(grid));
        var (action, descriptor) = GetPropertyAction(designer, nameof(DataGridView.DataSource));
        SchemaList source = new();
        descriptor.SetValue(action, source);
        DataGridViewColumn column = Assert.Single(grid.Columns.Cast<DataGridViewColumn>());
        ArgumentException failure = new("The source schema was removed.");
        source.SchemaError = failure;

        InvalidOperationException error;
        try
        {
            error = Assert.Throws<InvalidOperationException>(source.NotifySchemaChanged);
        }
        finally
        {
            source.SchemaError = null;
        }

        Assert.Equal(SR.DataGridViewDataSourceNoLongerValid, error.Message);
        Assert.Same(failure, error.InnerException);
        Assert.Same(column, Assert.Single(grid.Columns.Cast<DataGridViewColumn>()));
    }

    private static (DesignerActionList Action, PropertyDescriptor Descriptor) GetPropertyAction(
        DataGridViewDesigner designer, string memberName)
    {
        DesignerActionList action = Assert.Single(designer.ActionLists.Cast<DesignerActionList>(), list =>
            list.GetSortedActionItems().OfType<DesignerActionPropertyItem>().Any(item => item.MemberName == memberName));

        return (action, TypeDescriptor.GetProperties(action)[memberName]!);
    }

    /// <summary>
    ///  Hosts actual component designers without loading a form designer or a design view.
    /// </summary>
    private sealed class GridDesignSurface : DesignSurface
    {
        public GridDesignSurface(IUIService? uiService = null)
        {
            if (uiService is not null)
            {
                ServiceContainer.AddService(typeof(IUIService), uiService);
                Mock<ITypeDiscoveryService> discoveryService = new(MockBehavior.Strict);
                discoveryService.Setup(service => service.GetTypes(typeof(DataGridViewColumn), false))
                    .Returns(new[] { typeof(DataGridViewTextBoxColumn) });
                ServiceContainer.AddService(typeof(ITypeDiscoveryService), discoveryService.Object);
            }

            BeginLoad(typeof(RootComponent));
            Assert.True(IsLoaded);
            Host = Assert.IsAssignableFrom<IDesignerHost>(GetService(typeof(IDesignerHost)));
            ChangeService = Assert.IsAssignableFrom<IComponentChangeService>(GetService(typeof(IComponentChangeService)));
        }

        public IDesignerHost Host { get; }

        public IComponentChangeService ChangeService { get; }

        public DataGridView CreateGrid()
        {
            var grid = (DataGridView)Host.CreateComponent(typeof(DataGridView));
            grid.BindingContext = new BindingContext();

            return grid;
        }

        public DataGridViewColumn AddColumn(DataGridView grid)
        {
            var column = (DataGridViewTextBoxColumn)Host.CreateComponent(typeof(DataGridViewTextBoxColumn));
            grid.Columns.Add(column);

            return column;
        }

        public void AssertHosted(IComponent component)
        {
            Assert.Same(Host.Container, component.Site?.Container);
            Assert.Contains(Host.Container.Components.Cast<IComponent>(), item => ReferenceEquals(item, component));
        }
    }

    /// <summary>
    ///  Serves as the nonvisual design-surface root.
    /// </summary>
    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private sealed class RootComponent : Component;

    /// <summary>
    ///  Supplies the root designer without creating a design view.
    /// </summary>
    private sealed class RootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    /// <summary>
    ///  Supplies a Boolean field that generates a check box column.
    /// </summary>
    private sealed class SourceRow
    {
        public bool Selected { get; set; }
    }

    /// <summary>
    ///  Can invalidate an initially readable binding schema without modifying the list.
    /// </summary>
    private sealed class SchemaList : BindingList<SourceRow>, ITypedList
    {
        public ArgumentException? SchemaError { get; set; }

        public PropertyDescriptorCollection GetItemProperties(PropertyDescriptor[]? listAccessors)
            => SchemaError is { } error ? throw error : TypeDescriptor.GetProperties(typeof(SourceRow));

        public string GetListName(PropertyDescriptor[]? listAccessors) => nameof(SourceRow);

        public void NotifySchemaChanged()
            => OnListChanged(new ListChangedEventArgs(ListChangedType.PropertyDescriptorChanged, -1));
    }
}
