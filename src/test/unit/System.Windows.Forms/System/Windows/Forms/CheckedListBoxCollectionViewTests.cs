// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the live checked views and their distinct enumeration contracts.
/// </summary>
public class CheckedListBoxCollectionViewTests
{
    [WinFormsFact]
    public void CheckedViews_OwnerMutations_KeepAllAccessPathsConsistent()
    {
        // Checked and indeterminate duplicate entries remain distinct, and owner mutations update both views.
        using CheckedListBox owner = new();
        object duplicate = new();
        owner.Items.Add(duplicate, CheckState.Unchecked);
        owner.Items.Add("middle", CheckState.Checked);
        owner.Items.Add(duplicate, CheckState.Indeterminate);
        var indices = owner.CheckedIndices;
        var items = owner.CheckedItems;

        AssertViews([1, 2], ["middle", duplicate]);
        owner.Items.Insert(0, "inserted");
        AssertViews([2, 3], ["middle", duplicate]);
        owner.SetItemCheckState(1, CheckState.Checked);
        AssertViews([1, 2, 3], [duplicate, "middle", duplicate]);
        owner.Items.RemoveAt(2);
        AssertViews([1, 2], [duplicate, duplicate]);
        owner.Items.Clear();
        AssertViews([], []);
        Assert.False(owner.IsHandleCreated);

        void AssertViews(int[] expectedIndices, object[] expectedItems)
        {
            Assert.Equal(expectedIndices.Length, indices.Count);
            Assert.Equal(expectedItems.Length, items.Count);
            Assert.Equal(expectedIndices, indices.Cast<int>());
            Assert.Equal(expectedItems, items.Cast<object>());
            int[] copiedIndices = [-1, .. new int[indices.Count], -1];
            object?[] copiedItems = ["prefix", .. new object?[items.Count], "suffix"];
            indices.CopyTo(copiedIndices, 1);
            items.CopyTo(copiedItems, 1);
            int[] expectedCopiedIndices = [-1, .. expectedIndices, -1];
            object?[] expectedCopiedItems = ["prefix", .. expectedItems, "suffix"];
            Assert.Equal(expectedCopiedIndices, copiedIndices);
            Assert.Equal(expectedCopiedItems, copiedItems);

            for (int i = 0; i < expectedIndices.Length; i++)
            {
                Assert.Equal(expectedIndices[i], indices[i]);
                Assert.Same(expectedItems[i], items[i]);
                Assert.True(indices.Contains(expectedIndices[i]));
                Assert.Equal(i, indices.IndexOf(expectedIndices[i]));
                Assert.True(items.Contains(expectedItems[i]));
                Assert.Equal(Array.IndexOf(expectedItems, expectedItems[i]), items.IndexOf(expectedItems[i]));
            }

            Assert.False(indices.Contains(-1));
            Assert.Equal(-1, indices.IndexOf(owner.Items.Count));
            Assert.False(items.Contains("missing"));
            Assert.Equal(-1, items.IndexOf(null));
        }
    }

    [WinFormsTheory]
    [InlineData(false, -1)]
    [InlineData(false, 2)]
    [InlineData(false, int.MaxValue)]
    [InlineData(true, -1)]
    [InlineData(true, 2)]
    [InlineData(true, int.MaxValue)]
    public void CheckedViews_InvalidIndexer_Throws(bool indexView, int index)
    {
        // View indices are bounded by checked count rather than the owner's total count.
        using CheckedListBox owner = new();
        owner.Items.Add("first", true);
        owner.Items.Add("unchecked", false);
        owner.Items.Add("last", CheckState.Indeterminate);
        IList view = indexView ? owner.CheckedIndices : owner.CheckedItems;

        Assert.Throws<IndexOutOfRangeException>(() => view[index]);
    }

