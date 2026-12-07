// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;

namespace System.Windows.Forms.Tests;

public class TreeNodeCollectionTests
{
    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void TreeNodeCollection_AddRange_NullElement_PreservesCollection(int nullIndex)
    {
        TreeNode existing = new("existing");
        TreeNode parent = new("parent", [existing]);
        TreeNode[] nodes = [new("first"), new("middle"), new("last")];
        nodes[nullIndex] = null;

        Assert.Throws<ArgumentNullException>("node", () => parent.Nodes.AddRange(nodes));

        Assert.Same(existing, Assert.Single(parent.Nodes));
        Assert.Same(parent, existing.Parent);
        Assert.Equal(0, existing.Index);
        foreach (TreeNode node in nodes)
        {
            if (node is not null)
            {
                Assert.Null(node.Parent);
                Assert.Null(node.TreeView);
            }
        }

        TreeNode firstAdded = parent.Nodes.Add("first added");
        TreeNode secondAdded = parent.Nodes.Add("second added");

        Assert.Equal([existing, firstAdded, secondAdded], parent.Nodes.Cast<TreeNode>());
        Assert.Same(parent, firstAdded.Parent);
        Assert.Same(parent, secondAdded.Parent);
        Assert.Equal(1, firstAdded.Index);
        Assert.Equal(2, secondAdded.Index);
        Assert.Null(parent.TreeView);
    }

