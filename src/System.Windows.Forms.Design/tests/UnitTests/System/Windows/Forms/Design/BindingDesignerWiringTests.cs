// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.ComponentModel.Design.Serialization;
using System.Data;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Exercises binding designers through a real design host without displaying designer UI.
/// </summary>
public class BindingDesignerWiringTests
{
    [WinFormsFact]
    public void BindingSource_DesignerEditsPreserveValidBindingAndClearRemovedSource()
    {
        // Changing the selected table or replacing its dataset keeps the binding usable;
        // removing the selected dataset clears the source and advertises the member reset.
        using DesignSurface surface = new(typeof(TestRoot));
        IDesignerHost host = GetHost(surface);
        var source = (BindingSource)host.CreateComponent(typeof(BindingSource));
        using BindingTarget target = new();
        using DataSet original = CreateDataSet("original");
        using DataSet replacement = CreateDataSet("replacement");
        host.Container.Add(original, "originalData");
        host.Container.Add(replacement, "replacementData");

        PropertyDescriptor dataSource = GetProperty(source, nameof(BindingSource.DataSource));
        PropertyDescriptor dataMember = GetProperty(source, nameof(BindingSource.DataMember));
        dataSource.SetValue(source, original);
        dataMember.SetValue(source, "First");
        Binding binding = target.DataBindings.Add(nameof(BindingTarget.Value), source, "Value");
        AssertCurrentBinding("original first");

        dataMember.SetValue(source, "Second");
        AssertCurrentBinding("original second");
        dataSource.SetValue(source, replacement);
        Assert.Equal("Second", source.DataMember);
        AssertCurrentBinding("replacement second");

        IComponentChangeService changes = Assert.IsAssignableFrom<IComponentChangeService>(
            surface.GetService(typeof(IComponentChangeService)));
        List<object?> sourcesWhileChanging = [];
        List<ComponentChangedEventArgs> memberChanges = [];
        changes.ComponentChanging += (_, e) =>
        {
            if (e.Component == source && e.Member?.Name == dataMember.Name)
            {
                sourcesWhileChanging.Add(source.DataSource);
            }
        };
        changes.ComponentChanged += (_, e) =>
        {
            if (e.Component == source && e.Member?.Name == dataMember.Name)
            {
                Assert.Null(source.DataSource);
                memberChanges.Add(e);
            }
        };

        host.DestroyComponent(original);
        AssertCurrentBinding("replacement second");
        Assert.Empty(sourcesWhileChanging);
        Assert.Empty(memberChanges);

        target.DataBindings.Remove(binding);
        host.DestroyComponent(replacement);
        Assert.Null(source.DataSource);
        Assert.Empty(source.DataMember);
        Assert.Same(replacement, Assert.Single(sourcesWhileChanging));
        ComponentChangedEventArgs change = Assert.Single(memberChanges);
        Assert.Equal("Second", change.OldValue);
        Assert.Equal(string.Empty, change.NewValue);

        void AssertCurrentBinding(string expected)
        {
            Assert.Same(binding, Assert.Single(target.DataBindings.Cast<Binding>()));
            Assert.True(binding.IsBinding);
            Assert.Equal(expected, target.Value);
        }
    }

