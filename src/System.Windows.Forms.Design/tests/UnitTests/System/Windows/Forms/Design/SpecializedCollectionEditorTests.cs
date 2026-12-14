// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.ComponentModel.Design.Serialization;
using System.Drawing;
using Moq;
using Moq.Protected;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Exercises the specialized collection editors with their actual WinForms collections.
/// </summary>
public class SpecializedCollectionEditorTests : CollectionEditor
{
    public SpecializedCollectionEditorTests() : base(typeof(object[]))
    {
    }

    // Scenario: The group editor enables reordering only when the selected item has a neighbor in that direction.
    [WinFormsTheory]
    [InlineData(0, -1, false, false, false)]
    [InlineData(1, 0, false, false, true)]
    [InlineData(3, 0, false, true, true)]
    [InlineData(3, 1, true, true, true)]
    [InlineData(3, 2, true, false, true)]
    public void Groups_Selection_UpdatesReorderAndRemoveButtons(
        int count, int selectedIndex, bool canMoveUp, bool canMoveDown, bool canRemove)
    {
        using ListView listView = new();
        for (int i = 0; i < count; i++)
        {
            listView.Groups.Add(new ListViewGroup { Name = $"group{i}" });
        }

        Harness harness = new();
        ListViewGroupCollectionEditor editor = new(typeof(ListViewGroupCollection));

        harness.Edit(editor, listView, listView.Groups, form =>
        {
            ListBox listBox = GetListBox(form);
            Assert.Equal(count, listBox.Items.Count);
            SelectOnly(listBox, selectedIndex);
            Assert.Equal(canMoveUp, GetButton(form, "upButton").Enabled);
            Assert.Equal(canMoveDown, GetButton(form, "downButton").Enabled);
            Assert.Equal(canRemove, GetButton(form, "removeButton").Enabled);
            Click(form, "cancelButton");
        });
    }

    // Scenario: Adding and moving a group commits the new order without changing existing item-to-group ownership.
    [WinFormsFact]
    public void Groups_AddAndMoveThenAccept_PreservesNamesAndOwnership()
    {
        using ListView listView = new();
        ListViewGroup first = new() { Name = "ListViewGroup1" };
        ListViewGroup last = new() { Name = "ListViewGroup3" };
        listView.Groups.AddRange([first, last]);
        ListViewItem item = new("item") { Group = first };
        listView.Items.Add(item);
        Harness harness = new();
        ListViewGroupCollectionEditor editor = new(typeof(ListViewGroupCollection));
        ListViewGroup? created = null;

        object? result = harness.Edit(editor, listView, listView.Groups, form =>
        {
            ListBox listBox = GetListBox(form);
            Click(form, "addButton");
            Assert.Equal(2, listBox.SelectedIndex);
            created = Assert.IsType<ListViewGroup>(SelectedValue(listBox));
            Assert.Equal("ListViewGroup2", created.Name);
            Assert.Same(listView, created.ListView);

            Click(form, "upButton");
            Assert.Equal(1, listBox.SelectedIndex);
            Assert.Same(created, SelectedValue(listBox));
            Click(form, "okButton");
        });

        Assert.Same(listView.Groups, result);
        Assert.NotNull(created);
        Assert.Equal(new[] { first, created, last }, listView.Groups.Cast<ListViewGroup>());
        Assert.All(listView.Groups.Cast<ListViewGroup>(), group => Assert.Same(listView, group.ListView));
        Assert.Same(listView, item.ListView);
        Assert.Same(first, item.Group);
        Assert.Contains(item, first.Items.Cast<ListViewItem>());
        harness.AssertCommitted();
    }

    // Scenario: Cancelling after adding and removing groups restores the original groups and detaches the new group.
    [WinFormsFact]
    public void Groups_AddAndRemoveThenCancel_RestoresOriginalGroups()
    {
        using ListView listView = new();
        ListViewGroup first = new() { Name = "first" };
        ListViewGroup last = new() { Name = "last" };
        listView.Groups.AddRange([first, last]);
        Harness harness = new();
        ListViewGroupCollectionEditor editor = new(typeof(ListViewGroupCollection));
        ListViewGroup? created = null;

        harness.Edit(editor, listView, listView.Groups, form =>
        {
            ListBox listBox = GetListBox(form);
            Click(form, "addButton");
            created = Assert.IsType<ListViewGroup>(SelectedValue(listBox));
            Assert.Same(listView, created.ListView);
            SelectOnly(listBox, 0);
            Click(form, "removeButton");
            Assert.Equal(0, listBox.SelectedIndex);
            Click(form, "cancelButton");
        });

        Assert.Equal(new[] { first, last }, listView.Groups.Cast<ListViewGroup>());
        Assert.Same(listView, first.ListView);
        Assert.Same(listView, last.ListView);
        Assert.NotNull(created);
        Assert.Null(created.ListView);
        harness.AssertCanceled();
    }

