// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing.Design;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Exercises sizing and item editing through hosted list control designers.
/// </summary>
public class ListControlDesignerInteractionTests
{
    [WinFormsTheory]
    [InlineData(ComboBoxStyle.DropDown)]
    [InlineData(ComboBoxStyle.DropDownList)]
    public void ComboBox_FixedHeightStyle_RemovesOnlyVerticalResizeHandles(ComboBoxStyle style)
    {
        // Switching away from Simple removes the height handles, and switching back restores them.
        using DesignSurface surface = new(typeof(TestRoot));
        IDesignerHost host = GetHost(surface);
        var comboBox = (ComboBox)host.CreateComponent(typeof(ComboBox));
        var designer = Assert.IsType<ComboBoxDesigner>(host.GetDesigner(comboBox));
        PropertyDescriptor dropDownStyle = TypeDescriptor.GetProperties(comboBox)[nameof(ComboBox.DropDownStyle)]!;

        dropDownStyle.SetValue(comboBox, ComboBoxStyle.Simple);
        Assert.Equal(SelectionRules.AllSizeable, designer.SelectionRules & SelectionRules.AllSizeable);

        dropDownStyle.SetValue(comboBox, style);
        Assert.Equal(style, comboBox.DropDownStyle);
        Assert.Equal(
            SelectionRules.LeftSizeable | SelectionRules.RightSizeable,
            designer.SelectionRules & SelectionRules.AllSizeable);

        dropDownStyle.SetValue(comboBox, ComboBoxStyle.Simple);
        Assert.Equal(SelectionRules.AllSizeable, designer.SelectionRules & SelectionRules.AllSizeable);
    }

    [WinFormsTheory]
    [InlineData(typeof(ListBox), true)]
    [InlineData(typeof(ListBox), false)]
    [InlineData(typeof(CheckedListBox), true)]
    [InlineData(typeof(CheckedListBox), false)]
    public void ListBox_IntegralHeight_AllowsPartialRowsWhileFillDocked(Type controlType, bool savedIntegralHeight)
    {
        // Fill docking temporarily permits partial rows without changing the saved IntegralHeight setting.
        using DesignSurface surface = new(typeof(TestRoot));
        IDesignerHost host = GetHost(surface);
        var listBox = (ListBox)host.CreateComponent(controlType);
        Assert.IsType<ListBoxDesigner>(host.GetDesigner(listBox));
        listBox.BorderStyle = BorderStyle.None;
        listBox.Items.AddRange(["One", "Two", "Three"]);
        _ = listBox.Handle;

        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(listBox);
        PropertyDescriptor dock = properties[nameof(Control.Dock)]!;
        PropertyDescriptor integralHeight = properties[nameof(ListBox.IntegralHeight)]!;
        PropertyDescriptor height = properties[nameof(Control.Height)]!;
        int rowHeight = listBox.ItemHeight;

        integralHeight.SetValue(listBox, true);
        height.SetValue(listBox, (2 * rowHeight) + (rowHeight / 2));
        Assert.Equal(2 * rowHeight, listBox.Height);

        dock.SetValue(listBox, DockStyle.Fill);
        Assert.Equal(DockStyle.Fill, listBox.Dock);
        Assert.False(listBox.IntegralHeight);
        Assert.True(Assert.IsType<bool>(integralHeight.GetValue(listBox)));
        integralHeight.SetValue(listBox, savedIntegralHeight);
        Assert.False(listBox.IntegralHeight);
        Assert.Equal(savedIntegralHeight, Assert.IsType<bool>(integralHeight.GetValue(listBox)));

        int dockedHeight = rowHeight + (rowHeight / 2);
        height.SetValue(listBox, dockedHeight);
        Assert.Equal(dockedHeight, listBox.Height);

        dock.SetValue(listBox, DockStyle.None);
        Assert.Equal(DockStyle.None, listBox.Dock);
        Assert.Equal(savedIntegralHeight, listBox.IntegralHeight);
        Assert.Equal(savedIntegralHeight ? rowHeight : dockedHeight, listBox.Height);
    }

    [WinFormsFact]
    public void ListView_TopDocked_LeavesOnlyBottomResizeHandle()
    {
        // Docking a ListView to the top prevents moving its top edge while leaving its height adjustable.
        using DesignSurface surface = new(typeof(TestRoot));
        IDesignerHost host = GetHost(surface);
        var listView = (ListView)host.CreateComponent(typeof(ListView));
        var designer = Assert.IsType<ListViewDesigner>(host.GetDesigner(listView));
        PropertyDescriptor dock = TypeDescriptor.GetProperties(listView)[nameof(Control.Dock)]!;

        Assert.Equal(SelectionRules.AllSizeable, designer.SelectionRules & SelectionRules.AllSizeable);

        dock.SetValue(listView, DockStyle.Top);
        Assert.Equal(SelectionRules.BottomSizeable, designer.SelectionRules & SelectionRules.AllSizeable);
    }

    [WinFormsTheory]
    [InlineData(typeof(ComboBox))]
    [InlineData(typeof(ListBox))]
    [InlineData(typeof(CheckedListBox))]
    [InlineData(typeof(ListView))]
    public void ItemsAction_EditsOnlyTheOwningControl(Type controlType)
    {
        // Invoke the advertised action with a non-modal editor and keep a same-type peer untouched.
        using DesignSurface surface = new(typeof(TestRoot));
        IDesignerHost host = GetHost(surface);
        var services = (IServiceContainer)surface.GetService(typeof(IServiceContainer))!;
        services.AddService(typeof(IUIService), new Mock<IUIService>(MockBehavior.Strict).Object);

        IComponent target = host.CreateComponent(controlType);
        IComponent peer = host.CreateComponent(controlType);
        var designer = Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(target));
        IList targetItems = GetItems(target);
        IList peerItems = GetItems(peer);
        object original = CreateItem(target, "Target");
        object peerItem = CreateItem(peer, "Peer");
        targetItems.Add(original);
        peerItems.Add(peerItem);

