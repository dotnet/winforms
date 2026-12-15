// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Drawing;

namespace System.Windows.Forms.Tests;

public class ToolStripItemCollectionTests
{
    [WinFormsTheory]
    [InlineData("name2")]
    [InlineData("NAME2")]
    public void ToolStripItemCollection_Find_InvokeKeyExists_ReturnsExpected(string key)
    {
        using ToolStripMenuItem toolStrip = new();

        ToolStripMenuItem child1 = new()
        {
            Name = "name1"
        };
        ToolStripMenuItem child2 = new()
        {
            Name = "name2"
        };
        ToolStripMenuItem child3 = new()
        {
            Name = "name2"
        };

        ToolStripMenuItem grandchild1 = new()
        {
            Name = "name1"
        };
        ToolStripMenuItem grandchild2 = new()
        {
            Name = "name2"
        };
        ToolStripMenuItem grandchild3 = new()
        {
            Name = "name2"
        };
        child3.DropDownItems.Add(grandchild1);
        child3.DropDownItems.Add(grandchild2);
        child3.DropDownItems.Add(grandchild3);
        ToolStripItemCollection collection = toolStrip.DropDownItems;
        collection.Add(child1);
        collection.Add(child2);
        collection.Add(child3);

        // Search all children.
        Assert.Equal(new ToolStripMenuItem[] { child2, child3, grandchild2, grandchild3 }, collection.Find(key, searchAllChildren: true));

        // Call again.
        Assert.Equal(new ToolStripMenuItem[] { child2, child3, grandchild2, grandchild3 }, collection.Find(key, searchAllChildren: true));

        // Don't search all children.
        Assert.Equal(new ToolStripMenuItem[] { child2, child3 }, collection.Find(key, searchAllChildren: false));

        // Call again.
        Assert.Equal(new ToolStripMenuItem[] { child2, child3 }, collection.Find(key, searchAllChildren: false));
    }

    [WinFormsTheory]
    [InlineData("NoSuchName")]
    [InlineData("abcd")]
    [InlineData("abcde")]
    [InlineData("abcdef")]
    public void ToolStripItemCollection_Find_InvokeNoSuchKey_ReturnsEmpty(string key)
    {
        using ToolStripMenuItem toolStrip = new();

        ToolStripMenuItem child1 = new()
        {
            Name = "name1"
        };
        ToolStripMenuItem child2 = new()
        {
            Name = "name2"
        };
        ToolStripMenuItem child3 = new()
        {
            Name = "name2"
        };
        var collection = toolStrip.DropDown.DisplayedItems;
        collection.Add(child1);
        collection.Add(child2);
        collection.Add(child3);

        Assert.Empty(collection.Find(key, searchAllChildren: true));
        Assert.Empty(collection.Find(key, searchAllChildren: false));
    }

    [WinFormsTheory]
    [NullAndEmptyStringData]
    public void ToolStripItemCollection_Find_NullOrEmptyKey_ThrowsArgumentNullException(string key)
    {
        using ToolStripMenuItem toolStrip = new();
        var collection = toolStrip.DropDown.DisplayedItems;
        Assert.Throws<ArgumentNullException>("key", () => collection.Find(key, searchAllChildren: true));
        Assert.Throws<ArgumentNullException>("key", () => collection.Find(key, searchAllChildren: false));
    }