    // Scenario: Removing a multi-selection commits only the unselected group and restores selection to its remaining neighbor.
    [WinFormsFact]
    public void Groups_RemoveMultipleThenAccept_KeepsUnselectedGroup()
    {
        using ListView listView = new();
        ListViewGroup first = new() { Name = "first" };
        ListViewGroup middle = new() { Name = "middle" };
        ListViewGroup last = new() { Name = "last" };
        listView.Groups.AddRange([first, middle, last]);
        Harness harness = new();
        ListViewGroupCollectionEditor editor = new(typeof(ListViewGroupCollection));

        harness.Edit(editor, listView, listView.Groups, form =>
        {
            ListBox listBox = GetListBox(form);
            listBox.ClearSelected();
            listBox.SetSelected(0, true);
            listBox.SetSelected(2, true);
            Assert.Equal(2, listBox.SelectedItems.Count);
            Click(form, "removeButton");
            Assert.Single(listBox.Items);
            Assert.Equal(0, listBox.SelectedIndex);
            Assert.Same(middle, SelectedValue(listBox));
            Click(form, "okButton");
        });

        Assert.Same(middle, Assert.Single(listView.Groups.Cast<ListViewGroup>()));
        Assert.Same(listView, middle.ListView);
        Assert.Null(first.ListView);
        Assert.Null(last.ListView);
        harness.AssertCommitted();
    }

    // Scenario: Adding and reordering list items in a designer keeps their ListView and group associations.
    [WinFormsFact]
    public void Items_AddAndMoveThenAccept_PreservesItemOwnership()
    {
        using ListView listView = new();
        SetDesignMode(listView);
        ListViewGroup group = new() { Name = "group" };
        listView.Groups.Add(group);
        ListViewItem first = new("first") { Group = group };
        ListViewItem last = new("last") { Group = group };
        listView.Items.AddRange([first, last]);
        Harness harness = new();
        ListViewItemCollectionEditor editor = new(typeof(ListView.ListViewItemCollection));
        ListViewItem? created = null;

        harness.Edit(editor, listView, listView.Items, form =>
        {
            ListBox listBox = GetListBox(form);
            Click(form, "addButton");
            created = Assert.IsType<ListViewItem>(SelectedValue(listBox));
            Assert.Equal(2, listBox.SelectedIndex);
            Assert.Same(listView, created.ListView);
            SelectOnly(listBox, 1);
            Click(form, "upButton");
            Assert.Equal(0, listBox.SelectedIndex);
            Assert.Same(last, SelectedValue(listBox));
            Click(form, "okButton");
        });

        Assert.NotNull(created);
        Assert.Equal(new[] { last, first, created }, listView.Items.Cast<ListViewItem>());
        Assert.All(listView.Items.Cast<ListViewItem>(), item => Assert.Same(listView, item.ListView));
        Assert.Same(group, first.Group);
        Assert.Same(group, last.Group);
        Assert.Contains(first, group.Items.Cast<ListViewItem>());
        Assert.Contains(last, group.Items.Cast<ListViewItem>());
        harness.AssertCommitted();
    }

    // Scenario: Cancelling list-item additions and removals restores the original order and group ownership.
    [WinFormsFact]
    public void Items_AddAndRemoveThenCancel_RestoresOriginalItems()
    {
        using ListView listView = new();
        SetDesignMode(listView);
        ListViewGroup group = new() { Name = "group" };
        listView.Groups.Add(group);
        ListViewItem first = new("first") { Group = group };
        ListViewItem last = new("last") { Group = group };
        listView.Items.AddRange([first, last]);
        Harness harness = new();
        ListViewItemCollectionEditor editor = new(typeof(ListView.ListViewItemCollection));
        ListViewItem? created = null;

        harness.Edit(editor, listView, listView.Items, form =>
        {
            ListBox listBox = GetListBox(form);
            Click(form, "addButton");
            created = Assert.IsType<ListViewItem>(SelectedValue(listBox));
            SelectOnly(listBox, 0);
            Click(form, "removeButton");
            Assert.Same(last, SelectedValue(listBox));
            Click(form, "cancelButton");
        });

        Assert.Equal(new[] { first, last }, listView.Items.Cast<ListViewItem>());
        Assert.Same(listView, first.ListView);
        Assert.Same(listView, last.ListView);
        Assert.Same(group, first.Group);
        Assert.Same(group, last.Group);
        Assert.NotNull(created);
        Assert.Null(created.ListView);
        harness.AssertCanceled();
    }

