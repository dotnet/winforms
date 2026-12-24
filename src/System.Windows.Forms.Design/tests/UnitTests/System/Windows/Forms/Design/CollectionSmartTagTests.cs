// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms.Design.Behavior;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Exercises collection smart tags in a designer host without displaying the editors.
/// </summary>
public class CollectionSmartTagTests
{
    private const string ImageKey = "entry";
    private const string InheritedName = "inheritedControl";

    // Scenario: Editing the selected tree stages changes in a copy; accepting applies them and cancel keeps the originals.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TreeView_EditNodes_AppliesOnlyAcceptedChangesAndKeepsImageBindings(bool accept)
    {
        using DesignSurface surface = new(typeof(RootComponent));
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var otherTree = (TreeView)host.CreateComponent(typeof(TreeView));
        TreeNode otherNode = otherTree.Nodes.Add("Other tree");
        var tree = (TreeView)host.CreateComponent(typeof(TreeView));
        using ImageList images = new();
        AddImage(images, ImageKey);
        TreeNode parent = tree.Nodes.Add("Original parent");
        TreeNode child = parent.Nodes.Add("Original child");
        parent.ImageKey = ImageKey;
        child.SelectedImageIndex = 0;

        var actions = Assert.IsType<TreeViewActionList>(SelectAndGetActionList(surface, tree));
        FindPropertyAction(actions, nameof(TreeViewActionList.ImageList));
        actions.ImageList = images;
        EditCollection(
            host,
            actions,
            nameof(TreeViewActionList.InvokeNodesDialog),
            nameof(TreeView.Nodes),
            typeof(TreeNodeCollectionEditor),
            dialog =>
            {
                var editorTree = Assert.IsType<TreeView>(Assert.Single(dialog.Controls.Find("treeView1", searchAllChildren: true)));
                Assert.Same(images, editorTree.ImageList);
                TreeNode editorParent = Assert.Single(editorTree.Nodes.Cast<TreeNode>());
                Assert.NotSame(parent, editorParent);
                Assert.Equal(parent.Text, editorParent.Text);
                Assert.Equal(ImageKey, editorParent.ImageKey);
                TreeNode editorChild = Assert.Single(editorParent.Nodes.Cast<TreeNode>());
                Assert.NotSame(child, editorChild);
                Assert.Equal(child.Text, editorChild.Text);
                Assert.Equal(0, editorChild.SelectedImageIndex);
                editorParent.Text = "Edited parent";
                editorChild.Text = "Edited child";
            },
            accept);

        TreeNode savedParent = Assert.Single(tree.Nodes.Cast<TreeNode>());
        TreeNode savedChild = Assert.Single(savedParent.Nodes.Cast<TreeNode>());
        if (!accept)
        {
            Assert.Same(parent, savedParent);
            Assert.Same(child, savedChild);
        }

        Assert.Equal(accept ? "Edited parent" : "Original parent", savedParent.Text);
        Assert.Equal(accept ? "Edited child" : "Original child", savedChild.Text);
        Assert.Same(images, tree.ImageList);
        Assert.Equal(0, images.Images.IndexOfKey(savedParent.ImageKey));
        Assert.Equal(0, savedChild.SelectedImageIndex);
        Assert.Same(otherNode, Assert.Single(otherTree.Nodes));
    }