    [WinFormsFact]
    public void ToolStripItemCollection_AddRange_ToolStripItemCollection_Success()
    {
        using ContextMenuStrip contextMenuStrip = new();
        using ToolStripDropDownButton toolStripDropDownButton = new();

        // Add 0 items.
        contextMenuStrip.Items.AddRange(toolStripDropDownButton.DropDownItems);
        Assert.Empty(contextMenuStrip.Items);

        // Add 3 items.
        toolStripDropDownButton.DropDownItems.Add("a");
        toolStripDropDownButton.DropDownItems.Add("b");
        toolStripDropDownButton.DropDownItems.Add("c");
        contextMenuStrip.Items.AddRange(toolStripDropDownButton.DropDownItems);

        Assert.Empty(toolStripDropDownButton.DropDownItems);
        Assert.Equal(3, contextMenuStrip.Items.Count);

        // Validate order.
        Assert.Equal("a", contextMenuStrip.Items[0].Text);
        Assert.Equal("b", contextMenuStrip.Items[1].Text);
        Assert.Equal("c", contextMenuStrip.Items[2].Text);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_AddRange_ToolStripItemCollection_SameOwner_Success()
    {
        using ToolStrip toolStrip = new();

        // Create a ToolStripItemCollection with 2 items
        ToolStripItemCollection itemCollection = new(toolStrip,
            [
                new ToolStripButton("Button 1"),
                new ToolStripButton("Button 2")
            ]);

        toolStrip.Items.Count.Should().Be(0);

        toolStrip.Items.AddRange(itemCollection);

        itemCollection.Count.Should().Be(2);
        toolStrip.Items.Count.Should().Be(2);

        toolStrip.Items[0].Text.Should().Be("Button 1");
        toolStrip.Items[1].Text.Should().Be("Button 2");
    }

    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public void ToolStripItemCollection_Insert_InvalidIndex_PreservesOwner(int index)
    {
        using ToolStrip source = new();
        using ToolStrip destination = new();
        using ToolStripButton item = new();
        using ToolStripButton existing = new();
        source.Items.Add(item);
        destination.Items.Add(existing);
        int removedCount = 0;
        int addedCount = 0;
        source.ItemRemoved += (sender, e) => removedCount++;
        destination.ItemAdded += (sender, e) => addedCount++;

        try
        {
            Assert.Throws<ArgumentOutOfRangeException>("index", () => destination.Items.Insert(index, item));

            Assert.Same(source, item.Owner);
            Assert.Same(item, Assert.Single(source.Items));
            Assert.Same(existing, Assert.Single(destination.Items));
            Assert.Equal(0, removedCount);
            Assert.Equal(0, addedCount);
            Assert.False(source.IsHandleCreated);
            Assert.False(destination.IsHandleCreated);
        }
        finally
        {
            // Restore ownership after a failed assertion so a broken Debug build can dispose the item.
            if (item.Owner is ToolStrip owner && !owner.Items.Contains(item))
            {
                owner.Items.Add(item);
            }
        }
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void ToolStripItemCollection_Insert_ExistingItemAtCount_MovesToEnd(int itemIndex)
    {
        using ToolStrip toolStrip = new();
        using ToolStripButton first = new();
        using ToolStripButton second = new();
        toolStrip.Items.AddRange([first, second]);
        ToolStripItem item = toolStrip.Items[itemIndex];
        ToolStripItem other = toolStrip.Items[1 - itemIndex];

        try
        {
            toolStrip.Items.Insert(toolStrip.Items.Count, item);

            Assert.Equal(new[] { other, item }, toolStrip.Items.Cast<ToolStripItem>());
            Assert.Same(toolStrip, item.Owner);
            Assert.False(toolStrip.IsHandleCreated);
        }
        finally
        {
            if (item.Owner is ToolStrip owner && !owner.Items.Contains(item))
            {
                owner.Items.Add(item);
            }
        }
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ToolStripItemCollection_Insert_ItemFromOtherOwner_Success(int index)
    {
        using ToolStrip source = new();
        using ToolStrip destination = new();
        using ToolStripButton item = new();
        using ToolStripButton first = new();
        using ToolStripButton second = new();
        source.Items.Add(item);
        destination.Items.AddRange([first, second]);

        destination.Items.Insert(index, item);

        Assert.Empty(source.Items);
        Assert.Equal(3, destination.Items.Count);
        Assert.Same(item, destination.Items[index]);
        Assert.Same(destination, item.Owner);
        Assert.Equal(new[] { first, second }, destination.Items.Cast<ToolStripItem>().Where(value => value != item));
        Assert.False(source.IsHandleCreated);
        Assert.False(destination.IsHandleCreated);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_Insert_NullItemAndInvalidIndex_ThrowsArgumentNullException()
    {
        using ToolStrip toolStrip = new();

        Assert.Throws<ArgumentNullException>("value", () => toolStrip.Items.Insert(-1, null!));

        Assert.Empty(toolStrip.Items);
        Assert.False(toolStrip.IsHandleCreated);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_Insert_ReadOnlyAndInvalidIndex_ThrowsNotSupportedException()
    {
        using ToolStrip toolStrip = new();
        using ToolStripButton item = new();
        ToolStripItemCollection collection = new(toolStrip, itemsCollection: true, isReadOnly: true);

        Assert.Throws<NotSupportedException>(() => collection.Insert(-1, item));

        Assert.Empty(collection);
        Assert.Null(item.Owner);
        Assert.False(toolStrip.IsHandleCreated);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_Insert_NonOwningCollectionAtCount_PreservesOwner()
    {
        using ToolStrip toolStrip = new();
        using ToolStripButton item = new();
        toolStrip.Items.Add(item);
        ToolStripItemCollection collection = new(toolStrip, [item]);

        collection.Insert(collection.Count, item);

        Assert.Equal(new[] { item, item }, collection.Cast<ToolStripItem>());
        Assert.Same(item, Assert.Single(toolStrip.Items));
        Assert.Same(toolStrip, item.Owner);
        Assert.False(toolStrip.IsHandleCreated);
    }

    private ToolStripItem[] CreateToolStripItems(params (string Key, string Name)[] items) =>
        items.Select(item => new ToolStripButton(item.Name) { Name = item.Key }).ToArray();

    [WinFormsFact]
    public void ToolStripItemCollection_Constructor_ToolStripOwnerAndItems_Success()
    {
        using ToolStrip toolStrip = new();
        ToolStripItem[] items = CreateToolStripItems(("key1", "Item1"), ("key2", "Item2"));

        ToolStripItemCollection collection = new(toolStrip, items);

        collection.Count.Should().Be(2);
        collection[0].Text.Should().Be("Item1");
        collection[1].Text.Should().Be("Item2");
    }

    private ToolStripItemCollection CreateToolStripItemCollectionWithItems(params (string Key, string Name)[] items)
    {
        using ToolStrip toolStrip = new();
        ToolStripItem[] toolStripItems = items.Select(item => new ToolStripButton(item.Name) { Name = item.Key }).ToArray();
        return new ToolStripItemCollection(toolStrip, toolStripItems);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_Indexer_ValidKey_ReturnsExpected()
    {
        ToolStripItemCollection collection = CreateToolStripItemCollectionWithItems(
            ("key1", "Item1"),
            ("key2", "Item2")
        );

        collection["key1"].Should().Be(collection[0]);
        collection["key2"].Should().Be(collection[1]);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_Indexer_InvalidOrNullOrEmptyKey_ReturnsNull()
    {
        ToolStripItemCollection collection = CreateToolStripItemCollectionWithItems(
            ("key1", "Item1"),
            ("key2", "Item2")
        );

        collection["invalidKey"].Should().BeNull();
        collection[null].Should().BeNull();
        collection[string.Empty].Should().BeNull();
    }

    [WinFormsFact]
    public void ToolStripItemCollection_ContainsKey_ValidKey_ReturnsTrue()
    {
        ToolStripItemCollection collection = CreateToolStripItemCollectionWithItems(
            ("key1", "Item1"),
            ("key2", "Item2")
        );

        collection.ContainsKey("key1").Should().BeTrue();
        collection.ContainsKey("key2").Should().BeTrue();
    }

    [WinFormsFact]
    public void ToolStripItemCollection_ContainsKey_InvalidOrNullOrEmptyKey_ReturnsFalse()
    {
        ToolStripItemCollection collection = CreateToolStripItemCollectionWithItems(
            ("key1", "Item1"),
            ("key2", "Item2")
        );

        collection.ContainsKey("invalidKey").Should().BeFalse();
        collection.ContainsKey(null).Should().BeFalse();
        collection.ContainsKey(string.Empty).Should().BeFalse();
    }

    [WinFormsTheory]
    [InlineData("key1", 0)]
    [InlineData("key2", 1)]
    [InlineData("key3", 2)]
    public void ToolStripItemCollection_IndexOfKey_ValidKey_ReturnsExpected(string key, int expectedIndex)
    {
        ToolStripItemCollection collection = CreateToolStripItemCollectionWithItems(
            ("key1", "Item1"),
            ("key2", "Item2"),
            ("key3", "Item3")
        );

        collection.IndexOfKey(key).Should().Be(expectedIndex);
    }

    [WinFormsTheory]
    [InlineData("invalidKey", -1)]
    [InlineData("key4", -1)]
    [InlineData("", -1)]
    public void ToolStripItemCollection_IndexOfKey_InvalidOrEmptyKey_ReturnsMinusOne(string key, int expectedIndex)
    {
        ToolStripItemCollection collection = CreateToolStripItemCollectionWithItems(
            ("key1", "Item1"),
            ("key2", "Item2"),
            ("key3", "Item3")
        );

        collection.IndexOfKey(key).Should().Be(expectedIndex);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_IsValidIndex_ValidIndex_ReturnsTrue()
    {
        using ToolStrip toolStrip = new();
        ToolStripItem[] items = CreateToolStripItems(("key1", "Item1"), ("key2", "Item2"));
        ToolStripItemCollection collection = new(toolStrip, items);

        dynamic accessor = collection.TestAccessor.Dynamic;

        ((bool)accessor.IsValidIndex(0)).Should().BeTrue();
        ((bool)accessor.IsValidIndex(1)).Should().BeTrue();
    }

    [WinFormsFact]
    public void ToolStripItemCollection_IsValidIndex_InvalidIndex_ReturnsFalse()
    {
        using ToolStrip toolStrip = new();
        ToolStripItem[] items = CreateToolStripItems(("key1", "Item1"), ("key2", "Item2"));
        ToolStripItemCollection collection = new(toolStrip, items);

        dynamic accessor = collection.TestAccessor.Dynamic;

        ((bool)accessor.IsValidIndex(-1)).Should().BeFalse();
        ((bool)accessor.IsValidIndex(2)).Should().BeFalse();
    }

    [WinFormsFact]
    public void ToolStripItemCollection_RemoveByKey_ValidKey_RemovesItem()
    {
        using ToolStrip toolStrip = new();
        ToolStripItem[] items = CreateToolStripItems(("key1", "Item1"), ("key2", "Item2"));
        ToolStripItemCollection collection = new(toolStrip, items);

        collection.ContainsKey("key1").Should().BeTrue();

        collection.RemoveByKey("key1");

        collection.ContainsKey("key1").Should().BeFalse();
        collection.Count.Should().Be(1);
        collection[0].Text.Should().Be("Item2");
    }

    [WinFormsFact]
    public void ToolStripItemCollection_RemoveByKey_InvalidKey_DoesNothing()
    {
        ToolStripItemCollection collection = CreateToolStripItemCollectionWithItems(
            ("key1", "Item1"),
            ("key2", "Item2")
        );

        collection.RemoveByKey("invalidKey");

        collection.Contains(collection[0]).Should().BeTrue();
        collection.Contains(collection[1]).Should().BeTrue();
    }

    [WinFormsFact]
    public void ToolStripItemCollection_MoveItem_ItemWithParent_MovesItem()
    {
        using ToolStrip toolStrip1 = new();
        using ToolStrip toolStrip2 = new();
        ToolStripItem[] items = CreateToolStripItems(("key1", "Item1"), ("key2", "Item2"));
        toolStrip1.Items.AddRange(items);

        ToolStripItemCollection collection = new(toolStrip2, Array.Empty<ToolStripItem>());
        collection.MoveItem(items[0]);

        toolStrip1.Items.Contains(items[0]).Should().BeFalse();
        toolStrip1.Items.Contains(items[1]).Should().BeTrue();
        collection.Contains(items[0]).Should().BeTrue();
    }

    [WinFormsFact]
    public void ToolStripItemCollection_MoveItem_Index_ValidItem_MovesItem()
    {
        using ToolStrip toolStrip = new();
        ToolStripItem[] items = CreateToolStripItems(("key1", "Item1"), ("key2", "Item2"), ("key3", "Item3"));
        ToolStripItemCollection collection = new(toolStrip, items);

        collection.MoveItem(index: 1, items[2]);

        collection.IndexOf(items[2]).Should().Be(1);
        collection.IndexOf(items[0]).Should().Be(0);
        collection.IndexOf(items[1]).Should().Be(2);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_MoveItem_MovesItemFromToolStripToCollection()
    {
        using ToolStrip toolStrip1 = new();
        using ToolStrip toolStrip2 = new();
        ToolStripItem[] items = CreateToolStripItems(("key1", "Item1"), ("key2", "Item2"));
        toolStrip1.Items.AddRange(items);

        ToolStripItemCollection collection = new(toolStrip2, Array.Empty<ToolStripItem>());
        collection.MoveItem(index: 0, items[0]);

        toolStrip1.Items.Contains(items[0]).Should().BeFalse();
        toolStrip1.Items.Contains(items[1]).Should().BeTrue();
        collection.Contains(items[0]).Should().BeTrue();
        collection.IndexOf(items[0]).Should().Be(0);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_Add_Image_Success()
    {
        using ToolStrip toolStrip = new();
        ToolStripItemCollection collection = new(toolStrip, Array.Empty<ToolStripItem>());
        using Bitmap image = new(10, 10);

        ToolStripItem item = collection.Add(image);

        item.Should().NotBeNull();
        item.Image.Should().Be(image);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_Add_TextAndImage_Success()
    {
        using ToolStrip toolStrip = new();
        ToolStripItemCollection collection = new(toolStrip, Array.Empty<ToolStripItem>());
        string text = "Test";
        using Bitmap image = new(10, 10);

        ToolStripItem item = collection.Add(text, image);

        item.Should().NotBeNull();
        item.Text.Should().Be(text);
        item.Image.Should().Be(image);
    }

    // Records membership notifications. Unexpected sender, ownership or membership seen while a notification fires
    // is recorded as an extra entry rather than thrown, so the operation under test always completes.
    private static void TrackMembership(ToolStrip toolStrip, string label, List<string> log)
    {
        toolStrip.ItemAdded += (sender, e) =>
        {
            ToolStripItem item = e.Item!;
            log.Add($"{label}.Added:{item.Name}@{toolStrip.Items.IndexOf(item)}");
            if (sender != toolStrip || item.Owner != toolStrip)
            {
                log.Add($"{label}.Added:{item.Name} has an unexpected sender or owner");
            }
        };

        toolStrip.ItemRemoved += (sender, e) =>
        {
            ToolStripItem item = e.Item!;
            log.Add($"{label}.Removed:{item.Name}");
            if (sender != toolStrip || item.Owner is not null || item.Parent is not null || toolStrip.Items.Contains(item))
            {
                log.Add($"{label}.Removed:{item.Name} is still attached");
            }
        };
    }

    private static void AddItems(ToolStrip toolStrip, params ToolStripItem[] items)
    {
        foreach (ToolStripItem item in items)
        {
            toolStrip.Items.Add(item);
        }
    }

    [WinFormsFact]
    public void ToolStripItemCollection_AddAndInsert_RaiseItemAddedWithOwnerInOrder()
    {
        // Adding and inserting makes the strip the owner of each item in the requested order and raises one
        // ItemAdded per item once it is a member, keeping each item available.
        using ToolStrip toolStrip = new();
        using ToolStripButton first = new() { Name = "first" };
        using ToolStripButton second = new() { Name = "second" };
        using ToolStripButton third = new() { Name = "third" };
        List<string> log = [];
        TrackMembership(toolStrip, "strip", log);

        toolStrip.Items.Add(first);
        toolStrip.Items.Add(second);
        toolStrip.Items.Insert(1, third);

        Assert.Equal(new[] { "strip.Added:first@0", "strip.Added:second@1", "strip.Added:third@1" }, log);
        Assert.Equal(new ToolStripItem[] { first, third, second }, toolStrip.Items.Cast<ToolStripItem>());
        foreach (ToolStripItem item in toolStrip.Items)
        {
            Assert.Same(toolStrip, item.Owner);
            Assert.True(item.Available);
        }

        Assert.False(toolStrip.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData("Remove")]
    [InlineData("RemoveAt")]
    [InlineData("RemoveByKey")]
    [InlineData("IListRemove")]
    [InlineData("IListRemoveAt")]
    public void ToolStripItemCollection_RemoveMember_RaisesItemRemovedAndDetachesOwnerAndParent(string removal)
    {
        // Every removal API detaches only the targeted member: one ItemRemoved, owner and current parent cleared,
        // siblings kept in order, the item left undisposed and its enabled state no longer tied to the old owner.
        using ToolStrip toolStrip = new() { Enabled = false };
        using ToolStripButton first = new() { Name = "first" };
        using ToolStripButton middle = new() { Name = "middle" };
        using ToolStripButton last = new() { Name = "last" };
        AddItems(toolStrip, first, middle, last);
        middle.Parent = toolStrip;
        List<string> log = [];
        TrackMembership(toolStrip, "strip", log);
        Assert.False(middle.Enabled);
        Assert.True(middle.Visible);

        switch (removal)
        {
            case "Remove":
                toolStrip.Items.Remove(middle);
                break;
            case "RemoveAt":
                toolStrip.Items.RemoveAt(1);
                break;
            case "RemoveByKey":
                toolStrip.Items.RemoveByKey("MIDDLE");
                break;
            case "IListRemove":
                ((IList)toolStrip.Items).Remove(middle);
                break;
            case "IListRemoveAt":
                ((IList)toolStrip.Items).RemoveAt(1);
                break;
        }

        Assert.Equal(new[] { "strip.Removed:middle" }, log);
        Assert.Equal(new ToolStripItem[] { first, last }, toolStrip.Items.Cast<ToolStripItem>());
        Assert.Null(middle.Owner);
        Assert.Null(middle.Parent);
        Assert.False(middle.Visible);
        Assert.True(middle.Available);
        Assert.True(middle.Enabled);
        Assert.False(middle.IsDisposed);
        Assert.Same(toolStrip, first.Owner);
        Assert.Same(toolStrip, last.Owner);
        Assert.False(first.Enabled);
        Assert.False(toolStrip.IsHandleCreated);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_RemoveNonMember_LeavesMembershipAndOwnershipUnchanged()
    {
        // Removal requests that match no member (an item owned elsewhere, an unowned item, a missing, null or empty
        // key, or an out-of-range index) must not raise notifications or change any item's owner.
        using ToolStrip toolStrip = new();
        using ToolStrip other = new();
        using ToolStripButton member = new() { Name = "member" };
        using ToolStripButton foreign = new() { Name = "foreign" };
        using ToolStripButton unowned = new() { Name = "unowned" };
        toolStrip.Items.Add(member);
        other.Items.Add(foreign);
        List<string> log = [];
        TrackMembership(toolStrip, "strip", log);
        TrackMembership(other, "other", log);

        toolStrip.Items.Remove(foreign);
        toolStrip.Items.Remove(unowned);
        toolStrip.Items.RemoveByKey("foreign");
        toolStrip.Items.RemoveByKey("missing");
        toolStrip.Items.RemoveByKey(null);
        toolStrip.Items.RemoveByKey(string.Empty);
        Assert.Throws<IndexOutOfRangeException>(() => toolStrip.Items.RemoveAt(-1));
        Assert.Throws<IndexOutOfRangeException>(() => toolStrip.Items.RemoveAt(1));

        Assert.Empty(log);
        Assert.Same(member, Assert.Single(toolStrip.Items));
        Assert.Same(foreign, Assert.Single(other.Items));
        Assert.Same(toolStrip, member.Owner);
        Assert.Same(other, foreign.Owner);
        Assert.Null(unowned.Owner);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_Clear_RaisesItemRemovedFromLastToFirst()
    {
        // Clearing removes members from the end, notifying once per item after its owner and parent are released.
        // Clearing an empty collection is silent, and cleared items stay usable by another strip.
        using ToolStrip toolStrip = new();
        using ToolStrip destination = new();
        using ToolStripButton first = new() { Name = "first" };
        using ToolStripButton second = new() { Name = "second" };
        using ToolStripButton third = new() { Name = "third" };
        AddItems(toolStrip, first, second, third);
        second.Parent = toolStrip;
        List<string> log = [];
        TrackMembership(toolStrip, "strip", log);
        TrackMembership(destination, "destination", log);

        toolStrip.Items.Clear();

        Assert.Equal(new[] { "strip.Removed:third", "strip.Removed:second", "strip.Removed:first" }, log);
        Assert.Empty(toolStrip.Items);
        foreach (ToolStripButton item in new[] { first, second, third })
        {
            Assert.Null(item.Owner);
            Assert.Null(item.Parent);
            Assert.False(item.IsDisposed);
        }

        log.Clear();
        toolStrip.Items.Clear();
        Assert.Empty(log);

        destination.Items.Add(second);
        Assert.Equal(new[] { "destination.Added:second@0" }, log);
        Assert.Same(destination, second.Owner);
        Assert.Empty(toolStrip.Items);
    }

    [WinFormsTheory]
    [InlineData("Add", 1)]
    [InlineData("Insert", 0)]
    [InlineData("IListAdd", 1)]
    [InlineData("IListInsert", 0)]
    public void ToolStripItemCollection_TransferToOtherStrip_RemovesFromSourceBeforeAddingToDestination(string transfer, int expectedIndex)
    {
        // Adding an item owned by another strip transfers it: the source raises ItemRemoved with the item already
        // unowned before the destination raises ItemAdded, the stale parent is cleared, the source keeps its
        // remaining order, and the item's enabled state follows the destination instead of the source.
        using ToolStrip source = new() { Name = "source", Enabled = false };
        using ToolStrip destination = new() { Name = "destination" };
        using ToolStripButton before = new() { Name = "before" };
        using ToolStripButton moving = new() { Name = "moving" };
        using ToolStripButton after = new() { Name = "after" };
        using ToolStripButton existing = new() { Name = "existing" };
        AddItems(source, before, moving, after);
        destination.Items.Add(existing);
        moving.Parent = source;
        List<string> log = [];
        TrackMembership(source, "source", log);
        TrackMembership(destination, "destination", log);
        moving.OwnerChanged += (sender, e) => log.Add($"OwnerChanged:{moving.Owner?.Name ?? "null"}");
        Assert.False(moving.Enabled);

        switch (transfer)
        {
            case "Add":
                destination.Items.Add(moving);
                break;
            case "Insert":
                destination.Items.Insert(0, moving);
                break;
            case "IListAdd":
                ((IList)destination.Items).Add(moving);
                break;
            case "IListInsert":
                ((IList)destination.Items).Insert(0, moving);
                break;
        }

        Assert.Equal(
            new[]
            {
                "OwnerChanged:null",
                "source.Removed:moving",
                "OwnerChanged:destination",
                $"destination.Added:moving@{expectedIndex}"
            },
            log);
        Assert.Equal(new ToolStripItem[] { before, after }, source.Items.Cast<ToolStripItem>());
        Assert.Equal(2, destination.Items.Count);
        Assert.Same(moving, destination.Items[expectedIndex]);
        Assert.Same(existing, destination.Items[1 - expectedIndex]);
        Assert.Same(destination, moving.Owner);
        Assert.Null(moving.Parent);
        Assert.True(moving.Enabled);
        Assert.False(before.Enabled);
        Assert.False(source.IsHandleCreated);
        Assert.False(destination.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(0, 1, "b,a,c")]
    [InlineData(2, 0, "c,a,b")]
    [InlineData(0, 2, "b,c,a")]
    public void ToolStripItemCollection_InsertExistingMember_ReordersWithRemovedThenAdded(int fromIndex, int toIndex, string expectedOrder)
    {
        // Inserting an item the strip already owns moves it within the same strip: it is first removed (raising
        // ItemRemoved) and then inserted at the requested position in the shortened list (raising ItemAdded).
        using ToolStrip toolStrip = new();
        using ToolStripButton a = new() { Name = "a" };
        using ToolStripButton b = new() { Name = "b" };
        using ToolStripButton c = new() { Name = "c" };
        AddItems(toolStrip, a, b, c);
        ToolStripItem moving = toolStrip.Items[fromIndex];
        List<string> log = [];
        TrackMembership(toolStrip, "strip", log);

        toolStrip.Items.Insert(toIndex, moving);

        Assert.Equal(new[] { $"strip.Removed:{moving.Name}", $"strip.Added:{moving.Name}@{toIndex}" }, log);
        Assert.Equal(expectedOrder, string.Join(",", toolStrip.Items.Cast<ToolStripItem>().Select(item => item.Name)));
        Assert.Same(toolStrip, moving.Owner);
        Assert.Equal(3, toolStrip.Items.Count);
        Assert.False(toolStrip.IsHandleCreated);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_RemoveItemHostedByOtherParent_ReleasesOwnerParentAndHostCache()
    {
        // An item can be owned by one strip while displayed by another, as with overflow hosting. Its enabled state
        // follows the owner and its visibility follows the current parent. Removing it from the owner releases both,
        // and the hosting strip drops its cached mouse references to that item but not to other items.
        using ToolStrip owner = new() { Enabled = false };
        using ToolStrip host = new();
        using ToolStripButton hosted = new() { Name = "hosted" };
        using ToolStripButton sibling = new() { Name = "sibling" };
        AddItems(owner, hosted, sibling);
        hosted.Parent = host;

        Assert.Same(owner, hosted.Owner);
        Assert.Same(host, hosted.Parent);
        Assert.Same(host, hosted.GetCurrentParent());
        Assert.Contains(hosted, owner.Items.Cast<ToolStripItem>());
        Assert.Empty(host.Items);
        Assert.False(hosted.Enabled);
        Assert.True(hosted.Visible);
        Assert.True(hosted.Available);

        dynamic hostAccessor = host.TestAccessor.Dynamic;
        hostAccessor._lastMouseActiveItem = hosted;
        hostAccessor._lastMouseDownedItem = hosted;

        owner.Items.Remove(sibling);

        Assert.Same(hosted, (ToolStripItem?)hostAccessor._lastMouseActiveItem);
        Assert.Same(hosted, (ToolStripItem?)hostAccessor._lastMouseDownedItem);

        owner.Items.Remove(hosted);

        Assert.Null((ToolStripItem?)hostAccessor._lastMouseActiveItem);
        Assert.Null((ToolStripItem?)hostAccessor._lastMouseDownedItem);
        Assert.Null(hosted.Owner);
        Assert.Null(hosted.Parent);
        Assert.False(hosted.Visible);
        Assert.True(hosted.Available);
        Assert.True(hosted.Enabled);
        Assert.Empty(owner.Items);
        Assert.False(owner.IsHandleCreated);
        Assert.False(host.IsHandleCreated);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_NonOwningCollection_DoesNotChangeOwnershipOrNotify()
    {
        // A displayed-items view only tracks references. Adding, inserting, removing and clearing there must not
        // transfer ownership, change the items' current parent, change the owning strip's items, or raise events.
        // The view may already hold the strip's own displayed items (such as its grip), so order is checked
        // relative to that initial content.
        using ToolStrip owner = new();
        using ToolStrip viewOwner = new();
        using ToolStripButton first = new() { Name = "first" };
        using ToolStripButton second = new() { Name = "second" };
        AddItems(owner, first, second);
        first.Parent = owner;
        second.Parent = owner;
        List<string> log = [];
        TrackMembership(owner, "owner", log);
        TrackMembership(viewOwner, "viewOwner", log);

        ToolStripItemCollection view = viewOwner.DisplayedItems;
        ToolStripItem[] initial = [.. view.Cast<ToolStripItem>()];
        Assert.DoesNotContain(first, initial);
        Assert.DoesNotContain(second, initial);
        view.Add(second);
        view.Insert(0, first);

        ToolStripItem[] expected = [first, .. initial, second];
        Assert.Equal(expected, view.Cast<ToolStripItem>());
        AssertOwnerAndParent();

        view.Remove(second);
        expected = [first, .. initial];
        Assert.Equal(expected, view.Cast<ToolStripItem>());
        AssertOwnerAndParent();

        view.Clear();

        Assert.Empty(view);
        Assert.Empty(log);
        Assert.Equal(new ToolStripItem[] { first, second }, owner.Items.Cast<ToolStripItem>());
        Assert.Empty(viewOwner.Items);
        AssertOwnerAndParent();

        void AssertOwnerAndParent()
        {
            Assert.Same(owner, first.Owner);
            Assert.Same(owner, second.Owner);
            Assert.Same(owner, first.Parent);
            Assert.Same(owner, second.Parent);
        }
    }

    [WinFormsFact]
    public void ToolStripItemCollection_KeySearch_TracksCurrentMembershipAndNames()
    {
        // Key lookups are case-insensitive and initially resolve to the first matching member. After removals,
        // renames and re-insertions they must only return a current member whose name still matches the key.
        using ToolStrip toolStrip = new();
        using ToolStripButton first = new() { Name = "first" };
        using ToolStripButton target = new() { Name = "Target" };
        using ToolStripButton duplicate = new() { Name = "target" };
        AddItems(toolStrip, first, target, duplicate);

        Assert.Equal(1, toolStrip.Items.IndexOfKey("TARGET"));
        Assert.Same(target, toolStrip.Items["target"]);
        Assert.Equal(new ToolStripItem[] { target, duplicate }, toolStrip.Items.Find("TARGET", searchAllChildren: false));

        // Cache the first position, then remove the item that occupied it.
        Assert.Equal(0, toolStrip.Items.IndexOfKey("first"));
        toolStrip.Items.RemoveAt(0);

        Assert.Equal(-1, toolStrip.Items.IndexOfKey("first"));
        Assert.False(toolStrip.Items.ContainsKey("first"));
        Assert.Null(toolStrip.Items["first"]);
        Assert.Null(first.Owner);
        Assert.Equal(0, toolStrip.Items.IndexOfKey("target"));

        toolStrip.Items.Remove(target);

        Assert.Same(duplicate, toolStrip.Items["Target"]);
        Assert.Equal(0, toolStrip.Items.IndexOfKey("TARGET"));

        duplicate.Name = "renamed";

        Assert.False(toolStrip.Items.ContainsKey("target"));
        Assert.Null(toolStrip.Items["target"]);
        Assert.Empty(toolStrip.Items.Find("target", searchAllChildren: false));
        Assert.Same(duplicate, toolStrip.Items["RENAMED"]);

        toolStrip.Items.Insert(0, target);

        Assert.Equal(0, toolStrip.Items.IndexOfKey("target"));
        Assert.Equal(1, toolStrip.Items.IndexOfKey("renamed"));
        Assert.Same(toolStrip, target.Owner);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_KeySearch_DuplicateKeyFromRename_KeepsCachedMatchUntilLookupMisses()
    {
        // Key lookups remember the last matching position and reuse it while that item's name still matches.
        // When an earlier item is renamed to the same key, keyed lookups keep returning the later cached item
        // rather than the first match, while Find reports both in collection order. A lookup that misses clears
        // the cached position, after which the search returns the first matching item again.
        using ToolStrip toolStrip = new();
        using ToolStripButton first = new() { Name = "alpha" };
        using ToolStripButton second = new() { Name = "beta" };
        AddItems(toolStrip, first, second);

        Assert.Equal(1, toolStrip.Items.IndexOfKey("beta"));

        first.Name = "BETA";

        Assert.Equal(1, toolStrip.Items.IndexOfKey("beta"));
        Assert.Same(second, toolStrip.Items["Beta"]);
        Assert.True(toolStrip.Items.ContainsKey("beta"));
        Assert.Equal(new ToolStripItem[] { first, second }, toolStrip.Items.Find("beta", searchAllChildren: false));
        Assert.Equal(new ToolStripItem[] { first, second }, toolStrip.Items.Cast<ToolStripItem>());
        Assert.Same(toolStrip, first.Owner);
        Assert.Same(toolStrip, second.Owner);

        // The later item is still the cached match right up until a lookup misses.
        Assert.Equal(1, toolStrip.Items.IndexOfKey("beta"));
        Assert.Equal(-1, toolStrip.Items.IndexOfKey("missing"));

        Assert.Equal(0, toolStrip.Items.IndexOfKey("beta"));
        Assert.Same(first, toolStrip.Items["BETA"]);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_DisposeMember_RemovesItOnceAndKeepsSiblingOrder()
    {
        // Disposing an owned item removes it from its owner exactly once with an ItemRemoved notification, keeps
        // the remaining items in order and releases its owner and parent. Disposing it again raises nothing.
        using ToolStrip toolStrip = new();
        using ToolStripButton first = new() { Name = "first" };
        using ToolStripButton middle = new() { Name = "middle" };
        using ToolStripButton last = new() { Name = "last" };
        AddItems(toolStrip, first, middle, last);
        middle.Parent = toolStrip;
        List<string> log = [];
        TrackMembership(toolStrip, "strip", log);
        int ownerChangedCount = 0;
        middle.OwnerChanged += (sender, e) => ownerChangedCount++;

        middle.Dispose();

        Assert.Equal(new[] { "strip.Removed:middle" }, log);
        Assert.Equal(new ToolStripItem[] { first, last }, toolStrip.Items.Cast<ToolStripItem>());
        Assert.True(middle.IsDisposed);
        Assert.Null(middle.Owner);
        Assert.Null(middle.Parent);
        Assert.Equal(0, ownerChangedCount);

        middle.Dispose();

        Assert.Equal(new[] { "strip.Removed:middle" }, log);
        Assert.Equal(new ToolStripItem[] { first, last }, toolStrip.Items.Cast<ToolStripItem>());
        Assert.False(first.IsDisposed);
        Assert.False(last.IsDisposed);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_DisposeOwner_DisposesOnlyCurrentMembers()
    {
        // Disposing a strip disposes the items it currently owns. An item transferred to another strip beforehand
        // survives, stays owned by the new strip, and the new strip receives no notifications.
        using ToolStrip destination = new();
        using ToolStripButton kept = new() { Name = "kept" };
        using ToolStripButton moved = new() { Name = "moved" };
        using ToolStrip source = new();
        AddItems(source, kept, moved);
        destination.Items.Add(moved);
        List<string> log = [];
        TrackMembership(destination, "destination", log);

        source.Dispose();

        Assert.True(kept.IsDisposed);
        Assert.Null(kept.Owner);
        Assert.False(moved.IsDisposed);
        Assert.Same(destination, moved.Owner);
        Assert.Same(moved, Assert.Single(destination.Items));
        Assert.Empty(log);
    }

    [WinFormsTheory]
    [InlineData(true, true, true, 1)]
    [InlineData(false, true, true, 0)]
    [InlineData(true, false, true, 0)]
    [InlineData(true, true, false, 0)]
    public void ToolStripItemCollection_PerformClickOnMember_RaisesItemClickedOnlyWhenEnabledAndAvailable(
        bool itemEnabled,
        bool available,
        bool ownerEnabled,
        int expectedCount)
    {
        // A member's click reaches the owner's ItemClicked only when the item is enabled and available and its
        // owner is enabled. Otherwise neither Click nor ItemClicked is raised, and membership never changes.
        using ToolStrip owner = new() { Enabled = ownerEnabled };
        using ToolStripButton item = new() { Enabled = itemEnabled, Available = available };
        owner.Items.Add(item);
        int clickCount = 0;
        item.Click += (sender, e) => clickCount++;
        int itemClickedCount = 0;
        owner.ItemClicked += (sender, e) =>
        {
            Assert.Same(owner, sender);
            Assert.Same(item, e.ClickedItem);
            itemClickedCount++;
        };

        item.PerformClick();

        Assert.Equal(expectedCount, clickCount);
        Assert.Equal(expectedCount, itemClickedCount);
        Assert.Same(owner, item.Owner);
        Assert.Same(item, Assert.Single(owner.Items));
        Assert.Equal(available, item.Available);
        Assert.False(owner.IsHandleCreated);
    }

    [WinFormsFact]
    public void ToolStripItemCollection_PerformClick_RaisesItemClickedOnCurrentOwnerOnly()
    {
        // ItemClicked is routed to the item's current owner. After a transfer only the new owner is notified, a
        // separate display parent never is, and once removed the item still clicks but no strip is notified.
        using ToolStrip source = new() { Name = "source" };
        using ToolStrip destination = new() { Name = "destination" };
        using ToolStrip host = new() { Name = "host" };
        using ToolStripButton item = new() { Name = "item" };
        List<string> clicks = [];
        foreach (ToolStrip toolStrip in new[] { source, destination, host })
        {
            toolStrip.ItemClicked += (sender, e) => clicks.Add($"{((ToolStrip)sender!).Name}:{e.ClickedItem!.Name}");
        }

        int clickCount = 0;
        item.Click += (sender, e) => clickCount++;
        source.Items.Add(item);
        item.Parent = host;

        item.PerformClick();

        Assert.Equal(new[] { "source:item" }, clicks);

        destination.Items.Add(item);
        item.Parent = host;
        item.PerformClick();

        Assert.Equal(new[] { "source:item", "destination:item" }, clicks);

        destination.Items.Remove(item);
        item.PerformClick();

        Assert.Equal(new[] { "source:item", "destination:item" }, clicks);
        Assert.Equal(3, clickCount);
        Assert.Null(item.Owner);
        Assert.Empty(source.Items);
        Assert.Empty(destination.Items);
        Assert.Empty(host.Items);
    }
}