    // Scenario: Accepting removal detaches the selected list item while the remaining item stays with its owner and group.
    [WinFormsFact]
    public void Items_RemoveThenAccept_DetachesOnlyRemovedItem()
    {
        using ListView listView = new();
        SetDesignMode(listView);
        ListViewGroup group = new() { Name = "group" };
        listView.Groups.Add(group);
        ListViewItem first = new("first") { Group = group };
        ListViewItem last = new("last") { Group = group };
        listView.Items.AddRange([first, last]);
        Harness harness = new();
        ListViewItemCollectionEditor editor = new(typeof(ListView.ListViewItemCollection));

        harness.Edit(editor, listView, listView.Items, form =>
        {
            ListBox listBox = GetListBox(form);
            Assert.Same(first, SelectedValue(listBox));
            Click(form, "removeButton");
            Assert.Same(last, SelectedValue(listBox));
            Assert.Same(listView, first.ListView);
            Click(form, "okButton");
        });

        Assert.Same(last, Assert.Single(listView.Items.Cast<ListViewItem>()));
        Assert.Null(first.ListView);
        Assert.Same(listView, last.ListView);
        Assert.Same(group, last.Group);
        harness.AssertCommitted();
    }

    // Scenario: A primary subitem alone, or with one editable subitem, cannot be reordered past either boundary.
    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void SubItems_ZeroOrOneEditableItem_DisablesReorderAndPreservesPrimary(int editableCount)
    {
        ListViewItem item = new("primary");
        ListViewItem.ListViewSubItem primary = item.SubItems[0];
        if (editableCount == 1)
        {
            item.SubItems.Add("secondary");
        }

        Harness harness = new();
        ListViewSubItemCollectionEditor editor = new(typeof(ListViewItem.ListViewSubItemCollection));

        harness.Edit(editor, item, item.SubItems, form =>
        {
            ListBox listBox = GetListBox(form);
            Assert.Equal(editableCount, listBox.Items.Count);
            Assert.False(GetButton(form, "upButton").Enabled);
            Assert.False(GetButton(form, "downButton").Enabled);
            Click(form, "addButton");
            Assert.IsType<ListViewItem.ListViewSubItem>(SelectedValue(listBox));
            Click(form, "cancelButton");
        });

        Assert.Equal(editableCount + 1, item.SubItems.Count);
        Assert.Same(primary, item.SubItems[0]);
        Assert.Equal("primary", item.Text);
        AssertSubItemOwner(item, primary);
        harness.AssertCanceled();
    }

    // Scenario: Editing subitems keeps the primary subitem out of the editor and preserves it when other subitems move.
    [WinFormsFact]
    public void SubItems_AddAndMoveThenAccept_PreservesPrimarySubItem()
    {
        ListViewItem item = new("primary");
        ListViewItem.ListViewSubItem primary = item.SubItems[0];
        ListViewItem.ListViewSubItem first = item.SubItems.Add("first");
        ListViewItem.ListViewSubItem last = item.SubItems.Add("last");
        Harness harness = new();
        ListViewSubItemCollectionEditor editor = new(typeof(ListViewItem.ListViewSubItemCollection));
        ListViewItem.ListViewSubItem? created = null;

        harness.Edit(editor, item, item.SubItems, form =>
        {
            ListBox listBox = GetListBox(form);
            Assert.Equal(2, listBox.Items.Count);
            Assert.Same(first, SelectedValue(listBox));
            Click(form, "downButton");
            Assert.Same(first, SelectedValue(listBox));
            Assert.Equal(1, listBox.SelectedIndex);
            Click(form, "addButton");
            created = Assert.IsType<ListViewItem.ListViewSubItem>(SelectedValue(listBox));
            Assert.False(string.IsNullOrEmpty(created.Name));
            Click(form, "upButton");
            Assert.Same(created, SelectedValue(listBox));
            Assert.Equal(1, listBox.SelectedIndex);
            Click(form, "okButton");
        });

        Assert.NotNull(created);
        Assert.Equal(new[] { primary, last, created, first }, item.SubItems.Cast<ListViewItem.ListViewSubItem>());
        Assert.Equal("primary", item.Text);
        Assert.All(item.SubItems.Cast<ListViewItem.ListViewSubItem>(), subItem => AssertSubItemOwner(item, subItem));
        harness.AssertCommitted();
    }

