// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the selection and check state exposed by a non-virtual list view.
/// </summary>
public class ListViewSelectionAndCheckTests
{
    [WinFormsFact]
    public void ListView_ItemStates_ApplyOnHandleCreation()
    {
        // Stage selection and check state on different items and verify both views after handle creation.
        using ListView listView = new() { CheckBoxes = true, Visible = false };
        ListViewItem first = listView.Items.Add("first");
        ListViewItem second = listView.Items.Add("second");

        first.Selected = true;
        second.Checked = true;

        Assert.True(first.Selected);
        Assert.False(second.Selected);
        Assert.True(listView.SelectedIndices.Contains(0));
        Assert.False(listView.SelectedIndices.Contains(1));
        // The item flag is staged before the selection collections can enumerate it.
        listView.SelectedIndices.Count.Should().Be(0);
        listView.SelectedItems.Count.Should().Be(0);
        Assert.Empty(listView.SelectedIndices);
        Assert.Empty(listView.SelectedItems);
        Assert.True(second.Checked);
        Assert.False(first.Checked);
        Assert.Equal([1], listView.CheckedIndices.Cast<int>());
        Assert.Same(second, Assert.Single(listView.CheckedItems.Cast<ListViewItem>()));
        Assert.False(listView.IsHandleCreated);

        _ = listView.Handle;
        Assert.True(listView.IsHandleCreated);
        Assert.True(first.Selected);
        Assert.False(second.Selected);
        Assert.Equal([0], listView.SelectedIndices.Cast<int>());
        Assert.Same(first, Assert.Single(listView.SelectedItems.Cast<ListViewItem>()));
        Assert.True(second.Checked);
        Assert.False(first.Checked);
        Assert.Equal([1], listView.CheckedIndices.Cast<int>());
        Assert.Same(second, Assert.Single(listView.CheckedItems.Cast<ListViewItem>()));
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ListView_ItemCheck_CanVetoBeforeItemCheckedReportsCommittedState(bool initiallyChecked)
    {
        // Veto the change, rebuild with the original state, then allow the same proposal.
        using ListView listView = new() { CheckBoxes = true, Visible = false };
        listView.Items.Add("other");
        ListViewItem item = listView.Items.Add("target");
        _ = listView.Handle;
        item.Checked = initiallyChecked;

        CheckState current = initiallyChecked ? CheckState.Checked : CheckState.Unchecked;
        CheckState proposed = initiallyChecked ? CheckState.Unchecked : CheckState.Checked;
        bool veto = true;
        List<(object? Sender, int Index, CheckState Current, CheckState Proposed, bool Checked, int[] Indices, ListViewItem[] Items)> proposals = [];
        List<(object? Sender, ListViewItem Item, bool Checked, int[] Indices, ListViewItem[] Items)> commits = [];
        List<string> notifications = [];
        listView.ItemCheck += (sender, e) =>
        {
            notifications.Add(nameof(ListView.ItemCheck));
            proposals.Add((sender, e.Index, e.CurrentValue, e.NewValue, item.Checked,
                [.. listView.CheckedIndices.Cast<int>()], [.. listView.CheckedItems.Cast<ListViewItem>()]));
            if (veto)
            {
                e.NewValue = e.CurrentValue;
            }
        };
        listView.ItemChecked += (sender, e) =>
        {
            notifications.Add(nameof(ListView.ItemChecked));
            commits.Add((sender, e.Item, e.Item.Checked,
                [.. listView.CheckedIndices.Cast<int>()], [.. listView.CheckedItems.Cast<ListViewItem>()]));
        };

        item.Checked = !initiallyChecked;

        Assert.Equal([nameof(ListView.ItemCheck)], notifications);
        AssertProposal();
        Assert.Empty(commits);
        Assert.Equal(initiallyChecked, item.Checked);
        AssertCheckedViews(initiallyChecked, listView.CheckedIndices.Cast<int>(), listView.CheckedItems.Cast<ListViewItem>());
        veto = false;
        int destroyedCount = 0;
        listView.HandleDestroyed += (_, _) => destroyedCount++;
        listView.Scrollable = false;

        Assert.Equal(1, destroyedCount);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(initiallyChecked, item.Checked);
        AssertCheckedViews(initiallyChecked, listView.CheckedIndices.Cast<int>(), listView.CheckedItems.Cast<ListViewItem>());

        proposals.Clear();
        commits.Clear();
        notifications.Clear();
        item.Checked = !initiallyChecked;

        Assert.Equal([nameof(ListView.ItemCheck), nameof(ListView.ItemChecked)], notifications);
        AssertProposal();
        var (commitSender, committedItem, isChecked, indices, items) = Assert.Single(commits);
        Assert.Same(listView, commitSender);
        Assert.Same(item, committedItem);
        Assert.Equal(!initiallyChecked, isChecked);
        AssertCheckedViews(!initiallyChecked, indices, items);
        Assert.Equal(!initiallyChecked, item.Checked);
        AssertCheckedViews(!initiallyChecked, listView.CheckedIndices.Cast<int>(), listView.CheckedItems.Cast<ListViewItem>());

        notifications.Clear();
        item.Checked = !initiallyChecked;
        Assert.Empty(notifications);

        void AssertProposal()
        {
            var (proposalSender, index, oldValue, newValue, wasChecked, oldIndices, oldItems) = Assert.Single(proposals);
            Assert.Same(listView, proposalSender);
            Assert.Equal(1, index);
            Assert.Equal(current, oldValue);
            Assert.Equal(proposed, newValue);
            Assert.Equal(initiallyChecked, wasChecked);
            AssertCheckedViews(initiallyChecked, oldIndices, oldItems);
        }

        void AssertCheckedViews(bool expected, IEnumerable<int> checkedIndices, IEnumerable<ListViewItem> checkedItems)
        {
            Assert.Equal(expected ? [1] : [], checkedIndices);
            if (expected)
            {
                Assert.Same(item, Assert.Single(checkedItems));
            }
            else
            {
                Assert.Empty(checkedItems);
            }
        }
    }

    [WinFormsFact]
    public void ListView_SelectionEvents_ReportCommittedSelection()
    {
        // Select and deselect through the index view, including when the last selection is cleared.
        using ListView listView = new() { Visible = false };
        ListViewItem first = listView.Items.Add("first");
        ListViewItem target = listView.Items.Add("target");
        _ = listView.Handle;
        first.Selected = true;

        List<(object? Sender, ListViewItemSelectionChangedEventArgs Args, bool Selected, int[] Indices, ListViewItem[] Items)> itemChanges = [];
        List<(object? Sender, int[] Indices, ListViewItem[] Items)> indexChanges = [];
        listView.ItemSelectionChanged += (sender, e) =>
            itemChanges.Add((sender, e, e.Item!.Selected,
                [.. listView.SelectedIndices.Cast<int>()], [.. listView.SelectedItems.Cast<ListViewItem>()]));
        listView.SelectedIndexChanged += (sender, _) =>
            indexChanges.Add((sender,
                [.. listView.SelectedIndices.Cast<int>()], [.. listView.SelectedItems.Cast<ListViewItem>()]));

        listView.SelectedIndices.Add(1);
        AssertSelectionChange(target, 1, true, [0, 1], [first, target]);

        itemChanges.Clear();
        indexChanges.Clear();
        listView.SelectedIndices.Remove(1);
        AssertSelectionChange(target, 1, false, [0], [first]);

        itemChanges.Clear();
        indexChanges.Clear();
        listView.SelectedIndices.Remove(0);
        AssertSelectionChange(first, 0, false, [], []);

        void AssertSelectionChange(
            ListViewItem changedItem, int changedIndex, bool expectedSelected, int[] expectedIndices, ListViewItem[] expectedItems)
        {
            var (itemSender, args, itemSelected, itemIndices, itemSnapshot) = Assert.Single(itemChanges);
            Assert.Same(listView, itemSender);
            Assert.Same(changedItem, args.Item);
            Assert.Equal(changedIndex, args.ItemIndex);
            Assert.Equal(expectedSelected, args.IsSelected);
            Assert.Equal(expectedSelected, itemSelected);
            Assert.Equal(expectedIndices, itemIndices);
            Assert.Equal(expectedItems, itemSnapshot);

            var (indexSender, indices, items) = Assert.Single(indexChanges);
            Assert.Same(listView, indexSender);
            Assert.Equal(expectedIndices, indices);
            Assert.Equal(expectedItems, items);
            Assert.Equal(expectedSelected, changedItem.Selected);
            Assert.Equal(expectedIndices, listView.SelectedIndices.Cast<int>());
            Assert.Equal(expectedItems, listView.SelectedItems.Cast<ListViewItem>());
        }
    }
}
