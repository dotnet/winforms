// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Windows.Forms.Design.Behavior;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Tests the insertion and selection paths of ToolStrip designers without showing designer UI.
/// </summary>
public class ToolStripTemplateInsertionTests
{
    [WinFormsTheory]
    [InlineData(typeof(ToolStripButton))]
    [InlineData(typeof(ToolStripComboBox))]
    public void TemplateTypeChoice_InsertsAndSelectsHostedItem(Type itemType)
    {
        // Choosing a type inserts a sited item before the placeholder and selects it.
        using TestDesignSurface surface = new();
        IDesignerHost host = surface.Host;
        using DesignerFrame frame = new(host.RootComponent.Site!) { Visible = false };
        using BehaviorService behavior = new(surface, frame);
        using SelectionManager selectionManager = new(surface, behavior);
        host.AddService(typeof(SelectionManager), selectionManager);
        try
        {
            ToolStrip strip = CreateStrip<ToolStrip>(host);
            var designer = Assert.IsType<ToolStripDesigner>(host.GetDesigner(strip));
            ToolStripLabel existing = new("Existing");
            strip.Items.Add(existing);
            designer.AddNewTemplateNode();
            DesignerToolStripControlHost placeholder = designer.EditorNode;
            var splitButton = Assert.IsType<ToolStripSplitButton>(Assert.Single(designer.EditorToolStrip.Items.Cast<ToolStripItem>()));
            ItemTypeToolStripMenuItem choice = Assert.Single(
                splitButton.DropDownItems.OfType<ItemTypeToolStripMenuItem>(),
                item => item.ItemType == itemType);
            bool? committed = null;
            host.TransactionClosed += (_, e) => committed = e.TransactionCommitted;

            choice.PerformClick();

            using var image = strip.Items.OfType<ToolStripButton>().FirstOrDefault()?.Image;
            ToolStripItem inserted = strip.Items[1];
            Assert.IsType(itemType, inserted);
            Assert.Equal<ToolStripItem>([existing, inserted, placeholder], strip.Items.Cast<ToolStripItem>());
            Assert.Same(strip, inserted.Owner);
            Assert.Same(host.Container, inserted.Site?.Container);
            Assert.IsAssignableFrom<ToolStripItemDesigner>(host.GetDesigner(inserted));
            Assert.Same(inserted, surface.Selection.PrimarySelection);
            Assert.True(committed);
            Assert.False(splitButton.DropDown.Visible);
        }
        finally
        {
            host.RemoveService(typeof(SelectionManager));
        }
    }

    [WinFormsTheory]
    [InlineData("Export", typeof(ToolStripMenuItem))]
    [InlineData("-", typeof(ToolStripSeparator))]
    public void NestedTemplateCommit_InsertsInImmediateDropDown(string text, Type itemType)
    {
        // Typing a label or a separator adds the right item to the submenu, not its ancestor.
        using TestDesignSurface surface = new();
        IDesignerHost host = surface.Host;
        var parent = (ToolStripMenuItem)host.CreateComponent(typeof(ToolStripMenuItem));
        var submenu = (ToolStripMenuItem)host.CreateComponent(typeof(ToolStripMenuItem));
        MenuStrip strip = CreateStrip<MenuStrip>(host);
        strip.Items.Add(parent);
        parent.DropDownItems.Add(submenu);
        submenu.DropDownDirection = ToolStripDropDownDirection.BelowRight;
        var designer = Assert.IsType<ToolStripMenuItemDesigner>(host.GetDesigner(submenu));
        ToolStripLabel existing = new("Existing");
        submenu.DropDownItems.Add(existing);
        designer.AddNewTemplateNode(submenu.DropDown);
        var placeholder = Assert.IsType<DesignerToolStripControlHost>(submenu.DropDownItems[1]);
        var editor = Assert.IsType<ToolStripTemplateNode.TransparentToolStrip>(placeholder.Control);

        editor.TemplateNode.FocusEditor(null);
        editor.TemplateNode.EditBox.Text = text;
        editor.TemplateNode.Commit(enterKeyPressed: false, tabKeyPressed: true);

        ToolStripItem inserted = submenu.DropDownItems[1];
        Assert.IsType(itemType, inserted);
        Assert.Equal<ToolStripItem>([existing, inserted, placeholder], submenu.DropDownItems.Cast<ToolStripItem>());
        Assert.Same(submenu, Assert.Single(parent.DropDownItems.Cast<ToolStripItem>()));
        Assert.Same(parent, Assert.Single(strip.Items.Cast<ToolStripItem>()));
        Assert.Same(submenu.DropDown, inserted.Owner);
        Assert.Same(submenu, submenu.DropDown.OwnerItem);
        Assert.Same(parent, parent.DropDown.OwnerItem);
        Assert.Same(strip, designer.GetMainToolStrip());
        Assert.Same(host.Container, inserted.Site?.Container);
        Assert.Same(inserted, surface.Selection.PrimarySelection);
        Assert.Contains(inserted, designer.AssociatedComponents.Cast<ToolStripItem>());
        Assert.DoesNotContain(placeholder, designer.AssociatedComponents.Cast<ToolStripItem>());
        if (inserted is ToolStripMenuItem)
        {
            Assert.Equal(text, inserted.Text);
        }

        Assert.False(parent.DropDown.Visible);
        Assert.False(submenu.DropDown.Visible);
    }