    // Scenario: Cancelling subitem mutations restores both the primary subitem and the original secondary subitems.
    [WinFormsFact]
    public void SubItems_AddAndRemoveThenCancel_RestoresOriginalSubItems()
    {
        ListViewItem item = new("primary");
        ListViewItem.ListViewSubItem primary = item.SubItems[0];
        ListViewItem.ListViewSubItem first = item.SubItems.Add("first");
        ListViewItem.ListViewSubItem last = item.SubItems.Add("last");
        Harness harness = new();
        ListViewSubItemCollectionEditor editor = new(typeof(ListViewItem.ListViewSubItemCollection));
        ListViewItem.ListViewSubItem? created = null;

        harness.Edit(editor, item, item.SubItems, form =>
        {
            ListBox listBox = GetListBox(form);
            Click(form, "addButton");
            created = Assert.IsType<ListViewItem.ListViewSubItem>(SelectedValue(listBox));
            SelectOnly(listBox, 0);
            Click(form, "removeButton");
            Assert.Same(last, SelectedValue(listBox));
            Click(form, "cancelButton");
        });

        Assert.Equal(new[] { primary, first, last }, item.SubItems.Cast<ListViewItem.ListViewSubItem>());
        Assert.All(item.SubItems.Cast<ListViewItem.ListViewSubItem>(), subItem => AssertSubItemOwner(item, subItem));
        Assert.NotNull(created);
        Assert.Null((object?)created.TestAccessor.Dynamic._owner);
        harness.AssertCanceled();
    }

    // Scenario: Accepting column edits preserves the chosen order and destroys only the removed component through the host.
    [WinFormsFact]
    public void Columns_AddMoveAndRemoveThenAccept_NotifiesAndDestroysRemovedColumn()
    {
        using ListView listView = new();
        using ColumnHeader first = new() { Text = "first" };
        using ColumnHeader middle = new() { Text = "middle" };
        using ColumnHeader last = new() { Text = "last" };
        using ColumnHeader created = new() { Text = "created" };
        int firstDisposed = 0;
        int retainedDisposed = 0;
        first.Disposed += (_, _) => firstDisposed++;
        middle.Disposed += (_, _) => retainedDisposed++;
        last.Disposed += (_, _) => retainedDisposed++;
        created.Disposed += (_, _) => retainedDisposed++;
        listView.Columns.AddRange([first, middle, last]);
        Harness harness = new();
        harness.Host.Setup(host => host.CreateComponent(typeof(ColumnHeader))).Returns(created);
        ColumnHeaderCollectionEditor editor = new(typeof(ListView.ColumnHeaderCollection));

        harness.Edit(editor, listView, listView.Columns, form =>
        {
            ListBox listBox = GetListBox(form);
            Click(form, "addButton");
            Assert.Same(created, SelectedValue(listBox));
            Click(form, "upButton");
            Assert.Same(created, SelectedValue(listBox));
            Assert.Equal(2, listBox.SelectedIndex);
            SelectOnly(listBox, 0);
            Click(form, "removeButton");
            Assert.DoesNotContain(first, listView.Columns.Cast<ColumnHeader>());
            Assert.Same(middle, SelectedValue(listBox));
            Click(form, "okButton");
        });

        Assert.Equal(new[] { middle, created, last }, listView.Columns.Cast<ColumnHeader>());
        Assert.Null(first.ListView);
        Assert.All(listView.Columns.Cast<ColumnHeader>(), column => Assert.Same(listView, column.ListView));
        harness.AssertColumnChangeNotified(listView);
        harness.Host.Verify(host => host.DestroyComponent(first), Times.Once());
        harness.Host.Verify(host => host.DestroyComponent(middle), Times.Never());
        harness.Host.Verify(host => host.DestroyComponent(last), Times.Never());
        harness.Host.Verify(host => host.DestroyComponent(created), Times.Never());
        Assert.Equal(1, firstDisposed);
        Assert.Equal(0, retainedDisposed);
        harness.AssertCommitted();
    }

    // Scenario: Cancelling column edits restores removed columns and destroys the new unsited component, not existing columns.
    [WinFormsFact]
    public void Columns_AddAndRemoveThenCancel_RestoresColumnsAndDestroysOnlyNewComponent()
    {
        using ListView listView = new();
        using ColumnHeader first = new() { Text = "first" };
        using ColumnHeader last = new() { Text = "last" };
        using ColumnHeader created = new() { Text = "created" };
        int createdDisposed = 0;
        int existingDisposed = 0;
        created.Disposed += (_, _) => createdDisposed++;
        first.Disposed += (_, _) => existingDisposed++;
        last.Disposed += (_, _) => existingDisposed++;
        listView.Columns.AddRange([first, last]);
        Harness harness = new();
        harness.Host.Setup(host => host.CreateComponent(typeof(ColumnHeader))).Returns(created);
        ColumnHeaderCollectionEditor editor = new(typeof(ListView.ColumnHeaderCollection));

        harness.Edit(editor, listView, listView.Columns, form =>
        {
            ListBox listBox = GetListBox(form);
            Click(form, "addButton");
            Assert.Same(created, SelectedValue(listBox));
            SelectOnly(listBox, 0);
            Click(form, "removeButton");
            Assert.DoesNotContain(first, listView.Columns.Cast<ColumnHeader>());
            Click(form, "cancelButton");
        });

        Assert.Equal(new[] { first, last }, listView.Columns.Cast<ColumnHeader>());
        Assert.Same(listView, first.ListView);
        Assert.Same(listView, last.ListView);
        Assert.Null(created.ListView);
        harness.AssertColumnChangeNotified(listView);
        harness.Host.Verify(host => host.DestroyComponent(created), Times.Once());
        harness.Host.Verify(host => host.DestroyComponent(first), Times.Never());
        harness.Host.Verify(host => host.DestroyComponent(last), Times.Never());
        Assert.Equal(1, createdDisposed);
        Assert.Equal(0, existingDisposed);
        harness.AssertCanceled();
    }