        DesignerActionList owner = Assert.Single(designer.ActionLists.Cast<DesignerActionList>());
        Assert.Same(target, owner.Component);
        DesignerActionMethodItem action = Assert.Single(
            owner.GetSortedActionItems().OfType<DesignerActionMethodItem>(),
            item => item.MemberName == nameof(ListControlUnboundActionList.InvokeItemsDialog));

        var provider = new ItemsEditorProvider(target);
        TypeDescriptor.AddProvider(provider, target);
        try
        {
            Assert.IsType<NonModalItemsEditor>(
                TypeDescriptor.GetProperties(target)[nameof(ListBox.Items)]!.GetEditor(typeof(UITypeEditor)));
            action.Invoke();
        }
        finally
        {
            TypeDescriptor.RemoveProvider(provider, target);
        }

        Assert.Collection(
            GetItems(target).Cast<object>(),
            item => Assert.Same(original, item),
            item => Assert.Equal(NonModalItemsEditor.AddedText, item is ListViewItem listViewItem ? listViewItem.Text : item));
        Assert.Same(peerItem, Assert.Single(GetItems(peer).Cast<object>()));
    }

    [WinFormsTheory]
    [InlineData(typeof(ComboBox))]
    [InlineData(typeof(ListBox))]
    [InlineData(typeof(CheckedListBox))]
    public void UnboundList_ChangingBindingProperties_PreservesItems(Type controlType)
    {
        // Setting binding members or reaffirming a null source must not discard manually entered items.
        using DesignSurface surface = new(typeof(TestRoot));
        IDesignerHost host = GetHost(surface);
        var list = (ListControl)host.CreateComponent(controlType);
        object first = new { Name = "First", Id = 1 };
        object second = new { Name = "Second", Id = 2 };
        GetItems(list).Add(first);
        GetItems(list).Add(second);

        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(list);
        Assert.Empty(list.DisplayMember);
        properties[nameof(ListControl.ValueMember)]!.SetValue(list, "Id");
        Assert.Equal("Id", list.ValueMember);
        AssertItemsPreserved();

        properties[nameof(ListControl.DisplayMember)]!.SetValue(list, "Name");
        Assert.Equal("Name", list.DisplayMember);
        AssertItemsPreserved();

        properties[nameof(ListControl.DataSource)]!.SetValue(list, null);
        Assert.Null(list.DataSource);
        AssertItemsPreserved();

        void AssertItemsPreserved() =>
            Assert.Collection(GetItems(list).Cast<object>(), item => Assert.Same(first, item), item => Assert.Same(second, item));
    }

    private static IDesignerHost GetHost(DesignSurface surface)
        => Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));

    private static IList GetItems(IComponent component) => component switch
    {
        ComboBox comboBox => comboBox.Items,
        ListBox listBox => listBox.Items,
        ListView listView => listView.Items,
        _ => throw new ArgumentException("Expected a list control.", nameof(component))
    };

    private static object CreateItem(object component, string text)
        => component is ListView ? new ListViewItem(text) : text;

    /// <summary>
    ///  Hosts the real control designers without activating a document designer.
    /// </summary>
    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    private sealed class TestRoot : Component;

    /// <summary>
    ///  Provides a root designer that requires no visual design surface.
    /// </summary>
    private sealed class TestRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology)
            => throw new NotSupportedException();
    }

    /// <summary>
    ///  Replaces only the Items editor on the target component.
    /// </summary>
    private sealed class ItemsEditorProvider(IComponent component)
        : TypeDescriptionProvider(TypeDescriptor.GetProvider(component))
    {
        /// <inheritdoc />
        public override ICustomTypeDescriptor GetTypeDescriptor(Type objectType, object? instance)
            => new ItemsEditorDescriptor(base.GetTypeDescriptor(objectType, instance)!);
    }

    /// <summary>
    ///  Keeps the real Items property and supplies a test editor for it.
    /// </summary>
    private sealed class ItemsEditorDescriptor(ICustomTypeDescriptor parent) : CustomTypeDescriptor(parent)
    {
        /// <inheritdoc />
        public override PropertyDescriptorCollection GetProperties() => GetProperties(null);

        /// <inheritdoc />
        public override PropertyDescriptorCollection GetProperties(Attribute[]? attributes)
        {
            PropertyDescriptorCollection properties = base.GetProperties(attributes);
            return new PropertyDescriptorCollection(
            [
                .. properties.Cast<PropertyDescriptor>().Select(property => property.Name == nameof(ListBox.Items)
                    ? TypeDescriptor.CreateProperty(
                        property.ComponentType, property, new EditorAttribute(typeof(NonModalItemsEditor), typeof(UITypeEditor)))
                    : property)
            ]);
        }
    }

    /// <summary>
    ///  Adds an item to the collection supplied by the action without opening a dialog.
    /// </summary>
    public sealed class NonModalItemsEditor : UITypeEditor
    {
        internal const string AddedText = "Added through the action";

        /// <inheritdoc />
        public override object? EditValue(ITypeDescriptorContext? context, IServiceProvider provider, object? value)
        {
            Assert.NotNull(context);
            Assert.Equal(nameof(ListBox.Items), context.PropertyDescriptor!.Name);
            Assert.Same(GetItems(Assert.IsAssignableFrom<IComponent>(context.Instance)), value);
            var items = Assert.IsAssignableFrom<IList>(value);
            items.Add(CreateItem(context.Instance!, AddedText));
            return value;
        }
    }
}