    [WinFormsTheory]
    [InlineData(false, "negative")]
    [InlineData(false, "capacity")]
    [InlineData(false, "rank")]
    [InlineData(false, "type")]
    [InlineData(false, "null")]
    [InlineData(true, "negative")]
    [InlineData(true, "capacity")]
    [InlineData(true, "rank")]
    [InlineData(true, "type")]
    [InlineData(true, "null")]
    public void CheckedViews_InvalidCopyDestination_Throws(bool indexView, string failure)
    {
        // Nonempty checked views expose Array.SetValue's destination validation rather than silently losing entries.
        using CheckedListBox owner = new();
        owner.Items.Add("checked", true);
        ICollection view = indexView ? owner.CheckedIndices : owner.CheckedItems;
        Array? destination = failure switch
        {
            "null" => null,
            "rank" => new object[1, 1],
            "type" => indexView ? new string[1] : new int[1],
            "capacity" => Array.Empty<object>(),
            _ => new object[1]
        };
        int offset = failure == "negative" ? -1 : 0;

        if (failure == "null")
        {
            Assert.Throws<NullReferenceException>(() => view.CopyTo(destination!, offset));
        }
        else if (failure == "rank")
        {
            Assert.Throws<ArgumentException>(() => view.CopyTo(destination!, offset));
        }
        else if (failure == "type")
        {
            Assert.Throws<InvalidCastException>(() => view.CopyTo(destination!, offset));
        }
        else
        {
            Assert.Throws<IndexOutOfRangeException>(() => view.CopyTo(destination!, offset));
        }
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CheckedViews_IListMutations_RejectChangesToPopulatedViews(bool indexView)
    {
        // Read-only failures leave both the owned items and checked states intact, even for invalid arguments.
        using CheckedListBox owner = new();
        owner.Items.Add("checked", true);
        owner.Items.Add("indeterminate", CheckState.Indeterminate);
        IList view = indexView ? owner.CheckedIndices : owner.CheckedItems;
        Assert.True(view.IsReadOnly);
        Assert.True(view.IsFixedSize);
        Assert.False(view.IsSynchronized);
        Assert.Same(view, view.SyncRoot);

        Action[] mutations =
        [
            () => view[-1] = null,
            () => view.Add(null),
            view.Clear,
            () => view.Insert(-1, null),
            () => view.Remove(null),
            () => view.RemoveAt(-1)
        ];
        foreach (Action mutation in mutations)
        {
            Assert.Throws<NotSupportedException>(mutation);
            Assert.Equal(new[] { "checked", "indeterminate" }, owner.Items.Cast<string>());
            Assert.Equal(new[] { 0, 1 }, owner.CheckedIndices.Cast<int>());
            Assert.Equal(CheckState.Checked, owner.GetItemCheckState(0));
            Assert.Equal(CheckState.Indeterminate, owner.GetItemCheckState(1));
        }
    }

    [WinFormsTheory]
    [InlineData(false, "check")]
    [InlineData(false, "insert")]
    [InlineData(false, "remove")]
    [InlineData(false, "clear")]
    [InlineData(true, "check")]
    [InlineData(true, "insert")]
    [InlineData(true, "remove")]
    [InlineData(true, "clear")]
    public void CheckedViews_MutationDuringEnumeration_UsesImplementationContract(bool indexView, string mutation)
    {
        // Index enumeration is a snapshot; item enumeration rejects check-state and structural mutations.
        using CheckedListBox owner = new();
        owner.Items.Add("first", true);
        owner.Items.Add("unchecked", false);
        owner.Items.Add("last", CheckState.Indeterminate);
        IList view = indexView ? owner.CheckedIndices : owner.CheckedItems;
        IEnumerator enumerator = view.GetEnumerator();
        Assert.True(enumerator.MoveNext());

        switch (mutation)
        {
            case "check":
                owner.SetItemChecked(0, false);
                break;
            case "insert":
                owner.Items.Insert(0, "inserted");
                break;
            case "remove":
                owner.Items.RemoveAt(1);
                break;
            case "clear":
                owner.Items.Clear();
                break;
        }

        if (indexView)
        {
            Assert.Equal(0, enumerator.Current);
            Assert.True(enumerator.MoveNext());
            Assert.Equal(2, enumerator.Current);
            Assert.False(enumerator.MoveNext());
            enumerator.Reset();
            Assert.True(enumerator.MoveNext());
            Assert.Equal(0, enumerator.Current);
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => enumerator.MoveNext());
            Assert.Throws<InvalidOperationException>(() => enumerator.Reset());
        }
    }
}