    // Scenario: Cancelling a newly sited column delegates rollback to the real designer transaction and undo engine.
    [WinFormsFact]
    public void Columns_AddSitedComponentThenCancel_DesignerUndoRestoresCollection()
    {
        using TestDesignSurface surface = new();
        surface.BeginLoad(typeof(Form));
        Assert.True(surface.IsLoaded, string.Join("; ", surface.LoadErrors.Cast<object>()));
        IDesignerHost host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        using ListView listView = Assert.IsType<ListView>(host.CreateComponent(typeof(ListView), "listView"));
        using ColumnHeader first = Assert.IsType<ColumnHeader>(host.CreateComponent(typeof(ColumnHeader), "firstColumn"));
        using ColumnHeader last = Assert.IsType<ColumnHeader>(host.CreateComponent(typeof(ColumnHeader), "lastColumn"));
        listView.Columns.AddRange([first, last]);
        ComponentDesigner designer = Assert.IsAssignableFrom<ComponentDesigner>(host.GetDesigner(listView));
        PropertyDescriptor columns = Assert.IsAssignableFrom<PropertyDescriptor>(TypeDescriptor.GetProperties(listView)["Columns"]);
        ITypeDescriptorContext context = new EditorServiceContext(designer, columns);
        using TestUndoEngine undo = new(surface);
        int undoCount = 0;
        undo.Undone += (_, _) => undoCount++;
        ColumnHeader? created = null;
        int createdDisposed = 0;
        DialogDriver driver = new(form =>
        {
            Click(form, "addButton");
            created = Assert.IsType<ColumnHeader>(SelectedValue(GetListBox(form)));
            created.Disposed += (_, _) => createdDisposed++;
            Assert.NotNull(created.Site);
            Assert.Same(listView, created.ListView);
            Click(form, "cancelButton");
        });
        Mock<IServiceProvider> provider = new();
        provider.Setup(service => service.GetService(typeof(IWindowsFormsEditorService))).Returns(driver);
        ColumnHeaderCollectionEditor editor = new(typeof(ListView.ColumnHeaderCollection));

        object? result = editor.EditValue(context, provider.Object, listView.Columns);

        Assert.Same(listView.Columns, result);
        Assert.Equal(1, undoCount);
        Assert.Equal(new[] { first, last }, listView.Columns.Cast<ColumnHeader>());
        Assert.Same(listView, first.ListView);
        Assert.Same(listView, last.ListView);
        Assert.NotNull(created);
        Assert.Null(created.Site);
        Assert.Null(created.ListView);
        Assert.Equal(1, createdDisposed);
        Assert.NotNull(driver.Dialog);
        Assert.True(driver.Dialog.IsDisposed);
    }

    // Scenario: Tree-node move buttons reflect the first, middle, last, and child positions in the hierarchy.
    [WinFormsFact]
    public void TreeNodes_Selection_UpdatesHierarchyMoveButtons()
    {
        using TreeView treeView = new();
        treeView.Nodes.Add("first").Nodes.Add("child");
        treeView.Nodes.Add("middle");
        treeView.Nodes.Add("last");
        Harness harness = new();
        TreeNodeCollectionEditor editor = new(typeof(TreeNodeCollection));

        harness.Edit(editor, treeView, treeView.Nodes, form =>
        {
            TreeView draft = GetTreeView(form);
            AssertTreeSelection(form, draft, draft.Nodes[0], canMoveUp: false, canMoveDown: true);
            AssertTreeSelection(form, draft, draft.Nodes[1], canMoveUp: true, canMoveDown: true);
            AssertTreeSelection(form, draft, draft.Nodes[2], canMoveUp: true, canMoveDown: false);
            AssertTreeSelection(form, draft, draft.Nodes[0].Nodes[0], canMoveUp: true, canMoveDown: true);
            Click(form, "btnCancel");
        });
    }