    [WinFormsTheory]
    [InlineData(nameof(BindingSource.DataSource))]
    [InlineData(nameof(BindingSource.DataMember))]
    public void BindingSource_UserEditNotifiesProviderOnce(string propertyName)
    {
        // Picking a host source or a table marks the next binding-property edit, not unrelated
        // changes or subsequent programmatic edits, for provider notification.
        using DesignSurface surface = new(typeof(TestRoot));
        IDesignerHost host = GetHost(surface);
        var source = (BindingSource)host.CreateComponent(typeof(BindingSource), "source");
        var candidate = (BindingSource)host.CreateComponent(typeof(BindingSource), "candidate");
        using DataSet data = CreateDataSet("candidate");
        bool pickSource = propertyName == nameof(BindingSource.DataSource);
        if (pickSource)
        {
            candidate.DataSource = data;
            candidate.DataMember = "First";
        }
        else
        {
            source.DataSource = data;
            source.DataMember = "First";
        }

        Assert.IsType<BindingSourceDesigner>(host.GetDesigner(source));

        Mock<DataSourceProviderService> provider = new(MockBehavior.Strict);
        provider.SetupGet(p => p.SupportsAddNewDataSource).Returns(false);
        provider.Setup(p => p.GetDataSources()).Returns(new DataSourceGroupCollection());
        PropertyDescriptor property = GetProperty(source, propertyName);
        host.AddService(typeof(DataSourceProviderService), provider.Object);
        property.SetValue(source, pickSource ? candidate : "Second");
        property.SetValue(source, pickSource ? null : "First");

        Mock<ITypeDescriptorContext> context = new(MockBehavior.Strict);
        context.SetupGet(c => c.Instance).Returns(source);
        context.SetupGet(c => c.Container).Returns(host.Container);
        Mock<IWindowsFormsEditorService> editor = new(MockBehavior.Strict);
        editor.Setup(e => e.CloseDropDown());
        editor.Setup(e => e.DropDownControl(It.IsAny<Control>())).Callback<Control>(control =>
        {
            var tree = Assert.Single(control.Controls.OfType<DesignBindingPicker.BindingPickerTree>());
            if (pickSource)
            {
                var sources = tree.Nodes.OfType<DesignBindingPicker.DataSourceNode>();
                Assert.DoesNotContain(sources, node => node.DataSource == source);
                tree.SetSelectedItem(Assert.Single(sources, node => node.DataSource == candidate));
            }
            else
            {
                tree.SetSelectedItem(Assert.Single(tree.Nodes.Cast<TreeNode>(), node => node.Text == "Second"));
            }
        });
        host.AddService(typeof(IWindowsFormsEditorService), editor.Object);

        using DesignBindingPicker picker = new();
        var selection = Assert.IsType<DesignBinding>(picker.Pick(
            context.Object,
            host,
            showDataSources: pickSource,
            showDataMembers: !pickSource,
            selectListMembers: !pickSource,
            rootDataSource: source.DataSource,
            rootDataMember: string.Empty,
            initialSelectedItem: new DesignBinding(source.DataSource, source.DataMember)));
        Assert.Same(pickSource ? candidate : data, selection.DataSource);
        Assert.Equal(pickSource ? string.Empty : "Second", selection.DataMember);
        editor.Verify(e => e.CloseDropDown(), Times.Once);

        GetProperty(source, nameof(BindingSource.RaiseListChangedEvents)).SetValue(source, false);
        GetProperty(candidate, nameof(BindingSource.DataMember)).SetValue(candidate, string.Empty);

        object? newValue = pickSource ? selection.DataSource : selection.DataMember;
        provider.Setup(p => p.NotifyDataSourceComponentAdded(source)).Callback(() =>
            Assert.Equal(newValue, property.GetValue(source)));
        property.SetValue(source, newValue);
        provider.Verify(p => p.NotifyDataSourceComponentAdded(source), Times.Once);
        property.SetValue(source, pickSource ? null : "First");
        provider.Verify(p => p.NotifyDataSourceComponentAdded(source), Times.Once);
    }

    [WinFormsFact]
    public void BindingNavigator_DesignerSitesAndNotifiesStandardRoles()
    {
        // Creating a navigator in the host sites its items, assigns the standard roles,
        // and announces each role and the item collection to the change service.
        using DesignSurface surface = new(typeof(TestRoot));
        IDesignerHost host = GetHost(surface);
        var navigator = (BindingNavigator)host.CreateComponent(typeof(BindingNavigator));
        var designer = Assert.IsType<BindingNavigatorDesigner>(host.GetDesigner(navigator));
        Mock<INameCreationService> names = new();
        names.Setup(service => service.IsValidName(It.IsAny<string>())).Returns(true);
        host.AddService(typeof(INameCreationService), names.Object);
        IComponentChangeService changes = Assert.IsAssignableFrom<IComponentChangeService>(
            surface.GetService(typeof(IComponentChangeService)));
        List<(string? Member, bool Changing)> notifications = [];
        changes.ComponentChanging += (_, e) =>
        {
            if (e.Component == navigator)
            {
                notifications.Add((e.Member?.Name, true));
            }
        };
        changes.ComponentChanged += (_, e) =>
        {
            if (e.Component == navigator)
            {
                notifications.Add((e.Member?.Name, false));
            }
        };

        designer.InitializeNewComponent(new Dictionary<string, object>());

        Assert.Collection(navigator.Items.Cast<ToolStripItem>(),
            item => Assert.Same(navigator.MoveFirstItem, item),
            item => Assert.Same(navigator.MovePreviousItem, item),
            item => Assert.IsType<ToolStripSeparator>(item),
            item => Assert.Same(navigator.PositionItem, item),
            item => Assert.Same(navigator.CountItem, item),
            item => Assert.IsType<ToolStripSeparator>(item),
            item => Assert.Same(navigator.MoveNextItem, item),
            item => Assert.Same(navigator.MoveLastItem, item),
            item => Assert.IsType<ToolStripSeparator>(item),
            item => Assert.Same(navigator.AddNewItem, item),
            item => Assert.Same(navigator.DeleteItem, item));
        Assert.All(navigator.Items.Cast<ToolStripItem>(), item =>
        {
            string? name = item.Site?.Name;
            Assert.False(string.IsNullOrEmpty(name));
            Assert.Equal(name, item.Name);
            Assert.Same(item, host.Container.Components[name]);
        });

        string[] members =
        [
            nameof(BindingNavigator.Items), nameof(BindingNavigator.MoveFirstItem),
            nameof(BindingNavigator.MovePreviousItem), nameof(BindingNavigator.MoveNextItem),
            nameof(BindingNavigator.MoveLastItem), nameof(BindingNavigator.PositionItem),
            nameof(BindingNavigator.CountItem), nameof(BindingNavigator.AddNewItem), nameof(BindingNavigator.DeleteItem)
        ];
        foreach (string member in members)
        {
            Assert.Collection(notifications.Where(change => change.Member == member),
                change => Assert.True(change.Changing),
                change => Assert.False(change.Changing));
        }
    }

