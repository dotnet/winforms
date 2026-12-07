// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests selected ListView entries through the item and index views.
/// </summary>
public class ListViewSelectedCollectionContractTests
{
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectedViews_AccessPathsAndDuplicateKeys_TrackOwnerChanges(bool createHandle)
    {
        // Pre-handle item flags materialize into native selection, and key lookup refreshes after mutation.
        using ListView owner = new();
        ListViewItem first = new("first") { Name = "duplicate" };
        ListViewItem middle = new("middle") { Name = "duplicate" };
        ListViewItem last = new("last") { Name = "DUPLICATE" };
        owner.Items.AddRange([first, middle, last]);
        if (createHandle)
        {
            _ = owner.Handle;
        }

        first.Selected = true;
        last.Selected = true;
        if (!createHandle)
        {
            Assert.Empty(owner.SelectedIndices);
            Assert.Empty(owner.SelectedItems);
            Assert.True(first.Selected);
            Assert.True(last.Selected);
            Assert.False(owner.IsHandleCreated);
            _ = owner.Handle;
        }

        var indices = owner.SelectedIndices;
        var items = owner.SelectedItems;

        Assert.Equal(2, indices.Count);
        Assert.Equal(2, items.Count);
        Assert.Equal(new[] { 0, 2 }, indices.Cast<int>());
        Assert.Equal(new[] { first, last }, items.Cast<ListViewItem>());
        Assert.Equal(0, indices[0]);
        Assert.Equal(2, indices[1]);
        Assert.Same(first, items[0]);
        Assert.Same(last, items[1]);
        Assert.True(indices.Contains(2));
        Assert.Equal(1, indices.IndexOf(2));
        Assert.False(indices.Contains(1));
        Assert.Equal(-1, indices.IndexOf(1));
        Assert.True(items.Contains(last));
        Assert.Equal(1, items.IndexOf(last));
        Assert.False(items.Contains(middle));
        Assert.Equal(-1, items.IndexOf(middle));
        int[] copiedIndices = [-1, -1, -1, -1];
        ListViewItem?[] copiedItems = new ListViewItem?[4];
        indices.CopyTo(copiedIndices, 1);
        items.CopyTo(copiedItems, 1);
        Assert.Equal(new[] { -1, 0, 2, -1 }, copiedIndices);
        Assert.Equal(new ListViewItem?[] { null, first, last, null }, copiedItems);
        Assert.True(items.ContainsKey("DuPlIcAtE"));
        Assert.Equal(0, items.IndexOfKey("DuPlIcAtE"));
        Assert.Same(first, items["DuPlIcAtE"]);
        Assert.False(items.ContainsKey(null));
        Assert.Equal(-1, items.IndexOfKey(string.Empty));
        Assert.Null(items["missing"]);

        first.Selected = false;

        Assert.Single(indices);
        Assert.Single(items);
        Assert.Equal(2, indices[0]);
        Assert.Same(last, items[0]);
        Assert.Equal(0, items.IndexOfKey("duplicate"));
        Assert.Same(last, items["duplicate"]);
        owner.Items.RemoveAt(1);
        Assert.Equal(1, indices[0]);
        Assert.Same(last, items[0]);
        items.Clear();
        Assert.Empty(indices);
        Assert.Empty(items);
        Assert.False(last.Selected);
        Assert.Equal(2, owner.Items.Count);
        Assert.False(items.ContainsKey("duplicate"));
        Assert.Equal(-1, items.IndexOfKey("duplicate"));
        Assert.Null(items["duplicate"]);
        Assert.True(owner.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectedViews_MutationDuringEnumeration_RetainsSnapshot(bool createHandle)
    {
        // Existing enumerators retain their snapshots while newly read views reflect deselection and removal.
        using ListView owner = new();
        owner.Items.AddRange([new("first"), new("middle"), new("last")]);
        if (createHandle)
        {
            _ = owner.Handle;
        }

        owner.Items[0].Selected = true;
        ListViewItem last = owner.Items[2];
        last.Selected = true;
        if (!createHandle)
        {
            Assert.Empty(owner.SelectedIndices);
            Assert.Empty(owner.SelectedItems);
            _ = owner.Handle;
        }

        IEnumerator indices = owner.SelectedIndices.GetEnumerator();
        IEnumerator items = owner.SelectedItems.GetEnumerator();
        Assert.True(indices.MoveNext());
        Assert.True(items.MoveNext());

        owner.SelectedItems.Clear();
        owner.Items.Remove(last);

        Assert.True(indices.MoveNext());
        Assert.Equal(2, indices.Current);
        Assert.True(items.MoveNext());
        Assert.Same(last, items.Current);
        Assert.False(indices.MoveNext());
        Assert.False(items.MoveNext());
        Assert.Empty(owner.SelectedIndices);
        Assert.Empty(owner.SelectedItems);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectedViews_IListMutation_DistinguishesSelectionFromOwnership(bool createHandle)
    {
        // Index views allow selection changes; item views reject replacement/addition/removal but allow deselection.
        using ListView owner = new();
        owner.Items.AddRange([new("first"), new("middle"), new("last")]);
        if (createHandle)
        {
            _ = owner.Handle;
        }

        IList indices = owner.SelectedIndices;
        IList items = owner.SelectedItems;
        Assert.False(indices.IsReadOnly);
        Assert.False(indices.IsFixedSize);
        Assert.True(items.IsReadOnly);
        Assert.True(items.IsFixedSize);
        if (!createHandle)
        {
            Assert.Equal(0, indices.Add(2));
            Assert.True(owner.Items[2].Selected);
            Assert.Empty(items);
            Assert.False(owner.IsHandleCreated);
            _ = owner.Handle;
        }

        Assert.Equal(1, indices.Add(2));
        Assert.Equal(1, indices.Add(2));
        Assert.Equal(2, indices[0]);
        Assert.Same(owner.Items[2], items[0]);
        Assert.Throws<NotSupportedException>(() => indices[0] = 0);
        Assert.Throws<NotSupportedException>(() => indices.Insert(0, 0));
        Assert.Throws<NotSupportedException>(() => indices.RemoveAt(0));
        Assert.Throws<ArgumentException>("value", () => indices.Add("invalid"));
        Assert.Throws<ArgumentException>("value", () => indices.Remove("invalid"));
        Assert.Throws<NotSupportedException>(() => items[0] = owner.Items[0]);
        Assert.Throws<NotSupportedException>(() => items.Add(owner.Items[0]));
        Assert.Throws<NotSupportedException>(() => items.Insert(0, owner.Items[0]));
        Assert.Throws<NotSupportedException>(() => items.Remove(owner.Items[2]));
        Assert.Throws<NotSupportedException>(() => items.RemoveAt(0));
        Assert.False(indices.Contains("2"));
        Assert.Equal(-1, indices.IndexOf(null));
        Assert.False(items.Contains("last"));
        Assert.Equal(-1, items.IndexOf(null));
        Assert.Single(indices);
        indices.Remove(2);
        Assert.Empty(items);
        indices.Add(0);
        items.Clear();
        Assert.Empty(indices);
        indices.Add(2);
        indices.Clear();
        Assert.Empty(items);
        Assert.Equal(3, owner.Items.Count);
    }

    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void SelectedViews_InvalidIndices_ThrowWithoutChangingSelection(int index)
    {
        // Invalid view positions and owner indices cannot change existing selection.
        using ListView owner = new();
        owner.Items.Add(new ListViewItem("selected") { Selected = true });
        _ = owner.Handle;

        Assert.Throws<ArgumentOutOfRangeException>(() => owner.SelectedIndices[index]);
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.SelectedItems[index]);
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.SelectedIndices.Add(index));
        Assert.Single(owner.SelectedIndices);
        Assert.True(owner.Items[0].Selected);
    }

    [WinFormsTheory]
    [InlineData(false, "null")]
    [InlineData(false, "negative")]
    [InlineData(false, "capacity")]
    [InlineData(false, "rank")]
    [InlineData(false, "type")]
    [InlineData(true, "null")]
    [InlineData(true, "negative")]
    [InlineData(true, "capacity")]
    [InlineData(true, "rank")]
    [InlineData(true, "type")]
    public void SelectedViews_InvalidCopyDestination_Throws(bool indexView, string failure)
    {
        // Nonempty selected views validate destination arguments without modifying selection.
        using ListView owner = new();
        owner.Items.Add(new ListViewItem("selected") { Selected = true });
        _ = owner.Handle;
        ICollection view = indexView ? owner.SelectedIndices : owner.SelectedItems;
        Array? destination = failure switch
        {
            "null" => null,
            "rank" => new object[1, 1],
            "type" => new string[1],
            "capacity" => Array.Empty<object>(),
            _ => new object[1]
        };
        int offset = failure == "negative" ? -1 : 0;

        switch (failure)
        {
            case "null":
                Assert.Throws<ArgumentNullException>(() => view.CopyTo(destination!, offset));
                break;
            case "negative":
                Assert.Throws<ArgumentOutOfRangeException>(() => view.CopyTo(destination!, offset));
                break;
            case "capacity":
                Assert.Throws<ArgumentException>(() => view.CopyTo(destination!, offset));
                break;
            case "rank":
                Assert.Throws<RankException>(() => view.CopyTo(destination!, offset));
                break;
            case "type":
                Assert.Throws<ArrayTypeMismatchException>(() => view.CopyTo(destination!, offset));
                break;
        }

        Assert.Single(owner.SelectedItems);
        Assert.True(owner.Items[0].Selected);
    }
}
