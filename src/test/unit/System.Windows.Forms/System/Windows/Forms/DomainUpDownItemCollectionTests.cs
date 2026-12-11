// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests selection preservation when the domain item collection is mutated.
/// </summary>
public class DomainUpDownItemCollectionTests
{
    [WinFormsTheory]
    [InlineData(-1, 0, -1)]
    [InlineData(-1, 3, -1)]
    [InlineData(0, 0, 1)]
    [InlineData(0, 1, 0)]
    [InlineData(1, 0, 2)]
    [InlineData(1, 1, 2)]
    [InlineData(1, 2, 1)]
    [InlineData(2, 3, 2)]
    public void Insert_Unsorted_PreservesSelectedItem(int selectedIndex, int insertionIndex, int expectedIndex)
    {
        // Insertion shifts the selected index only when the selected entry moves.
        using DomainUpDown control = new();
        control.Items.AddRange(new[] { "first", "second", "third" });
        control.SelectedIndex = selectedIndex;
        object? selectedItem = control.SelectedItem;
        string text = control.Text;

        control.Items.Insert(insertionIndex, "inserted");

        Assert.Equal(4, control.Items.Count);
        Assert.Equal("inserted", control.Items[insertionIndex]);
        Assert.Equal(expectedIndex, control.SelectedIndex);
        Assert.Same(selectedItem, control.SelectedItem);
        Assert.Equal(text, control.Text);
        Assert.False(control.IsHandleCreated);

        if (expectedIndex >= 0)
        {
            control.DownButton();
            Assert.Equal(expectedIndex + 1, control.SelectedIndex);
            Assert.Same(control.Items[expectedIndex + 1], control.SelectedItem);
            Assert.Equal(control.SelectedItem!.ToString(), control.Text);
            control.UpButton();
            Assert.Same(selectedItem, control.SelectedItem);
            Assert.Equal(text, control.Text);
        }
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Insert_UserEditedText_PreservesNavigationAnchor(int insertionIndex)
    {
        // Unmatched user text must remain unselected without losing the previous navigation anchor.
        using DomainUpDown control = new();
        control.Items.AddRange(new[] { "first", "second", "third" });
        control.SelectedIndex = 1;
        control.Text = "unmatched";

        control.Items.Insert(insertionIndex, "inserted");

        Assert.Equal(-1, control.SelectedIndex);
        Assert.Null(control.SelectedItem);
        Assert.Equal("unmatched", control.Text);
        control.DownButton();
        Assert.Equal(insertionIndex <= 1 ? 3 : 2, control.SelectedIndex);
        Assert.Equal(control.Items[control.SelectedIndex], control.SelectedItem);
        Assert.Equal(insertionIndex == 2 ? "inserted" : "third", control.Text);
    }

    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(4)]
    public void Insert_InvalidIndex_LeavesItemsAndSelectionUnchanged(int index)
    {
        // Failed insertion must not shift selection or change the owned entries.
        using DomainUpDown control = new();
        control.Items.AddRange(new[] { "first", "second", "third" });
        control.SelectedIndex = 1;

        Assert.Throws<ArgumentOutOfRangeException>("index", () => control.Items.Insert(index, "inserted"));

        Assert.Equal(new object[] { "first", "second", "third" }, control.Items.Cast<object>());
        Assert.Equal(1, control.SelectedIndex);
        Assert.Equal("second", control.SelectedItem);
        Assert.Equal("second", control.Text);
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Insert_Sorted_PreservesSelectionAfterSorting(int insertionIndex)
    {
        // Sorting the inserted item must not replace the previously selected entry.
        using DomainUpDown control = new() { Sorted = true };
        control.Items.AddRange(new[] { "bravo", "delta", "foxtrot" });
        control.SelectedIndex = 1;

        control.Items.Insert(insertionIndex, "alpha");

        Assert.Equal(new object[] { "alpha", "bravo", "delta", "foxtrot" }, control.Items.Cast<object>());
        Assert.Equal(2, control.SelectedIndex);
        Assert.Equal("delta", control.SelectedItem);
        Assert.Equal("delta", control.Text);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Insert_AfterClear_DoesNotReadStaleSelection(bool sorted)
    {
        // Inherited Clear can leave a stale selection index; insertion must still allow navigation to the new entry.
        using DomainUpDown control = new() { Sorted = sorted };
        control.Items.AddRange(new[] { "first", "second", "third" });
        control.SelectedIndex = 1;
        control.Items.Clear();

        control.Items.Insert(0, "inserted");

        Assert.Single(control.Items);
        Assert.Equal("inserted", control.Items[0]);
        control.UpButton();
        Assert.Equal(0, control.SelectedIndex);
        Assert.Equal("inserted", control.SelectedItem);
        Assert.Equal("inserted", control.Text);
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Insert_SortedDistinctEqualItems_PreservesSelectedReference(int insertionIndex)
    {
        // Equal objects with different display text must not substitute for the selected reference during sorting.
        using DomainUpDown control = new() { Sorted = true };
        EqualItem first = new("bravo");
        EqualItem selected = new("delta");
        control.Items.AddRange(new[] { first, selected });
        control.SelectedIndex = 1;

        control.Items.Insert(insertionIndex, "alpha");

        Assert.Equal(3, control.Items.Count);
        Assert.Same(first, control.Items[1]);
        Assert.Same(selected, control.Items[2]);
        Assert.Equal(2, control.SelectedIndex);
        Assert.Same(selected, control.SelectedItem);
        Assert.Equal("delta", control.Text);
    }

    [WinFormsFact]
    public void Insert_SortedTextChangedCallback_PreservesUserEdit()
    {
        // Sorting callbacks can edit the text; restoring the old selection must not overwrite that edit.
        using DomainUpDown control = new() { Sorted = true };
        control.Items.AddRange(new[] { "bravo", "delta", "foxtrot" });
        control.SelectedIndex = 1;
        bool edited = false;
        control.TextChanged += (_, _) =>
        {
            if (!edited)
            {
                edited = true;
                control.Text = "unmatched";
            }
        };

        control.Items.Insert(0, "alpha");

        Assert.True(edited);
        Assert.Equal("unmatched", control.Text);
        Assert.Equal(-1, control.SelectedIndex);
        Assert.Null(control.SelectedItem);
        Assert.False(control.IsHandleCreated);
    }

    /// <summary>
    ///  Provides distinct equal entries with independently sortable display text.
    /// </summary>
    private sealed class EqualItem(string text)
    {
        /// <inheritdoc/>
        public override bool Equals(object? obj) => obj is EqualItem;

        /// <inheritdoc/>
        public override int GetHashCode() => 0;

        /// <inheritdoc/>
        public override string ToString() => text;
    }
}