    [WinFormsFact]
    public void BindingNavigator_HostEditsUpdateCountFormatAndClearOnlyRemovedRole()
    {
        // An edited count label becomes the literal design-time format; destroying a
        // hosted role item clears that reference without disturbing its neighbors.
        using DesignSurface surface = new(typeof(TestRoot));
        IDesignerHost host = GetHost(surface);
        var navigator = (BindingNavigator)host.CreateComponent(typeof(BindingNavigator));
        Assert.IsType<BindingNavigatorDesigner>(host.GetDesigner(navigator))
            .InitializeNewComponent(new Dictionary<string, object>());
        ToolStripItem count = Assert.IsType<ToolStripLabel>(navigator.CountItem);
        ToolStripItem next = Assert.IsType<ToolStripButton>(navigator.MoveNextItem);
        ToolStripItem previous = Assert.IsType<ToolStripButton>(navigator.MovePreviousItem);

        const string CountFormat = "Total: {0}";
        GetProperty(count, nameof(ToolStripItem.Text)).SetValue(count, CountFormat);
        Assert.Equal(CountFormat, navigator.CountItemFormat);
        count.Text = "Stale count";
        var source = (BindingSource)host.CreateComponent(typeof(BindingSource));
        source.DataSource = new[] { "first", "second" };
        GetProperty(navigator, nameof(BindingNavigator.BindingSource)).SetValue(navigator, source);
        Assert.Same(source, navigator.BindingSource);
        Assert.Equal(CountFormat, count.Text);

        using (next)
        {
            host.Container.Remove(next);
            Assert.False(next.IsDisposed);
            Assert.Null(navigator.MoveNextItem);
            Assert.DoesNotContain(next, navigator.Items.Cast<ToolStripItem>());
        }

        Assert.Same(previous, navigator.MovePreviousItem);
        Assert.Same(count, navigator.CountItem);
    }

    private static PropertyDescriptor GetProperty(object component, string name)
        => Assert.IsAssignableFrom<PropertyDescriptor>(TypeDescriptor.GetProperties(component)[name]);

    private static IDesignerHost GetHost(DesignSurface surface)
    {
        Assert.True(surface.IsLoaded);
        return Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
    }

    private static DataSet CreateDataSet(string prefix)
    {
        DataSet data = new();
        foreach (string name in new[] { "First", "Second" })
        {
            DataTable table = data.Tables.Add(name);
            table.Columns.Add("Value");
            table.Rows.Add($"{prefix} {name.ToLowerInvariant()}");
        }

        return data;
    }

    /// <summary>
    ///  Receives binding updates without a control handle or a design-time value override.
    /// </summary>
    private sealed class BindingTarget : Component, IBindableComponent
    {
        public BindingTarget() => DataBindings = new(this);

        public BindingContext? BindingContext { get; set; } = new();

        public ControlBindingsCollection DataBindings { get; }

        public string? Value { get; set; }
    }

    /// <summary>
    ///  Supplies a nonvisual root so activation does not install clipboard commands.
    /// </summary>
    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    private sealed class TestRoot : Component
    {
    }

    /// <summary>
    ///  Hosts components without a designer view or menu commands.
    /// </summary>
    private sealed class TestRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology)
            => throw new NotSupportedException();
    }
}