    // Scenario: Each list collection action opens the selected list's collection and cancel leaves its contents linked.
    [WinFormsTheory]
    [InlineData(nameof(ListViewActionList.InvokeItemsDialog), nameof(ListView.Items), typeof(ListViewItemCollectionEditor))]
    [InlineData(nameof(ListViewActionList.InvokeColumnsDialog), nameof(ListView.Columns), typeof(ColumnHeaderCollectionEditor))]
    [InlineData(nameof(ListViewActionList.InvokeGroupsDialog), nameof(ListView.Groups), typeof(ListViewGroupCollectionEditor))]
    public void ListView_EditCollection_CancelKeepsContentsAndImageBindings(string actionName, string propertyName, Type editorType)
    {
        using DesignSurface surface = new(typeof(RootComponent));
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var otherList = (ListView)host.CreateComponent(typeof(ListView));
        ListViewItem otherItem = otherList.Items.Add("Other list");
        var list = (ListView)host.CreateComponent(typeof(ListView));
        using ImageList smallImages = new();
        using ImageList largeImages = new();
        AddImage(smallImages, "column");
        AddImage(smallImages, ImageKey);
        AddImage(largeImages, ImageKey);
        ListViewGroup group = list.Groups.Add("group", "Group");
        ListViewItem item = list.Items.Add("Item", ImageKey);
        item.Group = group;
        ColumnHeader column = list.Columns.Add("Column");
        column.ImageIndex = 0;

        var actions = Assert.IsType<ListViewActionList>(SelectAndGetActionList(surface, list));
        FindPropertyAction(actions, nameof(ListViewActionList.SmallImageList));
        FindPropertyAction(actions, nameof(ListViewActionList.LargeImageList));
        actions.SmallImageList = smallImages;
        actions.LargeImageList = largeImages;

        EditCollection(host, actions, actionName, propertyName, editorType);

        Assert.Same(item, Assert.Single(list.Items));
        Assert.Equal("Item", item.Text);
        Assert.Same(group, item.Group);
        Assert.Same(group, Assert.Single(list.Groups));
        Assert.Equal("Group", group.Header);
        Assert.Same(column, Assert.Single(list.Columns));
        Assert.Equal("Column", column.Text);
        Assert.Same(smallImages, list.SmallImageList);
        Assert.Same(largeImages, list.LargeImageList);
        Assert.Same(largeImages, item.ImageList);
        Assert.Equal(0, item.ImageList!.Images.IndexOfKey(item.ImageKey));
        FindPropertyAction(actions, nameof(ListViewActionList.View));
        actions.View = View.SmallIcon;
        Assert.Same(smallImages, item.ImageList);
        Assert.Equal(1, item.ImageList!.Images.IndexOfKey(item.ImageKey));
        Assert.Same(smallImages, column.ImageList);
        Assert.Equal(0, column.ImageIndex);
        Assert.Same(otherItem, Assert.Single(otherList.Items));
    }

    // Scenario: The hosted designer hides the smart tag on an inherited read-only tree or list without editing it.
    [WinFormsTheory]
    [InlineData(typeof(TreeView), nameof(TreeView.Nodes), nameof(TreeView.ImageList))]
    [InlineData(typeof(ListView), nameof(ListView.Items), nameof(ListView.SmallImageList))]
    public void InheritedReadOnlyControl_HidesCollectionSmartTag(Type controlType, string collectionName, string imageListName)
    {
        using DesignSurface surface = new(typeof(RootComponent));
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        Mock<IInheritanceService> inheritance = new();
        inheritance.Setup(service => service.GetInheritanceAttribute(It.IsAny<IComponent>()))
            .Returns((IComponent component) => component.Site?.Name == InheritedName
                ? InheritanceAttribute.InheritedReadOnly
                : InheritanceAttribute.NotInherited);
        host.AddService(typeof(IInheritanceService), inheritance.Object);
        var editable = (Control)host.CreateComponent(controlType);
        var inherited = (Control)host.CreateComponent(controlType, InheritedName);
        object entry = inherited switch
        {
            TreeView tree => tree.Nodes.Add("Inherited node"),
            ListView list => list.Items.Add("Inherited item"),
            _ => throw new ArgumentOutOfRangeException(nameof(controlType))
        };

        using DesignerFrame frame = new(host.RootComponent.Site!);
        using BehaviorService behavior = new(surface, frame);
        host.AddService(typeof(BehaviorService), behavior);
        using DesignerActionService actionService = new(surface);
        using MenuCommandService menu = new(surface);
        using DesignerActionUI actionUI = new(surface, new Adorner());
        behavior.DesignerActionUI = actionUI;
        var selection = (ISelectionService)surface.GetService(typeof(ISelectionService))!;

        selection.SetSelectedComponents(new[] { editable }, SelectionTypes.Replace);
        var editableDesigner = Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(editable));
        Assert.Single(editableDesigner.GetGlyphs(GlyphSelectionType.SelectedPrimary).OfType<DesignerActionGlyph>());
        Assert.False(TypeDescriptor.GetProperties(editable)[imageListName]!.IsReadOnly);
        DesignerActionList editableActions = Assert.Single(actionService.GetComponentActions(editable).Cast<DesignerActionList>());
        string[] editableVerbs = editableActions.GetSortedActionItems()
            .OfType<DesignerActionMethodItem>()
            .Select(action => action.DisplayName!)
            .ToArray();
        Assert.NotEmpty(editableVerbs);
        Assert.All(editableVerbs, name => Assert.Contains(menu.Verbs.Cast<DesignerVerb>(), verb => verb.Text == name));