    // Scenario: Tree-node moves retain descendants, update parentage, and keep the moved node selected.
    [WinFormsFact]
    public void TreeNodes_MoveBetweenLevelsThenAccept_PreservesHierarchy()
    {
        using TreeView treeView = new();
        TreeNode originalRoot = treeView.Nodes.Add("root");
        TreeNode originalChild = originalRoot.Nodes.Add("child");
        originalChild.Nodes.Add("grandchild");
        treeView.Nodes.Add("other");
        Harness harness = new();
        TreeNodeCollectionEditor editor = new(typeof(TreeNodeCollection));

        harness.Edit(editor, treeView, treeView.Nodes, form =>
        {
            TreeView draft = GetTreeView(form);
            TreeNode root = draft.Nodes[0];
            TreeNode child = root.Nodes[0];
            TreeNode other = draft.Nodes[1];
            Assert.NotSame(originalRoot, root);
            Assert.Same(root, child.Parent);
            Assert.Same(child, child.Nodes[0].Parent);

            draft.SelectedNode = other;
            Click(form, "moveUpButton");
            Assert.Same(root, other.Parent);
            Assert.Same(other, draft.SelectedNode);
            Click(form, "moveDownButton");
            Assert.Null(other.Parent);
            Assert.Same(other, draft.SelectedNode);

            draft.SelectedNode = child;
            Click(form, "moveUpButton");
            Assert.Null(child.Parent);
            Assert.Same(child, draft.SelectedNode);
            Click(form, "moveDownButton");
            Assert.Same(root, child.Parent);
            Assert.Same(child, draft.SelectedNode);
            Click(form, "okButton");
        });

        Assert.Equal(2, treeView.Nodes.Count);
        TreeNode committedRoot = treeView.Nodes[0];
        Assert.NotSame(originalRoot, committedRoot);
        Assert.Equal("root", committedRoot.Text);
        Assert.Equal("other", treeView.Nodes[1].Text);
        TreeNode committedChild = Assert.Single(committedRoot.Nodes.Cast<TreeNode>());
        Assert.Equal("child", committedChild.Text);
        Assert.Same(committedRoot, committedChild.Parent);
        Assert.Equal("grandchild", Assert.Single(committedChild.Nodes.Cast<TreeNode>()).Text);
        Assert.Same(committedChild, committedChild.Nodes[0].Parent);
        harness.AssertCommitted();
    }

    // Scenario: Cancelling tree-node additions and deletions leaves the original node objects and their parentage intact.
    [WinFormsFact]
    public void TreeNodes_AddAndRemoveThenCancel_LeavesOriginalHierarchy()
    {
        using TreeView treeView = new();
        TreeNode root = treeView.Nodes.Add("root");
        TreeNode child = root.Nodes.Add("child");
        Harness harness = new();
        TreeNodeCollectionEditor editor = new(typeof(TreeNodeCollection));

        harness.Edit(editor, treeView, treeView.Nodes, form =>
        {
            TreeView draft = GetTreeView(form);
            TreeNode draftRoot = draft.Nodes[0];
            draft.SelectedNode = draftRoot;
            Click(form, "btnAddChild");
            Assert.Equal(2, draftRoot.Nodes.Count);
            Assert.IsType<TreeNode>(draftRoot.Nodes[1]);
            draft.SelectedNode = draftRoot.Nodes[0];
            Click(form, "btnDelete");
            Assert.Single(draftRoot.Nodes.Cast<TreeNode>());
            Assert.Same(root, treeView.Nodes[0]);
            Assert.Same(child, root.Nodes[0]);
            Click(form, "btnCancel");
        });

        Assert.Same(root, Assert.Single(treeView.Nodes.Cast<TreeNode>()));
        Assert.Same(child, Assert.Single(root.Nodes.Cast<TreeNode>()));
        Assert.Same(root, child.Parent);
        Assert.Same(treeView, root.TreeView);
        harness.AssertCanceled();
    }

    // Scenario: Accepting deletion removes only the chosen child and keeps the remaining child's parent and descendants.
    [WinFormsFact]
    public void TreeNodes_RemoveChildThenAccept_PreservesRemainingHierarchy()
    {
        using TreeView treeView = new();
        TreeNode root = treeView.Nodes.Add("root");
        root.Nodes.Add("removed");
        TreeNode remaining = root.Nodes.Add("remaining");
        remaining.Nodes.Add("grandchild");
        Harness harness = new();
        TreeNodeCollectionEditor editor = new(typeof(TreeNodeCollection));

        harness.Edit(editor, treeView, treeView.Nodes, form =>
        {
            TreeView draft = GetTreeView(form);
            draft.SelectedNode = draft.Nodes[0].Nodes[0];
            Click(form, "btnDelete");
            Assert.Equal(2, root.Nodes.Count);
            Click(form, "okButton");
        });

        TreeNode committedRoot = Assert.Single(treeView.Nodes.Cast<TreeNode>());
        TreeNode committedChild = Assert.Single(committedRoot.Nodes.Cast<TreeNode>());
        Assert.Equal("remaining", committedChild.Text);
        Assert.Same(committedRoot, committedChild.Parent);
        Assert.Equal("grandchild", Assert.Single(committedChild.Nodes.Cast<TreeNode>()).Text);
        Assert.Same(committedChild, committedChild.Nodes[0].Parent);
        harness.AssertCommitted();
    }