    [WinFormsTheory]
    [NormalizedStringData]
    public void TreeNodeCollection_Add_String_Success(string text, string expectedText)
    {
        using TreeView treeView = new();
        TreeNodeCollection collection = treeView.Nodes;
        TreeNode treeNode = collection.Add(text);
        Assert.Same(treeNode, collection[0]);
        Assert.Same(treeNode, Assert.Single(collection));
        Assert.Equal(Color.Empty, treeNode.BackColor);
        Assert.True(treeNode.Bounds.X > 0);
        Assert.Equal(0, treeNode.Bounds.Y);
        Assert.True(treeNode.Bounds.Width > 0);
        Assert.True(treeNode.Bounds.Height > 0);
        Assert.False(treeNode.Checked);
        Assert.Null(treeNode.ContextMenuStrip);
        Assert.Null(treeNode.FirstNode);
        Assert.Equal(Color.Empty, treeNode.ForeColor);
        Assert.Equal(expectedText, treeNode.FullPath);
        Assert.Equal(-1, treeNode.ImageIndex);
        Assert.Empty(treeNode.ImageKey);
        Assert.Equal(0, treeNode.Index);
        Assert.False(treeNode.IsEditing);
        Assert.False(treeNode.IsExpanded);
        Assert.False(treeNode.IsSelected);
        Assert.True(treeNode.IsVisible);
        Assert.Null(treeNode.LastNode);
        Assert.Equal(0, treeNode.Level);
        Assert.Empty(treeNode.Name);
        Assert.Null(treeNode.NextNode);
        Assert.Null(treeNode.NextVisibleNode);
        Assert.Null(treeNode.NodeFont);
        Assert.Empty(treeNode.Nodes);
        Assert.Same(treeNode.Nodes, treeNode.Nodes);
        Assert.Null(treeNode.Parent);
        Assert.Null(treeNode.PrevNode);
        Assert.Null(treeNode.PrevVisibleNode);
        Assert.Equal(-1, treeNode.SelectedImageIndex);
        Assert.Empty(treeNode.SelectedImageKey);
        Assert.Equal(-1, treeNode.StateImageIndex);
        Assert.Empty(treeNode.StateImageKey);
        Assert.Null(treeNode.Tag);
        Assert.Equal(expectedText, treeNode.Text);
        Assert.Empty(treeNode.ToolTipText);
        Assert.Same(treeView, treeNode.TreeView);
    }

    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(1)]
    public void TreeNodeCollection_Item_GetInvalidIndex_ThrowsArgumentOutOfRangeException(int index)
    {
        using TreeView treeView = new();
        TreeNodeCollection collection = treeView.Nodes;
        collection.Add("text");
        Assert.Throws<ArgumentOutOfRangeException>("index", () => collection[index]);
    }

    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(1)]
    public void TreeNodeCollection_Item_SetInvalidIndex_ThrowsArgumentOutOfRangeException(int index)
    {
        using TreeView treeView = new();
        TreeNodeCollection collection = treeView.Nodes;
        collection.Add("text");
        Assert.Throws<ArgumentOutOfRangeException>("index", () => collection[index] = new TreeNode());
    }

    [WinFormsFact]
    public void TreeNodeCollection_Item_SetNullTreeNode_ThrowsArgumentNullException()
    {
        using TreeView treeView = new();
        TreeNodeCollection collection = treeView.Nodes;
        TreeNode node = new("Node 0");
        collection.Add(node);
        Assert.Throws<ArgumentNullException>(() => collection[0] = null);
    }

    [WinFormsFact]
    public void TreeNodeCollection_Item_SetTreeNodeAlreadyAdded_Noop()
    {
        using TreeView treeView = new();
        TreeNodeCollection collection = treeView.Nodes;
        TreeNode node = new("Node 0");
        collection.Add(node);
        collection[0] = node;
        Assert.Single(collection);
    }

    [WinFormsFact]
    public void TreeNodeCollection_Item_SetExistentTreeNodeDifferentIndex_ThrowsArgumentException()
    {
        // Inside a TreeView, assigning a node that already lives at another index would place it twice,
        // so the setter rejects it and leaves both slots untouched.
        using TreeView treeView = new();
        TreeNodeCollection collection = treeView.Nodes;
        TreeNode node0 = collection.Add("Node 0");
        TreeNode node1 = collection.Add("Node 1");
        Assert.Throws<ArgumentException>("value", () => collection[1] = node0);
        Assert.Equal([node0, node1], collection.Cast<TreeNode>());
        Assert.Equal(0, node0.Index);
        Assert.Equal(1, node1.Index);
    }

    [WinFormsTheory]
    [InlineData("3,2,1")]
    [InlineData("b,c,a,d")]
    [InlineData("1,2,3")]
    public void TreeNodeCollection_Item_SetSwapWithoutTreeView_ReordersNodes(string commaSeparatedTexts)
    {
        // A node that has never been attached to a TreeView can reorder its children by swapping
        // them through the indexer, which is the common hand-written sort idiom.
        string[] texts = commaSeparatedTexts.Split(',');
        TreeNode parent = new("parent");
        TreeNode[] children = [.. texts.Select(text => new TreeNode(text))];
        parent.Nodes.AddRange(children);
        TreeNodeCollection nodes = parent.Nodes;

        for (int i = 0; i < nodes.Count; i++)
        {
            for (int j = i + 1; j < nodes.Count; j++)
            {
                if (StringComparer.Ordinal.Compare(nodes[i].Text, nodes[j].Text) > 0)
                {
                    (nodes[i], nodes[j]) = (nodes[j], nodes[i]);
                }
            }
        }

        Assert.Equal(texts.Order(StringComparer.Ordinal), nodes.Cast<TreeNode>().Select(node => node.Text));
        Assert.Equal(children.Length, nodes.Count);
        Assert.Equal(children.Length, nodes.Cast<TreeNode>().Distinct().Count());
        for (int i = 0; i < nodes.Count; i++)
        {
            Assert.Same(parent, nodes[i].Parent);
            Assert.Equal(i, nodes[i].Index);
            Assert.Null(nodes[i].TreeView);
        }
    }

    [WinFormsFact]
    public void TreeNodeCollection_Item_SetNewNodeWithoutTreeView_ReplacesAndDetachesOldNode()
    {
        // Replacing a child of a detached node puts the new node in that slot and releases the old one.
        TreeNode first = new("first");
        TreeNode old = new("old");
        TreeNode last = new("last");
        TreeNode parent = new("parent", [first, old, last]);
        TreeNode replacement = new("replacement");

        parent.Nodes[1] = replacement;

        Assert.Equal([first, replacement, last], parent.Nodes.Cast<TreeNode>());
        Assert.Same(parent, replacement.Parent);
        Assert.Equal(1, replacement.Index);
        Assert.Null(old.Parent);
        Assert.False(parent.Nodes.Contains(old));
        Assert.Equal(0, first.Index);
        Assert.Equal(2, last.Index);
    }

    [WinFormsFact]
    public void TreeNodeCollection_Item_SetSameNodeWithoutTreeView_Noop()
    {
        // Assigning a detached node's child back to its own slot changes nothing.
        TreeNode child0 = new("child0");
        TreeNode child1 = new("child1");
        TreeNode parent = new("parent", [child0, child1]);

        parent.Nodes[1] = child1;

        Assert.Equal([child0, child1], parent.Nodes.Cast<TreeNode>());
        Assert.Same(parent, child1.Parent);
        Assert.Equal(1, child1.Index);
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void TreeNodeCollection_Item_SetSelfOrAncestorWithoutTreeView_ThrowsArgumentException(int ancestorLevel)
    {
        // A detached node can't take itself or one of its ancestors as a child, because that would
        // create a cycle in the hierarchy. The collection is left untouched.
        TreeNode child = new("child");
        TreeNode parent = new("parent", [child]);
        TreeNode root = new("root", [parent]);
        TreeNode candidate = ancestorLevel == 0 ? parent : root;

        Assert.Throws<ArgumentException>(() => parent.Nodes[0] = candidate);

        Assert.Same(child, Assert.Single(parent.Nodes));
        Assert.Same(parent, child.Parent);
        Assert.Same(root, parent.Parent);
        Assert.Null(root.Parent);
    }

    [WinFormsTheory]
    [BoolData]
    public void TreeNodeCollection_Item_SetNodeOfTreeViewWithoutTreeView_ThrowsArgumentException(bool createHandle)
    {
        // A node that belongs to a TreeView can't be dropped into a detached node's collection,
        // whether or not the TreeView's native handle exists yet.
        using TreeView treeView = new();
        TreeNode boundNode = treeView.Nodes.Add("bound");
        if (createHandle)
        {
            Assert.NotEqual(IntPtr.Zero, treeView.Handle);
        }

        TreeNode child = new("child");
        TreeNode parent = new("parent", [child]);

        Assert.Throws<ArgumentException>("value", () => parent.Nodes[0] = boundNode);

        Assert.Same(child, Assert.Single(parent.Nodes));
        Assert.Same(parent, child.Parent);
        Assert.Same(treeView, boundNode.TreeView);
        Assert.Same(boundNode, Assert.Single(treeView.Nodes));
        Assert.Equal(createHandle, treeView.IsHandleCreated);
    }

    [WinFormsFact]
    public void TreeNodeCollection_KeyedMembersWithoutTreeView_UseCaseInsensitiveFirstMatch()
    {
        // Keyed lookup and removal on a detached node match names case-insensitively, act on the first
        // match only, ignore null or empty keys and renumber the remaining children.
        TreeNode alpha = new("Alpha") { Name = "alpha" };
        TreeNode betaFirst = new("Beta 1") { Name = "beta" };
        TreeNode betaSecond = new("Beta 2") { Name = "BETA" };
        TreeNode gamma = new("Gamma") { Name = "gamma" };
        TreeNode parent = new("parent", [alpha, betaFirst, betaSecond, gamma]);
        TreeNodeCollection nodes = parent.Nodes;

        Assert.True(nodes.ContainsKey("BeTa"));
        Assert.Equal(1, nodes.IndexOfKey("Beta"));
        Assert.Same(betaFirst, nodes["BETA"]);
        Assert.False(nodes.ContainsKey("delta"));
        Assert.Equal(-1, nodes.IndexOfKey("delta"));
        Assert.Null(nodes["delta"]);
        Assert.False(nodes.ContainsKey(null));
        Assert.False(nodes.ContainsKey(string.Empty));
        Assert.Equal(-1, nodes.IndexOfKey(null));
        Assert.Null(nodes[(string)null]);
        Assert.Null(nodes[string.Empty]);

        nodes.RemoveByKey("beta");

        Assert.Equal([alpha, betaSecond, gamma], nodes.Cast<TreeNode>());
        Assert.Null(betaFirst.Parent);
        Assert.Equal(1, betaSecond.Index);
        Assert.Equal(2, gamma.Index);
        Assert.Same(betaSecond, nodes["beta"]);

        nodes.RemoveByKey("delta");
        nodes.RemoveByKey(null);
        nodes.RemoveByKey(string.Empty);

        Assert.Equal([alpha, betaSecond, gamma], nodes.Cast<TreeNode>());
        Assert.Same(gamma, nodes["GAMMA"]);
    }

    [WinFormsFact]
    public void TreeNodeCollection_Item_SetWithoutTreeViewAfterKeyedLookup_ReturnsNewFirstMatch()
    {
        // Replacing a detached slot after a keyed lookup must not reuse the cached match: a node with the
        // same name placed earlier in the collection becomes the first match for lookup and removal.
        TreeNode alpha = new("Alpha") { Name = "alpha" };
        TreeNode beta = new("Beta") { Name = "beta" };
        TreeNode parent = new("parent", [alpha, beta]);
        TreeNodeCollection nodes = parent.Nodes;

        Assert.Equal(1, nodes.IndexOfKey("beta"));

        TreeNode replacement = new("Replacement") { Name = "beta" };
        nodes[0] = replacement;

        Assert.Equal(0, nodes.IndexOfKey("beta"));
        Assert.Same(replacement, nodes["beta"]);

        nodes.RemoveByKey("beta");

        Assert.Equal([beta], nodes.Cast<TreeNode>());
        Assert.Null(replacement.Parent);
        Assert.Null(alpha.Parent);
        Assert.Same(parent, beta.Parent);
    }

    [WinFormsTheory]
    [InlineData(-5, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(10, 2)]
    public void TreeNodeCollection_InsertKeyWithoutTreeView_ClampsIndexAndRenumbers(int index, int expectedIndex)
    {
        // Inserting a keyed node into a detached node clamps out-of-range indexes to the ends of the
        // collection, links the node to its parent and renumbers its siblings.
        TreeNode first = new("first");
        TreeNode second = new("second");
        TreeNode parent = new("parent", [first, second]);

        TreeNode inserted = parent.Nodes.Insert(index, "key", "inserted");

        Assert.Equal(3, parent.Nodes.Count);
        Assert.Same(inserted, parent.Nodes[expectedIndex]);
        Assert.Same(inserted, parent.Nodes["KEY"]);
        Assert.Equal("key", inserted.Name);
        Assert.Same(parent, inserted.Parent);
        for (int i = 0; i < parent.Nodes.Count; i++)
        {
            Assert.Equal(i, parent.Nodes[i].Index);
        }

        Assert.Equal([first, second], parent.Nodes.Cast<TreeNode>().Where(node => node != inserted));
    }

    public enum AddOperation
    {
        Add,
        Insert,
        AddRangeSingle,
        AddRangeFirst,
        AddRangeLast
    }

    [WinFormsTheory]
    [EnumData<AddOperation>]
    public void TreeNodeCollection_AddSelfOrAncestor_ThrowsAndPreservesCollection(AddOperation operation)
    {
        // Adding a node's own ancestor as its child would create a cycle, so every add path rejects it.
        // The rejected call must not leave a partly added range or a stale insert position behind.
        TreeNode existing = new("existing");
        TreeNode parent = new("parent", [existing]);
        TreeNode root = new("root", [parent]);
        TreeNode valid = new("valid");

        Assert.Throws<ArgumentException>(() =>
        {
            switch (operation)
            {
                case AddOperation.Add:
                    parent.Nodes.Add(root);
                    break;
                case AddOperation.Insert:
                    parent.Nodes.Insert(0, parent);
                    break;
                case AddOperation.AddRangeSingle:
                    parent.Nodes.AddRange(parent);
                    break;
                case AddOperation.AddRangeFirst:
                    parent.Nodes.AddRange(root, valid);
                    break;
                case AddOperation.AddRangeLast:
                    parent.Nodes.AddRange(valid, root);
                    break;
            }
        });

        Assert.Same(existing, Assert.Single(parent.Nodes));
        Assert.Same(root, parent.Parent);
        Assert.Null(root.Parent);
        Assert.Null(valid.Parent);

        // The collection must still behave normally afterwards.
        parent.Nodes.Remove(existing);
        TreeNode added = parent.Nodes.Add("added");
        Assert.Same(added, Assert.Single(parent.Nodes));
        Assert.Equal(0, added.Index);
    }

    [WinFormsTheory]
    [BoolData]
    public void TreeNodeCollection_AddRangeWithNodeShownInAnotherTreeView_ThrowsAndPreservesCollection(bool validFirst)
    {
        // A node that already has a native item in another TreeView cannot be added to a second tree.
        // When it is part of a range, none of the range is added and later adds still work.
        using TreeView other = new();
        TreeNode shown = other.Nodes.Add("shown");
        Assert.NotEqual(IntPtr.Zero, shown.Handle);

        TreeNode existing = new("existing");
        TreeNode parent = new("parent", [existing]);
        TreeNode valid = new("valid");
        TreeNode[] range = validFirst ? [valid, shown] : [shown, valid];

        Assert.Throws<ArgumentException>("node", () => parent.Nodes.AddRange(range));

        Assert.Same(existing, Assert.Single(parent.Nodes));
        Assert.Null(valid.Parent);
        Assert.Same(other, shown.TreeView);

        parent.Nodes.Remove(existing);
        TreeNode added = parent.Nodes.Add("added");
        Assert.Same(added, Assert.Single(parent.Nodes));
        Assert.Equal(0, added.Index);
    }

    public enum RealizedRangeOverlap
    {
        SameNodeTwice,
        ChildBeforeParent,
        ParentBeforeChild
    }

    [WinFormsTheory]
    [EnumData<RealizedRangeOverlap>]
    public void TreeNodeCollection_AddRangeRealizingSameNodeTwice_ThrowsAndPreservesCollection(RealizedRangeOverlap overlap)
    {
        // In a TreeView with a handle, adding a range gives each added node and its subtree native items.
        // A range that lists a node twice, or lists a node together with its parent in either order, would
        // realize the same node twice. It must be rejected before anything is added instead of failing halfway
        // or leaving an orphaned native item behind.
        using TreeView treeView = new();
        TreeNode existing = treeView.Nodes.Add("existing");
        Assert.NotEqual(IntPtr.Zero, treeView.Handle);

        TreeNode child = new("child");
        TreeNode parent = new("parent", [child]);
        TreeNode[] range = overlap switch
        {
            RealizedRangeOverlap.SameNodeTwice => [parent, parent],
            RealizedRangeOverlap.ChildBeforeParent => [child, parent],
            _ => [parent, child]
        };

        Assert.Throws<ArgumentException>("node", () => treeView.Nodes.AddRange(range));

        Assert.Same(existing, Assert.Single(treeView.Nodes));
        Assert.Single(treeView._nodesByHandle);
        Assert.Null(parent.Parent);
        Assert.Null(parent.TreeView);
        Assert.Same(parent, child.Parent);
        Assert.Same(child, Assert.Single(parent.Nodes));
        Assert.Equal(IntPtr.Zero, parent.Handle);
        Assert.Equal(IntPtr.Zero, child.Handle);

        TreeNode added = treeView.Nodes.Add("added");
        Assert.Equal(2, treeView.Nodes.Count);
        Assert.Same(added, treeView.Nodes[1]);
        Assert.Equal(1, added.Index);
        Assert.NotEqual(IntPtr.Zero, added.Handle);
    }

    [WinFormsFact]
    public void TreeNodeCollection_AddRangeDistinctEqualNodesWithHandle_AddsAll()
    {
        // Native ownership is per node instance, so two different nodes that a subclass considers equal
        // must both be added to a TreeView with a handle rather than being treated as the same node twice.
        using TreeView treeView = new();
        Assert.NotEqual(IntPtr.Zero, treeView.Handle);

        TextEqualTreeNode first = new("same");
        TextEqualTreeNode second = new("same");
        Assert.Equal(first, second);

        treeView.Nodes.AddRange(first, second);

        Assert.Equal(2, treeView.Nodes.Count);
        Assert.Same(first, treeView.Nodes[0]);
        Assert.Same(second, treeView.Nodes[1]);
        Assert.NotEqual(IntPtr.Zero, first.Handle);
        Assert.NotEqual(IntPtr.Zero, second.Handle);
        Assert.NotEqual(first.Handle, second.Handle);
    }

    private sealed class TextEqualTreeNode(string text) : TreeNode(text)
    {
        public override bool Equals(object obj) => obj is TextEqualTreeNode other && other.Text == Text;

        public override int GetHashCode() => Text.GetHashCode();
    }

    [WinFormsFact]
    public void TreeNodeCollection_Item_SetTreeNodeBoundToAnotherTreeView_ThrowsArgumentException()
    {
        using TreeView anotherTreeView = new();
        anotherTreeView.Nodes.Add("Node 0");

        using TreeView treeView = new();
        TreeNodeCollection collection = treeView.Nodes;
        collection.Add("Node 1");
        TreeNode nodeOfAnotherTreeView = anotherTreeView.Nodes[0];
        Assert.Throws<ArgumentException>(() => collection[0] = nodeOfAnotherTreeView);
    }

    [WinFormsFact]
    public void TreeNodeCollection_Item_SetTreeNodeReplacesExistingOne()
    {
        using TreeView treeView = new();
        IntPtr forcedHandle = treeView.Handle;
        TreeNodeCollection collection = treeView.Nodes;
        collection.Add("Node 1");
        collection[0] = new TreeNode("New node 1");
        Assert.Single(treeView._nodesByHandle);
        Assert.Single(collection);
    }

    [WinFormsTheory]
    [InlineData("name2")]
    [InlineData("NAME2")]
    public void TreeNodeCollection_Find_InvokeKeyExists_ReturnsExpected(string key)
    {
        using TreeView treeView = new();
        TreeNode child1 = new()
        {
            Name = "name1"
        };
        TreeNode child2 = new()
        {
            Name = "name2"
        };
        TreeNode child3 = new()
        {
            Name = "name2"
        };

        TreeNode grandchild1 = new()
        {
            Name = "name1"
        };
        TreeNode grandchild2 = new()
        {
            Name = "name2"
        };
        TreeNode grandchild3 = new()
        {
            Name = "name2"
        };
        child3.Nodes.Add(grandchild1);
        child3.Nodes.Add(grandchild2);
        child3.Nodes.Add(grandchild3);
        TreeNodeCollection collection = treeView.Nodes;
        collection.Add(child1);
        collection.Add(child2);
        collection.Add(child3);

        // Search all children.
        Assert.Equal([child2, child3, grandchild2, grandchild3], collection.Find(key, searchAllChildren: true));

        // Call again.
        Assert.Equal([child2, child3, grandchild2, grandchild3], collection.Find(key, searchAllChildren: true));

        // Don't search all children.
        Assert.Equal([child2, child3], collection.Find(key, searchAllChildren: false));

        // Call again.
        Assert.Equal([child2, child3], collection.Find(key, searchAllChildren: false));
    }

    [WinFormsTheory]
    [InlineData("NoSuchName")]
    [InlineData("abcd")]
    [InlineData("abcde")]
    [InlineData("abcdef")]
    public void TreeNodeCollection_Find_InvokeNoSuchKey_ReturnsEmpty(string key)
    {
        using TreeView treeView = new();
        TreeNode child1 = new()
        {
            Name = "name1"
        };
        TreeNode child2 = new()
        {
            Name = "name2"
        };
        TreeNode child3 = new()
        {
            Name = "name2"
        };
        TreeNodeCollection collection = treeView.Nodes;
        collection.Add(child1);
        collection.Add(child2);
        collection.Add(child3);

        Assert.Empty(collection.Find(key, searchAllChildren: true));
        Assert.Empty(collection.Find(key, searchAllChildren: false));
    }

    [WinFormsFact]
    public void TreeNodeCollection_Sort_ShouldAfterAddingItems()
    {
        using TreeView treeView = new();
        string key = "7";
        TreeNode child1 = new()
        {
            Name = "8",
            Text = "8"
        };
        TreeNode child2 = new()
        {
            Name = "5",
            Text = "5"
        };
        TreeNode child3 = new()
        {
            Name = "7",
            Text = "7"
        };

        treeView.Nodes.Add(child1);
        treeView.Nodes.Add(child2);
        treeView.Nodes.Add(child3);

        treeView.Sort();
        treeView.CreateControl();

        TreeNode[] treeNodeArray =
        [
            new()
            {
                Name = "2",
                Text = "2"
            },
            new()
            {
                Name = "1",
                Text = "1"
            }
        ];

        treeView.Nodes.AddRange(treeNodeArray);

        TreeNode treeNode = treeView.Nodes.Find(key, searchAllChildren: true)[0];
        treeNode.Should().NotBeNull();
        treeView.Nodes.IndexOf(treeNode).Should().Be(3);
    }

    [WinFormsFact]
    public void TreeNodeCollection_TreeNodeCollectionAddRangeRespectsSortOrderSwitch()
    {
        TreeNode child1 = new()
        {
            Name = "8",
            Text = "8"
        };
        TreeNode child2 = new()
        {
            Name = "5",
            Text = "5"
        };
        TreeNode child3 = new()
        {
            Name = "7",
            Text = "7"
        };
        TreeNode[] treeNodeArray =
        [
            new()
            {
                Name = "2",
                Text = "2"
            },
            new()
            {
                Name = "1",
                Text = "1"
            }
        ];

        TreeNode treeNode;
        using (TreeNodeCollectionAddRangeRespectsSortOrderScope scope = new(enable: true))
        {
            using TreeView treeView2 = new();

            treeView2.Nodes.Add(child1);
            treeView2.Nodes.Add(child2);
            treeView2.Nodes.Add(child3);

            treeView2.CreateControl();
            treeView2.Sort();
            treeView2.Nodes.AddRange(treeNodeArray);

            treeNode = treeView2.Nodes.Find("2", searchAllChildren: true)[0];
            treeNode.Should().NotBeNull();
            treeView2.Nodes.IndexOf(treeNode).Should().Be(1);
            treeView2.Nodes.Clear();
        }

        using TreeView treeView3 = new();

        treeView3.Nodes.Add(child1);
        treeView3.Nodes.Add(child2);
        treeView3.Nodes.Add(child3);

        treeView3.CreateControl();
        treeView3.Sort();
        treeView3.Nodes.AddRange(treeNodeArray);

        treeNode = treeView3.Nodes.Find("2", searchAllChildren: true)[0];
        treeNode.Should().NotBeNull();
        treeView3.Nodes.IndexOf(treeNode).Should().Be(1);
    }

    [WinFormsTheory]
    [NullAndEmptyStringData]
    public void TreeNodeCollection_Find_NullOrEmptyKey_ThrowsArgumentNullException(string key)
    {
        using TreeView treeView = new();
        var collection = treeView.Nodes;
        Assert.Throws<ArgumentNullException>("key", () => collection.Find(key, searchAllChildren: true));
        Assert.Throws<ArgumentNullException>("key", () => collection.Find(key, searchAllChildren: false));
    }

    private TreeNodeCollection CreateCollectionWithNodes()
    {
        using TreeView treeView = new();

        TreeNode child1 = new() { Name = "name1" };
        TreeNode child2 = new() { Name = "name2" };
        TreeNodeCollection collection = treeView.Nodes;
        collection.Add(child1);
        collection.Add(child2);

        return collection;
    }

    public static TheoryData<string, string> KeyAndExpectedNodeNameData => new()
    {
        { "name1", "name1" },
        { "NAME1", "name1" },
        { "NoSuchName", null },
        { null, null },
        { string.Empty, null }
    };

    [WinFormsTheory]
    [MemberData(nameof(KeyAndExpectedNodeNameData))]
    public void TreeNodeCollection_Item_GetKey_ReturnsExpected(string key, string expectedNodeName)
    {
        TreeNodeCollection collection = CreateCollectionWithNodes();
        collection[key]?.Name.Should().Be(expectedNodeName);
    }

    [WinFormsFact]
    public void TreeNodeCollection_IsReadOnly_ReturnsExpected()
    {
        using TreeView treeView = new();

        TreeNodeCollection collection = treeView.Nodes;
        collection.IsReadOnly.Should().BeFalse();
    }

    [WinFormsTheory]
    [InlineData("key1", "text1", 1, null)]
    [InlineData("key1", "text1", 1, 2)]
    public void TreeNodeCollection_Add_KeyTextImageIndexSelectedImageIndex_Success(string key, string text, int imageIndex, int? selectedImageIndex)
    {
        using TreeView treeView = new();

        TreeNodeCollection collection = treeView.Nodes;
        TreeNode treeNode;

        if (selectedImageIndex.HasValue)
        {
            treeNode = collection.Add(key, text, imageIndex, selectedImageIndex.Value);
            treeNode.SelectedImageIndex.Should().Be(selectedImageIndex.Value);
        }
        else
        {
            treeNode = collection.Add(key, text, imageIndex);
        }

        treeNode.Should().Be(collection[0]);
        treeNode.Name.Should().Be(key);
        treeNode.Text.Should().Be(text);
        treeNode.ImageIndex.Should().Be(imageIndex);
    }

    [WinFormsTheory]
    [InlineData("key1", "text1", "imageKey1")]
    public void TreeNodeCollection_Add_KeyTextImageKey_Success(string key, string text, string imageKey)
    {
        using TreeView treeView = new();

        TreeNodeCollection collection = treeView.Nodes;
        TreeNode treeNode = collection.Add(key, text, imageKey);

        treeNode.Should().Be(collection[0]);
        treeNode.Name.Should().Be(key);
        treeNode.Text.Should().Be(text);
        treeNode.ImageKey.Should().Be(imageKey);
    }

    [WinFormsTheory]
    [InlineData("key1", "text1", "imageKey1", "selectedImageKey1")]
    public void TreeNodeCollection_Add_KeyTextImageKeySelectedImageKey_Success(string key, string text, string imageKey, string selectedImageKey)
    {
        using TreeView treeView = new();

        TreeNodeCollection collection = treeView.Nodes;
        TreeNode treeNode = collection.Add(key, text, imageKey, selectedImageKey);

        treeNode.Should().Be(collection[0]);
        treeNode.Name.Should().Be(key);
        treeNode.Text.Should().Be(text);
        treeNode.ImageKey.Should().Be(imageKey);
        treeNode.SelectedImageKey.Should().Be(selectedImageKey);
    }

    [WinFormsTheory]
    [InlineData("Node 0", null, null, null)]
    [InlineData("Node 0", "key", null, null)]
    [InlineData("Node 0", "key", "imageKey", null)]
    [InlineData("Node 0", "key", "imageKey", "selectedImageKey")]
    public void TreeNodeCollection_Insert_StringKeyImageKeySelectedImageKey_Success(string text, string key, string imageKey, string selectedImageKey)
    {
        using TreeView treeView = new();

        TreeNodeCollection collection = treeView.Nodes;
        TreeNode treeNode;

        if (key is not null)
        {
            if (imageKey is not null)
            {
                if (selectedImageKey is not null)
                {
                    treeNode = collection.Insert(0, key, text, imageKey, selectedImageKey);
                    treeNode.SelectedImageKey.Should().Be(selectedImageKey);
                }
                else
                {
                    treeNode = collection.Insert(0, key, text, imageKey);
                }

                treeNode.ImageKey.Should().Be(imageKey);
            }
            else
            {
                treeNode = collection.Insert(0, key, text);
            }

            treeNode.Name.Should().Be(key);
        }
        else
        {
            treeNode = collection.Insert(0, text);
        }

        treeNode.Should().Be(collection[0]);
        treeNode.Text.Should().Be(text);
    }

    [WinFormsTheory]
    [InlineData("key", "Node 0", 0, null)]
    [InlineData("key", "Node 0", 0, 1)]
    public void TreeNodeCollection_Insert_StringKeyImageIndexSelectedImageIndex_Success(string key, string text, int imageIndex, int? selectedImageIndex)
    {
        using TreeView treeView = new();

        TreeNodeCollection collection = treeView.Nodes;
        TreeNode treeNode;

        if (selectedImageIndex.HasValue)
        {
            treeNode = collection.Insert(0, key, text, imageIndex, selectedImageIndex.Value);
            treeNode.SelectedImageIndex.Should().Be(selectedImageIndex.Value);
        }
        else
        {
            treeNode = collection.Insert(0, key, text, imageIndex);
        }

        treeNode.Should().Be(collection[0]);
        treeNode.ImageIndex.Should().Be(imageIndex);
    }

    [WinFormsTheory]
    [InlineData("name1", true)]
    [InlineData("name2", true)]
    [InlineData("NonExistentNode", false)]
    public void TreeNodeCollection_Contains_VariousScenarios_ReturnsExpected(string nodeName, bool expected)
    {
        var collection = CreateCollectionWithNodes();
        TreeNode node = new(nodeName);
        collection.Add(node);

        bool result = collection.Contains(collection[nodeName]);

        if (nodeName == "NonExistentNode")
        {
            collection.Remove(node);
        }

        result.Should().Be(expected);
    }

    [WinFormsFact]
    public void TreeNodeCollection_Contains_SpecialCases_ReturnsFalse()
    {
        var collection = CreateCollectionWithNodes();
        var nodeToRemove = collection[0];

        collection.Remove(nodeToRemove);
        collection.Contains(nodeToRemove).Should().BeFalse();

        collection.Clear();
        collection.Contains(nodeToRemove).Should().BeFalse();
    }
}