        selection.SetSelectedComponents(new[] { inherited }, SelectionTypes.Replace);
        var inheritedDesigner = Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(inherited));
        Assert.Empty(inheritedDesigner.GetGlyphs(GlyphSelectionType.SelectedPrimary).OfType<DesignerActionGlyph>());
        Assert.Null(actionUI.GetDesignerActionGlyph(inherited));
        Assert.All(editableVerbs, name => Assert.DoesNotContain(menu.Verbs.Cast<DesignerVerb>(), verb => verb.Text == name));
        Assert.Equal(InheritanceAttribute.InheritedReadOnly, TypeDescriptor.GetAttributes(inherited)[typeof(InheritanceAttribute)]);
        Assert.True(TypeDescriptor.GetProperties(inherited)[imageListName]!.IsReadOnly);
        PropertyDescriptor collection = TypeDescriptor.GetProperties(inherited)[collectionName]!;
        Assert.Same(entry, Assert.Single(Assert.IsAssignableFrom<global::System.Collections.IList>(collection.GetValue(inherited))));
    }

    private static DesignerActionList SelectAndGetActionList(DesignSurface surface, Control control)
    {
        var selection = (ISelectionService)surface.GetService(typeof(ISelectionService))!;
        selection.SetSelectedComponents(new[] { control }, SelectionTypes.Replace);
        var selected = Assert.IsAssignableFrom<IComponent>(selection.PrimarySelection);
        Assert.Same(control, selected);
        using DesignerActionService service = new(surface);
        DesignerActionList actions = Assert.Single(service.GetComponentActions(selected).Cast<DesignerActionList>());
        Assert.Same(control, actions.Component);

        return actions;
    }

    private static void FindPropertyAction(DesignerActionList actions, string propertyName)
        => Assert.Single(actions.GetSortedActionItems().OfType<DesignerActionPropertyItem>(), item => item.MemberName == propertyName);

    private static void EditCollection(
        IDesignerHost host,
        DesignerActionList actions,
        string methodName,
        string propertyName,
        Type editorType,
        Action<Form>? inspect = null,
        bool accept = false)
    {
        PropertyDescriptor property = TypeDescriptor.GetProperties(actions.Component!)[propertyName]!;
        object? collection = property.GetValue(actions.Component);
        Assert.NotNull(collection);

        Mock<IUIService> uiService = new(MockBehavior.Strict);
        uiService.Setup(service => service.CanShowComponentEditor(It.IsAny<object>())).Returns(false);
        uiService.Setup(service => service.ShowDialog(It.IsAny<Form>())).Returns((Form dialog) =>
        {
            Assert.False(dialog.Visible);
            Assert.True(host.InTransaction);
            Assert.IsType(editorType, (object)dialog.TestAccessor.Dynamic._editor);
            PropertyDescriptor editValue = TypeDescriptor.GetProperties(dialog)["EditValue"]!;
            Assert.Same(collection, editValue.GetValue(dialog));
            inspect?.Invoke(dialog);
            var button = Assert.IsType<Button>(accept ? dialog.AcceptButton : dialog.CancelButton);
            Assert.True(button.Enabled);
            // PerformClick requires visibility; invoke the managed button handler without showing the form.
            typeof(Button).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(button, [EventArgs.Empty]);

            Assert.Equal(accept ? DialogResult.OK : DialogResult.Cancel, dialog.DialogResult);
            return dialog.DialogResult;
        });

        List<bool> commits = [];
        host.TransactionClosed += (_, e) => commits.Add(e.TransactionCommitted);
        host.AddService(typeof(IUIService), uiService.Object);
        DesignerActionMethodItem action = Assert.Single(
            actions.GetSortedActionItems().OfType<DesignerActionMethodItem>(), item => item.MemberName == methodName);
        action.Invoke();
        uiService.Verify(service => service.ShowDialog(It.IsAny<Form>()), Times.Once);
        Assert.Equal(accept, Assert.Single(commits));
        Assert.False(host.InTransaction);
    }

    private static void AddImage(ImageList images, string key)
    {
        using Bitmap bitmap = new(1, 1);
        _ = images.Handle;
        images.Images.Add(key, bitmap);
    }

    /// <summary>
    ///  Hosts controls without the document designer's clipboard commands.
    /// </summary>
    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private sealed class RootComponent : Component;

    /// <summary>
    ///  Provides the root designer contract without displaying a designer view.
    /// </summary>
    private sealed class RootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }
}