    // Scenario: An empty or single-root tree cannot move a node past either boundary.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TreeNodes_EmptyOrSingleRoot_DisablesBoundaryActions(bool hasRoot)
    {
        using TreeView treeView = new();
        if (hasRoot)
        {
            treeView.Nodes.Add("root");
        }

        Harness harness = new();
        TreeNodeCollectionEditor editor = new(typeof(TreeNodeCollection));

        harness.Edit(editor, treeView, treeView.Nodes, form =>
        {
            Assert.False(GetButton(form, "moveUpButton").Enabled);
            Assert.False(GetButton(form, "moveDownButton").Enabled);
            Assert.Equal(hasRoot, GetButton(form, "btnAddChild").Enabled);
            Assert.Equal(hasRoot, GetButton(form, "btnDelete").Enabled);
            Assert.True(GetButton(form, "btnAddRoot").Enabled);
            Click(form, "btnCancel");
        });
    }

    // Scenario: Accepting new root and child nodes creates the right node types and commits their parent relationships.
    [WinFormsFact]
    public void TreeNodes_AddRootAndChildThenAccept_CommitsHierarchy()
    {
        using TreeView treeView = new();
        Harness harness = new();
        TreeNodeCollectionEditor editor = new(typeof(TreeNodeCollection));

        harness.Edit(editor, treeView, treeView.Nodes, form =>
        {
            TreeView draft = GetTreeView(form);
            Click(form, "btnAddRoot");
            TreeNode root = Assert.IsType<TreeNode>(Assert.Single(draft.Nodes.Cast<TreeNode>()));
            Click(form, "btnAddChild");
            TreeNode child = Assert.IsType<TreeNode>(Assert.Single(root.Nodes.Cast<TreeNode>()));
            Assert.Same(root, child.Parent);
            Click(form, "btnAddRoot");
            Assert.Equal(2, draft.Nodes.Count);
            Click(form, "okButton");
        });

        Assert.Equal(2, treeView.Nodes.Count);
        TreeNode root = Assert.IsType<TreeNode>(treeView.Nodes[0]);
        TreeNode child = Assert.IsType<TreeNode>(Assert.Single(root.Nodes.Cast<TreeNode>()));
        Assert.Same(root, child.Parent);
        Assert.Same(treeView, root.TreeView);
        Assert.Null(treeView.Nodes[1].Parent);
        harness.AssertCommitted();
    }

    private static Button GetButton(Form form, string name)
        => Assert.IsAssignableFrom<Button>(Assert.Single(form.Controls.Find(name, searchAllChildren: true)));

    private static ListBox GetListBox(Form form)
        => Assert.IsAssignableFrom<ListBox>(Assert.Single(form.Controls.Find("listbox", searchAllChildren: true)));

    private static TreeView GetTreeView(Form form)
        => Assert.IsType<TreeView>(Assert.Single(form.Controls.Find("treeView1", searchAllChildren: true)));

    private static object SelectedValue(ListBox listBox)
    {
        object selected = Assert.IsAssignableFrom<object>(listBox.SelectedItem);
        return selected.TestAccessor.Dynamic._value;
    }

    private static void Click(Form form, string name)
    {
        Button button = GetButton(form, name);
        Assert.True(button.Enabled);
        button.PerformClick();
    }

    private static void SelectOnly(ListBox listBox, int index)
    {
        listBox.ClearSelected();
        if (index >= 0)
        {
            listBox.SelectedIndex = index;
        }

        Assert.Equal(index, listBox.SelectedIndex);
        Assert.Equal(index < 0 ? 0 : 1, listBox.SelectedItems.Count);
    }

    private static void AssertSubItemOwner(ListViewItem item, ListViewItem.ListViewSubItem subItem)
        => Assert.Same(item, (object?)subItem.TestAccessor.Dynamic._owner);

    private static void AssertTreeSelection(
        Form form, TreeView treeView, TreeNode node, bool canMoveUp, bool canMoveDown)
    {
        treeView.SelectedNode = node;
        Assert.Same(node, treeView.SelectedNode);
        Assert.Equal(canMoveUp, GetButton(form, "moveUpButton").Enabled);
        Assert.Equal(canMoveDown, GetButton(form, "moveDownButton").Enabled);
    }

    private static void SetDesignMode(Control control)
    {
        Mock<ISite> site = new();
        site.SetupGet(s => s.DesignMode).Returns(true);
        site.SetupGet(s => s.Component).Returns(control);
        control.Site = site.Object;
    }

