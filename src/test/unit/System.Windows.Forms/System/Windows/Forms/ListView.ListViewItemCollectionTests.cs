// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.Windows.Forms.Tests;

public class ListView_ListViewItemCollectionTests
{
    [WinFormsFact]
    public void ListViewItemCollection_KeyLookup_AfterInsertAndRemove()
    {
        // A keyed item stays addressable as its index shifts, then detaches without losing its data.
        using ListView listView = new();
        ListViewItem item = new("Project") { Name = "project" };
        ListViewItem.ListViewSubItem detail = item.SubItems.Add("Active");
        detail.Name = "status";
        listView.Items.Add(item);

        Assert.Same(listView, item.ListView);
        Assert.Equal(0, item.Index);
        Assert.Same(item, listView.Items["PROJECT"]);

        ListViewItem first = new("Archive") { Name = "archive" };
        listView.Items.Insert(0, first);

        Assert.Same(first, listView.Items[0]);
        Assert.Same(listView, first.ListView);
        Assert.Equal(0, first.Index);
        Assert.Same(item, listView.Items["PROJECT"]);
        Assert.Equal(1, item.Index);
        Assert.Same(detail, item.SubItems["STATUS"]);

        listView.Items.RemoveByKey("ARCHIVE");

        Assert.Null(listView.Items["archive"]);
        Assert.Null(first.ListView);
        Assert.Equal(-1, first.Index);
        Assert.Equal("archive", first.Name);
        Assert.Same(item, Assert.Single(listView.Items));
        Assert.Same(item, listView.Items["PROJECT"]);
        Assert.Same(listView, item.ListView);
        Assert.Equal(0, item.Index);

        listView.Items.RemoveByKey("PROJECT");

        Assert.Empty(listView.Items);
        Assert.Null(listView.Items["project"]);
        Assert.Null(item.ListView);
        Assert.Equal(-1, item.Index);
        Assert.Equal("project", item.Name);
        Assert.Equal("Project", item.Text);
        Assert.Same(detail, item.SubItems["status"]);
        Assert.Same(item, detail._owner);
        Assert.Equal("Active", detail.Text);
        Assert.False(listView.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ListViewItemCollection_AddOrInsert_ItemOwnedByAnotherListView_ThrowsArgumentException(bool insert)
    {
        // Adding or inserting an attached item into another list must leave both collections unchanged.
        using ListView source = new();
        using ListView destination = new();
        ListViewItem item = source.Items.Add("Original");
        ListViewItem existing = destination.Items.Add("Existing");

        if (insert)
        {
            Assert.Throws<ArgumentException>("items", () => destination.Items.Insert(0, item));
        }
        else
        {
            Assert.Throws<ArgumentException>("items", () => destination.Items.Add(item));
        }

        Assert.Same(item, Assert.Single(source.Items));
        Assert.Same(source, item.ListView);
        Assert.Equal(0, item.Index);
        Assert.Same(existing, Assert.Single(destination.Items));
        Assert.Same(destination, existing.ListView);
        Assert.Equal(0, existing.Index);
        Assert.False(source.IsHandleCreated);
        Assert.False(destination.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData("name2")]
    [InlineData("NAME2")]
    public void ListViewItemCollection_Find_InvokeKeyExists_ReturnsExpected(string key)
    {
        using ListView listView = new();

        ListViewItem child1 = new()
        {
            Name = "name1"
        };
        ListViewItem child2 = new()
        {
            Name = "name2"
        };
        ListViewItem child3 = new()
        {
            Name = "name2"
        };

        var grandchild1 = new ListViewItem.ListViewSubItem
        {
            Name = "name1"
        };
        var grandchild2 = new ListViewItem.ListViewSubItem
        {
            Name = "name2"
        };
        var grandchild3 = new ListViewItem.ListViewSubItem
        {
            Name = "name2"
        };

        ListView.ListViewItemCollection collection = listView.Items;
        child3.SubItems.Add(grandchild1);
        child3.SubItems.Add(grandchild2);
        child3.SubItems.Add(grandchild3);
        collection.Add(child1);
        collection.Add(child2);
        collection.Add(child3);

        // Search all subitems.
        Assert.Equal([child2, child3], collection.Find(key, searchAllSubItems: true));

        // Call again.
        Assert.Equal([child2, child3], collection.Find(key, searchAllSubItems: true));

        // Don't search all subitems.
        Assert.Equal([child2, child3], collection.Find(key, searchAllSubItems: false));

        // Call again.
        Assert.Equal([child2, child3], collection.Find(key, searchAllSubItems: false));
    }

    [WinFormsTheory]
    [InlineData("NoSuchName")]
    [InlineData("abcd")]
    [InlineData("abcde")]
    [InlineData("abcdef")]
    public void ListViewItemCollection_Find_InvokeNoSuchKey_ReturnsEmpty(string key)
    {
        using ListView listView = new();

        ListViewItem child1 = new()
        {
            Name = "name1"
        };
        ListViewItem child2 = new()
        {
            Name = "name2"
        };
        ListViewItem child3 = new()
        {
            Name = "name2"
        };
        var collection = listView.Items;
        collection.Add(child1);
        collection.Add(child2);
        collection.Add(child3);

        Assert.Empty(collection.Find(key, searchAllSubItems: true));
        Assert.Empty(collection.Find(key, searchAllSubItems: false));
    }

    [WinFormsTheory]
    [NullAndEmptyStringData]
    public void ListViewItemCollection_Find_NullOrEmptyKey_ThrowsArgumentNullException(string key)
    {
        using ListView listView = new();
        var collection = listView.Items;
        Assert.Throws<ArgumentNullException>("key", () => collection.Find(key, searchAllSubItems: true));
        Assert.Throws<ArgumentNullException>("key", () => collection.Find(key, searchAllSubItems: false));
    }
}