    [WinFormsFact]
    public void ItemDesignerDefaultAction_OpensEventHandlerWithoutClickingItem()
    {
        // The designer opens the selected item's Click handler; runtime activation raises Click instead.
        using TestDesignSurface surface = new();
        IDesignerHost host = surface.Host;
        var item = (ToolStripButton)host.CreateComponent(typeof(ToolStripButton));
        ToolStrip strip = CreateStrip<ToolStrip>(host);
        strip.Items.Add(item);
        var designer = Assert.IsAssignableFrom<ToolStripItemDesigner>(host.GetDesigner(item));
        surface.Selection.SetSelectedComponents(new[] { item }, SelectionTypes.Replace);
        const string HandlerName = "ToolStripButton_Click";
        Mock<PropertyDescriptor> eventProperty = new(nameof(item.Click), Array.Empty<Attribute>());
        Mock<IEventBindingService> binding = new();
        binding.Setup(service => service.GetEventProperty(It.Is<EventDescriptor>(descriptor => descriptor.Name == nameof(item.Click))))
            .Returns(eventProperty.Object);
        binding.Setup(service => service.CreateUniqueMethodName(item, It.Is<EventDescriptor>(descriptor => descriptor.Name == nameof(item.Click))))
            .Returns(HandlerName);
        host.AddService(typeof(IEventBindingService), binding.Object);
        int designerClicks = 0;
        item.Click += (_, _) => designerClicks++;

        designer.DoDefaultAction();

        eventProperty.Verify(property => property.SetValue(item, HandlerName), Times.Once);
        binding.Verify(service => service.ShowCode(item, It.Is<EventDescriptor>(descriptor => descriptor.Name == nameof(item.Click))), Times.Once);
        Assert.Equal(0, designerClicks);

        using ToolStrip runtimeStrip = new() { Visible = false };
        ToolStripButton runtimeItem = new();
        runtimeStrip.Items.Add(runtimeItem);
        int runtimeClicks = 0;
        runtimeItem.Click += (_, _) => runtimeClicks++;

        runtimeItem.PerformClick();

        Assert.Equal(1, runtimeClicks);
        binding.Verify(service => service.ShowCode(item, It.IsAny<EventDescriptor>()), Times.Once);
    }

    private static T CreateStrip<T>(IDesignerHost host) where T : ToolStrip
    {
        var strip = (T)host.CreateComponent(typeof(T));
        strip.CanOverflow = false;
        strip.Visible = false;

        return strip;
    }

    /// <summary>
    ///  Hosts the real designers without command, activation, or selection listeners that could show UI.
    /// </summary>
    private sealed class TestDesignSurface : DesignSurface
    {
        public TestDesignSurface()
        {
            object[] selected = [];
            Mock<ISelectionService> selection = new();
            selection.SetupGet(service => service.PrimarySelection).Returns(() => selected.FirstOrDefault());
            selection.Setup(service => service.GetSelectedComponents()).Returns(() => selected);
            selection.Setup(service => service.SetSelectedComponents(It.IsAny<ICollection>(), It.IsAny<SelectionTypes>()))
                .Callback<ICollection?, SelectionTypes>((items, _) => selected = items?.Cast<object>().ToArray() ?? []);
            selection.Setup(service => service.SetSelectedComponents(It.IsAny<ICollection>()))
                .Callback<ICollection?>(items => selected = items?.Cast<object>().ToArray() ?? []);

            // Do not install DocumentDesigner or CommandSet, which can read the system clipboard.
            ServiceContainer.RemoveService(typeof(ISelectionService));
            ServiceContainer.AddService(typeof(ISelectionService), selection.Object);
            ServiceContainer.AddService(typeof(IDesignerEventService), Mock.Of<IDesignerEventService>());
            ServiceContainer.AddService(typeof(IMenuCommandService), Mock.Of<IMenuCommandService>());
            Selection = selection.Object;
            BeginLoad(typeof(TestRoot));
            Assert.Empty(LoadErrors);
            Host = Assert.IsAssignableFrom<IDesignerHost>(GetService(typeof(IDesignerHost)));
        }

        public ISelectionService Selection { get; }

        public IDesignerHost Host { get; }
    }

    /// <summary>
    ///  Provides the control root required by the selection manager without a document designer.
    /// </summary>
    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    private sealed class TestRoot : Control
    {
    }

    /// <summary>
    ///  Supplies a minimal root designer for the hidden surface.
    /// </summary>
    private sealed class TestRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }
}