    /// <summary>
    ///  Supplies the normal designer services and invokes a scripted editor-service double.
    /// </summary>
    private sealed class Harness
    {
        private readonly Mock<ITypeDescriptorContext> _context = new();
        private readonly Mock<IComponentChangeService> _changeService = new();
        private readonly Mock<IUIService> _uiService = new();
        private readonly Mock<DesignerTransaction> _transaction = new();
        private readonly List<Exception> _errors = [];

        public Harness()
        {
            Host.Setup(host => host.CreateTransaction(It.IsAny<string>())).Returns(_transaction.Object);
            Host.Setup(host => host.GetService(typeof(IComponentChangeService))).Returns(_changeService.Object);
            Host.Setup(host => host.DestroyComponent(It.IsAny<IComponent>()))
                .Callback<IComponent>(component => component.Dispose());
            _context.Setup(context => context.OnComponentChanging()).Returns(true);
            _context.Setup(context => context.GetService(typeof(IDesignerHost))).Returns(Host.Object);
            _context.Setup(context => context.GetService(typeof(IComponentChangeService))).Returns(_changeService.Object);
            _context.Setup(context => context.GetService(typeof(IUIService))).Returns(_uiService.Object);
            _uiService.Setup(service => service.ShowError(It.IsAny<Exception>()))
                .Callback<Exception>(_errors.Add);
        }

        public Mock<IDesignerHost> Host { get; } = new();

        public object? Edit(CollectionEditor editor, object owner, object value, Action<Form> script)
        {
            _context.SetupGet(context => context.Instance).Returns(owner);
            DialogDriver driver = new(script);
            Mock<IServiceProvider> provider = new();
            provider.Setup(service => service.GetService(typeof(IWindowsFormsEditorService))).Returns(driver);
            object? result = editor.EditValue(_context.Object, provider.Object, value);
            Assert.Empty(_errors);
            Assert.NotNull(driver.Dialog);
            Assert.True(driver.Dialog.IsDisposed);
            return result;
        }

        public void AssertCommitted()
        {
            _transaction.Protected().Verify("OnCommit", Times.Once());
            _transaction.Protected().Verify("OnCancel", Times.Never());
        }

        public void AssertCanceled()
        {
            _transaction.Protected().Verify("OnCancel", Times.Once());
            _transaction.Protected().Verify("OnCommit", Times.Never());
        }

        public void AssertColumnChangeNotified(ListView owner)
        {
            PropertyDescriptor? columns = TypeDescriptor.GetProperties(owner)["Columns"];
            Assert.NotNull(columns);
            _changeService.Verify(service => service.OnComponentChanging(owner, columns), Times.Once());
            _changeService.Verify(service => service.OnComponentChanged(owner, columns, null, null), Times.Once());
        }
    }

    /// <summary>
    ///  Drives the actual collection form without mouse, keyboard, or manual interaction.
    /// </summary>
    private sealed class DialogDriver(Action<Form> script) : IWindowsFormsEditorService
    {
        public Form? Dialog { get; private set; }

        public void CloseDropDown()
        {
        }

        public void DropDownControl(Control control)
        {
        }

        public DialogResult ShowDialog(Form dialog)
        {
            Dialog = dialog;
            dialog.Show();
            CollectionForm form = (CollectionForm)dialog;
            form.EditValue = form.EditValue;
            script(dialog);
            return dialog.DialogResult;
        }
    }

    /// <summary>
    ///  Provides the standard naming and serialization services needed by a designer undo engine.
    /// </summary>
    private sealed class TestDesignSurface : DesignSurface
    {
        public TestDesignSurface()
        {
            Mock<INameCreationService> names = new();
            names.Setup(service => service.CreateName(It.IsAny<IContainer>(), It.IsAny<Type>()))
                .Returns((IContainer container, Type type) =>
                {
                    int index = 1;
                    while (container.Components[$"{type.Name}{index}"] is not null)
                    {
                        index++;
                    }

                    return $"{type.Name}{index}";
                });
            ServiceContainer.AddService(typeof(INameCreationService), names.Object);
            ServiceContainer.AddService(
                typeof(ComponentSerializationService),
                new CodeDomComponentSerializationService(ServiceContainer));
            Mock<IUIService> uiService = new();
            uiService.SetupGet(service => service.Styles)
                .Returns(new Hashtable { ["DialogFont"] = SystemFonts.DefaultFont });
            uiService.Setup(service => service.ShowError(It.IsAny<Exception>()))
                .Callback<Exception>(exception => throw new InvalidOperationException("Designer reported an error.", exception));
            ServiceContainer.AddService(typeof(IUIService), uiService.Object);
        }
    }

    /// <summary>
    ///  Enables the real undo engine for a transaction that must be canceled.
    /// </summary>
    private sealed class TestUndoEngine(IServiceProvider provider) : UndoEngine(provider)
    {
        protected override void AddUndoUnit(UndoUnit unit)
            => throw new InvalidOperationException("The test transaction must not commit an undo unit.");
    }
}
